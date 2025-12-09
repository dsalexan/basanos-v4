using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using UnityEngine;
using UnityEngine.Serialization;

namespace Basanos.Runtime.Features {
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
        }

        /// <summary>
        /// Checks if this feature is active at the given time.
        /// </summary>
        /// <param name="time">Time in millions of years ago (Ma).</param>
        /// <returns>True if the feature exists at the given time.</returns>
        public bool IsActiveAtTime(double time) {
            return time >= StartTimestamp && time <= EndTimestamp;
        }
    }
}

