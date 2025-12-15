using System;
using System.Collections.Generic;
using Basanos.Topology.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Unity.Mathematics;

namespace Basanos.Topology.DualSubdividedIcosahedron {
    public class Builder {
        #region Cache
        
        private static readonly Dictionary<int, Dual> Caches = new Dictionary<int, Dual>();

        public static void ClearCaches() => Caches.Clear();
        
        public static Dual GetOrBuild(int resolution) {
            if (Caches.TryGetValue(resolution, out var cached)) return cached;
            
            var primal = SubdividedIcosahedron.Builder.GetOrBuild(resolution);
            var mesh = Build(primal);
            Caches[resolution] = mesh;
            return mesh;
        }
        
        #endregion

        #region Build
        
        public static Dual Build(Primal primal) {
            var dual = new Dual(primal);
            
            // Build all cells by iterating over unique primal vertices
            // This avoids creating duplicate cells for vertices on face boundaries
            foreach (var kvp in primal.VertexToCoordinates) {
                int vertexIndex = kvp.Key.index;
                int face = kvp.Key.face;
                (int i, int j) = kvp.Value;
                
                Vertex vertex = new Vertex(face, new int2(i, j), dual.Frequency);
                Double3 centre = primal.Vertices[vertexIndex].normalized;
                var (e1, e2) = Cell.ComputeOrthonormalBasis(centre);
                
                var cell = new Cell {
                    Index = vertexIndex,
                    Vertex = vertex,
                    Centre = centre,
                    Boundary = dual.GetBoundary(vertex),
                    Neighbourhood = dual.GetNeighbourhood(vertex),
                    E1 = e1,
                    E2 = e2
                };
                cell.IsPentagon = cell.Neighbourhood.Count == 5;
                
                dual.Cells[vertexIndex] = cell;
                dual.Neighbourhood[vertexIndex] = new int[cell.Neighbourhood.Count];
            }

            for (int i = 0; i < dual.Cells.Length; i++) {
                var neighbourhood = dual.Cells[i].Neighbourhood;
                
                for (int j = 0; j < neighbourhood.Count; j++) {
                    var vertex = neighbourhood[j];
                    var cell = dual.GetCellByVertex(vertex);
                    var vertexIndex = cell.Index;
                    dual.Neighbourhood[i][j] = vertexIndex;
                }
            }
            
            return dual;
        }
        
        #endregion
    }
}
