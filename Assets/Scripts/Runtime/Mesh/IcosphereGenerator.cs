using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Generates icosphere meshes using iterative subdivision.
    /// </summary>
    public static class IcosphereGenerator {
        /// <summary>
        /// Builds an icosphere mesh with the specified radius and subdivision level.
        /// </summary>
        /// <param name="radius">Radius of the sphere in Unity units.</param>
        /// <param name="subdivisions">Number of subdivision iterations (0-8).</param>
        /// <returns>A new Mesh instance representing the icosphere.</returns>
        public static Mesh BuildIcosphere(float radius, int subdivisions) {
            var mesh = new Mesh { name = "Icosphere" };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            // Golden ratio for icosahedron base
            float t = (1f + Mathf.Sqrt(5f)) / 2f;

            // 12 base vertices of icosahedron
            AddVertex(vertices, new Vector3(-1, t, 0));
            AddVertex(vertices, new Vector3(1, t, 0));
            AddVertex(vertices, new Vector3(-1, -t, 0));
            AddVertex(vertices, new Vector3(1, -t, 0));
            AddVertex(vertices, new Vector3(0, -1, t));
            AddVertex(vertices, new Vector3(0, 1, t));
            AddVertex(vertices, new Vector3(0, -1, -t));
            AddVertex(vertices, new Vector3(0, 1, -t));
            AddVertex(vertices, new Vector3(t, 0, -1));
            AddVertex(vertices, new Vector3(t, 0, 1));
            AddVertex(vertices, new Vector3(-t, 0, -1));
            AddVertex(vertices, new Vector3(-t, 0, 1));

            // 20 base faces
            AddTriangle(triangles, 0, 11, 5);
            AddTriangle(triangles, 0, 5, 1);
            AddTriangle(triangles, 0, 1, 7);
            AddTriangle(triangles, 0, 7, 10);
            AddTriangle(triangles, 0, 10, 11);
            AddTriangle(triangles, 1, 5, 9);
            AddTriangle(triangles, 5, 11, 4);
            AddTriangle(triangles, 11, 10, 2);
            AddTriangle(triangles, 10, 7, 6);
            AddTriangle(triangles, 7, 1, 8);
            AddTriangle(triangles, 3, 9, 4);
            AddTriangle(triangles, 3, 4, 2);
            AddTriangle(triangles, 3, 2, 6);
            AddTriangle(triangles, 3, 6, 8);
            AddTriangle(triangles, 3, 8, 9);
            AddTriangle(triangles, 4, 9, 5);
            AddTriangle(triangles, 2, 4, 11);
            AddTriangle(triangles, 6, 2, 10);
            AddTriangle(triangles, 8, 6, 7);
            AddTriangle(triangles, 9, 8, 1);

            // Subdivide
            for (int i = 0; i < subdivisions; i++) {
                var newTriangles = new List<int>();
                var midpointCache = new Dictionary<(int, int), int>();

                for (int j = 0; j < triangles.Count; j += 3) {
                    int v0 = triangles[j];
                    int v1 = triangles[j + 1];
                    int v2 = triangles[j + 2];

                    int m01 = GetMidpoint(v0, v1, vertices, midpointCache);
                    int m12 = GetMidpoint(v1, v2, vertices, midpointCache);
                    int m20 = GetMidpoint(v2, v0, vertices, midpointCache);

                    AddTriangle(newTriangles, v0, m01, m20);
                    AddTriangle(newTriangles, v1, m12, m01);
                    AddTriangle(newTriangles, v2, m20, m12);
                    AddTriangle(newTriangles, m01, m12, m20);
                }

                triangles = newTriangles;
            }

            // Normalize vertices to sphere radius
            for (int i = 0; i < vertices.Count; i++) vertices[i] = vertices[i].normalized * radius;

            // Assign to mesh
            mesh.SetVertices(vertices);
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            return mesh;
        }

        /// <summary>
        /// Adds a normalized vertex to the list.
        /// </summary>
        static void AddVertex(List<Vector3> vertices, Vector3 v) {
            vertices.Add(v.normalized);
        }

        /// <summary>
        /// Adds a triangle defined by three vertex indices.
        /// </summary>
        static void AddTriangle(List<int> triangles, int a, int b, int c) {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>
        /// Gets or creates the midpoint vertex between two vertices with caching.
        /// </summary>
        static int GetMidpoint(int i0, int i1, List<Vector3> vertices, Dictionary<(int, int), int> cache) {
            var key = i0 < i1 ? (i0, i1) : (i1, i0);
            if (cache.TryGetValue(key, out int cached)) return cached;

            Vector3 mid = ((vertices[i0] + vertices[i1]) * 0.5f).normalized;
            int index = vertices.Count;
            vertices.Add(mid);
            cache[key] = index;
            return index;
        }
    }
}

