using System;
using Basanos.Topology.DualSubdividedIcosahedron;

namespace Basanos.Topology.Runtime.DualSubdividedIcosahedron {
    /// <summary>
    /// Canonical undirected edge key for storage and deduplication.
    /// Invariant: ACell is always less than BCell.
    /// </summary>
    public readonly struct Edge : IEquatable<Edge> {
        /// <summary>The cell with the smaller index.</summary>
        public readonly int ACell;
        
        /// <summary>Index into Dual.Neighbourhood[ACell] pointing to BCell.</summary>
        public readonly int ANeighbourIndex;
        
        /// <summary>The cell with the larger index.</summary>
        public readonly int BCell;
        
        /// <summary>Index into Dual.Neighbourhood[BCell] pointing to ACell.</summary>
        public readonly int BNeighbourIndex;
        
        /// <summary>
        /// Creates a canonical edge key. Caller must ensure ACell less than BCell.
        /// </summary>
        public Edge(int aCell, int aNeighbourIndex, int bCell, int bNeighbourIndex) {
            ACell = aCell;
            ANeighbourIndex = aNeighbourIndex;
            BCell = bCell;
            BNeighbourIndex = bNeighbourIndex;
        }
        
        /// <summary>
        /// Checks if the given cell is the canonical A-side of this edge.
        /// </summary>
        public bool IsCanonicalSide(int cell) => cell == ACell;
        
        public bool Equals(Edge other) => 
            ACell == other.ACell && ANeighbourIndex == other.ANeighbourIndex &&
            BCell == other.BCell && BNeighbourIndex == other.BNeighbourIndex;
        
        public override bool Equals(object obj) => obj is Edge other && Equals(other);
        
        public override int GetHashCode() => HashCode.Combine(ACell, BCell);
        
        public static bool operator ==(Edge left, Edge right) => left.Equals(right);
        public static bool operator !=(Edge left, Edge right) => !left.Equals(right);
        
        public override string ToString() => $"Edge({ACell}[{ANeighbourIndex}] <-> {BCell}[{BNeighbourIndex}])";

        public static bool TryMake(Dual topology, int cell, int neighbourIndex, out Edge edge) {
            int neighbour = topology.Neighbourhood[cell][neighbourIndex];
            int reciprocal = topology.ReciprocalNeighbourhood[cell][neighbourIndex];

            if (reciprocal < 0) {
                edge = default;
                return false;
            }
            
            // cell is A (canonical side)
            if (cell < neighbour) edge = new Edge(cell, neighbourIndex, neighbour, reciprocal);
            // neighbour is A (flip)
            else edge = new Edge(neighbour, reciprocal, cell, neighbourIndex);

            return true;
        }
        
    }
}
