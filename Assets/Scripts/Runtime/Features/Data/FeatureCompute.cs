using System;
using System.Collections.Generic;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Planet;

namespace Basanos.Runtime.Features.Data {
    
    /// <summary>
    /// Pure computation functions for feature-derived data.
    /// Use directly when cache bypass is needed; otherwise prefer FeatureDataCache accessors.
    /// </summary>
    public static class FeatureCompute {
        
        /// <summary>
        /// Computes the cell collection for a feature from its polygons.
        /// </summary>
        public static CellCollection ComputeCellCollection(Feature feature, int resolution) {
            if (feature == null || !feature.HasGeometry || feature.SphericalPolygons.Count == 0) return new CellCollection(resolution);
            
            var combined = new CellCollection(resolution);
            foreach (var polygon in feature.SphericalPolygons) {
                var partial = CellCollection.FromPolygon(resolution, polygon);
                if (partial != null) combined.Set.UnionWith(partial.Set);
            }
            
            return combined;
        }
        
        /// <summary>
        /// Computes the canonical ordered perimeter loops for a cell collection.
        /// Loop ordering is deterministic and preserves disconnected exterior and hole loops.
        /// </summary>
        public static List<List<int>> ComputeBoundaryLoops(CellCollection cellCollection) {
            if (cellCollection == null) return new List<List<int>>();

            return cellCollection.TraceOrderedBoundaryLoops();
        }

        /// <summary>
        /// Computes canonical contour corridors for a cell collection.
        /// The returned corridors preserve perimeter-loop identity plus shared
        /// source sample indices for downstream border rendering.
        /// </summary>
        public static List<CellCollection.ContourCorridor> ComputeContourCorridors(CellCollection cellCollection) {
            if (cellCollection == null) return new List<CellCollection.ContourCorridor>();

            return cellCollection.TraceFeatureBorderCorridors();
        }

        /// <summary>
        /// Selects the primary single-loop convenience boundary from canonical loop data.
        /// The selection is explicit: pick the first loop from the canonical loop ordering,
        /// which currently prefers larger unique-cell perimeters before stable tie-breakers.
        /// </summary>
        public static List<int> SelectPrimaryBoundaryLoop(IReadOnlyList<List<int>> boundaryLoops) {
            if (boundaryLoops == null || boundaryLoops.Count == 0 || boundaryLoops[0] == null) {
                return new List<int>();
            }

            return new List<int>(boundaryLoops[0]);
        }
        
        /// <summary>
        /// Computes the cell count for a feature.
        /// </summary>
        public static int ComputeCellCount(Feature feature, int resolution) {
            return ComputeCellCollection(feature, resolution).Set.Count;
        }
        
        /// <summary>
        /// Computes the area in km² for a feature based on cell count.
        /// </summary>
        public static double ComputeAreaKm2(int cellCount, int resolution) {
            int totalCells = Dual.NumberOfCells(resolution);
            return cellCount * (Earth.SurfaceAreaKm2 / totalCells);
        }
        
        /// <summary>
        /// Computes the area in km² for a feature.
        /// </summary>
        public static double ComputeAreaKm2(Feature feature, int resolution) {
            if (feature == null || !feature.HasGeometry) return 0;
            int cellCount = ComputeCellCount(feature, resolution);
            return ComputeAreaKm2(cellCount, resolution);
        }
        
        /// <summary>
        /// Computes the material map for a feature from its cell collection.
        /// </summary>
        public static Dictionary<int, MaterialData> ComputeMaterialMap(Feature feature, CellCollection cellCollection) {
            if (feature == null || !feature.HasGeometry) return new Dictionary<int, MaterialData>();
            if (cellCollection == null) return new Dictionary<int, MaterialData>();
            
            var map = new Dictionary<int, MaterialData>();

            foreach (var cellIndex in cellCollection.Set) {
                map[cellIndex] = feature.Type switch {
                    FeatureType.Craton => MaterialData.CreateDefault(CrustalBasementType.Continental, ContinentalKind.Craton),
                    FeatureType.ContinentalCrust => MaterialData.CreateDefault(CrustalBasementType.Continental, ContinentalKind.Generic),
                    FeatureType.OceanicCrust => MaterialData.CreateDefault(CrustalBasementType.Oceanic),
                    _ => throw new Exception($"Cannot build material map for non-geometry feature type: {feature.Type}")
                };
            }

            return map;
        }
        
        /// <summary>
        /// Computes the material map for a feature.
        /// </summary>
        public static Dictionary<int, MaterialData> ComputeMaterialMap(Feature feature, int resolution) {
            var cellCollection = ComputeCellCollection(feature, resolution);
            return ComputeMaterialMap(feature, cellCollection);
        }
    }
}
