using System.Collections.Generic;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.Shared;
using Basanos.Runtime.Topology;
using UnityEditor;
using UnityEngine;

namespace Basanos.Runtime.Features {
    /// <summary>
    /// MonoBehaviour component for rendering a geological feature as a GameObject.
    /// Generates and displays a mesh from the feature's spherical polygon.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class FeatureObject : MonoBehaviour {
        [SerializeField]
        private string _featureID;
        
        private Feature Feature;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;

        /// <summary>
        /// Gets the ID of the feature this object represents.
        /// </summary>
        public string FeatureID => _featureID;

        void Awake() {
            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();
        }

        /// <summary>
        /// Initializes this feature object with feature data and sphere radius.
        /// </summary>
        /// <param name="feature">The feature data to display.</param>
        public void Initialize(Feature feature, float sphereRadius) {
            Feature = feature;
            _featureID = feature.ID;

            // Ensure components are available (Awake might not have been called yet)
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();

            gameObject.name = $"Feature_{feature.Type}_{feature.ID.Substring(0, 8)}";
            
            GenerateMesh(sphereRadius);
            SetupMaterial();
        }

        /// <summary>
        /// Generates a mesh from the feature's base polygon.
        /// </summary>
        void GenerateMesh(float sphereRadius) {
            if (Feature?.SphericalPolygon == null || Feature.SphericalPolygon.Count < 3) {
                Debug.LogWarning($"Feature {Feature?.ID} has invalid polygon (need at least 3 vertices).");
                return;
            }

            // Get resolution from PlanetMeshSettings
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>("Assets/Settings/PlanetMeshSettings.asset");
            if (meshSettings == null) {
                Debug.LogError("PlanetMeshSettings not found at Assets/Settings/PlanetMeshSettings.asset");
                return;
            }
 
            int resolution = meshSettings.Resolution;

            // Create BarycentricPolygon from base polygon
            var barycentricPolygon = BarycentricPolygon.FromCartesian(Feature.SphericalPolygon, resolution);
            if (barycentricPolygon == null) {
                Debug.LogError($"Failed to create barycentric polygon for feature {Feature.ID}");
                return;
            }

            var mesh = new Mesh();
            mesh.name = $"FeatureMesh_{Feature.ID}";

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var normals = new List<Vector3>();

            // Get mesh vertices from barycentric polygon
            var meshVertices = barycentricPolygon.BaseSphericalPolygon.ConvertAll(point => point * sphereRadius);
            
            // Convert Double3 to Vector3
            foreach (var position in meshVertices) {
                var vertex = position.ToVector3();
                vertices.Insert(0, vertex);
                normals.Insert(0, vertex.normalized);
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

        /// <summary>
        /// Updates the feature's visual representation.
        /// Call this after modifying the feature data.
        /// </summary>
        public void UpdateVisualization(float sphereRadius) {
            // Ensure components are available
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();
            
            // Feature reference may be lost after Unity reload, verify it's set
            if (Feature == null) {
                Debug.LogWarning($"FeatureObject {gameObject.name} has no Feature reference. Cannot update visualization.");
                return;
            }
            
            GenerateMesh(sphereRadius);
            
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
    }
}

