using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Utilities.Mathematics;
using UnityEngine;
using UnityEngine.Serialization;

namespace Basanos.Runtime.Features {
    #region Enums

    /// <summary>
    /// Represents the temporal existence state of a feature at a given time.
    /// </summary>
    public enum TemporalState {
        /// <summary>Feature does not exist at the current time (before start or after end).</summary>
        NonExistent,
        /// <summary>Feature exists and is active at the current time.</summary>
        Active
    }

    #endregion

    /// <summary>
    /// Represents a geological feature on the planet surface.
    /// Features exist within a specific time range and have a spherical polygon geometry.
    /// </summary>
    [Serializable]
    public class Feature {
        /// <summary>
        /// Unique identifier for this feature.
        /// </summary>
        public string ID;

        /// <summary>
        /// The type of geological feature.
        /// </summary>
        public FeatureType Type;

        /// <summary>
        /// Base polygon defining the feature's boundary.
        /// Stored as normalized cartesian direction vectors.
        /// </summary>
        [FormerlySerializedAs("BasePolygon")]
        public List<Double3> SphericalPolygon;

        /// <summary>
        /// Start timestamp (in millions of years ago, Ma).
        /// Feature comes into existence at this time.
        /// </summary>
        public double StartTimestamp;

        /// <summary>
        /// End timestamp (in millions of years ago, Ma).
        /// Feature ceases to exist at this time.
        /// </summary>
        public double EndTimestamp;

        /// <summary>
        /// Visual color for rendering this feature.
        /// </summary>
        public Color VisualColor;

        #region Kinematics

        /// <summary>
        /// List of rotations applied to this feature.
        /// All rotations are composed simultaneously using quaternion multiplication.
        /// </summary>
        public List<FeatureKinematics.FeatureRotation> Rotations = new();

        /// <summary>
        /// Gets whether this feature has any rotations defined.
        /// </summary>
        public bool HasRotations => Rotations != null && Rotations.Count > 0;

        #endregion

        #region Constructors

        /// <summary>
        /// Creates a new feature with default values.
        /// </summary>
        public Feature() {
            ID = Guid.NewGuid().ToString();
            Type = FeatureType.Craton;
            SphericalPolygon = new List<Double3>();
            StartTimestamp = 0.0;
            EndTimestamp = 0.0;
            VisualColor = Color.gray;
            Rotations = new List<FeatureKinematics.FeatureRotation>();
        }

        /// <summary>
        /// Creates a new feature with specified parameters.
        /// </summary>
        public Feature(string id, FeatureType type, List<Double3> sphericalPolygon, double startTimestamp, double endTimestamp, Color color) {
            ID = id;
            Type = type;
            SphericalPolygon = sphericalPolygon;
            StartTimestamp = startTimestamp;
            EndTimestamp = endTimestamp;
            VisualColor = color;
            Rotations = new List<FeatureKinematics.FeatureRotation>();
        }

        /// <summary>
        /// Creates a new feature with specified parameters including kinematics.
        /// </summary>
        public Feature(string id, FeatureType type, List<Double3> sphericalPolygon, double startTimestamp, double endTimestamp, Color color, List<FeatureKinematics.FeatureRotation> rotations) {
            ID = id;
            Type = type;
            SphericalPolygon = sphericalPolygon;
            StartTimestamp = startTimestamp;
            EndTimestamp = endTimestamp;
            VisualColor = color;
            Rotations = rotations ?? new List<FeatureKinematics.FeatureRotation>();
        }

        #endregion

        #region Temporal State

        /// <summary>
        /// Checks if this feature is active at the given time.
        /// </summary>
        /// <param name="time">Time in millions of years ago (Ma).</param>
        /// <returns>True if the feature exists at the given time.</returns>
        public bool IsActiveAtTime(double time) {
            return time >= StartTimestamp && time <= EndTimestamp;
        }

        /// <summary>
        /// Gets the temporal existence state of this feature at the given time.
        /// </summary>
        /// <param name="time">Time in millions of years ago (Ma).</param>
        /// <returns>TemporalState indicating whether the feature exists at the given time.</returns>
        public TemporalState GetTemporalState(double time) {
            if (time < StartTimestamp || time > EndTimestamp) return TemporalState.NonExistent;
            return TemporalState.Active;
        }

        #endregion
    }
}

