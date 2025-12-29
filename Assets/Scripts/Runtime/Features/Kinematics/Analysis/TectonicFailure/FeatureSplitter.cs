using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Analysis.TectonicFailure {
    /// <summary>
    /// Handles feature splitting based on failed edges using connected components algorithm.
    /// Updated to use CanonicalEdgeKey for edge identification.
    /// </summary>
    public static class FeatureSplitter {
        #region Connected Components
        
        /// <summary>
        /// Finds connected components in a cell set after removing failed edge connections.
        /// Uses BFS to identify isolated groups of cells.
        /// </summary>
        /// <param name="cells">Set of all cell indices in the feature.</param>
        /// <param name="failedEdges">List of edge analysis records that have failed.</param>
        /// <param name="dual">The dual mesh for neighbor lookup.</param>
        /// <returns>List of connected components, each as a set of cell indices.</returns>
        public static List<HashSet<int>> FindConnectedComponents(
            HashSet<int> cells,
            List<EdgeAnalysisRecord> failedEdges,
            Dual dual) {
            
            // Build set of broken connections from failed edges that cause splitting
            var brokenConnections = new HashSet<(int, int)>();
            foreach (var edge in failedEdges) {
                if (edge.CausesSplit)
                    brokenConnections.Add((edge.Key.ACell, edge.Key.BCell));
            }
            
            return FindConnectedComponentsWithBrokenEdges(cells, brokenConnections, dual);
        }
        
        /// <summary>
        /// Finds connected components given a set of canonical edge keys representing broken edges.
        /// </summary>
        public static List<HashSet<int>> FindConnectedComponentsFromKeys(
            HashSet<int> cells,
            IEnumerable<CanonicalEdgeKey> brokenEdgeKeys,
            Dual dual) {
            
            var brokenConnections = new HashSet<(int, int)>();
            foreach (var key in brokenEdgeKeys)
                brokenConnections.Add((key.ACell, key.BCell));
            
            return FindConnectedComponentsWithBrokenEdges(cells, brokenConnections, dual);
        }
        
        /// <summary>
        /// Finds connected components given a set of broken edge connections.
        /// </summary>
        public static List<HashSet<int>> FindConnectedComponentsWithBrokenEdges(
            HashSet<int> cells,
            HashSet<(int, int)> brokenConnections,
            Dual dual) {
            
            var components = new List<HashSet<int>>();
            var visited = new HashSet<int>();
            
            foreach (int startCell in cells) {
                if (visited.Contains(startCell))
                    continue;
                
                // BFS to find all cells connected to startCell
                var component = new HashSet<int>();
                var queue = new Queue<int>();
                queue.Enqueue(startCell);
                visited.Add(startCell);
                component.Add(startCell);
                
                while (queue.Count > 0) {
                    int current = queue.Dequeue();
                    var neighbors = dual.Neighbourhood[current];
                    
                    foreach (int neighbor in neighbors) {
                        // Skip if not in feature
                        if (!cells.Contains(neighbor))
                            continue;
                        
                        // Skip if already visited
                        if (visited.Contains(neighbor))
                            continue;
                        
                        // Check if connection is broken (canonical ordering)
                        var edgeKey = current < neighbor 
                            ? (current, neighbor) 
                            : (neighbor, current);
                        
                        if (brokenConnections.Contains(edgeKey))
                            continue;
                        
                        // Connection is intact - add to component
                        visited.Add(neighbor);
                        component.Add(neighbor);
                        queue.Enqueue(neighbor);
                    }
                }
                
                components.Add(component);
            }
            
            // Sort by size (largest first)
            components.Sort((a, b) => b.Count.CompareTo(a.Count));
            
            return components;
        }
        
        #endregion
        
        #region Polygon Reconstruction
        
        /// <summary>
        /// Reconstructs a spherical polygon from a set of cells.
        /// Used to create the boundary polygon for split features.
        /// </summary>
        /// <param name="cells">Set of cell indices forming the component.</param>
        /// <param name="dual">The dual mesh.</param>
        /// <returns>List of normalized direction vectors forming the boundary polygon.</returns>
        public static List<Double3> ReconstructPolygon(HashSet<int> cells, Dual dual) {
            if (cells.Count == 0)
                return new List<Double3>();
            
            // Create a temporary CellCollection to use its boundary tracing
            var collection = new CellCollection(dual, cells);
            collection.Set = cells;
            collection.Boundary = CellCollection.TraceBoundary(dual, cells, sort: true);
            
            // Get outer contour
            return collection.ToPolygon();
        }
        
        /// <summary>
        /// Computes the centroid of a cell set.
        /// </summary>
        public static Double3 ComputeCentroid(HashSet<int> cells, Dual dual) {
            if (cells.Count == 0)
                return Double3.zero;
            
            Double3 sum = Double3.zero;
            foreach (int cellIndex in cells)
                sum = sum + dual.GetCell(cellIndex).Centre;
            
            return (sum / cells.Count).normalized;
        }
        
        #endregion
        
        #region Split Application
        
        /// <summary>
        /// Result of a feature split operation.
        /// </summary>
        public struct SplitResult {
            /// <summary>Whether the split was successful.</summary>
            public bool Success;
            
            /// <summary>Error message if split failed.</summary>
            public string ErrorMessage;
            
            /// <summary>Number of components (1 = no split occurred).</summary>
            public int ComponentCount;
            
            /// <summary>The components as cell sets.</summary>
            public List<HashSet<int>> Components;
            
            /// <summary>Reconstructed polygons for each component.</summary>
            public List<List<Double3>> ComponentPolygons;
        }
        
        /// <summary>
        /// Analyzes a feature for potential splits using EdgeAnalysisRecord list.
        /// </summary>
        public static SplitResult PrepareSplit(
            Feature feature,
            CellCollection cellCollection,
            List<EdgeAnalysisRecord> failedEdges) {
            
            var result = new SplitResult {
                Success = false,
                Components = new List<HashSet<int>>(),
                ComponentPolygons = new List<List<Double3>>()
            };
            
            try {
                var dual = cellCollection.Dual;
                
                // Find connected components
                result.Components = FindConnectedComponents(cellCollection.Set, failedEdges, dual);
                result.ComponentCount = result.Components.Count;
                
                if (result.ComponentCount <= 1) {
                    result.Success = true;
                    result.ErrorMessage = "No split needed - feature remains connected.";
                    
                    if (result.ComponentCount == 1 && feature.SphericalPolygons.Count > 0)
                        result.ComponentPolygons.Add(feature.SphericalPolygons[0]);
                    return result;
                }
                
                // Reconstruct polygons for each component
                foreach (var component in result.Components) {
                    var polygon = ReconstructPolygon(component, dual);
                    if (polygon.Count < 3) {
                        Debug.LogWarning($"FeatureSplitter: Component with {component.Count} cells produced invalid polygon with {polygon.Count} vertices.");
                        // Use cell centers as fallback
                        polygon = new List<Double3>();
                        foreach (int cellIndex in component)
                            polygon.Add(dual.GetCell(cellIndex).Centre);
                        polygon = CellCollection.SortByPolarAngleWithData(polygon, p => p);
                    }
                    result.ComponentPolygons.Add(polygon);
                }
                
                result.Success = true;
            }
            catch (Exception ex) {
                result.Success = false;
                result.ErrorMessage = $"Split preparation failed: {ex.Message}";
                Debug.LogError($"FeatureSplitter error: {ex}");
            }
            
            return result;
        }
        
        /// <summary>
        /// Analyzes a feature for potential splits using CanonicalEdgeKey list.
        /// </summary>
        public static SplitResult PrepareSplitFromEdgeKeys(
            Feature feature,
            CellCollection cellCollection,
            List<CanonicalEdgeKey> failedEdgeKeys) {
            
            var result = new SplitResult {
                Success = false,
                Components = new List<HashSet<int>>(),
                ComponentPolygons = new List<List<Double3>>()
            };
            
            try {
                var dual = cellCollection.Dual;
                
                // Find connected components
                result.Components = FindConnectedComponentsFromKeys(cellCollection.Set, failedEdgeKeys, dual);
                result.ComponentCount = result.Components.Count;
                
                if (result.ComponentCount <= 1) {
                    result.Success = true;
                    result.ErrorMessage = "No split needed - feature remains connected.";
                    
                    if (result.ComponentCount == 1 && feature.SphericalPolygons.Count > 0)
                        result.ComponentPolygons.Add(feature.SphericalPolygons[0]);
                    return result;
                }
                
                // Reconstruct polygons for each component
                foreach (var component in result.Components) {
                    var polygon = ReconstructPolygon(component, dual);
                    if (polygon.Count < 3) {
                        Debug.LogWarning($"FeatureSplitter: Component with {component.Count} cells produced invalid polygon with {polygon.Count} vertices.");
                        polygon = new List<Double3>();
                        foreach (int cellIndex in component)
                            polygon.Add(dual.GetCell(cellIndex).Centre);
                        polygon = CellCollection.SortByPolarAngleWithData(polygon, p => p);
                    }
                    result.ComponentPolygons.Add(polygon);
                }
                
                result.Success = true;
            }
            catch (Exception ex) {
                result.Success = false;
                result.ErrorMessage = $"Split preparation failed: {ex.Message}";
                Debug.LogError($"FeatureSplitter error: {ex}");
            }
            
            return result;
        }
        
        /// <summary>
        /// Applies a prepared split to create new features.
        /// The original feature is updated to the largest component.
        /// New features are created for remaining components.
        /// </summary>
        /// <param name="originalFeature">The original feature to split.</param>
        /// <param name="splitResult">The prepared split result.</param>
        /// <param name="featuresManager">The features manager to add new features to.</param>
        /// <returns>List of new feature IDs created (not including the modified original).</returns>
        public static List<string> ApplySplit(
            Feature originalFeature,
            SplitResult splitResult,
            FeaturesManager featuresManager) {
            
            var newFeatureIds = new List<string>();
            
            if (!splitResult.Success || splitResult.ComponentCount <= 1)
                return newFeatureIds;
            
            // Update original feature with largest component (index 0)
            if (splitResult.ComponentPolygons.Count > 0 && splitResult.ComponentPolygons[0].Count >= 3)
                originalFeature.SphericalPolygons = new List<List<Double3>> { new List<Double3>(splitResult.ComponentPolygons[0]) };
            
            // Create new features for remaining components
            for (int i = 1; i < splitResult.ComponentCount; i++) {
                var polygon = splitResult.ComponentPolygons[i];
                if (polygon.Count < 3)
                    continue;
                
                var newFeature = new Feature(
                    Guid.NewGuid().ToString(),
                    originalFeature.Type,
                    new List<Double3>(polygon),
                    originalFeature.TemporalRange,
                    GenerateSplitColor(originalFeature.VisualColor, i)
                );
                
                // Copy forces (they may need to be redistributed)
                if (originalFeature.HasForces()) {
                    foreach (var key in originalFeature.Forces.Keys) {
                        foreach (var driver in originalFeature.Forces[key]) {
                            BaseKinematicDriver newDriver = driver switch {
                                RotationalAxisVelocityDriver rotationalAxisVelocityDriver => new RotationalAxisVelocityDriver(rotationalAxisVelocityDriver.Axis, rotationalAxisVelocityDriver.Velocity, driver.Color, driver.IsPreviewVisible),
                                PointVelocityDriver pointVelocityDriver => new PointVelocityDriver(pointVelocityDriver.AnchorPoint, pointVelocityDriver.Velocity, driver.Color, driver.IsPreviewVisible),
                                TrenchVelocityDriver trenchVelocityDriver => new TrenchVelocityDriver(trenchVelocityDriver.StartPoint, trenchVelocityDriver.EndPoint, trenchVelocityDriver.Velocity, driver.Color, driver.IsPreviewVisible),
                                _ => throw new Exception($"Unsupported driver type: {driver.GetType()}")
                            };

                            newFeature.Forces[key].Add(newDriver);
                        }
                    }
                }
                
                featuresManager.AddFeature(newFeature);
                newFeatureIds.Add(newFeature.ID);
            }
            
            // Notify manager that original was modified
            featuresManager.NotifyFeatureModified(originalFeature.ID);
            
            return newFeatureIds;
        }
        
        /// <summary>
        /// Generates a slightly different color for split components.
        /// </summary>
        private static Color GenerateSplitColor(Color baseColor, int componentIndex) {
            Color.RGBToHSV(baseColor, out float h, out float s, out float v);
            h = (h + 0.1f * componentIndex) % 1f;
            return Color.HSVToRGB(h, s, v);
        }
        
        #endregion
    }
}
