using System.Collections.Generic;
using System.Linq;
using Basanos.Editor.Features.Utilities;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    #region KinematicsToolsWindow
    
    /// <summary>
    /// Editor window for managing feature kinematics (rotation parameters).
    /// Provides tools for setting rotation axis, angular velocity, and visualizing rotation state.
    /// </summary>
    public partial class KinematicsToolsWindow : EditorWindow {
        #region Fields

        private Vector2 _scrollPos;
        private Feature _selectedFeature;
        private int _selectedFeatureIndex = -1;
        private double _timelineValue = 0.0;
        
        // Foldout states for sections
        private bool _forcesFoldout = true;
        
        // Force type tab selection (0 = Point Forces, 1 = Trench Forces, 2 = Rotational Forces)
        private int _forceTypeTab = 0;
        private static readonly string[] _forceTypeTabs = { "Point Forces", "Trench Forces", "Rotational Forces" };
        
        // Trench force endpoint setting mode (0 = none, 1 = setting start, 2 = setting end)
        private int _trenchEndpointMode = 0;
        
        // Kinematics UI state (shared coordinate/velocity state)
        private readonly DriverEditorUIState _kinematicsUIState = new();
        private VisualizationSettings _visualizationSettings;
        
        // Interaction references for "From Selection" feature
        private InteractionManager _interactionManager;
        private InteractionController _interactionController;
        private CellRegionSpec? CurrentSelection => _interactionController.SelectedRegionSpec;
        private HashSet<int> CurrentSelectionCells => _interactionController.SelectedRegionCells;
        private int CurrentSelectionAnchorCell => _interactionController.SelectedAnchorCell;
        private Double3 CurrentSelectionAnchorPosition => _interactionController.SelectedAnchorPosition;
        private bool HasSelection => CurrentSelection != null && CurrentSelectionCells != null && CurrentSelectionCells.Count > 0;

        #endregion

        #region Window Setup

        [MenuItem("Tools/Features/Kinematics Tools")]
        public static void ShowWindow() {
            var window = GetWindow<KinematicsToolsWindow>("Kinematics Tools");
            window.minSize = new Vector2(350, 400);
            window.Show();
        }

        void OnEnable() {
            if (Timeline.Instance != null) _timelineValue = Timeline.Instance.CurrentTime;
            
            _interactionManager ??= FindFirstObjectByType<InteractionManager>();
            _interactionController ??= _interactionManager != null ? _interactionManager.controller : FindFirstObjectByType<InteractionController>();
            _interactionController.SelectedRegionChanged += HandleSelectionChanged;
            
            // _currentSelection = _interactionController.SelectedRegionSpec;
            // _currentSelectionCells = _interactionController != null ? _interactionController.SelectedRegionCells : null;
            
            if (Timeline.Instance != null) Timeline.Instance.OnTimeChanged += HandleTimeChanged;
            
            // Subscribe to projection changes to refresh force visualizations
            SubscribeToVisualizationChanges();
        }

        void OnDisable() {
            _interactionController.SelectedRegionChanged -= HandleSelectionChanged;
            if (Timeline.Instance != null) Timeline.Instance.OnTimeChanged -= HandleTimeChanged;
            UnsubscribeFromVisualizationChanges();
            HidePreview();
        }

        #endregion

        #region Event Handlers

        void HandleSelectionChanged(CellRegionSpec? selection, HashSet<int> cells, int anchorCell, Double3 anchorPosition) {
            Repaint();
        }

        void HandleTimeChanged(double newTime) {
            _timelineValue = newTime;
            Repaint();
        }

        void HandleProjectionChanged(Basanos.Utilities.Projection.SphereProjectionType newMode) {
            RefreshVisualizationPreview();
        }

        void HandleCentralMeridianChanged(double _) {
            RefreshVisualizationPreview();
        }

        void HandleEquatorOffsetChanged(double _) {
            RefreshVisualizationPreview();
        }

        void RefreshVisualizationPreview() {
            // Refresh force visualizations when projection mode changes
            UpdatePreview();
            Repaint();
        }

        void SubscribeToVisualizationChanges() {
            if (_visualizationSettings != null) {
                return;
            }

            try {
                _visualizationSettings = VisualizationSettings.GetInstance();
                _visualizationSettings.OnProjectionChanged += HandleProjectionChanged;
                _visualizationSettings.OnCentralMeridianChanged += HandleCentralMeridianChanged;
                _visualizationSettings.OnEquatorOffsetChanged += HandleEquatorOffsetChanged;
            } catch {
                _visualizationSettings = null;
            }
        }

        void UnsubscribeFromVisualizationChanges() {
            if (_visualizationSettings == null) {
                return;
            }

            _visualizationSettings.OnProjectionChanged -= HandleProjectionChanged;
            _visualizationSettings.OnCentralMeridianChanged -= HandleCentralMeridianChanged;
            _visualizationSettings.OnEquatorOffsetChanged -= HandleEquatorOffsetChanged;
            _visualizationSettings = null;
        }

        #endregion

        #region GUI

        void OnGUI() {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawHeader();
            DrawFeatureSelector();
            
            if (_selectedFeature != null) {
                EditorGUILayout.Space(10);
                
                // Forces Section (Foldout)
                _forcesFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(_forcesFoldout, "Forces");
                if (_forcesFoldout) {
                    EditorGUILayout.Space(5);
                    _forceTypeTab = GUILayout.Toolbar(_forceTypeTab, _forceTypeTabs);
                    EditorGUILayout.Space(5);
                    
                    if (_forceTypeTab == 0) {
                        // Point Drivers tab
                        DrawPointDriversList();
                        EditorGUILayout.Space(10);
                        
                        if (GetSelectedPointDriverData() != null) {
                            DrawAnchorPointInput();
                            EditorGUILayout.Space(5);
                            DrawAnchorPresetButtons();
                            EditorGUILayout.Space(5);
                            DrawPointVelocityInput();
                            EditorGUILayout.Space(5);
                            DrawPointPropagationDirection();
                            EditorGUILayout.Space(5);
                        }
                    } else if (_forceTypeTab == 1) {
                        // Trench Drivers tab
                        DrawTrenchDriversList();
                        EditorGUILayout.Space(10);
                        
                        if (GetSelectedTrenchDriverData() != null) {
                            DrawTrenchPointsEditor();
                            EditorGUILayout.Space(5);
                            DrawTrenchVelocityInput();
                            EditorGUILayout.Space(5);
                            DrawTrenchPropagationDirection();
                            EditorGUILayout.Space(5);
                        }
                    } else if (_forceTypeTab == 2) {
                        // Rotational Drivers tab
                        DrawRotationalDriversList();
                        EditorGUILayout.Space(10);
                        
                        if (GetSelectedRotationalDriverData() != null) {
                            DrawRotationalAxisInput();
                            EditorGUILayout.Space(5);
                            DrawRotationalAxisPresetButtons();
                            EditorGUILayout.Space(5);
                            DrawRotationalVelocityInput();
                            EditorGUILayout.Space(5);
                            DrawRotationalPropagationDirection();
                            EditorGUILayout.Space(5);
                        }
                    }
                    
                    DrawKinematicsInfo();
                    EditorGUILayout.Space(5);
                    
                    // DrawKinematicsUtilityButtons();
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Apply & Update", GUILayout.Height(25))) {
                        var featuresManager = FeaturesManager.Instance;
                        if (_selectedFeature != null && featuresManager != null) {
                            Undo.RecordObject(featuresManager, "Apply Kinematics Changes");
                            featuresManager.UpdateFeatureVisualization(_selectedFeature.ID);
                            EditorUtility.SetDirty(featuresManager);
                            SceneView.RepaintAll();

                            int driverCount = _selectedFeature.Children?.FindAll(c => c.IsDriver).Count ?? 0;
                            Debug.Log($"Applied kinematics changes to feature {_selectedFeature.ID}: {driverCount} driver(s)");
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.Space(5);
            
                    // Preview options
                    DrawPreviewOptions();
                }
                EditorGUILayout.EndFoldoutHeaderGroup();
            }

            EditorGUILayout.EndScrollView();
        }

        /// <summary>
        /// Draws the header section.
        /// </summary>
        void DrawHeader() {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Kinematics Tools", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox("Configure force parameters for geological features. Set the anchor point (target location) and velocity for plate motion.", MessageType.Info);
            EditorGUILayout.Space(10);
        }

        /// <summary>
        /// Draws the feature selector dropdown.
        /// </summary>
        void DrawFeatureSelector() {
            EditorGUILayout.LabelField("Feature Selection", EditorStyles.boldLabel);
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                EditorGUILayout.HelpBox("FeaturesManager not found in scene.", MessageType.Warning);
                return;
            }

            var features = featuresManager.Features.ToList();
            if (features.Count == 0) {
                EditorGUILayout.HelpBox("No features available. Create features using the Feature Tools window.", MessageType.Info);
                _selectedFeature = null;
                _selectedFeatureIndex = -1;
                return;
            }

            // Build feature names for dropdown
            var featureNames = new string[features.Count + 1];
            featureNames[0] = "-- Select Feature --";
            for (int i = 0; i < features.Count; i++) {
                var f = features[i];
                bool isActive = f.TemporalRange.IsActiveAtTime(_timelineValue);
                string status = isActive ? "✓" : "○";
                featureNames[i + 1] = $"{status} {f.Type}: {f.ID.Substring(0, 8)}...";
            }

            EditorGUI.BeginChangeCheck();
            _selectedFeatureIndex = EditorGUILayout.Popup("Feature", _selectedFeatureIndex + 1, featureNames) - 1;
            if (EditorGUI.EndChangeCheck()) {
                if (_selectedFeatureIndex >= 0 && _selectedFeatureIndex < features.Count) {
                    _selectedFeature = features[_selectedFeatureIndex];
                    SyncGeographicFromAnchor();
                    UpdatePreview();
                } else {
                    _selectedFeature = null;
                    HidePreview();
                }
            }

            // Validate selection still exists
            if (_selectedFeature != null && !features.Contains(_selectedFeature)) {
                _selectedFeature = null;
                _selectedFeatureIndex = -1;
                HidePreview();
            }

            if (_selectedFeature == null) {
                EditorGUILayout.HelpBox("Select a feature to edit its rotation parameters.", MessageType.Info);
            }
        }

        #endregion

        #region Info Display

        /// <summary>
        /// Draws info display showing geographic coords and computed movement.
        /// </summary>
        void DrawKinematicsInfo() {
            EditorGUILayout.LabelField("Info", EditorStyles.boldLabel);
            
            // Draw box around info
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // Show total driver counts
            int rotationalCount = _selectedFeature?.Children?.FindAll(c => c.Type == FeatureType.RotationalAxisDriver).Count ?? 0;
            int pointCount = _selectedFeature?.Children?.FindAll(c => c.Type == FeatureType.PointVelocityDriver).Count ?? 0;
            int trenchCount = _selectedFeature?.Children?.FindAll(c => c.Type == FeatureType.TrenchVelocityDriver).Count ?? 0;
            EditorGUILayout.LabelField($"Rotational: {rotationalCount} | Point: {pointCount} | Trench: {trenchCount}");
            
            if (_forceTypeTab == 0) {
                // Point driver info
                var currentData = GetSelectedPointDriverData();
                if (currentData != null) {
                    EditorGUILayout.LabelField($"Selected Point Driver: [{_pointDriverState.SelectedIndex}]");
                    
                    Double3 anchor = currentData.AnchorPoint;
                    var (lat, lon) = Sphere.ToGeographic(anchor);
                    
                    string latDir = lat >= 0 ? "N" : "S";
                    string lonDir = lon >= 0 ? "E" : "W";
                    EditorGUILayout.LabelField($"Anchor (Geographic): {System.Math.Abs(lat):F1}°{latDir}, {System.Math.Abs(lon):F1}°{lonDir}");
                    EditorGUILayout.LabelField($"Anchor (Cartesian): ({anchor.x:F3}, {anchor.y:F3}, {anchor.z:F3})");
                    EditorGUILayout.LabelField($"Propagation: {currentData.PropagationDirection}");
                }
            } else if (_forceTypeTab == 1) {
                // Trench driver info
                var currentData = GetSelectedTrenchDriverData();
                if (currentData != null) {
                    EditorGUILayout.LabelField($"Selected Trench Driver: [{_trenchDriverState.SelectedIndex}]");
                    
                    Double3 midpoint = currentData.Midpoint;
                    var (lat, lon) = Sphere.ToGeographic(midpoint);
                    
                    string latDir = lat >= 0 ? "N" : "S";
                    string lonDir = lon >= 0 ? "E" : "W";
                    EditorGUILayout.LabelField($"Midpoint: {System.Math.Abs(lat):F1}°{latDir}, {System.Math.Abs(lon):F1}°{lonDir}");
                    EditorGUILayout.LabelField($"Arc Length: {currentData.TotalArcLengthRadians * Double3.Rad2Deg:F2}°");
                    EditorGUILayout.LabelField($"Propagation: {currentData.PropagationDirection}");
                }
            } else {
                // Rotational driver info
                var currentData = GetSelectedRotationalDriverData();
                if (currentData != null) {
                    EditorGUILayout.LabelField($"Selected Rotational Driver: [{_rotationalDriverState.SelectedIndex}]");
                    
                    Double3 axis = currentData.Axis;
                    var (lat, lon) = Sphere.ToGeographic(axis);
                    
                    string latDir = lat >= 0 ? "N" : "S";
                    string lonDir = lon >= 0 ? "E" : "W";
                    EditorGUILayout.LabelField($"Euler Pole: {System.Math.Abs(lat):F1}°{latDir}, {System.Math.Abs(lon):F1}°{lonDir}");
                    EditorGUILayout.LabelField($"Axis (Cartesian): ({axis.x:F3}, {axis.y:F3}, {axis.z:F3})");
                    EditorGUILayout.LabelField($"Propagation: {currentData.PropagationDirection}");
                }
            }
            
            EditorGUILayout.Space(3);
            
            // Compute total movement at current timeline (sum of all velocities)
            double deltaTime = _timelineValue - _selectedFeature.TemporalRange.StartTimestamp;
            // double totalMovement = 0;
            // if (_selectedFeature.HasPointForces) {
            //     foreach (var force in _selectedFeature.PointForces) {
            //         totalMovement += force.Velocity * deltaTime;
            //     }
            // }
            
            EditorGUILayout.LabelField($"Time since start: {deltaTime:F2} My");
            // EditorGUILayout.LabelField($"Total movement at current time: {totalMovement:F2}°");
            
            // Show temporal state
            var temporalState = _selectedFeature.TemporalRange.GetState(_timelineValue);
            string stateLabel = temporalState == TemporalState.Active ? "Active ✓" : "Non-Existent ○";
            EditorGUILayout.LabelField($"Temporal State: {stateLabel}");
            
            EditorGUILayout.EndVertical();
        }

        #endregion
        
        #region Shared Visualization Helpers
        
        /// <summary>
        /// Applies the given cell colors to the FeatureObject mesh for the selected feature.
        /// Used by tectonic failure visualization.
        /// </summary>
        /// <param name="cellColors">Dictionary mapping cell indices to colors.</param>
        void ApplyCellColorsToSelectedFeatureMesh(Dictionary<int, Color> cellColors) {
            if (_selectedFeature == null) return;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            // Find the FeatureObject for the selected feature
            var featureObject = featuresManager.GetComponentsInChildren<FeatureObject>()
                .FirstOrDefault(fo => fo.FeatureID == _selectedFeature.ID);
            
            if (featureObject != null) {
                featureObject.ApplyCellColorsToMesh(cellColors);
            }
        }
        
        /// <summary>
        /// Restores the FeatureObject mesh to its original colors by regenerating it.
        /// Used when hiding tectonic failure visualization.
        /// </summary>
        void RestoreSelectedFeatureMeshColors() {
            if (_selectedFeature == null) return;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            // Trigger visualization update to restore original colors
            featuresManager.UpdateFeatureVisualization(_selectedFeature.ID);
        }
        
        #endregion
        
        #region Features
        
        /// <summary>
        /// Gets the FeatureObject corresponding to the selected Feature.
        /// </summary>
        FeatureObject GetSelectedFeatureObject() {
            if (_selectedFeature == null)
                return null;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null)
                return null;
            
            return featuresManager.GetComponentsInChildren<FeatureObject>()
                .FirstOrDefault(fo => fo.FeatureID == _selectedFeature.ID);
        }
        
        #endregion
    }
    
    #endregion
}
