using Basanos.Editor.Features.Utilities;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing point driver editing UI.
    /// Uses the generic driver editor infrastructure with point-specific customizations.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Point Driver State
        
        private readonly PointDriverEditorConfig _pointDriverConfig = new();
        private readonly DriverEditorState _pointDriverState = new();
        
        #endregion
        
        #region Point Drivers List
        
        /// <summary>
        /// Draws the list of point drivers for the selected feature.
        /// </summary>
        void DrawPointDriversList() {
            var selectedDriver = DrawDriverList(
                _pointDriverConfig,
                _pointDriverState,
                onSelectionChanged: SyncGeographicFromAnchor,
                onDriverAdded: SyncGeographicFromAnchor,
                onListModified: UpdatePreview
            );
        }
        
        /// <summary>
        /// Gets the currently selected point driver's DriverData, or null if none.
        /// </summary>
        PointDriverData GetSelectedPointDriverData() {
            var driverList = _pointDriverConfig.GetOrCreateDriverList(_selectedFeature, FeatureType.PointVelocityDriver);
            if (_pointDriverState.SelectedIndex < 0 || _pointDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_pointDriverState.SelectedIndex].DriverData as PointDriverData;
        }
        
        /// <summary>
        /// Gets the currently selected point driver Feature, or null if none.
        /// </summary>
        Feature GetSelectedPointDriverFeature() {
            var driverList = _pointDriverConfig.GetOrCreateDriverList(_selectedFeature, FeatureType.PointVelocityDriver);
            if (_pointDriverState.SelectedIndex < 0 || _pointDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_pointDriverState.SelectedIndex];
        }
        
        #endregion
        
        #region Anchor Point Input
        
        /// <summary>
        /// Draws the anchor point input controls.
        /// </summary>
        void DrawAnchorPointInput() {
            var pointData = GetSelectedPointDriverData();
            if (pointData == null) return;
            
            Double3 anchor = pointData.AnchorPoint;
            if (DrawPositionInput("Anchor Point", ref anchor, ref _kinematicsUIState.UseGeographicInput, ref _kinematicsUIState.CachedLatitude, ref _kinematicsUIState.CachedLongitude)) {
                pointData.AnchorPoint = anchor.normalized;
                FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }
        
        #endregion
        
        #region Velocity Input
        
        /// <summary>
        /// Draws the velocity input field.
        /// </summary>
        void DrawPointVelocityInput() {
            var pointData = GetSelectedPointDriverData();
            if (pointData == null) return;
            
            if (DrawVelocityInputWithUnits(
                "Velocity", 
                pointData,
                "(Positive = toward anchor, Negative = away)")) {
                FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }
        
        #endregion
        
        #region Point Propagation Direction
        
        /// <summary>
        /// Draws the propagation direction controls for the point driver.
        /// </summary>
        void DrawPointPropagationDirection() {
            var pointData = GetSelectedPointDriverData();
            if (pointData == null) return;
            
            if (DrawPropagationDirection(pointData)) {
                FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
            }
        }
        
        #endregion
        
        #region Anchor Presets
        
        /// <summary>
        /// Draws preset buttons for common anchor configurations.
        /// </summary>
        void DrawAnchorPresetButtons() {
            var pointData = GetSelectedPointDriverData();
            if (pointData == null) return;
            
            DrawPositionPresets("Anchor Presets", anchor => {
                pointData.AnchorPoint = anchor.normalized;
                SyncGeographicFromAnchor();
                FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            });
        }
        
        /// <summary>
        /// Syncs the geographic latitude/longitude cache from the current anchor.
        /// </summary>
        void SyncGeographicFromAnchor() {
            var data = GetSelectedPointDriverData();
            if (data == null) return;
            _kinematicsUIState.SyncFromPosition(data.AnchorPoint);
        }
        
        #endregion
    }
}
