using System.Collections.Generic;
using System.Numerics;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;
using Vector = Basanos.Utilities.Vector;
using Vector2 = UnityEngine.Vector2;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing trench force editing UI.
    /// Uses the generic force editor infrastructure with trench-specific customizations.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Trench Force State
        
        private readonly TrenchForceEditorConfig _trenchForceConfig = new();
        private readonly ForceEditorState _trenchForceState = new();
        
        // Polyline editing state
        private int _trenchSelectedPointIndex = -1;
        private bool _trenchPointSettingMode;
        private Vector2 _trenchPointsScrollPos;
        
        #endregion
        
        #region Trench Forces List
        
        /// <summary>
        /// Draws the list of trench forces for the selected feature.
        /// </summary>
        void DrawTrenchForcesList() {
            var selectedForce = DrawForceList(
                _trenchForceConfig,
                _trenchForceState,
                onSelectionChanged: () => {
                    _trenchSelectedPointIndex = -1;
                    _trenchPointSettingMode = false;
                },
                onListModified: () => {
                    _trenchSelectedPointIndex = -1;
                    _trenchPointSettingMode = false;
                    UpdatePreview();
                }
            );
        }
        
        /// <summary>
        /// Gets the currently selected trench force, or null if none.
        /// </summary>
        TrenchVelocityDriver GetSelectedTrenchForce() {
            if (_selectedFeature == null || !_selectedFeature.HasForce(KinematicDriverType.TrenchVelocity)) return null;
            var list = _trenchForceConfig.GetOrCreateForceList(_selectedFeature);
            if (_trenchForceState.SelectedIndex < 0 || _trenchForceState.SelectedIndex >= list.Count) return null;
            return list[_trenchForceState.SelectedIndex] as TrenchVelocityDriver;
        }
        
        /// <summary>
        /// Sets the currently selected trench force.
        /// </summary>
        void SetSelectedTrenchForce(TrenchVelocityDriver kinematicDriver) {
            if (_selectedFeature == null || !_selectedFeature.HasForce(KinematicDriverType.TrenchVelocity)) return;
            var list = _trenchForceConfig.GetOrCreateForceList(_selectedFeature);
            if (_trenchForceState.SelectedIndex < 0 || _trenchForceState.SelectedIndex >= list.Count) return;
            list[_trenchForceState.SelectedIndex] = kinematicDriver;
        }
        
        #endregion
        
        #region Trench Polyline Editor
        
        /// <summary>
        /// Draws the trench polyline points editor.
        /// </summary>
        void DrawTrenchPointsEditor() {
            var trench = GetSelectedTrenchForce();
            if (trench == null) return;
            
            EditorGUILayout.LabelField("Trench Polyline", EditorStyles.boldLabel);
            
            // Summary info
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            double arcLengthDeg = trench.TotalArcLengthRadians * Double3.Rad2Deg;
            EditorGUILayout.LabelField($"Points: {trench.Points.Count} | Segments: {trench.SegmentCount} | Arc: {arcLengthDeg:F1}°");
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.Space(5);
            
            // Points list
            int maxVisiblePoints = 6;
            float listHeight = Mathf.Min(trench.Points.Count, maxVisiblePoints) * 60 + 10;
            _trenchPointsScrollPos = EditorGUILayout.BeginScrollView(_trenchPointsScrollPos, GUILayout.Height(listHeight));
            
            for (int i = 0; i < trench.Points.Count; i++) {
                DrawTrenchPointRow(trench, i);
            }
            
            EditorGUILayout.EndScrollView();
            
            // Add point button
            EditorGUILayout.Space(5);
            if (GUILayout.Button("+ Add Point at End", GUILayout.Height(25))) {
                AddPointAtEnd(trench);
            }
            
            // Selection mode UI
            if (_trenchPointSettingMode && _trenchSelectedPointIndex >= 0) {
                EditorGUILayout.Space(5);
                DrawPointSettingModeUI(trench);
            }
            
            // Help text
            if (!HasSelection) {
                EditorGUILayout.LabelField("(Use Interaction tools to select cells for point placement)", EditorStyles.miniLabel);
            }
        }
        
        /// <summary>
        /// Draws a single point row in the polyline editor.
        /// </summary>
        void DrawTrenchPointRow(TrenchVelocityDriver trench, int pointIndex) {
            var point = trench.Points[pointIndex];
            var (lat, lon) = Sphere.ToGeographic(point);
            
            bool isSelected = _trenchSelectedPointIndex == pointIndex;
            bool isSettingThis = isSelected && _trenchPointSettingMode;
            
            // Highlight selected point
            GUIStyle boxStyle = isSelected ? new GUIStyle(EditorStyles.helpBox) { 
                normal = { background = Texture2D.grayTexture }
            } : EditorStyles.helpBox;
            
            EditorGUILayout.BeginVertical(boxStyle);
            
            // Header row: index + coordinates
            EditorGUILayout.BeginHorizontal();
            
            string label = pointIndex == 0 ? "Start" : pointIndex == trench.Points.Count - 1 ? "End" : $"[{pointIndex}]";
            EditorGUILayout.LabelField($"{label}: ({lat:F1}°, {lon:F1}°)", GUILayout.Width(160));
            
            // Select button
            if (!isSelected) {
                if (GUILayout.Button("Select", GUILayout.Width(55))) {
                    _trenchSelectedPointIndex = pointIndex;
                    _trenchPointSettingMode = false;
                }
            } else {
                EditorGUILayout.LabelField("Selected", EditorStyles.boldLabel, GUILayout.Width(55));
            }
            
            // Set from selection button
            EditorGUI.BeginDisabledGroup(!HasSelection || isSettingThis);
            if (GUILayout.Button("Set", GUILayout.Width(40))) {
                SetPointFromSelection(trench, pointIndex);
            }
            EditorGUI.EndDisabledGroup();
            
            // Delete button (only if > 2 points)
            EditorGUI.BeginDisabledGroup(trench.Points.Count <= 2);
            if (GUILayout.Button("×", GUILayout.Width(25))) {
                RemovePoint(trench, pointIndex);
            }
            EditorGUI.EndDisabledGroup();
            
            EditorGUILayout.EndHorizontal();
            
            // Insert buttons row (only for selected point)
            if (isSelected) {
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginDisabledGroup(!HasSelection);
                if (GUILayout.Button("Insert Before", GUILayout.ExpandWidth(true))) {
                    InsertPointBefore(trench, pointIndex);
                }
                if (GUILayout.Button("Insert After", GUILayout.ExpandWidth(true))) {
                    InsertPointAfter(trench, pointIndex);
                }
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndHorizontal();
            }
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws the UI when in point-setting mode.
        /// </summary>
        void DrawPointSettingModeUI(TrenchVelocityDriver trench) {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"Setting point [{_trenchSelectedPointIndex}]...", EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            if (HasSelection && GUILayout.Button("Apply Selection", GUILayout.Height(25))) {
                SetPointFromSelection(trench, _trenchSelectedPointIndex);
                _trenchPointSettingMode = false;
            }
            if (GUILayout.Button("Cancel", GUILayout.Height(25))) {
                _trenchPointSettingMode = false;
            }
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.EndVertical();
        }
        
        #endregion
        
        #region Trench Velocity Input
        
        /// <summary>
        /// Draws the trench velocity input.
        /// </summary>
        void DrawTrenchVelocityInput() {
            var trench = GetSelectedTrenchForce();
            if (trench == null) return;
            
            if (DrawVelocityInputWithUnits(
                "Traction",
                trench,
                "(Positive = toward trench, Negative = away)")) {
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }
        
        #endregion
        
        #region Trench Point Helpers
        
        /// <summary>
        /// Gets the nearest cell boundary vertex to the selection centroid.
        /// Uses the first selected cell's boundary to find the closest vertex.
        /// </summary>
        Double3? GetNearestBoundaryVertex() {
            if (!HasSelection || CurrentSelectionCells == null || CurrentSelectionCells.Count == 0) 
                return null;
            
            var planetSettings = PlanetSettings.GetInstance();
            var dual = Basanos.Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(planetSettings.GetResolution());
            var cell = dual.GetCell(CurrentSelectionAnchorCell);
            
            return Vector.GetClosest(CurrentSelectionAnchorPosition, cell.Boundary);
        }
        
        /// <summary>
        /// Sets a point from the current selection (using nearest boundary vertex).
        /// </summary>
        void SetPointFromSelection(TrenchVelocityDriver trench, int pointIndex) {
            Double3? vertex = GetNearestBoundaryVertex();
            if (!vertex.HasValue) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Set Trench Point");
            SetSelectedTrenchForce(_trenchForceConfig.WithUpdatedPoint(trench, pointIndex, vertex.Value));
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        /// <summary>
        /// Inserts a new point before the specified index.
        /// </summary>
        void InsertPointBefore(TrenchVelocityDriver trench, int pointIndex) {
            Double3? vertex = GetNearestBoundaryVertex();
            if (!vertex.HasValue) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Insert Trench Point");
            SetSelectedTrenchForce(_trenchForceConfig.WithInsertedPoint(trench, pointIndex, vertex.Value));
            _trenchSelectedPointIndex = pointIndex; // Keep selection on the inserted point
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        /// <summary>
        /// Inserts a new point after the specified index.
        /// </summary>
        void InsertPointAfter(TrenchVelocityDriver trench, int pointIndex) {
            Double3? vertex = GetNearestBoundaryVertex();
            if (!vertex.HasValue) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Insert Trench Point");
            SetSelectedTrenchForce(_trenchForceConfig.WithInsertedPoint(trench, pointIndex + 1, vertex.Value));
            _trenchSelectedPointIndex = pointIndex + 1; // Move selection to the inserted point
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        /// <summary>
        /// Removes a point at the specified index.
        /// </summary>
        void RemovePoint(TrenchVelocityDriver trench, int pointIndex) {
            if (trench.Points.Count <= 2) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Remove Trench Point");
            SetSelectedTrenchForce(_trenchForceConfig.WithRemovedPoint(trench, pointIndex));
            
            // Adjust selection
            if (_trenchSelectedPointIndex >= trench.Points.Count - 1) {
                _trenchSelectedPointIndex = trench.Points.Count - 2;
            }
            
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        /// <summary>
        /// Adds a new point at the end of the polyline.
        /// </summary>
        void AddPointAtEnd(TrenchVelocityDriver trench) {
            // Default: extend in the same direction as the last segment
            Double3 newPoint;
            if (trench.Points.Count >= 2) {
                Double3 lastDir = (trench.Points[trench.Points.Count - 1] - trench.Points[trench.Points.Count - 2]).normalized;
                Double3 tangent = lastDir - trench.EndPoint * Double3.Dot(lastDir, trench.EndPoint);
                if (tangent.sqrMagnitude > Double3.kEpsilon) {
                    // Extend ~10° in same direction
                    newPoint = Rotation.RotateAroundAxis(trench.EndPoint, Double3.Cross(trench.EndPoint, tangent.normalized), 0.17);
                } else {
                    newPoint = Rotation.RotateAroundAxis(trench.EndPoint, Double3.up, 0.17);
                }
            } else {
                newPoint = Rotation.RotateAroundAxis(trench.EndPoint, Double3.up, 0.17);
            }
            
            Undo.RecordObject(FeaturesManager.Instance, "Add Trench Point");
            SetSelectedTrenchForce(_trenchForceConfig.WithInsertedPoint(trench, trench.Points.Count, newPoint));
            _trenchSelectedPointIndex = trench.Points.Count; // Select the new point
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        
        #endregion
    }
}
