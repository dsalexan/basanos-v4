using System;
using Basanos.Utilities.Mathematics;
using UnityEngine;
namespace Basanos.Runtime.Features.Kinematics.Drivers {
    /// <summary>
    /// Represents an Euler pole rotation force defined by an axis and angular velocity.
    /// The feature rotates around the specified axis (Euler pole) at a constant angular velocity.
    /// Used for modeling plate rotation around a fixed pole.
    /// </summary>
    [Serializable]
    public class RotationalAxisVelocityDriver : BaseKinematicDriver {
        /// <summary>
        /// The rotation axis (Euler pole) on the sphere surface (normalized).
        /// The feature rotates around this axis according to the right-hand rule.
        /// </summary>
        public Double3 Axis;
        
        /// <summary>
        /// Velocity magnitude in centimetres per year (cm/y).
        /// This is the internal representation - always stored in cm/y regardless of input unit.
        /// Positive values indicate motion toward the force target, negative values indicate motion away.
        /// </summary>
        public double Velocity;
        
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
        
        /// <summary>
        /// Creates a new rotational axis force with all parameters specified.
        /// </summary>
        /// <param name="axis">The rotation axis / Euler pole (will be normalized).</param>
        /// <param name="velocity">Angular velocity in centimetres per year.</param>
        /// <param name="color">Visualization color, or null to use default.</param>
        /// <param name="isPreviewVisible">Whether the preview visualization is visible.</param>
        public RotationalAxisVelocityDriver(Double3 axis, double velocity, Color? color, bool isPreviewVisible = true)
            : base(color ?? DefaultColors[0], isPreviewVisible) {
            Velocity = velocity;
            Axis = axis.normalized;
        }
        
        /// <summary>
        /// Gets the rotation axis for this driver. For rotational drivers, the axis is constant.
        /// </summary>
        /// <param name="referencePoint">Reference point (ignored for rotational drivers).</param>
        /// <returns>The rotation axis (normalized).</returns>
        public Double3 GetRotationAxis(Double3 referencePoint) => Axis;
    }
}
