using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics {
    /// <summary>
    /// Provides static utility methods for spherical rotation operations.
    /// Used for plate tectonics and feature movement calculations.
    /// </summary>
    public static class SphericalRotation {
        #region Constants

        /// <summary>
        /// Epsilon for numerical comparisons.
        /// </summary>
        private const double Epsilon = 1e-12;

        #endregion

        #region Point Rotation

        /// <summary>
        /// Rotates a point around an axis using the Rodrigues rotation formula.
        /// </summary>
        /// <param name="point">The point to rotate (should be normalized for spherical operations).</param>
        /// <param name="axis">The rotation axis (must be normalized).</param>
        /// <param name="angleRadians">The rotation angle in radians.</param>
        /// <returns>The rotated point.</returns>
        /// <remarks>
        /// Rodrigues rotation formula:
        /// v_rot = v*cos(θ) + (k × v)*sin(θ) + k*(k·v)*(1 - cos(θ))
        /// where k is the unit rotation axis, v is the vector to rotate, and θ is the angle.
        /// </remarks>
        public static Double3 RotatePoint(Double3 point, Double3 axis, double angleRadians) {
            if (Math.Abs(angleRadians) < Epsilon) return point;

            double cosTheta = Math.Cos(angleRadians);
            double sinTheta = Math.Sin(angleRadians);
            double oneMinusCos = 1.0 - cosTheta;

            Double3 k = axis.normalized;
            double kDotV = Double3.Dot(k, point);
            Double3 kCrossV = Double3.Cross(k, point);

            // Rodrigues formula: v_rot = v*cos(θ) + (k × v)*sin(θ) + k*(k·v)*(1 - cos(θ))
            return point * cosTheta + kCrossV * sinTheta + k * (kDotV * oneMinusCos);
        }

        /// <summary>
        /// Rotates a point around an axis by a specified angle in degrees.
        /// </summary>
        /// <param name="point">The point to rotate.</param>
        /// <param name="axis">The rotation axis (must be normalized).</param>
        /// <param name="angleDegrees">The rotation angle in degrees.</param>
        /// <returns>The rotated point.</returns>
        public static Double3 RotatePointDegrees(Double3 point, Double3 axis, double angleDegrees) {
            return RotatePoint(point, axis, angleDegrees * Double3.Deg2Rad);
        }

        #endregion

        #region Polygon Rotation

        /// <summary>
        /// Rotates all vertices of a polygon around an axis.
        /// </summary>
        /// <param name="polygon">List of polygon vertices to rotate.</param>
        /// <param name="axis">The rotation axis (must be normalized).</param>
        /// <param name="angleRadians">The rotation angle in radians.</param>
        /// <returns>New list containing the rotated vertices.</returns>
        public static List<Double3> RotatePolygon(List<Double3> polygon, Double3 axis, double angleRadians) {
            if (polygon == null) return null;
            if (Math.Abs(angleRadians) < Epsilon) return new List<Double3>(polygon);

            var rotated = new List<Double3>(polygon.Count);
            Double3 normalizedAxis = axis.normalized;

            foreach (var vertex in polygon) {
                rotated.Add(RotatePoint(vertex, normalizedAxis, angleRadians));
            }

            return rotated;
        }

        /// <summary>
        /// Rotates all vertices of a polygon around an axis by a specified angle in degrees.
        /// </summary>
        /// <param name="polygon">List of polygon vertices to rotate.</param>
        /// <param name="axis">The rotation axis (must be normalized).</param>
        /// <param name="angleDegrees">The rotation angle in degrees.</param>
        /// <returns>New list containing the rotated vertices.</returns>
        public static List<Double3> RotatePolygonDegrees(List<Double3> polygon, Double3 axis, double angleDegrees) {
            return RotatePolygon(polygon, axis, angleDegrees * Double3.Deg2Rad);
        }

        /// <summary>
        /// Rotates polygon vertices in-place around an axis.
        /// </summary>
        /// <param name="polygon">List of polygon vertices to rotate in-place.</param>
        /// <param name="axis">The rotation axis (must be normalized).</param>
        /// <param name="angleRadians">The rotation angle in radians.</param>
        public static void RotatePolygonInPlace(List<Double3> polygon, Double3 axis, double angleRadians) {
            if (polygon == null || Math.Abs(angleRadians) < Epsilon) return;

            Double3 normalizedAxis = axis.normalized;

            for (int i = 0; i < polygon.Count; i++) {
                polygon[i] = RotatePoint(polygon[i], normalizedAxis, angleRadians);
            }
        }

        #endregion

        #region Unity Quaternion Conversion

        /// <summary>
        /// Creates a Unity Quaternion from an axis-angle rotation.
        /// Used to apply rotation to GameObject transforms.
        /// </summary>
        /// <param name="axis">The rotation axis (will be normalized).</param>
        /// <param name="angleRadians">The rotation angle in radians.</param>
        /// <returns>Unity Quaternion representing the rotation.</returns>
        public static Quaternion ToQuaternion(Double3 axis, double angleRadians) {
            Double3 normalizedAxis = axis.normalized;
            float angleDegrees = (float)(angleRadians * Double3.Rad2Deg);
            return Quaternion.AngleAxis(angleDegrees, normalizedAxis.ToVector3());
        }

        /// <summary>
        /// Creates a Unity Quaternion from an axis and angle in degrees.
        /// </summary>
        /// <param name="axis">The rotation axis (will be normalized).</param>
        /// <param name="angleDegrees">The rotation angle in degrees.</param>
        /// <returns>Unity Quaternion representing the rotation.</returns>
        public static Quaternion ToQuaternionDegrees(Double3 axis, double angleDegrees) {
            Double3 normalizedAxis = axis.normalized;
            return Quaternion.AngleAxis((float)angleDegrees, normalizedAxis.ToVector3());
        }

        #endregion

        #region Kinematic Calculations

        /// <summary>
        /// Calculates the rotation angle for a feature given a time delta and angular velocity.
        /// </summary>
        /// <param name="angularVelocityDegreesPerMa">Angular velocity in degrees per million years.</param>
        /// <param name="deltaTimeMa">Time delta in millions of years.</param>
        /// <returns>Total rotation angle in radians.</returns>
        public static double CalculateRotationAngle(double angularVelocityDegreesPerMa, double deltaTimeMa) {
            return angularVelocityDegreesPerMa * deltaTimeMa * Double3.Deg2Rad;
        }

        /// <summary>
        /// Calculates the rotation angle in degrees for a feature given a time delta and angular velocity.
        /// </summary>
        /// <param name="angularVelocityDegreesPerMa">Angular velocity in degrees per million years.</param>
        /// <param name="deltaTimeMa">Time delta in millions of years.</param>
        /// <returns>Total rotation angle in degrees.</returns>
        public static double CalculateRotationAngleDegrees(double angularVelocityDegreesPerMa, double deltaTimeMa) {
            return angularVelocityDegreesPerMa * deltaTimeMa;
        }

        #endregion
    }
}
