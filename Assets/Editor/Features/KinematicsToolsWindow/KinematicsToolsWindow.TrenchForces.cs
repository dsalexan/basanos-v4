using System.Collections.Generic;
using Basanos.Editor.Features.Utilities;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;
using Vector = Basanos.Utilities.Vector;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing trench driver editing UI.
    /// Uses the generic driver editor infrastructure with trench-specific customizations.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Trench Driver State
        
        private readonly TrenchDriverEditorConfig _trenchDriverConfig = new();
        private readonly DriverEditorState _trenchDriverState = new();
        
        // Polyline editing state
        private int _trenchSelectedPointIndex = -1;
        private bool _trenchPointSettingMode;
        private Vector2 _trenchPointsScrollPos;
        
        #endregion
        
        #region Trench Drivers List
        
        /// <summary>
        /// Draws the list of trench drivers for the selected feature.
        /// </summary>
        void DrawTrenchDriversList() {
            var selectedDriver = DrawDriverList(
                _trenchDriverConfig,
                _trenchDriverState,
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
        /// Gets the currently selected trench driver's DriverData, or null if none.
        /// </summary>
        TrenchDriverData GetSelectedTrenchDriverData() {
            var driverList = _trenchDriverConfig.GetOrCreateDriverList(_selectedFeature, FeatureType.TrenchVelocityDriver);
            if (_trenchDriverState.SelectedIndex < 0 || _trenchDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_trenchDriverState.SelectedIndex].DriverData as TrenchDriverData;
        }
        
        /// <summary>
        /// Gets the currently selected trench driver Feature, or null if none.
        /// </summary>
        Feature GetSelectedTrenchDriverFeature() {
            var driverList = _trenchDriverConfig.GetOrCreateDriverList(_selectedFeature, FeatureType.TrenchVelocityDriver);
            if (_trenchDriverState.SelectedIndex < 0 || _trenchDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_trenchDriverState.SelectedIndex];
        }
        
        #endregion
        
        #region Trench Polyline Editor
        
        /// <summary>
        /// Draws the trench polyline points editor.
        /// </summary>
        void DrawTrenchPointsEditor() {
            var trenchData = GetSelectedTrenchDriverData();
            if (trenchData == null) return;
            
            EditorGUILayout.LabelField("Trench Polyline", EditorStyles.boldLabel);
            
            // Summary info
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            double arcLengthDeg = trenchData.TotalArcLengthRadians * Double3.Rad2Deg;
            EditorGUILayout.LabelField($"Points: {trenchData.Points.Count} | Segments: {trenchData.SegmentCount} | Arc: {arcLengthDeg:F1}°");
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.Space(5);
            
            // Points list
            int maxVisiblePoints = 6;
            float listHeight = Mathf.Min(trenchData.Points.Count, maxVisiblePoints) * 60 + 10;
            _trenchPointsScrollPos = EditorGUILayout.BeginScrollView(_trenchPointsScrollPos, GUILayout.Height(listHeight));
            
            for (int i = 0; i < trenchData.Points.Count; i++) {
                DrawTrenchPointRow(trenchData, i);
            }
            
            EditorGUILayout.EndScrollView();
            
            // Add point button
            EditorGUILayout.Space(5);
            if (GUILayout.Button("+ Add Point at End", GUILayout.Height(25))) {
                AddPointAtEnd(trenchData);
            }
            
            // Selection mode UI
            if (_trenchPointSettingMode && _trenchSelectedPointIndex >= 0) {
                EditorGUILayout.Space(5);
                DrawPointSettingModeUI(trenchData);
            }
            
            // Help text
            if (!HasSelection) {
                EditorGUILayout.LabelField("(Use Interaction tools to select cells for point placement)", EditorStyles.miniLabel);
            }
        }
        
        /// <summary>
        /// Draws a single point row in the polyline editor.
        /// </summary>
        void DrawTrenchPointRow(TrenchDriverData trenchData, int pointIndex) {
            var point = trenchData.Points[pointIndex];
            var (lat, lon) = Sphere.ToGeographic(point);
            
            bool isSelected = _trenchSelectedPointIndex == pointIndex;
            bool isSettingThis = isSelected && _trenchPointSettingMode;
            
            GUIStyle boxStyle = isSelected ? new GUIStyle(EditorStyles.helpBox) { 
                normal = { background = Texture2D.grayTexture }
            } : EditorStyles.helpBox;
            
            EditorGUILayout.BeginVertical(boxStyle);
            
            EditorGUILayout.BeginHorizontal();
            
            string label = pointIndex == 0 ? "Start" : pointIndex == trenchData.Points.Count - 1 ? "End" : $"[{pointIndex}]";
            EditorGUILayout.LabelField($"{label}: ({lat:F1}°, {lon:F1}°)", GUILayout.Width(160));
            
            if (!isSelected) {
                if (GUILayout.Button("Select", GUILayout.Width(55))) {
                    _trenchSelectedPointIndex = pointIndex;
                    _trenchPointSettingMode = false;
                }
            } else {
                EditorGUILayout.LabelField("Selected", EditorStyles.boldLabel, GUILayout.Width(55));
            }
            
            EditorGUI.BeginDisabledGroup(!HasSelection || isSettingThis);
            if (GUILayout.Button("Set", GUILayout.Width(40))) {
                SetPointFromSelection(trenchData, pointIndex);
            }
            EditorGUI.EndDisabledGroup();
            
            EditorGUI.BeginDisabledGroup(trenchData.Points.Count <= 2);
            if (GUILayout.Button("×", GUILayout.Width(25))) {
                RemovePoint(trenchData, pointIndex);
            }
            EditorGUI.EndDisabledGroup();
            
            EditorGUILayout.EndHorizontal();
            
            if (isSelected) {
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginDisabledGroup(!HasSelection);
                if (GUILayout.Button("Insert Before", GUILayout.ExpandWidth(true))) {
                    InsertPointBefore(trenchData, pointIndex);
                }
                if (GUILayout.Button("Insert After", GUILayout.ExpandWidth(true))) {
                    InsertPointAfter(trenchData, pointIndex);
                }
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndHorizontal();
            }
            
            EditorGUILayout.EndVertical();
        }
        
        void DrawPointSettingModeUI(TrenchDriverData trenchData) {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"Setting point [{_trenchSelectedPointIndex}]...", EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            if (HasSelection && GUILayout.Button("Apply Selection", GUILayout.Height(25))) {
                SetPointFromSelection(trenchData, _trenchSelectedPointIndex);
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
        
        void DrawTrenchVelocityInput() {
            var trenchData = GetSelectedTrenchDriverData();
            if (trenchData == null) return;
            
            if (DrawVelocityInputWithUnits(
                "Traction",
                trenchData,
                "(Positive = toward trench, Negative = away)")) {
                FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }
        
        #endregion
        
        #region Trench Propagation Direction
        
        void DrawTrenchPropagationDirection() {
            var trenchData = GetSelectedTrenchDriverData();
            if (trenchData == null) return;
            
            if (DrawPropagationDirection(trenchData)) {
                FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
            }
        }
        
        #endregion
        
        #region Trench Point Helpers
        
        Double3? GetNearestBoundaryVertex() {
            if (!HasSelection || CurrentSelectionCells == null || CurrentSelectionCells.Count == 0) 
                return null;
            
            var planetSettings = PlanetSettings.GetInstance();
            var dual = Builder.GetOrBuild(planetSettings.GetResolution());
            var cell = dual.GetCell(CurrentSelectionAnchorCell);
            
            return Vector.GetClosest(CurrentSelectionAnchorPosition, cell.Boundary);
        }
        
        void SetPointFromSelection(TrenchDriverData trenchData, int pointIndex) {
            Double3? vertex = GetNearestBoundaryVertex();
            if (!vertex.HasValue) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Set Trench Point");
            if (pointIndex >= 0 && pointIndex < trenchData.Points.Count) {
                trenchData.Points[pointIndex] = vertex.Value.normalized;
            }
            FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        void InsertPointBefore(TrenchDriverData trenchData, int pointIndex) {
            Double3? vertex = GetNearestBoundaryVertex();
            if (!vertex.HasValue) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Insert Trench Point");
            trenchData.Points.Insert(pointIndex, vertex.Value.normalized);
            _trenchSelectedPointIndex = pointIndex;
            FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        void InsertPointAfter(TrenchDriverData trenchData, int pointIndex) {
            Double3? vertex = GetNearestBoundaryVertex();
            if (!vertex.HasValue) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Insert Trench Point");
            trenchData.Points.Insert(pointIndex + 1, vertex.Value.normalized);
            _trenchSelectedPointIndex = pointIndex + 1;
            FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        void RemovePoint(TrenchDriverData trenchData, int pointIndex) {
            if (trenchData.Points.Count <= 2) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Remove Trench Point");
            trenchData.Points.RemoveAt(pointIndex);
            
            if (_trenchSelectedPointIndex >= trenchData.Points.Count) {
                _trenchSelectedPointIndex = trenchData.Points.Count - 1;
            }
            
            FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        void AddPointAtEnd(TrenchDriverData trenchData) {
            Double3 newPoint;
            if (trenchData.Points.Count >= 2) {
                Double3 lastDir = (trenchData.Points[trenchData.Points.Count - 1] - trenchData.Points[trenchData.Points.Count - 2]).normalized;
                Double3 tangent = lastDir - trenchData.EndPoint * Double3.Dot(lastDir, trenchData.EndPoint);
                if (tangent.sqrMagnitude > Double3.kEpsilon) {
                    newPoint = Rotation.RotateAroundAxis(trenchData.EndPoint, Double3.Cross(trenchData.EndPoint, tangent.normalized), 0.17);
                } else {
                    newPoint = Rotation.RotateAroundAxis(trenchData.EndPoint, Double3.up, 0.17);
                }
            } else {
                newPoint = Rotation.RotateAroundAxis(trenchData.EndPoint, Double3.up, 0.17);
            }
            
            Undo.RecordObject(FeaturesManager.Instance, "Add Trench Point");
            trenchData.Points.Add(newPoint.normalized);
            _trenchSelectedPointIndex = trenchData.Points.Count - 1;
            FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        #endregion
    }
}
