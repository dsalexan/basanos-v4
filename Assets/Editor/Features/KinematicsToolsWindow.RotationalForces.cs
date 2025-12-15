using System.Collections.Generic;
using Basanos.Runtime.Features;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    #region Rotational Forces Partial
    
    /// <summary>
    /// Partial class containing rotational axis force list and Euler pole editing UI.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Rotational Forces List

        /// <summary>
        /// Draws the list of rotational forces for the selected feature.
        /// </summary>
        void DrawRotationalForcesList() {
            EditorGUILayout.LabelField("Rotational Forces", EditorStyles.boldLabel);
            
            if (_selectedFeature.RotationalForces == null) {
                _selectedFeature.RotationalForces = new List<RotationalAxisForce>();
            }
            
            // Add rotational force button
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Add Rotational Force", GUILayout.Height(25))) {
                Undo.RecordObject(FeaturesManager.Instance, "Add Rotational Force");
                // Auto-assign color from palette
                int colorIndex = _selectedFeature.RotationalForces.Count % RotationalAxisForce.DefaultColors.Length;
                Color autoColor = RotationalAxisForce.DefaultColors[colorIndex];
                // Default: north pole axis
                _selectedFeature.RotationalForces.Add(new RotationalAxisForce(Double3.up, 1.0, autoColor, true));
                _selectedRotationalForceIndex = _selectedFeature.RotationalForces.Count - 1;
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            EditorGUILayout.EndHorizontal();
            
            if (_selectedFeature.RotationalForces.Count == 0) {
                EditorGUILayout.HelpBox("No rotational forces defined. Add a rotational force to configure Euler pole rotation.", MessageType.Info);
                return;
            }
            
            // Show All / Hide All buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Show All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, "Show All Rotational Forces");
                for (int i = 0; i < _selectedFeature.RotationalForces.Count; i++) {
                    var rotational = _selectedFeature.RotationalForces[i];
                    _selectedFeature.RotationalForces[i] = new RotationalAxisForce(
                        rotational.Axis, rotational.Velocity, rotational.Color, true);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            if (GUILayout.Button("Hide All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, "Hide All Rotational Forces");
                for (int i = 0; i < _selectedFeature.RotationalForces.Count; i++) {
                    var rotational = _selectedFeature.RotationalForces[i];
                    _selectedFeature.RotationalForces[i] = new RotationalAxisForce(
                        rotational.Axis, rotational.Velocity, rotational.Color, false);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            EditorGUILayout.EndHorizontal();
            
            // Clamp selected index
            if (_selectedRotationalForceIndex >= _selectedFeature.RotationalForces.Count) {
                _selectedRotationalForceIndex = _selectedFeature.RotationalForces.Count - 1;
            }
            if (_selectedRotationalForceIndex < 0) {
                _selectedRotationalForceIndex = 0;
            }
            
            EditorGUILayout.Space(5);
            
            // List of rotational forces (dynamic height)
            int rotationalCount = _selectedFeature.RotationalForces.Count;
            float entryHeight = 24f;
            float minHeight = 50f;
            float maxHeight = 400f;
            float dynamicHeight = Mathf.Clamp(rotationalCount * entryHeight, minHeight, maxHeight);
            _rotationalForceListScrollPos = EditorGUILayout.BeginScrollView(_rotationalForceListScrollPos, GUILayout.Height(dynamicHeight));
            
            for (int i = 0; i < _selectedFeature.RotationalForces.Count; i++) {
                var rotational = _selectedFeature.RotationalForces[i];
                bool isSelected = i == _selectedRotationalForceIndex;
                
                EditorGUILayout.BeginHorizontal(isSelected ? EditorStyles.helpBox : EditorStyles.inspectorDefaultMargins);
                
                // Visibility toggle
                EditorGUI.BeginChangeCheck();
                bool isVisible = EditorGUILayout.Toggle(rotational.IsPreviewVisible, GUILayout.Width(20));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, "Toggle Rotational Visibility");
                    _selectedFeature.RotationalForces[i] = new RotationalAxisForce(
                        rotational.Axis, rotational.Velocity, rotational.Color, isVisible);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
                
                // Color field
                EditorGUI.BeginChangeCheck();
                Color newColor = EditorGUILayout.ColorField(GUIContent.none, rotational.Color, false, false, false, GUILayout.Width(40));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, "Change Rotational Color");
                    _selectedFeature.RotationalForces[i] = new RotationalAxisForce(
                        rotational.Axis, rotational.Velocity, newColor, rotational.IsPreviewVisible);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
                
                // Selection indicator
                EditorGUILayout.LabelField(isSelected ? "►" : " ", GUILayout.Width(15));
                
                // Rotational info button
                var (lat, lon) = Sphere.ToGeographic(rotational.Axis);
                string axisInfo = $"({lat:F1}°, {lon:F1}°)";
                string velocityInfo = $"ω: {rotational.Velocity:F2}°/My";
                
                if (GUILayout.Button($"[{i}] {axisInfo} | {velocityInfo}", isSelected ? EditorStyles.boldLabel : EditorStyles.label)) {
                    _selectedRotationalForceIndex = i;
                    UpdatePreview();
                }
                
                // Remove button
                if (GUILayout.Button("✕", GUILayout.Width(25))) {
                    Undo.RecordObject(FeaturesManager.Instance, "Remove Rotational Force");
                    _selectedFeature.RotationalForces.RemoveAt(i);
                    if (_selectedRotationalForceIndex >= _selectedFeature.RotationalForces.Count) {
                        _selectedRotationalForceIndex = System.Math.Max(0, _selectedFeature.RotationalForces.Count - 1);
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

        #region Rotational Axis Input

        /// <summary>
        /// Draws the rotational axis (Euler pole) input section.
        /// </summary>
        void DrawRotationalAxisInput() {
            EditorGUILayout.LabelField("Euler Pole (Rotation Axis)", EditorStyles.boldLabel);
            
            var rotational = GetSelectedRotationalForce();
            if (rotational == null) return;
            
            // Input mode toggle
            _useGeographicInput = EditorGUILayout.Toggle("Use Geographic Input", _useGeographicInput);
            
            EditorGUI.BeginChangeCheck();
            
            if (_useGeographicInput) {
                DrawGeographicRotationalAxisInput(rotational);
            } else {
                DrawCartesianRotationalAxisInput(rotational);
            }
        }

        /// <summary>
        /// Draws geographic (latitude/longitude) axis input.
        /// </summary>
        void DrawGeographicRotationalAxisInput(RotationalAxisForce rotational) {
            var (currentLat, currentLon) = Sphere.ToGeographic(rotational.Axis);
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Latitude:", GUILayout.Width(60));
            double lat = EditorGUILayout.DoubleField(currentLat, GUILayout.Width(80));
            EditorGUILayout.LabelField("°", GUILayout.Width(15));
            EditorGUILayout.LabelField("Longitude:", GUILayout.Width(70));
            double lon = EditorGUILayout.DoubleField(currentLon, GUILayout.Width(80));
            EditorGUILayout.LabelField("°", GUILayout.Width(15));
            EditorGUILayout.EndHorizontal();
            
            if (EditorGUI.EndChangeCheck()) {
                // Clamp latitude to valid range
                lat = System.Math.Clamp(lat, -90.0, 90.0);
                lon = System.Math.Clamp(lon, -180.0, 180.0);
                
                // Convert geographic to cartesian and update force
                Double3 newAxis = Sphere.FromGeographic(lat, lon);
                SetSelectedRotationalForce(new RotationalAxisForce(newAxis, rotational.Velocity, rotational.Color, rotational.IsPreviewVisible));
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }

        /// <summary>
        /// Draws cartesian (x, y, z) axis input.
        /// </summary>
        void DrawCartesianRotationalAxisInput(RotationalAxisForce rotational) {
            Double3 currentAxis = rotational.Axis;
            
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
                    SetSelectedRotationalForce(new RotationalAxisForce(newAxis.normalized, rotational.Velocity, rotational.Color, rotational.IsPreviewVisible));
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
            }
        }

        #endregion

        #region Rotational Velocity Input

        /// <summary>
        /// Draws the rotational velocity (angular velocity) input.
        /// </summary>
        void DrawRotationalVelocityInput() {
            var rotational = GetSelectedRotationalForce();
            if (rotational == null) return;
            
            EditorGUILayout.LabelField("Angular Velocity", EditorStyles.boldLabel);
            
            EditorGUI.BeginChangeCheck();
            
            EditorGUILayout.BeginHorizontal();
            double velocity = EditorGUILayout.DoubleField("Speed (deg/My)", rotational.Velocity);
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.LabelField("(Positive = counterclockwise around axis, Negative = clockwise)", EditorStyles.miniLabel);
            
            if (EditorGUI.EndChangeCheck()) {
                SetSelectedRotationalForce(new RotationalAxisForce(rotational.Axis, velocity, rotational.Color, rotational.IsPreviewVisible));
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }

        #endregion

        #region Rotational Axis Presets

        /// <summary>
        /// Draws preset buttons for common Euler pole configurations.
        /// </summary>
        void DrawRotationalAxisPresetButtons() {
            EditorGUILayout.LabelField("Axis Presets", EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            
            if (GUILayout.Button("North Pole", GUILayout.Height(25))) {
                SetRotationalAxis(Double3.up);
            }
            
            if (GUILayout.Button("Equator (0°)", GUILayout.Height(25))) {
                SetRotationalAxis(Double3.forward);
            }
            
            if (GUILayout.Button("South Pole", GUILayout.Height(25))) {
                SetRotationalAxis(-Double3.up);
            }
            
            EditorGUILayout.EndHorizontal();
            
            // Feature Center button (rotation around feature's centroid)
            bool hasPolygon = _selectedFeature?.SphericalPolygon != null && _selectedFeature.SphericalPolygon.Count >= 3;
            EditorGUI.BeginDisabledGroup(!hasPolygon);
            if (GUILayout.Button("Feature Center (Local Rotation)", GUILayout.Height(25))) {
                SetRotationalAxisFromFeatureCentroid();
            }
            EditorGUI.EndDisabledGroup();
            
            if (!hasPolygon) {
                EditorGUILayout.LabelField("(Feature needs a valid polygon)", EditorStyles.miniLabel);
            }
            
            // From Selection button (uses centroid of current selection)
            bool hasSelection = _currentSelection != null && _currentSelectionCells != null && _currentSelectionCells.Count > 0;
            EditorGUI.BeginDisabledGroup(!hasSelection);
            if (GUILayout.Button("From Selection (Centroid)", GUILayout.Height(25))) {
                SetRotationalAxisFromSelection();
            }
            EditorGUI.EndDisabledGroup();
            
            if (!hasSelection) {
                EditorGUILayout.LabelField("(Use Interaction tools to select cells)", EditorStyles.miniLabel);
            }
        }

        /// <summary>
        /// Sets the rotational axis to the specified value.
        /// </summary>
        void SetRotationalAxis(Double3 axis) {
            var rotational = GetSelectedRotationalForce();
            if (rotational == null) return;
            
            SetSelectedRotationalForce(new RotationalAxisForce(axis.normalized, rotational.Velocity, rotational.Color, rotational.IsPreviewVisible));
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }

        /// <summary>
        /// Sets the rotational axis from the feature's spherical polygon centroid.
        /// This enables "local rotation" where the feature rotates around its own center.
        /// </summary>
        void SetRotationalAxisFromFeatureCentroid() {
            if (_selectedFeature?.SphericalPolygon == null || _selectedFeature.SphericalPolygon.Count < 3) return;
            
            // Calculate centroid of feature's spherical polygon
            Double3 sum = Double3.zero;
            foreach (var vertex in _selectedFeature.SphericalPolygon) {
                sum += vertex;
            }
            
            Double3 centroid = sum / _selectedFeature.SphericalPolygon.Count;
            
            if (centroid.sqrMagnitude > Double3.kEpsilon) {
                SetRotationalAxis(centroid.normalized);
            }
        }

        /// <summary>
        /// Sets the rotational axis from the current cell selection centroid.
        /// </summary>
        void SetRotationalAxisFromSelection() {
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
                SetRotationalAxis(centroid);
            }
        }

        #endregion
    }
    
    #endregion
}
