namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Types of geological features on the planet surface.
    /// Includes geometry features, container features, and kinematic driver features.
    /// </summary>
    public enum FeatureType {
        #region Geometry Features
        
        /// <summary>Ancient, stable continental crust core.</summary>
        Craton,
        /// <summary>Continental crustal region.</summary>
        ContinentalCrust,
        /// <summary>Oceanic crustal region.</summary>
        OceanicCrust,
        
        #endregion
        
        #region Container Features
        
        /// <summary>
        /// Container feature that groups child features.
        /// Has no geometry of its own but organizes related features hierarchically.
        /// </summary>
        Plate,
        
        #endregion
        
        #region Edge Features
        
        /// <summary>
        /// Root-level divergent boundary annotation (rift zone).
        /// Stores a polyline referencing two Plate features.
        /// Requires RiftZoneData.
        /// </summary>
        RiftZone,
        
        /// <summary>
        /// Root-level convergent boundary (subduction zone).
        /// Replaces SubductionZoneDriver. Stores kinematic parameters + polyline.
        /// References SubductingPlateID and OverridingPlateID.
        /// Requires SubductionZoneData.
        /// </summary>
        SubductionZone,
        
        /// <summary>
        /// Root-level strike-slip boundary annotation (transform fault).
        /// Stores a polyline referencing two Plate features.
        /// Requires TransformFaultData.
        /// </summary>
        TransformFault,
        
        #endregion
        
        #region Driver Features
        
        /// <summary>
        /// Kinematic driver that applies rotation around an Euler pole.
        /// Requires RotationalAxisDriverData.
        /// </summary>
        RotationalAxisDriver,
        
        /// <summary>
        /// Kinematic driver that applies traction toward/away from a point.
        /// Requires PointDriverData.
        /// </summary>
        PointVelocityDriver,
        
        /// <summary>
        /// Kinematic driver that applies traction toward a trench polyline.
        /// Requires TrenchDriverData.
        /// </summary>
        TrenchVelocityDriver
        
        #endregion
    }
    
    /// <summary>
    /// Extension methods for FeatureType.
    /// </summary>
    public static class FeatureTypeExtensions {
        /// <summary>
        /// Returns true if this feature type is a kinematic driver.
        /// </summary>
        public static bool IsDriver(this FeatureType type) {
            return type == FeatureType.RotationalAxisDriver 
                || type == FeatureType.PointVelocityDriver 
                || type == FeatureType.TrenchVelocityDriver;
        }
        
        /// <summary>
        /// Returns true if this feature type has geometry (cells).
        /// </summary>
        public static bool HasGeometry(this FeatureType type) {
            return type == FeatureType.Craton 
                || type == FeatureType.ContinentalCrust 
                || type == FeatureType.OceanicCrust;
        }
        
        /// <summary>
        /// Returns true if this feature type is a container for other features.
        /// </summary>
        public static bool IsContainer(this FeatureType type) {
            return type == FeatureType.Plate;
        }

        /// <summary>
        /// Returns true if this type is a root-level tectonic boundary (edge feature).
        /// </summary>
        public static bool IsEdgeFeature(this FeatureType type) {
            return type == FeatureType.RiftZone
                || type == FeatureType.SubductionZone
                || type == FeatureType.TransformFault;
        }

        /// <summary>
        /// Returns true if this edge feature also drives kinematics.
        /// Currently only SubductionZone.
        /// </summary>
        public static bool IsKinematicEdgeFeature(this FeatureType type) {
            return type == FeatureType.SubductionZone;
        }
    }
}
