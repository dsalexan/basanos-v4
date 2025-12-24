using System;
using System.Collections.Generic;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.SubdividedIcosahedron;

namespace Basanos.Runtime.Planet {
    public struct CellRegionSpec {
        public enum RegionMode {
            Single,
            Growth
        }
        
        public RegionMode Mode;
        
        // BASE
        public Vertex Vertex;
        public int? Seed;
        
        // GROWTH
        public (int radius, double randomness)? GrowthOptions;

        public static CellRegionSpec Single(Vertex vertex, int? seed = null) => new CellRegionSpec {
            Mode = RegionMode.Single,
            Vertex = vertex,
            Seed = seed
        };
        
        public static CellRegionSpec Growth(Vertex vertex, int radius, double? randomness, int? seed = null) => new CellRegionSpec {
            Mode = RegionMode.Growth,
            Vertex = vertex,
            GrowthOptions = (radius, randomness ?? 0.0),
            Seed = seed
        };

        /// <summary>
        /// Builds the set of cell indices that define this region
        /// </summary>
        public HashSet<int> BuildRegion(Dual topology) {
            if (topology == null) throw new ArgumentNullException(nameof(topology));
            
            var seed = Seed ?? 1;
            var baseIndex = topology.GetCellByVertex(Vertex).Index;
            
            switch (Mode) {
                case RegionMode.Single:
                    return new HashSet<int> { baseIndex };

                case RegionMode.Growth:
                    if (!GrowthOptions.HasValue)
                        throw new InvalidOperationException("GrowthOptions must be set for Growth mode.");

                    var (radius, randomness) = GrowthOptions.Value;
                    var collection = new CellCollection(topology, baseIndex);
                    var grownSet = collection.Grow(radius, new(CellCollection.FrontierType.Noise, (float)randomness, seed));
                    return new HashSet<int>(grownSet);

                default:
                    throw new InvalidOperationException($"Unsupported region mode: {Mode}");
            }
        }
    }
}
