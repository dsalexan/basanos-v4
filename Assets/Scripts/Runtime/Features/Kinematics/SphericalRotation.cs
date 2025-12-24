using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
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
                rotated.Add(Rotation.RotateAroundAxis(vertex, normalizedAxis, angleRadians));
            }

            return rotated;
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
                polygon[i] = Rotation.RotateAroundAxis(polygon[i], normalizedAxis, angleRadians);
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
