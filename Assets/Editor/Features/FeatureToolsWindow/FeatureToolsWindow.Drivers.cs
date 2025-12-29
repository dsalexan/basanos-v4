using System;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing kinematic driver editing UI for Feature Tools window.
    /// Provides controls for Point, Trench, and Rotational drivers without geometry operations.
    /// </summary>
    public partial class FeatureToolsWindow {
        #region Driver State
        
        // Velocity unit state
        private DriverEditorUtils.VelocityUnit _driverVelocityUnit = DriverEditorUtils.VelocityUnit.CmPerYear;
        
        // Coordinate input state
        private bool _driverUseGeographicInput = false;
        private double _driverCachedLat = 0.0;
        private double _driverCachedLon = 0.0;
        
        // Driver list states
        private readonly PointDriverEditorConfig _ftPointDriverConfig = new();
        private readonly DriverEditorState _ftPointDriverState = new();
        
        private readonly TrenchDriverEditorConfig _ftTrenchDriverConfig = new();
        private readonly DriverEditorState _ftTrenchDriverState = new();
        
        private readonly RotationalDriverEditorConfig _ftRotationalDriverConfig = new();
        private readonly DriverEditorState _ftRotationalDriverState = new();
        
        // Force type tab (0 = Point, 1 = Trench, 2 = Rotational)
        private int _driverTypeTab = 0;
        private static readonly string[] _driverTypeTabs = { "Point", "Trench", "Rotational" };
        
        // Foldout state
        private bool _driversFoldout = true;
        
        #endregion
        
        #region Driver Section Drawing
        
        /// <summary>
        /// Draws the drivers section for kinematic driver features.
        /// Called from DrawSelectedFeatureSection when a driver-capable feature is selected.
        /// </summary>
        void DrawDriversSection() {
            if (_selectedFeature == null) return;
            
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
                _selectedFeature,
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
            if (DriverEditorUtils.DrawPositionInput("Anchor Point", ref anchor, ref _driverUseGeographicInput, ref _driverCachedLat, ref _driverCachedLon)) {
                pointData.AnchorPoint = anchor.normalized;
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Anchor Presets
            DrawDriverPositionPresets("Anchor Presets", pos => {
                pointData.AnchorPoint = pos.normalized;
                SyncPointDriverGeographic();
                MarkFeatureDirty();
            });
            
            EditorGUILayout.Space(5);
            
            // Velocity Input
            if (DriverEditorUtils.DrawVelocityInputWithUnits("Velocity", pointData, "(Positive = toward anchor, Negative = away)", ref _driverVelocityUnit)) {
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Propagation Direction
            if (DriverEditorUtils.DrawPropagationDirection(pointData)) {
                MarkFeatureDirty();
            }
        }
        
        PointDriverData GetSelectedFTPointDriverData() {
            var driverList = _ftPointDriverConfig.GetOrCreateDriverList(_selectedFeature, FeatureType.PointVelocityDriver);
            if (_ftPointDriverState.SelectedIndex < 0 || _ftPointDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_ftPointDriverState.SelectedIndex].DriverData as PointDriverData;
        }
        
        void SyncPointDriverGeographic() {
            var data = GetSelectedFTPointDriverData();
            if (data != null) {
                DriverEditorUtils.SyncGeographicCache(data.AnchorPoint, ref _driverCachedLat, ref _driverCachedLon);
            }
        }
        
        #endregion
        
        #region Trench Drivers UI
        
        void DrawTrenchDriversUI() {
            var selectedDriver = DriverEditorUtils.DrawDriverList(
                _selectedFeature,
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
            if (DriverEditorUtils.DrawVelocityInputWithUnits("Velocity", trenchData, "(Positive = toward trench, Negative = away)", ref _driverVelocityUnit)) {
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
            var driverList = _ftTrenchDriverConfig.GetOrCreateDriverList(_selectedFeature, FeatureType.TrenchVelocityDriver);
            if (_ftTrenchDriverState.SelectedIndex < 0 || _ftTrenchDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_ftTrenchDriverState.SelectedIndex].DriverData as TrenchDriverData;
        }
        
        #endregion
        
        #region Rotational Drivers UI
        
        void DrawRotationalDriversUI() {
            var selectedDriver = DriverEditorUtils.DrawDriverList(
                _selectedFeature,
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
            if (DriverEditorUtils.DrawPositionInput("Rotation Axis (Euler Pole)", ref axis, ref _driverUseGeographicInput, ref _driverCachedLat, ref _driverCachedLon)) {
                rotationalData.Axis = axis.normalized;
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Axis Presets
            DrawDriverPositionPresets("Axis Presets", pos => {
                rotationalData.Axis = pos.normalized;
                SyncRotationalDriverGeographic();
                MarkFeatureDirty();
            });
            
            EditorGUILayout.Space(5);
            
            // Velocity Input
            if (DriverEditorUtils.DrawVelocityInputWithUnits("Angular Velocity", rotationalData, "(Positive = counter-clockwise, Negative = clockwise)", ref _driverVelocityUnit)) {
                MarkFeatureDirty();
            }
            
            EditorGUILayout.Space(5);
            
            // Propagation Direction
            if (DriverEditorUtils.DrawPropagationDirection(rotationalData)) {
                MarkFeatureDirty();
            }
        }
        
        RotationalAxisDriverData GetSelectedFTRotationalDriverData() {
            var driverList = _ftRotationalDriverConfig.GetOrCreateDriverList(_selectedFeature, FeatureType.RotationalAxisDriver);
            if (_ftRotationalDriverState.SelectedIndex < 0 || _ftRotationalDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_ftRotationalDriverState.SelectedIndex].DriverData as RotationalAxisDriverData;
        }
        
        void SyncRotationalDriverGeographic() {
            var data = GetSelectedFTRotationalDriverData();
            if (data != null) {
                DriverEditorUtils.SyncGeographicCache(data.Axis, ref _driverCachedLat, ref _driverCachedLon);
            }
        }
        
        #endregion
        
        #region Driver Helpers
        
        /// <summary>
        /// Draws position preset buttons for drivers.
        /// </summary>
        void DrawDriverPositionPresets(string label, Action<Double3> onPresetSelected) {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            
            if (GUILayout.Button("North Pole", GUILayout.Height(25))) {
                onPresetSelected(Double3.up);
            }
            
            if (GUILayout.Button("Equator (0°)", GUILayout.Height(25))) {
                onPresetSelected(Double3.forward);
            }
            
            if (GUILayout.Button("South Pole", GUILayout.Height(25))) {
                onPresetSelected(-Double3.up);
            }
            
            EditorGUILayout.EndHorizontal();
        }
        
        /// <summary>
        /// Draws info summary for selected driver.
        /// </summary>
        void DrawDriverInfo() {
            if (_selectedFeature == null) return;
            
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            int pointCount = _selectedFeature.Children?.FindAll(c => c.Type == FeatureType.PointVelocityDriver).Count ?? 0;
            int trenchCount = _selectedFeature.Children?.FindAll(c => c.Type == FeatureType.TrenchVelocityDriver).Count ?? 0;
            int rotationalCount = _selectedFeature.Children?.FindAll(c => c.Type == FeatureType.RotationalAxisDriver).Count ?? 0;
            
            EditorGUILayout.LabelField($"Drivers: Point ({pointCount}) | Trench ({trenchCount}) | Rotational ({rotationalCount})");
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Marks the feature as dirty and notifies the features manager.
        /// </summary>
        void MarkFeatureDirty() {
            if (_selectedFeature == null) return;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            featuresManager.NotifyFeatureModified(_selectedFeature.ID);
            EditorUtility.SetDirty(featuresManager);
        }
        
        /// <summary>
        /// Checks if the selected feature is a driver-type feature (has no geometry, just driver data).
        /// </summary>
        bool IsDriverFeature(Feature feature) {
            if (feature == null) return false;
            return feature.Type == FeatureType.PointVelocityDriver ||
                   feature.Type == FeatureType.TrenchVelocityDriver ||
                   feature.Type == FeatureType.RotationalAxisDriver;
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
