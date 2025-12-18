using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Configuration for editing Rotational Axis Forces (Euler pole rotations) in the kinematics tools window.
    /// </summary>
    public class RotationalForceEditorConfig : IForceEditorConfig<RotationalAxisForce> {
        #region IForceEditorConfig Implementation
        
        public string ForceTypeName => "Rotational Forces";
        public string AddButtonLabel => "+ Add Rotational Force";
        public string EmptyListHelpText => "No rotational forces defined. Add a rotational force to configure Euler pole rotation.";
        public Color[] DefaultColors => RotationalAxisForce.DefaultColors;
        
        public List<RotationalAxisForce> GetOrCreateForceList(Feature feature) {
            feature.RotationalForces ??= new List<RotationalAxisForce>();
            return feature.RotationalForces;
        }
        
        public RotationalAxisForce CreateDefault(int colorIndex) {
            Color autoColor = DefaultColors[colorIndex % DefaultColors.Length];
            // Default: north pole axis
            return new RotationalAxisForce(Double3.up, 1.0, autoColor, true);
        }
        
        public RotationalAxisForce WithVisibility(RotationalAxisForce force, bool visible) {
            return new RotationalAxisForce(force.Axis, force.Velocity, force.Color, visible);
        }
        
        public RotationalAxisForce WithColor(RotationalAxisForce force, Color color) {
            return new RotationalAxisForce(force.Axis, force.Velocity, color, force.IsPreviewVisible);
        }
        
        public bool GetVisibility(RotationalAxisForce force) => force.IsPreviewVisible;
        public Color GetColor(RotationalAxisForce force) => force.Color;
        
        public string GetEntryDisplayText(RotationalAxisForce force, int index) {
            var (lat, lon) = Sphere.ToGeographic(force.Axis);
            string axisInfo = $"({lat:F1}°, {lon:F1}°)";
            string velocityInfo = $"ω: {force.Velocity:F2}°/My";
            return $"[{index}] {axisInfo} | {velocityInfo}";
        }
        
        #endregion
        
        #region Rotational Force Specific
        
        /// <summary>
        /// Creates a new force with updated axis, preserving other properties.
        /// </summary>
        public RotationalAxisForce WithAxis(RotationalAxisForce force, Double3 axis) {
            return new RotationalAxisForce(axis.normalized, force.Velocity, force.Color, force.IsPreviewVisible);
        }
        
        /// <summary>
        /// Creates a new force with updated velocity, preserving other properties.
        /// </summary>
        public RotationalAxisForce WithVelocity(RotationalAxisForce force, double velocity) {
            return new RotationalAxisForce(force.Axis, velocity, force.Color, force.IsPreviewVisible);
        }
        
        #endregion
    }
}
