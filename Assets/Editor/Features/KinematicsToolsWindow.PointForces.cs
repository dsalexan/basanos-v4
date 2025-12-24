using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing point force editing UI.
    /// Uses the generic force editor infrastructure with point-specific customizations.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Point Force State
        
        private readonly PointForceEditorConfig _pointForceConfig = new();
        private readonly ForceEditorState _pointForceState = new();
        
        #endregion
        
        #region Point Forces List
        
        /// <summary>
        /// Draws the list of point forces for the selected feature.
        /// </summary>
        void DrawForcesList() {
            var selectedForce = DrawForceList(
                _pointForceConfig,
                _pointForceState,
                onSelectionChanged: SyncGeographicFromAnchor,
                onForceAdded: SyncGeographicFromAnchor,
                onListModified: UpdatePreview
            );
        }
        
        /// <summary>
        /// Gets the currently selected point force, or null if none.
        /// </summary>
        PointVelocityDriver GetSelectedPointForce() {
            if (_selectedFeature == null || !_selectedFeature.HasForce(KinematicDriverType.PointVelocity)) return null;
            var list = _pointForceConfig.GetOrCreateForceList(_selectedFeature);
            if (_pointForceState.SelectedIndex < 0 || _pointForceState.SelectedIndex >= list.Count) return null;
            return list[_pointForceState.SelectedIndex] as PointVelocityDriver;
        }
        
        /// <summary>
        /// Sets the currently selected point force.
        /// </summary>
        void SetSelectedPointForce(PointVelocityDriver kinematicDriver) {
            if (_selectedFeature == null || !_selectedFeature.HasForce(KinematicDriverType.PointVelocity)) return;
            var list = _pointForceConfig.GetOrCreateForceList(_selectedFeature);
            if (_pointForceState.SelectedIndex < 0 || _pointForceState.SelectedIndex >= list.Count) return;
            list[_pointForceState.SelectedIndex] = kinematicDriver;
        }
        
        #endregion
        
        #region Anchor Point Input
        
        /// <summary>
        /// Draws the anchor point input controls.
        /// </summary>
        void DrawAnchorPointInput() {
            var currentForce = GetSelectedPointForce();
            if (currentForce == null) return;
            
            Double3 anchor = currentForce.AnchorPoint;
            if (DrawPositionInput("Anchor Point", ref anchor, ref _useGeographicInput, ref _anchorLatitude, ref _anchorLongitude)) {
                SetSelectedPointForce(_pointForceConfig.WithAnchorPoint(currentForce, anchor));
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }
        
        #endregion
        
        #region Velocity Input
        
        /// <summary>
        /// Draws the velocity input field.
        /// </summary>
        void DrawVelocityInput() {
            var currentForce = GetSelectedPointForce();
            if (currentForce == null) return;
            
            if (DrawVelocityInputWithUnits(
                "Velocity", 
                currentForce,
                "(Positive = toward anchor, Negative = away)")) {
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            }
        }
        
        #endregion
        
        #region Anchor Presets
        
        /// <summary>
        /// Draws preset buttons for common anchor configurations.
        /// </summary>
        void DrawAnchorPresetButtons() {
            var currentForce = GetSelectedPointForce();
            if (currentForce == null) return;
            
            DrawPositionPresets("Anchor Presets", anchor => {
                SetSelectedPointForce(_pointForceConfig.WithAnchorPoint(currentForce, anchor));
                SyncGeographicFromAnchor();
                EditorUtility.SetDirty(FeaturesManager.Instance);
                UpdatePreview();
            });
        }
        
        /// <summary>
        /// Syncs the geographic latitude/longitude cache from the current anchor.
        /// </summary>
        void SyncGeographicFromAnchor() {
            var force = GetSelectedPointForce();
            if (force == null) return;
            SyncGeographicCache(force.AnchorPoint, ref _anchorLatitude, ref _anchorLongitude);
        }
        
        #endregion
    }
}
