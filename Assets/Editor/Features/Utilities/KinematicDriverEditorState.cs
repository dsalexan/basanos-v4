using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Editor.Features {
    
    #region Driver Editor State Classes
    
    /// <summary>
    /// Holds mutable state for a driver list editor (selection and scroll position).
    /// </summary>
    public class DriverEditorState {
        public int SelectedIndex;
        public Vector2 ScrollPosition;
        
        public void ClampIndex(int count) {
            if (count == 0) {
                SelectedIndex = 0;
                return;
            }
            if (SelectedIndex >= count) SelectedIndex = count - 1;
            if (SelectedIndex < 0) SelectedIndex = 0;
        }
    }
    
    /// <summary>
    /// Holds UI state for a shared driver editor (input mode and caches).
    /// </summary>
    public class DriverEditorUIState {
        public Rotation.AngularVelocityUnit VelocityUnit = Rotation.AngularVelocityUnit.CentimetresPerYear;
        public bool UseGeographicInput;
        public double CachedLatitude;
        public double CachedLongitude;

        /// <summary>
        /// Syncs the cached geographic coordinates from a position.
        /// </summary>
        public void SyncFromPosition(Double3 position) {
            var (lat, lon) = Sphere.ToGeographic(position);
            CachedLatitude = lat;
            CachedLongitude = lon;
        }
    }
    
    #endregion
    
    #region Kinematic Driver Editor State Classes
    
    /// <summary>
    /// Base state class for kinematic driver editors.
    /// Extensible for different driver types to add their own state and callbacks.
    /// </summary>
    public class KinematicDriverEditorState {
        public DriverEditorUIState UIState = new();
        public bool IsEditModeActive { get; set; }
        
        /// <summary>
        /// Called when entering edit mode for this driver.
        /// </summary>
        public virtual void OnEnterEditMode(InteractionController controller) {
            IsEditModeActive = true;
        }
        
        /// <summary>
        /// Called when exiting edit mode for this driver.
        /// </summary>
        public virtual void OnExitEditMode(InteractionController controller) {
            IsEditModeActive = false;
        }
        
        /// <summary>
        /// Called when a polygon point is captured (if in PolygonPointCapture mode).
        /// </summary>
        public virtual void OnPolygonPointCaptured(Double3 point) { }
    }
    
    /// <summary>
    /// Editor state for SubductionZone driver editing.
    /// </summary>
    public class SubductionZoneEditorState : KinematicDriverEditorState {
        public int SelectedPointIndex = -1;
        public bool IsCapturingPoints { get; set; }
        public Vector2 TrenchListScrollPos;
        
        /// <summary>
        /// The trench points being edited.
        /// </summary>
        public List<Double3> TrenchPoints { get; set; }
        
        public override void OnEnterEditMode(InteractionController controller) {
            base.OnEnterEditMode(controller);
            // Could enter capture mode automatically if target polygons are set
        }
        
        public override void OnExitEditMode(InteractionController controller) {
            base.OnExitEditMode(controller);
            IsCapturingPoints = false;
            controller?.ExitCaptureMode();
        }
        
        public override void OnPolygonPointCaptured(Double3 point) {
            TrenchPoints?.Add(point.normalized);
        }
    }
    
    #endregion
}

