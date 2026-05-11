using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    public partial class TectonicBoundariesWindow {

        private void DrawEdgeFeatureInspectorSection() {
            _state.EdgeFeatureInspectorFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(
                _state.EdgeFeatureInspectorFoldout, "Edge Feature");

            if (!_state.EdgeFeatureInspectorFoldout) {
                EditorGUILayout.EndFoldoutHeaderGroup();
                return;
            }

            FeaturesManager manager = FeaturesManager.Instance;
            if (manager == null || string.IsNullOrEmpty(_state.SelectedEdgeFeatureID)) {
                EditorGUILayout.HelpBox(
                    "Select an edge feature above to edit its polyline.\n" +
                    "Feature properties are shown in Tools > Features > Feature Inspector.",
                    MessageType.Info);
                EditorGUILayout.EndFoldoutHeaderGroup();
                return;
            }

            var feature = manager.FindFeatureById(_state.SelectedEdgeFeatureID);
            if (feature == null || !feature.IsEdgeFeature) {
                EditorGUILayout.HelpBox("Selected feature no longer exists.", MessageType.Warning);
                EditorGUILayout.EndFoldoutHeaderGroup();
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Show which feature is being edited
            EditorGUILayout.LabelField($"{feature.Type} — {feature.ID.Substring(0, 8)}...",
                EditorStyles.boldLabel);
            int ptCount = feature.EdgeData?.Points?.Count ?? 0;
            EditorGUILayout.LabelField($"Points: {ptCount}", EditorStyles.miniLabel);

            EditorGUILayout.Space(5);

            EditorGUILayout.HelpBox(
                "Open Feature Inspector (Tools > Features > Feature Inspector) to edit the polyline.",
                MessageType.Info);

            EditorGUILayout.Space(3);
            EditorGUILayout.HelpBox(
                "Feature properties (color, temporal range, plate references, etc.) " +
                "are shown in Tools > Features > Feature Inspector.",
                MessageType.None);

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        // DrawPlateSelector is removed (moved to FeatureInspectorWindow.EdgeFeatures.cs).
        // DrawPolylineEditorButton() remains in TectonicBoundariesWindow.Polyline.cs.
    }
}