using System.Collections.Generic;
using Basanos.Runtime.Features;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    #region Trench Forces Partial
    
    /// <summary>
    /// Partial class containing trench force list and endpoint editing UI.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Trench Forces List

        /// <summary>
        /// Draws the list of trench forces for the selected feature.
        /// </summary>
        void DrawTrenchForcesList() {
            EditorGUILayout.LabelField("Trench Forces", EditorStyles.boldLabel);
            
            if (_selectedFeature.TrenchForces == null) {
                _selectedFeature.TrenchForces = new List<TrenchTractionForce>();
            }
            
            // Add trench force button
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Add Trench Force", GUILayout.Height(25))) {
                Undo.RecordObject(FeaturesManager.Instance, "Add Trench Force");
                // Auto-assign color from palette
                int colorIndex = _selectedFeature.TrenchForces.Count % TrenchTractionForce.DefaultColors.Length;
                Color autoColor = TrenchTractionForce.DefaultColors[colorIndex];
                // Default: small arc near equator
                _selectedFeature.TrenchForces.Add(new TrenchTractionForce(
                    Double3.forward, 
                    new Double3(0.5, 0, 0.866).normalized,  // ~30° offset
                    1.0, 
                    autoColor, 
                    true));
                _selectedTrenchForceIndex = _selectedFeature.TrenchForces.Count - 1;
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            EditorGUILayout.EndHorizontal();
            
            if (_selectedFeature.TrenchForces.Count == 0) {
                EditorGUILayout.HelpBox("No trench forces defined. Add a trench force to configure subduction-style plate motion.", MessageType.Info);
                return;
            }
            
            // Show All / Hide All buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Show All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, "Show All Trench Forces");
                for (int i = 0; i < _selectedFeature.TrenchForces.Count; i++) {
                    var trench = _selectedFeature.TrenchForces[i];
                    _selectedFeature.TrenchForces[i] = new TrenchTractionForce(
                        trench.StartPoint, trench.EndPoint, trench.Velocity, trench.Color, true);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            if (GUILayout.Button("Hide All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, "Hide All Trench Forces");
                for (int i = 0; i < _selectedFeature.TrenchForces.Count; i++) {
                    var trench = _selectedFeature.TrenchForces[i];
                    _selectedFeature.TrenchForces[i] = new TrenchTractionForce(
                        trench.StartPoint, trench.EndPoint, trench.Velocity, trench.Color, false);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
            EditorGUILayout.EndHorizontal();
            
            // Clamp selected index
            if (_selectedTrenchForceIndex >= _selectedFeature.TrenchForces.Count) {
                _selectedTrenchForceIndex = _selectedFeature.TrenchForces.Count - 1;
            }
            if (_selectedTrenchForceIndex < 0) {
                _selectedTrenchForceIndex = 0;
            }
            
            EditorGUILayout.Space(5);
            
            // List of trench forces (dynamic height)
            int trenchCount = _selectedFeature.TrenchForces.Count;
            float entryHeight = 24f;
            float minHeight = 50f;
            float maxHeight = 400f;
            float dynamicHeight = Mathf.Clamp(trenchCount * entryHeight, minHeight, maxHeight);
            _trenchForceListScrollPos = EditorGUILayout.BeginScrollView(_trenchForceListScrollPos, GUILayout.Height(dynamicHeight));
            
            for (int i = 0; i < _selectedFeature.TrenchForces.Count; i++) {
                var trench = _selectedFeature.TrenchForces[i];
                bool isSelected = i == _selectedTrenchForceIndex;
                
                EditorGUILayout.BeginHorizontal(isSelected ? EditorStyles.helpBox : EditorStyles.inspectorDefaultMargins);
                
                // Visibility toggle
                EditorGUI.BeginChangeCheck();
                bool isVisible = EditorGUILayout.Toggle(trench.IsPreviewVisible, GUILayout.Width(20));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, "Toggle Trench Visibility");
                    _selectedFeature.TrenchForces[i] = new TrenchTractionForce(
                        trench.StartPoint, trench.EndPoint, trench.Velocity, trench.Color, isVisible);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
                
                // Color field
                EditorGUI.BeginChangeCheck();
                Color newColor = EditorGUILayout.ColorField(GUIContent.none, trench.Color, false, false, false, GUILayout.Width(40));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, "Change Trench Color");
                    _selectedFeature.TrenchForces[i] = new TrenchTractionForce(
                        trench.StartPoint, trench.EndPoint, trench.Velocity, newColor, trench.IsPreviewVisible);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                }
                
                // Selection indicator
                EditorGUILayout.LabelField(isSelected ? "►" : " ", GUILayout.Width(15));
                
                // Trench info button
                double arcLengthDeg = trench.ArcLengthRadians * Double3.Rad2Deg;
                string arcInfo = $"Arc: {arcLengthDeg:F1}°";
                string velocityInfo = $"v: {trench.Velocity:F2}°/My";
                
                if (GUILayout.Button($"[{i}] {arcInfo} | {velocityInfo}", isSelected ? EditorStyles.boldLabel : EditorStyles.label)) {
                    _selectedTrenchForceIndex = i;
                    _trenchEndpointMode = 0;
                    UpdatePreview();
                }
                
                // Remove button
                if (GUILayout.Button("✕", GUILayout.Width(25))) {
                    Undo.RecordObject(FeaturesManager.Instance, "Remove Trench Force");
                    _selectedFeature.TrenchForces.RemoveAt(i);
                    if (_selectedTrenchForceIndex >= _selectedFeature.TrenchForces.Count) {
                        _selectedTrenchForceIndex = System.Math.Max(0, _selectedFeature.TrenchForces.Count - 1);
                    }
                    _trenchEndpointMode = 0;
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    UpdatePreview();
                    GUIUtility.ExitGUI();
                }
                
                EditorGUILayout.EndHorizontal();
            }
            
            EditorGUILayout.EndScrollView();
        }

        #endregion

        #region Trench Endpoints Input

        /// <summary>
        /// Draws the trench endpoints input section.
        /// </summary>
        void DrawTrenchEndpointsInput() {
            EditorGUILayout.LabelField("Trench Endpoints", EditorStyles.boldLabel);
            
            var trench = GetSelectedTrenchForce();
            if (trench == null) return;
            
            // Start point
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            var (startLat, startLon) = Sphere.ToGeographic(trench.StartPoint);
            EditorGUILayout.LabelField($"Start: ({startLat:F1}°, {startLon:F1}°)");
            
            bool settingStart = _trenchEndpointMode == 1;
            EditorGUI.BeginChangeCheck();
            
            EditorGUILayout.BeginHorizontal();
            bool hasSelection = _currentSelection != null && _currentSelectionCells != null && _currentSelectionCells.Count > 0;
            
            if (settingStart) {
                EditorGUILayout.LabelField("Select a cell...", EditorStyles.boldLabel);
                if (GUILayout.Button("Cancel", GUILayout.Width(60))) {
                    _trenchEndpointMode = 0;
                }
                if (hasSelection && GUILayout.Button("Apply", GUILayout.Width(60))) {
                    SetTrenchStartFromSelection();
                    _trenchEndpointMode = 0;
                }
            } else {
                EditorGUI.BeginDisabledGroup(!hasSelection);
                if (GUILayout.Button("Set from Selection", GUILayout.Height(20))) {
                    SetTrenchStartFromSelection();
                }
                EditorGUI.EndDisabledGroup();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            
            // End point
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            var (endLat, endLon) = Sphere.ToGeographic(trench.EndPoint);
            EditorGUILayout.LabelField($"End: ({endLat:F1}°, {endLon:F1}°)");
            
            bool settingEnd = _trenchEndpointMode == 2;
            
            EditorGUILayout.BeginHorizontal();
            if (settingEnd) {
                EditorGUILayout.LabelField("Select a cell...", EditorStyles.boldLabel);
                if (GUILayout.Button("Cancel", GUILayout.Width(60))) {
                    _trenchEndpointMode = 0;
                }
                if (hasSelection && GUILayout.Button("Apply", GUILayout.Width(60))) {
                    SetTrenchEndFromSelection();
                    _trenchEndpointMode = 0;
                }
            } else {
                EditorGUI.BeginDisabledGroup(!hasSelection);
                if (GUILayout.Button("Set from Selection", GUILayout.Height(20))) {
                    SetTrenchEndFromSelection();
                }
                EditorGUI.EndDisabledGroup();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            
            if (!hasSelection) {
                EditorGUILayout.LabelField("(Use Interaction tools to select cells)", EditorStyles.miniLabel);
            }
            
            // Arc info
            double arcLengthDeg = trench.ArcLengthRadians * Double3.Rad2Deg;
            EditorGUILayout.LabelField($"Arc Length: {arcLengthDeg:F2}°", EditorStyles.miniLabel);
        }

        #endregion

        #region Trench Velocity Input

        /// <summary>
        /// Draws the trench velocity input.
        /// </summary>
        void DrawTrenchVelocityInput() {
            var trench = GetSelectedTrenchForce();
            if (trench == null) return;
            
            EditorGUILayout.LabelField("Traction", EditorStyles.boldLabel);
            
            EditorGUI.BeginChangeCheck();
            
            EditorGUILayout.BeginHorizontal();
            double velocity = EditorGUILayout.DoubleField("Magnitude (deg/My)", trench.Velocity);
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.LabelField("(Positive = toward trench, Negative = away)", EditorStyles.miniLabel);
            
            if (EditorGUI.EndChangeCheck()) {
                SetSelectedTrenchForce(new TrenchTractionForce(
                    trench.StartPoint, trench.EndPoint, velocity, trench.Color, trench.IsPreviewVisible));
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }

        #endregion

        #region Trench Force Helpers

        /// <summary>
        /// Gets the currently selected trench force, or null if none.
        /// </summary>
        TrenchTractionForce? GetSelectedTrenchForce() {
            if (_selectedFeature == null || !_selectedFeature.HasTrenchForces) return null;
            if (_selectedTrenchForceIndex < 0 || _selectedTrenchForceIndex >= _selectedFeature.TrenchForces.Count) return null;
            return _selectedFeature.TrenchForces[_selectedTrenchForceIndex];
        }

        /// <summary>
        /// Sets the currently selected trench force.
        /// </summary>
        void SetSelectedTrenchForce(TrenchTractionForce trench) {
            if (_selectedFeature == null || !_selectedFeature.HasTrenchForces) return;
            if (_selectedTrenchForceIndex < 0 || _selectedTrenchForceIndex >= _selectedFeature.TrenchForces.Count) return;
            _selectedFeature.TrenchForces[_selectedTrenchForceIndex] = trench;
        }

        /// <summary>
        /// Sets the trench start point from the current cell selection centroid.
        /// </summary>
        void SetTrenchStartFromSelection() {
            var trench = GetSelectedTrenchForce();
            if (trench == null || _currentSelection == null || _currentSelectionCells == null || _currentSelectionCells.Count == 0) return;
            
            Double3 centroid = GetSelectionCentroid();
            if (centroid.sqrMagnitude < Double3.kEpsilon) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Set Trench Start");
            SetSelectedTrenchForce(new TrenchTractionForce(
                centroid, trench.EndPoint, trench.Velocity, trench.Color, trench.IsPreviewVisible));
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }

        /// <summary>
        /// Sets the trench end point from the current cell selection centroid.
        /// </summary>
        void SetTrenchEndFromSelection() {
            var trench = GetSelectedTrenchForce();
            if (trench == null || _currentSelection == null || _currentSelectionCells == null || _currentSelectionCells.Count == 0) return;
            
            Double3 centroid = GetSelectionCentroid();
            if (centroid.sqrMagnitude < Double3.kEpsilon) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Set Trench End");
            SetSelectedTrenchForce(new TrenchTractionForce(
                trench.StartPoint, centroid, trench.Velocity, trench.Color, trench.IsPreviewVisible));
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }

        /// <summary>
        /// Gets the centroid of the current cell selection.
        /// </summary>
        Double3 GetSelectionCentroid() {
            if (_currentSelection == null || _currentSelectionCells == null || _currentSelectionCells.Count == 0) {
                return Double3.zero;
            }
            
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
                return (centroid / count).normalized;
            }
            return Double3.zero;
        }

        #endregion
    }
    
    #endregion
}
