using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Configuration for editing Trench Traction Forces in the kinematics tools window.
    /// </summary>
    public class TrenchForceEditorConfig : IForceEditorConfig<TrenchTractionForce> {
        #region IForceEditorConfig Implementation
        
        public string ForceTypeName => "Trench Forces";
        public string AddButtonLabel => "+ Add Trench Force";
        public string EmptyListHelpText => "No trench forces defined. Add a trench force to configure subduction-style plate motion.";
        public Color[] DefaultColors => TrenchTractionForce.DefaultColors;
        
        public List<TrenchTractionForce> GetOrCreateForceList(Feature feature) {
            feature.TrenchForces ??= new List<TrenchTractionForce>();
            return feature.TrenchForces;
        }
        
        public TrenchTractionForce CreateDefault(int colorIndex) {
            Color autoColor = DefaultColors[colorIndex % DefaultColors.Length];
            // Default: small arc near equator
            return new TrenchTractionForce(
                Double3.forward, 
                new Double3(0.5, 0, 0.866).normalized,  // ~30° offset
                1.0, 
                autoColor, 
                true);
        }
        
        public TrenchTractionForce WithVisibility(TrenchTractionForce force, bool visible) {
            return new TrenchTractionForce(force.StartPoint, force.EndPoint, force.Velocity, force.Color, visible, force.VelocityInputUnit);
        }
        
        public TrenchTractionForce WithColor(TrenchTractionForce force, Color color) {
            return new TrenchTractionForce(force.StartPoint, force.EndPoint, force.Velocity, color, force.IsPreviewVisible, force.VelocityInputUnit);
        }
        
        public bool GetVisibility(TrenchTractionForce force) => force.IsPreviewVisible;
        public Color GetColor(TrenchTractionForce force) => force.Color;
        
        public string GetEntryDisplayText(TrenchTractionForce force, int index) {
            double arcLengthDeg = force.ArcLengthRadians * Double3.Rad2Deg;
            string arcInfo = $"Arc: {arcLengthDeg:F1}°";
            string velocityInfo = $"v: {force.Velocity:F2}°/My";
            return $"[{index}] {arcInfo} | {velocityInfo}";
        }
        
        #endregion
        
        #region Trench Force Specific
        
        /// <summary>
        /// Creates a new force with updated start point, preserving other properties.
        /// </summary>
        public TrenchTractionForce WithStartPoint(TrenchTractionForce force, Double3 start) {
            return new TrenchTractionForce(start.normalized, force.EndPoint, force.Velocity, force.Color, force.IsPreviewVisible, force.VelocityInputUnit);
        }
        
        /// <summary>
        /// Creates a new force with updated end point, preserving other properties.
        /// </summary>
        public TrenchTractionForce WithEndPoint(TrenchTractionForce force, Double3 end) {
            return new TrenchTractionForce(force.StartPoint, end.normalized, force.Velocity, force.Color, force.IsPreviewVisible, force.VelocityInputUnit);
        }
        
        /// <summary>
        /// Creates a new force with updated velocity, preserving other properties.
        /// </summary>
        public TrenchTractionForce WithVelocity(TrenchTractionForce force, double velocity) {
            return new TrenchTractionForce(force.StartPoint, force.EndPoint, velocity, force.Color, force.IsPreviewVisible, force.VelocityInputUnit);
        }
        
        #endregion
    }
}
