using UnityEngine;
using UnityEngine.Serialization;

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

        [Header("Propagation")]
        [Tooltip("When enabled, changes to Resolution will propagate to SelectionSettings.")]
        public bool PropagateChanges = true;

        [Header("Material")]
        [Tooltip("Material applied to the planet mesh. Uses URP/Lit default if null.")]
        public Material PlanetMaterial;

        [Header("Display")]
        [Tooltip("Visualization mode for the planet.")]
        public DisplayMode Display = DisplayMode.MeshOnly;

#if UNITY_EDITOR
        private void OnValidate() {
            if (PropagateChanges) PropagateResolution();
        }

        /// <summary>
        /// Propagates the Resolution value to SelectionSettings if it exists.
        /// </summary>
        private void PropagateResolution() {
            var selectionSettings = Selection.SelectionSettings.GetInstance();
            if (selectionSettings != null && selectionSettings.Resolution != Resolution) {
                selectionSettings.Resolution = Resolution;
                UnityEditor.EditorUtility.SetDirty(selectionSettings);
            }
        }
#endif
    }
}
