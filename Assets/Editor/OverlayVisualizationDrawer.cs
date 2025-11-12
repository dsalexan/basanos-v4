using Basanos.ICS.Editor.Overlay;
using Basanos.ICS.Runtime.Base;
using UnityEditor;
using UnityEngine;
using Basanos.Runtime;

namespace Basanos.Editor {
    /// <summary>
    /// Scene view overlay drawer for geographic overlays (Equator, Antimeridian).
    /// Integrated with Overlay Visualization window.
    /// </summary>
    [InitializeOnLoad]
    public static class OverlayVisualizationDrawer {
        const string SETTINGS_PATH = "Assets/Settings/PlanetMeshSettings.asset";
        static PlanetMeshSettings _cachedSettings;

        static OverlayVisualizationDrawer() {
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.projectChanged += OnProjectChanged;
        }

        static void OnProjectChanged() {
            _cachedSettings = null;
        }

        /// <summary>
        /// Scene GUI callback for drawing geographic overlays.
        /// </summary>
        static void OnSceneGUI(SceneView sceneView) {
            if (!OverlayVisualizationState.IsAnyOverlayEnabled) return;
            if (Event.current.type != EventType.Repaint) return;

            var settings = GetSettings();
            DrawOverlays(settings);
        }

        /// <summary>
        /// Draws all enabled overlays based on current state.
        /// </summary>
        static void DrawOverlays(PlanetMeshSettings settings) {
            try {
                float radius = 100f;
                var projectionType = OverlayVisualizationState.ProjectionType;
                
                if (projectionType == ProjectionType.Orthographic3D) {
                    if (OverlayVisualizationState.EquatorEnabled) {
                        Handles.color = Color.cyan;
                        Handles.DrawWireDisc(Vector3.zero, Vector3.up, radius);
                    }
                
                    if (OverlayVisualizationState.AntimeridianEnabled) {
                        Handles.color = Color.red;
                        Handles.DrawWireArc(Vector3.zero, Vector3.left,  Vector3.up, -180, radius);
                    }
                } else if (projectionType == ProjectionType.Mollweide) {
                    if (OverlayVisualizationState.EquatorEnabled) {
                        // Draw Equator: horizontal line at Y=0 in Mollweide projection
                        float mollweideWidth = 2.828f * radius; // 2*sqrt(2)
                        Handles.color = Color.cyan;
                        Handles.DrawLine(new Vector3(-mollweideWidth, 0, 0), new Vector3(mollweideWidth, 0, 0));
                    }
                    
                    if (OverlayVisualizationState.AntimeridianEnabled) {
                        // Draw Antimeridian: vertical lines at edges of Mollweide projection
                        float mollweideWidth = 2.828f * radius; // 2*sqrt(2)
                        float mollweideHeight = 1.414f * radius; // sqrt(2)
                        Handles.color = Color.red;
                        Handles.DrawLine(new Vector3(-mollweideWidth, -mollweideHeight, 0), new Vector3(-mollweideWidth, mollweideHeight, 0));
                        Handles.DrawLine(new Vector3(mollweideWidth, -mollweideHeight, 0), new Vector3(mollweideWidth, mollweideHeight, 0));
                    }
                }
            } catch (System.Exception ex) {
                Debug.LogWarning($"Overlay Visualization error: {ex.Message}");
            }
        }

        /// <summary>
        /// Gets the current planet mesh settings asset with caching.
        /// </summary>
        static PlanetMeshSettings GetSettings() {
            if (_cachedSettings == null) _cachedSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(SETTINGS_PATH);
            if (_cachedSettings == null) {
                // Try to find it anywhere in the project
                string[] guids = AssetDatabase.FindAssets("t:PlanetMeshSettings");
                if (guids.Length > 0) {
                    string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    _cachedSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(path);
                }
            }
            return _cachedSettings;
        }
    }
}

