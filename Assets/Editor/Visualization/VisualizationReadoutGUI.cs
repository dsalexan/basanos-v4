using Basanos.Runtime.Visualization;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor {
    /// <summary>
    /// Shared read-only visualization state GUI for projection-dependent editor windows.
    /// </summary>
    internal static class VisualizationReadoutGUI {
        public static void DrawProjectionBanner(string explanation) {
            if (!TryGetVisualizationState(out VisualizationSettings settings, out VisualizationContext context)) {
                EditorGUILayout.HelpBox(
                    "Visualization settings could not be resolved. Projection authority should live in Tools > Planet > Visualization.",
                    MessageType.Warning);
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                EditorGUILayout.LabelField("Shared Visualization", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    new GUIContent("Projection", "Authoritative product-wide projection used by projection-aware rendering and hit-testing."),
                    new GUIContent(GetProjectionLabel(context)));

                if (context.IsMollweide) {
                    EditorGUILayout.LabelField(
                        new GUIContent("Central Meridian", "Longitude at the center of the Mollweide map, in degrees."),
                        new GUIContent($"{context.CentralMeridianOffsetDegrees:F1} deg"));
                    EditorGUILayout.LabelField(
                        new GUIContent("Projection Equator", "Latitude treated as the horizontal centerline of the Mollweide map, in degrees."),
                        new GUIContent($"{context.EquatorOffsetDegrees:F1} deg"));
                }

                EditorGUILayout.LabelField(
                    new GUIContent("Authority", "Projection, central meridian, and projection equator are edited only in the Visualization window."),
                    new GUIContent("Tools > Planet > Visualization"));

                EditorGUILayout.LabelField(
                    new GUIContent("Settings Asset", "Build-safe visualization settings asset that owns active projection state."),
                    new GUIContent(settings.name));

                if (!string.IsNullOrWhiteSpace(explanation)) {
                    EditorGUILayout.LabelField(explanation, EditorStyles.wordWrappedMiniLabel);
                }

                if (GUILayout.Button("Open Visualization")) {
                    VisualizationWindow.OpenWindow();
                }
            }
        }

        public static bool TryGetVisualizationState(out VisualizationSettings settings, out VisualizationContext context) {
            try {
                settings = VisualizationSettings.GetInstance();
                context = VisualizationService.GetCurrentContext();
                return true;
            } catch {
                settings = null;
                context = default;
                return false;
            }
        }

        public static string GetProjectionLabel(VisualizationContext context) {
            return context.IsMollweide ? "Mollweide" : "Orthographic 3D";
        }
    }
}
