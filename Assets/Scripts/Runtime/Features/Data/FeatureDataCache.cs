using System;
using System.Collections.Generic;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;

namespace Basanos.Runtime.Features.Data {
    
    /// <summary>
    /// Flags indicating which cached data types are dirty and need recomputation.
    /// </summary>
    [Flags]
    public enum FeatureCacheFlags {
        None = 0,
        Cells = 1 << 0,
        Boundary = 1 << 1,
        MaterialMap = 1 << 2,
        Area = 1 << 3,
        All = Cells | Boundary | MaterialMap | Area
    }
    
    /// <summary>
    /// Cached data for a feature at a specific resolution.
    /// </summary>
    public class FeatureCacheEntry {
        public CellCollection CellCollection;
        // Canonical perimeter ownership lives here: all deterministic boundary loops
        // for the feature at this resolution.
        public List<List<int>> BoundaryLoops;
        // Canonical contour-corridor ownership lives beside the cached perimeter loops
        // so renderers do not reconstruct border truth locally.
        public List<CellCollection.ContourCorridor> ContourCorridors;
        // Explicit single-loop policy layer for consumers that still need one loop.
        public List<int> PrimaryBoundaryLoop;
        public Dictionary<int, MaterialData> MaterialMap;
        public double AreaKm2;
        public int Resolution;
    }
    
    /// <summary>
    /// Caches computed data from Features (cells, boundaries, material maps, area).
    /// Uses granular dirty flags per data type to minimize recomputation.
    /// </summary>
    public static class FeatureDataCache {
        
        /// <summary>
        /// Cache storage: featureID -> cached entry.
        /// Entry stores resolution to detect resolution changes.
        /// </summary>
        static readonly Dictionary<string, FeatureCacheEntry> _cache = new();
        
        /// <summary>
        /// Dirty flags per feature: featureID -> which data types need recomputation.
        /// </summary>
        static readonly Dictionary<string, FeatureCacheFlags> _dirtyFlags = new();
        
        /// <summary>
        /// Static constructor to subscribe to global events.
        /// </summary>
        static FeatureDataCache() {
            PlanetSettings.OnResolutionChanged += _ => InvalidateAll();
        }
        
        #region Accessors
        
        /// <summary>
        /// Gets the cell collection for a feature, using cache if available.
        /// </summary>
        public static CellCollection GetCellCollection(Feature feature, int resolution) {
            if (feature == null || !feature.HasGeometry) return new CellCollection(resolution);
            
            var entry = GetOrCreateEntry(feature, resolution);
            
            if (IsDirty(feature.ID, FeatureCacheFlags.Cells) || entry.CellCollection == null) {
                entry.CellCollection = FeatureCompute.ComputeCellCollection(feature, resolution);
                ClearDirty(feature.ID, FeatureCacheFlags.Cells);
            }
            
            return entry.CellCollection;
        }
        
        /// <summary>
        /// Gets the canonical ordered perimeter loops for a feature.
        /// </summary>
        public static List<List<int>> GetBoundaryLoops(Feature feature, int resolution) {
            if (feature == null || !feature.HasGeometry) return new List<List<int>>();

            // Boundary depends on cells, so ensure cells are computed first
            var cellCollection = GetCellCollection(feature, resolution);
            var entry = GetEntry(feature.ID);

            if (IsDirty(feature.ID, FeatureCacheFlags.Boundary) || entry.BoundaryLoops == null || entry.PrimaryBoundaryLoop == null) {
                entry.BoundaryLoops = FeatureCompute.ComputeBoundaryLoops(cellCollection);
                entry.PrimaryBoundaryLoop = FeatureCompute.SelectPrimaryBoundaryLoop(entry.BoundaryLoops);
                entry.ContourCorridors = null;
                ClearDirty(feature.ID, FeatureCacheFlags.Boundary);
            }

            cellCollection.Boundary = entry.PrimaryBoundaryLoop;
            return entry.BoundaryLoops;
        }

        /// <summary>
        /// Gets the primary single-loop boundary selection for a feature.
        /// This is an explicit policy layer on top of the canonical cached loop data.
        /// </summary>
        public static List<int> GetPrimaryBoundaryLoop(Feature feature, int resolution) {
            if (feature == null || !feature.HasGeometry) return new List<int>();

            var cellCollection = GetCellCollection(feature, resolution);
            var entry = GetEntry(feature.ID);
            GetBoundaryLoops(feature, resolution);
            cellCollection.Boundary = entry.PrimaryBoundaryLoop;
            return entry.PrimaryBoundaryLoop;
        }

        /// <summary>
        /// Gets the canonical contour corridors for a feature.
        /// These corridors preserve the same loop ownership as the cached perimeter data.
        /// </summary>
        public static List<CellCollection.ContourCorridor> GetContourCorridors(Feature feature, int resolution) {
            if (feature == null || !feature.HasGeometry) return new List<CellCollection.ContourCorridor>();

            var cellCollection = GetCellCollection(feature, resolution);
            var entry = GetEntry(feature.ID);

            GetBoundaryLoops(feature, resolution);
            if (entry.ContourCorridors == null) {
                entry.ContourCorridors = FeatureCompute.ComputeContourCorridors(cellCollection);
            }

            cellCollection.Boundary = entry.PrimaryBoundaryLoop;
            return entry.ContourCorridors;
        }

        /// <summary>
        /// Gets a cell collection for a feature that may not own geometry directly.
        /// Geometry features use their cached cells; container features merge all
        /// geometry descendants into one collection.
        /// </summary>
        public static CellCollection GetCellCollectionForFeatureOrDescendants(Feature feature, int resolution) {
            if (feature == null) return new CellCollection(resolution);

            if (feature.HasGeometry) {
                return GetCellCollection(feature, resolution);
            }

            var dual = Builder.GetOrBuild(resolution);
            var aggregated = new CellCollection(dual, new HashSet<int>());

            foreach (var descendant in feature.GetAllDescendants()) {
                if (!descendant.HasGeometry) continue;

                var childCells = GetCellCollection(descendant, resolution);
                if (childCells?.Set == null || childCells.Set.Count == 0) continue;

                aggregated.Set.UnionWith(childCells.Set);
            }

            return aggregated;
        }

        /// <summary>
        /// Gets canonical ordered perimeter loops for a geometry feature or a container
        /// feature whose geometry is defined by descendants.
        /// </summary>
        public static List<List<int>> GetBoundaryLoopsForFeatureOrDescendants(Feature feature, int resolution) {
            if (feature == null) return new List<List<int>>();

            if (feature.HasGeometry) {
                return GetBoundaryLoops(feature, resolution);
            }

            var collection = GetCellCollectionForFeatureOrDescendants(feature, resolution);
            if (collection.Set == null || collection.Set.Count == 0) return new List<List<int>>();

            List<List<int>> boundaryLoops = FeatureCompute.ComputeBoundaryLoops(collection);
            collection.Boundary = FeatureCompute.SelectPrimaryBoundaryLoop(boundaryLoops);
            return boundaryLoops;
        }

        /// <summary>
        /// Gets the primary single-loop boundary selection for a geometry feature or a
        /// container feature whose geometry is defined by descendants.
        /// This is an explicit policy layer on top of canonical loop data.
        /// </summary>
        public static List<int> GetPrimaryBoundaryLoopForFeatureOrDescendants(Feature feature, int resolution) {
            if (feature == null) return new List<int>();

            if (feature.HasGeometry) {
                return GetPrimaryBoundaryLoop(feature, resolution);
            }

            List<List<int>> boundaryLoops = GetBoundaryLoopsForFeatureOrDescendants(feature, resolution);
            return FeatureCompute.SelectPrimaryBoundaryLoop(boundaryLoops);
        }
        
        /// <summary>
        /// Gets the cell count for a feature.
        /// </summary>
        public static int GetCellCount(Feature feature, int resolution) {
            return GetCellCollection(feature, resolution).Set.Count;
        }
        
        /// <summary>
        /// Gets the area in km² for a feature.
        /// </summary>
        public static double GetAreaKm2(Feature feature, int resolution) {
            if (feature == null || !feature.HasGeometry) return 0;
            
            var entry = GetOrCreateEntry(feature, resolution);
            
            if (IsDirty(feature.ID, FeatureCacheFlags.Area) || entry.AreaKm2 == 0) {
                int cellCount = GetCellCount(feature, resolution);
                entry.AreaKm2 = FeatureCompute.ComputeAreaKm2(cellCount, resolution);
                ClearDirty(feature.ID, FeatureCacheFlags.Area);
            }
            
            return entry.AreaKm2;
        }
        
        /// <summary>
        /// Gets the material map for a feature.
        /// </summary>
        public static Dictionary<int, MaterialData> GetMaterialMap(Feature feature, int resolution) {
            if (feature == null || !feature.HasGeometry) return new Dictionary<int, MaterialData>();
            
            var cellCollection = GetCellCollection(feature, resolution);
            var entry = GetEntry(feature.ID);
            
            if (IsDirty(feature.ID, FeatureCacheFlags.MaterialMap) || entry.MaterialMap == null) {
                entry.MaterialMap = FeatureCompute.ComputeMaterialMap(feature, cellCollection);
                ClearDirty(feature.ID, FeatureCacheFlags.MaterialMap);
            }

            return entry.MaterialMap;
        }

        /// <summary>
        /// Gets a material map for a feature that may not own geometry directly.
        /// Geometry features use their cached material map; container features merge all
        /// geometry descendants into one map, with later descendants winning on overlap.
        /// </summary>
        public static Dictionary<int, MaterialData> GetMaterialMapForFeatureOrDescendants(Feature feature, int resolution) {
            if (feature == null) return new Dictionary<int, MaterialData>();

            if (feature.HasGeometry) {
                return GetMaterialMap(feature, resolution);
            }

            var aggregated = new Dictionary<int, MaterialData>();
            foreach (var descendant in feature.GetAllDescendants()) {
                if (!descendant.HasGeometry) continue;

                var childMap = GetMaterialMap(descendant, resolution);
                if (childMap == null || childMap.Count == 0) continue;

                foreach (var kvp in childMap) {
                    aggregated[kvp.Key] = kvp.Value;
                }
            }

            return aggregated;
        }
        
        #endregion
        
        #region Dirty Management
        
        /// <summary>
        /// Marks specific data types as dirty for a feature.
        /// </summary>
        public static void MarkDirty(string featureID, FeatureCacheFlags flags) {
            if (string.IsNullOrEmpty(featureID)) return;
            
            if (_dirtyFlags.TryGetValue(featureID, out var existing)) {
                _dirtyFlags[featureID] = existing | flags;
            } else {
                _dirtyFlags[featureID] = flags;
            }
            
            // Cells being dirty implies boundary and area are also dirty
            if ((flags & FeatureCacheFlags.Cells) != 0) {
                _dirtyFlags[featureID] |= FeatureCacheFlags.Boundary | FeatureCacheFlags.Area;
            }
        }
        
        /// <summary>
        /// Marks all data types as dirty for a feature.
        /// </summary>
        public static void MarkAllDirty(string featureID) {
            MarkDirty(featureID, FeatureCacheFlags.All);
        }
        
        /// <summary>
        /// Invalidates all cached data for all features.
        /// Call when resolution changes or on major state changes.
        /// </summary>
        public static void InvalidateAll() {
            _cache.Clear();
            _dirtyFlags.Clear();
        }
        
        /// <summary>
        /// Removes a feature from the cache entirely.
        /// Call when a feature is deleted.
        /// </summary>
        public static void Remove(string featureID) {
            if (string.IsNullOrEmpty(featureID)) return;
            _cache.Remove(featureID);
            _dirtyFlags.Remove(featureID);
        }
        
        #endregion
        
        #region Private Helpers
        
        static FeatureCacheEntry GetOrCreateEntry(Feature feature, int resolution) {
            if (_cache.TryGetValue(feature.ID, out var entry)) {
                // Resolution changed - invalidate this entry
                if (entry.Resolution != resolution) {
                    entry = new FeatureCacheEntry { Resolution = resolution };
                    _cache[feature.ID] = entry;
                    MarkAllDirty(feature.ID);
                }
                return entry;
            }
            
            entry = new FeatureCacheEntry { Resolution = resolution };
            _cache[feature.ID] = entry;
            return entry;
        }
        
        static FeatureCacheEntry GetEntry(string featureID) {
            return _cache.TryGetValue(featureID, out var entry) ? entry : null;
        }
        
        static bool IsDirty(string featureID, FeatureCacheFlags flag) {
            if (!_dirtyFlags.TryGetValue(featureID, out var flags)) return false;
            return (flags & flag) != 0;
        }
        
        static void ClearDirty(string featureID, FeatureCacheFlags flag) {
            if (_dirtyFlags.TryGetValue(featureID, out var flags)) {
                _dirtyFlags[featureID] = flags & ~flag;
            }
        }
        
        #endregion
    }
}
