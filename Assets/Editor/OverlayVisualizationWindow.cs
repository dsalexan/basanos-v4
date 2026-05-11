using Basanos.Runtime.Visualization;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor {
    /// <summary>
    /// Overlay-only companion window for shared visualization overlays.
    /// </summary>
    public class OverlayVisualizationWindow : EditorWindow {
        private VisualizationSettings _settings;
        private SerializedObject _serializedSettings;

        [MenuItem("Tools/Planet/Overlay Visualization")]
        private static void OpenWindow() {
            OverlayVisualizationWindow window = GetWindow<OverlayVisualizationWindow>("Overlay Visualization");
            window.minSize = new Vector2(320, 320);
            window.Show();
        }

        private void OnEnable() {
            LoadSettings();
        }

        private void OnGUI() {
            if (!LoadSettings()) {
                EditorGUILayout.HelpBox(
                    "Visualization settings could not be loaded. Shared overlay state should live in Assets/Resources/Visualization/VisualizationSettings.asset.",
                    MessageType.Error);
                return;
            }

            _serializedSettings.Update();
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Overlay Visualization", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            VisualizationReadoutGUI.DrawProjectionBanner(
                "These overlays follow the active shared projection automatically. Change projection, central meridian, and projection equator in Tools > Planet > Visualization.");

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Overlays", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            EditorGUI.BeginChangeCheck();
            DrawOverlayToggle(nameof(VisualizationSettings.ShowEquatorOverlay), "Equator", "Readability overlay for 0 deg latitude.");
            DrawOverlayToggle(nameof(VisualizationSettings.ShowPrimeMeridianOverlay), "Prime Meridian", "Readability overlay for 0 deg longitude in the active visualization.");
            DrawOverlayToggle(nameof(VisualizationSettings.ShowAntimeridianOverlay), "Antimeridian", "Readability overlay for 180 deg longitude opposite the prime meridian.");
            DrawOverlayToggle(nameof(VisualizationSettings.Show45DegreeMeridians), "+/-45 deg Meridians", "Readability overlays for the +/-45 deg meridians.");
            DrawOverlayToggle(nameof(VisualizationSettings.Show90DegreeMeridians), "+/-90 deg Meridians", "Readability overlays for the +/-90 deg meridians.");
            DrawOverlayToggle(nameof(VisualizationSettings.Show135DegreeMeridians), "+/-135 deg Meridians", "Readability overlays for the +/-135 deg meridians.");
            if (EditorGUI.EndChangeCheck()) {
                ApplyOverlayChanges();
            }

            EditorGUILayout.Space(10);

            VisualizationContext context = VisualizationService.GetCurrentContext();
            EditorGUILayout.HelpBox(
                $"Current Radius: {context.SphereRadius:F1} units\nProjection: {VisualizationReadoutGUI.GetProjectionLabel(context)}" +
                (context.IsMollweide
                    ? $"\nCentral Meridian: {context.CentralMeridianOffsetDegrees:F1} deg\nProjection Equator: {context.EquatorOffsetDegrees:F1} deg"
                    : string.Empty),
                MessageType.Info);

            EditorGUILayout.Space(5);

            if (GUILayout.Button("Enable All Overlays")) {
                SetAllOverlays(true);
            }

            if (GUILayout.Button("Disable All Overlays")) {
                SetAllOverlays(false);
            }
        }

        private void DrawOverlayToggle(string propertyName, string label, string tooltip) {
            EditorGUILayout.PropertyField(
                _serializedSettings.FindProperty(propertyName),
                new GUIContent(label, tooltip));
        }

        private void SetAllOverlays(bool enabled) {
            _settings.ShowEquatorOverlay = enabled;
            _settings.ShowPrimeMeridianOverlay = enabled;
            _settings.ShowAntimeridianOverlay = enabled;
            _settings.Show45DegreeMeridians = enabled;
            _settings.Show90DegreeMeridians = enabled;
            _settings.Show135DegreeMeridians = enabled;
            ApplyOverlayChanges();
        }

        private void ApplyOverlayChanges() {
            _serializedSettings.ApplyModifiedProperties();
            EditorUtility.SetDirty(_settings);
            _settings.NotifyOverlaySettingsChanged();
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
            Repaint();
        }

        private bool LoadSettings() {
            try {
                _settings = VisualizationSettings.GetInstance();
                _serializedSettings = _settings != null ? new SerializedObject(_settings) : null;
                return _settings != null && _serializedSettings != null;
            } catch {
                _settings = null;
                _serializedSettings = null;
                return false;
            }
        }
    }
}
