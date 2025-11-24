using System;
using System.Collections.Generic;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.Runtime.Topology;
namespace Basanos.Runtime {
    public struct CellCollection {
        public enum CollectionType {
            Single,
            Growth
        }
        
        public CollectionType Type;
        
        // BASE
        public Vertex Vertex;
        public int? Seed;
        
        // GROWTH
        public (int radius, double randomness)? GrowthOptions;

        public static CellCollection Single(Vertex vertex, int? seed = null) => new CellCollection {
            Type = CollectionType.Single,
            Vertex = vertex,
            Seed = seed
        };
        
        public static CellCollection Growth(Vertex vertex, int radius, double? randomness, int? seed = null) => new CellCollection {
            Type = CollectionType.Growth,
            Vertex = vertex,
            GrowthOptions = (radius, randomness ?? 0.0),
            Seed = seed
        };

        /// <summary>
        /// Compute cells in the collection
        /// </summary>
        public HashSet<int> ComputeCells(DualSubdividedIcosahedronResolution topology) {
            var seed = Seed ?? 1;
            var baseIndex = topology.GetCellByVertex(Vertex).Index;
            
            var cells = new HashSet<int>();
            
            if (Type == CollectionType.Single) cells.Add(baseIndex);
            else if (Type == CollectionType.Growth) {
                if (!GrowthOptions.HasValue) throw new Exception("Growth parameters are not set");

                var set = BarycentricPolygon.GrowSet(topology, new() { baseIndex }, GrowthOptions.Value.radius, new(GrowthOptions.Value.randomness, seed));
                cells.UnionWith(set);
            } else throw new Exception($"Unknown collection type: {Type}");

            return cells;
        }
    }
}
