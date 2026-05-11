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
    ///     Editor window for managing geological features and timeline.
    ///     Provides tools for creating, editing, and visualizing features.
    ///     This is the main entry point. Implementation is split across partial classes:
    ///     - FeatureToolsWindow.Timeline.cs  — Timeline controls
    ///     - FeatureToolsWindow.FeatureList.cs — Feature list, hierarchy, per-feature creation
    ///     - FeatureToolsWindow.PlanetData.cs — Planet data import and mesh mode tools
    ///     - FeatureToolsWindow.Helpers.cs   — Interaction event subscription helpers
    ///
    ///     Feature inspection (selected feature properties, geometry ops, driver editing)
    ///     is in FeatureInspectorWindow (Tools > Features > Feature Inspector).
    /// </summary>
    public partial class FeatureToolsWindow : EditorWindow {
        private void OnEnable() {
            // State is now shared singleton; no manual Load needed here
            // (Instance getter lazy-loads from SessionState)

            // Load initial timeline value from Timeline if available
            if (Timeline.Instance != null) State.TimelineValue = Timeline.Instance.CurrentTime;

            AutoFindInteractionTargets();
            SubscribeFeatureEvents();

            FeaturesManager.OnFeaturesRecreated += SyncSelectionWithManager;
            if (FeaturesManager.Instance != null) {
                FeaturesManager.Instance.OnFeatureRemoved += HandleFeatureRemoved;
            }

            // Subscribe to cross-window repaint
            FeatureToolsWindowState.OnSelectionChanged += Repaint;

            // Validate state after domain reload
            State.SyncWithManager(FeaturesManager.Instance);
            SyncSelectionWithManager();
        }

        private void OnDisable() {
            // Save shared state to SessionState
            FeatureToolsWindowState.Instance.SaveToSession();

            UnsubscribeFeatureEvents();

            FeaturesManager.OnFeaturesRecreated -= SyncSelectionWithManager;
            if (FeaturesManager.Instance != null) {
                FeaturesManager.Instance.OnFeatureRemoved -= HandleFeatureRemoved;
            }

            FeatureToolsWindowState.OnSelectionChanged -= Repaint;
        }

        private void OnGUI() {
            State.HierarchyScrollPosition = EditorGUILayout.BeginScrollView(State.HierarchyScrollPosition);

            DrawHeader();
            DrawTimelineSection();
            DrawFeaturesByTypeSection();
            DrawPlanetDataSection();

            EditorGUILayout.EndScrollView();
        }

        [MenuItem("Tools/Features/Feature Tools")]
        public static void ShowWindow() {
            FeatureToolsWindow window = GetWindow<FeatureToolsWindow>("Feature Tools");
            window.minSize = new Vector2(350, 500);
            window.Show();
        }


        /// <summary>
        ///     Re-syncs the selected feature with the fresh one from FeaturesManager (useful after reload).
        /// </summary>
        private void SyncSelectionWithManager() {
            if (!string.IsNullOrEmpty(State.SelectedFeatureId) && _interactionController != null) {
                FeaturesManager manager = FeaturesManager.Instance;
                if (manager != null) {
                    Feature freshFeature = manager.FindFeatureById(State.SelectedFeatureId);
                    
                    if (freshFeature == null) {
                        State.ClearSelection();
                    }

                    _interactionController.SetSelectedFeature(freshFeature); // Will be null if not found
                    Repaint();
                }
            }
        }

        private void HandleFeatureRemoved(string featureID) {
            if (string.IsNullOrEmpty(featureID)) {
                _interactionController?.ClearSelectedFeature();
                State.ClearSelection();
                Repaint();
                return;
            }

            if (State.SelectedFeatureId == featureID || State.IsSelected(featureID)) {
                State.SelectedFeatureIds?.Remove(featureID);
                State.SelectedFeatureId = State.SelectedFeatureIds?.Count > 0
                    ? State.SelectedFeatureIds[^1]
                    : null;
                
                if (SelectedFeature != null && SelectedFeature.ID == featureID) {
                    _interactionController?.ClearSelectedFeature();
                }
                Repaint();
            }
        }

        /// <summary>
        ///     Draws the header section.
        /// </summary>
        private void DrawHeader() {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Feature Tools", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox("Manage geological features and timeline. Features are dynamically created/destroyed based on the current time.", MessageType.Info);
            EditorGUILayout.Space(10);
        }



        #region Core State
        // Centralized state container with SessionState persistence
        private FeatureToolsWindowState State => FeatureToolsWindowState.Instance;

        // Runtime references (not persisted)
        private InteractionManager _interactionManager;
        private InteractionController _interactionController;
        private PlanetSettings _planetSettings;
        public Feature SelectedFeature => _interactionController?.SelectedFeature;
        #endregion
    }
}