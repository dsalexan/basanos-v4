using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics {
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

            double deltaTime = currentTime - _feature.TemporalRange.StartTimestamp;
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
            if (_feature == null || !_feature.HasDriverChildren) return Quaternion.identity;

            // TODO: Implement this. Should this be rigid motion or handle failure?
            
            return Quaternion.identity;
        }

        /// <summary>
        /// Gets the centroid of the feature's polygon.
        /// </summary>
        /// <returns>The normalized centroid of the polygon.</returns>
        Double3 GetFeatureCentroid() {
            if (_feature == null || _feature.SphericalPolygons == null || _feature.SphericalPolygons.Count == 0) {
                return Double3.up;
            }
            
            Double3 sum = Double3.zero;
            int count = 0;
            foreach (var polygon in _feature.SphericalPolygons) {
                foreach (var vertex in polygon) {
                    sum += vertex;
                    count++;
                }
            }
            return count > 0 ? (sum / count).normalized : Double3.up;
        }

        /// <summary>
        /// Resets the transform rotation to identity.
        /// </summary>
        public void ResetRotation() {
            transform.localRotation = Quaternion.identity;
            _lastUpdateTime = double.NaN;
        }

        #endregion
    }
}
