using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;

namespace Basanos.Editor {
    /// <summary>
    /// Scene view overlay that draws ICS grid cell boundaries on the planet surface.
    /// Integrated with Planet Tools window.
    /// </summary>
    [InitializeOnLoad]
    public static class PlanetGridOverlayDrawer {
        #region Fields
        const string SETTINGS_PATH = "Assets/Settings/PlanetSettings.asset";

        static PlanetSettings _cachedSettings;
        static int _debugFrameCounter;
        #endregion

        #region Lifecycle
        static PlanetGridOverlayDrawer() {
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.projectChanged += OnProjectChanged;
        }

        static void OnProjectChanged() {
            _cachedSettings = null;
        }
        #endregion

        /// <summary>
        /// Scene GUI callback for drawing ICS grid overlay.
        /// Note: Currently disabled. Enable manually if needed for debugging.
        /// </summary>
        static void OnSceneGUI(SceneView sceneView) {
            // ICS overlay is currently disabled
            // To enable, uncomment the following lines and implement toggle mechanism
            // var settings = GetSettings();
            // if (settings == null) return;
            // DrawICSOverlay(settings);
        }

        /// <summary>
        /// Draws the ICS grid overlay.
        /// </summary>
        static void DrawICSOverlay(PlanetSettings settings) {
            // Only draw during repaint to prevent flickering
            if (Event.current.type != EventType.Repaint) return;

            try {
                var renderer = Object.FindFirstObjectByType<PlanetRenderer>();
                if (renderer == null) return;

                float radius = settings.GetRadius();
                var transform = renderer.transform;

                // Add offset to prevent z-fighting (1% of radius or minimum 1 unit)
                float overlayRadius = radius + Mathf.Max(radius * 0.01f, 1f);

                // Ensure resolution is built
                int resolution = Mathf.Clamp(settings.Resolution, 0, 12);
                Basanos.Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(resolution);
            } catch (System.Exception ex) {
                Debug.LogWarning($"ICS Overlay error: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets the current planet mesh settings asset with caching.
        /// </summary>
        static PlanetSettings GetSettings() {
            if (_cachedSettings == null) _cachedSettings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(SETTINGS_PATH);
            if (_cachedSettings == null) {
                // Try to find it anywhere in the project
                string[] guids = AssetDatabase.FindAssets("t:PlanetSettings");
                if (guids.Length > 0) {
                    string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    _cachedSettings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(path);
                }
            }
            return _cachedSettings;
        }
    }
}

