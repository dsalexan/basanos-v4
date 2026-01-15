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
    /// Editor window for managing geological features and timeline.
    /// Provides tools for creating, editing, and visualizing features.
    /// 
    /// This is the main entry point. Implementation is split across partial classes:
    /// - FeatureToolsWindow.Selection.cs - Selection info display
    /// - FeatureToolsWindow.Timeline.cs - Timeline controls
    /// - FeatureToolsWindow.GeometryFeatures.cs - Feature inspector and editing
    /// - FeatureToolsWindow.FeatureList.cs - Feature list, hierarchy, creation
    /// - FeatureToolsWindow.Helpers.cs - Shared helper methods
    /// - FeatureToolsWindow.Tectonics.cs - Tectonics generation tools
    /// </summary>
    public partial class FeatureToolsWindow : EditorWindow {
        #region Core State
        
        private Vector2 _scrollPos;
        private InteractionManager _interactionManager;
        private InteractionController _interactionController;
        private PlanetSettings _planetSettings;
        public Feature SelectedFeature => _interactionController?.SelectedFeature;

        // Subduction Capture State
        private bool _isCapturingTrench;
        private List<Double3> _capturedTrenchPoints = new List<Double3>();
        private Feature _captureParentFeature;
        private Feature _captureExistingFeature; // For updating existing features


        
        // Foldout states
        private bool _timelineFoldout = true;
        private bool _selectedFeatureFoldout = true;
        private bool _featuresByTypeFoldout = true;
        private bool _selectionInfoFoldout = true;
        private bool _hierarchyFoldout = true;
        private bool _createFeatureFoldout = true;
        
        #endregion

        [MenuItem("Tools/Features/Feature Tools")]
        public static void ShowWindow() {
            var window = GetWindow<FeatureToolsWindow>("Feature Tools");
            window.minSize = new Vector2(350, 500);
            window.Show();
        }

        void OnEnable() {
            // Load initial timeline value
            if (Timeline.Instance != null) _timelineValue = Timeline.Instance.CurrentTime;

            AutoFindInteractionTargets();
            SubscribeInteractionEvents();
            SubscribeFeatureEvents();

            // Subscribe to generic capture event
            if (_interactionController != null) {
                _interactionController.OnPolygonPointCaptured += OnTrenchPointCaptured;
            }

            _currentSelection = GetCurrentSelectionSpec();
            
            FeaturesManager.OnFeaturesRecreated += SyncSelectionWithManager;
            if (FeaturesManager.Instance != null) {
                FeaturesManager.Instance.OnFeatureRemoved += HandleFeatureRemoved;
            }
            SyncSelectionWithManager();
        }

        void OnDisable() {
            UnsubscribeInteractionEvents();
            UnsubscribeFeatureEvents();
            
            if (_interactionController != null) {
                _interactionController.OnPolygonPointCaptured -= OnTrenchPointCaptured;
            }

            FeaturesManager.OnFeaturesRecreated -= SyncSelectionWithManager;
            if (FeaturesManager.Instance != null) {
                FeaturesManager.Instance.OnFeatureRemoved -= HandleFeatureRemoved;
            }
        }
        
        /// <summary>
        /// Re-syncs the selected feature with the fresh one from FeaturesManager (useful after reload).
        /// </summary>
        void SyncSelectionWithManager() {
            if (SelectedFeature != null && _interactionController != null) {
                var manager = FeaturesManager.Instance;
                if (manager != null) {
                    var freshFeature = manager.FindFeatureById(SelectedFeature.ID);
                    _interactionController.SetSelectedFeature(freshFeature); // Will be null if not found
                    Repaint();
                }
            }
        }

        void HandleFeatureRemoved(string featureID) {
            if (SelectedFeature != null && (featureID == null || SelectedFeature.ID == featureID)) {
                _interactionController?.ClearSelectedFeature();
                Repaint();
            }
        }

        void OnGUI() {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawHeader();

            DrawSelectionInfoSection();
            DrawTimelineSection();
            DrawSelectedFeatureSection();
            DrawFeaturesByTypeSection();
            DrawPlanetDataSection();

            DrawCaptureOverlay();

            EditorGUILayout.EndScrollView();
        }

        /// <summary>
        /// Draws the header section.
        /// </summary>
        void DrawHeader() {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Feature Tools", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox("Manage geological features and timeline. Features are dynamically created/destroyed based on the current time.", MessageType.Info);
            EditorGUILayout.Space(10);
        }

        #region Subduction Zone Capture

        void OnTrenchPointCaptured(Double3 point) {
            if (!_isCapturingTrench) return;
            
            _capturedTrenchPoints.Add(point);
            Repaint();
            SceneView.RepaintAll();
            Debug.Log($"[FeatureToolsWindow] Captured trench point {point}. Total: {_capturedTrenchPoints.Count}");
        }

        void StartSubductionCapture(Feature parent, Feature existingFeature = null) {
            if (parent == null) return;
            
            _captureParentFeature = parent;
            _captureExistingFeature = existingFeature;
            _isCapturingTrench = true;
            _capturedTrenchPoints.Clear();
            
            // Switch interaction mode
            if (_interactionController != null) {
                _interactionController.SetMode(InteractionController.InteractionMode.PolygonPointCapture);
            }
            
            string action = existingFeature != null ? "Update" : "Create";
            Debug.Log($"Started Subduction Capture ({action}) for parent {parent.ID}");
        }

        void FinishSubductionCapture() {
            if (!_isCapturingTrench || _capturedTrenchPoints.Count < 2) {
                Debug.LogWarning("Cannot create Subduction Zone: Need at least 2 points.");
                CancelSubductionCapture();
                return;
            }

            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;

            if (_captureExistingFeature != null) {
                // UPDATE existing feature
                Undo.RecordObject(featuresManager, "Update Subduction Zone Points");
                
                if (_captureExistingFeature.DriverData is SubductionZoneDriverData szData) {
                    szData.TrenchPoints = new List<Double3>(_capturedTrenchPoints);
                    FeaturesManager.Instance.NotifyFeatureModified(_captureExistingFeature.ID);
                    Debug.Log($"Updated Subduction Zone {_captureExistingFeature.ID} with {_capturedTrenchPoints.Count} points.");
                }
            } else {
                // CREATE new feature
                Undo.RecordObject(featuresManager, "Create Subduction Zone");

                // 1. Create the driver feature
                var newDriver = FeatureOperations.CreateNewFeature(
                    FeatureType.SubductionZoneDriver, 
                    _timelineValue, 
                    _interactionController, 
                    _planetSettings
                );

                if (newDriver != null && newDriver.DriverData is SubductionZoneDriverData szData) {
                    // 2. Assign captured points
                    szData.TrenchPoints = new List<Double3>(_capturedTrenchPoints);
                    // Default settings for new trench
                    szData.Closed = false; 
                    szData.ConvergenceRate = 5.0; // Default 5 cm/yr

                    // 3. Parent to the selected feature
                    featuresManager.SetParent(newDriver, _captureParentFeature);

                    Debug.Log($"Created Subduction Zone {newDriver.ID} with {_capturedTrenchPoints.Count} points.");
                    
                    // Select the new feature
                    _interactionController?.SetSelectedFeature(newDriver);
                }
            }

            EditorUtility.SetDirty(featuresManager);
            SceneView.RepaintAll();
            
            CancelSubductionCapture();
        }

        void CancelSubductionCapture() {
            _isCapturingTrench = false;
            _capturedTrenchPoints.Clear();
            _captureParentFeature = null;
            _captureExistingFeature = null;
            
            // Revert mode
            if (_interactionController != null) {
                // If we were editing, restore selection to the feature we were editing
                if (_captureExistingFeature != null) {
                    _interactionController.SetSelectedFeature(_captureExistingFeature);
                } else {
                    _interactionController.SetMode(InteractionController.InteractionMode.RegionSelection);
                }
            }
            
            Repaint();
            SceneView.RepaintAll();
        }

        void DrawCaptureOverlay() {
            if (!_isCapturingTrench) return;

            GUILayout.BeginArea(new Rect(10, position.height - 120, position.width - 20, 110), EditorStyles.helpBox);
            EditorGUILayout.LabelField(_captureExistingFeature != null ? "Updating Subduction Zone" : "Capturing Subduction Zone", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Parent: {_captureParentFeature?.ID}", EditorStyles.miniLabel);

            EditorGUILayout.LabelField($"Points Captured: {_capturedTrenchPoints.Count}");
            EditorGUILayout.HelpBox("Click on feature edges to capture points in order.", MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Cancel")) {
                CancelSubductionCapture();
            }
            EditorGUI.BeginDisabledGroup(_capturedTrenchPoints.Count < 2);
            if (GUILayout.Button("Finish & Create")) {
                FinishSubductionCapture();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            
            GUILayout.EndArea();
        }

        #endregion

    }
}
