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

        /// <summary>
        /// Projects a vector into the tangent plane for a point on the sphere.
        /// </summary>
        public static Double3 ProjectOntoTangent(Double3 vector, Double3 surfaceNormal) {
            Double3 safeNormal = surfaceNormal.sqrMagnitude > Double3.kEpsilon
                ? surfaceNormal.normalized
                : Double3.up;
            Double3 tangentVector = Double3.ProjectOnPlane(vector, safeNormal);
            return tangentVector.magnitude > Double3.kEpsilon ? tangentVector : Double3.zero;
        }

        /// <summary>
        /// Parallel-transports a tangent vector between two spherical surface normals along the
        /// shortest great-circle rotation, then reprojects it into the destination tangent plane.
        /// </summary>
        public static Double3 TransportTangentVector(
            Double3 vector,
            Double3 fromSurfaceNormal,
            Double3 toSurfaceNormal) {
            if (vector.magnitude <= Double3.kEpsilon) {
                return Double3.zero;
            }

            Double3 safeFrom = fromSurfaceNormal.sqrMagnitude > Double3.kEpsilon
                ? fromSurfaceNormal.normalized
                : Double3.up;
            Double3 safeTo = toSurfaceNormal.sqrMagnitude > Double3.kEpsilon
                ? toSurfaceNormal.normalized
                : safeFrom;
            Double3 axis = Double3.Cross(safeFrom, safeTo);
            if (axis.sqrMagnitude <= Double3.kEpsilon) {
                return ProjectOntoTangent(vector, safeTo);
            }

            axis = axis.normalized;
            double angleRadians = Math.Acos(Math.Clamp(Double3.Dot(safeFrom, safeTo), -1d, 1d));
            return ProjectOntoTangent(RotateAroundAxis(vector, axis, angleRadians), safeTo);
        }

        /// <summary>
        /// Measures the angle between two tangent vectors after transporting the second vector
        /// into the first vector's local tangent frame.
        /// </summary>
        public static double TangentAngleDegrees(
            Double3 firstVector,
            Double3 firstSurfaceNormal,
            Double3 secondVector,
            Double3 secondSurfaceNormal) {
            Double3 firstTangent = ProjectOntoTangent(firstVector, firstSurfaceNormal);
            Double3 secondTransported = TransportTangentVector(
                secondVector,
                secondSurfaceNormal,
                firstSurfaceNormal);
            double firstMagnitude = firstTangent.magnitude;
            double secondMagnitude = secondTransported.magnitude;
            if (firstMagnitude <= Double3.kEpsilon || secondMagnitude <= Double3.kEpsilon) {
                return 0d;
            }

            double dot = Double3.Dot(firstTangent / firstMagnitude, secondTransported / secondMagnitude);
            return Math.Acos(Math.Clamp(dot, -1d, 1d)) * Double3.Rad2Deg;
        }
        
    }
}
