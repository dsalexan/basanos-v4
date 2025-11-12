using UnityEditor;
using UnityEngine;
using Basanos.Runtime;

namespace Basanos.Editor {
    /// <summary>
    /// Editor window for managing geographic overlay visualization.
    /// Allows toggling Equator and Antimeridian overlays with selectable projection types.
    /// </summary>
    public class OverlayVisualizationWindow : EditorWindow {
        const string SETTINGS_PATH = "Assets/Settings/PlanetMeshSettings.asset";
        PlanetMeshSettings _settings;

        [MenuItem("Tools/Planet/Overlay Visualization")]
        static void OpenWindow() {
            var window = GetWindow<OverlayVisualizationWindow>("Overlay Visualization");
            window.minSize = new Vector2(300, 200);
            window.Show();
        }

        void OnEnable() {
            LoadSettings();
        }

        void OnGUI() {
            if (_settings == null) {
                LoadSettings();
                if (_settings == null) {
                    EditorGUILayout.HelpBox("Failed to load settings. Settings asset may have been deleted.", MessageType.Warning);
                    return;
                }
            }

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Overlay Visualization", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            // Projection Type Selection
            EditorGUI.BeginChangeCheck();
            var newProjectionType = (ProjectionType)EditorGUILayout.EnumPopup("Projection Type", OverlayVisualizationState.ProjectionType);
            if (EditorGUI.EndChangeCheck()) {
                OverlayVisualizationState.ProjectionType = newProjectionType;
                SceneView.RepaintAll();
            }

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Overlays", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            // Equator Toggle
            EditorGUI.BeginChangeCheck();
            bool equatorEnabled = EditorGUILayout.Toggle("Equator", OverlayVisualizationState.EquatorEnabled);
            if (EditorGUI.EndChangeCheck()) {
                OverlayVisualizationState.EquatorEnabled = equatorEnabled;
                SceneView.RepaintAll();
                Debug.Log($"Equator Overlay: {(equatorEnabled ? "Enabled" : "Disabled")}");
            }

            // Antimeridian Toggle
            EditorGUI.BeginChangeCheck();
            bool antimeridianEnabled = EditorGUILayout.Toggle("Antimeridian", OverlayVisualizationState.AntimeridianEnabled);
            if (EditorGUI.EndChangeCheck()) {
                OverlayVisualizationState.AntimeridianEnabled = antimeridianEnabled;
                SceneView.RepaintAll();
                Debug.Log($"Antimeridian Overlay: {(antimeridianEnabled ? "Enabled" : "Disabled")}");
            }

            EditorGUILayout.Space(10);

            // Info Section
            float radius = OverlayVisualizationState.GetRadius(_settings);
            EditorGUILayout.HelpBox($"Current Radius: {radius:F1} units\nProjection: {OverlayVisualizationState.ProjectionType}", MessageType.Info);

            EditorGUILayout.Space(5);

            // Quick Actions
            if (GUILayout.Button("Enable All Overlays")) {
                OverlayVisualizationState.EquatorEnabled = true;
                OverlayVisualizationState.AntimeridianEnabled = true;
                SceneView.RepaintAll();
                Debug.Log("All overlays enabled");
            }

            if (GUILayout.Button("Disable All Overlays")) {
                OverlayVisualizationState.EquatorEnabled = false;
                OverlayVisualizationState.AntimeridianEnabled = false;
                SceneView.RepaintAll();
                Debug.Log("All overlays disabled");
            }
        }

        /// <summary>
        /// Loads the planet mesh settings asset.
        /// </summary>
        void LoadSettings() {
            _settings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(SETTINGS_PATH);
            if (_settings == null) {
                // Try to find it anywhere in the project
                string[] guids = AssetDatabase.FindAssets("t:PlanetMeshSettings");
                if (guids.Length > 0) {
                    string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    _settings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(path);
                }
            }
        }
    }
}

