using System;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Global planet configuration settings.
    /// Stores fundamental planet properties used across the application.
    /// </summary>
    [CreateAssetMenu(fileName = "PlanetSettings", menuName = "Basanos/Planet Settings")]
    public class PlanetSettings : ScriptableObject {
        #region Events
        
        /// <summary>
        /// Fired when the projection/grid mode changes.
        /// Subscribers should refresh their visualizations to match the new projection.
        /// </summary>
        public static event Action<PlanetMeshSettings.GridMode> OnProjectionChanged;
        
        /// <summary>
        /// Fired when the cell color mode changes.
        /// Subscribers using planet settings should refresh their visualizations.
        /// </summary>
        public static event Action<PlanetMeshSettings.CellColorMode> OnColorModeChanged;
        
        /// <summary>
        /// Fired when the resolution changes.
        /// Subscribers should invalidate resolution-dependent caches.
        /// </summary>
        public static event Action<int> OnResolutionChanged;
        
        /// <summary>
        /// Invokes the projection changed event.
        /// Called by PlanetSettingsWindow when the grid mode is modified.
        /// </summary>
        public static void NotifyProjectionChanged(PlanetMeshSettings.GridMode newMode) {
            OnProjectionChanged?.Invoke(newMode);
        }
        
        /// <summary>
        /// Invokes the color mode changed event.
        /// Called by PlanetSettingsWindow when the color mode is modified.
        /// </summary>
        public static void NotifyColorModeChanged(PlanetMeshSettings.CellColorMode newMode) {
            OnColorModeChanged?.Invoke(newMode);
        }
        
        /// <summary>
        /// Invokes the resolution changed event.
        /// Called by PlanetSettingsWindow when the resolution is modified.
        /// </summary>
        public static void NotifyResolutionChanged(int newResolution) {
            OnResolutionChanged?.Invoke(newResolution);
        }
        
        #endregion
        
        #region Fields
        [Header("Planet Properties")]
        [Tooltip("Planet radius in Unity units for visualization.")]
        [Range(1f, 1000f)]
        public float Radius = 100f;

        [Tooltip("Grid resolution level (0-15). Higher values produce more detailed geometry.")]
        [Range(0, 15)]
        public int Resolution = 3;

        [Header("Projection")]
        [Tooltip("Grid topology for mesh generation and projection.")]
        public PlanetMeshSettings.GridMode GridMode = PlanetMeshSettings.GridMode.Triangular;

        [Tooltip("Central meridian offset in degrees for Mollweide projection. Positive values rotate eastward.")]
        [Range(-180f, 180f)]
        public float CentralMeridianOffset = 0f;

        [Header("Rendering")]
        [Tooltip("Material applied to the planet mesh. Uses URP/Lit default if null.")]
        public Material PlanetMaterial;

        [Tooltip("Visualization mode for the planet.")]
        public PlanetMeshSettings.DisplayMode Display = PlanetMeshSettings.DisplayMode.MeshOnly;

        [Header("Cell Coloring")]
        [Tooltip("Method for determining cell colors.")]
        public PlanetMeshSettings.CellColorMode ColorMode = PlanetMeshSettings.CellColorMode.CellIndex;
        
        // Cached values to detect changes in OnValidate
        [NonSerialized] private int _previousResolution = -1;
        [NonSerialized] private PlanetMeshSettings.GridMode _previousGridMode = (PlanetMeshSettings.GridMode)(-1);
        [NonSerialized] private PlanetMeshSettings.CellColorMode _previousColorMode = (PlanetMeshSettings.CellColorMode)(-1);
        #endregion
        
        #region Unity Callbacks
        
        void OnValidate() {
            // Fire events when values change in the Inspector
            if (_previousResolution >= 0 && Resolution != _previousResolution) {
                NotifyResolutionChanged(Resolution);
            }
            if ((int)_previousGridMode >= 0 && GridMode != _previousGridMode) {
                NotifyProjectionChanged(GridMode);
            }
            if ((int)_previousColorMode >= 0 && ColorMode != _previousColorMode) {
                NotifyColorModeChanged(ColorMode);
            }
            
            _previousResolution = Resolution;
            _previousGridMode = GridMode;
            _previousColorMode = ColorMode;
        }
        
        #endregion

        #region Accessors
        /// <summary>
        /// Gets the singleton instance of PlanetSettings.
        /// Throws if the asset cannot be found.
        /// </summary>
        public static PlanetSettings GetInstance() {
            const string DEFAULT_PATH = "Assets/Settings/PlanetSettings.asset";
#if UNITY_EDITOR
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<PlanetSettings>(DEFAULT_PATH);
            if (settings == null) throw new InvalidOperationException($"PlanetSettings asset not found at {DEFAULT_PATH}");
            return settings;
#else
            var settings = Resources.Load<PlanetSettings>("PlanetSettings");
            if (settings == null) throw new InvalidOperationException("PlanetSettings asset not found in Resources/PlanetSettings");
            return settings;
#endif
        }

        /// <summary>
        /// Gets the configured radius.
        /// Throws if the radius is invalid.
        /// </summary>
        public float GetRadius() {
            if (Radius <= 0f) throw new InvalidOperationException("PlanetSettings.Radius must be greater than zero.");
            return Radius;
        }

        /// <summary>
        /// Gets the effective resolution within a safe range.
        /// </summary>
        public int GetResolution() => Mathf.Clamp(Resolution, 0, 15);

        /// <summary>
        /// Gets the grid/projection mode for planet meshes.
        /// </summary>
        public PlanetMeshSettings.GridMode GetGridMode() => GridMode;

        /// <summary>
        /// Gets the visualization display mode.
        /// </summary>
        public PlanetMeshSettings.DisplayMode GetDisplayMode() => Display;

        /// <summary>
        /// Gets the meridian offset for map projections.
        /// </summary>
        public float GetCentralMeridianOffset() => CentralMeridianOffset;

        /// <summary>
        /// Gets the material used to render the planet.
        /// </summary>
        public Material GetMaterial() {
            if (PlanetMaterial == null) throw new InvalidOperationException("PlanetSettings.PlanetMaterial is not assigned.");
            return PlanetMaterial;
        }

        /// <summary>
        /// Gets the cell color mode.
        /// </summary>
        public PlanetMeshSettings.CellColorMode GetColorMode() => ColorMode;
        #endregion
    }
}