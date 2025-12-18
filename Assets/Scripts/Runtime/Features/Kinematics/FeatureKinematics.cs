using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics {
    #region FeatureKinematics
    
    /// <summary>
    /// Component that handles kinematic updates for a geological feature.
    /// Applies rotation to the feature's transform based on timeline progression.
    /// </summary>
    public class FeatureKinematics : MonoBehaviour {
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
        /// Composes all forces defined on the feature into a single rotation.
        /// </summary>
        /// <param name="currentTime">Current time in millions of years ago (Ma).</param>
        public void UpdateKinematics(double currentTime) {
            if (_feature == null) return;

            // Skip update if time hasn't changed
            if (!double.IsNaN(_lastUpdateTime) && System.Math.Abs(_lastUpdateTime - currentTime) < Double3.kEpsilon) return;

            _lastUpdateTime = currentTime;

            double deltaTime = currentTime - _feature.StartTimestamp;
            Double3 featureCentroid = GetFeatureCentroid();
            Quaternion composedRotation = CalculateComposedRotation(deltaTime, featureCentroid);
            transform.localRotation = composedRotation;
        }

        /// <summary>
        /// Calculates the composed rotation from all feature forces.
        /// Forces are converted to rotations and composed in list order.
        /// </summary>
        /// <param name="deltaTime">Time delta from feature's start timestamp.</param>
        /// <param name="featureCentroid">The centroid of the feature for axis calculation.</param>
        /// <returns>The composed quaternion rotation.</returns>
        Quaternion CalculateComposedRotation(double deltaTime, Double3 featureCentroid) {
            if (_feature == null || !_feature.HasPointForces) {
                return Quaternion.identity;
            }

            Quaternion composedRotation = Quaternion.identity;
            foreach (var force in _feature.PointForces) {
                double angularVelocity = force.GetAngularVelocity(featureCentroid);
                if (System.Math.Abs(angularVelocity) < Double3.kEpsilon) continue;
                
                // Convert force to rotation axis based on centroid position
                Double3 axis = force.GetRotationAxis(featureCentroid);
                
                double angleDegrees = SphericalRotation.CalculateRotationAngleDegrees(angularVelocity, deltaTime);
                Quaternion q = SphericalRotation.ToQuaternionDegrees(axis, angleDegrees);
                composedRotation = q * composedRotation;
            }
            return composedRotation;
        }

        /// <summary>
        /// Gets the centroid of the feature's polygon.
        /// </summary>
        /// <returns>The normalized centroid of the polygon.</returns>
        Double3 GetFeatureCentroid() {
            if (_feature == null || _feature.SphericalPolygon == null || _feature.SphericalPolygon.Count == 0) {
                return Double3.up;
            }
            
            Double3 sum = Double3.zero;
            foreach (var vertex in _feature.SphericalPolygon) {
                sum += vertex;
            }
            return (sum / _feature.SphericalPolygon.Count).normalized;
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
        /// Applies all forces composed together.
        /// </summary>
        /// <param name="time">Time in millions of years ago (Ma).</param>
        /// <returns>List of rotated polygon vertices, or null if feature is not initialized.</returns>
        public List<Double3> GetRotatedPolygon(double time) {
            if (_feature == null || _feature.SphericalPolygon == null) return null;
            if (!_feature.HasPointForces) return new List<Double3>(_feature.SphericalPolygon);

            double deltaTime = time - _feature.StartTimestamp;
            Double3 featureCentroid = GetFeatureCentroid();
            
            // Apply all forces in sequence to the polygon
            List<Double3> result = new List<Double3>(_feature.SphericalPolygon);
            foreach (var force in _feature.PointForces) {
                double angularVelocity = force.GetAngularVelocity(featureCentroid);
                if (System.Math.Abs(angularVelocity) < Double3.kEpsilon) continue;
                
                Double3 axis = force.GetRotationAxis(featureCentroid);
                double angleRadians = SphericalRotation.CalculateRotationAngle(angularVelocity, deltaTime);
                result = SphericalRotation.RotatePolygon(result, axis, angleRadians);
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
        /// Bakes the current forces into the feature's SphericalPolygon.
        /// This permanently modifies the feature's polygon vertices to include the current rotation.
        /// After baking, all forces are cleared.
        /// </summary>
        /// <param name="time">Time at which to bake the rotation.</param>
        /// <param name="resetKinematics">If true, clears all forces after baking.</param>
        public void BakeRotationToPolygon(double time, bool resetKinematics = true) {
            if (_feature == null || _feature.SphericalPolygon == null) return;

            var rotatedPolygon = GetRotatedPolygon(time);
            if (rotatedPolygon == null) return;

            // Replace the feature's polygon with the rotated version
            _feature.SphericalPolygon.Clear();
            _feature.SphericalPolygon.AddRange(rotatedPolygon);

            if (resetKinematics) {
                _feature.PointForces.Clear();
            }

            // Reset the transform rotation since the polygon now includes the rotation
            ResetRotation();
        }

        #endregion
    }
    
    #endregion
}
