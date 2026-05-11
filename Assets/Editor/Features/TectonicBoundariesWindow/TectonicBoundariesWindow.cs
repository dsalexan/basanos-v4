using Basanos.Interaction.Runtime;
using Basanos.Runtime.Planet;
using UnityEditor;

using UnityEngine;
namespace Basanos.Editor.Features {
    /// <summary>
    ///     Editor window for tectonic boundary authoring and edge feature creation/editing.
    /// </summary>
    public partial class TectonicBoundariesWindow : EditorWindow {
        private InteractionController _interactionController;
        private Vector2 _scrollPos;
        private TectonicBoundariesWindowState _state;

        private void OnEnable() {
            _state = TectonicBoundariesWindowState.Load();

            _interactionController = FindFirstObjectByType<InteractionController>();

            FeatureToolsWindowState.OnSelectionChanged += HandleSharedSelectionChanged;
            SyncEdgeSelectionFromSharedState();
        }

        private void OnDisable() {
            _state?.Save();

            FeatureToolsWindowState.OnSelectionChanged -= HandleSharedSelectionChanged;
        }

        private void OnGUI() {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawHeader();

            EditorGUILayout.Space(8);
            DrawEdgeFeatureListSection();

            EditorGUILayout.Space(8);
            DrawEdgeFeatureInspectorSection();

            EditorGUILayout.EndScrollView();

            // Save state if changed
            if (GUI.changed) {
                _state?.Save();
            }
        }

        [MenuItem("Tools/Features/Tectonic Boundaries")]
        public static void ShowWindow() {
            TectonicBoundariesWindow window = GetWindow<TectonicBoundariesWindow>("Tectonic Boundaries");
            window.minSize = new Vector2(380, 500);
            window.Show();
        }

        private void DrawHeader() {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Tectonic Boundaries", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Author tectonic boundary features here.",
                MessageType.Info);
        }

        /// <summary>
        /// Called when FeatureToolsWindowState.SelectedFeatureId changes.
        /// If the newly selected feature is an edge feature, sync TBW's local selection.
        /// </summary>
        private void HandleSharedSelectionChanged() {
            SyncEdgeSelectionFromSharedState();
        }

        private void SyncEdgeSelectionFromSharedState() {
            string sharedId = FeatureToolsWindowState.Instance.SelectedFeatureId;
            if (string.IsNullOrEmpty(sharedId)) {
                if (!string.IsNullOrEmpty(_state?.SelectedEdgeFeatureID)) {
                    _state.SelectedEdgeFeatureID = null;
                    _state.Save();
                    Repaint();
                }

                return;
            }
            // Only sync if it's a different edge feature
            if (sharedId == _state?.SelectedEdgeFeatureID) return;

            var feature = FeaturesManager.Instance?.FindFeatureById(sharedId);
            if (feature == null || !feature.IsEdgeFeature) return;

            _state.SelectedEdgeFeatureID = sharedId;
            _state.Save();
            Repaint();
        }
    }
}
