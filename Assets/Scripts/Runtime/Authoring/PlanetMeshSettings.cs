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

        [Tooltip("Radius of the generated sphere in Unity units.")]
        [Range(100f, 10000f)]
        public float Radius = 100f;

        [Tooltip("Number of subdivision iterations (0-15). Higher values produce more detailed geometry.")]
        [Range(0, 15)]
        public int Subdivisions = 3;

        [Header("Material")]
        [Tooltip("Material applied to the planet mesh. Uses URP/Lit default if null.")]
        public Material PlanetMaterial;

        [Header("Display")]
        [Tooltip("Visualization mode for the planet.")]
        public DisplayMode Display = DisplayMode.MeshOnly;

        [Header("H3 Grid Overlay (Preview)")]
        [Tooltip("Latitude in degrees for H3 grid sample point.")]
        [Range(-90f, 90f)]
        public double GridSampleLatDeg = 37.775;

        [Tooltip("Longitude in degrees for H3 grid sample point.")]
        [Range(-180f, 180f)]
        public double GridSampleLonDeg = -122.418;

        [Tooltip("H3 resolution for grid overlay (0-15).")]
        [Range(0, 15)]
        public int GridSampleRes = 4;
    }
}

