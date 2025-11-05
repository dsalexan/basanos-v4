using System.Collections.Generic;
using Basanos.ICS.Runtime.SubdividedIcosahedron;

namespace Basanos.ICS.Runtime.DualSubdividedIcosahedron {
    public class DualSubdividedIcosahedronResolution {
        public MeshResolution Primal { get; }
        
        public int Resolution => Primal.Resolution;
        public int Frequency => Primal.Frequency;
        
        // Internal: Maps (face, i, j) to cell data
        //           Looks like a map vertex -> cell (which makes sense, since every vertex in a icosahedron maps to a face here)
        public readonly Dictionary<(int face, int i, int j), Cell> Cells;

        public DualSubdividedIcosahedronResolution(MeshResolution primal) {
            Primal = primal;
            Cells = new Dictionary<(int, int, int), Cell>();
        }

        /// <summary>
        /// Gets or creates cell data for the specified face and coordinates.
        /// </summary>
        public Cell GetOrCreateCell(int face, int i, int j) {
            var key = (face, i, j);
            if (Cells.TryGetValue(key, out var cell)) return cell;
            
            cell = new Cell();
            Cells[key] = cell;
            return cell;
        }
    }
}
