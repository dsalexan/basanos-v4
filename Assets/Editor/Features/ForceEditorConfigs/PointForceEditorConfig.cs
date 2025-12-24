using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Configuration for editing Point Traction Forces in the kinematics tools window.
    /// </summary>
    public class PointForceEditorConfig : IForceEditorConfig<PointVelocityDriver> {
        #region IForceEditorConfig Implementation
        
        public string ForceTypeName => "Point Forces";
        public string AddButtonLabel => "+ Add Force";
        public string EmptyListHelpText => "No forces defined. Add a force to configure plate motion.";
        public Color[] DefaultColors => PointVelocityDriver.DefaultColors;
        
        public List<BaseKinematicDriver> GetOrCreateForceList(Feature feature) {
            if (!feature.Forces.ContainsKey(KinematicDriverType.PointVelocity)) feature.Forces[KinematicDriverType.PointVelocity] = new List<BaseKinematicDriver>();
            return feature.Forces[KinematicDriverType.PointVelocity];
        }
        
        public PointVelocityDriver CreateDefault(int colorIndex) {
            Color autoColor = DefaultColors[colorIndex % DefaultColors.Length];
            return new PointVelocityDriver(Double3.forward, Rotation.DegPerMyToCmPerY, autoColor, true);
        }
        
        public PointVelocityDriver WithVisibility(PointVelocityDriver kinematicDriver, bool visible) {
            return new PointVelocityDriver(kinematicDriver.AnchorPoint, kinematicDriver.Velocity, kinematicDriver.Color, visible);
        }
        
        public PointVelocityDriver WithColor(PointVelocityDriver kinematicDriver, Color color) {
            return new PointVelocityDriver(kinematicDriver.AnchorPoint, kinematicDriver.Velocity, color, kinematicDriver.IsPreviewVisible);
        }
        
        public bool GetVisibility(PointVelocityDriver kinematicDriver) => kinematicDriver.IsPreviewVisible;
        public Color GetColor(PointVelocityDriver kinematicDriver) => kinematicDriver.Color;
        
        public string GetEntryDisplayText(PointVelocityDriver kinematicDriver, int index) {
            var (lat, lon) = Sphere.ToGeographic(kinematicDriver.AnchorPoint);
            string anchorInfo = $"({lat:F1}°, {lon:F1}°)";
            double degPerMy = kinematicDriver.Velocity * Rotation.CmPerYToRadPerMy * Double3.Rad2Deg;
            string velocityInfo = $"v: {degPerMy:F2}°/My ({kinematicDriver.Velocity:F2} cm/y)";
            return $"[{index}] {anchorInfo} | {velocityInfo}";
        }
        
        #endregion
        
        #region Point Force Specific
        
        /// <summary>
        /// Creates a new force with updated anchor point, preserving other properties.
        /// </summary>
        public PointVelocityDriver WithAnchorPoint(PointVelocityDriver kinematicDriver, Double3 anchor) {
            return new PointVelocityDriver(anchor.normalized, kinematicDriver.Velocity, kinematicDriver.Color, kinematicDriver.IsPreviewVisible);
        }
        
        /// <summary>
        /// Creates a new force with updated velocity, preserving other properties.
        /// </summary>
        public PointVelocityDriver WithVelocity(PointVelocityDriver kinematicDriver, double velocity) {
            return new PointVelocityDriver(kinematicDriver.AnchorPoint, velocity, kinematicDriver.Color, kinematicDriver.IsPreviewVisible);
        }
        
        #endregion
    }
}
