using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Basanos.Runtime {
    /// <summary>
    /// Configuration for planet mesh generation and visualization.
    /// </summary>
    [CreateAssetMenu(fileName = "PlanetMeshSettings", menuName = "Basanos/Planet Mesh Settings")]
    public class PlanetMeshSettings : ScriptableObject {
        #region Enums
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
        #endregion

        #region Fields

        [Tooltip("Reference to global planet settings.")]
        public PlanetSettings PlanetSettings;
        
        [Header("Mesh Generation")]
        [Tooltip("Grid topology for mesh generation.")]
        public GridMode Mode = GridMode.Triangular;

        [FormerlySerializedAs("Subdivisions")]
        [Tooltip("Grid resolution level (0-15). Higher values produce more detailed geometry.")]
        [Range(0, 15)]
        public int Resolution = 3;

        [Header("Options")]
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
        #endregion
    }
}
