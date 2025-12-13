using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics {
    /// <summary>
    /// Component that handles kinematic updates for a geological feature.
    /// Applies rotation to the feature's transform based on timeline progression.
    /// </summary>
    public class FeatureKinematics : MonoBehaviour {
        public struct FeatureRotation {
            /// <summary>
            /// Rotation axis (Euler pole) for plate motion.
            /// Stored as a normalized direction vector on the unit sphere.
            /// The feature rotates around this axis over time.
            /// </summary>
            public Double3 Axis;

            /// <summary>
            /// Angular velocity in degrees per million years (deg/My).
            /// Positive values indicate counterclockwise rotation when viewed from the axis direction.
            /// </summary>
            public double AngularVelocity;
            
            /// <summary>
            /// Color for axis arrow and motion arc visualization.
            /// </summary>
            public Color Color;
            
            /// <summary>
            /// Whether this rotation's preview visualization is visible.
            /// </summary>
            public bool IsPreviewVisible;
            
            /// <summary>
            /// Default colors palette for auto-assignment when creating new rotations.
            /// </summary>
            public static readonly Color[] DefaultColors = new[] {
                new Color(1f, 0.85f, 0f, 1f),   // Gold (first rotation)
                new Color(0f, 0.8f, 1f, 1f),    // Cyan
                new Color(1f, 0.4f, 0.4f, 1f),  // Red
                new Color(0.4f, 1f, 0.4f, 1f),  // Green
                new Color(0.8f, 0.4f, 1f, 1f),  // Purple
            };
            
            public FeatureRotation(Double3 axis) : this(axis, 0.0, null, true) { }
            
            public FeatureRotation(double angularVelocity) : this(Double3.up, angularVelocity, null, true) { }
            
            public FeatureRotation(Double3 axis, double angularVelocity) : this(axis, angularVelocity, null, true) { }
            
            public FeatureRotation(Double3 axis, double angularVelocity, Color? color, bool isPreviewVisible = true) {
                Axis = axis.normalized;
                AngularVelocity = angularVelocity;
                Color = color ?? DefaultColors[0];
                IsPreviewVisible = isPreviewVisible;
            }
        }
        
        #region Fields

        private Feature _feature;
        private double _lastUpdateTime = double.NaN;

        #endregion

        #region Properties

        /// <summary>
        /// Gets whether this component has been initialized with a feature.
        /// </summary>
        public bool IsInitialized => _feature != null;

        /// <summary>
        /// Gets the feature associated with this kinematics component.
        /// </summary>
        public Feature Feature => _feature;

        #endregion

        #region Initialization

        /// <summary>
        /// Initializes the kinematics component with a feature reference.
        /// </summary>
        /// <param name="feature">The feature to track kinematics for.</param>
        public void Initialize(Feature feature) {
            _feature = feature;
            _lastUpdateTime = double.NaN;
        }

        #endregion

        #region Kinematic Updates

        /// <summary>
        /// Updates the transform rotation based on the current timeline time.
        /// Composes all rotations defined on the feature.
        /// </summary>
        /// <param name="currentTime">Current time in millions of years ago (Ma).</param>
        public void UpdateKinematics(double currentTime) {
            if (_feature == null) return;

            // Skip update if time hasn't changed
            if (!double.IsNaN(_lastUpdateTime) && System.Math.Abs(_lastUpdateTime - currentTime) < Double3.kEpsilon) return;

            _lastUpdateTime = currentTime;

            double deltaTime = currentTime - _feature.StartTimestamp;
            Quaternion composedRotation = CalculateComposedRotation(deltaTime);
            transform.localRotation = composedRotation;
        }

        /// <summary>
        /// Calculates the composed rotation from all feature rotations.
        /// Rotations are composed in list order: Q_final = Q_last * ... * Q_1 * Q_0
        /// </summary>
        /// <param name="deltaTime">Time delta from feature's start timestamp.</param>
        /// <returns>The composed quaternion rotation.</returns>
        Quaternion CalculateComposedRotation(double deltaTime) {
            if (_feature == null || !_feature.HasRotations) {
                return Quaternion.identity;
            }

            Quaternion composedRotation = Quaternion.identity;
            foreach (var rotation in _feature.Rotations) {
                if (System.Math.Abs(rotation.AngularVelocity) < Double3.kEpsilon) continue;
                
                double angleDegrees = SphericalRotation.CalculateRotationAngleDegrees(rotation.AngularVelocity, deltaTime);
                Quaternion q = SphericalRotation.ToQuaternionDegrees(rotation.Axis, angleDegrees);
                composedRotation = q * composedRotation;
            }
            return composedRotation;
        }

        /// <summary>
        /// Resets the transform rotation to identity.
        /// </summary>
        public void ResetRotation() {
            transform.localRotation = Quaternion.identity;
            _lastUpdateTime = double.NaN;
        }

        #endregion

        #region Polygon Baking

        /// <summary>
        /// Gets the feature's polygon vertices rotated to the specified time.
        /// Applies all rotations composed together.
        /// </summary>
        /// <param name="time">Time in millions of years ago (Ma).</param>
        /// <returns>List of rotated polygon vertices, or null if feature is not initialized.</returns>
        public List<Double3> GetRotatedPolygon(double time) {
            if (_feature == null || _feature.SphericalPolygon == null) return null;
            if (!_feature.HasRotations) return new List<Double3>(_feature.SphericalPolygon);

            double deltaTime = time - _feature.StartTimestamp;
            
            // Apply all rotations in sequence to the polygon
            List<Double3> result = new List<Double3>(_feature.SphericalPolygon);
            foreach (var rotation in _feature.Rotations) {
                if (System.Math.Abs(rotation.AngularVelocity) < Double3.kEpsilon) continue;
                
                double angleRadians = SphericalRotation.CalculateRotationAngle(rotation.AngularVelocity, deltaTime);
                result = SphericalRotation.RotatePolygon(result, rotation.Axis, angleRadians);
            }
            return result;
        }

        /// <summary>
        /// Gets the feature's polygon vertices rotated to the current timeline time.
        /// </summary>
        /// <returns>List of rotated polygon vertices at current time, or null if feature is not initialized.</returns>
        public List<Double3> GetRotatedPolygonAtCurrentTime() {
            if (Timeline.Instance == null) return GetRotatedPolygon(_feature?.StartTimestamp ?? 0);
            return GetRotatedPolygon(Timeline.Instance.CurrentTime);
        }

        /// <summary>
        /// Bakes the current rotation into the feature's SphericalPolygon.
        /// This permanently modifies the feature's polygon vertices to include the current rotation.
        /// After baking, all rotations are cleared.
        /// </summary>
        /// <param name="time">Time at which to bake the rotation.</param>
        /// <param name="resetKinematics">If true, clears all rotations after baking.</param>
        public void BakeRotationToPolygon(double time, bool resetKinematics = true) {
            if (_feature == null || _feature.SphericalPolygon == null) return;

            var rotatedPolygon = GetRotatedPolygon(time);
            if (rotatedPolygon == null) return;

            // Replace the feature's polygon with the rotated version
            _feature.SphericalPolygon.Clear();
            _feature.SphericalPolygon.AddRange(rotatedPolygon);

            if (resetKinematics) {
                _feature.Rotations.Clear();
            }

            // Reset the transform rotation since the polygon now includes the rotation
            ResetRotation();
        }

        #endregion
    }
}
