using System;

namespace Basanos.Runtime.Planet {
    #region Enums
    #endregion
    
    #region PlanetCellData
    
    /// <summary>
    /// Comprehensive data for a single planetary cell.
    /// Contains material properties, terrain information, and ecological data.
    /// This is the primary data structure for per-cell planetary information.
    /// </summary>
    [Serializable]
    public struct PlanetCellData {
        #region Material Properties
        
        /// <summary>
        /// Stiffness (Young's modulus proxy) for this cell.
        /// Higher values mean stiffer material, used in spring constant calculation.
        /// Units are arbitrary but consistent across cells.
        /// </summary>
        public double Stiffness;
        
        /// <summary>
        /// Thickness of the cell layer (for plate-like modeling).
        /// Used in spring constant calculation: k = E * h / L.
        /// Default is 1.0.
        /// </summary>
        public double Thickness;
        
        #endregion
        
        #region Constructors
        
        /// <summary>
        /// Creates a PlanetCellData with specified values.
        /// </summary>
        public PlanetCellData(
            double stiffness,
            double thickness) {
            Stiffness = stiffness;
            Thickness = thickness;
        }
        
        #endregion
        
        #region Static Defaults
        
        /// <summary>Default stiffness for oceanic crust (more deformable).</summary>
        public const double DefaultOceanicStiffness = 1.0;
        
        /// <summary>Default stiffness for continental crust (moderately stiff).</summary>
        public const double DefaultContinentalStiffness = 2.0;
        
        /// <summary>Default stiffness for cratons (very stiff / nearly rigid).</summary>
        public const double DefaultCratonStiffness = 10.0;
        
        #endregion
        
        #region Conversion
        
        /// <summary>
        /// Gets stiffness based on FeatureType for compatibility with existing system.
        /// </summary>
        public static double GetDefaultStiffness(FeatureType type) {
            return type switch {
                FeatureType.Craton => DefaultCratonStiffness,
                FeatureType.ContinentalCrust => DefaultContinentalStiffness,
                FeatureType.OceanicCrust => DefaultOceanicStiffness,
                _ => DefaultContinentalStiffness
            };
        }
        
        #endregion
    }
    
    #endregion
}
