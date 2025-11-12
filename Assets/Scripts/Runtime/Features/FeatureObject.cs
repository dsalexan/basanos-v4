using System.Collections.Generic;
using Basanos.ICS.Runtime.Base;
using UnityEngine;

namespace Basanos.Runtime.Features {
    /// <summary>
    /// MonoBehaviour component for rendering a geological feature as a GameObject.
    /// Generates and displays a mesh from the feature's spherical polygon.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class FeatureObject : MonoBehaviour {
        private Feature _feature;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private float _sphereRadius;

        /// <summary>
        /// Gets the feature data associated with this GameObject.
        /// </summary>
        public Feature Feature => _feature;

        void Awake() {
            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();
        }

        /// <summary>
        /// Initializes this feature object with feature data and sphere radius.
        /// </summary>
        /// <param name="feature">The feature data to display.</param>
        /// <param name="sphereRadius">The radius of the sphere to project the polygon onto.</param>
        public void Initialize(Feature feature, float sphereRadius) {
            _feature = feature;
            _sphereRadius = sphereRadius;

            gameObject.name = $"Feature_{feature.Type}_{feature.ID.Substring(0, 8)}";
            
            GenerateMesh();
            SetupMaterial();
        }

        /// <summary>
        /// Generates a mesh from the feature's spherical polygon.
        /// </summary>
        void GenerateMesh() {
            if (_feature?.Polygon == null || _feature.Polygon.VertexCount < 3) {
                Debug.LogWarning($"Feature {_feature?.ID} has invalid polygon (need at least 3 vertices).");
                return;
            }

            var mesh = new Mesh();
            mesh.name = $"FeatureMesh_{_feature.ID}";

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var normals = new List<Vector3>();

            // Convert Double3 to Vector3 and scale by radius
            foreach (var v in _feature.Polygon.Vertices) {
                var vertex = new Vector3((float)v.x, (float)v.y, (float)v.z) * _sphereRadius;
                vertices.Add(vertex);
                normals.Add(vertex.normalized);
            }

            // Simple fan triangulation from first vertex
            int vertexCount = vertices.Count;
            for (int i = 1; i < vertexCount - 1; i++) {
                triangles.Add(0);
                triangles.Add(i);
                triangles.Add(i + 1);
            }

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();

            _meshFilter.mesh = mesh;
        }

        /// <summary>
        /// Sets up the material for this feature based on its visual color.
        /// </summary>
        void SetupMaterial() {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = $"FeatureMaterial_{_feature.ID}";
            material.color = _feature.VisualColor;
            _meshRenderer.material = material;
        }

        /// <summary>
        /// Updates the feature's visual representation.
        /// Call this after modifying the feature data.
        /// </summary>
        public void UpdateVisualization() {
            GenerateMesh();
            if (_meshRenderer.material != null) _meshRenderer.material.color = _feature.VisualColor;
        }
    }
}

