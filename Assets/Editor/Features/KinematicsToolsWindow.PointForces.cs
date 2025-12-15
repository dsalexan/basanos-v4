using System.Collections.Generic;
using Basanos.Runtime.Features;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    #region Point Forces Partial
    
    /// <summary>
    /// Partial class containing point force list and anchor editing UI.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Forces List

        /// <summary>
        /// Draws the list of forces for the selected feature.
        /// </summary>
        void DrawForcesList() {
            EditorGUILayout.LabelField("Forces", EditorStyles.boldLabel);
            
            if (_selectedFeature.Forces == null) {
                _selectedFeature.Forces = new List<PointTractionForce>();
            }
            
            // Add force button and Show/Hide All buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Add Force", GUILayout.Height(25))) {
                Undo.RecordObject(FeaturesManager.Instance, "Add Force");
                // Auto-assign color from palette
                int colorIndex = _selectedFeature.Forces.Count % PointTractionForce.DefaultColors.Length;
                Color autoColor = PointTractionForce.DefaultColors[colorIndex];
                _selectedFeature.Forces.Add(new PointTractionForce(Double3.forward, 1.0, autoColor, true));
                _selectedForceIndex = _selectedFeature.Forces.Count - 1;
                SyncGeographicFromAnchor();
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            EditorGUILayout.EndHorizontal();
            
            if (_selectedFeature.Forces.Count == 0) {
                EditorGUILayout.HelpBox("No forces defined. Add a force to configure plate motion.", MessageType.Info);
                return;
            }
            
            // Show All / Hide All buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Show All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, "Show All Forces");
                for (int i = 0; i < _selectedFeature.Forces.Count; i++) {
                    var force = _selectedFeature.Forces[i];
                    _selectedFeature.Forces[i] = new PointTractionForce(force.AnchorPoint, force.Velocity, force.Color, true);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            if (GUILayout.Button("Hide All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, "Hide All Forces");
                for (int i = 0; i < _selectedFeature.Forces.Count; i++) {
                    var force = _selectedFeature.Forces[i];
                    _selectedFeature.Forces[i] = new PointTractionForce(force.AnchorPoint, force.Velocity, force.Color, false);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            EditorGUILayout.EndHorizontal();
            
            // Clamp selected index
            if (_selectedForceIndex >= _selectedFeature.Forces.Count) {
                _selectedForceIndex = _selectedFeature.Forces.Count - 1;
            }
            if (_selectedForceIndex < 0) {
                _selectedForceIndex = 0;
            }
            
            EditorGUILayout.Space(5);
            
            // List of forces (dynamic height based on entry count)
            int forceCount = _selectedFeature.Forces.Count;
            float entryHeight = 24f;
            float minHeight = 50f;
            float maxHeight = 400f;
            float dynamicHeight = Mathf.Clamp(forceCount * entryHeight, minHeight, maxHeight);
            _forceListScrollPos = EditorGUILayout.BeginScrollView(_forceListScrollPos, GUILayout.Height(dynamicHeight));
            
            for (int i = 0; i < _selectedFeature.Forces.Count; i++) {
                var force = _selectedFeature.Forces[i];
                bool isSelected = i == _selectedForceIndex;
                
                EditorGUILayout.BeginHorizontal(isSelected ? EditorStyles.helpBox : EditorStyles.inspectorDefaultMargins);
                
                // Visibility toggle (eye icon via checkbox)
                EditorGUI.BeginChangeCheck();
                bool isVisible = EditorGUILayout.Toggle(force.IsPreviewVisible, GUILayout.Width(20));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, "Toggle Force Visibility");
                    _selectedFeature.Forces[i] = new PointTractionForce(force.AnchorPoint, force.Velocity, force.Color, isVisible);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
                
                // Color field
                EditorGUI.BeginChangeCheck();
                Color newColor = EditorGUILayout.ColorField(GUIContent.none, force.Color, false, false, false, GUILayout.Width(40));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, "Change Force Color");
                    _selectedFeature.Forces[i] = new PointTractionForce(force.AnchorPoint, force.Velocity, newColor, force.IsPreviewVisible);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
                
                // Selection indicator
                if (isSelected) {
                    EditorGUILayout.LabelField("►", GUILayout.Width(15));
                } else {
                    EditorGUILayout.LabelField(" ", GUILayout.Width(15));
                }
                
                // Force info button
                var (lat, lon) = Sphere.ToGeographic(force.AnchorPoint);
                string anchorInfo = $"({lat:F1}°, {lon:F1}°)";
                string velocityInfo = $"v: {force.Velocity:F2}°/My";
                
                if (GUILayout.Button($"[{i}] {anchorInfo} | {velocityInfo}", isSelected ? EditorStyles.boldLabel : EditorStyles.label)) {
                    _selectedForceIndex = i;
                    SyncGeographicFromAnchor();
                    UpdatePreview();
                }
                
                // Remove button
                if (GUILayout.Button("✕", GUILayout.Width(25))) {
                    Undo.RecordObject(FeaturesManager.Instance, "Remove Force");
                    _selectedFeature.Forces.RemoveAt(i);
                    if (_selectedForceIndex >= _selectedFeature.Forces.Count) {
                        _selectedForceIndex = System.Math.Max(0, _selectedFeature.Forces.Count - 1);
                    }
                    if (_selectedFeature.Forces.Count > 0) {
                        SyncGeographicFromAnchor();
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

        #region Anchor Point Input

        /// <summary>
        /// Draws the anchor point input controls.
        /// </summary>
        void DrawAnchorPointInput() {
            EditorGUILayout.LabelField("Anchor Point", EditorStyles.boldLabel);
            
            // Input mode toggle
            _useGeographicInput = EditorGUILayout.Toggle("Use Geographic Input", _useGeographicInput);
            
            EditorGUI.BeginChangeCheck();
            
            if (_useGeographicInput) {
                DrawGeographicAnchorInput();
            } else {
                DrawCartesianAnchorInput();
            }
        }

        /// <summary>
        /// Draws geographic (latitude/longitude) anchor input.
        /// </summary>
        void DrawGeographicAnchorInput() {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Latitude:", GUILayout.Width(60));
            _anchorLatitude = EditorGUILayout.DoubleField(_anchorLatitude, GUILayout.Width(80));
            EditorGUILayout.LabelField("°", GUILayout.Width(15));
            EditorGUILayout.LabelField("Longitude:", GUILayout.Width(70));
            _anchorLongitude = EditorGUILayout.DoubleField(_anchorLongitude, GUILayout.Width(80));
            EditorGUILayout.LabelField("°", GUILayout.Width(15));
            EditorGUILayout.EndHorizontal();
            
            if (EditorGUI.EndChangeCheck()) {
                var currentForce = GetSelectedForce();
                if (currentForce == null) return;
                
                // Clamp latitude to valid range
                _anchorLatitude = System.Math.Clamp(_anchorLatitude, -90.0, 90.0);
                _anchorLongitude = System.Math.Clamp(_anchorLongitude, -180.0, 180.0);
                
                // Convert geographic to cartesian and update force
                Double3 newAnchor = Sphere.FromGeographic(_anchorLatitude, _anchorLongitude);
                SetSelectedForce(new PointTractionForce(newAnchor, currentForce.Velocity));
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }

        /// <summary>
        /// Draws cartesian (x, y, z) anchor input.
        /// </summary>
        void DrawCartesianAnchorInput() {
            var currentForce = GetSelectedForce();
            if (currentForce == null) return;
            
            Double3 currentAnchor = currentForce.AnchorPoint;
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("X:", GUILayout.Width(20));
            double x = EditorGUILayout.DoubleField(currentAnchor.x, GUILayout.Width(70));
            EditorGUILayout.LabelField("Y:", GUILayout.Width(20));
            double y = EditorGUILayout.DoubleField(currentAnchor.y, GUILayout.Width(70));
            EditorGUILayout.LabelField("Z:", GUILayout.Width(20));
            double z = EditorGUILayout.DoubleField(currentAnchor.z, GUILayout.Width(70));
            EditorGUILayout.EndHorizontal();
            
            if (EditorGUI.EndChangeCheck()) {
                Double3 newAnchor = new Double3(x, y, z);
                if (newAnchor.sqrMagnitude > Double3.kEpsilon) {
                    SetSelectedForce(new PointTractionForce(newAnchor.normalized, currentForce.Velocity));
                    SyncGeographicFromAnchor();
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
            }
            
            // Keep geographic values synced
            SyncGeographicFromAnchor();
        }

        #endregion

        #region Velocity

        /// <summary>
        /// Draws the velocity input field.
        /// </summary>
        void DrawVelocityInput() {
            var currentForce = GetSelectedForce();
            if (currentForce == null) return;
            
            EditorGUILayout.LabelField("Velocity", EditorStyles.boldLabel);
            
            EditorGUI.BeginChangeCheck();
            
            EditorGUILayout.BeginHorizontal();
            double velocity = EditorGUILayout.DoubleField("Speed (deg/My)", currentForce.Velocity);
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.LabelField("(Positive = toward anchor, Negative = away)", EditorStyles.miniLabel);
            
            if (EditorGUI.EndChangeCheck()) {
                SetSelectedForce(new PointTractionForce(currentForce.AnchorPoint, velocity));
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }

        #endregion

        #region Anchor Presets

        /// <summary>
        /// Draws preset buttons for common anchor configurations.
        /// </summary>
        void DrawAnchorPresetButtons() {
            EditorGUILayout.LabelField("Anchor Presets", EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            
            if (GUILayout.Button("North Pole", GUILayout.Height(25))) {
                SetAnchorPoint(Double3.up);
            }
            
            if (GUILayout.Button("Equator (0°)", GUILayout.Height(25))) {
                SetAnchorPoint(Double3.forward);
            }
            
            if (GUILayout.Button("South Pole", GUILayout.Height(25))) {
                SetAnchorPoint(-Double3.up);
            }
            
            EditorGUILayout.EndHorizontal();
            
            // Feature Center button (local rotation around feature's centroid)
            bool hasPolygon = _selectedFeature?.SphericalPolygon != null && _selectedFeature.SphericalPolygon.Count >= 3;
            EditorGUI.BeginDisabledGroup(!hasPolygon);
            if (GUILayout.Button("Feature Center (Local Rotation)", GUILayout.Height(25))) {
                SetAnchorFromFeatureCentroid();
            }
            EditorGUI.EndDisabledGroup();
            
            if (!hasPolygon) {
                EditorGUILayout.LabelField("(Feature needs a valid polygon)", EditorStyles.miniLabel);
            }
            
            // From Selection button (uses centroid of current selection)
            bool hasSelection = _currentSelection != null && _currentSelectionCells != null && _currentSelectionCells.Count > 0;
            EditorGUI.BeginDisabledGroup(!hasSelection);
            if (GUILayout.Button("From Selection (Centroid)", GUILayout.Height(25))) {
                SetAnchorFromSelection();
            }
            EditorGUI.EndDisabledGroup();
            
            if (!hasSelection) {
                EditorGUILayout.LabelField("(Use Interaction tools to select cells)", EditorStyles.miniLabel);
            }
        }

        /// <summary>
        /// Sets the anchor point to the specified value.
        /// </summary>
        void SetAnchorPoint(Double3 anchor) {
            var currentForce = GetSelectedForce();
            if (currentForce == null) return;
            
            SetSelectedForce(new PointTractionForce(anchor.normalized, currentForce.Velocity));
            SyncGeographicFromAnchor();
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }

        /// <summary>
        /// Sets the anchor point from the feature's spherical polygon centroid.
        /// This enables "local rotation" where the feature rotates around its own center.
        /// </summary>
        void SetAnchorFromFeatureCentroid() {
            if (_selectedFeature?.SphericalPolygon == null || _selectedFeature.SphericalPolygon.Count < 3) return;
            
            // Calculate centroid of feature's spherical polygon
            Double3 sum = Double3.zero;
            foreach (var vertex in _selectedFeature.SphericalPolygon) {
                sum += vertex;
            }
            
            Double3 centroid = sum / _selectedFeature.SphericalPolygon.Count;
            
            if (centroid.sqrMagnitude > Double3.kEpsilon) {
                SetAnchorPoint(centroid.normalized);
            }
        }

        /// <summary>
        /// Sets the anchor point from the current cell selection centroid.
        /// </summary>
        void SetAnchorFromSelection() {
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
                SetAnchorPoint(centroid);
            }
        }

        #endregion
    }
    
    #endregion
}
