using System;
using Basanos.Topology.DualSubdividedIcosahedron;

namespace Basanos.Runtime.Features.Kinematics.Analysis.TectonicFailure {
    #region EdgeRef
    
    /// <summary>
    /// Directed edge reference for visualization and UI queries.
    /// Identifies an edge from the perspective of a specific cell.
    /// </summary>
    public readonly struct EdgeRef : IEquatable<EdgeRef> {
        /// <summary>The cell from which this edge originates.</summary>
        public readonly int Cell;
        
        /// <summary>Index into Dual.Neighbourhood[Cell] pointing to the neighbour.</summary>
        public readonly int NeighbourIndex;
        
        /// <summary>
        /// Creates a new directed edge reference.
        /// </summary>
        public EdgeRef(int cell, int neighbourIndex) {
            Cell = cell;
            NeighbourIndex = neighbourIndex;
        }
        
        /// <summary>
        /// Gets the neighbour cell index using the provided Dual mesh.
        /// </summary>
        public int GetNeighbourCell(Dual dual) => dual.Neighbourhood[Cell][NeighbourIndex];
        
        public bool Equals(EdgeRef other) => Cell == other.Cell && NeighbourIndex == other.NeighbourIndex;
        public override bool Equals(object obj) => obj is EdgeRef other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Cell, NeighbourIndex);
        public static bool operator ==(EdgeRef left, EdgeRef right) => left.Equals(right);
        public static bool operator !=(EdgeRef left, EdgeRef right) => !left.Equals(right);
        
        public override string ToString() => $"EdgeRef({Cell}, {NeighbourIndex})";
    }
    
    #endregion
    
    #region CanonicalEdgeKey
    
    /// <summary>
    /// Canonical undirected edge key for storage and deduplication.
    /// Invariant: ACell is always less than BCell.
    /// </summary>
    public readonly struct CanonicalEdgeKey : IEquatable<CanonicalEdgeKey> {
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
        public CanonicalEdgeKey(int aCell, int aNeighbourIndex, int bCell, int bNeighbourIndex) {
            ACell = aCell;
            ANeighbourIndex = aNeighbourIndex;
            BCell = bCell;
            BNeighbourIndex = bNeighbourIndex;
        }
        
        /// <summary>
        /// Gets the EdgeRef from the A-side (canonical side).
        /// </summary>
        public EdgeRef GetARef() => new EdgeRef(ACell, ANeighbourIndex);
        
        /// <summary>
        /// Gets the EdgeRef from the B-side.
        /// </summary>
        public EdgeRef GetBRef() => new EdgeRef(BCell, BNeighbourIndex);
        
        /// <summary>
        /// Checks if the given cell is the canonical A-side of this edge.
        /// </summary>
        public bool IsCanonicalSide(int cell) => cell == ACell;
        
        public bool Equals(CanonicalEdgeKey other) => 
            ACell == other.ACell && ANeighbourIndex == other.ANeighbourIndex &&
            BCell == other.BCell && BNeighbourIndex == other.BNeighbourIndex;
        
        public override bool Equals(object obj) => obj is CanonicalEdgeKey other && Equals(other);
        
        public override int GetHashCode() => HashCode.Combine(ACell, BCell);
        
        public static bool operator ==(CanonicalEdgeKey left, CanonicalEdgeKey right) => left.Equals(right);
        public static bool operator !=(CanonicalEdgeKey left, CanonicalEdgeKey right) => !left.Equals(right);
        
        public override string ToString() => $"Edge({ACell}[{ANeighbourIndex}] <-> {BCell}[{BNeighbourIndex}])";
    }
    
    #endregion
}

