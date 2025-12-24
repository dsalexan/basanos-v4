using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Configuration for editing Rotational Axis Forces (Euler pole rotations) in the kinematics tools window.
    /// </summary>
    public class RotationalForceEditorConfig : IForceEditorConfig<RotationalAxisVelocityDriver> {
        #region IForceEditorConfig Implementation
        
        public string ForceTypeName => "Rotational Forces";
        public string AddButtonLabel => "+ Add Rotational Force";
        public string EmptyListHelpText => "No rotational forces defined. Add a rotational force to configure Euler pole rotation.";
        public Color[] DefaultColors => RotationalAxisVelocityDriver.DefaultColors;
        
        public List<BaseKinematicDriver> GetOrCreateForceList(Feature feature) {
            if (!feature.Forces.ContainsKey(KinematicDriverType.RotationalAxisVelocity)) feature.Forces[KinematicDriverType.RotationalAxisVelocity] = new List<BaseKinematicDriver>();
            return feature.Forces[KinematicDriverType.RotationalAxisVelocity];
        }
        
        public RotationalAxisVelocityDriver CreateDefault(int colorIndex) {
            Color autoColor = DefaultColors[colorIndex % DefaultColors.Length];
            // Default: north pole axis
            return new RotationalAxisVelocityDriver(Double3.up, Rotation.DegPerMyToCmPerY, autoColor, true);
        }
        
        public RotationalAxisVelocityDriver WithVisibility(RotationalAxisVelocityDriver velocityDriver, bool visible) {
            return new RotationalAxisVelocityDriver(velocityDriver.Axis, velocityDriver.Velocity, velocityDriver.Color, visible);
        }
        
        public RotationalAxisVelocityDriver WithColor(RotationalAxisVelocityDriver velocityDriver, Color color) {
            return new RotationalAxisVelocityDriver(velocityDriver.Axis, velocityDriver.Velocity, color, velocityDriver.IsPreviewVisible);
        }
        
        public bool GetVisibility(RotationalAxisVelocityDriver velocityDriver) => velocityDriver.IsPreviewVisible;
        public Color GetColor(RotationalAxisVelocityDriver velocityDriver) => velocityDriver.Color;
        
        public string GetEntryDisplayText(RotationalAxisVelocityDriver velocityDriver, int index) {
            var (lat, lon) = Sphere.ToGeographic(velocityDriver.Axis);
            string axisInfo = $"({lat:F1}°, {lon:F1}°)";
            double degPerMy = velocityDriver.Velocity * Rotation.CmPerYToRadPerMy * Double3.Rad2Deg;
            string velocityInfo = $"ω: {degPerMy:F2}°/My ({velocityDriver.Velocity:F2} cm/y)";
            return $"[{index}] {axisInfo} | {velocityInfo}";
        }
        
        #endregion
        
        #region Rotational Force Specific
        
        /// <summary>
        /// Creates a new force with updated axis, preserving other properties.
        /// </summary>
        public RotationalAxisVelocityDriver WithAxis(RotationalAxisVelocityDriver velocityDriver, Double3 axis) {
            return new RotationalAxisVelocityDriver(axis.normalized, velocityDriver.Velocity, velocityDriver.Color, velocityDriver.IsPreviewVisible);
        }
        
        /// <summary>
        /// Creates a new force with updated velocity, preserving other properties.
        /// </summary>
        public RotationalAxisVelocityDriver WithVelocity(RotationalAxisVelocityDriver velocityDriver, double velocity) {
            return new RotationalAxisVelocityDriver(velocityDriver.Axis, velocity, velocityDriver.Color, velocityDriver.IsPreviewVisible);
        }
        
        #endregion
    }
}
