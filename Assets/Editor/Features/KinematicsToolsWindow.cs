using System.Collections.Generic;
using System.Linq;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Features.Timeline;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    #region KinematicsToolsWindow
    
    /// <summary>
    /// Units for velocity input.
    /// </summary>
    public enum VelocityUnit {
        CmPerYear,
        DegPerMillionYears
    }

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
        private bool _analysisFoldout = true;
        
        // Force type tab selection (0 = Point Forces, 1 = Trench Forces, 2 = Rotational Forces)
        private int _forceTypeTab = 0;
        private static readonly string[] _forceTypeTabs = { "Point Forces", "Trench Forces", "Rotational Forces" };
        
        // Trench force endpoint setting mode (0 = none, 1 = setting start, 2 = setting end)
        private int _trenchEndpointMode = 0;
        
        // Kinematics input mode
        private bool _useGeographicInput = false;
        private double _anchorLatitude = 0.0;
        private double _anchorLongitude = 0.0;
        
        // Interaction references for "From Selection" feature
        private InteractionManager _interactionManager;
        private InteractionController _interactionController;
        private CellRegionSpec? CurrentSelection => _interactionController.SelectedRegionSpec;
        private HashSet<int> CurrentSelectionCells => _interactionController.SelectedRegionCells;
        private int CurrentSelectionAnchorCell => _interactionController.SelectedAnchorCell;
        private Double3 CurrentSelectionAnchorPosition => _interactionController.SelectedAnchorPosition;
        private bool HasSelection => CurrentSelection != null && CurrentSelectionCells != null && CurrentSelectionCells.Count > 0;

        // Velocity unit state
        private VelocityUnit _selectedVelocityUnit = VelocityUnit.CmPerYear;
        private static readonly string[] _velocityUnitNames = { "cm/y", "°/My" };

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
            PlanetSettings.OnProjectionChanged += HandleProjectionChanged;
        }

        void OnDisable() {
            _interactionController.SelectedRegionChanged -= HandleSelectionChanged;
            if (Timeline.Instance != null) Timeline.Instance.OnTimeChanged -= HandleTimeChanged;
            PlanetSettings.OnProjectionChanged -= HandleProjectionChanged;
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

        void HandleProjectionChanged(PlanetMeshSettings.GridMode newMode) {
            // Refresh force visualizations when projection mode changes
            UpdatePreview();
            Repaint();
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
                        // Point Forces tab
                        DrawForcesList();
                        EditorGUILayout.Space(10);
                        
                        // Only show force editing if there's a selected force
                        if (GetSelectedPointForce() != null) {
                            DrawAnchorPointInput();
                            EditorGUILayout.Space(5);
                            DrawAnchorPresetButtons();
                            EditorGUILayout.Space(5);
                            DrawVelocityInput();
                            EditorGUILayout.Space(5);
                        }
                    } else if (_forceTypeTab == 1) {
                        // Trench Forces tab
                        DrawTrenchForcesList();
                        EditorGUILayout.Space(10);
                        
                        // Only show trench editing if there's a selected trench force
                        if (GetSelectedTrenchForce() != null) {
                            DrawTrenchPointsEditor();
                            EditorGUILayout.Space(5);
                            DrawTrenchVelocityInput();
                            EditorGUILayout.Space(5);
                        }
                    } else if (_forceTypeTab == 2) {
                        // Rotational Forces tab
                        DrawRotationalForcesList();
                        EditorGUILayout.Space(10);
                        
                        // Only show rotational editing if there's a selected rotational force
                        if (GetSelectedRotationalForce() != null) {
                            DrawRotationalAxisInput();
                            EditorGUILayout.Space(5);
                            DrawRotationalAxisPresetButtons();
                            EditorGUILayout.Space(5);
                            DrawRotationalVelocityInput();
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

                            int forceCount = _selectedFeature.ForceCount();
                            Debug.Log($"Applied kinematics changes to feature {_selectedFeature.ID}: {forceCount} force(s)");
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.Space(5);
            
                    // Preview options
                    DrawPreviewOptions();
                }
                EditorGUILayout.EndFoldoutHeaderGroup();
                
                EditorGUILayout.Space(10);
                
                // Analysis Section (Foldout)
                _analysisFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(_analysisFoldout, "Edge Failure Analysis");
                if (_analysisFoldout) {
                    EditorGUILayout.Space(5);
                    DrawEdgeFailureUI();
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
            
            // Show total forces count
            int rotationalCount = _selectedFeature.ForceCount(KinematicDriverType.RotationalAxisVelocity);
            int pointCount = _selectedFeature.ForceCount(KinematicDriverType.PointVelocity);
            int trenchCount = _selectedFeature.ForceCount(KinematicDriverType.TrenchVelocity);
            EditorGUILayout.LabelField($"Rotational: {rotationalCount} | Point: {pointCount} | Trench: {trenchCount}");
            
            if (_forceTypeTab == 0) {
                // Point force info
                var currentForce = GetSelectedPointForce();
                if (currentForce != null) {
                    EditorGUILayout.LabelField($"Selected Point Force: [{_pointForceState.SelectedIndex}]");
                    
                    // Display anchor as geographic coordinates
                    Double3 anchor = currentForce.AnchorPoint;
                    var (lat, lon) = Sphere.ToGeographic(anchor);
                    
                    string latDir = lat >= 0 ? "N" : "S";
                    string lonDir = lon >= 0 ? "E" : "W";
                    EditorGUILayout.LabelField($"Anchor (Geographic): {System.Math.Abs(lat):F1}°{latDir}, {System.Math.Abs(lon):F1}°{lonDir}");
                    
                    // Display anchor as cartesian (normalized)
                    EditorGUILayout.LabelField($"Anchor (Cartesian): ({anchor.x:F3}, {anchor.y:F3}, {anchor.z:F3})");
                    
                    // Display anchor magnitude (should be 1.0 if normalized)
                    double magnitude = anchor.magnitude;
                    string magnitudeStatus = System.Math.Abs(magnitude - 1.0) < 0.001 ? "✓" : "⚠";
                    EditorGUILayout.LabelField($"Anchor Magnitude: {magnitude:F4} {magnitudeStatus}");
                }
            } else if (_forceTypeTab == 1) {
                // Trench force info
                var currentTrench = GetSelectedTrenchForce();
                if (currentTrench != null) {
                    EditorGUILayout.LabelField($"Selected Trench Force: [{_trenchForceState.SelectedIndex}]");
                    
                    // Display midpoint as geographic coordinates
                    Double3 midpoint = currentTrench.Midpoint;
                    var (lat, lon) = Sphere.ToGeographic(midpoint);
                    
                    string latDir = lat >= 0 ? "N" : "S";
                    string lonDir = lon >= 0 ? "E" : "W";
                    EditorGUILayout.LabelField($"Midpoint: {System.Math.Abs(lat):F1}°{latDir}, {System.Math.Abs(lon):F1}°{lonDir}");
                    
                    // Display arc length
                    double arcLengthDeg = currentTrench.ArcLengthRadians * Double3.Rad2Deg;
                    EditorGUILayout.LabelField($"Arc Length: {arcLengthDeg:F2}°");
                }
            } else {
                // Rotational force info
                var currentRotational = GetSelectedRotationalForce();
                if (currentRotational != null) {
                    EditorGUILayout.LabelField($"Selected Rotational Force: [{_rotationalForceState.SelectedIndex}]");
                    
                    // Display axis as geographic coordinates (Euler pole)
                    Double3 axis = currentRotational.Axis;
                    var (lat, lon) = Sphere.ToGeographic(axis);
                    
                    string latDir = lat >= 0 ? "N" : "S";
                    string lonDir = lon >= 0 ? "E" : "W";
                    EditorGUILayout.LabelField($"Euler Pole: {System.Math.Abs(lat):F1}°{latDir}, {System.Math.Abs(lon):F1}°{lonDir}");
                    
                    // Display axis as cartesian (normalized)
                    EditorGUILayout.LabelField($"Axis (Cartesian): ({axis.x:F3}, {axis.y:F3}, {axis.z:F3})");
                    
                    // Display axis magnitude (should be 1.0 if normalized)
                    double magnitude = axis.magnitude;
                    string magnitudeStatus = System.Math.Abs(magnitude - 1.0) < 0.001 ? "✓" : "⚠";
                    EditorGUILayout.LabelField($"Axis Magnitude: {magnitude:F4} {magnitudeStatus}");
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
