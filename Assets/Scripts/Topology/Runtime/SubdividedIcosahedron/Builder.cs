using System.Collections.Generic;
using Basanos.Topology.Icosahedron;
using Basanos.Utilities.Mathematics;
using Unity.Mathematics;
using UnityEngine;

namespace Basanos.Topology.SubdividedIcosahedron {
    public class Builder {
        #region Cache
        
        private static readonly Dictionary<int, Primal> Caches = new Dictionary<int, Primal>();
        
        public static void ClearCaches() => Caches.Clear();
        
        public static Primal GetOrBuild(int resolution) {
            if (Caches.TryGetValue(resolution, out var cached)) return cached;
            
            var mesh = Build(resolution);
            Caches[resolution] = mesh;
            return mesh;
        }
        
        #endregion

        #region Build
        
        private static int GetOrCreateVertex(Double3 pos, List<Double3> vertices, Dictionary<Vector3Int, int> positionToIndex) {
            // Quantize position for deduplication (to handle floating point precision)
            const int PRECISION = 100000;
            var key = new Vector3Int(
                Mathf.RoundToInt((float)pos.x * PRECISION),
                Mathf.RoundToInt((float)pos.y * PRECISION),
                Mathf.RoundToInt((float)pos.z * PRECISION)
            );
            
            if (positionToIndex.TryGetValue(key, out int existing)) return existing;
            
            int newIndex = vertices.Count;
            vertices.Add(pos);
            positionToIndex[key] = newIndex;
            
            return newIndex;
        }

        private static void BuildFace(
            Face face,
            int Frequency,
            List<Double3> vertices,
            List<int> triangles,
            List<int> corners,
            Dictionary<(int, int, int), int> vertexLookup,
            Dictionary<(int, int), (int, int)> reverseVertexLookup,
            Dictionary<int, List<int>> faceLookup,
            Dictionary<Vector3Int, int> positionToIndex) {
            // Generate all vertices for this face's grid
            for (int i = 0; i <= Frequency; i++) {
                for (int j = 0; j <= Frequency - i; j++) {
                    int k = Frequency - i - j;
                    if (k < 0) continue;
                    
                    // Compute cartesian position on unit sphere
                    // NOTE: This is not in a function to disincentivize computing the cartesian of a vertex often (it is better to fetch from the primal)
                    var bary = new Barycentric(i, j, Frequency);
                    Double3 pos;
                    (double u, double v, double w) = bary.ToDouble3();
                    pos = u * face.A + v * face.B + w * face.C;
                    pos = pos.normalized; // Project to unit sphere
                    
                    // Check if this vertex already exists (edge sharing)
                    int vertIndex = GetOrCreateVertex(pos, vertices, positionToIndex);
                    
                    // Store lookup
                    vertexLookup[(face.ID, i, j)] = vertIndex;
                    reverseVertexLookup[(face.ID, vertIndex)] = (i, j);
                    
                    var listOfFaces = faceLookup.GetValueOrDefault(vertIndex, new List<int>());
                    if (!listOfFaces.Contains(face.ID)) listOfFaces.Add(face.ID);
                    faceLookup[vertIndex] = listOfFaces;
                    
                    if ((i == 0 || j == 0) && !corners.Contains(vertIndex)) corners.Add(vertIndex); 
                }
            }
            
            // Generate triangles for this face
            // Each quad in the grid becomes 2 triangles
            for (int i = 0; i < Frequency; i++) {
                for (int j = 0; j < Frequency - i; j++) {
                    int k = Frequency - i - j;
                    if (k <= 0) continue;
                    
                    // Get the 4 corners of the quad (some quads are triangles at edges)
                    int v00 = vertexLookup[(face.ID, i, j)];
                    int v10 = vertexLookup[(face.ID, i + 1, j)];
                    int v01 = vertexLookup[(face.ID, i, j + 1)];
                    
                    // First triangle: (i,j) -> (i+1,j) -> (i,j+1)
                    triangles.Add(v00);
                    triangles.Add(v10);
                    triangles.Add(v01);
                    
                    // Second triangle (if not at edge): (i+1,j) -> (i+1,j+1) -> (i,j+1)
                    if (k > 1) {
                        int v11 = vertexLookup[(face.ID, i + 1, j + 1)];
                        triangles.Add(v10);
                        triangles.Add(v11);
                        triangles.Add(v01);
                    }
                }
            }
        }

        public static Primal Build(int resolution) {
            var mesh = new Primal(resolution);
            
            var vertices = new List<Double3>();
            var triangles = new List<int>();
            var corners = new List<int>();
            var vertexLookup = new Dictionary<(int, int, int), int>();
            var reverseVertexLookup = new Dictionary<(int, int), (int, int)>();
            var faceLookup = new Dictionary<int, List<int>>();
            
            // For vertex deduplication across face edges
            var positionToIndex = new Dictionary<Vector3Int, int>();
            
            // Index icosahedron vertices
            for (int i = 0; i < Icosahedron.Icosahedron.Vertices.Length; i++) {
                Double3 pos = Icosahedron.Icosahedron.Vertices[i];
                int vertIndex = GetOrCreateVertex(pos, vertices, positionToIndex);
            }
            
            // Build all 20 faces
            for (int faceIdx = 0; faceIdx < 20; faceIdx++) {
                var face = Icosahedron.Icosahedron.Faces[faceIdx];
                BuildFace(face, mesh.Frequency, vertices, triangles, corners, vertexLookup, reverseVertexLookup, faceLookup, positionToIndex);
            }
            
            mesh.SetMeshData(vertices.ToArray(), triangles.ToArray(), corners, vertexLookup, reverseVertexLookup, faceLookup);
            
            return mesh;
        }
        
        #endregion
    }
}

