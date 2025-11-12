using UnityEngine;

namespace Basanos.Runtime {
    /// <summary>
    /// Configuration for planet mesh generation and visualization.
    /// </summary>
    [CreateAssetMenu(fileName = "PlanetMeshSettings", menuName = "Basanos/Planet Mesh Settings")]
    public class PlanetMeshSettings : ScriptableObject {
        /// <summary>
        /// Grid mode for mesh generation.
        /// </summary>
        public enum GridMode {
            /// <summary>Triangular grid (subdivided icosahedron).</summary>
            Triangular,
            /// <summary>Hexagonal grid (dual subdivided icosahedron).</summary>
            Hexagonal,
            /// <summary>Mollweide projection (2D equal-area map).</summary>
            Mollweide
        }

        /// <summary>
        /// Display mode for planet visualization.
        /// </summary>
        public enum DisplayMode {
            /// <summary>Render only the mesh geometry.</summary>
            MeshOnly,
            /// <summary>Render mesh with H3 grid overlay.</summary>
            H3Overlay
        }

        [Header("Mesh Generation")]
        [Tooltip("Grid topology for mesh generation.")]
        public GridMode Mode = GridMode.Triangular;

        [Tooltip("Reference to global planet settings.")]
        public PlanetSettings PlanetSettings;

        /// <summary>
        /// Gets the effective radius for mesh generation.
        /// Uses PlanetSettings.Radius if available, otherwise returns default.
        /// </summary>
        public float GetRadius() {
            if (PlanetSettings != null) return PlanetSettings.Radius;
            return 100f;
        }

        [Tooltip("Number of subdivision iterations (0-15). Higher values produce more detailed geometry.")]
        [Range(0, 15)]
        public int Subdivisions = 3;

        [Header("Mesh Generation")]
        [Tooltip("Automatically regenerate mesh when settings change.")]
        public bool AutoRegenerateMesh = false;

        [Tooltip("Central meridian offset in degrees for Mollweide projection. Positive values rotate eastward.")]
        [Range(-180f, 180f)]
        public float CentralMeridianOffset = 0f;

        [Header("Material")]
        [Tooltip("Material applied to the planet mesh. Uses URP/Lit default if null.")]
        public Material PlanetMaterial;

        [Header("Display")]
        [Tooltip("Visualization mode for the planet.")]
        public DisplayMode Display = DisplayMode.MeshOnly;
    }
}

