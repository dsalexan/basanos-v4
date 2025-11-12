using System;
using System.Collections.Generic;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;

namespace Basanos.ICS.Runtime.DualSubdividedIcosahedron {
    public class DualSubdividedIcosahedronBuilder {
        private static readonly Dictionary<int, DualSubdividedIcosahedronResolution> Caches = new Dictionary<int, DualSubdividedIcosahedronResolution>();

        public static void ClearCaches() => Caches.Clear();
        
        public static DualSubdividedIcosahedronResolution GetOrBuild(int resolution) {
            if (Caches.TryGetValue(resolution, out var cached)) return cached;
            
            var primal = SubdividedIcosahedronBuilder.GetOrBuild(resolution);
            var mesh = Build(primal);
            Caches[resolution] = mesh;
            return mesh;
        }
        
        //

        public static DualSubdividedIcosahedronResolution Build(MeshResolution primal) {
            var mesh = new DualSubdividedIcosahedronResolution(primal);
            
            // Build all cells by iterating over unique primal vertices
            // This avoids creating duplicate cells for vertices on face boundaries
            foreach (var kvp in primal.VertexToCoordinates) {
                int vertexIndex = kvp.Key.index;
                int face = kvp.Key.face;
                (int i, int j) = kvp.Value;
                
                Vertex vertex = new Vertex(face, new int2(i, j), mesh.Frequency);
                var cell = new Cell {
                    Centre = primal.Vertices[vertexIndex],
                    Boundary = DualSubdividedIcosahedron.GetBoundary(vertex),
                    Neighbourhood = DualSubdividedIcosahedron.GetNeighbourhood(vertex)
                };
                cell.IsPentagon = cell.Neighbourhood.Count == 5;
                
                mesh.Cells[vertexIndex] = cell;
            }
            
            return mesh;
        }
        
    }
}
