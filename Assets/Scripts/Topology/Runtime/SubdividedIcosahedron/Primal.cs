using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Topology.Icosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using Unity.Mathematics;
using UnityEngine;
namespace Basanos.Topology.Runtime.SubdividedIcosahedron {
    public sealed class Primal {
        #region Properties
        
        public int Resolution { get; }
        public int Frequency { get; }
        
        public Double3[] Vertices { get; private set; }
        public Double3[] Normals { get; private set; }
        public int[] Triangles { get; private set; } // CCW winding
        
        public readonly Dictionary<int, List<int>> VertexToFaces;
        
        public readonly Dictionary<(int face, int i, int j), int> CoordinatesToVertex;
        public readonly Dictionary<(int face, int index), (int i, int j)> VertexToCoordinates;
        
        #endregion

        #region Constructor
        
        public Primal(int resolution) {
            Resolution = resolution;
            Frequency = 1 << resolution;
            
            VertexToFaces = new Dictionary<int, List<int>>();
            
            CoordinatesToVertex = new Dictionary<(int, int, int), int>();
            VertexToCoordinates = new Dictionary<(int, int), (int, int)>();
        }
        
        #endregion


        #region Counts

        public static int NumberOfVertices(int resolution) => (10 * (1 << (2 * resolution))) + 2;
        public static int NumberOfEdges(int resolution) => 30 * (1 << (2 * resolution));
        public static int NumberOfTriangles(int resolution) => 20 * (1 << (2 * resolution));

        #endregion

        
        #region Mesh
        
        internal void SetMeshData(Double3[] vertices, int[] triangles, List<int> corners, Dictionary<(int, int, int), int> vertexLookup, Dictionary<(int, int), (int, int)> reverseVertexLookup, Dictionary<int, List<int>> faceLookup) {
            Vertices = vertices;
            Triangles = triangles;
            Normals = vertices; // For unit sphere, normals = positions
            
            VertexToFaces.Clear();
            foreach (var kvp in faceLookup) VertexToFaces[kvp.Key] = kvp.Value;
            
            CoordinatesToVertex.Clear();
            foreach (var kvp in vertexLookup) CoordinatesToVertex[kvp.Key] = kvp.Value;

            VertexToCoordinates.Clear();
            foreach (var kvp in reverseVertexLookup) VertexToCoordinates[kvp.Key] = kvp.Value;
        }
        
        /// <summary>
        /// Creates a Unity Mesh from this resolution data.
        /// </summary>
        public Mesh ToMesh(float radius = 1f) {
            var mesh = new Mesh();
            mesh.name = $"Mesh_R{Resolution}_F{Frequency}";
            
            // Convert Double3[] to Vector3[] with radius scaling
            var verticesV3 = new Vector3[Vertices.Length];
            var normalsV3 = new Vector3[Normals.Length];
            for (int i = 0; i < Vertices.Length; i++) {
                verticesV3[i] = (Vertices[i] * radius).ToVector3();
                normalsV3[i] = Normals[i].ToVector3();
            }
            
            mesh.vertices = verticesV3;
            mesh.triangles = Triangles;
            mesh.normals = normalsV3;
            mesh.RecalculateBounds();
            
            return mesh;
        }
        
        #endregion

        #region Vertex
        
        public List<int> GetVertexFaces(int face) => VertexToFaces.GetValueOrDefault(face, new List<int>());
        
        public int GetVertexIndex(int face, int i, int j) => CoordinatesToVertex.GetValueOrDefault((face, i, j), -1);
        public (int i, int j) GetVertexCoordinates(int face, int index) => VertexToCoordinates.GetValueOrDefault((face, index), (-1, -1));
        public Double3 GetVertex(Vertex vertex) => Vertices[GetVertexIndex(vertex.Face, vertex.i, vertex.j)];

        /// <summary>
        /// Get the cartesian position of a vertex using cached data.
        /// </summary>
        public Double3 GetCartesian(Vertex vertex) {
            Vertex safe = vertex.GetSafe();
            int index = GetVertexIndex(safe.Face, safe.i, safe.j);
            if (index >= 0) return Vertices[index];
            throw new Exception("Vertex not found in cache");
        }

        /// <summary>
        /// Converts geographic coordinates (longitude and latitude) into a Vertex
        /// representation based on the subdivided icosahedron topology.
        /// </summary>
        /// <param name="longitude">The geographic longitude in degrees.</param>
        /// <param name="latitude">The geographic latitude in degrees.</param>
        /// <returns>A Vertex representation mapped to the subdivided icosahedron topology.</returns>
        public Vertex FromGeographic(double longitude, double latitude) {
            Double3 direction = Sphere.FromGeographic(longitude, latitude);

            // 1. Get face and barycentric coordinates
            Face face = Icosahedron.Icosahedron.PickFace(direction);
            Double3 barycentric = face.ToBarycentric(direction);
            
            // 2. Quantize to nearest vertex
            // int frequency = 1 << resolution;
            // double uf = barycentric.x * frequency;
            // double vf = barycentric.y * frequency;
            //     
            // int i = (int)Math.Round(uf);
            // int j = (int)Math.Round(vf);
            //     
            // vertex = new Vertex(resolution, face.ID, new int2(i, j));
            // vertex = SubdividedIcosahedron.GetSafe(vertex);

            var bary = Barycentric.QuantizeSimplex(barycentric, Frequency);
            return new Vertex(face.ID, new int2(bary.i, bary.j), bary.Frequency).GetSafe();
        }
        
        #endregion

        #region Triangle
        
        /// <summary>
        /// Convert a direction vector to a triangle on this subdivided icosahedron
        /// </summary>
        public Triangle GetTriangle(Double3 direction) {
            var face = Icosahedron.Icosahedron.PickFace(direction);
            var bary = face.ToBarycentric(direction);
            return Triangle.FromBarycentric(face.ID, bary, Frequency);
        }
        
        /// <summary>
        /// Get the cartesian vertices of a triangle
        /// </summary>
        public Double3[] GetTriangleVertices(Triangle triangle, double radius) {
            Vertex[] vertices = triangle.GetVertices();
            return vertices.ToList().ConvertAll(vertex => GetCartesian(vertex) * radius).ToArray();
        }

        /// <summary>
        /// Get a normal vector of a triangle
        /// </summary>
        public Double3 GetTriangleNormal(Triangle triangle) {
            var vertices = GetTriangleVertices(triangle, 1d);
            return ((vertices[0] + vertices[1] + vertices[2]) / 3d).normalized;
        }

        /// <summary>
        /// For each cartesian point, finds the triangle it belongs to and returns that triangle along with its centroid.
        /// </summary>
        /// <param name="cartesianPoints">Normalized direction vectors on the sphere.</param>
        /// <returns>List of (Triangle, centroid) pairs corresponding to each input point.</returns>
        public List<(Triangle triangle, Double3 centroid)> GetCentroidsForPoints(List<Double3> cartesianPoints) {
            var results = new List<(Triangle, Double3)>(cartesianPoints.Count);
            
            foreach (var point in cartesianPoints) {
                var triangle = GetTriangle(point);
                var centroid = GetTriangleNormal(triangle);
                results.Add((triangle, centroid));
            }
            
            return results;
        }
        
        #endregion
        
        #region Neighbourhood

        /// <summary>
        /// Gets neighbourhood offsets for a vertex (pure geometry).
        /// Returns 6 offsets for hexagons, 5 for pentagons at icosahedron vertices.
        /// </summary>
        public List<int2> GetNeighbourhoodOffsets(Vertex vertex) {
            var offsets = new List<int2> {
                new int2(1, 0),
                new int2(1, -1),
                new int2(0, -1),
                new int2(-1, 0),
                new int2(-1, 1),
                new int2(0, 1),
            };
            
            // Reduce neighbourhood for corner vertex
            bool isCorner = ((vertex.i == 0 ? 1 : 0) + (vertex.j == 0 ? 1 : 0) + (vertex.k == 0 ? 1 : 0)) == 2;
            if (isCorner) {
                int indexToRemove = -1;
                            
                if (vertex.i == 0 && vertex.j == 0) {
                    for (int idx = 0; idx < offsets.Count; idx++) {
                        var offset = offsets[idx];
                        if (offset.x <= 0 && offset.y <= 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                } else if (vertex.i == 0 && vertex.k == 0) {
                    for (int idx = 0; idx < offsets.Count; idx++) {
                        var offset = offsets[idx];
                        if (offset.x <= 0 && offset.y > 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                } else if (vertex.j == 0 && vertex.k == 0) {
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
        
        /// <summary>
        /// Gets all neighbouring triangles to anchor vertex as offsets.
        /// Returns up to 6 triangles for hexagons, 5 for pentagons.
        /// </summary>
        public List<int3> GetNeighbouringTriangles(Vertex vertex) {
            var neighbourhood = new List<int3> {
                new int3(0, 0, 0),
                new int3(0, -1, 1),
                new int3(0, -1, 0),
                new int3(-1, -1, 1),
                new int3(-1, 0, 0),
                new int3(-1, 0, 1),
            };

            bool isCorner = ((vertex.i == 0 ? 1 : 0) + (vertex.j == 0 ? 1 : 0) + (vertex.k == 0 ? 1 : 0)) == 2;
            if (isCorner) {
                int indexToRemove = -1;
                            
                if (vertex.i == 0 && vertex.j == 0) {
                    for (int idx = 0; idx < neighbourhood.Count; idx++) {
                        var offset = neighbourhood[idx];
                        if (offset.x < 0 && offset.y < 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                } else if (vertex.i == 0 && vertex.k == 0) {
                    for (int idx = 0; idx < neighbourhood.Count; idx++) {
                        var offset = neighbourhood[idx];
                        if (offset.x < 0 && offset.y >= 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                } else if (vertex.j == 0 && vertex.k == 0) {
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
        
        /// <summary>
        /// Gets neighbouring triangles (pure geometry).
        /// </summary>
        public static List<Triangle> GetTriangleNeighbourhood(Triangle triangle) {
            List<Triangle> triangles = new List<Triangle>();

            if (triangle.Resolution == 0) {
                Face face = Icosahedron.Icosahedron.Faces[triangle.Face];
                triangles.Add(new Triangle(triangle.Resolution, face.N2, 0, 0, 0));
                triangles.Add(new Triangle(triangle.Resolution, face.N0, 0, 0, 0));
                triangles.Add(new Triangle(triangle.Resolution, face.N1, 0, 0, 0));
                return triangles;
            }
            
            int3[] neighbourhood = triangle.r == 1
                ? new[] { new int3(+1, 0, 0), new int3(0, +1, 0), new int3(0, 0, 0) }
                : new[] { new int3(0, -1, 1), new int3(0, 0, 1), new int3(-1, 0, 0) };

            foreach (var offsetAndOrientation in neighbourhood) {
                int2 offset = offsetAndOrientation.xy;
                byte subIndex = (byte)offsetAndOrientation.z;

                Vertex safe = triangle.Vertex().Offset(offset);
                triangles.Add(Triangle.AtVertex(safe, subIndex));
                break;
            }

            return triangles;
        }
        
        #endregion
    }
}
