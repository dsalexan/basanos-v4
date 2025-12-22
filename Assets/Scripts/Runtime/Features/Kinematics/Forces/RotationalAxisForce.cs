using System;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Forces {
    #region RotationalAxisForce
    
    /// <summary>
    /// Represents an Euler pole rotation force defined by an axis and angular velocity.
    /// The feature rotates around the specified axis (Euler pole) at a constant angular velocity.
    /// Used for modeling plate rotation around a fixed pole.
    /// </summary>
    [Serializable]
    public class RotationalAxisForce : BaseForce {
        #region Fields
        
        /// <summary>
        /// The rotation axis (Euler pole) on the sphere surface (normalized).
        /// The feature rotates around this axis according to the right-hand rule.
        /// </summary>
        public Double3 Axis;
        
        #endregion
        
        #region Static
        
        /// <summary>
        /// Default colors palette for auto-assignment when creating new rotational forces.
        /// Uses cooler colors to distinguish from point and trench forces.
        /// </summary>
        public static readonly Color[] DefaultColors = new[] {
            new Color(0.2f, 0.6f, 1f, 1f),   // Blue
            new Color(0.4f, 0.8f, 0.8f, 1f), // Teal
            new Color(0.6f, 0.6f, 0.9f, 1f), // Lavender
            new Color(0.3f, 0.7f, 0.5f, 1f), // Sea green
            new Color(0.5f, 0.5f, 0.8f, 1f), // Periwinkle
        };
        
        #endregion
        
        #region Constructors
        
        /// <summary>
        /// Creates a new rotational axis force with the specified axis and default velocity.
        /// </summary>
        /// <param name="axis">The rotation axis / Euler pole (will be normalized).</param>
        public RotationalAxisForce(Double3 axis) 
            : this(axis, 1.0, null, true) { }
        
        /// <summary>
        /// Creates a new rotational axis force with default axis (up) and specified velocity.
        /// </summary>
        /// <param name="velocity">Angular velocity in degrees per million years.</param>
        public RotationalAxisForce(double velocity) 
            : this(Double3.up, velocity, null, true) { }
        
        /// <summary>
        /// Creates a new rotational axis force with specified axis and velocity.
        /// </summary>
        /// <param name="axis">The rotation axis / Euler pole (will be normalized).</param>
        /// <param name="velocity">Angular velocity in degrees per million years.</param>
        public RotationalAxisForce(Double3 axis, double velocity) 
            : this(axis, velocity, null, true) { }
        
        /// <summary>
        /// Creates a new rotational axis force with all parameters specified.
        /// </summary>
        /// <param name="axis">The rotation axis / Euler pole (will be normalized).</param>
        /// <param name="velocity">Angular velocity in degrees per million years.</param>
        /// <param name="color">Visualization color, or null to use default.</param>
        /// <param name="isPreviewVisible">Whether the preview visualization is visible.</param>
        /// <param name="velocityInputUnit">The unit for velocity input (defaults to deg/My).</param>
        public RotationalAxisForce(Double3 axis, double velocity, Color? color, bool isPreviewVisible = true, VelocityUnit velocityInputUnit = VelocityUnit.DegreesPerMy)
            : base(velocity, color ?? DefaultColors[0], isPreviewVisible, velocityInputUnit) {
            Axis = axis.normalized;
        }
        
        #endregion
        
        #region BaseForce Implementation
        
        /// <summary>
        /// Gets the rotation axis for this force.
        /// The axis is fixed (Euler pole) and does not vary by cell position.
        /// </summary>
        /// <param name="cellPosition">The cell position (ignored for this force type - axis is uniform).</param>
        /// <returns>The rotation axis (normalized).</returns>
        public override Double3 GetRotationAxis(Double3 cellPosition) {
            return Axis;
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
