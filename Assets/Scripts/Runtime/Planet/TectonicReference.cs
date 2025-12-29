using System.Collections.Generic;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Static reference class containing scientific data about major tectonic features.
    /// All values are derived from geological and geophysical literature.
    /// Values are linked to their source references via ReferencedValue/ReferencedRange structs.
    /// </summary>
    public static class TectonicReference {
        
        #region Lithosphere Thickness (km)
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Continental Cratons
        // The oldest, stable cratonic lithosphere is extremely thick. Cold, rigid mantle
        // roots under cratons are critical in preserving ancient continents.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Typical cratonic lithosphere thickness range in km (150-250 km).
        /// </summary>
        public static readonly ReferencedRange CratonLithosphereThickness = new(
            150f, 250f,
            "typically on the order of 150–250 km",
            "Ref02"
        );
        
        /// <summary>
        /// Deep Archean craton root depth range in km (300-350 km).
        /// </summary>
        public static readonly ReferencedRange CratonDeepRoot = new(
            300f, 350f,
            "Archean craton roots can reach up to ~300–350 km in their deepest portions",
            "Ref03", "Ref04"
        );
        
        /// <summary>
        /// Younger Phanerozoic continental lithosphere thickness range in km (100-140 km).
        /// </summary>
        public static readonly ReferencedRange PhanerozoicLithosphereThickness = new(
            100f, 140f,
            "younger (Phanerozoic) continental lithosphere is often thinner (commonly ~100–140 km)",
            "Ref05"
        );
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Oceanic Lithosphere
        // New oceanic plates are born very thin at mid-ocean ridges and cool/thicken with age.
        // Oceanic plates never attain the extreme thickness of cratonic keels.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Oceanic lithosphere thickness at mid-ocean ridges (newborn crust) in km.
        /// </summary>
        public static readonly ReferencedValue<float> OceanicLithosphereAtRidge = new(
            7f,
            "effectively just the ~7 km crust",
            "Ref06"
        );
        
        /// <summary>
        /// Oceanic lithosphere maximum thickness at ~70-80 Ma in km (100-120 km).
        /// </summary>
        public static readonly ReferencedRange OceanicLithosphereMaxThickness = new(
            100f, 120f,
            "By ~70–80 million years old, reaches roughly 100–120 km",
            "Ref06"
        );
        
        /// <summary>
        /// Age in Ma when oceanic lithosphere reaches near-maximum thickness.
        /// </summary>
        public static readonly ReferencedValue<float> OceanicLithosphereMaturationAge = new(
            80f,
            "By ~70–80 million years old",
            "Ref06"
        );
        
        /// <summary>
        /// Oldest oceanic lithosphere age range in Ma (150-170 Ma).
        /// </summary>
        public static readonly ReferencedRange OldestOceanicLithosphereAge = new(
            150f, 170f,
            "oldest oceanic lithosphere (≈150–170 Ma)",
            "Ref06", "Ref07"
        );
        
        /// <summary>
        /// Oldest oceanic lithosphere typical thickness in km.
        /// </summary>
        public static readonly ReferencedValue<float> OldestOceanicLithosphereThicknessTypical = new(
            120f,
            "oldest oceanic lithosphere is typically ~120 km thick",
            "Ref06", "Ref07"
        );
        
        /// <summary>
        /// Oldest oceanic lithosphere maximum thickness in km (some references).
        /// </summary>
        public static readonly ReferencedValue<float> OldestOceanicLithosphereThicknessMax = new(
            140f,
            "some references say up to ~140 km",
            "Ref06", "Ref07"
        );
        
        /// <summary>
        /// Upper limit used in global models for oceanic lithosphere thickness in km.
        /// </summary>
        public static readonly ReferencedValue<float> OceanicLithosphereModelCap = new(
            100f,
            "An imposed ~100 km upper limit is often used in global models",
            "Ref01"
        );
        
        #endregion
        
        #region Crustal Thickness (km)
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Continental Crust
        // Averages about 35–40 km thick but varies widely depending on tectonic setting.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Average continental crustal thickness range in km (35-40 km).
        /// </summary>
        public static readonly ReferencedRange ContinentalCrustAverage = new(
            35f, 40f,
            "Averages about 35–40 km thick",
            "Ref08"
        );
        
        /// <summary>
        /// Thinned rift zone continental crust thickness in km.
        /// </summary>
        public static readonly ReferencedValue<float> ContinentalCrustRiftZone = new(
            25f,
            "ranges from ~25 km in thinned rift zones",
            "Ref08"
        );
        
        /// <summary>
        /// Mountain belt (collision zone) crustal thickness in km.
        /// </summary>
        public static readonly ReferencedValue<float> ContinentalCrustMountainBelt = new(
            70f,
            "up to ~70 km under the highest mountain belts",
            "Ref08"
        );
        
        /// <summary>
        /// Himalayan/Tibetan collision zone crustal thickness range in km (70-75 km).
        /// </summary>
        public static readonly ReferencedRange HimalayanCrustThickness = new(
            70f, 75f,
            "under the Himalayas/Tibet the crust is nearly 70–75 km thick – roughly twice the average",
            "Ref09"
        );
        
        /// <summary>
        /// Stable Precambrian shield (craton) crustal thickness range in km (30-45 km).
        /// </summary>
        public static readonly ReferencedRange ShieldCrustThickness = new(
            30f, 45f,
            "Stable Precambrian shield areas often have crust ~30–45 km thick",
            "Ref10"
        );
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Oceanic Crust
        // Much thinner and basaltic, fairly uniform except near volcanic plateaus.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Average oceanic crustal thickness in km.
        /// </summary>
        public static readonly ReferencedValue<float> OceanicCrustAverage = new(
            7f,
            "on average ~7 km thick",
            "Ref08"
        );
        
        /// <summary>
        /// Oceanic crustal thickness range in km (5-10 km).
        /// </summary>
        public static readonly ReferencedRange OceanicCrustRange = new(
            5f, 10f,
            "on average ~7 km thick (5–10 km range)",
            "Ref08"
        );
        
        /// <summary>
        /// Thinnest crust at mid-ocean ridges / localized settings in km.
        /// </summary>
        public static readonly ReferencedValue<float> ThinnestCrustLocalized = new(
            2f,
            "occasionally as thin as ~5 km or even ~2–4 km in localized settings",
            "Ref12"
        );
        
        #endregion
        
        #region Craton Geometry
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Cratons are the ancient cores of continents, collectively covering a large
        // portion of Earth's land. Individual cratons are enormous.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Percentage of continental landmass underlain by cratonic lithosphere.
        /// </summary>
        public static readonly ReferencedValue<float> CratonContinentalCoveragePercent = new(
            60f,
            "over 60% of Earth's continental landmass is underlain by cratonic lithosphere",
            "Ref13"
        );
        
        /// <summary>
        /// Approximate number of major Archean cratons globally (30-35).
        /// </summary>
        public static readonly ReferencedRangeInt MajorCratonCount = new(
            30, 35,
            "about 30–35 large Archean cratons around the globe",
            "Ref16"
        );
        
        /// <summary>
        /// Canadian Shield (Laurentian Craton) area in km².
        /// </summary>
        public static readonly ReferencedValue<float> CanadianShieldArea = new(
            8_000_000f,
            "spanning about 8 million km²",
            "Ref14"
        );
        
        /// <summary>
        /// West African Craton area in km².
        /// </summary>
        public static readonly ReferencedValue<float> WestAfricanCratonArea = new(
            4_500_000f,
            "covers roughly 4.5 million km²",
            "Ref15"
        );
        
        /// <summary>
        /// Typical large craton area order of magnitude in km².
        /// </summary>
        public static readonly ReferencedValue<float> TypicalLargeCratonArea = new(
            3_000_000f,
            "Many other cratons are on the order of a few million km²",
            "Ref14", "Ref15"
        );
        
        #endregion
        
        #region Mechanical Parameters
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Viscosity & Mobility
        // Cratonic lithosphere is extremely strong and viscous compared to normal plates.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Craton viscosity ratio vs asthenosphere (50-100× multiplier).
        /// </summary>
        public static readonly ReferencedRange CratonViscosityRatio = new(
            50f, 100f,
            "craton's mantle root may be taken as 50–100× more viscous than surrounding asthenosphere",
            "Ref18"
        );
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Tensile Strength (T₀)
        // Lab vs field values differ significantly due to fractures and heterogeneities.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Typical uniaxial tensile strength for intact rock (lab conditions) in MPa.
        /// </summary>
        public static readonly ReferencedValue<float> TensileStrengthLabIntact = new(
            10f,
            "typical uniaxial tensile strength ~10 MPa for competent intact rocks like granite",
            "Ref19", "Ref20"
        );
        
        /// <summary>
        /// Large-scale tensile strength in real crust (field conditions) in MPa.
        /// </summary>
        public static readonly ReferencedValue<float> TensileStrengthField = new(
            3f,
            "large-scale tensile strength is much lower – on the order of only a few MPa",
            "Ref21", "Ref22"
        );
        
        /// <summary>
        /// Effective tensile strength in rifted/fractured zones in MPa (near-zero once pre-cracked).
        /// </summary>
        public static readonly ReferencedValue<float> TensileStrengthFractured = new(
            0f,
            "pervasively fractured and easier to rupture under tension (effectively near-zero)",
            "Ref22"
        );
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Compressive Yield & Friction
        // Controlled by Byerlee's law. Friction coefficient ~0.6 for most crustal rocks.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Internal friction angle for most rocks in degrees (30°-35°).
        /// </summary>
        public static readonly ReferencedRange FrictionAngle = new(
            30f, 35f,
            "internal friction angle around 30°–35°",
            "Ref23"
        );
        
        /// <summary>
        /// Byerlee's law friction coefficient (μ ≈ tan(φ) ≈ 0.6).
        /// </summary>
        public static readonly ReferencedValue<float> ByerleeFrictionCoefficient = new(
            0.6f,
            "friction coefficient μ ≈ 0.6 (holds for a wide range of crustal rocks)",
            "Ref23"
        );
        
        /// <summary>
        /// Effective friction coefficient in ductile/weakened zones (0.1-0.3).
        /// </summary>
        public static readonly ReferencedRange EffectiveFrictionDuctile = new(
            0.1f, 0.3f,
            "effective μ of 0.1–0.3 might be used to simulate weakened fault zones or ductile creep",
            "Ref26"
        );
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Cohesion (c)
        // Rock's inherent shear strength at zero normal stress.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Cohesive strength for intact crustal rocks (lab) in MPa (5-30 MPa).
        /// </summary>
        public static readonly ReferencedRange CohesionLab = new(
            5f, 30f,
            "lab values ~5–30 MPa, granite ~20 MPa",
            "Ref22"
        );
        
        /// <summary>
        /// Typical cohesion for granite in MPa.
        /// </summary>
        public static readonly ReferencedValue<float> CohesionGranite = new(
            20f,
            "lab values ~5–30 MPa, granite ~20 MPa",
            "Ref22"
        );
        
        /// <summary>
        /// Nominal cohesion used in plate-tectonic simulations in MPa (5-20 MPa).
        /// </summary>
        public static readonly ReferencedRange CohesionSimulation = new(
            5f, 20f,
            "a nominal cohesion of ~5–20 MPa is often used",
            "Ref25"
        );
        
        /// <summary>
        /// Cohesion threshold for stagnant-lid behavior in MPa.
        /// </summary>
        public static readonly ReferencedValue<float> CohesionStagnantLidThreshold = new(
            20f,
            "raising cohesion above ~20 MPa can produce stagnant-lid behavior",
            "Ref24"
        );
        
        /// <summary>
        /// Cohesion threshold for weak, easily deformable lithosphere in MPa.
        /// </summary>
        public static readonly ReferencedValue<float> CohesionWeakLithosphereThreshold = new(
            10f,
            "cohesion less than 10 MPa yields a weak, easily deformable lithosphere",
            "Ref24"
        );
        
        /// <summary>
        /// Example model cohesion value in MPa.
        /// </summary>
        public static readonly ReferencedValue<float> CohesionModelExample = new(
            10f,
            "one mantle lithosphere model set cohesion ≈ 10 MPa",
            "Ref25"
        );
        
        /// <summary>
        /// Example model friction coefficient (accounting for high-temperature creep).
        /// </summary>
        public static readonly ReferencedValue<float> FrictionModelExampleCreep = new(
            0.1f,
            "friction μ ≈ 0.1 (very low, accounting for high-temperature creep)",
            "Ref25"
        );
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Elastic Moduli & Stiffness
        // Normal and tangential stiffness convert strain into stress.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Young's modulus for intact upper crust rock in GPa (50-70 GPa).
        /// </summary>
        public static readonly ReferencedRange YoungModulusUpperCrust = new(
            50f, 70f,
            "an intact upper crust rock might have Young's modulus ~50–70 GPa",
            "Ref28"
        );
        
        /// <summary>
        /// Typical normal stiffness in numerical fault models in Pa/m.
        /// </summary>
        public static readonly ReferencedValue<float> NormalStiffnessTypical = new(
            1e8f,
            "typical normal stiffness might be on the order of 10⁸ Pa/m",
            "Ref28"
        );
        
        /// <summary>
        /// Derived stiffness order of magnitude in Pa/m (10⁷-10⁸ Pa/m).
        /// </summary>
        public static readonly ReferencedRange StiffnessOrderOfMagnitude = new(
            1e7f, 1e8f,
            "over a 5 km characteristic thickness, gives ~10⁷–10⁸ Pa/m stiffness",
            "Ref28"
        );
        
        #endregion
        
        #region Sediment Effects
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Sediment Cover Weakening
        // A thick sedimentary cover weakens the underlying lithosphere's strength.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Normalized sediment thickness range (0 = bare rock, 1 = max cover/weakening).
        /// </summary>
        public static readonly ReferencedRange SedimentNormalized = new(
            0f, 1f,
            "0 = bare hard rock, 1 = maximal sediment cover which would promote easier faulting and rifting",
            "Ref27"
        );
        
        #endregion
        
        #region Temperature Defaults (°C)
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Moho/lithosphere temperatures by tectonic setting.
        // Temperature controls ductile creep rate via Arrhenius-style exponential dependence.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>Archean-Paleoproterozoic craton Moho temperature range (°C).</summary>
        public static readonly ReferencedRange CratonMohoTemperature = new(
            300f, 500f, "Archean-Paleoproterozoic craton Moho", "Ref29");
        
        /// <summary>Meso-Neoproterozoic cratons and mobile belts Moho temperature range (°C).</summary>
        public static readonly ReferencedRange ContinentalMohoTemperature = new(
            500f, 700f, "Meso-Neoproterozoic cratons and mobile belts", "Ref29", "Ref30");
        
        /// <summary>Extended crust / hot rifts Moho temperature range (°C).</summary>
        public static readonly ReferencedRange RiftMohoTemperature = new(
            700f, 900f, "Extended crust / hot rifts", "Ref29");
        
        /// <summary>Young oceanic lithosphere near ridge Moho temperature (°C).</summary>
        public static readonly ReferencedValue<float> OceanicMohoTemperature = new(
            600f, "young oceanic lithosphere near ridge", "Ref30");
        
        /// <summary>Thermally weakened orogenic belts Moho temperature (°C).</summary>
        public static readonly ReferencedValue<float> OrogenMohoTemperature = new(
            750f, "thermally weakened orogenic belts", "Ref29");
        
        /// <summary>Crustal brittle-ductile transition temperature range (°C).</summary>
        public static readonly ReferencedRange BrittleDuctileTransitionCrust = new(
            300f, 400f, "crustal seismicity cutoff ~350 ± 50°C", "Ref31");
        
        /// <summary>Mantle brittle-ductile transition temperature range (°C).</summary>
        public static readonly ReferencedRange BrittleDuctileTransitionMantle = new(
            600f, 800f, "mantle seismicity cutoff ~700 ± 100°C", "Ref31");
        
        /// <summary>Lithosphere-asthenosphere boundary thermal proxy (°C).</summary>
        public static readonly ReferencedValue<float> LABTemperature = new(
            1300f, "lithosphere-asthenosphere boundary thermal proxy", "Ref32");
        
        #endregion
        
        #region Hydration Defaults (ppm H2O)
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Bulk water content in peridotite/lithosphere.
        // Hydration controls creep enhancement via power-law dependence on water fugacity.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>Very dry lithosphere hydration range, olivine-scale (ppm H2O).</summary>
        public static readonly ReferencedRange DryLithosphereHydration = new(
            0f, 30f, "very dry lithosphere, olivine-scale", "Ref33");
        
        /// <summary>Depleted cratonic mantle hydration (ppm H2O).</summary>
        public static readonly ReferencedValue<float> CratonHydration = new(
            20f, "depleted cratonic mantle, very dry", "Ref33");
        
        /// <summary>Typical MORB-source upper mantle hydration range (ppm H2O).</summary>
        public static readonly ReferencedRange MORBSourceHydration = new(
            50f, 200f, "typical MORB-source upper mantle", "Ref34");
        
        /// <summary>Moderate continental lithosphere hydration (ppm H2O).</summary>
        public static readonly ReferencedValue<float> ContinentalHydration = new(
            100f, "moderate continental lithosphere hydration", "Ref34");
        
        /// <summary>Oceanic lithosphere hydration, MORB-source typical (ppm H2O).</summary>
        public static readonly ReferencedValue<float> OceanicHydration = new(
            150f, "oceanic lithosphere, MORB-source typical", "Ref34");
        
        /// <summary>Enriched intraplate/OIB source hydration range (ppm H2O).</summary>
        public static readonly ReferencedRange EnrichedMantleHydration = new(
            500f, 1000f, "enriched intraplate/OIB source", "Ref34");
        
        /// <summary>Hydrated orogenic belts / wedge influence (ppm H2O).</summary>
        public static readonly ReferencedValue<float> OrogenHydration = new(
            400f, "hydrated orogenic belts / wedge influence", "Ref35");
        
        /// <summary>Upper envelope for non-serpentinized mantle hydration capacity (ppm H2O).</summary>
        public static readonly ReferencedValue<float> HydrationCapacity = new(
            2000f, "upper envelope for non-serpentinized mantle", "Ref36");
        
        #endregion
        
        #region Mobility Formula Constants
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Arrhenius-style formula: M = M0 * exp((T-Tref)/Tscale) * (H/Href)^r
        // Mobility is computed from temperature and hydration, not stored directly.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>Reference Moho temperature for mobility calculation (°C).</summary>
        public static readonly ReferencedValue<float> MobilityReferenceTemperature = new(
            600f, "reference Moho temperature for mobility calculation", "Ref29");
        
        /// <summary>Temperature scaling factor for Arrhenius approximation (°C).</summary>
        public static readonly ReferencedValue<float> MobilityTemperatureScale = new(
            300f, "temperature scaling factor for Arrhenius approximation", "Ref37");
        
        /// <summary>Reference hydration for mobility calculation (ppm H2O).</summary>
        public static readonly ReferencedValue<float> MobilityReferenceHydration = new(
            100f, "reference hydration for mobility calculation", "Ref34");
        
        /// <summary>Hydration exponent r (~0.7-1.2 from wet creep laws).</summary>
        public static readonly ReferencedValue<float> MobilityHydrationExponent = new(
            0.8f, "hydration exponent r (~0.7-1.2 from wet creep laws)", "Ref37");
        
        /// <summary>Base mobility at reference T and H conditions.</summary>
        public static readonly ReferencedValue<float> MobilityBaseFactor = new(
            0.5f, "base mobility at reference T and H conditions", "Ref18");
        
        /// <summary>Solver stability clamp for computed mobility.</summary>
        public static readonly ReferencedRange MobilityClamp = new(
            0.01f, 3.0f, "solver stability clamp for computed mobility", "Ref18");
        
        #endregion
        
        #region Yield-Strength Envelope (YSE) Parameters
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Parameters for computing compressive yield threshold via mini yield-strength envelope.
        // C0 = min(σ_brittle, σ_ductile) where:
        //   σ_brittle = K × μ × (1-λ) × ρ × g × z_BDT
        //   σ_ductile = clamped value from quartz mylonite piezometry
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>Geothermal gradient for stable cratons (°C/km).</summary>
        public static readonly ReferencedRange GeothermalGradientCraton = new(
            15f, 20f, "stable cratonic geothermal gradient 15-20 °C/km", "Ref38");
        
        /// <summary>Geothermal gradient for Phanerozoic continental lithosphere (°C/km).</summary>
        public static readonly ReferencedRange GeothermalGradientContinental = new(
            20f, 25f, "typical Phanerozoic continental gradient 20-25 °C/km", "Ref38");
        
        /// <summary>Geothermal gradient for extended/orogenic crust (°C/km).</summary>
        public static readonly ReferencedRange GeothermalGradientOrogen = new(
            25f, 35f, "extended/orogenic crust gradient 25-35 °C/km", "Ref38");
        
        /// <summary>Geothermal gradient for oceanic lithosphere (°C/km).</summary>
        public static readonly ReferencedRange GeothermalGradientOceanic = new(
            20f, 30f, "oceanic lithosphere gradient 20-30 °C/km", "Ref38");
        
        /// <summary>Hydrostatic pore pressure ratio λ = Pf/σv.</summary>
        public static readonly ReferencedValue<float> PorePressureRatioHydrostatic = new(
            0.4f, "hydrostatic pore pressure ratio λ ≈ 0.4", "Ref38");
        
        /// <summary>Near-lithostatic pore pressure ratio for overpressured/weak zones.</summary>
        public static readonly ReferencedValue<float> PorePressureRatioLithostatic = new(
            0.9f, "near-lithostatic pore pressure in overpressured fault zones λ ≈ 0.9", "Ref38");
        
        /// <summary>Pore pressure ratio range for YSE calculations.</summary>
        public static readonly ReferencedRange PorePressureRatioRange = new(
            0.0f, 0.9f, "pore pressure ratio range from dry to near-lithostatic", "Ref38");
        
        /// <summary>Geometry factor K for compressive regime (Anderson/Coulomb multiplier).</summary>
        public static readonly ReferencedRange YSEGeometryFactor = new(
            2f, 6f, "geometry factor K for compression regime", "Ref38");
        
        /// <summary>Ductile strength cap near brittle-ductile transition (MPa).</summary>
        public static readonly ReferencedRange DuctileStrengthCap = new(
            100f, 200f, "differential stress near BDT from quartz mylonite piezometry", "Ref39");
        
        /// <summary>Crustal density for lithostatic stress calculation (kg/m³).</summary>
        public static readonly ReferencedRange CrustalDensity = new(
            2700f, 2800f, "typical lithosphere density 2700-2800 kg/m³", "Ref40");
        
        /// <summary>Brittle-ductile transition temperature for quartz-rich crust (°C).</summary>
        public static readonly ReferencedValue<float> BDTTemperatureQuartz = new(
            350f, "quartz BDT ~300-400°C, commonly ~350°C", "Ref31");
        
        #endregion
        
        #region References
        
        // ═══════════════════════════════════════════════════════════════════════════════
        // Full citation data for all referenced sources.
        // ═══════════════════════════════════════════════════════════════════════════════
        
        /// <summary>
        /// Dictionary of all references by ID for programmatic lookup.
        /// </summary>
        public static readonly Dictionary<string, Reference> References = new() {
            ["Ref01"] = new Reference("Ref01", "Lithosphere thickness map - Accessible Science Graphics Collection", "https://s-ink.org/lithosphere-thickness-map"),
            ["Ref02"] = new Reference("Ref02", "Deep continental roots and cratons - PubMed", "https://pubmed.ncbi.nlm.nih.gov/34381239/"),
            ["Ref03"] = new Reference("Ref03", "Deep continental roots and cratons - PubMed", "https://pubmed.ncbi.nlm.nih.gov/34381239/"),
            ["Ref04"] = new Reference("Ref04", "Differences between Archean and Proterozoic lithospheres - AGU", "https://agupubs.onlinelibrary.wiley.com/doi/full/10.1029/2005GC001053"),
            ["Ref05"] = new Reference("Ref05", "Artemieva & Mooney - USGS Abstract", "http://www-scec.usc.edu/news/01news/es_abstracts/artemievamooney.abstract.pdf"),
            ["Ref06"] = new Reference("Ref06", "Oceanic Lithosphere - ScienceDirect Topics", "https://www.sciencedirect.com/topics/earth-and-planetary-sciences/oceanic-lithosphere"),
            ["Ref07"] = new Reference("Ref07", "Lithosphere - Wikipedia", "https://en.wikipedia.org/wiki/Lithosphere"),
            ["Ref08"] = new Reference("Ref08", "Continental crust - Wikipedia", "https://en.wikipedia.org/wiki/Continental_crust"),
            ["Ref09"] = new Reference("Ref09", "The Geological Society - Continental Collision", "https://www.geolsoc.org.uk/Plate-Tectonics/Chap3-Plate-Margins/Convergent/Continental-Collision.html"),
            ["Ref10"] = new Reference("Ref10", "Crustal Thickening - Smith College", "http://www.science.smith.edu/~jbrady/petrology/metrocks-topics/where-why/why-page06.php"),
            ["Ref11"] = new Reference("Ref11", "The Geological Society - Continental Collision", "https://www.geolsoc.org.uk/Plate-Tectonics/Chap3-Plate-Margins/Convergent/Continental-Collision.html"),
            ["Ref12"] = new Reference("Ref12", "Crustal Thickness - ScienceDirect Topics", "https://www.sciencedirect.com/topics/earth-and-planetary-sciences/crustal-thickness"),
            ["Ref13"] = new Reference("Ref13", "Deep continental roots and cratons - PubMed", "https://pubmed.ncbi.nlm.nih.gov/34381239/"),
            ["Ref14"] = new Reference("Ref14", "Canadian Shield - Britannica", "https://www.britannica.com/place/Canadian-Shield"),
            ["Ref15"] = new Reference("Ref15", "Crystalline Basement of the West African Craton - Semantic Scholar", "https://www.semanticscholar.org/paper/cd15692001de58b088f205794c5e7efae92575ae"),
            ["Ref16"] = new Reference("Ref16", "Encyclopedia of Geology", "https://pdfcoffee.com/encyclopedia-of-geology-v04-pdf-free.html"),
            ["Ref17"] = new Reference("Ref17", "Encyclopedia of Geology", "https://pdfcoffee.com/encyclopedia-of-geology-v04-pdf-free.html"),
            ["Ref18"] = new Reference("Ref18", "Convective Self-Compression of Cratons - AGU", "https://agupubs.onlinelibrary.wiley.com/doi/full/10.1029/2022GL101842"),
            ["Ref19"] = new Reference("Ref19", "Strength - Rock Fracture Knowledgebase", "http://library.rockfracture.com/Strength.html"),
            ["Ref20"] = new Reference("Ref20", "Strength criterion for rocks under compressive-tensile stresses - ScienceDirect", "https://www.sciencedirect.com/science/article/pii/S1674775515000669"),
            ["Ref21"] = new Reference("Ref21", "Tensile rock mass strength estimated using InSAR - AGU", "https://agupubs.onlinelibrary.wiley.com/doi/full/10.1029/2012GL053309"),
            ["Ref22"] = new Reference("Ref22", "Strength properties of rocks and rock masses - CU Boulder PDF", "https://ceae.colorado.edu/~amadei/CVEN5768/PDF/NOTES8.pdf"),
            ["Ref23"] = new Reference("Ref23", "Lecture 2: Deformation in the crust and the mantle - UCSD", "https://igppweb.ucsd.edu/~fialko/tectonics/lecture2-Deformation.pdf"),
            ["Ref24"] = new Reference("Ref24", "Craton Formation in Early Earth Mantle Convection Regimes - AGU", "https://agupubs.onlinelibrary.wiley.com/doi/full/10.1029/2021JB023911"),
            ["Ref25"] = new Reference("Ref25", "Longevity and stability of cratonic lithosphere - AGU", "https://agupubs.onlinelibrary.wiley.com/doi/full/10.1029/2002JB001859"),
            ["Ref26"] = new Reference("Ref26", "O'Neill 2008 - Cratons - UChicago PDF", "https://geosci.uchicago.edu/~archer/deep_earth_readings/oneill.2008.cratons.pdf"),
            ["Ref27"] = new Reference("Ref27", "Effect of sedimentary cover on flexural strength - ResearchGate", "https://www.researchgate.net/publication/232760374_The_effect_of_sedimentary_cover_on_the_flexural_strength_of_continental_lithosphere"),
            ["Ref28"] = new Reference("Ref28", "Pore Pressure Drop During Dynamic Rupture - AGU", "https://agupubs.onlinelibrary.wiley.com/doi/10.1029/2023JB026396"),
            ["Ref29"] = new Reference("Ref29", "Artemieva - Thermal thickness of the lithosphere", "https://www.sciencedirect.com/science/article/pii/S0012821X06004766"),
            ["Ref30"] = new Reference("Ref30", "McKenzie et al. - Thermal structure of oceanic and continental lithosphere - EPSL 2005", "https://www.whoi.edu/cms/files/mckenzie_etal_epsl_05_42347.pdf"),
            ["Ref31"] = new Reference("Ref31", "Chen & Molnar - Moho, seismogenesis, and rheology of the lithosphere", "https://www.sciencedirect.com/science/article/abs/pii/S0040195112008086"),
            ["Ref32"] = new Reference("Ref32", "Oceanic lithosphere-asthenosphere boundary from surface wave dispersion - AGU", "https://agupubs.onlinelibrary.wiley.com/doi/full/10.1002/2013jb010528"),
            ["Ref33"] = new Reference("Ref33", "Water in Hawaiian peridotite minerals - AGU", "https://agupubs.onlinelibrary.wiley.com/doi/10.1002/2015GC005780"),
            ["Ref34"] = new Reference("Ref34", "Hirschmann - Storage capacity of H2O in nominally anhydrous minerals - ScienceDirect", "https://www.sciencedirect.com/science/article/abs/pii/S0012821X05002645"),
            ["Ref35"] = new Reference("Ref35", "Schmidt & Poli - Experimentally based water budgets for dehydrating slabs - EPSL", "https://www.geo.mtu.edu/EHaz/ConvergentPlatesClass/peacock/Schmidt%2BPoli%281998%2CEPSL%29.pdf"),
            ["Ref36"] = new Reference("Ref36", "Water storage in cratonic mantle - ORA Oxford", "https://ora.ox.ac.uk/objects/uuid%3Af7379a88-163d-454a-b365-b053d270a399/files/rvh53ww400"),
            ["Ref37"] = new Reference("Ref37", "Hirth & Kohlstedt - Rheology of the upper mantle and the mantle wedge", "https://agupubs.onlinelibrary.wiley.com/doi/10.1029/138GM06"),
            ["Ref38"] = new Reference("Ref38", "Lithospheric Strength Profiles - ETH Zurich", "https://www.files.ethz.ch/structuralgeology/jpb/files/english/2proflitho.pdf"),
            ["Ref39"] = new Reference("Ref39", "Burgmann & Dresen - Rheology of the Lower Crust and Upper Mantle - Annual Review", "https://topex.ucsd.edu/geodynamics/burgmann_dresen.08anrev.pdf"),
            ["Ref40"] = new Reference("Ref40", "Byerlee - Friction of Rocks - USGS", "https://earthquake.usgs.gov/static/lfs/research/rockphysics/Friction_of_rocks.pdf")
        };
        
        /// <summary>
        /// Gets the full Reference data for a given reference ID.
        /// </summary>
        public static Reference GetReference(string refID) => References.TryGetValue(refID, out var r) ? r : default;
        
        #endregion
    }
}
