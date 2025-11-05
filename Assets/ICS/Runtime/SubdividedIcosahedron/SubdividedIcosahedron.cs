using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.Core;
using Basanos.ICS.Runtime.Shared;
using Unity.Mathematics;
using UnityEngine;

namespace Basanos.ICS.Runtime.SubdividedIcosahedron {
    public static class SubdividedIcosahedron {
        /// <summary>
        /// Ensure that the specified resolution is built
        /// </summary>
        public static MeshResolution EnsureResolution(int resolution) {
            return SubdividedIcosahedronBuilder.GetOrBuild(resolution);
        }
        
        // ===============================================================================================
        // CARTESIAN
        // ===============================================================================================
        
        /// <summary>
        /// Convert a direction vector to a triangle on the subdivided icosahedron
        /// </summary>
        public static Triangle DirectionToTriangle(Double3 direction, int resolution) {
            EnsureResolution(resolution);

            var face = Icosahedron.PickFace(direction);
            var bary = face.ToBarycentric(direction);
            
            int frequency = 1 << resolution;
            var triangle = Triangle.FromBarycentric(face.ID, bary, frequency);

            return triangle;
        }
        
        // ===============================================================================================
        // VERTEX
        // ===============================================================================================

        /// <summary>
        /// Get safe coordinates in the grid, handling cross-face mapping.
        /// Normalizes vertices that may have negative or out-of-bounds coordinates.
        /// </summary>
        public static Vertex GetSafe(Vertex vertex) {
            // Use Offset(0, 0) to normalize coordinates through the incremental edge-crossing algorithm
            return vertex.Offset(0, 0);
        }

        /// <summary>
        /// Get the cartesian position of a vertex, handling cross-face mapping.
        /// Uses cached positions from built resolution for efficiency.
        /// </summary>
        public static Double3 GetCartesianSafe(Vertex vertex) {
            Vertex safe = GetSafe(vertex);
            
            // Try to get from cache first
            var meshRes = SubdividedIcosahedronBuilder.GetOrBuild(safe.Resolution);
            int index = meshRes.GetVertexIndex(safe.Face, safe.i, safe.j);
            if (index >= 0) return meshRes.Vertices[index];
            
            // Fallback to computation if not in cache
            // return ComputeCartesian(safe);
            throw new Exception("Vertex not found in cache");
        }

        /// <summary>
        /// Computes the cartesian position of a grid vertex on a face.
        /// </summary>
        public static Double3 ComputeCartesian(Vertex vertex) {
            Face face = Icosahedron.Faces[vertex.Face];
            
            // Barycentric interpolation
            if (vertex.Frequency == 0) return face.A;
            (double u, double v, double w) = vertex.Coordinates.ToDouble3();
            Double3 pos = u * face.A + v * face.B + w * face.C;
            
            // Project to unit sphere
            return pos.normalized;
        }
        
        /// <summary>
        /// Gets all triangles in the grid quads that touch the given vertex.
        /// Returns up to 6 triangles for hexagons, 5 for pentagons.
        /// </summary>
        public static List<Triangle> GetSurroundingTriangles(Vertex vertex) {
            List<Triangle> triangles = new List<Triangle>();
            
            // Vertex at (i,j) is the corner of these quads and their triangles:
            var quadsAndTris = new (int i, int j, byte r)[] {
                (vertex.i,     vertex.j,     0), // This quad's triangle 0: (i,j) -> (i+1,j) -> (i,j+1)
                (vertex.i - 1, vertex.j,     0), // Left quad's triangle 0: (i-1,j) -> (i,j) -> (i-1,j+1)
                (vertex.i - 1, vertex.j,     1), // Left quad's triangle 1: (i,j) -> (i,j+1) -> (i-1,j+1)
                (vertex.i,     vertex.j - 1, 0), // Bottom quad's triangle 0: (i,j-1) -> (i+1,j-1) -> (i,j)
                (vertex.i,     vertex.j - 1, 1), // Bottom quad's triangle 1: (i+1,j-1) -> (i+1,j) -> (i,j)
                (vertex.i - 1, vertex.j - 1, 1), // Bottom-left quad's triangle 1: (i,j-1) -> (i,j) -> (i-1,j)
            };
            
            int frequency = vertex.Frequency;
            foreach (var (qi, qj, sub) in quadsAndTris) {
                int qk = frequency - qi - qj;
                if (qi >= 0 && qj >= 0 && qk > 0) {
                    // Check if this triangle actually exists
                    if (qk > 1 || sub == 0)
                        triangles.Add(new Triangle(vertex.Resolution, vertex.Face, qi, qj, sub));
                }
            }

            return triangles;
        }
        
        // ===============================================================================================
        // TRIANGLE
        // ===============================================================================================
        
        /// <summary>
        /// Get the cartesian vertices of a triangle
        /// </summary>
        public static Double3[] GetVertices(Triangle triangle, double radius) {
            // Get vertex coordinates
            Vertex[] vertices = triangle.GetVertices();

            // Convert to world positions using grid coordinates
            return vertices.ToList().ConvertAll(vertex => GetCartesianSafe(vertex) * radius).ToArray();
        }

        /// <summary>
        /// Get a normal vector of a triangle
        /// </summary>
        public static Double3 GetNormal(Triangle triangle) {
            var vertices = GetVertices(triangle, 1d);
            return ((vertices[0] + vertices[1] + vertices[2]) / 3d).normalized;
        }

        /// <summary>
        /// Get centroid of a triangle
        /// </summary>
        public static Double3 GetCentroid(Triangle triangle, double radius) => GetNormal(triangle) * radius;

        public static List<Triangle> GetNeighbourhood(Triangle triangle) {
            List<Triangle> triangles = new List<Triangle>();

            if (triangle.Resolution == 0) {
                Face face = Icosahedron.Faces[triangle.Face];
                
                // (0,0) === (0,0,1), which would put the coordinate as face.C
                // so the "first neighbour" (i.e. the neighbour at the side of (0,0)) would be N2
                
                triangles.Add(new Triangle(triangle.Resolution, face.N2, 0, 0, 0));
                triangles.Add(new Triangle(triangle.Resolution, face.N0, 0, 0, 0));
                triangles.Add(new Triangle(triangle.Resolution, face.N1, 0, 0, 0));

                return triangles;
            }
            
            // Get the three edges and find triangles across them
            
            //     Triangle 0: (i,j) -> (i+1,j) -> (i,j+1)
            //     Edge 0: (i,j) -> (i+1,j) borders quad (i, j-1) triangle 1
            //     Edge 1: (i+1,j) -> (i,j+1) is internal - triangle 1 of same quad
            //     Edge 2: (i,j+1) -> (i,j) borders quad (i-1, j) triangle 0
            int3[] neighbourhood = new[] {
                new int3(0, -1, 1),
                new int3(0, 0, 1),
                new int3(-1, 0, 0),
            };
            
            if (triangle.r == 1) {
                //  Triangle 1: (i+1,j) -> (i+1,j+1) -> (i,j+1)
                //  Edge 0: (i+1,j) -> (i+1,j+1) borders quad (i+1, j) triangle 0
                //  Edge 1: (i+1,j+1) -> (i,j+1) borders quad (i, j+1) triangle 0
                //  Edge 2: (i,j+1) -> (i+1,j) is internal - triangle 0 of same quad
                neighbourhood = new[] {
                    new int3(+1, 0, 0),
                    new int3(0, +1, 0),
                    new int3(0, 0, 0),
                };
            }

            foreach (var offsetAndOrientation in neighbourhood) {
                int2 offset = offsetAndOrientation.xy;
                byte subIndex = (byte)offsetAndOrientation.z;

                Vertex safe = triangle.Vertex().Offset(offset);
                triangles.Add(Triangle.AtVertex(safe, subIndex));

                break;
            }

            return triangles;
        }
    }
}
