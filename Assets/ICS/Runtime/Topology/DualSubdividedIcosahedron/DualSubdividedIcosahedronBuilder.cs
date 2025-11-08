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
            
            // Build all cells across all faces
            for (int face = 0; face < 20; face++) {
                BuildCellsOnFace(face, mesh.Frequency, mesh);
            }
            
            return mesh;
        }
        
        /// <summary>
        /// Builds hexasphere cells in a single triangular face
        /// </summary>
        private static void BuildCellsOnFace(int faceID, int frequency, DualSubdividedIcosahedronResolution result) {
            var face = Icosahedron.Faces[faceID];
            
            // Each grid vertex (i,j) becomes a cell center
            for (int i = 0; i <= frequency; i++) {
                for (int j = 0; j <= frequency - i; j++) {
                    int k = frequency - i - j;
                    if (k < 0) continue;
                    
                    Vertex vertex = new Vertex(faceID, new int2(i, j), frequency);
                    var cell = result.GetOrCreateCell(faceID, i, j);

                    var index = result.Primal.GetVertexIndex(faceID, i, j);
                    if (index == -1) throw new Exception("Could not find vertex");
                    
                    cell.Centre = result.Primal.Vertices[index];
                    cell.Boundary = DualSubdividedIcosahedron.GetBoundary(vertex);
                    cell.Neighbourhood = DualSubdividedIcosahedron.GetNeighbourhood(vertex);
                    cell.IsPentagon = cell.Neighbourhood.Count == 5;
                }
            }
        }
        
    }
}
