using Basanos.Utilities.Mathematics.Projection;
using UnityEditor;
using UnityEngine;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Projection;

namespace Basanos.Editor {
    /// <summary>
    /// Editor window for managing geographic overlay visualization.
    /// Allows toggling Equator and Antimeridian overlays with selectable projection types.
    /// </summary>
    public class OverlayVisualizationWindow : EditorWindow {
        #region Fields
        const string SETTINGS_PATH = "Assets/Settings/PlanetSettings.asset";
        PlanetSettings _settings;
        #endregion

        #region Menu
        [MenuItem("Tools/Planet/Overlay Visualization")]
        static void OpenWindow() {
            var window = GetWindow<OverlayVisualizationWindow>("Overlay Visualization");
            window.minSize = new Vector2(300, 280);
            window.Show();
        }
        #endregion

        #region Unity
        void OnEnable() {
            LoadSettings();
        }

        void OnGUI() {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Overlay Visualization", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            // Projection Type Selection
            EditorGUI.BeginChangeCheck();
            var newProjectionType = (SphereProjectionType)EditorGUILayout.EnumPopup("Projection Type", OverlayVisualizationState.ProjectionType);
            if (EditorGUI.EndChangeCheck()) {
                OverlayVisualizationState.ProjectionType = newProjectionType;
                SceneView.RepaintAll();
            }

            // Central Meridian Offset (only for Mollweide) - read-only display
            if (OverlayVisualizationState.ProjectionType == SphereProjectionType.Mollweide) {
                EditorGUILayout.HelpBox($"Central Meridian Offset: {_settings.CentralMeridianOffset:F1}° (edit in Planet Settings)", MessageType.Info);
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

            // Prime Meridian Toggle
            EditorGUI.BeginChangeCheck();
            bool primeMeridianEnabled = EditorGUILayout.Toggle("Prime Meridian", OverlayVisualizationState.PrimeMeridianEnabled);
            if (EditorGUI.EndChangeCheck()) {
                OverlayVisualizationState.PrimeMeridianEnabled = primeMeridianEnabled;
                SceneView.RepaintAll();
                Debug.Log($"Prime Meridian Overlay: {(primeMeridianEnabled ? "Enabled" : "Disabled")}");
            }

            // Antimeridian Toggle
            EditorGUI.BeginChangeCheck();
            bool antimeridianEnabled = EditorGUILayout.Toggle("Antimeridian", OverlayVisualizationState.AntimeridianEnabled);
            if (EditorGUI.EndChangeCheck()) {
                OverlayVisualizationState.AntimeridianEnabled = antimeridianEnabled;
                SceneView.RepaintAll();
                Debug.Log($"Antimeridian Overlay: {(antimeridianEnabled ? "Enabled" : "Disabled")}");
            }

            // 45° Meridians Toggle
            EditorGUI.BeginChangeCheck();
            bool meridians45Enabled = EditorGUILayout.Toggle("45° Meridians", OverlayVisualizationState.Meridians45Enabled);
            if (EditorGUI.EndChangeCheck()) {
                OverlayVisualizationState.Meridians45Enabled = meridians45Enabled;
                SceneView.RepaintAll();
                Debug.Log($"45° Meridians Overlay: {(meridians45Enabled ? "Enabled" : "Disabled")}");
            }

            // 90° Meridians Toggle
            EditorGUI.BeginChangeCheck();
            bool meridians90Enabled = EditorGUILayout.Toggle("90° Meridians", OverlayVisualizationState.Meridians90Enabled);
            if (EditorGUI.EndChangeCheck()) {
                OverlayVisualizationState.Meridians90Enabled = meridians90Enabled;
                SceneView.RepaintAll();
                Debug.Log($"90° Meridians Overlay: {(meridians90Enabled ? "Enabled" : "Disabled")}");
            }

            // 135° Meridians Toggle
            EditorGUI.BeginChangeCheck();
            bool meridians135Enabled = EditorGUILayout.Toggle("135° Meridians", OverlayVisualizationState.Meridians135Enabled);
            if (EditorGUI.EndChangeCheck()) {
                OverlayVisualizationState.Meridians135Enabled = meridians135Enabled;
                SceneView.RepaintAll();
                Debug.Log($"135° Meridians Overlay: {(meridians135Enabled ? "Enabled" : "Disabled")}");
            }

            EditorGUILayout.Space(10);

            // Info Section
            float radius = _settings.GetRadius();
            string projectionInfo = $"Current Radius: {radius:F1} units\nProjection: {OverlayVisualizationState.ProjectionType}";
            if (OverlayVisualizationState.ProjectionType == SphereProjectionType.Mollweide) {
                projectionInfo += $"\nCentral Meridian: {_settings.CentralMeridianOffset:F1}°";
            }
            EditorGUILayout.HelpBox(projectionInfo, MessageType.Info);

            EditorGUILayout.Space(5);

            // Quick Actions
            if (GUILayout.Button("Enable All Overlays")) {
                OverlayVisualizationState.EquatorEnabled = true;
                OverlayVisualizationState.PrimeMeridianEnabled = true;
                OverlayVisualizationState.AntimeridianEnabled = true;
                OverlayVisualizationState.Meridians45Enabled = true;
                OverlayVisualizationState.Meridians90Enabled = true;
                OverlayVisualizationState.Meridians135Enabled = true;
                SceneView.RepaintAll();
                Debug.Log("All overlays enabled");
            }

            if (GUILayout.Button("Disable All Overlays")) {
                OverlayVisualizationState.EquatorEnabled = false;
                OverlayVisualizationState.PrimeMeridianEnabled = false;
                OverlayVisualizationState.AntimeridianEnabled = false;
                OverlayVisualizationState.Meridians45Enabled = false;
                OverlayVisualizationState.Meridians90Enabled = false;
                OverlayVisualizationState.Meridians135Enabled = false;
                SceneView.RepaintAll();
                Debug.Log("All overlays disabled");
            }
        }
        #endregion

        #region Helpers
        /// <summary>
        /// Loads the planet settings asset.
        /// </summary>
        void LoadSettings() {
            _settings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(SETTINGS_PATH);
            if (_settings == null) {
                // Try to find it anywhere in the project
                string[] guids = AssetDatabase.FindAssets("t:PlanetSettings");
                if (guids.Length > 0) {
                    string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    _settings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(path);
                }
            }
        }
        #endregion
    }
}

