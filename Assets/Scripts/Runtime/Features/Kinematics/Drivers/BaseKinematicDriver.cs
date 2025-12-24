using System;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Drivers {
    #region Enums
    
    /// <summary>
    /// Units for velocity input in the editor.
    /// </summary>
    public enum VelocityUnit {
        /// <summary>Degrees per million years (angular velocity)</summary>
        DegreesPerMy,
        /// <summary>Centimeters per year (linear velocity)</summary>
        CentimetersPerYear
    }

    public enum KinematicDriverType {
        RotationalAxisVelocity, // base velocity driver, works for everything (since it's LITERALLY just rigit motion of a feature)
        PointVelocity, // "intuitive" velocity driver, moves a feature towards a point on the sphere (derives the approapriate rotational axis from the point and vector)
        TrenchVelocity // acts granularly on cells inside a feature, moving them towards a trench (rotational axis is not relevant for the feature as a whole, but we can get the average velocity for an overview of the feature)
    }
    
    #endregion
    
    #region BaseKinematicDriver
    
    /// <summary>
    /// Abstract base class for all force types in the kinematics system.
    /// All forces are ultimately expressed as a rotation axis + angular velocity for spherical movement.
    /// Provides shared properties for velocity, visualization color, and preview visibility.
    /// </summary>
    [Serializable]
    public abstract class BaseKinematicDriver {
        /// <summary>
        /// Color for visualization (anchor markers, motion arcs, traction arrows, etc.).
        /// </summary>
        public Color Color;
        
        /// <summary>
        /// Whether this force's preview visualization is visible in the editor.
        /// </summary>
        public bool IsPreviewVisible;
        
        protected BaseKinematicDriver(Color color, bool isPreviewVisible = true) {
            Color = color;
            IsPreviewVisible = isPreviewVisible;
        }
        
        #region Fields
        
        // /// <summary>
        // /// Velocity magnitude in degrees per million years (deg/My).
        // /// This is the internal representation - always stored in deg/My regardless of input unit.
        // /// Positive values indicate motion toward the force target, negative values indicate motion away.
        // /// </summary>
        // public double Velocity;
        //
        // /// <summary>
        // /// The unit used for velocity input in the editor UI.
        // /// The velocity is always stored internally as deg/My, but this controls how it's displayed/edited.
        // /// </summary>
        // public VelocityUnit VelocityInputUnit;
        
        #endregion
        
        #region Constructors
        
        // /// <summary>
        // /// Creates a new force with the specified parameters.
        // /// </summary>
        // /// <param name="velocity">Velocity in degrees per million years.</param>
        // /// <param name="color">Visualization color.</param>
        // /// <param name="isPreviewVisible">Whether preview is visible.</param>
        // /// <param name="velocityInputUnit">The unit for velocity input (defaults to deg/My).</param>
        // protected BaseKinematicDriver(double velocity, Color color, bool isPreviewVisible = true, VelocityUnit velocityInputUnit = VelocityUnit.DegreesPerMy) {
        //     Velocity = velocity;
        //     VelocityInputUnit = velocityInputUnit;
        //     Color = color;
        //     IsPreviewVisible = isPreviewVisible;
        // }
        
        #endregion
        
        // #region Unit Conversion
        //
        // /// <summary>
        // /// Earth radius in cm (approximately).
        // /// </summary>
        // public const double EarthRadiusCm = 6.371e8; // 6371 km in cm
        //
        // /// <summary>
        // /// Million years to years conversion factor.
        // /// </summary>
        // public const double MillionYears = 1e6;
        //
        // /// <summary>
        // /// Converts velocity from internal representation (deg/My) to the specified unit for display.
        // /// </summary>
        // /// <param name="velocityDegPerMy">Velocity in degrees per million years.</param>
        // /// <param name="unit">Target unit.</param>
        // /// <returns>Velocity in the specified unit.</returns>
        // public static double ConvertFromDegPerMy(double velocityDegPerMy, VelocityUnit unit) {
        //     return unit switch {
        //         VelocityUnit.DegreesPerMy => velocityDegPerMy,
        //         VelocityUnit.CentimetersPerYear => velocityDegPerMy * (System.Math.PI / 180.0) * EarthRadiusCm / MillionYears,
        //         _ => velocityDegPerMy
        //     };
        // }
        //
        // /// <summary>
        // /// Converts velocity from the specified unit to internal representation (deg/My).
        // /// </summary>
        // /// <param name="velocity">Velocity in the specified unit.</param>
        // /// <param name="unit">Source unit.</param>
        // /// <returns>Velocity in degrees per million years.</returns>
        // public static double ConvertToDegPerMy(double velocity, VelocityUnit unit) {
        //     return unit switch {
        //         VelocityUnit.DegreesPerMy => velocity,
        //         VelocityUnit.CentimetersPerYear => velocity * MillionYears / ((System.Math.PI / 180.0) * EarthRadiusCm),
        //         _ => velocity
        //     };
        // }
        //
        // /// <summary>
        // /// Gets the velocity in the input unit for display/editing.
        // /// </summary>
        // /// <returns>Velocity in the input unit.</returns>
        // public double GetVelocityInInputUnit() {
        //     return ConvertFromDegPerMy(Velocity, VelocityInputUnit);
        // }
        //
        // /// <summary>
        // /// Sets the velocity from a value in the input unit.
        // /// </summary>
        // /// <param name="velocityInInputUnit">Velocity in the input unit.</param>
        // public void SetVelocityFromInputUnit(double velocityInInputUnit) {
        //     Velocity = ConvertToDegPerMy(velocityInInputUnit, VelocityInputUnit);
        // }
        //
        // #endregion
        
        // #region Abstract Methods
        //
        // /// <summary>
        // /// Computes the rotation axis for this force at a specific cell position.
        // /// All forces must be expressible as a rotation around an axis on the sphere.
        // /// For uniform forces (e.g., RotationalAxisForce), the axis is the same for all cells.
        // /// For variable forces (e.g., TrenchTractionForce), the axis varies per cell.
        // /// </summary>
        // /// <param name="cellPosition">The position of the cell on the sphere (normalized).</param>
        // /// <returns>The rotation axis (normalized).</returns>
        // public abstract Double3 GetRotationAxis(Double3 cellPosition);
        //
        // /// <summary>
        // /// Gets the angular velocity for rotation calculations at a specific cell position.
        // /// For uniform forces, the velocity is the same for all cells.
        // /// For variable forces, the velocity may vary per cell (e.g., based on distance to source).
        // /// </summary>
        // /// <param name="cellPosition">The position of the cell on the sphere (normalized).</param>
        // /// <returns>The angular velocity in degrees per million years.</returns>
        // public abstract double GetAngularVelocity(Double3 cellPosition);
        //
        // #endregion
    }
    
    #endregion
}
