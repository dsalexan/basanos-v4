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
        TrenchVelocityDriver,
        
        /// <summary>
        /// Kinematic driver that models subduction zone velocity field with
        /// two-sided convergence, rollback, and oblique shear components.
        /// Requires SubductionZoneDriverData.
        /// </summary>
        SubductionZoneDriver
        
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
                || type == FeatureType.TrenchVelocityDriver
                || type == FeatureType.SubductionZoneDriver;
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
    }
}
