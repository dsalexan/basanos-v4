using UnityEngine;

namespace Basanos.Runtime {
    /// <summary>
    /// Runtime component for planet mesh rendering. Executes in both editor and play mode.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PlanetRenderer : MonoBehaviour {
        MeshFilter _meshFilter;
        MeshRenderer _meshRenderer;

        /// <summary>
        /// Gets the current sphere radius based on mesh bounds or a default value.
        /// </summary>
        public float SphereRadius {
            get {
                EnsureComponents();
                if (_meshFilter.sharedMesh != null) {
                    var bounds = _meshFilter.sharedMesh.bounds;
                    return Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z);
                }
                return 1000f;
            }
        }

        void OnEnable() {
            EnsureComponents();
        }

        /// <summary>
        /// Applies a mesh and optional material to this planet renderer.
        /// </summary>
        /// <param name="mesh">The mesh to apply.</param>
        /// <param name="material">Optional material to apply. If null, existing material is retained.</param>
        public void ApplyMesh(Mesh mesh, Material material = null) {
            EnsureComponents();
            _meshFilter.sharedMesh = mesh;
            if (material != null) _meshRenderer.sharedMaterial = material;
        }

        /// <summary>
        /// Ensures required components are present and cached.
        /// </summary>
        void EnsureComponents() {
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();
            if (_meshFilter == null) _meshFilter = gameObject.AddComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = gameObject.AddComponent<MeshRenderer>();
        }
    }
}

