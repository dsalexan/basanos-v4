using System;
using Basanos.Utilities.Planet;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Per-cell material data for physics and visualization.
    /// Contains geological properties and derived material properties.
    /// Cell identity is determined by the access index, not stored here.
    /// All default values are sourced from TectonicReference (scientific literature).
    /// </summary>
    [Serializable]
    public struct MaterialData {
        
        #region Debug Properties

        public Color Color;
        
        #endregion
        
        #region Geological Properties
        
        /// <summary>Base type of crust: Oceanic or Continental.</summary>
        public CrustalBasementType CrustalBasement;
        
        /// <summary>Sub-classification for continental crust (Craton, Orogen, Generic). Only meaningful for Continental basement.</summary>
        public ContinentalKind ContinentalKind;
        
        /// <summary>Crustal thickness in km (typical: 35km continental, 7km oceanic).</summary>
        public float CrustThickness;
        
        /// <summary>
        /// Rigid upper mantle thickness in km.
        /// Lithosphere thickness = CrustThickness + RigidUpperMantleThickness.
        /// </summary>
        public float RigidUpperMantleThickness;
        
        /// <summary>
        /// Age of oceanic crust in distance units from source ridge.
        /// 0 for ridge-adjacent cells, -1 for non-oceanic cells.
        /// </summary>
        public float OceanAge;
        
        #endregion
        
        #region Computed Properties
        
        /// <summary>
        /// Gets the total lithosphere thickness (crust + rigid upper mantle).
        /// </summary>
        public float LithosphereThickness => CrustThickness + RigidUpperMantleThickness;
        
        /// <summary>
        /// Returns true if this is oceanic crust.
        /// </summary>
        public bool IsOceanic => CrustalBasement == CrustalBasementType.Oceanic;
        
        /// <summary>
        /// Returns true if this is continental crust.
        /// </summary>
        public bool IsContinental => CrustalBasement == CrustalBasementType.Continental;
        
        /// <summary>
        /// Returns true if this is cratonic (stable continental core).
        /// </summary>
        public bool IsCraton => CrustalBasement == CrustalBasementType.Continental && ContinentalKind == ContinentalKind.Craton;

        /// <summary>
        /// Returns true if this is orogenic continental crust.
        /// </summary>
        public bool IsOrogen => CrustalBasement == CrustalBasementType.Continental && ContinentalKind == ContinentalKind.Orogen;

        /// <summary>
        /// Returns true when an oceanic-age value is available in the repository's current age units.
        /// </summary>
        public bool HasOceanicAge => IsOceanic && OceanAge >= 0f;
        
        #endregion
        
        #region Material Properties (for Physics)

        /// <summary>
        /// Moho/lithosphere temperature in °C. Controls ductile creep rate.
        /// Typical range: 300°C (cold craton) to 900°C (hot rift).
        /// </summary>
        public float Temperature;
        
        /// <summary>
        /// Bulk water content in ppm H2O. Controls creep enhancement.
        /// Typical range: 20 ppm (dry craton) to 500+ ppm (wet wedge).
        /// </summary>
        public float Hydration;
        
        /// <summary>
        /// Geothermal gradient in °C/km. Controls brittle-ductile transition depth.
        /// Typical range: 15 °C/km (cold craton) to 35 °C/km (hot orogen).
        /// </summary>
        public float GeothermalGradient;
        
        /// <summary>
        /// Pore pressure ratio λ = Pf/σv. Controls effective normal stress for brittle failure.
        /// Range: 0-0.4 (dry/hydrostatic) to 0.7-0.9 (overpressured/weak).
        /// </summary>
        public float PorePressureRatio;
        
        /// <summary>
        /// Computed mobility from temperature and hydration using Arrhenius-style formula.
        /// Mobility = M0 * exp((T-Tref)/Tscale) * (H/Href)^r, clamped for stability.
        /// </summary>
        public float Mobility => ComputeMobility(Temperature, Hydration);
        
        /// <summary>
        /// Opening Tensile strength (T0) in MPa. Higher = harder to rift/extend.
        /// Used in rift failure criterion.
        /// </summary>
        public float OpeningTensileStrength;
        
        /// <summary>
        /// Compressive yield threshold (C0) in MPa computed from mini YSE.
        /// C0 = min(σ_brittle, σ_ductile) at the brittle-ductile transition depth.
        /// Higher = harder to thrust/pile up. Used in thrust/shortening failure criterion.
        /// </summary>
        public float CompressYieldThreshold => ComputeCompressYieldThreshold(
            GeothermalGradient, Temperature, PorePressureRatio, FrictionCoefficient);
        
        /// <summary>
        /// Cohesion (c) in MPa. Higher = harder to shear without normal stress.
        /// Used in Mohr-Coulomb shear criterion.
        /// </summary>
        public float Cohesion;
        
        /// <summary>
        /// Friction coefficient (mu ~= tan(phi)).
        /// Used in Mohr-Coulomb shear criterion: tau = c + mu * sigma_n.
        /// </summary>
        public float FrictionCoefficient;
        
        /// <summary>
        /// Normalized sediment cover thickness (0 = none, 1 = max).
        /// Sediment weakens tensile and shear strength.
        /// </summary>
        public float SedimentThickness;
        
        /// <summary>
        /// Normal stiffness coefficient (nk) in Pa/m. Converts normal strain rate into stress proxy.
        /// </summary>
        public float NormalStiffness;
        
        /// <summary>
        /// Tangential stiffness coefficient (tk) in Pa/m. Converts shear strain rate into stress proxy.
        /// </summary>
        public float TangentialStiffness;
        
        #endregion
        
        #region Factory Methods
        
        /// <summary>
        /// Creates a MaterialData with defaults for the given crustal basement type and kind.
        /// All values are derived from TectonicReference (scientific literature).
        /// </summary>
        public static MaterialData CreateDefault(CrustalBasementType crustalBasement, ContinentalKind kind = ContinentalKind.Generic) {
            return crustalBasement switch {
                CrustalBasementType.Oceanic => CreateOceanic(),
                CrustalBasementType.Continental => kind switch {
                    ContinentalKind.Craton => CreateCraton(),
                    ContinentalKind.Orogen => CreateOrogen(),
                    _ => CreateContinental()
                },
                _ => CreateOceanic()
            };
        }
        
        /// <summary>
        /// Creates a MaterialData for cratonic (ancient, stable) continental crust.
        /// </summary>
        public static MaterialData CreateCraton() {
            return new MaterialData {
                CrustalBasement = CrustalBasementType.Continental,
                ContinentalKind = ContinentalKind.Craton,
                // ShieldCrustThickness.Max = 45 km (thick cratonic crust)
                CrustThickness = Tectonics.ShieldCrustThickness.Max,
                // CratonLithosphereThickness.Mid (200 km) - ShieldCrustThickness.Max (45 km) = 155 km
                RigidUpperMantleThickness = Tectonics.CratonLithosphereThickness.Mid - Tectonics.ShieldCrustThickness.Max,
                OceanAge = -1,
                // Cold cratonic Moho ~400°C (mid-range of Archean craton)
                Temperature = Tectonics.CratonMohoTemperature.Mid,
                // Very dry cratonic mantle ~20 ppm H2O
                Hydration = Tectonics.CratonHydration,
                // Cold craton: low geothermal gradient (15-20 °C/km)
                GeothermalGradient = Tectonics.GeothermalGradientCraton.Mid,
                // Dry craton: low pore pressure (below hydrostatic)
                PorePressureRatio = 0.3f,
                // Intact rock tensile strength for cold, stable cratons
                OpeningTensileStrength = Tectonics.TensileStrengthLabIntact,
                // Stagnant-lid threshold cohesion for stable cratons
                Cohesion = Tectonics.CohesionStagnantLidThreshold,
                FrictionCoefficient = Tectonics.ByerleeFrictionCoefficient,
                SedimentThickness = 0f,
                // Cratons at top of stiffness range
                NormalStiffness = Tectonics.NormalStiffnessTypical,
                TangentialStiffness = Tectonics.NormalStiffnessTypical.Value * 0.7f
            };
        }
        
        /// <summary>
        /// Creates a MaterialData for generic continental crust.
        /// </summary>
        public static MaterialData CreateContinental() {
            return new MaterialData {
                CrustalBasement = CrustalBasementType.Continental,
                ContinentalKind = ContinentalKind.Generic,
                // ContinentalCrustAverage.Mid = 37.5 km
                CrustThickness = Tectonics.ContinentalCrustAverage.Mid,
                // PhanerozoicLithosphereThickness.Mid (120 km) - ContinentalCrustAverage.Mid (37.5 km) = 82.5 km
                RigidUpperMantleThickness = Tectonics.PhanerozoicLithosphereThickness.Mid - Tectonics.ContinentalCrustAverage.Mid,
                OceanAge = -1,
                // Continental Moho ~600°C (mid-range of Meso-Neoproterozoic)
                Temperature = Tectonics.ContinentalMohoTemperature.Mid,
                // Moderate continental hydration ~100 ppm H2O
                Hydration = Tectonics.ContinentalHydration,
                // Continental: moderate geothermal gradient (20-25 °C/km)
                GeothermalGradient = Tectonics.GeothermalGradientContinental.Mid,
                // Hydrostatic pore pressure
                PorePressureRatio = Tectonics.PorePressureRatioHydrostatic,
                // Mid-range field tensile strength
                OpeningTensileStrength = (Tectonics.TensileStrengthField.Value + Tectonics.TensileStrengthLabIntact.Value) * 0.5f,
                // Model example cohesion for moderate lithosphere
                Cohesion = Tectonics.CohesionModelExample,
                FrictionCoefficient = Tectonics.ByerleeFrictionCoefficient,
                SedimentThickness = 0f,
                // Continental at mid-range stiffness
                NormalStiffness = Tectonics.StiffnessOrderOfMagnitude.Mid,
                TangentialStiffness = Tectonics.StiffnessOrderOfMagnitude.Mid * 0.7f
            };
        }
        
        /// <summary>
        /// Creates a MaterialData for oceanic crust.
        /// </summary>
        public static MaterialData CreateOceanic() {
            return new MaterialData {
                CrustalBasement = CrustalBasementType.Oceanic,
                ContinentalKind = ContinentalKind.Generic, // Not applicable but needs a value
                // OceanicCrustAverage = 7 km
                CrustThickness = Tectonics.OceanicCrustAverage,
                // OceanicLithosphereMaxThickness.Mid (110 km) - OceanicCrustAverage (7 km) = 103 km for mature oceanic
                // But young oceanic is thinner; use ~73 km as typical (80 km lithosphere - 7 km crust)
                RigidUpperMantleThickness = 73f,
                OceanAge = -1,
                // Young oceanic Moho ~600°C (moderately warm near ridge)
                Temperature = Tectonics.OceanicMohoTemperature,
                // Oceanic hydration ~150 ppm H2O (MORB-source typical)
                Hydration = Tectonics.OceanicHydration,
                // Oceanic: moderate-high geothermal gradient (20-30 °C/km)
                GeothermalGradient = Tectonics.GeothermalGradientOceanic.Mid,
                // Moderate pore pressure (slightly above hydrostatic)
                PorePressureRatio = 0.45f,
                // Field-scale tensile strength for fractured oceanic crust
                OpeningTensileStrength = Tectonics.TensileStrengthField,
                // Simulation range minimum cohesion
                Cohesion = Tectonics.CohesionSimulation.Min,
                FrictionCoefficient = Tectonics.ByerleeFrictionCoefficient,
                SedimentThickness = 0f,
                // Oceanic at lower end of stiffness range
                NormalStiffness = Tectonics.StiffnessOrderOfMagnitude.Lerp(0.4f),
                TangentialStiffness = Tectonics.StiffnessOrderOfMagnitude.Lerp(0.3f)
            };
        }
        
        /// <summary>
        /// Creates a MaterialData with orogenic (mountain belt) properties.
        /// Orogens are thermally weakened with thickened crust.
        /// </summary>
        public static MaterialData CreateOrogen() {
            return new MaterialData {
                CrustalBasement = CrustalBasementType.Continental,
                ContinentalKind = ContinentalKind.Orogen,
                // ContinentalCrustMountainBelt = 70 km for collision zones, use ~50 km for typical orogens
                CrustThickness = (Tectonics.ContinentalCrustMountainBelt.Value + Tectonics.ContinentalCrustAverage.Mid) * 0.5f,
                // Thermally thinned lithosphere (~100 km) minus thickened crust (~50 km) = ~50 km
                RigidUpperMantleThickness = 50f,
                OceanAge = -1,
                // Hot orogenic Moho ~750°C (thermally weakened)
                Temperature = Tectonics.OrogenMohoTemperature,
                // Hydrated orogenic lithosphere ~400 ppm H2O (wedge influence)
                Hydration = Tectonics.OrogenHydration,
                // Hot orogen: high geothermal gradient (25-35 °C/km)
                GeothermalGradient = Tectonics.GeothermalGradientOrogen.Mid,
                // High pore pressure in deformed/overpressured orogen
                PorePressureRatio = 0.7f,
                // Fractured/weak tensile strength for deformed orogens
                OpeningTensileStrength = Tectonics.TensileStrengthFractured.Value + 1f,
                // Weak lithosphere threshold cohesion
                Cohesion = Tectonics.CohesionSimulation.Min,
                FrictionCoefficient = Tectonics.ByerleeFrictionCoefficient,
                SedimentThickness = 0f,
                // Lower stiffness for thermally weakened lithosphere
                NormalStiffness = Tectonics.StiffnessOrderOfMagnitude.Min * 3f,
                TangentialStiffness = Tectonics.StiffnessOrderOfMagnitude.Min * 2f
            };
        }
        
        /// <summary>
        /// Modulates material properties based on thickness and oceanic age.
        /// Call after setting geological properties to derive physics properties.
        /// </summary>
        public void ApplyThicknessModifiers() {
            float thicknessModifier = CrustThickness switch {
                <= 10f => 0.7f,
                <= 20f => 0.85f,
                <= 35f => 1.0f,
                <= 45f => 1.15f,
                _ => 1.3f
            };
            
            OpeningTensileStrength *= thicknessModifier;
            Cohesion *= thicknessModifier;
            NormalStiffness *= thicknessModifier;
            TangentialStiffness *= thicknessModifier;
            
            // Oceanic age affects properties (older = cooler = stiffer)
            if (IsOceanic && OceanAge > 0) {
                float ageFactor = Math.Min(OceanAge / 100f, 1f);
                NormalStiffness *= 1f + 0.3f * ageFactor;
                TangentialStiffness *= 1f + 0.3f * ageFactor;
                // Older oceanic lithosphere is cooler (less mobile)
                Temperature -= 50f * ageFactor;
            }
        }
        
        /// <summary>
        /// Computes mobility from temperature and hydration inputs using Arrhenius-style formula.
        /// Mobility = M0 * exp((T-Tref)/Tscale) * (H/Href)^r, clamped for solver stability.
        /// </summary>
        /// <param name="temperature">Moho/lithosphere temperature in °C.</param>
        /// <param name="hydration">Bulk water content in ppm H2O.</param>
        /// <returns>Computed mobility value, clamped to stable range.</returns>
        public static float ComputeMobility(float temperature, float hydration) {
            float tRef = Tectonics.MobilityReferenceTemperature;
            float tScale = Tectonics.MobilityTemperatureScale;
            float hRef = Tectonics.MobilityReferenceHydration;
            float r = Tectonics.MobilityHydrationExponent;
            float m0 = Tectonics.MobilityBaseFactor;
            
            float tempFactor = (float)Math.Exp((temperature - tRef) / tScale);
            float hydrationFactor = (float)Math.Pow(Math.Max(hydration, 1f) / hRef, r);
            float mobility = m0 * tempFactor * hydrationFactor;
            
            return Math.Clamp(mobility, Tectonics.MobilityClamp.Min, Tectonics.MobilityClamp.Max);
        }
        
        /// <summary>
        /// Computes the brittle-ductile transition depth in km from geothermal gradient.
        /// z_BDT = T_BDT / geothermalGradient
        /// </summary>
        /// <param name="geothermGradient">Geothermal gradient in °C/km.</param>
        /// <param name="bdtTemperature">BDT temperature in °C (default: 350°C for quartz).</param>
        /// <returns>BDT depth in km.</returns>
        public static float ComputeBDTDepth(float geothermGradient, float bdtTemperature = 350f) {
            return bdtTemperature / Math.Max(geothermGradient, 1f);
        }
        
        /// <summary>
        /// Computes brittle frictional strength at depth using Byerlee's law with effective stress.
        /// σ_brittle = K × μ × (1-λ) × ρ × g × z
        /// </summary>
        /// <param name="depthKm">Depth in km.</param>
        /// <param name="porePressureRatio">Pore pressure ratio λ (0-1).</param>
        /// <param name="frictionCoef">Friction coefficient μ.</param>
        /// <returns>Brittle strength in MPa.</returns>
        public static float ComputeBrittleStrength(float depthKm, float porePressureRatio, float frictionCoef) {
            float density = Tectonics.CrustalDensity.Mid; // kg/m³
            const float g = 9.81f; // m/s²
            float K = Tectonics.YSEGeometryFactor.Mid; // geometry factor
            
            float depthM = depthKm * 1000f;
            float sigma_v = density * g * depthM; // Pa
            float sigma_brittle = K * frictionCoef * (1f - porePressureRatio) * sigma_v;
            return sigma_brittle / 1e6f; // Convert to MPa
        }
        
        /// <summary>
        /// Computes ductile strength cap near the BDT.
        /// Uses clamped value from piezometry-based estimates, scaled by temperature.
        /// Hotter = weaker ductile flow.
        /// </summary>
        /// <param name="temperature">Moho/lithosphere temperature in °C.</param>
        /// <returns>Ductile strength in MPa.</returns>
        public static float ComputeDuctileStrength(float temperature) {
            float ductileCap = Tectonics.DuctileStrengthCap.Mid;
            // Hotter = weaker ductile. Scale between 0.6-1.0 based on temperature.
            // Reference: 400°C (cool) → factor 1.0, 800°C (hot) → factor 0.6
            float tempFactor = 1f - 0.4f * Math.Clamp((temperature - 400f) / 400f, 0f, 1f);
            return ductileCap * tempFactor;
        }
        
        /// <summary>
        /// Computes CompressYieldThreshold as min(σ_brittle, σ_ductile) at BDT depth.
        /// This is the mini yield-strength envelope (YSE) approach.
        /// </summary>
        /// <param name="geotherm">Geothermal gradient in °C/km.</param>
        /// <param name="temperature">Moho/lithosphere temperature in °C.</param>
        /// <param name="porePressureRatio">Pore pressure ratio λ (0-1).</param>
        /// <param name="frictionCoef">Friction coefficient μ.</param>
        /// <returns>Compressive yield threshold in MPa.</returns>
        public static float ComputeCompressYieldThreshold(
            float geotherm, float temperature, float porePressureRatio, float frictionCoef) {
            
            // Guard against uninitialized data (all zeros)
            if (geotherm <= 0f || frictionCoef <= 0f) {
                return 50f; // Fallback to moderate value
            }
            
            float bdtDepth = ComputeBDTDepth(geotherm);
            float brittle = ComputeBrittleStrength(bdtDepth, porePressureRatio, frictionCoef);
            float ductile = ComputeDuctileStrength(temperature);
            
            // Clamp to reasonable range (50-1200 MPa)
            return Math.Clamp(Math.Min(brittle, ductile), 50f, 1200f);
        }
        
        #endregion
    }
}
