using System;
using Basanos.Utilities.Mathematics;
using UnityEngine;
namespace Basanos.Runtime.Features.Kinematics.Drivers {
    #region PointTractionForce
    
    /// <summary>
    /// Represents a point-based traction force defined by an anchor point on the sphere.
    /// The feature experiences force toward or away from this anchor point.
    /// Used for modeling ridge push or hotspot-style forces.
    /// </summary>
    [Serializable]
    public class PointVelocityDriver : BaseKinematicDriver {
        /// <summary>
        /// Anchor point on the sphere surface (normalized).
        /// The feature experiences force toward or away from this point.
        /// </summary>
        public Double3 AnchorPoint;
        
        /// <summary>
        /// Velocity magnitude in centimetres per year (cm/y).
        /// This is the internal representation - always stored in cm/y regardless of input unit.
        /// Positive values indicate motion toward the force target, negative values indicate motion away.
        /// </summary>
        public double Velocity;
        
        /// <summary>
        /// Default colors palette for auto-assignment when creating new forces.
        /// </summary>
        public static readonly Color[] DefaultColors = new[] {
            new Color(0f, 0.8f, 1f, 1f),    // Cyan
            new Color(1f, 0.4f, 0.4f, 1f),  // Red
            new Color(0.4f, 1f, 0.4f, 1f),  // Green
            new Color(0.8f, 0.4f, 1f, 1f),  // Purple
            new Color(1f, 0.85f, 0f, 1f),   // Gold (first force)
        };
        
        /// <summary>
        /// Creates a new point traction force with all parameters specified.
        /// </summary>
        /// <param name="anchorPoint">The anchor point on the sphere (will be normalized).</param>
        /// <param name="velocity">Velocity in centimetres per year.</param>
        /// <param name="color">Visualization color, or null to use default.</param>
        /// <param name="isPreviewVisible">Whether the preview visualization is visible.</param>
        public PointVelocityDriver(Double3 anchorPoint, double velocity, Color? color, bool isPreviewVisible = true)
            : base(color ?? DefaultColors[0], isPreviewVisible) {
            Velocity = velocity;
            AnchorPoint = anchorPoint.normalized;
        }
        
        /// <summary>
        /// Calculates the rotation axis for this force at a given cell position.
        /// The axis is perpendicular to the great circle connecting the cell to the anchor.
        /// While this technically varies per cell, for a coherent feature the effect is uniform.
        /// </summary>
        /// <param name="cellPosition">The position of the cell on the sphere (normalized).</param>
        /// <returns>The rotation axis (normalized).</returns>
        public Double3 GetRotationAxis(Double3 cellPosition) {
            Double3 axis = Double3.Cross(cellPosition, AnchorPoint);
            
            if (axis.sqrMagnitude < Double3.kEpsilon) {
                // Cell and anchor are nearly aligned - use an arbitrary perpendicular axis
                axis = System.Math.Abs(cellPosition.x) < 0.9 
                    ? Double3.Cross(cellPosition, Double3.right)
                    : Double3.Cross(cellPosition, Double3.up);
            }
            
            return axis.normalized;
        }
    }
    
    #endregion
}
