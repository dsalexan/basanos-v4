using System;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Forces {
    #region PointTractionForce
    
    /// <summary>
    /// Represents a point-based traction force defined by an anchor point on the sphere.
    /// The feature experiences force toward or away from this anchor point.
    /// Used for modeling ridge push or hotspot-style forces.
    /// </summary>
    [Serializable]
    public class PointTractionForce : BaseForce {
        #region Fields
        
        /// <summary>
        /// Anchor point on the sphere surface (normalized).
        /// The feature experiences force toward or away from this point.
        /// </summary>
        public Double3 AnchorPoint;
        
        #endregion
        
        #region Static
        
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
        
        #endregion
        
        #region Constructors
        
        /// <summary>
        /// Creates a new point traction force with the specified anchor point and default velocity.
        /// </summary>
        /// <param name="anchorPoint">The anchor point on the sphere (will be normalized).</param>
        public PointTractionForce(Double3 anchorPoint) 
            : this(anchorPoint, 1.0, null, true) { }
        
        /// <summary>
        /// Creates a new point traction force with default anchor (forward) and specified velocity.
        /// </summary>
        /// <param name="velocity">Velocity in degrees per million years.</param>
        public PointTractionForce(double velocity) 
            : this(Double3.forward, velocity, null, true) { }
        
        /// <summary>
        /// Creates a new point traction force with specified anchor and velocity.
        /// </summary>
        /// <param name="anchorPoint">The anchor point on the sphere (will be normalized).</param>
        /// <param name="velocity">Velocity in degrees per million years.</param>
        public PointTractionForce(Double3 anchorPoint, double velocity) 
            : this(anchorPoint, velocity, null, true) { }
        
        /// <summary>
        /// Creates a new point traction force with all parameters specified.
        /// </summary>
        /// <param name="anchorPoint">The anchor point on the sphere (will be normalized).</param>
        /// <param name="velocity">Velocity in degrees per million years.</param>
        /// <param name="color">Visualization color, or null to use default.</param>
        /// <param name="isPreviewVisible">Whether the preview visualization is visible.</param>
        /// <param name="velocityInputUnit">The unit for velocity input (defaults to deg/My).</param>
        public PointTractionForce(Double3 anchorPoint, double velocity, Color? color, bool isPreviewVisible = true, VelocityUnit velocityInputUnit = VelocityUnit.DegreesPerMy)
            : base(velocity, color ?? DefaultColors[0], isPreviewVisible, velocityInputUnit) {
            AnchorPoint = anchorPoint.normalized;
        }
        
        #endregion
        
        #region BaseForce Implementation
        
        /// <summary>
        /// Calculates the rotation axis for this force at a given cell position.
        /// The axis is perpendicular to the great circle connecting the cell to the anchor.
        /// While this technically varies per cell, for a coherent feature the effect is uniform.
        /// </summary>
        /// <param name="cellPosition">The position of the cell on the sphere (normalized).</param>
        /// <returns>The rotation axis (normalized).</returns>
        public override Double3 GetRotationAxis(Double3 cellPosition) {
            Double3 axis = Double3.Cross(cellPosition, AnchorPoint);
            if (axis.sqrMagnitude < Double3.kEpsilon) {
                // Cell and anchor are nearly aligned - use an arbitrary perpendicular axis
                axis = System.Math.Abs(cellPosition.x) < 0.9 
                    ? Double3.Cross(cellPosition, Double3.right)
                    : Double3.Cross(cellPosition, Double3.up);
            }
            return axis.normalized;
        }
        
        /// <summary>
        /// Gets the angular velocity for rotation calculations.
        /// The velocity is uniform and does not vary by cell position.
        /// </summary>
        /// <param name="cellPosition">The cell position (ignored for this force type - velocity is uniform).</param>
        /// <returns>The angular velocity in degrees per million years.</returns>
        public override double GetAngularVelocity(Double3 cellPosition) {
            return Velocity;
        }
        
        #endregion
    }
    
    #endregion
}
