using System.Collections.Generic;
using Basanos.ICS.Runtime.Base;
using UnityEngine;

namespace Basanos.ICS.Runtime.SubdividedIcosahedron {
    public sealed class MeshResolution {
        public int Resolution { get; }
        public int Frequency { get; }
        
        public Double3[] Vertices { get; private set; }
        public Double3[] Normals { get; private set; }
        public int[] Triangles { get; private set; } // CCW winding
        
        public readonly Dictionary<int, List<int>> VertexToFaces;
        
        public readonly Dictionary<(int face, int i, int j), int> CoordinatesToVertex;
        public readonly Dictionary<(int face, int index), (int i, int j)> VertexToCoordinates;

        public MeshResolution(int resolution) {
            Resolution = resolution;
            Frequency = 1 << resolution;
            
            VertexToFaces = new Dictionary<int, List<int>>();
            
            CoordinatesToVertex = new Dictionary<(int, int, int), int>();
            VertexToCoordinates = new Dictionary<(int, int), (int, int)>();
        }
        
        public List<int> GetVertexFaces(int face) => VertexToFaces.GetValueOrDefault(face, new List<int>());
        
        public int GetVertexIndex(int face, int i, int j) => CoordinatesToVertex.GetValueOrDefault((face, i, j), -1);
        public (int i, int j) GetVertexCoordinates(int face, int index) => VertexToCoordinates.GetValueOrDefault((face, index), (-1, -1));
        public Double3 GetVertex(Vertex vertex) => Vertices[GetVertexIndex(vertex.Face, vertex.i, vertex.j)];
        
        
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
    }
}
