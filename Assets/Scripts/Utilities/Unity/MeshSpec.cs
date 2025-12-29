using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Basanos.Utilities.Unity {
    public class MeshSpec {
        public List<Vector3> Vertices;
        public List<Vector3> Normals;
        public List<Color> Colors;
        
        public List<int> Triangles;

        public MeshSpec() {
            Vertices = new List<Vector3>();
            Normals = new List<Vector3>();
            Colors = new List<Color>();
            
            Triangles = new List<int>();
        }
        
        public void AddVertex(Vector3 vertex, Color color) { 
            Vertices.Add(vertex);
            Normals.Add(vertex.normalized);
            Colors.Add(color);
        }

        /// <summary>
        /// Builds a triangle from LAST three vertices added
        /// </summary>
        public void ComposeTriangle() {
            Triangles.Add(Vertices.Count - 3);
            Triangles.Add(Vertices.Count - 2);
            Triangles.Add(Vertices.Count - 1);
        }

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Color color) {
            AddVertex(a, color);
            AddVertex(b, color);
            AddVertex(c, color);
            
            ComposeTriangle();
        }

        public Mesh ToMesh(string name) {
            var mesh = new Mesh {
                name = name
            };
            
            // Use 32-bit indices for large meshes (over 65535 vertices)
            if (Vertices.Count > 65535) {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(Vertices);
            mesh.SetTriangles(Triangles, 0);
            mesh.SetNormals(Normals);
            mesh.SetColors(Colors);

            return mesh;
        }
    }
}
