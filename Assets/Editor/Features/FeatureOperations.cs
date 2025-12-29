using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Static utility class for feature manipulation operations.
    /// Handles feature creation, growth algorithms, and boundary tracing.
    /// </summary>
    public static class FeatureOperations {
        #region Operations
        
        /// <summary>
        /// Creates a new feature with default values.
        /// Creates the feature polygon from the current selection, or from the cell at prime meridian/equator if no selection exists.
        /// </summary>
        public static Feature CreateNewFeature(FeatureType featureType, double timelineValue, InteractionController controller, PlanetSettings planetSettings) {
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return null;

            var newFeature = new Feature {
                Type = featureType,
                TemporalRange = new TemporalRange(timelineValue, timelineValue + 100.0),
                VisualColor = GetDefaultColorForType(featureType)
            };

            // Get cell boundary from selection or default location
            var cell = GetCellFromSelectionOrDefault(controller, planetSettings);
            if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) {
                EditorUtility.DisplayDialog("Error", "Failed to get valid cell boundary for feature creation.", "OK");
                return null;
            }

            // Get resolution from PlanetSettings (source-of-truth)
            int resolution = GetResolution(planetSettings);

            // Create BarycentricPolygon from cell, then convert to BasePolygon
            var collection = new CellCollection(resolution, cell.Index);
            collection.Boundary = collection.TraceBoundary();
            newFeature.SphericalPolygons = new List<List<Double3>> { collection.ToPolygon() };

            featuresManager.AddFeature(newFeature);

            Undo.RecordObject(featuresManager, "Create Feature");
            EditorUtility.SetDirty(featuresManager);

            // Debug.Log($"Created new {featureType} feature with ID: {newFeature.ID} using cell with {cell.Boundary.Count} boundary vertices");
            
            return newFeature;
        }

        /// <summary>
        /// Gets a cell from the current selection, or from prime meridian/equator intersection if no selection exists.
        /// </summary>
        static Cell GetCellFromSelectionOrDefault(InteractionController controller, PlanetSettings planetSettings) {
            int resolution = GetResolution(planetSettings);
            var dualMesh = Basanos.Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(resolution);

            var candidateCell = TryGetSelectedCell(controller, dualMesh);
            if (candidateCell != null) return candidateCell;

            // Fall back to prime meridian/equator intersection (lat=0, lon=0)
            var defaultVertex = Vertex.NullIsland(dualMesh.Resolution);
            Debug.Log($"R{defaultVertex.Resolution}:F{defaultVertex.Face}:({defaultVertex.i},{defaultVertex.j},{defaultVertex.k}) => V{dualMesh.GetCellByVertex(defaultVertex).Index}");
            return dualMesh.GetCellByVertex(defaultVertex);
        }

        /// <summary>
        /// Gets the current resolution from PlanetSettings (source-of-truth) with InteractionSettings fallback.
        /// </summary>
        static int GetResolution(PlanetSettings planetSettings) {
            planetSettings ??= PlanetSettings.GetInstance();
            return planetSettings.GetResolution();
        }



        /// <summary>
        /// Expands a feature by neighbour rings with optional randomness.
        /// </summary>
        public static bool GrowFeatureRing(Feature feature, int radius, float growthRandomness, PlanetSettings planetSettings = null) {
            if (feature == null) {
                EditorUtility.DisplayDialog("Error", "No feature provided.", "OK");
                return false;
            }

            if (!TryBuildCollection(feature, planetSettings, "grow", out var collection)) return false;

            collection.Set = collection.Grow(radius, new (CellCollection.FrontierType.Random, growthRandomness));
            collection.Boundary = collection.TraceBoundary();
            
            return ApplyPolygonUpdate(feature, collection, "grow");
        }

        /// <summary>
        /// Shrinks a feature by probabilistically removing its boundary ring(s).
        /// </summary>
        public static bool ShrinkFeatureRing(Feature feature, int radius, float growthRandomness, PlanetSettings planetSettings = null) {
            if (feature == null) {
                EditorUtility.DisplayDialog("Error", "No feature provided.", "OK");
                return false;
            }

            if (!TryBuildCollection(feature, planetSettings, "shrink", out var collection)) return false;

            collection.Set = collection.Shrink(radius, new(CellCollection.FrontierType.Random, growthRandomness));
            collection.Boundary = collection.TraceBoundary();
            
            return ApplyPolygonUpdate(feature, collection, "shrink");
        }
        
        /// <summary>
        /// Grows feature by adding cells around the currently selected cells.
        /// Unlike boundary growth, this adds cells regardless of feature boundary.
        /// </summary>
        public static bool GrowFromSelection(Feature feature, HashSet<int> selectedCells, int radius, float randomness, PlanetSettings planetSettings) {
            if (feature == null || selectedCells == null || selectedCells.Count == 0) {
                EditorUtility.DisplayDialog("Error", "No feature or selection provided.", "OK");
                return false;
            }
            
            int resolution = GetResolution(planetSettings);
            var dual = Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(resolution);
            
            // Start from selected cells and grow outward
            var selectionCollection = new CellCollection(dual, selectedCells);
            var grownCells = selectionCollection.Grow(radius, new(CellCollection.FrontierType.Random, randomness));
            
            // Merge with existing feature cells
            if (!TryBuildCollection(feature, planetSettings, "grow from selection", out var featureCollection)) {
                // Feature has no cells yet, use grown selection directly
                featureCollection = new CellCollection(resolution);
            }
            
            featureCollection.Set.UnionWith(grownCells);
            featureCollection.Boundary = featureCollection.TraceBoundary();
            
            return ApplyPolygonUpdate(feature, featureCollection, "grow from selection");
        }
        
        /// <summary>
        /// Shrinks feature by removing selected cells and their neighbors up to radius.
        /// </summary>
        public static bool ShrinkFromSelection(Feature feature, HashSet<int> selectedCells, int radius, float randomness, PlanetSettings planetSettings) {
            if (feature == null || selectedCells == null || selectedCells.Count == 0) {
                EditorUtility.DisplayDialog("Error", "No feature or selection provided.", "OK");
                return false;
            }
            
            int resolution = GetResolution(planetSettings);
            var dual = Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(resolution);
            
            // Start from selected cells and grow outward to find cells to remove
            var selectionCollection = new CellCollection(dual, selectedCells);
            var cellsToRemove = selectionCollection.Grow(radius, new(CellCollection.FrontierType.Random, randomness));
            
            // Remove from feature cells
            if (!TryBuildCollection(feature, planetSettings, "shrink from selection", out var featureCollection)) return false;
            
            featureCollection.Set.ExceptWith(cellsToRemove);
            
            if (featureCollection.Set.Count == 0) {
                EditorUtility.DisplayDialog("Error", "Cannot shrink feature to zero cells.", "OK");
                return false;
            }
            
            featureCollection.Boundary = featureCollection.TraceBoundary();
            
            return ApplyPolygonUpdate(feature, featureCollection, "shrink from selection");
        }


        /// <summary>
        /// Gets the default color for a feature type.
        /// </summary>
        public static Color GetDefaultColorForType(FeatureType type) {
            return type switch {
                FeatureType.Craton => new Color(0.8f, 0.6f, 0.4f),
                FeatureType.ContinentalCrust => new Color(0.4f, 0.7f, 0.4f),
                FeatureType.OceanicCrust => new Color(0.3f, 0.5f, 0.8f),
                _ => Color.gray
            };
        }
        
        #endregion

        #region Helpers

        static bool TryBuildCollection(Feature feature, PlanetSettings planetSettings, string context, out CellCollection collection) {
            collection = null;
            int resolution = GetResolution(planetSettings);
            collection = feature.BuildCellCollection(resolution);
            if (collection == null || collection.Set == null || collection.Set.Count == 0) {
                EditorUtility.DisplayDialog("Error", $"Feature has no valid cells to {context}.", "OK");
                return false;
            }
            return true;
        }

        static bool ApplyPolygonUpdate(Feature feature, CellCollection collection, string context) {
            var polygons = collection.ToPolygons();
            if (polygons == null || polygons.Count == 0 || polygons.All(p => p.Count < 3)) {
                EditorUtility.DisplayDialog("Error", $"{context} produced an invalid boundary (less than 3 vertices).", "OK");
                return false;
            }

            feature.SphericalPolygons = polygons;
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager != null) {
                featuresManager.UpdateFeatureVisualization(feature.ID);
                EditorUtility.SetDirty(featuresManager);
            }
            return true;
        }
        
        static Cell TryGetSelectedCell(InteractionController controller, Dual dualMesh) {
            if (controller.SelectedRegionCells != null && controller.SelectedRegionCells.Count > 0) {
                int index = controller.SelectedRegionCells.First();
                return index >= 0 && index < dualMesh.Cells.Length ? dualMesh.Cells[index] : null;
            }

            if (controller.HoveredRegionCells != null && controller.HoveredRegionCells.Count > 0) {
                int index = controller.HoveredRegionCells.First();
                return index >= 0 && index < dualMesh.Cells.Length ? dualMesh.Cells[index] : null;
            }

            return null;
        }
        
        #endregion
    }
}
