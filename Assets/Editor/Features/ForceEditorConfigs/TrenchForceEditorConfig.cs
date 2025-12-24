using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Configuration for editing Trench Traction Forces in the kinematics tools window.
    /// </summary>
    public class TrenchForceEditorConfig : IForceEditorConfig<TrenchVelocityDriver> {
        #region IForceEditorConfig Implementation
        
        public string ForceTypeName => "Trench Forces";
        public string AddButtonLabel => "+ Add Trench Force";
        public string EmptyListHelpText => "No trench forces defined. Add a trench force to configure subduction-style plate motion.";
        public Color[] DefaultColors => TrenchVelocityDriver.DefaultColors;
        
        public List<BaseKinematicDriver> GetOrCreateForceList(Feature feature) {
            if (!feature.Forces.ContainsKey(KinematicDriverType.TrenchVelocity)) feature.Forces[KinematicDriverType.TrenchVelocity] = new List<BaseKinematicDriver>();
            return feature.Forces[KinematicDriverType.TrenchVelocity];
        }
        
        public TrenchVelocityDriver CreateDefault(int colorIndex) {
            Color autoColor = DefaultColors[colorIndex % DefaultColors.Length];
            // Default: small arc near equator
            return new TrenchVelocityDriver(
                Double3.forward, 
                new Double3(0.5, 0, 0.866).normalized,  // ~30° offset
                Rotation.DegPerMyToCmPerY, 
                autoColor, 
                true);
        }
        
        public TrenchVelocityDriver WithVisibility(TrenchVelocityDriver kinematicDriver, bool visible) {
            return new TrenchVelocityDriver(kinematicDriver.StartPoint, kinematicDriver.EndPoint, kinematicDriver.Velocity, kinematicDriver.Color, visible);
        }
        
        public TrenchVelocityDriver WithColor(TrenchVelocityDriver kinematicDriver, Color color) {
            return new TrenchVelocityDriver(kinematicDriver.StartPoint, kinematicDriver.EndPoint, kinematicDriver.Velocity, color, kinematicDriver.IsPreviewVisible);
        }
        
        public bool GetVisibility(TrenchVelocityDriver kinematicDriver) => kinematicDriver.IsPreviewVisible;
        public Color GetColor(TrenchVelocityDriver kinematicDriver) => kinematicDriver.Color;
        
        public string GetEntryDisplayText(TrenchVelocityDriver kinematicDriver, int index) {
            double arcLengthDeg = kinematicDriver.ArcLengthRadians * Double3.Rad2Deg;
            string arcInfo = $"Arc: {arcLengthDeg:F1}°";
            double degPerMy = kinematicDriver.Velocity * Rotation.CmPerYToRadPerMy * Double3.Rad2Deg;
            string velocityInfo = $"v: {degPerMy:F2}°/My ({kinematicDriver.Velocity:F2} cm/y)";
            return $"[{index}] {arcInfo} | {velocityInfo}";
        }
        
        #endregion
        
        #region Trench Force Specific
        
        /// <summary>
        /// Creates a new force with updated start point, preserving other properties.
        /// </summary>
        public TrenchVelocityDriver WithStartPoint(TrenchVelocityDriver kinematicDriver, Double3 start) {
            return new TrenchVelocityDriver(start.normalized, kinematicDriver.EndPoint, kinematicDriver.Velocity, kinematicDriver.Color, kinematicDriver.IsPreviewVisible);
        }
        
        /// <summary>
        /// Creates a new force with updated end point, preserving other properties.
        /// </summary>
        public TrenchVelocityDriver WithEndPoint(TrenchVelocityDriver kinematicDriver, Double3 end) {
            return new TrenchVelocityDriver(kinematicDriver.StartPoint, end.normalized, kinematicDriver.Velocity, kinematicDriver.Color, kinematicDriver.IsPreviewVisible);
        }
        
        /// <summary>
        /// Creates a new force with updated velocity, preserving other properties.
        /// </summary>
        public TrenchVelocityDriver WithVelocity(TrenchVelocityDriver kinematicDriver, double velocity) {
            return new TrenchVelocityDriver(kinematicDriver.StartPoint, kinematicDriver.EndPoint, velocity, kinematicDriver.Color, kinematicDriver.IsPreviewVisible);
        }
        
        #endregion
    }
}
