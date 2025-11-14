using System.Collections.Generic;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.SubdividedIcosahedron;

namespace Basanos.ICS.Runtime.DualSubdividedIcosahedron {
    public sealed class Cell {
        // Cached information for a cell in the dual of a subdivided icosahedron (colloquially a hexasphere)
        public int Index;
        public Vertex Vertex;
        public Double3 Centre;
        public List<Double3> Boundary;
        public List<Vertex> Neighbourhood;
        public bool IsPentagon;

        public Cell() {
            Boundary = new List<Double3>();
            Neighbourhood = new List<Vertex>();
        }
    }
}
