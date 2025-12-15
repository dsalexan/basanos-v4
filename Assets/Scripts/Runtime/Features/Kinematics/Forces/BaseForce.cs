using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Forces {
    #region BaseForce
    
    /// <summary>
    /// Abstract base class for all force types in the kinematics system.
    /// All forces are ultimately expressed as a rotation axis + angular velocity for spherical movement.
    /// Provides shared properties for velocity, visualization color, and preview visibility.
    /// </summary>
    public abstract class BaseForce {
        #region Fields
        
        /// <summary>
        /// Velocity magnitude in degrees per million years (deg/My).
        /// Positive values indicate motion toward the force target, negative values indicate motion away.
        /// </summary>
        public double Velocity;
        
        /// <summary>
        /// Color for visualization (anchor markers, motion arcs, traction arrows, etc.).
        /// </summary>
        public Color Color;
        
        /// <summary>
        /// Whether this force's preview visualization is visible in the editor.
        /// </summary>
        public bool IsPreviewVisible;
        
        #endregion
        
        #region Constructors
        
        /// <summary>
        /// Creates a new force with the specified parameters.
        /// </summary>
        /// <param name="velocity">Velocity in degrees per million years.</param>
        /// <param name="color">Visualization color.</param>
        /// <param name="isPreviewVisible">Whether preview is visible.</param>
        protected BaseForce(double velocity, Color color, bool isPreviewVisible = true) {
            Velocity = velocity;
            Color = color;
            IsPreviewVisible = isPreviewVisible;
        }
        
        #endregion
        
        #region Abstract Methods
        
        /// <summary>
        /// Computes the rotation axis for this force at a specific cell position.
        /// All forces must be expressible as a rotation around an axis on the sphere.
        /// For uniform forces (e.g., RotationalAxisForce), the axis is the same for all cells.
        /// For variable forces (e.g., TrenchTractionForce), the axis varies per cell.
        /// </summary>
        /// <param name="cellPosition">The position of the cell on the sphere (normalized).</param>
        /// <returns>The rotation axis (normalized).</returns>
        public abstract Double3 GetRotationAxis(Double3 cellPosition);
        
        /// <summary>
        /// Gets the angular velocity for rotation calculations at a specific cell position.
        /// For uniform forces, the velocity is the same for all cells.
        /// For variable forces, the velocity may vary per cell (e.g., based on distance to source).
        /// </summary>
        /// <param name="cellPosition">The position of the cell on the sphere (normalized).</param>
        /// <returns>The angular velocity in degrees per million years.</returns>
        public abstract double GetAngularVelocity(Double3 cellPosition);
        
        #endregion
    }
    
    #endregion
}
