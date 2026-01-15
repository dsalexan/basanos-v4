using System;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Planet;
namespace Basanos.Utilities.Spherical {
    public static class Rotation {
        #region Constants

        /// <summary>
        /// Epsilon for numerical comparisons.
        /// </summary>
        private const double Epsilon = 1e-12;
        
        /// <summary>
        /// Million years to years conversion factor.
        /// </summary>
        public const double MillionYears = 1e6;
        
        public const double CmPerYToRadPerMy = (MillionYears / Earth.RadiusCm);
        public const double RadPerMyToCmPerY = 1.0 / CmPerYToRadPerMy;
        public const double DegPerMyToCmPerY = (Math.PI / 180.0) * RadPerMyToCmPerY;
        
        #endregion

        /// <summary>
        /// Units for velocity input.
        /// </summary>
        public enum AngularVelocityUnit {
            CentimetresPerYear,
            RadPerMillionYears,
            DegreesPerMillionYears
        }

        public static readonly string[] AngularVelocityUnitNames = { "cm/y", "rad/My", "°/My" };

        /// <summary>
        /// Rotates a point around an axis using the Rodrigues rotation formula.
        /// </summary>
        /// <param name="point">The point to rotate (should be normalized for spherical operations).</param>
        /// <param name="axis">The rotation axis (must be normalized).</param>
        /// <param name="angle">The rotation angle in radians.</param>
        /// <returns>The rotated point.</returns>
        /// <remarks>
        /// Rodrigues rotation formula:
        /// v_rot = v*cos(θ) + (k × v)*sin(θ) + k*(k·v)*(1 - cos(θ))
        /// where k is the unit rotation axis, v is the vector to rotate, and θ is the angle.
        /// </remarks>
        public static Double3 RotateAroundAxis(Double3 point, Double3 axis, double angle) {
            if (Math.Abs(angle) < Epsilon) return point;

            double cosTheta = Math.Cos(angle);
            double sinTheta = Math.Sin(angle);
            double oneMinusCos = 1.0 - cosTheta;

            Double3 k = axis.normalized;
            double kDotV = Double3.Dot(k, point);
            Double3 kCrossV = Double3.Cross(k, point);

            // Rodrigues formula: v_rot = v*cos(θ) + (k × v)*sin(θ) + k*(k·v)*(1 - cos(θ))
            return point * cosTheta + kCrossV * sinTheta + k * (kDotV * oneMinusCos);
        }
        
    }
}
