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
            // Default: small arc near equator with 2 points
            var points = new List<Double3> {
                Double3.forward, 
                new Double3(0.5, 0, 0.866).normalized  // ~30° offset
            };
            return new TrenchVelocityDriver(
                points,
                Rotation.DegPerMyToCmPerY, 
                autoColor, 
                true);
        }
        
        public TrenchVelocityDriver WithVisibility(TrenchVelocityDriver kinematicDriver, bool visible) {
            return new TrenchVelocityDriver(kinematicDriver.Points, kinematicDriver.Velocity, kinematicDriver.Color, visible);
        }
        
        public TrenchVelocityDriver WithColor(TrenchVelocityDriver kinematicDriver, Color color) {
            return new TrenchVelocityDriver(kinematicDriver.Points, kinematicDriver.Velocity, color, kinematicDriver.IsPreviewVisible);
        }
        
        public bool GetVisibility(TrenchVelocityDriver kinematicDriver) => kinematicDriver.IsPreviewVisible;
        public Color GetColor(TrenchVelocityDriver kinematicDriver) => kinematicDriver.Color;
        
        public string GetEntryDisplayText(TrenchVelocityDriver kinematicDriver, int index) {
            int pointCount = kinematicDriver.Points.Count;
            double arcLengthDeg = kinematicDriver.TotalArcLengthRadians * Double3.Rad2Deg;
            string arcInfo = $"{pointCount} pts, {arcLengthDeg:F1}°";
            double degPerMy = kinematicDriver.Velocity * Rotation.CmPerYToRadPerMy * Double3.Rad2Deg;
            string velocityInfo = $"{degPerMy:F2}°/My";
            return $"[{index}] {arcInfo} | {velocityInfo}";
        }
        
        #endregion
        
        #region Polyline Operations
        
        /// <summary>
        /// Creates a new force with updated points list.
        /// </summary>
        public TrenchVelocityDriver WithPoints(TrenchVelocityDriver kinematicDriver, List<Double3> points) {
            return new TrenchVelocityDriver(points, kinematicDriver.Velocity, kinematicDriver.Color, kinematicDriver.IsPreviewVisible);
        }
        
        /// <summary>
        /// Creates a new force with a point inserted at the specified index.
        /// </summary>
        public TrenchVelocityDriver WithInsertedPoint(TrenchVelocityDriver kinematicDriver, int insertIndex, Double3 point) {
            var newPoints = new List<Double3>(kinematicDriver.Points);
            insertIndex = Mathf.Clamp(insertIndex, 0, newPoints.Count);
            newPoints.Insert(insertIndex, point.normalized);
            return new TrenchVelocityDriver(newPoints, kinematicDriver.Velocity, kinematicDriver.Color, kinematicDriver.IsPreviewVisible);
        }
        
        /// <summary>
        /// Creates a new force with the point at the specified index removed.
        /// </summary>
        public TrenchVelocityDriver WithRemovedPoint(TrenchVelocityDriver kinematicDriver, int removeIndex) {
            if (kinematicDriver.Points.Count <= 2) return kinematicDriver; // Cannot remove below 2 points
            if (removeIndex < 0 || removeIndex >= kinematicDriver.Points.Count) return kinematicDriver;
            
            var newPoints = new List<Double3>(kinematicDriver.Points);
            newPoints.RemoveAt(removeIndex);
            return new TrenchVelocityDriver(newPoints, kinematicDriver.Velocity, kinematicDriver.Color, kinematicDriver.IsPreviewVisible);
        }
        
        /// <summary>
        /// Creates a new force with a point updated at the specified index.
        /// </summary>
        public TrenchVelocityDriver WithUpdatedPoint(TrenchVelocityDriver kinematicDriver, int pointIndex, Double3 newPoint) {
            if (pointIndex < 0 || pointIndex >= kinematicDriver.Points.Count) return kinematicDriver;
            
            var newPoints = new List<Double3>(kinematicDriver.Points);
            newPoints[pointIndex] = newPoint.normalized;
            return new TrenchVelocityDriver(newPoints, kinematicDriver.Velocity, kinematicDriver.Color, kinematicDriver.IsPreviewVisible);
        }
        
        /// <summary>
        /// Creates a new force with updated velocity, preserving other properties.
        /// </summary>
        public TrenchVelocityDriver WithVelocity(TrenchVelocityDriver kinematicDriver, double velocity) {
            return new TrenchVelocityDriver(kinematicDriver.Points, velocity, kinematicDriver.Color, kinematicDriver.IsPreviewVisible);
        }
        
        #endregion
    }
}
