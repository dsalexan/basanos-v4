using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Configuration for editing Point Traction Forces in the kinematics tools window.
    /// </summary>
    public class PointForceEditorConfig : IForceEditorConfig<PointTractionForce> {
        #region IForceEditorConfig Implementation
        
        public string ForceTypeName => "Point Forces";
        public string AddButtonLabel => "+ Add Force";
        public string EmptyListHelpText => "No forces defined. Add a force to configure plate motion.";
        public Color[] DefaultColors => PointTractionForce.DefaultColors;
        
        public List<PointTractionForce> GetOrCreateForceList(Feature feature) {
            feature.PointForces ??= new List<PointTractionForce>();
            return feature.PointForces;
        }
        
        public PointTractionForce CreateDefault(int colorIndex) {
            Color autoColor = DefaultColors[colorIndex % DefaultColors.Length];
            return new PointTractionForce(Double3.forward, 1.0, autoColor, true);
        }
        
        public PointTractionForce WithVisibility(PointTractionForce force, bool visible) {
            return new PointTractionForce(force.AnchorPoint, force.Velocity, force.Color, visible, force.VelocityInputUnit);
        }
        
        public PointTractionForce WithColor(PointTractionForce force, Color color) {
            return new PointTractionForce(force.AnchorPoint, force.Velocity, color, force.IsPreviewVisible, force.VelocityInputUnit);
        }
        
        public bool GetVisibility(PointTractionForce force) => force.IsPreviewVisible;
        public Color GetColor(PointTractionForce force) => force.Color;
        
        public string GetEntryDisplayText(PointTractionForce force, int index) {
            var (lat, lon) = Sphere.ToGeographic(force.AnchorPoint);
            string anchorInfo = $"({lat:F1}°, {lon:F1}°)";
            string velocityInfo = $"v: {force.Velocity:F2}°/My";
            return $"[{index}] {anchorInfo} | {velocityInfo}";
        }
        
        #endregion
        
        #region Point Force Specific
        
        /// <summary>
        /// Creates a new force with updated anchor point, preserving other properties.
        /// </summary>
        public PointTractionForce WithAnchorPoint(PointTractionForce force, Double3 anchor) {
            return new PointTractionForce(anchor.normalized, force.Velocity, force.Color, force.IsPreviewVisible, force.VelocityInputUnit);
        }
        
        /// <summary>
        /// Creates a new force with updated velocity, preserving other properties.
        /// </summary>
        public PointTractionForce WithVelocity(PointTractionForce force, double velocity) {
            return new PointTractionForce(force.AnchorPoint, velocity, force.Color, force.IsPreviewVisible, force.VelocityInputUnit);
        }
        
        #endregion
    }
}
