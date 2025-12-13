using System.Collections.Generic;
using System.Linq;
using Basanos.Interaction.Runtime;
using Basanos.Runtime;
using Basanos.Runtime.Features;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Editor window for managing feature kinematics (rotation parameters).
    /// Provides tools for setting rotation axis, angular velocity, and visualizing rotation state.
    /// </summary>
    public class KinematicsToolsWindow : EditorWindow {
        #region Fields

        private Vector2 _scrollPos;
        private Feature _selectedFeature;
        private int _selectedFeatureIndex = -1;
        private double _timelineValue = 0.0;
        
        // Rotation list selection
        private int _selectedRotationIndex = 0;
        private Vector2 _rotationListScrollPos;
        
        // Kinematics input mode
        private bool _useGeographicInput = false;
        private double _axisLatitude = 90.0;  // Default to north pole (Y-axis)
        private double _axisLongitude = 0.0;
        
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
                DrawRotationsList();
                EditorGUILayout.Space(10);
                
                // Only show rotation editing if there's a selected rotation
                if (_selectedFeature.HasRotations && _selectedRotationIndex >= 0 && _selectedRotationIndex < _selectedFeature.Rotations.Count) {
                    DrawRotationAxisInput();
                    EditorGUILayout.Space(5);
                    DrawAxisPresetButtons();
                    EditorGUILayout.Space(5);
                    DrawAngularVelocityInput();
                    EditorGUILayout.Space(5);
                }
                
                DrawKinematicsInfo();
                EditorGUILayout.Space(5);
                DrawKinematicsUtilityButtons();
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
            EditorGUILayout.HelpBox("Configure rotation parameters for geological features. Set the Euler pole (rotation axis) and angular velocity for plate motion.", MessageType.Info);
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
                    SyncGeographicFromAxis();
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

        #region Rotations List

        /// <summary>
        /// Draws the list of rotations for the selected feature.
        /// </summary>
        void DrawRotationsList() {
            EditorGUILayout.LabelField("Rotations", EditorStyles.boldLabel);
            
            if (_selectedFeature.Rotations == null) {
                _selectedFeature.Rotations = new List<FeatureKinematics.FeatureRotation>();
            }
            
            // Add rotation button and Show/Hide All buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Add Rotation", GUILayout.Height(25))) {
                Undo.RecordObject(FeaturesManager.Instance, "Add Rotation");
                // Auto-assign color from palette
                int colorIndex = _selectedFeature.Rotations.Count % FeatureKinematics.FeatureRotation.DefaultColors.Length;
                Color autoColor = FeatureKinematics.FeatureRotation.DefaultColors[colorIndex];
                _selectedFeature.Rotations.Add(new FeatureKinematics.FeatureRotation(Double3.up, 0.0, autoColor, true));
                _selectedRotationIndex = _selectedFeature.Rotations.Count - 1;
                SyncGeographicFromAxis();
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            EditorGUILayout.EndHorizontal();
            
            if (_selectedFeature.Rotations.Count == 0) {
                EditorGUILayout.HelpBox("No rotations defined. Add a rotation to configure plate motion.", MessageType.Info);
                return;
            }
            
            // Show All / Hide All buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Show All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, "Show All Rotations");
                for (int i = 0; i < _selectedFeature.Rotations.Count; i++) {
                    var rot = _selectedFeature.Rotations[i];
                    _selectedFeature.Rotations[i] = new FeatureKinematics.FeatureRotation(rot.Axis, rot.AngularVelocity, rot.Color, true);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            if (GUILayout.Button("Hide All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, "Hide All Rotations");
                for (int i = 0; i < _selectedFeature.Rotations.Count; i++) {
                    var rot = _selectedFeature.Rotations[i];
                    _selectedFeature.Rotations[i] = new FeatureKinematics.FeatureRotation(rot.Axis, rot.AngularVelocity, rot.Color, false);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            EditorGUILayout.EndHorizontal();
            
            // Clamp selected index
            if (_selectedRotationIndex >= _selectedFeature.Rotations.Count) {
                _selectedRotationIndex = _selectedFeature.Rotations.Count - 1;
            }
            if (_selectedRotationIndex < 0) {
                _selectedRotationIndex = 0;
            }
            
            EditorGUILayout.Space(5);
            
            // List of rotations
            _rotationListScrollPos = EditorGUILayout.BeginScrollView(_rotationListScrollPos, GUILayout.MaxHeight(180));
            
            for (int i = 0; i < _selectedFeature.Rotations.Count; i++) {
                var rotation = _selectedFeature.Rotations[i];
                bool isSelected = i == _selectedRotationIndex;
                
                EditorGUILayout.BeginHorizontal(isSelected ? EditorStyles.helpBox : EditorStyles.inspectorDefaultMargins);
                
                // Visibility toggle (eye icon via checkbox)
                EditorGUI.BeginChangeCheck();
                bool isVisible = EditorGUILayout.Toggle(rotation.IsPreviewVisible, GUILayout.Width(20));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, "Toggle Rotation Visibility");
                    _selectedFeature.Rotations[i] = new FeatureKinematics.FeatureRotation(rotation.Axis, rotation.AngularVelocity, rotation.Color, isVisible);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
                
                // Color field
                EditorGUI.BeginChangeCheck();
                Color newColor = EditorGUILayout.ColorField(GUIContent.none, rotation.Color, false, false, false, GUILayout.Width(40));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, "Change Rotation Color");
                    _selectedFeature.Rotations[i] = new FeatureKinematics.FeatureRotation(rotation.Axis, rotation.AngularVelocity, newColor, rotation.IsPreviewVisible);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
                
                // Selection indicator
                if (isSelected) {
                    EditorGUILayout.LabelField("►", GUILayout.Width(15));
                } else {
                    EditorGUILayout.LabelField(" ", GUILayout.Width(15));
                }
                
                // Rotation info button
                var (lat, lon) = Sphere.ToGeographic(rotation.Axis);
                string axisInfo = $"({lat:F1}°, {lon:F1}°)";
                string velocityInfo = $"ω: {rotation.AngularVelocity:F2}°/My";
                
                if (GUILayout.Button($"[{i}] {axisInfo} | {velocityInfo}", isSelected ? EditorStyles.boldLabel : EditorStyles.label)) {
                    _selectedRotationIndex = i;
                    SyncGeographicFromAxis();
                    UpdatePreview();
                }
                
                // Remove button
                if (GUILayout.Button("✕", GUILayout.Width(25))) {
                    Undo.RecordObject(FeaturesManager.Instance, "Remove Rotation");
                    _selectedFeature.Rotations.RemoveAt(i);
                    if (_selectedRotationIndex >= _selectedFeature.Rotations.Count) {
                        _selectedRotationIndex = System.Math.Max(0, _selectedFeature.Rotations.Count - 1);
                    }
                    if (_selectedFeature.Rotations.Count > 0) {
                        SyncGeographicFromAxis();
                    }
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                    GUIUtility.ExitGUI();
                }
                
                EditorGUILayout.EndHorizontal();
            }
            
            EditorGUILayout.EndScrollView();
        }

        #endregion

        #region Rotation Axis Input

        /// <summary>
        /// Draws the rotation axis input controls.
        /// </summary>
        void DrawRotationAxisInput() {
            EditorGUILayout.LabelField("Rotation Axis", EditorStyles.boldLabel);
            
            // Input mode toggle
            _useGeographicInput = EditorGUILayout.Toggle("Use Geographic Input", _useGeographicInput);
            
            EditorGUI.BeginChangeCheck();
            
            if (_useGeographicInput) {
                DrawGeographicAxisInput();
            } else {
                DrawCartesianAxisInput();
            }
        }

        /// <summary>
        /// Draws geographic (latitude/longitude) axis input.
        /// </summary>
        void DrawGeographicAxisInput() {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Latitude:", GUILayout.Width(60));
            _axisLatitude = EditorGUILayout.DoubleField(_axisLatitude, GUILayout.Width(80));
            EditorGUILayout.LabelField("°", GUILayout.Width(15));
            EditorGUILayout.LabelField("Longitude:", GUILayout.Width(70));
            _axisLongitude = EditorGUILayout.DoubleField(_axisLongitude, GUILayout.Width(80));
            EditorGUILayout.LabelField("°", GUILayout.Width(15));
            EditorGUILayout.EndHorizontal();
            
            if (EditorGUI.EndChangeCheck()) {
                var currentRotation = GetSelectedRotation();
                if (currentRotation == null) return;
                
                // Clamp latitude to valid range
                _axisLatitude = System.Math.Clamp(_axisLatitude, -90.0, 90.0);
                _axisLongitude = System.Math.Clamp(_axisLongitude, -180.0, 180.0);
                
                // Convert geographic to cartesian and update rotation
                Double3 newAxis = Sphere.FromGeographic(_axisLatitude, _axisLongitude);
                SetSelectedRotation(new FeatureKinematics.FeatureRotation(newAxis, currentRotation.Value.AngularVelocity));
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }

        /// <summary>
        /// Draws cartesian (x, y, z) axis input.
        /// </summary>
        void DrawCartesianAxisInput() {
            var currentRotation = GetSelectedRotation();
            if (currentRotation == null) return;
            
            Double3 currentAxis = currentRotation.Value.Axis;
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("X:", GUILayout.Width(20));
            double x = EditorGUILayout.DoubleField(currentAxis.x, GUILayout.Width(70));
            EditorGUILayout.LabelField("Y:", GUILayout.Width(20));
            double y = EditorGUILayout.DoubleField(currentAxis.y, GUILayout.Width(70));
            EditorGUILayout.LabelField("Z:", GUILayout.Width(20));
            double z = EditorGUILayout.DoubleField(currentAxis.z, GUILayout.Width(70));
            EditorGUILayout.EndHorizontal();
            
            if (EditorGUI.EndChangeCheck()) {
                Double3 newAxis = new Double3(x, y, z);
                if (newAxis.sqrMagnitude > Double3.kEpsilon) {
                    SetSelectedRotation(new FeatureKinematics.FeatureRotation(newAxis.normalized, currentRotation.Value.AngularVelocity));
                    SyncGeographicFromAxis();
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
            }
            
            // Keep geographic values synced
            SyncGeographicFromAxis();
        }

        #endregion

        #region Angular Velocity

        /// <summary>
        /// Draws the angular velocity input field.
        /// </summary>
        void DrawAngularVelocityInput() {
            var currentRotation = GetSelectedRotation();
            if (currentRotation == null) return;
            
            EditorGUILayout.LabelField("Angular Velocity", EditorStyles.boldLabel);
            
            EditorGUI.BeginChangeCheck();
            
            EditorGUILayout.BeginHorizontal();
            double velocity = EditorGUILayout.DoubleField("Speed (deg/My)", currentRotation.Value.AngularVelocity);
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.LabelField("(Positive = counterclockwise from axis)", EditorStyles.miniLabel);
            
            if (EditorGUI.EndChangeCheck()) {
                SetSelectedRotation(new FeatureKinematics.FeatureRotation(currentRotation.Value.Axis, velocity));
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }

        #endregion

        #region Axis Presets

        /// <summary>
        /// Draws preset buttons for common axis configurations.
        /// </summary>
        void DrawAxisPresetButtons() {
            EditorGUILayout.LabelField("Axis Presets", EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            
            if (GUILayout.Button("Y-Axis (Polar)", GUILayout.Height(25))) {
                SetRotationAxis(Double3.up);
            }
            
            if (GUILayout.Button("X-Axis", GUILayout.Height(25))) {
                SetRotationAxis(Double3.right);
            }
            
            if (GUILayout.Button("Z-Axis", GUILayout.Height(25))) {
                SetRotationAxis(Double3.forward);
            }
            
            EditorGUILayout.EndHorizontal();
            
            // From Selection button (uses centroid of current selection)
            bool hasSelection = _currentSelection != null && _currentSelectionCells != null && _currentSelectionCells.Count > 0;
            EditorGUI.BeginDisabledGroup(!hasSelection);
            if (GUILayout.Button("From Selection (Centroid)", GUILayout.Height(25))) {
                SetAxisFromSelection();
            }
            EditorGUI.EndDisabledGroup();
            
            if (!hasSelection) {
                EditorGUILayout.LabelField("(Use Interaction tools to select cells)", EditorStyles.miniLabel);
            }
        }

        /// <summary>
        /// Sets the rotation axis to the specified value.
        /// </summary>
        void SetRotationAxis(Double3 axis) {
            var currentRotation = GetSelectedRotation();
            if (currentRotation == null) return;
            
            SetSelectedRotation(new FeatureKinematics.FeatureRotation(axis.normalized, currentRotation.Value.AngularVelocity));
            SyncGeographicFromAxis();
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }

        /// <summary>
        /// Sets the rotation axis from the current cell selection centroid.
        /// </summary>
        void SetAxisFromSelection() {
            if (_selectedFeature == null || _currentSelection == null || _currentSelectionCells == null || _currentSelectionCells.Count == 0) return;
            
            // Calculate centroid of selected cells
            var dual = Builder.GetOrBuild(_currentSelection.Value.Vertex.Resolution);
            Double3 centroid = Double3.zero;
            int count = 0;
            
            foreach (var cellIndex in _currentSelectionCells) {
                var cell = dual.GetCell(cellIndex);
                if (cell != null) {
                    centroid += cell.Centre;
                    count++;
                }
            }
            
            if (count > 0) {
                centroid = (centroid / count).normalized;
                SetRotationAxis(centroid);
            }
        }

        #endregion

        #region Info Display

        /// <summary>
        /// Draws info display showing geographic coords and computed rotation.
        /// </summary>
        void DrawKinematicsInfo() {
            EditorGUILayout.LabelField("Info", EditorStyles.boldLabel);
            
            // Draw box around info
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // Show total rotations count
            int rotationCount = _selectedFeature.HasRotations ? _selectedFeature.Rotations.Count : 0;
            EditorGUILayout.LabelField($"Total Rotations: {rotationCount}");
            
            var currentRotation = GetSelectedRotation();
            if (currentRotation != null) {
                EditorGUILayout.LabelField($"Selected Rotation: [{_selectedRotationIndex}]");
                
                // Display axis as geographic coordinates
                Double3 axis = currentRotation.Value.Axis;
                var (lon, lat) = Sphere.ToGeographic(axis);
                
                string latDir = lat >= 0 ? "N" : "S";
                string lonDir = lon >= 0 ? "E" : "W";
                EditorGUILayout.LabelField($"Axis (Geographic): {System.Math.Abs(lat):F1}°{latDir}, {System.Math.Abs(lon):F1}°{lonDir}");
                
                // Display axis as cartesian (normalized)
                EditorGUILayout.LabelField($"Axis (Cartesian): ({axis.x:F3}, {axis.y:F3}, {axis.z:F3})");
                
                // Display axis magnitude (should be 1.0 if normalized)
                double magnitude = axis.magnitude;
                string magnitudeStatus = System.Math.Abs(magnitude - 1.0) < 0.001 ? "✓" : "⚠";
                EditorGUILayout.LabelField($"Axis Magnitude: {magnitude:F4} {magnitudeStatus}");
            }
            
            EditorGUILayout.Space(3);
            
            // Compute total rotation at current timeline (sum of all rotations)
            double deltaTime = _timelineValue - _selectedFeature.StartTimestamp;
            double totalRotation = 0;
            if (_selectedFeature.HasRotations) {
                foreach (var rot in _selectedFeature.Rotations) {
                    totalRotation += rot.AngularVelocity * deltaTime;
                }
            }
            double rotationAtCurrentTime = totalRotation;
            
            EditorGUILayout.LabelField($"Time since start: {deltaTime:F2} My");
            EditorGUILayout.LabelField($"Rotation at current time: {rotationAtCurrentTime:F2}°");
            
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
            
            // Normalize Axis button
            if (GUILayout.Button("Normalize Axis", GUILayout.Height(25))) {
                NormalizeAxis();
            }
            
            // Apply & Update button
            if (GUILayout.Button("Apply & Update", GUILayout.Height(25))) {
                ApplyKinematicsAndUpdate();
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(5);
            
            // Preview options (motion arc mode)
            DrawPreviewOptions();
        }

        /// <summary>
        /// Draws the preview options (composite toggle, motion arc mode dropdown, and fixed length toggle).
        /// </summary>
        void DrawPreviewOptions() {
            bool hasKinematicsManager = KinematicsManager.Instance != null;
            
            EditorGUI.BeginDisabledGroup(!hasKinematicsManager);
            
            var renderer = KinematicsManager.Instance?.PreviewRenderer;
            if (renderer != null) {
                // Composite rotation toggle
                EditorGUI.BeginChangeCheck();
                renderer.ShowCompositeRotation = EditorGUILayout.Toggle("Show Composite", renderer.ShowCompositeRotation);
                if (EditorGUI.EndChangeCheck()) {
                    UpdatePreview();
                }
                
                // Disable motion mode when composite is active (forces Cell mode)
                EditorGUI.BeginDisabledGroup(renderer.ShowCompositeRotation);
                
                // Motion arc mode dropdown
                EditorGUI.BeginChangeCheck();
                renderer.MotionMode = (MotionArcMode)EditorGUILayout.EnumPopup("Motion Arc Mode", renderer.MotionMode);
                if (EditorGUI.EndChangeCheck()) {
                    UpdatePreview();
                }
                
                EditorGUI.EndDisabledGroup();
                
                // Fixed arc length toggle (available in all modes including composite)
                EditorGUI.BeginChangeCheck();
                renderer.UseFixedArcLength = EditorGUILayout.Toggle("Fixed Arc Length", renderer.UseFixedArcLength);
                if (EditorGUI.EndChangeCheck()) {
                    UpdatePreview();
                }
            }
            
            EditorGUI.EndDisabledGroup();
            
            if (!hasKinematicsManager) {
                EditorGUILayout.HelpBox("Add KinematicsManager as a child of FeaturesManager to enable preview.", MessageType.Info);
            }
            
            EditorGUILayout.HelpBox("Use visibility toggles (✓) next to each rotation to show/hide individual rotations.", MessageType.None);
        }

        /// <summary>
        /// Normalizes the rotation axis to unit length.
        /// </summary>
        void NormalizeAxis() {
            var currentRotation = GetSelectedRotation();
            if (currentRotation == null) return;
            
            Double3 axis = currentRotation.Value.Axis;
            if (axis.sqrMagnitude > Double3.kEpsilon) {
                SetSelectedRotation(new FeatureKinematics.FeatureRotation(axis.normalized, currentRotation.Value.AngularVelocity));
                SyncGeographicFromAxis();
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
            
            int rotationCount = _selectedFeature.HasRotations ? _selectedFeature.Rotations.Count : 0;
            Debug.Log($"Applied kinematics changes to feature {_selectedFeature.ID}: {rotationCount} rotation(s)");
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Gets the currently selected rotation, or null if none.
        /// </summary>
        FeatureKinematics.FeatureRotation? GetSelectedRotation() {
            if (_selectedFeature == null || !_selectedFeature.HasRotations) return null;
            if (_selectedRotationIndex < 0 || _selectedRotationIndex >= _selectedFeature.Rotations.Count) return null;
            return _selectedFeature.Rotations[_selectedRotationIndex];
        }

        /// <summary>
        /// Sets the currently selected rotation, preserving Color and IsPreviewVisible.
        /// </summary>
        void SetSelectedRotation(FeatureKinematics.FeatureRotation rotation) {
            if (_selectedFeature == null || !_selectedFeature.HasRotations) return;
            if (_selectedRotationIndex < 0 || _selectedRotationIndex >= _selectedFeature.Rotations.Count) return;
            
            // Preserve existing Color and IsPreviewVisible if not explicitly set
            var existing = _selectedFeature.Rotations[_selectedRotationIndex];
            _selectedFeature.Rotations[_selectedRotationIndex] = new FeatureKinematics.FeatureRotation(
                rotation.Axis,
                rotation.AngularVelocity,
                existing.Color,
                existing.IsPreviewVisible
            );
        }

        /// <summary>
        /// Syncs the geographic latitude/longitude cache from the current axis.
        /// </summary>
        void SyncGeographicFromAxis() {
            var rotation = GetSelectedRotation();
            if (rotation == null) return;
            var (lon, lat) = Sphere.ToGeographic(rotation.Value.Axis);
            _axisLatitude = lat;
            _axisLongitude = lon;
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

        #region Preview Management

        /// <summary>
        /// Shows the preview for the currently selected feature.
        /// </summary>
        void ShowPreview() {
            var kinematicsManager = KinematicsManager.Instance;
            if (kinematicsManager == null || _selectedFeature == null) return;
            
            var planetSettings = PlanetSettings.GetInstance();
            float sphereRadius = planetSettings != null ? planetSettings.GetRadius() : 1f;
            
            kinematicsManager.ShowPreview(_selectedFeature, sphereRadius);
        }

        /// <summary>
        /// Hides the preview.
        /// </summary>
        void HidePreview() {
            var kinematicsManager = KinematicsManager.Instance;
            if (kinematicsManager != null) {
                kinematicsManager.HidePreview();
            }
        }

        /// <summary>
        /// Updates the preview for the selected feature.
        /// Always calls ShowPreview to ensure the preview is created/updated.
        /// </summary>
        void UpdatePreview() {
            if (_selectedFeature == null) {
                HidePreview();
                return;
            }
            
            // Always call ShowPreview - it handles both creation and update
            ShowPreview();
            SceneView.RepaintAll();
        }

        #endregion
    }
}
