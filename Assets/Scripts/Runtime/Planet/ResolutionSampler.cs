using System.Collections.Generic;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Planet {
    #region ResolutionSampler
    
    /// <summary>
    /// Utility for mapping cell indices between different mesh resolutions.
    /// Uses cell center position matching to find the closest corresponding cell.
    /// Caches mappings for performance.
    /// </summary>
    public static class ResolutionSampler {
        #region Cache
        
        // Cache key: (sourceResolution, targetResolution)
        // Cache value: mapping from source cell index to target cell index
        private static readonly Dictionary<(int, int), int[]> MappingCache = new();
        
        /// <summary>
        /// Clears all cached resolution mappings.
        /// Call this when mesh data changes or to free memory.
        /// </summary>
        public static void ClearCache() {
            MappingCache.Clear();
        }
        
        #endregion
        
        #region Mapping Methods
        
        /// <summary>
        /// Maps a cell index from source resolution to target resolution.
        /// Finds the cell in the target resolution whose center is closest to the source cell's center.
        /// </summary>
        /// <param name="sourceCellIndex">Cell index in the source resolution mesh.</param>
        /// <param name="sourceResolution">Resolution of the source mesh.</param>
        /// <param name="targetResolution">Resolution of the target mesh.</param>
        /// <returns>The corresponding cell index in the target resolution mesh.</returns>
        public static int MapCellIndex(int sourceCellIndex, int sourceResolution, int targetResolution) {
            // Same resolution - no mapping needed
            if (sourceResolution == targetResolution) {
                return sourceCellIndex;
            }
            
            // Get or build the mapping
            var mapping = GetOrBuildMapping(sourceResolution, targetResolution);
            
            // Bounds check
            if (sourceCellIndex < 0 || sourceCellIndex >= mapping.Length) {
                return -1; // Invalid index
            }
            
            return mapping[sourceCellIndex];
        }
        
        /// <summary>
        /// Gets the full mapping array from source to target resolution.
        /// Each index in the array corresponds to a source cell index,
        /// and the value is the corresponding target cell index.
        /// </summary>
        public static int[] GetOrBuildMapping(int sourceResolution, int targetResolution) {
            var key = (sourceResolution, targetResolution);
            
            if (MappingCache.TryGetValue(key, out var cached)) {
                return cached;
            }
            
            var mapping = BuildMapping(sourceResolution, targetResolution);
            MappingCache[key] = mapping;
            return mapping;
        }
        
        /// <summary>
        /// Builds the complete mapping from source resolution to target resolution.
        /// </summary>
        private static int[] BuildMapping(int sourceResolution, int targetResolution) {
            var sourceDual = Builder.GetOrBuild(sourceResolution);
            var targetDual = Builder.GetOrBuild(targetResolution);
            
            int sourceCount = sourceDual.Cells.Length;
            var mapping = new int[sourceCount];
            
            // For each source cell, find the closest target cell
            for (int sourceIndex = 0; sourceIndex < sourceCount; sourceIndex++) {
                var sourceCell = sourceDual.Cells[sourceIndex];
                Double3 sourceCenter = sourceCell.Centre;
                
                int closestTargetIndex = FindClosestCell(targetDual, sourceCenter);
                mapping[sourceIndex] = closestTargetIndex;
            }
            
            return mapping;
        }
        
        /// <summary>
        /// Finds the cell in the dual mesh whose center is closest to the given point.
        /// </summary>
        private static int FindClosestCell(Dual dual, Double3 point) {
            int closestIndex = 0;
            double closestDistSq = double.MaxValue;
            
            // Normalize the point to unit sphere
            Double3 normalizedPoint = point.normalized;
            
            for (int i = 0; i < dual.Cells.Length; i++) {
                var cell = dual.Cells[i];
                Double3 cellCenter = cell.Centre;
                
                // Use squared distance for performance (avoid sqrt)
                double distSq = (cellCenter - normalizedPoint).sqrMagnitude;
                
                if (distSq < closestDistSq) {
                    closestDistSq = distSq;
                    closestIndex = i;
                }
            }
            
            return closestIndex;
        }
        
        #endregion
        
        #region Batch Operations
        
        /// <summary>
        /// Maps multiple cell indices from source to target resolution.
        /// More efficient than calling MapCellIndex repeatedly.
        /// </summary>
        /// <param name="sourceCellIndices">Collection of cell indices to map.</param>
        /// <param name="sourceResolution">Resolution of the source mesh.</param>
        /// <param name="targetResolution">Resolution of the target mesh.</param>
        /// <returns>Dictionary mapping source indices to target indices.</returns>
        public static Dictionary<int, int> MapCellIndices(
            IEnumerable<int> sourceCellIndices,
            int sourceResolution,
            int targetResolution) {
            
            var result = new Dictionary<int, int>();
            
            if (sourceResolution == targetResolution) {
                // Identity mapping
                foreach (int index in sourceCellIndices) {
                    result[index] = index;
                }
                return result;
            }
            
            var mapping = GetOrBuildMapping(sourceResolution, targetResolution);
            
            foreach (int sourceIndex in sourceCellIndices) {
                if (sourceIndex >= 0 && sourceIndex < mapping.Length) {
                    result[sourceIndex] = mapping[sourceIndex];
                }
            }
            
            return result;
        }
        
        /// <summary>
        /// Gets all source cell indices that map to a given target cell index.
        /// Useful for aggregating data when downsampling (target has fewer cells than source).
        /// </summary>
        /// <param name="targetCellIndex">Cell index in the target resolution mesh.</param>
        /// <param name="sourceResolution">Resolution of the source mesh.</param>
        /// <param name="targetResolution">Resolution of the target mesh.</param>
        /// <returns>List of source cell indices that map to the target.</returns>
        public static List<int> GetSourceCellsForTarget(
            int targetCellIndex,
            int sourceResolution,
            int targetResolution) {
            
            var result = new List<int>();
            
            if (sourceResolution == targetResolution) {
                result.Add(targetCellIndex);
                return result;
            }
            
            var mapping = GetOrBuildMapping(sourceResolution, targetResolution);
            
            for (int sourceIndex = 0; sourceIndex < mapping.Length; sourceIndex++) {
                if (mapping[sourceIndex] == targetCellIndex) {
                    result.Add(sourceIndex);
                }
            }
            
            return result;
        }
        
        #endregion
        
        #region Utility Methods
        
        /// <summary>
        /// Gets the number of cells at a given resolution.
        /// </summary>
        public static int GetCellCount(int resolution) {
            var dual = Builder.GetOrBuild(resolution);
            return dual.Cells.Length;
        }
        
        /// <summary>
        /// Prebuilds mapping caches for commonly used resolution pairs.
        /// Call this during initialization to avoid runtime cache building.
        /// </summary>
        /// <param name="resolutions">Array of resolutions to prebuild mappings for.</param>
        public static void PrebuildMappings(int[] resolutions) {
            for (int i = 0; i < resolutions.Length; i++) {
                for (int j = 0; j < resolutions.Length; j++) {
                    if (i != j) {
                        GetOrBuildMapping(resolutions[i], resolutions[j]);
                    }
                }
            }
        }
        
        #endregion
    }
    
    #endregion
}
