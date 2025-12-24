using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing trench force editing UI.
    /// Uses the generic force editor infrastructure with trench-specific customizations.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Trench Force State
        
        private readonly TrenchForceEditorConfig _trenchForceConfig = new();
        private readonly ForceEditorState _trenchForceState = new();
        
        #endregion
        
        #region Trench Forces List
        
        /// <summary>
        /// Draws the list of trench forces for the selected feature.
        /// </summary>
        void DrawTrenchForcesList() {
            var selectedForce = DrawForceList(
                _trenchForceConfig,
                _trenchForceState,
                onSelectionChanged: () => _trenchEndpointMode = 0,
                onListModified: () => {
                    _trenchEndpointMode = 0;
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
        
        #region Trench Endpoints Input
        
        /// <summary>
        /// Draws the trench endpoints input section.
        /// </summary>
        void DrawTrenchEndpointsInput() {
            var trench = GetSelectedTrenchForce();
            if (trench == null) return;
            
            EditorGUILayout.LabelField("Trench Endpoints", EditorStyles.boldLabel);
            
            // Start point
            DrawEndpointInput("Start", trench.StartPoint, 1, SetTrenchStartFromSelection);
            
            // End point
            DrawEndpointInput("End", trench.EndPoint, 2, SetTrenchEndFromSelection);
            
            if (!HasSelection) {
                EditorGUILayout.LabelField("(Use Interaction tools to select cells)", EditorStyles.miniLabel);
            }
            
            // Arc info
            double arcLengthDeg = trench.ArcLengthRadians * Double3.Rad2Deg;
            EditorGUILayout.LabelField($"Arc Length: {arcLengthDeg:F2}°", EditorStyles.miniLabel);
        }
        
        /// <summary>
        /// Draws input controls for a single endpoint (start or end).
        /// </summary>
        void DrawEndpointInput(string label, Double3 point, int settingModeValue, System.Action setFromSelection) {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            var (lat, lon) = Sphere.ToGeographic(point);
            EditorGUILayout.LabelField($"{label}: ({lat:F1}°, {lon:F1}°)");
            
            bool isSettingThis = _trenchEndpointMode == settingModeValue;
            
            EditorGUILayout.BeginHorizontal();
            if (isSettingThis) {
                EditorGUILayout.LabelField("Select a cell...", EditorStyles.boldLabel);
                if (GUILayout.Button("Cancel", GUILayout.Width(60))) {
                    _trenchEndpointMode = 0;
                }
                if (HasSelection && GUILayout.Button("Apply", GUILayout.Width(60))) {
                    setFromSelection();
                    _trenchEndpointMode = 0;
                }
            } else {
                EditorGUI.BeginDisabledGroup(!HasSelection);
                if (GUILayout.Button("Set from Selection", GUILayout.Height(20))) {
                    setFromSelection();
                }
                EditorGUI.EndDisabledGroup();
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
        
        #region Trench Force Helpers
        
        /// <summary>
        /// Sets the trench start point from the current cell selection centroid.
        /// </summary>
        void SetTrenchStartFromSelection() {
            var trench = GetSelectedTrenchForce();
            if (trench == null || !HasSelection) return;
            
            Double3? centroid = GetSelectionCentroid();
            if (!centroid.HasValue) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Set Trench Start");
            SetSelectedTrenchForce(_trenchForceConfig.WithStartPoint(trench, centroid.Value));
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        /// <summary>
        /// Sets the trench end point from the current cell selection centroid.
        /// </summary>
        void SetTrenchEndFromSelection() {
            var trench = GetSelectedTrenchForce();
            if (trench == null || !HasSelection) return;
            
            Double3? centroid = GetSelectionCentroid();
            if (!centroid.HasValue) return;
            
            Undo.RecordObject(FeaturesManager.Instance, "Set Trench End");
            SetSelectedTrenchForce(_trenchForceConfig.WithEndPoint(trench, centroid.Value));
            EditorUtility.SetDirty(FeaturesManager.Instance);
            UpdatePreview();
        }
        
        #endregion
    }
}
