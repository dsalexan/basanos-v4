using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;
using Builder = Basanos.Topology.Runtime.DualSubdividedIcosahedron.Builder;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Static utility class for feature manipulation operations.
    /// Handles feature creation, growth algorithms, and boundary tracing.
    /// </summary>
    public static class FeatureOperations {
        public readonly struct SeedSubductionSettings {
            public SeedSubductionSettings(float coverageFraction, int provinceCount, float marginKm) {
                CoverageFraction = Mathf.Clamp01(coverageFraction);
                ProvinceCount = Math.Max(1, provinceCount);
                MarginKm = marginKm;
            }

            public float CoverageFraction { get; }
            public int ProvinceCount { get; }
            public float MarginKm { get; }
        }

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
                FillColor = GetDefaultColorForType(featureType),
                UseFillColor = true
            };

            // Edge features: no polygon needed, initialize EdgeData instead
            if (featureType.IsEdgeFeature()) {
                newFeature.EdgeData = featureType switch {
                    FeatureType.RiftZone        => new RiftZoneData(),
                    FeatureType.SubductionZone  => new SubductionZoneData(),
                    FeatureType.TransformFault  => new TransformFaultData(),
                    _ => null
                };
                featuresManager.AddFeature(newFeature);
                Undo.RecordObject(featuresManager, "Create Feature");
                EditorUtility.SetDirty(featuresManager);
                return newFeature;
            }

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
            var dualMesh = Builder.GetOrBuild(resolution);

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
            var dual = Builder.GetOrBuild(resolution);
            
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
            var dual = Builder.GetOrBuild(resolution);
            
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
        /// Seeds several anchored subduction-zone features around a feature boundary.
        /// Geometry features use their own perimeter; containers use the union of
        /// geometry descendants (useful for Plates).
        /// </summary>
        public static int SeedSubductionZonesAroundFeature(Feature feature, SeedSubductionSettings settings, PlanetSettings planetSettings = null) {
            if (feature == null) {
                EditorUtility.DisplayDialog("Error", "No feature provided.", "OK");
                return 0;
            }

            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                EditorUtility.DisplayDialog("Error", "FeaturesManager not found.", "OK");
                return 0;
            }

            Feature boundaryFeature = ResolveBoundaryFeature(feature, featuresManager);
            if (boundaryFeature == null) {
                EditorUtility.DisplayDialog("Cannot Seed Subduction Zones",
                    "The selected feature does not have a usable boundary. Select a geometry feature, a Plate, or a feature whose subtree contains geometry.",
                    "OK");
                return 0;
            }

            int resolution = GetResolution(planetSettings);
            var anchorCells = FeatureDataCache.GetCellCollectionForFeatureOrDescendants(boundaryFeature, resolution);
            var boundaryCells = FeatureDataCache.GetPrimaryBoundaryLoopForFeatureOrDescendants(boundaryFeature, resolution);
            var dual = Builder.GetOrBuild(resolution);

            if (boundaryCells == null || boundaryCells.Count < 8 || anchorCells?.Set == null || anchorCells.Set.Count == 0) {
                EditorUtility.DisplayDialog("Cannot Seed Subduction Zones",
                    "The resolved outer boundary is too small or empty. Try a feature with more perimeter cells.",
                    "OK");
                return 0;
            }

            const int minCellsPerProvince = 3;
            const int minGapCells = 2;

            int provinceCount = Math.Clamp(settings.ProvinceCount, 1, Math.Max(1, boundaryCells.Count / (minCellsPerProvince + minGapCells)));
            int maxCoverageCells = Math.Max(provinceCount * minCellsPerProvince, boundaryCells.Count - provinceCount * minGapCells);
            int targetCoverageCells = Mathf.Clamp(
                Mathf.RoundToInt(boundaryCells.Count * settings.CoverageFraction),
                provinceCount * minCellsPerProvince,
                Math.Max(provinceCount * minCellsPerProvince, maxCoverageCells));

            int remainingGapBudget = boundaryCells.Count - targetCoverageCells;
            if (provinceCount > 1 && remainingGapBudget < provinceCount * minGapCells) {
                provinceCount = Math.Max(1, remainingGapBudget / minGapCells);
                provinceCount = Math.Max(1, Math.Min(provinceCount, targetCoverageCells / minCellsPerProvince));
            }

            targetCoverageCells = Mathf.Clamp(
                targetCoverageCells,
                provinceCount * minCellsPerProvince,
                Math.Max(provinceCount * minCellsPerProvince, boundaryCells.Count - provinceCount * minGapCells));

            var random = new System.Random(Environment.TickCount ^ feature.ID.GetHashCode());
            int[] segmentLengths = DistributeBudget(targetCoverageCells, provinceCount, minCellsPerProvince, random);
            int gapBudget = boundaryCells.Count - targetCoverageCells;
            int[] gapLengths = provinceCount == 1
                ? new[] { gapBudget }
                : DistributeBudget(gapBudget, provinceCount, minGapCells, random);

            int offset = random.Next(boundaryCells.Count);
            Undo.RecordObject(featuresManager, "Seed Subduction Zones");

            int cursor = offset;
            int createdCount = 0;
            for (int i = 0; i < provinceCount; i++) {
                cursor = Mod(cursor + gapLengths[i], boundaryCells.Count);
                List<int> boundarySegment = SliceCircular(boundaryCells, cursor, segmentLengths[i]);
                cursor = Mod(cursor + segmentLengths[i], boundaryCells.Count);

                List<int> anchorIndices = CollapseBoundarySegmentToEndpoints(boundarySegment);
                if (anchorIndices.Count < 2) continue;

                var newFeature = new Feature {
                    Type = FeatureType.SubductionZone,
                    TemporalRange = new TemporalRange(feature.TemporalRange.StartTimestamp, feature.TemporalRange.EndTimestamp),
                    FillColor = GetDefaultColorForType(FeatureType.SubductionZone),
                    UseFillColor = true,
                    EdgeData = new SubductionZoneData {
                        Closed = false,
                        AnchorFeatureID = boundaryFeature.ID,
                        AnchorResolution = resolution,
                        AnchorMarginKm = settings.MarginKm,
                        AnchorCellIndices = new List<int>(anchorIndices),
                        Points = anchorIndices.Select(idx => dual.Cells[idx].Centre).ToList(),
                        PolylinePoints = anchorIndices.Select(idx => new EdgePolylinePoint(dual.Cells[idx].Centre, EdgePolylinePointKind.Anchored, idx)).ToList()
                    }
                };

                if (newFeature.EdgeData is SubductionZoneData szData) {
                    szData.IsLeftSideSubducting = IsOutsideOnLeft(anchorIndices, dual, anchorCells.Set);
                }

                featuresManager.AddFeature(newFeature);
                featuresManager.GetEdgeFeatureObject(newFeature.ID)?.MarkDirty();
                createdCount++;
            }

            if (createdCount == 0) {
                EditorUtility.DisplayDialog("Cannot Seed Subduction Zones",
                    "No valid subduction segments could be created from the resolved perimeter.",
                    "OK");
                return 0;
            }

            EditorUtility.SetDirty(featuresManager);
            SceneView.RepaintAll();
            return createdCount;
        }


        /// <summary>
        /// Gets the default color for a feature type.
        /// </summary>
        public static Color GetDefaultColorForType(FeatureType type) {
            return type switch {
                FeatureType.Craton => new Color(0.8f, 0.6f, 0.4f),
                FeatureType.ContinentalCrust => new Color(0.4f, 0.7f, 0.4f),
                FeatureType.OceanicCrust => new Color(0.3f, 0.5f, 0.8f),
                FeatureType.RiftZone       => new Color(0.3f, 0.8f, 1.0f),
                FeatureType.SubductionZone => new Color(0.9f, 0.2f, 0.2f),
                FeatureType.TransformFault => new Color(1.0f, 0.85f, 0.1f),
                _ => Color.gray
            };
        }
        
        #endregion

        #region Helpers

        static bool TryBuildCollection(Feature feature, PlanetSettings planetSettings, string context, out CellCollection collection) {
            collection = null;
            int resolution = GetResolution(planetSettings);
            collection = FeatureDataCache.GetCellCollection(feature, resolution);
            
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
                featuresManager.NotifyFeatureModified(feature.ID);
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

        static Feature ResolveBoundaryFeature(Feature feature, FeaturesManager featuresManager) {
            Feature current = feature;
            while (current != null) {
                if (current.HasGeometry) return current;
                if (FeatureDataCache.GetCellCollectionForFeatureOrDescendants(current, PlanetSettings.GetInstance()?.GetResolution() ?? 3).Set.Count > 0) {
                    return current;
                }
                current = featuresManager.GetParent(current);
            }

            return null;
        }

        static int[] DistributeBudget(int total, int parts, int minimumEach, System.Random random) {
            int[] result = Enumerable.Repeat(minimumEach, parts).ToArray();
            int remainder = total - (minimumEach * parts);
            if (remainder <= 0) return result;

            double[] weights = new double[parts];
            double weightSum = 0.0;
            for (int i = 0; i < parts; i++) {
                weights[i] = 0.4 + random.NextDouble();
                weightSum += weights[i];
            }

            int assigned = 0;
            for (int i = 0; i < parts; i++) {
                int extra = (i == parts - 1)
                    ? remainder - assigned
                    : (int)Math.Floor(remainder * (weights[i] / weightSum));
                result[i] += extra;
                assigned += extra;
            }

            int spill = remainder - assigned;
            for (int i = 0; spill > 0; i = (i + 1) % parts, spill--) {
                result[i]++;
            }

            return result;
        }

        static List<int> SliceCircular(List<int> source, int start, int count) {
            var result = new List<int>(count);
            for (int i = 0; i < count; i++) {
                result.Add(source[Mod(start + i, source.Count)]);
            }
            return result;
        }

        static List<int> CollapseBoundarySegmentToEndpoints(List<int> boundarySegment) {
            if (boundarySegment == null || boundarySegment.Count == 0) return new List<int>();
            if (boundarySegment.Count == 1) return new List<int>(boundarySegment);

            return new List<int> {
                boundarySegment[0],
                boundarySegment[^1]
            };
        }

        static int Mod(int value, int modulo) {
            return ((value % modulo) + modulo) % modulo;
        }

        static bool IsOutsideOnLeft(List<int> anchorIndices, Dual dual, HashSet<int> featureCellSet) {
            if (anchorIndices == null || anchorIndices.Count < 2 || featureCellSet == null || featureCellSet.Count == 0) {
                return true;
            }

            int firstIdx = anchorIndices[0];
            int secondIdx = anchorIndices[1];
            if (firstIdx < 0 || firstIdx >= dual.Cells.Length || secondIdx < 0 || secondIdx >= dual.Cells.Length) {
                return true;
            }

            Double3 point = dual.Cells[firstIdx].Centre;
            Double3 next = dual.Cells[secondIdx].Centre;
            Double3 tangent = next - point * Double3.Dot(next, point);
            if (tangent.sqrMagnitude < Double3.kEpsilon) return true;
            tangent = tangent.normalized;

            Double3 leftNormal = Double3.Cross(point, tangent).normalized;
            Double3 outward = ComputeOutwardNormal(dual.Cells[firstIdx], dual, featureCellSet);
            return Double3.Dot(leftNormal, outward) >= 0.0;
        }

        static Double3 ComputeOutwardNormal(Cell cell, Dual dual, HashSet<int> featureCellSet) {
            Double3 sum = Double3.zero;
            int[] neighbours = dual.Neighbourhood[cell.Index];
            if (neighbours != null) {
                foreach (int nbIdx in neighbours) {
                    if (featureCellSet.Contains(nbIdx)) continue;

                    Double3 toNb = dual.Cells[nbIdx].Centre - cell.Centre;
                    Double3 tangent = toNb - cell.Centre * Double3.Dot(toNb, cell.Centre);
                    if (tangent.sqrMagnitude > Double3.kEpsilon) {
                        sum += tangent.normalized;
                    }
                }
            }

            if (sum.sqrMagnitude < Double3.kEpsilon) {
                sum = cell.Centre;
            }

            return sum.normalized;
        }
        
        #endregion
    }
}
