using System.Collections.Generic;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Runtime.Features {
    /// <summary>
    /// MonoBehaviour component for rendering a geological feature as a GameObject.
    /// Generates and displays a mesh from the feature's spherical polygon.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class FeatureObject : MonoBehaviour {
        #region Fields
        [SerializeField]
        private string _featureID;
        
        private Feature Feature;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        #endregion

        #region Properties
        /// <summary>
        /// Gets the ID of the feature this object represents.
        /// </summary>
        public string FeatureID => _featureID;
        #endregion

        #region Unity Lifecycle
        void Awake() {
            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();
        }
        #endregion

        #region Public API
        /// <summary>
        /// Initializes this feature object with feature data and sphere radius.
        /// </summary>
        /// <param name="feature">The feature data to display.</param>
        public void Initialize(Feature feature, int resolution, float sphereRadius) {
            Feature = feature;
            _featureID = feature.ID;

            // Ensure components are available (Awake might not have been called yet)
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();

            gameObject.name = $"Feature_{feature.Type}_{feature.ID.Substring(0, 8)}";
            
            GenerateMesh(resolution, sphereRadius);
            SetupMaterial();
        }

        /// <summary>
        /// Updates the feature's visual representation.
        /// Call this after modifying the feature data.
        /// </summary>
        public void UpdateVisualization(int resolution, float sphereRadius) {
            // Ensure components are available
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();
            
            // Feature reference may be lost after Unity reload, verify it's set
            if (Feature == null) {
                Debug.LogWarning($"FeatureObject {gameObject.name} has no Feature reference. Cannot update visualization.");
                return;
            }
            
            GenerateMesh(resolution, sphereRadius);
            
            // Update material color
            if (_meshRenderer.sharedMaterial != null) {
                // Update both _BaseColor (URP) and color (fallback)
                if (_meshRenderer.sharedMaterial.HasProperty("_BaseColor")) _meshRenderer.sharedMaterial.SetColor("_BaseColor", Feature.VisualColor);
                else _meshRenderer.sharedMaterial.color = Feature.VisualColor;
            } else {
                // Recreate material if it doesn't exist
                SetupMaterial();
            }
        }
        #endregion

        #region Internals
        /// <summary>
        /// Generates a mesh from the feature's base polygon.
        /// </summary>
        void GenerateMesh(int resolution, float sphereRadius) {
            if (Feature?.SphericalPolygon == null || Feature.SphericalPolygon.Count < 3) {
                Debug.LogWarning($"Feature {Feature?.ID} has invalid polygon (need at least 3 vertices).");
                return;
            }

            // Create BarycentricPolygon from base polygon
            var collection = CellCollection.FromPolygon(resolution, Feature.SphericalPolygon);
            if (collection == null) {
                Debug.LogError($"Failed to create cell collection from polygon for feature {Feature.ID}");
                return;
            }

            var dual = collection.Dual;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            var vertexLookup = new Dictionary<Double3, int>();

            foreach (var cellIndex in collection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;

                var cellVertexIndices = new List<int>(cell.Boundary.Count);
                foreach (var boundaryPoint in cell.Boundary) {
                    var scaled = boundaryPoint * sphereRadius;
                    if (!vertexLookup.TryGetValue(scaled, out var index)) {
                        var vertex = scaled.ToVector3();
                        index = vertices.Count;
                        vertexLookup[scaled] = index;
                        vertices.Add(vertex);
                        normals.Add(vertex.normalized);
                    }
                    cellVertexIndices.Add(index);
                }

                for (int i = 1; i < cellVertexIndices.Count - 1; i++) {
                    triangles.Add(cellVertexIndices[0]);
                    triangles.Add(cellVertexIndices[i + 1]);
                    triangles.Add(cellVertexIndices[i]);
                }
            }

            if (triangles.Count == 0) {
                Debug.LogWarning($"Feature {Feature.ID} generated an empty mesh.");
                return;
            }

            var mesh = new Mesh();
            mesh.name = $"FeatureMesh_{Feature.ID}";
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
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) {
                Debug.LogWarning("URP Lit shader not found, falling back to Standard shader");
                shader = Shader.Find("Standard");
            }
            
            var material = new Material(shader);
            material.name = $"FeatureMaterial_{Feature.ID}";
            
            // Set base color for URP
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Feature.VisualColor);
            else material.color = Feature.VisualColor;
            
            _meshRenderer.sharedMaterial = material;
        }
        #endregion
    }
}

