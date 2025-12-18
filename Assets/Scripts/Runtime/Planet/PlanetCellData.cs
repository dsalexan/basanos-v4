using System;

namespace Basanos.Runtime.Planet {
    #region Enums
    
    /// <summary>
    /// Classification of crustal basement type.
    /// </summary>
    public enum BasementType : byte {
        /// <summary>Oceanic crust - denser, thinner, younger.</summary>
        Oceanic = 0,
        /// <summary>Continental crust - lighter, thicker, older.</summary>
        Continental = 1
    }
    
    /// <summary>
    /// Sub-classification for continental crust types.
    /// Only meaningful when BasementType is Continental.
    /// </summary>
    public enum ContinentalKind : byte {
        /// <summary>Generic continental crust with moderate properties.</summary>
        Generic = 0,
        /// <summary>Cratonic crust - ancient, cold, strong, low mobility.</summary>
        Craton = 1,
        /// <summary>Orogenic crust - hot, weak, high mobility (mountain belts).</summary>
        Orogen = 2
    }
    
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
        
        #region Tectonic Material Classification
        
        /// <summary>
        /// Classification of crustal basement (Oceanic or Continental).
        /// </summary>
        public BasementType Basement;
        
        /// <summary>
        /// Sub-classification for continental crust (Craton, Orogen, Generic).
        /// Only meaningful when Basement is Continental.
        /// </summary>
        public ContinentalKind ContinentalKind;
        
        /// <summary>
        /// Normalized sediment cover thickness (0 = none, 1 = max).
        /// Sediment weakens tensile and shear strength.
        /// </summary>
        public float SedimentThickness;
        
        /// <summary>
        /// Normalized age for oceanic crust (0 = young/ridge, 1 = old).
        /// Young oceanic crust is hotter and weaker.
        /// Only meaningful when Basement is Oceanic.
        /// </summary>
        public float OceanicAge;
        
        #endregion
        
        #region Tectonic Strength Parameters
        
        /// <summary>
        /// Tensile strength (T0). Higher = harder to rift/extend.
        /// Used in rift failure criterion.
        /// </summary>
        public float TensileStrength;
        
        /// <summary>
        /// Cohesion (c). Higher = harder to shear without normal stress.
        /// Used in Mohr-Coulomb shear criterion.
        /// </summary>
        public float Cohesion;
        
        /// <summary>
        /// Friction coefficient (mu = tan(phi)).
        /// Used in Mohr-Coulomb shear criterion: tau = c + mu * sigma_n.
        /// </summary>
        public float FrictionCoeff;
        
        /// <summary>
        /// Compressive yield threshold (C0). Higher = harder to thrust/pile up.
        /// Used in thrust/shortening failure criterion.
        /// </summary>
        public float CompressYield;
        
        #endregion
        
        #region Tectonic Kinematics
        
        /// <summary>
        /// Mobility parameter. Multiplier from force-like field to velocity.
        /// Low mobility = sluggish (cratons), high mobility = responsive (orogens).
        /// </summary>
        public float Mobility;
        
        /// <summary>
        /// Density proxy for subduction preference.
        /// Continental (light) less than Oceanic (heavy).
        /// Used to determine which plate subducts at convergent boundaries.
        /// </summary>
        public float DensityProxy;
        
        #endregion
        
        #region Constructors
        
        /// <summary>
        /// Creates a PlanetCellData with basic values (backward compatible).
        /// Tectonic parameters are set to defaults.
        /// </summary>
        public PlanetCellData(double stiffness, double thickness) {
            Stiffness = stiffness;
            Thickness = thickness;
            
            // Default tectonic classification
            Basement = BasementType.Oceanic;
            ContinentalKind = ContinentalKind.Generic;
            SedimentThickness = 0f;
            OceanicAge = 0.5f;
            
            // Default strength parameters (oceanic defaults)
            TensileStrength = DefaultOceanicTensileStrength;
            Cohesion = DefaultOceanicCohesion;
            FrictionCoeff = DefaultFrictionCoeff;
            CompressYield = DefaultCompressYield;
            
            // Default kinematics
            Mobility = DefaultOceanicMobility;
            DensityProxy = DefaultOceanicDensity;
        }
        
        /// <summary>
        /// Creates a PlanetCellData with full tectonic parameters.
        /// </summary>
        public PlanetCellData(
            double stiffness, double thickness,
            BasementType basement, ContinentalKind continentalKind,
            float sedimentThickness, float oceanicAge,
            float tensileStrength, float cohesion, float frictionCoeff, float compressYield,
            float mobility, float densityProxy) {
            
            Stiffness = stiffness;
            Thickness = thickness;
            Basement = basement;
            ContinentalKind = continentalKind;
            SedimentThickness = sedimentThickness;
            OceanicAge = oceanicAge;
            TensileStrength = tensileStrength;
            Cohesion = cohesion;
            FrictionCoeff = frictionCoeff;
            CompressYield = compressYield;
            Mobility = mobility;
            DensityProxy = densityProxy;
        }
        
        #endregion
        
        #region Static Defaults - Stiffness
        
        /// <summary>Default stiffness for oceanic crust (more deformable).</summary>
        public const double DefaultOceanicStiffness = 1.0;
        
        /// <summary>Default stiffness for continental crust (moderately stiff).</summary>
        public const double DefaultContinentalStiffness = 2.0;
        
        /// <summary>Default stiffness for cratons (very stiff / nearly rigid).</summary>
        public const double DefaultCratonStiffness = 10.0;
        
        #endregion
        
        #region Static Defaults - Tectonic Strength
        
        /// <summary>Default tensile strength for oceanic crust.</summary>
        public const float DefaultOceanicTensileStrength = 0.5f;
        
        /// <summary>Default tensile strength for continental crust.</summary>
        public const float DefaultContinentalTensileStrength = 1.0f;
        
        /// <summary>Default tensile strength for cratons.</summary>
        public const float DefaultCratonTensileStrength = 2.0f;
        
        /// <summary>Default cohesion for oceanic crust.</summary>
        public const float DefaultOceanicCohesion = 0.4f;
        
        /// <summary>Default cohesion for continental crust.</summary>
        public const float DefaultContinentalCohesion = 1.0f;
        
        /// <summary>Default cohesion for cratons.</summary>
        public const float DefaultCratonCohesion = 1.5f;
        
        /// <summary>Default friction coefficient (applies to all types).</summary>
        public const float DefaultFrictionCoeff = 0.6f;
        
        /// <summary>Default compressive yield threshold.</summary>
        public const float DefaultCompressYield = 2.0f;
        
        #endregion
        
        #region Static Defaults - Mobility and Density
        
        /// <summary>Default mobility for oceanic crust (high).</summary>
        public const float DefaultOceanicMobility = 1.2f;
        
        /// <summary>Default mobility for continental crust (moderate).</summary>
        public const float DefaultContinentalMobility = 0.7f;
        
        /// <summary>Default mobility for cratons (low).</summary>
        public const float DefaultCratonMobility = 0.3f;
        
        /// <summary>Default mobility for orogens (high).</summary>
        public const float DefaultOrogenMobility = 1.5f;
        
        /// <summary>Default density proxy for oceanic crust (heavy).</summary>
        public const float DefaultOceanicDensity = 1.0f;
        
        /// <summary>Default density proxy for continental crust (light).</summary>
        public const float DefaultContinentalDensity = 0.7f;
        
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
        
        /// <summary>
        /// Creates a PlanetCellData with defaults for the given basement type.
        /// </summary>
        public static PlanetCellData CreateDefault(BasementType basement, ContinentalKind kind = ContinentalKind.Generic) {
            return basement switch {
                BasementType.Oceanic => new PlanetCellData(
                    DefaultOceanicStiffness, 1.0,
                    BasementType.Oceanic, ContinentalKind.Generic,
                    0f, 0.5f,
                    DefaultOceanicTensileStrength, DefaultOceanicCohesion, DefaultFrictionCoeff, DefaultCompressYield,
                    DefaultOceanicMobility, DefaultOceanicDensity),
                    
                BasementType.Continental => kind switch {
                    ContinentalKind.Craton => new PlanetCellData(
                        DefaultCratonStiffness, 1.0,
                        BasementType.Continental, ContinentalKind.Craton,
                        0f, 0f,
                        DefaultCratonTensileStrength, DefaultCratonCohesion, DefaultFrictionCoeff, DefaultCompressYield,
                        DefaultCratonMobility, DefaultContinentalDensity),
                        
                    ContinentalKind.Orogen => new PlanetCellData(
                        DefaultContinentalStiffness * 0.5, 1.0,
                        BasementType.Continental, ContinentalKind.Orogen,
                        0f, 0f,
                        DefaultContinentalTensileStrength * 0.6f, DefaultContinentalCohesion * 0.5f, DefaultFrictionCoeff * 0.8f, DefaultCompressYield,
                        DefaultOrogenMobility, DefaultContinentalDensity),
                        
                    _ => new PlanetCellData(
                        DefaultContinentalStiffness, 1.0,
                        BasementType.Continental, ContinentalKind.Generic,
                        0f, 0f,
                        DefaultContinentalTensileStrength, DefaultContinentalCohesion, DefaultFrictionCoeff, DefaultCompressYield,
                        DefaultContinentalMobility, DefaultContinentalDensity)
                },
                _ => new PlanetCellData(DefaultOceanicStiffness, 1.0)
            };
        }
        
        #endregion
    }
    
    #endregion
}
