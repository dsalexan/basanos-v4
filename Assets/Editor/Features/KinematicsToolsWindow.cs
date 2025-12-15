using System.Collections.Generic;
using System.Linq;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Planet.Kinematics;
using Basanos.Runtime.Planet.Kinematics.Forces;
using Basanos.Topology.DualSubdividedIcosahedron;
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
        
        // Force type tab selection (0 = Point Forces, 1 = Trench Forces, 2 = Rotational Forces, 3 = Stress Analysis)
        private int _forceTypeTab = 0;
        private static readonly string[] _forceTypeTabs = { "Point Forces", "Trench Forces", "Rotational Forces", "Stress Analysis" };
        
        // Point force list selection
        private int _selectedForceIndex = 0;
        private Vector2 _forceListScrollPos;
        
        // Trench force list selection
        private int _selectedTrenchForceIndex = 0;
        private Vector2 _trenchForceListScrollPos;
        
        // Trench force endpoint setting mode (0 = none, 1 = setting start, 2 = setting end)
        private int _trenchEndpointMode = 0;
        
        // Rotational force list selection
        private int _selectedRotationalForceIndex = 0;
        private Vector2 _rotationalForceListScrollPos;
        
        // Kinematics input mode
        private bool _useGeographicInput = false;
        private double _anchorLatitude = 0.0;
        private double _anchorLongitude = 0.0;
        
        // Interaction references for "From Selection" feature
        private InteractionManager _interactionManager;
        private InteractionController _interactionController;
        private CellRegionSpec? _currentSelection;
        private HashSet<int> _currentSelectionCells;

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
            
            AutoFindInteractionTargets();
            SubscribeInteractionEvents();
            SubscribeTimelineEvents();
        }

        void OnDisable() {
            UnsubscribeInteractionEvents();
            UnsubscribeTimelineEvents();
            HidePreview();
        }

        #endregion

        #region Event Handlers

        void HandleSelectionChanged(CellRegionSpec? selection, HashSet<int> cells) {
            _currentSelection = selection;
            _currentSelectionCells = cells;
            Repaint();
        }

        void HandleTimeChanged(double newTime) {
            _timelineValue = newTime;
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
                
                // Force type tabs
                _forceTypeTab = GUILayout.Toolbar(_forceTypeTab, _forceTypeTabs);
                EditorGUILayout.Space(5);
                
                if (_forceTypeTab == 0) {
                    // Point Forces tab
                    DrawForcesList();
                    EditorGUILayout.Space(10);
                    
                    // Only show force editing if there's a selected force
                    if (_selectedFeature.HasForces && _selectedForceIndex >= 0 && _selectedForceIndex < _selectedFeature.Forces.Count) {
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
                    if (_selectedFeature.HasTrenchForces && _selectedTrenchForceIndex >= 0 && _selectedTrenchForceIndex < _selectedFeature.TrenchForces.Count) {
                        DrawTrenchEndpointsInput();
                        EditorGUILayout.Space(5);
                        DrawTrenchVelocityInput();
                        EditorGUILayout.Space(5);
                    }
                } else if (_forceTypeTab == 2) {
                    // Rotational Forces tab
                    DrawRotationalForcesList();
                    EditorGUILayout.Space(10);
                    
                    // Only show rotational editing if there's a selected rotational force
                    if (_selectedFeature.HasRotationalForces && _selectedRotationalForceIndex >= 0 && _selectedRotationalForceIndex < _selectedFeature.RotationalForces.Count) {
                        DrawRotationalAxisInput();
                        EditorGUILayout.Space(5);
                        DrawRotationalAxisPresetButtons();
                        EditorGUILayout.Space(5);
                        DrawRotationalVelocityInput();
                        EditorGUILayout.Space(5);
                    }
                } else {
                    // Stress Analysis tab
                    DrawStressAnalysisUI();
                }
                
                // Only show kinematics info for force tabs
                if (_forceTypeTab < 3) {
                    DrawKinematicsInfo();
                    EditorGUILayout.Space(5);
                    DrawKinematicsUtilityButtons();
                }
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
                bool isActive = f.IsActiveAtTime(_timelineValue);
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
            int forceCount = _selectedFeature.HasForces ? _selectedFeature.Forces.Count : 0;
            int trenchCount = _selectedFeature.HasTrenchForces ? _selectedFeature.TrenchForces.Count : 0;
            int rotationalCount = _selectedFeature.HasRotationalForces ? _selectedFeature.RotationalForces.Count : 0;
            EditorGUILayout.LabelField($"Point: {forceCount} | Trench: {trenchCount} | Rotational: {rotationalCount}");
            
            if (_forceTypeTab == 0) {
                // Point force info
                var currentForce = GetSelectedForce();
                if (currentForce != null) {
                    EditorGUILayout.LabelField($"Selected Point Force: [{_selectedForceIndex}]");
                    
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
                    EditorGUILayout.LabelField($"Selected Trench Force: [{_selectedTrenchForceIndex}]");
                    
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
                    EditorGUILayout.LabelField($"Selected Rotational Force: [{_selectedRotationalForceIndex}]");
                    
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
            double deltaTime = _timelineValue - _selectedFeature.StartTimestamp;
            double totalMovement = 0;
            if (_selectedFeature.HasForces) {
                foreach (var force in _selectedFeature.Forces) {
                    totalMovement += force.Velocity * deltaTime;
                }
            }
            
            EditorGUILayout.LabelField($"Time since start: {deltaTime:F2} My");
            EditorGUILayout.LabelField($"Total movement at current time: {totalMovement:F2}°");
            
            // Show temporal state
            var temporalState = _selectedFeature.GetTemporalState(_timelineValue);
            string stateLabel = temporalState == TemporalState.Active ? "Active ✓" : "Non-Existent ○";
            EditorGUILayout.LabelField($"Temporal State: {stateLabel}");
            
            EditorGUILayout.EndVertical();
        }

        #endregion

        #region Utility Buttons

        /// <summary>
        /// Draws utility buttons for kinematics operations.
        /// </summary>
        void DrawKinematicsUtilityButtons() {
            EditorGUILayout.BeginHorizontal();
            
            // Normalize Anchor button
            if (GUILayout.Button("Normalize Anchor", GUILayout.Height(25))) {
                NormalizeAnchor();
            }
            
            // Apply & Update button
            if (GUILayout.Button("Apply & Update", GUILayout.Height(25))) {
                ApplyKinematicsAndUpdate();
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(5);
            
            // Preview options
            DrawPreviewOptions();
        }

        /// <summary>
        /// Normalizes the anchor point to unit length.
        /// </summary>
        void NormalizeAnchor() {
            var currentForce = GetSelectedForce();
            if (currentForce == null) return;
            
            Double3 anchor = currentForce.AnchorPoint;
            if (anchor.sqrMagnitude > Double3.kEpsilon) {
                SetSelectedForce(new PointTractionForce(anchor.normalized, currentForce.Velocity));
                SyncGeographicFromAnchor();
                EditorUtility.SetDirty(FeaturesManager.Instance);
            }
        }

        /// <summary>
        /// Applies kinematics changes and updates the feature visualization.
        /// </summary>
        void ApplyKinematicsAndUpdate() {
            if (_selectedFeature == null) return;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            Undo.RecordObject(featuresManager, "Apply Kinematics Changes");
            featuresManager.UpdateFeatureVisualization(_selectedFeature.ID);
            EditorUtility.SetDirty(featuresManager);
            SceneView.RepaintAll();
            
            int forceCount = _selectedFeature.HasForces ? _selectedFeature.Forces.Count : 0;
            Debug.Log($"Applied kinematics changes to feature {_selectedFeature.ID}: {forceCount} force(s)");
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Gets the currently selected force, or null if none.
        /// </summary>
        PointTractionForce? GetSelectedForce() {
            if (_selectedFeature == null || !_selectedFeature.HasForces) return null;
            if (_selectedForceIndex < 0 || _selectedForceIndex >= _selectedFeature.Forces.Count) return null;
            return _selectedFeature.Forces[_selectedForceIndex];
        }

        /// <summary>
        /// Sets the currently selected force, preserving Color and IsPreviewVisible.
        /// </summary>
        void SetSelectedForce(PointTractionForce force) {
            if (_selectedFeature == null || !_selectedFeature.HasForces) return;
            if (_selectedForceIndex < 0 || _selectedForceIndex >= _selectedFeature.Forces.Count) return;
            
            // Preserve existing Color and IsPreviewVisible if not explicitly set
            var existing = _selectedFeature.Forces[_selectedForceIndex];
            _selectedFeature.Forces[_selectedForceIndex] = new PointTractionForce(
                force.AnchorPoint,
                force.Velocity,
                existing.Color,
                existing.IsPreviewVisible
            );
        }

        /// <summary>
        /// Syncs the geographic latitude/longitude cache from the current anchor.
        /// </summary>
        void SyncGeographicFromAnchor() {
            var force = GetSelectedForce();
            if (force == null) return;
            var (lat, lon) = Sphere.ToGeographic(force.AnchorPoint);
            _anchorLatitude = lat;
            _anchorLongitude = lon;
        }

        /// <summary>
        /// Gets the currently selected rotational force, or null if none.
        /// </summary>
        RotationalAxisForce GetSelectedRotationalForce() {
            if (_selectedFeature == null || !_selectedFeature.HasRotationalForces) return null;
            if (_selectedRotationalForceIndex < 0 || _selectedRotationalForceIndex >= _selectedFeature.RotationalForces.Count) return null;
            return _selectedFeature.RotationalForces[_selectedRotationalForceIndex];
        }

        /// <summary>
        /// Sets the currently selected rotational force.
        /// </summary>
        void SetSelectedRotationalForce(RotationalAxisForce force) {
            if (_selectedFeature == null || !_selectedFeature.HasRotationalForces) return;
            if (_selectedRotationalForceIndex < 0 || _selectedRotationalForceIndex >= _selectedFeature.RotationalForces.Count) return;
            _selectedFeature.RotationalForces[_selectedRotationalForceIndex] = force;
        }

        void AutoFindInteractionTargets() {
            _interactionManager ??= FindFirstObjectByType<InteractionManager>();
            _interactionController ??= _interactionManager != null ? _interactionManager.controller : FindFirstObjectByType<InteractionController>();
            _currentSelection = GetCurrentSelectionSpec();
            _currentSelectionCells = _interactionController != null ? _interactionController.SelectedRegionCells : null;
        }

        void SubscribeInteractionEvents() {
            if (_interactionController == null) return;
            _interactionController.SelectedRegionChanged += HandleSelectionChanged;
        }

        void UnsubscribeInteractionEvents() {
            if (_interactionController == null) return;
            _interactionController.SelectedRegionChanged -= HandleSelectionChanged;
        }

        void SubscribeTimelineEvents() {
            if (Timeline.Instance != null) Timeline.Instance.OnTimeChanged += HandleTimeChanged;
        }

        void UnsubscribeTimelineEvents() {
            if (Timeline.Instance != null) Timeline.Instance.OnTimeChanged -= HandleTimeChanged;
        }

        CellRegionSpec? GetCurrentSelectionSpec() {
            if (_interactionController == null) return null;
            if (_interactionController.SelectedRegionCells != null && _interactionController.SelectedRegionCells.Count > 0)
                return _interactionController.SelectedRegionSpec;
            if (_interactionController.HoveredRegionCells != null && _interactionController.HoveredRegionCells.Count > 0)
                return _interactionController.HoveredRegionSpec;
            return null;
        }

        #endregion
    }
    
    #endregion
}
