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
        public List<int> Boundary;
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
        /// Gets the boundary cells for a feature.
        /// </summary>
        public static List<int> GetBoundary(Feature feature, int resolution) {
            if (feature == null || !feature.HasGeometry) return new List<int>();
            
            // Boundary depends on cells, so ensure cells are computed first
            var cellCollection = GetCellCollection(feature, resolution);
            var entry = GetEntry(feature.ID);
            
            if (IsDirty(feature.ID, FeatureCacheFlags.Boundary) || entry.Boundary == null) {
                entry.Boundary = FeatureCompute.ComputeBoundary(cellCollection);
                ClearDirty(feature.ID, FeatureCacheFlags.Boundary);
            }
            
            return entry.Boundary;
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
