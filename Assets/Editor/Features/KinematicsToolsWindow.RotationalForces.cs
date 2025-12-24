using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing rotational axis force (Euler pole) editing UI.
    /// Uses the generic force editor infrastructure with rotational-specific customizations.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Rotational Force State
        
        private readonly RotationalForceEditorConfig _rotationalForceConfig = new();
        private readonly ForceEditorState _rotationalForceState = new();
        
        // Cached geographic values for axis input
        private double _axisLatitude = 90.0;
        private double _axisLongitude = 0.0;
        
        #endregion
        
        #region Rotational Forces List
        
        /// <summary>
        /// Draws the list of rotational forces for the selected feature.
        /// </summary>
        void DrawRotationalForcesList() {
            var selectedForce = DrawForceList(
                _rotationalForceConfig,
                _rotationalForceState,
                onSelectionChanged: SyncGeographicFromAxis,
                onForceAdded: SyncGeographicFromAxis,
                onListModified: UpdatePreview
            );
        }
        
        /// <summary>
        /// Gets the currently selected rotational force, or null if none.
        /// </summary>
        RotationalAxisVelocityDriver GetSelectedRotationalForce() {
            if (_selectedFeature == null || !_selectedFeature.HasForce(KinematicDriverType.RotationalAxisVelocity)) return null;
            var list = _rotationalForceConfig.GetOrCreateForceList(_selectedFeature);
            if (_rotationalForceState.SelectedIndex < 0 || _rotationalForceState.SelectedIndex >= list.Count) return null;
            return list[_rotationalForceState.SelectedIndex] as RotationalAxisVelocityDriver;
        }
        
        /// <summary>
        /// Sets the currently selected rotational force.
        /// </summary>
        void SetSelectedRotationalForce(RotationalAxisVelocityDriver velocityDriver) {
            if (_selectedFeature == null || !_selectedFeature.HasForce(KinematicDriverType.RotationalAxisVelocity)) return;
            var list = _rotationalForceConfig.GetOrCreateForceList(_selectedFeature);
            if (_rotationalForceState.SelectedIndex < 0 || _rotationalForceState.SelectedIndex >= list.Count) return;
            list[_rotationalForceState.SelectedIndex] = velocityDriver;
        }
        
        #endregion
        
        #region Rotational Axis Input
        
        /// <summary>
        /// Draws the rotational axis (Euler pole) input section.
        /// </summary>
        void DrawRotationalAxisInput() {
            var rotational = GetSelectedRotationalForce();
            if (rotational == null) return;
            
            Double3 axis = rotational.Axis;
            if (DrawPositionInput("Euler Pole (Rotation Axis)", ref axis, ref _useGeographicInput, ref _axisLatitude, ref _axisLongitude)) {
                SetSelectedRotationalForce(_rotationalForceConfig.WithAxis(rotational, axis));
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
            var rotational = GetSelectedRotationalForce();
            if (rotational == null) return;
            
            if (DrawVelocityInputWithUnits(
                "Angular Velocity",
                rotational,
                "(Positive = counterclockwise around axis, Negative = clockwise)")) {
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
            var rotational = GetSelectedRotationalForce();
            if (rotational == null) return;
            
            DrawPositionPresets("Axis Presets", axis => {
                SetSelectedRotationalForce(_rotationalForceConfig.WithAxis(rotational, axis));
                SyncGeographicFromAxis();
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            });
        }
        
        /// <summary>
        /// Syncs the geographic latitude/longitude cache from the current axis.
        /// </summary>
        void SyncGeographicFromAxis() {
            var force = GetSelectedRotationalForce();
            if (force == null) return;
            SyncGeographicCache(force.Axis, ref _axisLatitude, ref _axisLongitude);
        }
        
        #endregion
    }
}
