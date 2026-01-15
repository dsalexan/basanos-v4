using System;
using Basanos.Editor.Features.Utilities;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing kinematic driver editing UI for Feature Tools window.
    /// Provides controls for Point, Trench, and Rotational drivers without geometry operations.
    /// </summary>
    public partial class FeatureToolsWindow {
        #region Driver State
        
        // Shared UI state for driver editing
        private readonly DriverEditorUIState _driverUIState = new();
        
        // Driver list states
        private readonly PointDriverEditorConfig _ftPointDriverConfig = new();
        private readonly DriverEditorState _ftPointDriverState = new();
        
        private readonly TrenchDriverEditorConfig _ftTrenchDriverConfig = new();
        private readonly DriverEditorState _ftTrenchDriverState = new();
        
        private readonly RotationalDriverEditorConfig _ftRotationalDriverConfig = new();
        private readonly DriverEditorState _ftRotationalDriverState = new();
        
        // Subduction Zone driver list states
        private readonly SubductionZoneDriverEditorConfig _ftSubductionZoneDriverConfig = new();
        private readonly DriverEditorState _ftSubductionZoneDriverState = new();
        
        // Force type tab (0 = Point, 1 = Trench, 2 = Rotational, 3 = Subduction Zone)
        private int _driverTypeTab = 0;
        private static readonly string[] _driverTypeTabs = { "Point", "Trench", "Rotational", "Subduction Zone" };
        
        // Foldout state
        private bool _driversFoldout = true;
        
        // State for when a driver feature itself is selected (not as a child of geometry feature)
        private DriverEditorUIState _selectedDriverUIState = new();
        
        #endregion
        
        #region Selected Driver Controls
        
        /// <summary>
        /// Draws controls for when a driver feature itself is selected (not as a child).
        /// </summary>
        void DrawSelectedDriverControls() {
            if (SelectedFeature == null || !IsDriverFeature(SelectedFeature)) return;
            
            EditorGUILayout.LabelField("Driver Properties", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
            
            // Sync geographic state if needed
            SyncSelectedDriverGeographic();
            
            // Subduction Zone - Add explicit re-capture support
            if (SelectedFeature.Type == FeatureType.SubductionZoneDriver) {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Recapture Points", GUILayout.ExpandWidth(false))) {
                    var parent = FeaturesManager.Instance.GetParent(SelectedFeature);
                    if (parent != null) {
                        StartSubductionCapture(parent, SelectedFeature);
                    } else {
                        Debug.LogWarning("Cannot recapture points: Feature has no parent.");
                    }
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.Space(5);
            }
            
            if (DriverEditorUtils.DrawDriverEditor(SelectedFeature, ref _selectedDriverUIState, () => {
                MarkFeatureDirty();
            })) {
                // Already marked dirty in callback
            }
        }
        
        /// <summary>
        /// Syncs the geographic cache for the selected driver feature.
        /// </summary>
        void SyncSelectedDriverGeographic() {
            switch (SelectedFeature?.DriverData) {
                case PointDriverData point:
                    _selectedDriverUIState.SyncFromPosition(point.AnchorPoint);
                    break;
                case RotationalAxisDriverData rotational:
                    _selectedDriverUIState.SyncFromPosition(rotational.Axis);
                    break;
                // Trench and SubductionZone don't have a single position to sync
            }
        }
        
        #endregion
        
        #region Driver Section Drawing
        
        /// <summary>
        /// Draws the drivers section for kinematic driver features.
        /// Called from DrawSelectedFeatureSection when a driver-capable feature is selected.
        /// </summary>
        void DrawDriversSection() {
            if (SelectedFeature == null) return;
            
            _driversFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(_driversFoldout, "Kinematic Drivers");
            if (_driversFoldout) {
                EditorGUILayout.Space(5);
                _driverTypeTab = GUILayout.Toolbar(_driverTypeTab, _driverTypeTabs);
                EditorGUILayout.Space(5);
                
                switch (_driverTypeTab) {
                    case 0:
                        DrawPointDriversUI();
                        break;
                    case 1:
                        DrawTrenchDriversUI();
                        break;
                    case 2:
                        DrawRotationalDriversUI();
                        break;
                    case 3:
                        DrawSubductionZoneDriversUI();
                        break;
                }
                
                EditorGUILayout.Space(5);
                DrawDriverInfo();
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }
        
        #endregion
        
        #region Point Drivers UI
        
        void DrawPointDriversUI() {
            var selectedDriver = DriverEditorUtils.DrawDriverList(
                SelectedFeature,
                _ftPointDriverConfig,
                _ftPointDriverState,
                onSelectionChanged: SyncPointDriverGeographic,
                onDriverAdded: SyncPointDriverGeographic,
                onListModified: MarkFeatureDirty
            );
            
            var pointData = GetSelectedFTPointDriverData();
            if (pointData == null) return;
            
            EditorGUILayout.Space(10);
            
            // Anchor Point Input
            Double3 anchor = pointData.AnchorPoint;
            if (DriverEditorUtils.DrawPositionInput("Anchor Point", ref anchor, ref _driverUIState.UseGeographicInput, ref _driverUIState.CachedLatitude, ref _driverUIState.CachedLongitude)) {
                pointData.AnchorPoint = anchor.normalized;
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Anchor Presets
            DriverEditorUtils.DrawPositionPresets("Anchor Presets", pos => {
                pointData.AnchorPoint = pos.normalized;
                SyncPointDriverGeographic();
                MarkFeatureDirty();
            });
            
            EditorGUILayout.Space(5);
            
            // Velocity Input
            if (DriverEditorUtils.DrawVelocityInputWithUnits("Velocity", pointData, "(Positive = toward anchor, Negative = away)", ref _driverUIState.VelocityUnit)) {
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Propagation Direction
            if (DriverEditorUtils.DrawPropagationDirection(pointData)) {
                MarkFeatureDirty();
            }
        }
        
        PointDriverData GetSelectedFTPointDriverData() {
            var driverList = _ftPointDriverConfig.GetOrCreateDriverList(SelectedFeature, FeatureType.PointVelocityDriver);
            if (_ftPointDriverState.SelectedIndex < 0 || _ftPointDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_ftPointDriverState.SelectedIndex].DriverData as PointDriverData;
        }
        
        void SyncPointDriverGeographic() {
            var data = GetSelectedFTPointDriverData();
            if (data != null) {
                _driverUIState.SyncFromPosition(data.AnchorPoint);
            }
        }
        
        #endregion
        
        #region Trench Drivers UI
        
        void DrawTrenchDriversUI() {
            var selectedDriver = DriverEditorUtils.DrawDriverList(
                SelectedFeature,
                _ftTrenchDriverConfig,
                _ftTrenchDriverState,
                onSelectionChanged: null,
                onDriverAdded: null,
                onListModified: MarkFeatureDirty
            );
            
            var trenchData = GetSelectedFTTrenchDriverData();
            if (trenchData == null) return;
            
            EditorGUILayout.Space(10);
            
            // Trench points info
            EditorGUILayout.LabelField("Trench Line", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Points: {trenchData.Points.Count}");
            EditorGUILayout.LabelField($"Arc Length: {trenchData.TotalArcLengthRadians * Double3.Rad2Deg:F2}°");
            
            EditorGUILayout.Space(5);
            
            // Velocity Input
            if (DriverEditorUtils.DrawVelocityInputWithUnits("Velocity", trenchData, "(Positive = toward trench, Negative = away)", ref _driverUIState.VelocityUnit)) {
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Propagation Direction
            if (DriverEditorUtils.DrawPropagationDirection(trenchData)) {
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox("Use Kinematics Tools window for detailed trench point editing.", MessageType.Info);
        }
        
        TrenchDriverData GetSelectedFTTrenchDriverData() {
            var driverList = _ftTrenchDriverConfig.GetOrCreateDriverList(SelectedFeature, FeatureType.TrenchVelocityDriver);
            if (_ftTrenchDriverState.SelectedIndex < 0 || _ftTrenchDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_ftTrenchDriverState.SelectedIndex].DriverData as TrenchDriverData;
        }
        
        #endregion
        
        #region Rotational Drivers UI
        
        void DrawRotationalDriversUI() {
            var selectedDriver = DriverEditorUtils.DrawDriverList(
                SelectedFeature,
                _ftRotationalDriverConfig,
                _ftRotationalDriverState,
                onSelectionChanged: SyncRotationalDriverGeographic,
                onDriverAdded: SyncRotationalDriverGeographic,
                onListModified: MarkFeatureDirty
            );
            
            var rotationalData = GetSelectedFTRotationalDriverData();
            if (rotationalData == null) return;
            
            EditorGUILayout.Space(10);
            
            // Axis Input
            Double3 axis = rotationalData.Axis;
            if (DriverEditorUtils.DrawPositionInput("Rotation Axis (Euler Pole)", ref axis, ref _driverUIState.UseGeographicInput, ref _driverUIState.CachedLatitude, ref _driverUIState.CachedLongitude)) {
                rotationalData.Axis = axis.normalized;
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Axis Presets
            DriverEditorUtils.DrawPositionPresets("Axis Presets", pos => {
                rotationalData.Axis = pos.normalized;
                SyncRotationalDriverGeographic();
                MarkFeatureDirty();
            });
            
            EditorGUILayout.Space(5);
            
            // Velocity Input
            if (DriverEditorUtils.DrawVelocityInputWithUnits("Angular Velocity", rotationalData, "(Positive = counter-clockwise, Negative = clockwise)", ref _driverUIState.VelocityUnit)) {
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Propagation Direction
            if (DriverEditorUtils.DrawPropagationDirection(rotationalData)) {
                MarkFeatureDirty();
            }
        }
        
        RotationalAxisDriverData GetSelectedFTRotationalDriverData() {
            var driverList = _ftRotationalDriverConfig.GetOrCreateDriverList(SelectedFeature, FeatureType.RotationalAxisDriver);
            if (_ftRotationalDriverState.SelectedIndex < 0 || _ftRotationalDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_ftRotationalDriverState.SelectedIndex].DriverData as RotationalAxisDriverData;
        }
        
        void SyncRotationalDriverGeographic() {
            var data = GetSelectedFTRotationalDriverData();
            if (data != null) {
                _driverUIState.SyncFromPosition(data.Axis);
            }
        }
        
        #endregion
        
        #region Subduction Zone Drivers UI
        
        void DrawSubductionZoneDriversUI() {
            var selectedDriver = DriverEditorUtils.DrawDriverList(
                SelectedFeature,
                _ftSubductionZoneDriverConfig,
                _ftSubductionZoneDriverState,
                onSelectionChanged: null,
                onDriverAdded: null,
                onListModified: MarkFeatureDirty
            );
            
            var subductionData = GetSelectedFTSubductionZoneDriverData();
            if (subductionData == null) return;
            
            EditorGUILayout.Space(10);
            
            // Trench geometry info
            EditorGUILayout.LabelField("Trench Geometry", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Points: {subductionData.TrenchPoints.Count}");
            
            EditorGUI.BeginChangeCheck();
            bool closed = EditorGUILayout.Toggle("Closed Loop", subductionData.Closed);
            if (EditorGUI.EndChangeCheck()) {
                subductionData.Closed = closed;
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Polarity
            EditorGUILayout.LabelField("Subduction Polarity", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            bool isLeftSide = EditorGUILayout.Toggle("Left Side Subducts", subductionData.IsLeftSideSubducting);
            if (EditorGUI.EndChangeCheck()) {
                subductionData.IsLeftSideSubducting = isLeftSide;
                MarkFeatureDirty();
            }
            EditorGUILayout.HelpBox(isLeftSide ? "Left of trench direction subducts" : "Right of trench direction subducts", MessageType.None);
            
            EditorGUILayout.Space(5);
            
            // Convergence parameters
            EditorGUILayout.LabelField("Convergence", EditorStyles.boldLabel);
            
            EditorGUI.BeginChangeCheck();
            double convRate = EditorGUILayout.DoubleField("Convergence Rate (cm/yr)", subductionData.ConvergenceRate);
            if (EditorGUI.EndChangeCheck()) {
                subductionData.ConvergenceRate = convRate;
                MarkFeatureDirty();
            }
            
            EditorGUI.BeginChangeCheck();
            float subShare = EditorGUILayout.Slider("Subducting Share", (float)subductionData.SubductingShare, 0f, 1f);
            if (EditorGUI.EndChangeCheck()) {
                subductionData.SubductingShare = subShare;
                MarkFeatureDirty();
            }
            EditorGUILayout.HelpBox($"Subducting plate: {subShare * 100:F0}% | Overriding: {(1 - subShare) * 100:F0}%", MessageType.None);
            
            EditorGUILayout.Space(5);
            
            // Rollback / back-arc
            EditorGUILayout.LabelField("Rollback / Back-Arc", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            double rollback = EditorGUILayout.DoubleField("Rollback Rate (cm/yr)", subductionData.RollbackRate);
            if (EditorGUI.EndChangeCheck()) {
                subductionData.RollbackRate = rollback;
                MarkFeatureDirty();
            }
            EditorGUILayout.HelpBox("Positive = overriding plate extends away from trench", MessageType.None);
            
            EditorGUILayout.Space(5);
            
            // Oblique shear
            EditorGUILayout.LabelField("Oblique Shear", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            double shear = EditorGUILayout.DoubleField("Trench-Parallel Rate (cm/yr)", subductionData.TrenchParallelRate);
            if (EditorGUI.EndChangeCheck()) {
                subductionData.TrenchParallelRate = shear;
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Influence / falloff
            EditorGUILayout.LabelField("Influence Zone", EditorStyles.boldLabel);
            
            EditorGUI.BeginChangeCheck();
            double width = EditorGUILayout.DoubleField("Influence Width (rad)", subductionData.InfluenceWidth);
            if (EditorGUI.EndChangeCheck()) {
                subductionData.InfluenceWidth = System.Math.Max(0.01, width);
                MarkFeatureDirty();
            }
            EditorGUILayout.LabelField($"≈ {subductionData.InfluenceWidth * 57.2958:F1}°", EditorStyles.miniLabel);
            
            EditorGUI.BeginChangeCheck();
            double maxInf = EditorGUILayout.DoubleField("Max Influence (rad)", subductionData.MaxInfluence);
            if (EditorGUI.EndChangeCheck()) {
                subductionData.MaxInfluence = System.Math.Max(subductionData.InfluenceWidth, maxInf);
                MarkFeatureDirty();
            }
            EditorGUILayout.LabelField($"≈ {subductionData.MaxInfluence * 57.2958:F1}°", EditorStyles.miniLabel);
            
            EditorGUILayout.Space(5);
            
            // Propagation Direction
            if (DriverEditorUtils.DrawPropagationDirection(subductionData)) {
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox("Use Kinematics Tools window for detailed trench point editing.", MessageType.Info);
        }
        
        SubductionZoneDriverData GetSelectedFTSubductionZoneDriverData() {
            var driverList = _ftSubductionZoneDriverConfig.GetOrCreateDriverList(SelectedFeature, FeatureType.SubductionZoneDriver);
            if (_ftSubductionZoneDriverState.SelectedIndex < 0 || _ftSubductionZoneDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_ftSubductionZoneDriverState.SelectedIndex].DriverData as SubductionZoneDriverData;
        }
        
        #endregion
        
        #region Driver Helpers
        

        
        /// <summary>
        /// Draws info summary for selected driver.
        /// </summary>
        void DrawDriverInfo() {
            if (SelectedFeature == null) return;
            
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            int pointCount = SelectedFeature.Children?.FindAll(c => c.Type == FeatureType.PointVelocityDriver).Count ?? 0;
            int trenchCount = SelectedFeature.Children?.FindAll(c => c.Type == FeatureType.TrenchVelocityDriver).Count ?? 0;
            int rotationalCount = SelectedFeature.Children?.FindAll(c => c.Type == FeatureType.RotationalAxisDriver).Count ?? 0;
            int subductionCount = SelectedFeature.Children?.FindAll(c => c.Type == FeatureType.SubductionZoneDriver).Count ?? 0;
            
            EditorGUILayout.LabelField($"Drivers: Point ({pointCount}) | Trench ({trenchCount}) | Rotational ({rotationalCount}) | Subduction ({subductionCount})");
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Marks the feature as dirty and notifies the features manager.
        /// </summary>
        void MarkFeatureDirty() {
            if (SelectedFeature == null) return;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            featuresManager.NotifyFeatureModified(SelectedFeature.ID);
            EditorUtility.SetDirty(featuresManager);
        }
        
        /// <summary>
        /// Checks if the selected feature is a driver-type feature (has no geometry, just driver data).
        /// </summary>
        bool IsDriverFeature(Feature feature) {
            if (feature == null) return false;
            return feature.Type == FeatureType.PointVelocityDriver ||
                   feature.Type == FeatureType.TrenchVelocityDriver ||
                   feature.Type == FeatureType.RotationalAxisDriver ||
                   feature.Type == FeatureType.SubductionZoneDriver;
        }
        
        /// <summary>
        /// Checks if the feature can have kinematic drivers (geometry features).
        /// </summary>
        bool CanHaveDrivers(Feature feature) {
            if (feature == null) return false;
            // Geometry features can have drivers, driver features cannot
            return !IsDriverFeature(feature);
        }
        
        #endregion
    }
}
