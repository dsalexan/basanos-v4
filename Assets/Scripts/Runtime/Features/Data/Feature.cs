using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Utilities.Mathematics;
using UnityEngine;
using UnityEngine.Serialization;

namespace Basanos.Runtime.Planet {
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

    #region Feature
    
    /// <summary>
    /// Represents a geological feature on the planet surface.
    /// Features exist within a specific time range and have a spherical polygon geometry.
    /// </summary>
    [Serializable]
    public class Feature {
        #region Fields
        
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

        #endregion

        #region Kinematics

        /// <summary>
        /// List of point forces applied to this feature.
        /// Forces are converted to rotations and composed using quaternion multiplication.
        /// </summary>
        public List<PointTractionForce> PointForces = new();

        /// <summary>
        /// Gets whether this feature has any point forces defined.
        /// </summary>
        public bool HasPointForces => PointForces != null && PointForces.Count > 0;
        
        /// <summary>
        /// List of trench forces applied to this feature.
        /// Trench forces apply traction along a line segment (great circle arc).
        /// </summary>
        public List<TrenchTractionForce> TrenchForces = new();
        
        /// <summary>
        /// Gets whether this feature has any trench forces defined.
        /// </summary>
        public bool HasTrenchForces => TrenchForces != null && TrenchForces.Count > 0;
        
        /// <summary>
        /// List of rotational axis forces applied to this feature.
        /// Rotational forces define an Euler pole and angular velocity for plate rotation.
        /// </summary>
        public List<RotationalAxisForce> RotationalForces = new();
        
        /// <summary>
        /// Gets whether this feature has any rotational axis forces defined.
        /// </summary>
        public bool HasRotationalForces => RotationalForces != null && RotationalForces.Count > 0;

        #endregion

        #region Stress Analysis
        
        /// <summary>
        /// List of nested craton feature IDs that should be treated as rigid blocks.
        /// These features will use rigid body DOFs (rotation only) in stress analysis.
        /// </summary>
        public List<string> NestedCratonIDs = new();
        
        /// <summary>
        /// Gets whether this feature has any nested cratons defined.
        /// </summary>
        public bool HasNestedCratons => NestedCratonIDs != null && NestedCratonIDs.Count > 0;
        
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
            PointForces = new List<PointTractionForce>();
            TrenchForces = new List<TrenchTractionForce>();
            RotationalForces = new List<RotationalAxisForce>();
            NestedCratonIDs = new List<string>();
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
            PointForces = new List<PointTractionForce>();
            TrenchForces = new List<TrenchTractionForce>();
            RotationalForces = new List<RotationalAxisForce>();
            NestedCratonIDs = new List<string>();
        }

        /// <summary>
        /// Creates a new feature with specified parameters including kinematics.
        /// </summary>
        public Feature(string id, FeatureType type, List<Double3> sphericalPolygon, double startTimestamp, double endTimestamp, Color color, List<PointTractionForce> forces) {
            ID = id;
            Type = type;
            SphericalPolygon = sphericalPolygon;
            StartTimestamp = startTimestamp;
            EndTimestamp = endTimestamp;
            VisualColor = color;
            PointForces = forces ?? new List<PointTractionForce>();
            TrenchForces = new List<TrenchTractionForce>();
            RotationalForces = new List<RotationalAxisForce>();
            NestedCratonIDs = new List<string>();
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
    
    #endregion
}
