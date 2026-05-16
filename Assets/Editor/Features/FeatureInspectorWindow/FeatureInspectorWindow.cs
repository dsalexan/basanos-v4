using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Editor window for inspecting and editing the currently selected geological feature.
    /// Companion to FeatureToolsWindow (which handles hierarchy, timeline, planet data).
    /// Implementation is split across partial classes:
    ///   - FeatureInspectorWindow.Selection.cs  — Cell selection info display
    ///   - FeatureInspectorWindow.GeometryFeatures.cs — Feature inspector, geometry ops
    ///   - FeatureInspectorWindow.Drivers.cs    — Kinematic driver editing
    ///   - FeatureInspectorWindow.MultiSelection.cs — Batch operations for multi-select
    ///   - FeatureInspectorWindow.Helpers.cs    — Interaction finding, event handling
    /// </summary>
    public partial class FeatureInspectorWindow : EditorWindow {

        private void OnEnable() {
            AutoFindInteractionTargets();
            SubscribeInteractionEvents();
            SubscribeFeatureEvents();
            InvalidateResolvedSubductionContextCache();

            if (_interactionController != null) {
                _interactionController.OnPolygonPointCaptured += OnTrenchPointCaptured;
            }

            _currentSelection = GetCurrentSelectionSpec();

            FeaturesManager.OnFeaturesRecreated += SyncSelectionWithManager;
            if (FeaturesManager.Instance != null) {
                FeaturesManager.Instance.OnFeatureRemoved += HandleFeatureRemoved;
            }

            FeatureToolsWindowState.OnSelectionChanged += HandleSharedSelectionChanged;

            PolylineEditor_OnEnable();
            FeatureMove_OnEnable();

            State.SyncWithManager(FeaturesManager.Instance);
            RestoreTransientReferences();
            SyncSelectionWithManager();
        }

        private void OnDisable() {
            FeatureToolsWindowState.Instance.SaveToSession();

            FeatureMove_OnDisable();
            PolylineEditor_OnDisable();

            UnsubscribeInteractionEvents();
            UnsubscribeFeatureEvents();

            if (_interactionController != null) {
                _interactionController.OnPolygonPointCaptured -= OnTrenchPointCaptured;
            }

            SZ_ExitSpecialMode();

            FeaturesManager.OnFeaturesRecreated -= SyncSelectionWithManager;
            if (FeaturesManager.Instance != null) {
                FeaturesManager.Instance.OnFeatureRemoved -= HandleFeatureRemoved;
            }

            FeatureToolsWindowState.OnSelectionChanged -= HandleSharedSelectionChanged;
        }

        private void OnGUI() {
            State.InspectorScrollPosition = EditorGUILayout.BeginScrollView(State.InspectorScrollPosition);

            DrawHeader();
            DrawSelectionInfoSection();
            DrawSelectedFeatureSection();

            EditorGUILayout.EndScrollView();
        }

        [MenuItem("Tools/Features/Feature Inspector")]
        public static void ShowWindow() {
            var window = GetWindow<FeatureInspectorWindow>("Feature Inspector");
            window.minSize = new Vector2(350, 400);
            window.Show();
        }

        private void RestoreTransientReferences() {
            var manager = FeaturesManager.Instance;
            if (manager == null) return;

            if (!string.IsNullOrEmpty(State.EditingContext.CaptureParentFeatureId))
                _captureParentFeature = manager.FindFeatureById(State.EditingContext.CaptureParentFeatureId);
            if (!string.IsNullOrEmpty(State.EditingContext.TargetFeatureId) &&
                State.CurrentEditingMode == EditingMode.LegacyTrenchCapture)
                _captureExistingFeature = manager.FindFeatureById(State.EditingContext.TargetFeatureId);
        }

        private void SyncSelectionWithManager() {
            InvalidateResolvedSubductionContextCache();
            if (!string.IsNullOrEmpty(State.SelectedFeatureId) && _interactionController != null) {
                var manager = FeaturesManager.Instance;
                if (manager != null) {
                    Feature freshFeature = manager.FindFeatureById(State.SelectedFeatureId);
                    if (freshFeature == null) State.ClearSelection();
                    _interactionController.SetSelectedFeature(freshFeature);
                    Repaint();
                }
            }
        }

        private void HandleFeatureRemoved(string featureID) {
            InvalidateResolvedSubductionContextCache();
            if (string.IsNullOrEmpty(featureID)) {
                _interactionController?.ClearSelectedFeature();
                State.ClearSelection();
                Repaint();
                return;
            }

            if (State.SelectedFeatureId == featureID || State.IsSelected(featureID)) {
                State.SelectedFeatureIds?.Remove(featureID);
                State.SelectedFeatureId = State.SelectedFeatureIds?.Count > 0
                    ? State.SelectedFeatureIds[^1] : null;
                if (SelectedFeature != null && SelectedFeature.ID == featureID)
                    _interactionController?.ClearSelectedFeature();
                Repaint();
            }
        }

        private void DrawHeader() {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Feature Inspector", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
        }

        private void HandleSharedSelectionChanged() {
            if (_isFeatureMoveModeEnabled && State.SelectedFeatureId != _featureMoveFeatureId) {
                ExitFeatureMoveMode(cancelActiveDrag: true);
            }

            InvalidateResolvedSubductionContextCache();
            Repaint();
        }

        #region Subduction Zone Capture
        private void OnTrenchPointCaptured(Double3 point) {
            if (!IsCapturingTrench) return;
            CapturedTrenchPoints.Add(point);
            Repaint();
            SceneView.RepaintAll();
        }
        #endregion

        #region Core State
        private FeatureToolsWindowState State => FeatureToolsWindowState.Instance;

        private InteractionManager _interactionManager;
        private InteractionController _interactionController;
        private PlanetSettings _planetSettings;
        public Feature SelectedFeature => _interactionController?.SelectedFeature;

        private Feature _captureParentFeature;
        private Feature _captureExistingFeature;

        private bool IsCapturingTrench => State.CurrentEditingMode == EditingMode.LegacyTrenchCapture;
        private List<Double3> CapturedTrenchPoints => State.EditingContext.CapturedPoints;
        #endregion
    }
}
