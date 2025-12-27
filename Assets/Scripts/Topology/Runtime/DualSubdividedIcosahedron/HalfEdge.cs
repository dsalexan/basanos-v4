using System;
using Basanos.Topology.DualSubdividedIcosahedron;

namespace Basanos.Topology.Runtime.DualSubdividedIcosahedron {
    /// <summary>
    /// A directed half-edge from a cell to one of its neighbors.
    /// Each undirected edge is represented by two half-edges (twins) pointing in opposite directions.
    /// </summary>
    public readonly struct HalfEdge : IEquatable<HalfEdge> {
        /// <summary>The source cell of this directed half-edge.</summary>
        public readonly int Cell;
        
        /// <summary>Index into Dual.Neighbourhood[Cell] pointing to the neighbor.</summary>
        public readonly int NeighbourIndex;
        
        /// <summary>
        /// Creates a half-edge from a cell to its neighbor at the given index.
        /// </summary>
        public HalfEdge(int cell, int neighbourIndex) {
            Cell = cell;
            NeighbourIndex = neighbourIndex;
        }
        
        /// <summary>
        /// Gets the destination cell (neighbor) of this half-edge.
        /// </summary>
        public int GetNeighbour(Dual topology) => topology.Neighbourhood[Cell][NeighbourIndex];
        
        /// <summary>
        /// Gets the twin half-edge (pointing in the opposite direction).
        /// </summary>
        public HalfEdge GetTwin(Dual topology) {
            int neighbour = topology.Neighbourhood[Cell][NeighbourIndex];
            int reciprocal = topology.ReciprocalNeighbourhood[Cell][NeighbourIndex];
            return new HalfEdge(neighbour, reciprocal);
        }
        
        /// <summary>
        /// Checks if this half-edge is the canonical side (Cell less than Neighbour).
        /// Useful for deduplication when iterating both half-edges of an undirected edge.
        /// </summary>
        public bool IsCanonicalSide(Dual topology) => Cell < GetNeighbour(topology);
        
        public bool Equals(HalfEdge other) => Cell == other.Cell && NeighbourIndex == other.NeighbourIndex;
        
        public override bool Equals(object obj) => obj is HalfEdge other && Equals(other);
        
        public override int GetHashCode() => HashCode.Combine(Cell, NeighbourIndex);
        
        public static bool operator ==(HalfEdge left, HalfEdge right) => left.Equals(right);
        public static bool operator !=(HalfEdge left, HalfEdge right) => !left.Equals(right);
        
        public override string ToString() => $"HalfEdge({Cell}[{NeighbourIndex}])";
    }
}
