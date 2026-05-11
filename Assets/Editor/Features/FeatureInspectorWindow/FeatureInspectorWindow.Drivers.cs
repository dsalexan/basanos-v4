using System;
using Basanos.Editor.Features.Utilities;
using Basanos.Interaction.Runtime;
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
    public partial class FeatureInspectorWindow {
        #region Driver State

        // Shared UI state for driver editing (transient, not persisted)
        private readonly DriverEditorUIState _driverUIState = new();

        // Driver list states (transient)
        private readonly PointDriverEditorConfig _ftPointDriverConfig = new();
        private readonly DriverEditorState _ftPointDriverState = new();

        private readonly TrenchDriverEditorConfig _ftTrenchDriverConfig = new();
        private readonly DriverEditorState _ftTrenchDriverState = new();

        private readonly RotationalDriverEditorConfig _ftRotationalDriverConfig = new();
        private readonly DriverEditorState _ftRotationalDriverState = new();

        private static readonly string[] _driverTypeTabs = { "Point", "Trench", "Rotational" };

        // State for when a driver feature itself is selected (transient)
        private DriverEditorUIState _selectedDriverUIState = new();

        #endregion

        #region SubductionZone Editing State

        // Transient: Capture source feature reference (resolved from ID)
        private Feature _szCaptureSourceFeature;

        // Transient: UI scroll position for points list
        private Vector2 _szPointsListScrollPos;

        // Track the feature we need to restore selection to after point capture
        private Feature _szPreviousSelectedFeature;

        // Helper properties for checking editing mode
        private bool SZ_IsSelectingCaptureSource => State.CurrentEditingMode == EditingMode.SelectingCaptureSource;
        private bool SZ_IsSelectingOverridingPlate => State.CurrentEditingMode == EditingMode.SelectingOverridingPlate;
        private bool SZ_IsSettingPoint => State.CurrentEditingMode == EditingMode.SinglePointCapture;
        private bool SZ_IsContinuousAppendMode => State.CurrentEditingMode == EditingMode.ContinuousPointCapture;
        private bool SZ_IsInSpecialMode => State.CurrentEditingMode != EditingMode.Idle &&
                                            State.CurrentEditingMode != EditingMode.LegacyTrenchCapture;

        #endregion

        #region SubductionZone Mode Methods

        /// <summary>
        /// Enters capture source selection mode - user clicks a geometry feature to set as capture source.
        /// </summary>
        void SZ_EnterCaptureSourceSelectionMode() {
            SZ_ExitSpecialModeInternal();
            State.CurrentEditingMode = EditingMode.SelectingCaptureSource;
            _interactionController?.SetMode(InteractionController.InteractionMode.FeatureSelection);
            Repaint();
        }

        /// <summary>
        /// Enters overriding plate selection mode - user clicks a geometry feature to set as overriding plate.
        /// </summary>
        void SZ_EnterOverridingPlateSelectionMode() {
            SZ_ExitSpecialModeInternal();
            State.CurrentEditingMode = EditingMode.SelectingOverridingPlate;
            _interactionController?.SetMode(InteractionController.InteractionMode.FeatureSelection);
            Repaint();
        }

        /// <summary>
        /// Enters point setting mode for a specific point operation.
        /// </summary>
        void SZ_EnterPointSettingMode(int pointIndex, EditingContext.PointSettingOperation op) {
            if (_szCaptureSourceFeature == null) {
                Debug.LogWarning("Cannot enter point setting mode: No capture source feature selected.");
                return;
            }

            SZ_ExitSpecialModeInternal();
            State.CurrentEditingMode = EditingMode.SinglePointCapture;
            State.EditingContext.SettingPointIndex = pointIndex;
            State.EditingContext.PendingOperation = op;

            // Store current selection so we can restore it later
            _szPreviousSelectedFeature = SelectedFeature;

            // Temporarily set capture source as selected feature (required for CaptureTargetPolygons)
            _interactionController?.SetSelectedFeature(_szCaptureSourceFeature);
            _interactionController?.SetMode(InteractionController.InteractionMode.PolygonPointCapture);
            Repaint();
        }

        /// <summary>
        /// Internal helper to exit special modes without restoring interaction state.
        /// </summary>
        void SZ_ExitSpecialModeInternal() {
            State.CurrentEditingMode = EditingMode.Idle;
            State.EditingContext.PendingOperation = EditingContext.PointSettingOperation.None;
            State.EditingContext.SettingPointIndex = -1;
            State.EditingContext.CapturedPoints.Clear();
        }

        /// <summary>
        /// Exits all special SubductionZone editing modes and restores normal state.
        /// </summary>
        void SZ_ExitSpecialMode() {
            bool wasInSpecialMode = SZ_IsInSpecialMode;
            SZ_ExitSpecialModeInternal();

            if (wasInSpecialMode) {
                // Restore previous selection if we had one
                if (_szPreviousSelectedFeature != null) {
                    _interactionController?.SetSelectedFeature(_szPreviousSelectedFeature);
                    _szPreviousSelectedFeature = null;
                }
                _interactionController?.SetMode(InteractionController.InteractionMode.RegionSelection);
            }

            Repaint();
        }


        /// <summary>
        /// Finishes continuous append mode, keeping all captured points.
        /// </summary>
        void SZ_FinishContinuousAppendMode() {
            if (!SZ_IsContinuousAppendMode) return;

            int addedCount = State.EditingContext.CapturedPoints.Count;
            Debug.Log($"[SubductionZone] Finished continuous append mode. Added {addedCount} points.");

            // Points are already added to TrenchPoints as we capture them
            SZ_ResetContinuousAppendMode();

            // Restore previous selection
            if (_szPreviousSelectedFeature != null) {
                _interactionController?.SetSelectedFeature(_szPreviousSelectedFeature);
                _szPreviousSelectedFeature = null;
            }
            _interactionController?.SetMode(InteractionController.InteractionMode.RegionSelection);

            Repaint();
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Resets continuous append mode state.
        /// </summary>
        void SZ_ResetContinuousAppendMode() {
            State.CurrentEditingMode = EditingMode.Idle;
            State.EditingContext.CapturedPoints.Clear();
            State.EditingContext.CaptureStartIndex = 0;
        }


        /// <summary>
        /// Gets the display name for a feature, or a fallback if null.
        /// </summary>
        string GetFeatureDisplayName(Feature feature, string fallback = "(None)") {
            if (feature == null) return fallback;
            return $"{feature.Type} ({feature.ID.Substring(0, Math.Min(8, feature.ID.Length))})";
        }

        /// <summary>
        /// Gets the display name for a feature ID by looking it up.
        /// </summary>
        string GetFeatureDisplayNameById(string featureId, string fallback = "(None)") {
            if (string.IsNullOrEmpty(featureId)) return fallback;
            var feature = FeaturesManager.Instance?.FindFeatureById(featureId);
            return GetFeatureDisplayName(feature, $"(Missing: {featureId.Substring(0, Math.Min(8, featureId.Length))})");
        }

        #endregion

        #region SubductionZone Event Handlers


        /// <summary>
        /// Removes a point from the SubductionZone trench at the specified index.
        /// </summary>
        void SZ_RemovePoint(SubductionZoneDriverData data, int index) {
            if (data == null || data.TrenchPoints.Count <= 2) {
                Debug.LogWarning("[SubductionZone] Cannot remove point: minimum 2 points required.");
                return;
            }

            if (index < 0 || index >= data.TrenchPoints.Count) {
                Debug.LogWarning($"[SubductionZone] Invalid point index: {index}");
                return;
            }

            Undo.RecordObject(FeaturesManager.Instance, "Remove Subduction Zone Point");
            data.TrenchPoints.RemoveAt(index);

            // Adjust selection if needed
            if (State.EditingContext.SelectedPointIndex >= data.TrenchPoints.Count) {
                State.EditingContext.SelectedPointIndex = data.TrenchPoints.Count - 1;
            }

            MarkFeatureDirty();
            Debug.Log($"[SubductionZone] Removed point at index {index}. Remaining: {data.TrenchPoints.Count}");
            Repaint();
            SceneView.RepaintAll();
        }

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

            var driversFoldout = State.GetFoldout("i_drivers", true);
            driversFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(driversFoldout, "Kinematic Drivers");
            State.SetFoldout("i_drivers", driversFoldout);

            if (driversFoldout) {
                EditorGUILayout.Space(5);
                State.DriverTypeTab = GUILayout.Toolbar(State.DriverTypeTab, _driverTypeTabs);
                EditorGUILayout.Space(5);

                switch (State.DriverTypeTab) {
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
            EditorGUILayout.LabelField($"Drivers: Point ({pointCount}) | Trench ({trenchCount}) | Rotational ({rotationalCount})");
            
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
