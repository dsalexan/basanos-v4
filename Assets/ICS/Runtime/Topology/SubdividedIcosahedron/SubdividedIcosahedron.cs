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

        public static List<int2> GetNeighbourhoodOffsets(Vertex vertex) {
            // 1. Prepare the surrounding vertices around vertex
            var offsets = new List<int2> {
                new int2(1, 0),
                //
                new int2(1, -1), // dk = 2
                //
                new int2(0, -1),
                new int2(-1, 0),
                //
                new int2(-1, 1), // dk = 2
                //   
                new int2(0, 1),
            };
            
            // 2. Reduce neighbourhood for corner vertex
            bool isCorner = ((vertex.i == 0 ? 1 : 0) + (vertex.j == 0 ? 1 : 0) + (vertex.k == 0 ? 1 : 0)) == 2;
            if (isCorner) {
                // Determine which offset to remove based on which coordinates are 0
                int indexToRemove = -1;
                            
                if (vertex.i == 0 && vertex.j == 0) {
                    // Can't go in -i and -j direction simultaneously
                    // Find offset with di < 0 and dj < 0
                    for (int idx = 0; idx < offsets.Count; idx++) {
                        var offset = offsets[idx];
                        if (offset.x <= 0 && offset.y <= 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                } else if (vertex.i == 0 && vertex.k == 0) {
                    // k = N - i - j, so if i=0 and k=0, then j=N
                    // Can't go in -i direction when j would exceed N
                    // Invalid offset: di < 0 and dj >= 0 (moving away from valid region)
                    for (int idx = 0; idx < offsets.Count; idx++) {
                        var offset = offsets[idx];
                        if (offset.x <= 0 && offset.y > 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                } else if (vertex.j == 0 && vertex.k == 0) {
                    // k = N - i - j, so if j=0 and k=0, then i=N
                    // Can't go in -j direction when i would exceed N
                    // Invalid offset: dj < 0 and di >= 0
                    for (int idx = 0; idx < offsets.Count; idx++) {
                        var offset = offsets[idx];
                        if (offset.y <= 0 && offset.x > 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                }
                
                if (indexToRemove >= 0) offsets.RemoveAt(indexToRemove);
            }

            return offsets;
        }

        public static List<Vertex> GetNeighbourhood(Vertex vertex) {
            var offsets = GetNeighbourhoodOffsets(vertex);
            return offsets.ConvertAll(offset => vertex.Offset(offset));
        }
        
        /// <summary>
        /// Gets all neighbouring triangles to anchor vertex.
        /// Returns them as OFFSETS for flexibility (also indicating triangle orientation). Just do vertex.Offset(offset.xy) to get the actual vertex.
        /// Returns up to 6 triangles for hexagons, 5 for pentagons.
        /// </summary>
        public static List<int3> GetNeighbouringTriangles(Vertex vertex) {
            // 1. Prepare the surrounding vertices around vertex
            var neighbourhood = new List<int3> {
                new int3(0, 0, 0),
                new int3(0, -1, 1),
                new int3(0, -1, 0),
                new int3(-1, -1, 1),
                new int3(-1, 0, 0),
                new int3(-1, 0, 1),
            };

            // 2. Reduce neighbourhood for corner vertex
            bool isCorner = ((vertex.i == 0 ? 1 : 0) + (vertex.j == 0 ? 1 : 0) + (vertex.k == 0 ? 1 : 0)) == 2;
            if (isCorner) {
                // Determine which offset to remove based on which coordinates are 0
                int indexToRemove = -1;
                            
                if (vertex.i == 0 && vertex.j == 0) {
                    // Can't go in -i and -j direction simultaneously
                    // Find offset with di < 0 and dj < 0
                    for (int idx = 0; idx < neighbourhood.Count; idx++) {
                        var offset = neighbourhood[idx];
                        if (offset.x < 0 && offset.y < 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                } else if (vertex.i == 0 && vertex.k == 0) {
                    // k = N - i - j, so if i=0 and k=0, then j=N
                    // Can't go in -i direction when j would exceed N
                    // Invalid offset: di < 0 and dj > 0 (moving away from valid region)
                    for (int idx = 0; idx < neighbourhood.Count; idx++) {
                        var offset = neighbourhood[idx];
                        if (offset.x < 0 && offset.y >= 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                } else if (vertex.j == 0 && vertex.k == 0) {
                    // k = N - i - j, so if j=0 and k=0, then i=N
                    // Can't go in -j direction when i would exceed N
                    // Invalid offset: dj < 0 and di > 0
                    for (int idx = 0; idx < neighbourhood.Count; idx++) {
                        var offset = neighbourhood[idx];
                        if (offset.y < 0 && offset.x >= 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                }
                
                if (indexToRemove >= 0) neighbourhood.RemoveAt(indexToRemove);
            }

            return neighbourhood;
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

        /// <summary>
        /// For each cartesian point, finds the triangle it belongs to and returns that triangle along with its centroid.
        /// </summary>
        /// <param name="cartesianPoints">Normalized direction vectors on the sphere.</param>
        /// <param name="resolution">Mesh resolution.</param>
        /// <param name="radius">Sphere radius for centroid positioning.</param>
        /// <returns>List of (Triangle, centroid) pairs corresponding to each input point.</returns>
        public static List<(Triangle triangle, Double3 centroid)> GetCentroidsForPoints(List<Double3> cartesianPoints, int resolution) {
            EnsureResolution(resolution);
            
            var results = new List<(Triangle, Double3)>(cartesianPoints.Count);
            
            foreach (var point in cartesianPoints) {
                // Find which triangle contains this point
                var triangle = DirectionToTriangle(point, resolution);
                
                // Get the centroid of that triangle
                var centroid = GetCentroid(triangle, 1f);
                
                results.Add((triangle, centroid));
            }
            
            return results;
        }

        public static List<Triangle> GetTriangleNeighbourhood(Triangle triangle) {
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
