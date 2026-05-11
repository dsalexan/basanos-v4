using System;

namespace Basanos.Runtime.Planet.Coloring {
    public enum GridColorSurfaceKind : byte {
        CellFill = 0,
        DirectedEdgeBand = 1
    }

    /// <summary>
    /// Topology-addressed location for a shared grid-color surface sample.
    /// Cell fills use only CellIndex; directed edge bands also specify edge slot and band index.
    /// </summary>
    public readonly struct GridColorSurfaceAddress : IEquatable<GridColorSurfaceAddress> {
        public GridColorSurfaceAddress(
            GridColorSurfaceKind kind,
            int cellIndex,
            int directedEdgeSlot = -1,
            int bandIndex = -1) {
            Kind = kind;
            CellIndex = cellIndex;
            DirectedEdgeSlot = directedEdgeSlot;
            BandIndex = bandIndex;
        }

        public GridColorSurfaceKind Kind { get; }
        public int CellIndex { get; }
        public int DirectedEdgeSlot { get; }
        public int BandIndex { get; }

        public static GridColorSurfaceAddress ForCellFill(int cellIndex) {
            return new GridColorSurfaceAddress(GridColorSurfaceKind.CellFill, cellIndex);
        }

        public static GridColorSurfaceAddress ForDirectedEdgeBand(int cellIndex, int directedEdgeSlot, int bandIndex) {
            return new GridColorSurfaceAddress(
                GridColorSurfaceKind.DirectedEdgeBand,
                cellIndex,
                directedEdgeSlot,
                bandIndex);
        }

        public bool Equals(GridColorSurfaceAddress other) {
            return Kind == other.Kind &&
                CellIndex == other.CellIndex &&
                DirectedEdgeSlot == other.DirectedEdgeSlot &&
                BandIndex == other.BandIndex;
        }

        public override bool Equals(object obj) {
            return obj is GridColorSurfaceAddress other && Equals(other);
        }

        public override int GetHashCode() {
            return HashCode.Combine((int)Kind, CellIndex, DirectedEdgeSlot, BandIndex);
        }
    }
}
