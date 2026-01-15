using Basanos.Editor.Features.Utilities;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing rotational axis driver (Euler pole) editing UI.
    /// Uses the generic driver editor infrastructure with rotational-specific customizations.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Rotational Driver State
        
        private readonly RotationalDriverEditorConfig _rotationalDriverConfig = new();
        private readonly DriverEditorState _rotationalDriverState = new();
        
        // Note: Uses shared _kinematicsUIState from main KinematicsToolsWindow.cs
        
        #endregion
        
        #region Rotational Drivers List
        
        /// <summary>
        /// Draws the list of rotational drivers for the selected feature.
        /// </summary>
        void DrawRotationalDriversList() {
            var selectedDriver = DrawDriverList(
                _rotationalDriverConfig,
                _rotationalDriverState,
                onSelectionChanged: SyncGeographicFromAxis,
                onDriverAdded: SyncGeographicFromAxis,
                onListModified: UpdatePreview
            );
        }
        
        /// <summary>
        /// Gets the currently selected rotational driver's DriverData, or null if none.
        /// </summary>
        RotationalAxisDriverData GetSelectedRotationalDriverData() {
            var driverList = _rotationalDriverConfig.GetOrCreateDriverList(_selectedFeature, FeatureType.RotationalAxisDriver);
            if (_rotationalDriverState.SelectedIndex < 0 || _rotationalDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_rotationalDriverState.SelectedIndex].DriverData as RotationalAxisDriverData;
        }
        
        /// <summary>
        /// Gets the currently selected rotational driver Feature, or null if none.
        /// </summary>
        Feature GetSelectedRotationalDriverFeature() {
            var driverList = _rotationalDriverConfig.GetOrCreateDriverList(_selectedFeature, FeatureType.RotationalAxisDriver);
            if (_rotationalDriverState.SelectedIndex < 0 || _rotationalDriverState.SelectedIndex >= driverList.Count) return null;
            return driverList[_rotationalDriverState.SelectedIndex];
        }
        
        #endregion
        
        #region Rotational Axis Input
        
        /// <summary>
        /// Draws the rotational axis (Euler pole) input section.
        /// </summary>
        void DrawRotationalAxisInput() {
            var rotational = GetSelectedRotationalDriverData();
            if (rotational == null) return;
            
            Double3 axis = rotational.Axis;
            if (DrawPositionInput("Euler Pole (Rotation Axis)", ref axis, ref _kinematicsUIState.UseGeographicInput, ref _kinematicsUIState.CachedLatitude, ref _kinematicsUIState.CachedLongitude)) {
                rotational.Axis = axis.normalized;
                FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }
        
        #endregion
        
        #region Rotational Velocity Input
        
        /// <summary>
        /// Draws the rotational velocity (angular velocity) input.
        /// </summary>
        void DrawRotationalVelocityInput() {
            var rotational = GetSelectedRotationalDriverData();
            if (rotational == null) return;
            
            if (DrawVelocityInputWithUnits(
                "Angular Velocity",
                rotational,
                "(Positive = counterclockwise around axis, Negative = clockwise)")) {
                FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }
        
        #endregion
        
        #region Rotational Propagation Direction
        
        /// <summary>
        /// Draws the propagation direction controls for the rotational driver.
        /// </summary>
        void DrawRotationalPropagationDirection() {
            var rotational = GetSelectedRotationalDriverData();
            if (rotational == null) return;
            
            if (DrawPropagationDirection(rotational)) {
                FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
            }
        }
        
        #endregion
        
        #region Rotational Axis Presets
        
        /// <summary>
        /// Draws preset buttons for common Euler pole configurations.
        /// </summary>
        void DrawRotationalAxisPresetButtons() {
            var rotational = GetSelectedRotationalDriverData();
            if (rotational == null) return;
            
            DrawPositionPresets("Axis Presets", axis => {
                rotational.Axis = axis.normalized;
                SyncGeographicFromAxis();
                FeaturesManager.Instance.NotifyFeatureModified(_selectedFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            });
        }
        
        /// <summary>
        /// Syncs the geographic latitude/longitude cache from the current axis.
        /// </summary>
        void SyncGeographicFromAxis() {
            var data = GetSelectedRotationalDriverData();
            if (data == null) return;
            _kinematicsUIState.SyncFromPosition(data.Axis);
        }
        
        #endregion
    }
}
