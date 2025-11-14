using System.Collections.Generic;
using Basanos.ICS.Runtime.SubdividedIcosahedron;

namespace Basanos.ICS.Runtime.DualSubdividedIcosahedron {
    public class DualSubdividedIcosahedronResolution {
        public MeshResolution Primal { get; }
        
        public int Resolution => Primal.Resolution;
        public int Frequency => Primal.Frequency;
        
        /// <summary>
        /// Array of cells indexed by primal vertex index.
        /// Each primal vertex corresponds to exactly one dual cell.
        /// </summary>
        public readonly Cell[] Cells;

        public readonly int[][] Neighbourhood;

        public DualSubdividedIcosahedronResolution(MeshResolution primal) {
            Primal = primal;
            Cells = new Cell[primal.Vertices.Length];
            Neighbourhood = new int[primal.Vertices.Length][];
        }

        /// <summary>
        /// Gets the cell corresponding to the specified primal vertex index.
        /// </summary>
        public Cell GetCell(int vertexIndex) => Cells[vertexIndex];

        /// <summary>
        /// Gets the cell at the specified face coordinates by looking up the vertex index first.
        /// </summary>
        public Cell GetCellByCoordinates(int face, int i, int j) {
            int vertexIndex = Primal.GetVertexIndex(face, i, j);
            if (vertexIndex == -1) return null;
            return Cells[vertexIndex];
        }
        
        public Cell GetCellByVertex(Vertex vertex) => GetCellByCoordinates(vertex.Face, vertex.i, vertex.j);
    }
}
