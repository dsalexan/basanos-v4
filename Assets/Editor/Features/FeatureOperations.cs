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
            newFeature.SphericalPolygon = collection.ToPolygon();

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
        /// Grows a feature from its current polygon.
        /// Uses hexagonal cell expansion with configurable radius and randomness.
        /// </summary>
        public static bool GrowFeatureFromProbe(Feature feature, int growthRadius, float growthRandomness, PlanetSettings planetSettings = null) {
            if (feature == null) {
                EditorUtility.DisplayDialog("Error", "No feature provided.", "OK");
                return false;
            }

            try {
                if (!TryBuildCollection(feature, planetSettings, "grow", out var collection)) return false;
                collection.Set = collection.Grow(growthRadius, new (growthRandomness));
                collection.Boundary = collection.TraceBoundary();
                return ApplyPolygonUpdate(feature, collection, "grow");
            } catch (System.Exception e) {
                EditorUtility.DisplayDialog("Error", $"Failed to grow feature: {e.Message}", "OK");
                Debug.LogError($"Error growing feature: {e}");
                return false;
            }
        }

        /// <summary>
        /// Expands a feature by one neighbour ring with optional randomness.
        /// </summary>
        public static bool GrowFeatureRing(Feature feature, float growthRandomness, PlanetSettings planetSettings = null) {
            if (feature == null) {
                EditorUtility.DisplayDialog("Error", "No feature provided.", "OK");
                return false;
            }

            if (!TryBuildCollection(feature, planetSettings, "grow", out var collection)) return false;

            // collection.ApplyGrowRing(growthRandomness);
            collection.Set = collection.Grow(1, new (CellCollection.FrontierType.Random, growthRandomness));
            collection.Boundary = collection.TraceBoundary();
            
            return ApplyPolygonUpdate(feature, collection, "grow");
        }

        /// <summary>
        /// Shrinks a feature by probabilistically removing its boundary ring.
        /// </summary>
        public static bool ShrinkFeatureRing(Feature feature, float growthRandomness, PlanetSettings planetSettings = null) {
            if (feature == null) {
                EditorUtility.DisplayDialog("Error", "No feature provided.", "OK");
                return false;
            }

            if (!TryBuildCollection(feature, planetSettings, "shrink", out var collection)) return false;

            collection.Set = collection.Shrink(1, new(CellCollection.FrontierType.Random, growthRandomness));
            collection.Boundary = collection.TraceBoundary();
            
            return ApplyPolygonUpdate(feature, collection, "shrink");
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
            collection = CellCollection.FromPolygon(resolution, feature.SphericalPolygon);
            if (collection == null || collection.Set == null || collection.Set.Count == 0) {
                EditorUtility.DisplayDialog("Error", $"Feature has no valid cells to {context}.", "OK");
                return false;
            }
            return true;
        }

        static bool ApplyPolygonUpdate(Feature feature, CellCollection collection, string context) {
            var polygon = collection.ToPolygon();
            if (polygon == null || polygon.Count < 3) {
                EditorUtility.DisplayDialog("Error", $"{context} produced an invalid boundary (less than 3 vertices).", "OK");
                return false;
            }

            feature.SphericalPolygon = polygon;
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
