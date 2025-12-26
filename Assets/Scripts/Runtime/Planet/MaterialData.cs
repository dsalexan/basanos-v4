using System;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Comprehensive data for a single planetary cell.
    /// Contains material properties, terrain information, and ecological data.
    /// This is the primary data structure for per-cell planetary information.
    /// -
    /// TODO: This SHOULD be derived, per-cell, from feature right?
    /// </summary>
    [Serializable]
    public struct MaterialData {

        /// <summary>
        /// Mobility parameter. Multiplier from force-like field to velocity.
        /// Low mobility = sluggish (cratons), high mobility = responsive (orogens).
        /// Maps force -> desired velocity.
        /// </summary>
        public float Mobility;
        
        /// <summary>
        /// Opening Tensile strength (T0). Higher = harder to rift/extend.
        /// Used in rift failure criterion.
        /// </summary>
        public float OpeningTensileStrength;
        
        /// <summary>
        /// Compressive yield threshold (C0). Higher = harder to thrust/pile up.
        /// Used in thrust/shortening failure criterion.
        /// </summary>
        public float CompressYieldThreshold;
        
        /// <summary>
        /// Cohesion (c). Higher = harder to shear without normal stress.
        /// - If the interface is being clamped/squeezed shut, normal stress is high (compressive).
        /// - If the interface is being pulled apart, normal stress is tensile (negative under “compression-positive” convention).
        /// Imagine an axis between two cells. The TANGENT walks along the line (parallel), while the NORMAL steps across the line (perpendicular).
        /// Used in Mohr-Coulomb shear criterion.
        /// </summary>
        public float Cohesion;
        
        /// <summary>
        /// Friction coefficient (mu ~= tan(phi)). μ
        /// Ratio of the frictional force between two surfaces to the normal force pressing them together.
        /// Calculated as: μ = F / N, where F is the frictional force and N is the normal force.
        /// Used in Mohr-Coulomb shear criterion: tau = c + mu * sigma_n.
        /// </summary>
        public float FrictionCoefficient;
        
        /// <summary>
        /// Normalized sediment cover thickness (0 = none, 1 = max).
        /// Sediment weakens tensile and shear strength.
        /// </summary>
        public float SedimentThickness;
        
        /// <summary>
        /// Normal stiffness coefficient (nk). Converts normal strain rate into stress proxy.
        /// Higher values make the material react more strongly to divergence/convergence.
        /// Stiffness is the extent to which an object resists deformation in response to an applied force.
        /// k = F / δ, where δ is is the displacement produced by the force along the same degree of freedom
        /// (for instance, the change in length of a stretched spring) 
        /// </summary>
        public float NormalStiffness;
        
        /// <summary>
        /// Tangential stiffness coefficient (tk). Converts shear strain rate into stress proxy.
        /// Higher values make the material react more strongly to lateral sliding.
        /// </summary>
        public float TangentialStiffness;
        
        #region Defaults
        
        #region Mobility
        
        /// <summary>Default mobility for oceanic crust (high).</summary>
        public const float DefaultOceanicMobility = 1.2f;
        
        /// <summary>Default mobility for continental crust (moderate).</summary>
        public const float DefaultContinentalMobility = 0.7f;
        
        /// <summary>Default mobility for cratons (low).</summary>
        public const float DefaultCratonMobility = 0.3f;
        
        /// <summary>Default mobility for orogens (high).</summary>
        public const float DefaultOrogenMobility = 1.5f;
        
        #endregion
        
        #region Tensile Strength
        
        /// <summary>Default tensile strength for oceanic crust.</summary>
        public const float DefaultOceanicTensileStrength = 0.5f;
        
        /// <summary>Default tensile strength for continental crust.</summary>
        public const float DefaultContinentalTensileStrength = 1.0f;
        
        /// <summary>Default tensile strength for cratons.</summary>
        public const float DefaultCratonTensileStrength = 2.0f;
        
        #endregion
        
        #region Compressive Yield Threshold
        
        /// <summary>Default compressive yield threshold.</summary>
        public const float DefaultCompressYield = 2.0f;
        
        #endregion
        
        #region Cohesion
        
        /// <summary>Default cohesion for oceanic crust.</summary>
        public const float DefaultOceanicCohesion = 0.4f;
        
        /// <summary>Default cohesion for continental crust.</summary>
        public const float DefaultContinentalCohesion = 1.0f;
        
        /// <summary>Default cohesion for cratons.</summary>
        public const float DefaultCratonCohesion = 1.5f;
        
        #endregion
        
        #region Friction Coefficient
        
        /// <summary>Default friction coefficient (applies to all types).</summary>
        public const float DefaultFrictionCoeff = 0.6f;
        
        #endregion
        
        #region Stiffness
        
        /// <summary>Default normal stiffness (uniform baseline).</summary>
        public const float DefaultNormalStiffness = 1.0f;
        
        /// <summary>Default tangential stiffness (uniform baseline).</summary>
        public const float DefaultTangentialStiffness = 1.0f;
        
        /// <summary>Normal stiffness for cratons (stiffer, more rigid).</summary>
        public const float DefaultCratonNormalStiffness = 1.5f;
        
        /// <summary>Tangential stiffness for cratons (stiffer).</summary>
        public const float DefaultCratonTangentialStiffness = 1.5f;
        
        /// <summary>Normal stiffness for orogens (softer, more ductile).</summary>
        public const float DefaultOrogenNormalStiffness = 0.7f;
        
        /// <summary>Tangential stiffness for orogens (softer).</summary>
        public const float DefaultOrogenTangentialStiffness = 0.7f;
        
        #endregion
        
        #endregion
        
        #region Conversion
        
        /// <summary>
        /// Creates a PlanetCellData with defaults for the given basement type.
        /// </summary>
        public static MaterialData CreateDefault(CrustalBasementType crustalBasement, ContinentalKind kind = ContinentalKind.Generic) {
            return crustalBasement switch {
                CrustalBasementType.Oceanic => new MaterialData() {
                    Mobility = DefaultOceanicMobility,
                    OpeningTensileStrength = DefaultOceanicTensileStrength,
                    CompressYieldThreshold = DefaultCompressYield,
                    Cohesion = DefaultOceanicCohesion,
                    FrictionCoefficient = DefaultFrictionCoeff,
                    SedimentThickness = 0f,
                    NormalStiffness = DefaultNormalStiffness,
                    TangentialStiffness = DefaultTangentialStiffness
                },
                
                CrustalBasementType.Continental => kind switch {
                    ContinentalKind.Craton => new MaterialData() {
                        Mobility = DefaultCratonMobility,
                        OpeningTensileStrength = DefaultCratonTensileStrength,
                        CompressYieldThreshold = DefaultCompressYield,
                        Cohesion = DefaultCratonCohesion,
                        FrictionCoefficient = DefaultFrictionCoeff,
                        SedimentThickness = 0f,
                        NormalStiffness = DefaultCratonNormalStiffness,
                        TangentialStiffness = DefaultCratonTangentialStiffness
                    },
                    
                    ContinentalKind.Orogen => new MaterialData() {
                        Mobility = DefaultOrogenMobility,
                        OpeningTensileStrength = DefaultContinentalTensileStrength * 0.6f,
                        CompressYieldThreshold = DefaultCompressYield,
                        Cohesion = DefaultContinentalCohesion * 0.5f,
                        FrictionCoefficient = DefaultFrictionCoeff * 0.8f,
                        NormalStiffness = DefaultOrogenNormalStiffness,
                        TangentialStiffness = DefaultOrogenTangentialStiffness
                    },
                    
                    _ => new MaterialData() {
                        Mobility = DefaultContinentalMobility,
                        OpeningTensileStrength = DefaultContinentalTensileStrength,
                        CompressYieldThreshold = DefaultCompressYield,
                        Cohesion = DefaultContinentalCohesion,
                        FrictionCoefficient = DefaultFrictionCoeff,
                        NormalStiffness = DefaultNormalStiffness,
                        TangentialStiffness = DefaultTangentialStiffness
                    }
                }
            };
        }
        
        #endregion
    }
}
