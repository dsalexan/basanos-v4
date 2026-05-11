using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Timeline;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Planet;

using JetBrains.Annotations;

using UnityEngine;
namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Legacy semantic color helper used by the grid-color resolver while the cutover
    /// migrates shared planet coloring into the canonical topology-addressed surface state.
    /// </summary>
    public static class CellColor {
        #region Types
        public struct ComputeOptions {
            [CanBeNull] public Func<int, bool> IsSelected;
            public PlanetMeshSettings.CellColorMode ColorMode;
            public int Resolution;
            [CanBeNull] public Feature PriorityFeature;
        }
        #endregion

        #region Constants
        // ─────────────────────────────────────────────────────────────────────────────────
        // Visualization-specific ranges (normalized/proxy values without direct sources)
        // ─────────────────────────────────────────────────────────────────────────────────

        /// <summary>Minimum density proxy for color mapping.</summary>
        private const float DensityMin = 0.5f;

        /// <summary>Maximum density proxy for color mapping.</summary>
        private const float DensityMax = 1.2f;

        /// <summary>Minimum compressive yield for color mapping (MPa). Low end from YSE for hot/wet orogens.</summary>
        private const float CompressYieldMin = 50f;

        /// <summary>Maximum compressive yield for color mapping (MPa). High end from YSE for cold/dry cratons.</summary>
        private const float CompressYieldMax = 1200f;

        /// <summary>Minimum geothermal gradient for color mapping (°C/km). Cold craton.</summary>
        private static readonly float GeothermalGradientMin = Tectonics.GeothermalGradientCraton.Min;

        /// <summary>Maximum geothermal gradient for color mapping (°C/km). Hot orogen.</summary>
        private static readonly float GeothermalGradientMax = Tectonics.GeothermalGradientOrogen.Max;

        /// <summary>Minimum pore pressure ratio for color mapping. Dry.</summary>
        private const float PorePressureMin = 0f;

        /// <summary>Maximum pore pressure ratio for color mapping. Near-lithostatic.</summary>
        private static readonly float PorePressureMax = Tectonics.PorePressureRatioLithostatic;

        // ─────────────────────────────────────────────────────────────────────────────────
        // Ranges derived from TectonicReference (synchronized with scientific data)
        // ─────────────────────────────────────────────────────────────────────────────────

        /// <summary>Minimum thickness value for color mapping (km). Thinnest oceanic crust.</summary>
        private static readonly double ThicknessMin = Tectonics.OceanicCrustRange.Min;

        /// <summary>Maximum thickness value for color mapping (km). Himalayan collision zone.</summary>
        private static readonly double ThicknessMax = Tectonics.HimalayanCrustThickness.Max * 1.5;

        /// <summary>Minimum friction coefficient for color mapping. Ductile/weakened zones.</summary>
        private static readonly float FrictionMin = Tectonics.EffectiveFrictionDuctile.Mid;

        /// <summary>Maximum friction coefficient for color mapping. Byerlee's law + margin for visualization.</summary>
        private static readonly float FrictionMax = Tectonics.ByerleeFrictionCoefficient.Value + 0.3f;

        // ─────────────────────────────────────────────────────────────────────────────────
        // Ranges derived from TectonicReference (synchronized with scientific data)
        // ─────────────────────────────────────────────────────────────────────────────────

        /// <summary>Minimum tensile strength for color mapping (MPa). Near-zero for fractured rock.</summary>
        private static readonly float TensileStrengthMin = Tectonics.TensileStrengthFractured.Value + 1f;

        /// <summary>Maximum tensile strength for color mapping (MPa). Intact lab-scale rock.</summary>
        private static readonly float TensileStrengthMax = Tectonics.TensileStrengthLabIntact.Value;

        /// <summary>Minimum cohesion for color mapping (MPa). Simulation range minimum.</summary>
        private static readonly float CohesionMin = Tectonics.CohesionSimulation.Min;

        /// <summary>Maximum cohesion for color mapping (MPa). Stagnant-lid threshold.</summary>
        private static readonly float CohesionMax = Tectonics.CohesionStagnantLidThreshold.Value;

        /// <summary>Minimum temperature for color mapping (°C). Cold cratonic Moho.</summary>
        private static readonly float TemperatureMin = Tectonics.CratonMohoTemperature.Min;

        /// <summary>Maximum temperature for color mapping (°C). Hot rift Moho.</summary>
        private static readonly float TemperatureMax = Tectonics.RiftMohoTemperature.Max;

        /// <summary>Minimum hydration for color mapping (ppm H2O). Dry lithosphere.</summary>
        private static readonly float HydrationMin = Tectonics.DryLithosphereHydration.Min;

        /// <summary>Maximum hydration for color mapping (ppm H2O). Upper mantle capacity.</summary>
        private static readonly float HydrationMax = Tectonics.HydrationCapacity.Value;

        /// <summary>Minimum stiffness for color mapping (Pa/m). Lower bound of typical range.</summary>
        private static readonly float StiffnessMin = Tectonics.StiffnessOrderOfMagnitude.Min;

        /// <summary>Maximum stiffness for color mapping (Pa/m). Upper bound of typical range.</summary>
        private static readonly float StiffnessMax = Tectonics.StiffnessOrderOfMagnitude.Max;

        /// <summary>Light grey color for cells not part of any feature.</summary>
        private static readonly Color NoFeatureColor = new(0.85f, 0.85f, 0.85f);

        /// <summary>Color for oceanic basement.</summary>
        private static readonly Color OceanicColor = new(0.2f, 0.4f, 0.8f);

        /// <summary>Color for continental basement.</summary>
        private static readonly Color ContinentalColor = new(0.6f, 0.4f, 0.2f);

        /// <summary>Color for generic continental kind.</summary>
        private static readonly Color GenericContinentalColor = new(0.6f, 0.5f, 0.3f);

        /// <summary>Color for craton continental kind.</summary>
        private static readonly Color CratonColor = new(0.8f, 0.2f, 0.2f);

        /// <summary>Color for orogen continental kind.</summary>
        private static readonly Color OrogenColor = new(0.9f, 0.6f, 0.2f);

        /// <summary>Neutral fallback used when a shared material-driven mode cannot resolve live data.</summary>
        private static readonly Color NeutralFallbackColor = new(0.5f, 0.5f, 0.5f);
        #endregion

        #region Feature Color Cache
        /// <summary>Cached map from cell index to feature color for the current resolution.</summary>
        private static Dictionary<int, Color> _featureColorCache;
        private static int _featureCacheResolution = -1;

        /// <summary>
        ///     Builds or retrieves the feature color cache for the given resolution.
        /// </summary>
        public static Dictionary<int, Color> GetFeatureColorMap(int resolution) {
            // Rebuild cache if resolution changed or cache is null
            if (_featureColorCache == null || _featureCacheResolution != resolution) {
                RebuildFeatureColorCache(resolution);
            }
            return _featureColorCache;
        }

        /// <summary>
        ///     Forces a rebuild of the feature color cache.
        ///     Call this when features change.
        /// </summary>
        public static void InvalidateFeatureColorCache() {
            _featureColorCache = null;
            _featureCacheResolution = -1;
        }

        /// <summary>
        ///     Rebuilds the feature color cache from the current features.
        /// </summary>
        private static void RebuildFeatureColorCache(int resolution) {
            _featureColorCache = new Dictionary<int, Color>();
            _featureCacheResolution = resolution;

            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;

            // Iterate through all active features in layer order (children first, so they overlay parents)
            // Note: GetFeaturesInLayerOrder returns children BEFORE parents, which matches "first feature wins" logic below.
            foreach (Feature feature in featuresManager.GetFeaturesInLayerOrder()) {
                // Check if feature is currently active
                if (Timeline.Instance != null && !Timeline.Instance.IsFeatureActive(feature)) continue;
                if (!feature.UseFillColor) continue;

                // Get cell collection for this feature (via cache)
                CellCollection cellCollection = FeatureDataCache.GetCellCollection(feature, resolution);
                if (cellCollection == null) continue;

                // Map each cell in the feature to its visual color
                foreach (int cellIndex in cellCollection.Set) {
                    // First feature wins if there are overlaps
                    if (!_featureColorCache.ContainsKey(cellIndex)) {
                        _featureColorCache[cellIndex] = feature.FillColor;
                    }
                }
            }
        }
        #endregion

        #region Public Methods
        /// <summary>
        ///     Generate color based on index (rainbow distribution).
        /// </summary>
        public static Color GenerateFromIndex(int cellIndex) {
            // Use golden ratio for good hue distribution
            float hue = cellIndex * 0.618033988749895f % 1.0f;

            // Vary saturation between 0.5 and 0.95 using a different irrational number
            float saturation = 0.5f + (0.45f * (cellIndex * 0.5443310539518174f % 1.0f));

            // Vary value/brightness between 0.7 and 0.95 using another irrational offset
            float value = 0.5f + (0.45f * (cellIndex * 0.3249196962329063f % 1.0f));

            return Color.HSVToRGB(hue, saturation, value);
        }

        /// <summary>
        ///     Generate blue gradient color for selected cells.
        ///     Uses cell index to create variation within the blue spectrum.
        /// </summary>
        public static Color GenerateBlueGradient(int cellIndex) {
            // Use golden ratio for good distribution within blue hues
            // Blue hue range: approximately 0.55 to 0.7 (cyan to blue-violet)
            float hueBase = 0.55f;
            float hueRange = 0.15f;
            float hue = hueBase + (hueRange * (cellIndex * 0.618033988749895f % 1.0f));

            // High saturation for vivid blues
            float saturation = 0.6f + (0.35f * (cellIndex * 0.5443310539518174f % 1.0f));

            // Good brightness for visibility
            float value = 0.6f + (0.35f * (cellIndex * 0.3249196962329063f % 1.0f));

            return Color.HSVToRGB(hue, saturation, value);
        }

        /// <summary>
        ///     Generate color based on thickness value.
        ///     Yellow (thin) -> Purple (thick).
        /// </summary>
        public static Color GenerateFromThickness(double thickness) {
            // Normalize thickness to 0-1 range
            float t = (float)((thickness - ThicknessMin) / (ThicknessMax - ThicknessMin));
            t = Mathf.Clamp01(t);

            // Yellow (thin) -> Purple (thick)
            return Color.Lerp(new Color(0.95f, 0.85f, 0.2f), new Color(0.6f, 0.2f, 0.8f), t);
        }

        /// <summary>
        ///     Generate color based on basement type.
        /// </summary>
        public static Color GenerateFromBasement(CrustalBasementType crustalBasement) {
            return crustalBasement == CrustalBasementType.Oceanic ? OceanicColor : ContinentalColor;
        }

        /// <summary>
        ///     Generate color based on continental kind.
        /// </summary>
        public static Color GenerateFromContinentalKind(CrustalBasementType crustalBasement, ContinentalKind kind) {
            if (crustalBasement == CrustalBasementType.Oceanic) return OceanicColor;

            return kind switch {
                ContinentalKind.Craton => CratonColor,
                ContinentalKind.Orogen => OrogenColor,
                _ => GenericContinentalColor
            };
        }

        /// <summary>
        ///     Generate color based on sediment thickness (0-1).
        ///     Light tan (none) -> Dark brown (thick sediment).
        /// </summary>
        public static Color GenerateFromSedimentThickness(float sedimentThickness) {
            float t = Mathf.Clamp01(sedimentThickness);
            return Color.Lerp(new Color(0.9f, 0.85f, 0.7f), new Color(0.4f, 0.3f, 0.15f), t);
        }

        /// <summary>
        ///     Generate color based on oceanic age (0-1).
        ///     Red (young/hot) -> Blue (old/cold).
        /// </summary>
        public static Color GenerateFromOceanicAge(float oceanicAge) {
            float t = Mathf.Clamp01(oceanicAge);
            return Color.Lerp(new Color(0.9f, 0.2f, 0.1f), new Color(0.1f, 0.3f, 0.8f), t);
        }

        /// <summary>
        ///     Generate color based on tensile strength.
        ///     Green (weak) -> Red (strong).
        /// </summary>
        public static Color GenerateFromTensileStrength(float tensileStrength) {
            float t = (tensileStrength - TensileStrengthMin) / (TensileStrengthMax - TensileStrengthMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.3f, 0.8f, 0.3f), new Color(0.9f, 0.2f, 0.2f), t);
        }

        /// <summary>
        ///     Generate color based on cohesion.
        ///     Cyan (weak) -> Magenta (strong).
        /// </summary>
        public static Color GenerateFromCohesion(float cohesion) {
            float t = (cohesion - CohesionMin) / (CohesionMax - CohesionMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.2f, 0.8f, 0.8f), new Color(0.8f, 0.2f, 0.8f), t);
        }

        /// <summary>
        ///     Generate color based on friction coefficient.
        ///     Yellow (low friction) -> Brown (high friction).
        /// </summary>
        public static Color GenerateFromFriction(float frictionCoeff) {
            float t = (frictionCoeff - FrictionMin) / (FrictionMax - FrictionMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.95f, 0.9f, 0.3f), new Color(0.5f, 0.3f, 0.1f), t);
        }

        /// <summary>
        ///     Generate color based on compressive yield threshold.
        ///     Light blue (weak) -> Dark blue (strong).
        /// </summary>
        public static Color GenerateFromCompressYield(float compressYield) {
            float t = (compressYield - CompressYieldMin) / (CompressYieldMax - CompressYieldMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.6f, 0.8f, 1.0f), new Color(0.1f, 0.2f, 0.6f), t);
        }

        /// <summary>
        ///     Generate color based on temperature (°C).
        ///     Blue (cold/craton) -> Red (hot/rift).
        /// </summary>
        public static Color GenerateFromTemperature(float temperature) {
            float t = (temperature - TemperatureMin) / (TemperatureMax - TemperatureMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.2f, 0.3f, 0.8f), new Color(0.9f, 0.2f, 0.1f), t);
        }

        /// <summary>
        ///     Generate color based on hydration (ppm H2O).
        ///     Tan (dry) -> Blue (wet).
        /// </summary>
        public static Color GenerateFromHydration(float hydration) {
            float t = (hydration - HydrationMin) / (HydrationMax - HydrationMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.85f, 0.75f, 0.55f), new Color(0.2f, 0.4f, 0.9f), t);
        }

        /// <summary>
        ///     Generate color based on density proxy.
        ///     Light (continental/buoyant) -> Dark (oceanic/dense).
        /// </summary>
        public static Color GenerateFromDensity(float densityProxy) {
            float t = (densityProxy - DensityMin) / (DensityMax - DensityMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.9f, 0.8f, 0.6f), new Color(0.2f, 0.25f, 0.35f), t);
        }

        /// <summary>
        ///     Compute cell color based on the specified mode.
        /// </summary>
        public static Color Compute(Dual topology, int cellIndex, ComputeOptions options) {
            switch (options.ColorMode) {
                case PlanetMeshSettings.CellColorMode.CellIndex:
                    return ComputeCellIndex(cellIndex, options.IsSelected);

                case PlanetMeshSettings.CellColorMode.Features:
                    return ComputeFeatures(cellIndex, options.Resolution, options.PriorityFeature);

                case PlanetMeshSettings.CellColorMode.SedimentThickness:
                    return ComputeSedimentThickness(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.TensileStrength:
                    return ComputeTensileStrength(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Cohesion:
                    return ComputeCohesion(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.FrictionCoeff:
                    return ComputeFrictionCoeff(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.CompressYield:
                    return ComputeCompressYield(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Temperature:
                    return ComputeTemperature(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Hydration:
                    return ComputeHydration(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Stiffness:
                case PlanetMeshSettings.CellColorMode.NormalStiffness:
                    return ComputeNormalStiffness(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.TangentialStiffness:
                    return ComputeTangentialStiffness(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Thickness:
                    return ComputeThickness(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.LithosphereThickness:
                    return ComputeLithosphereThickness(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.RigidUpperMantleThickness:
                    return ComputeRigidUpperMantleThickness(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Basement:
                    return ComputeBasement(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.ContinentalKind:
                    return ComputeContinentalKind(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.OceanicAge:
                    return ComputeOceanicAge(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.DensityProxy:
                    return ComputeDensity(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Clustering:
                    return ComputeClustering(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Plate:
                    return ComputePlate(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.CrustType:
                    return ComputeCrustType(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.SupercontinentBreakup:
                    return ComputeSupercontinentBreakup(cellIndex);

                case PlanetMeshSettings.CellColorMode.GeothermalGradient:
                    return ComputeGeothermalGradient(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.PorePressureRatio:
                    return ComputePorePressureRatio(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Debug:
                    return ComputeDebug(cellIndex, options.Resolution);

                default:
                    return GenerateFromIndex(cellIndex);
            }
        }

        /// <summary>
        ///     Legacy method for backward compatibility.
        /// </summary>
        public static Color Generate(int cellIndex) {
            return GenerateFromIndex(cellIndex);
        }
        #endregion

        #region Private Methods
        private static Color ComputeCellIndex(int cellIndex, Func<int, bool> isSelected) {
            // If cell is part of the selected region, use blue gradient
            if (isSelected != null && isSelected(cellIndex)) return GenerateBlueGradient(cellIndex);

            return GenerateFromIndex(cellIndex); // Otherwise use rainbow distribution
        }

        private static Color ComputeFeatures(int cellIndex, int resolution, Feature priorityFeature) {
            // Priority check: if this cell belongs to the priority feature, use its color directly
            if (priorityFeature != null && priorityFeature.HasGeometry) {
                CellCollection cellCollection = FeatureDataCache.GetCellCollection(priorityFeature, resolution);
                if (cellCollection != null && cellCollection.Set.Contains(cellIndex)) {
                    return priorityFeature.FillColor;
                }
            }

            Dictionary<int, Color> featureColorMap = GetFeatureColorMap(resolution);
            if (featureColorMap.TryGetValue(cellIndex, out Color featureColor)) return featureColor;

            // Cell is not part of any feature, use light grey
            return NoFeatureColor;
        }

        private static Color ComputeSedimentThickness(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromSedimentThickness(data.SedimentThickness);
            } catch {
                return ReportNeutralFallback("Sediment thickness coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeTensileStrength(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromTensileStrength(data.OpeningTensileStrength);
            } catch {
                return ReportNeutralFallback("Tensile strength coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeCohesion(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromCohesion(data.Cohesion);
            } catch {
                return ReportNeutralFallback("Cohesion coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeFrictionCoeff(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromFriction(data.FrictionCoefficient);
            } catch {
                return ReportNeutralFallback("Friction coefficient coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeCompressYield(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromCompressYield(data.CompressYieldThreshold);
            } catch {
                return ReportNeutralFallback("Compressive yield coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeTemperature(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromTemperature(data.Temperature);
            } catch {
                return ReportNeutralFallback("Temperature coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeHydration(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromHydration(data.Hydration);
            } catch {
                return ReportNeutralFallback("Hydration coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeThickness(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromThickness(data.CrustThickness);
            } catch {
                return ReportNeutralFallback("Crust thickness coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeLithosphereThickness(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromThickness(data.LithosphereThickness);
            } catch {
                return ReportNeutralFallback("Lithosphere thickness coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeRigidUpperMantleThickness(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromThickness(data.RigidUpperMantleThickness);
            } catch {
                return ReportNeutralFallback("Rigid upper mantle coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeBasement(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromBasement(data.CrustalBasement);
            } catch {
                return ReportNeutralFallback("Basement coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeContinentalKind(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromContinentalKind(data.CrustalBasement, data.ContinentalKind);
            } catch {
                return ReportNeutralFallback("Continental kind coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeOceanicAge(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);

                // OceanAge is 0+ for oceanic, -1 for others. 
                // Color scaling needs to handle the range. Using 0-1 range helper, but inputs are large.
                // Assuming normalization happened elsewhere or we normalize here.
                // MaterialData.OceanAge is distance units (0-200?).
                // Let's normalize by rough max age (e.g. 100)
                if (data.OceanAge < 0) return new Color(0.6f, 0.6f, 0.6f);
                return GenerateFromOceanicAge(data.OceanAge / 100f);
            } catch {
                return ReportNeutralFallback("Oceanic age coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeDensity(int cellIndex, int resolution) {
            return ReportNeutralFallback(
                "Density proxy coloring no longer has a canonical shared MaterialData source",
                cellIndex,
                resolution);
        }

        private static Color ComputeClustering(int cellIndex, int resolution) {
            return ReportNeutralFallback(
                "Clustering coloring is internal-only and has no canonical shared surface implementation",
                cellIndex,
                resolution);
        }

        #region Plate Color Cache
        /// <summary>Cached map from cell index to plate ID color for the current resolution.</summary>
        private static Dictionary<int, Color> _plateColorCache;
        private static int _plateCacheResolution = -1;
        private static readonly Dictionary<string, FallbackDiagnostic> _capturedFallbackDiagnostics = new();
        private static bool _captureFallbackDiagnostics;

        private struct FallbackDiagnostic {
            public string Classification;
            public int Resolution;
            public int Count;
            public int FirstCellIndex;
        }

        public static void BeginDiagnosticsCapture() {
            _capturedFallbackDiagnostics.Clear();
            _captureFallbackDiagnostics = true;
        }

        public static IReadOnlyList<string> ConsumeDiagnosticsWarnings() {
            List<string> warnings = new(_capturedFallbackDiagnostics.Count);
            foreach (FallbackDiagnostic diagnostic in _capturedFallbackDiagnostics.Values) {
                warnings.Add(
                    $"{diagnostic.Classification} fell back to neutral grey for {diagnostic.Count} shared-planet cell(s) at resolution {diagnostic.Resolution}. First fallback cell index: {diagnostic.FirstCellIndex}.");
            }

            _capturedFallbackDiagnostics.Clear();
            _captureFallbackDiagnostics = false;
            return warnings;
        }

        public static Dictionary<int, Color> GetPlateColorMap(int resolution) {
            if (_plateColorCache == null || _plateCacheResolution != resolution) {
                RebuildPlateColorCache(resolution);
            }
            return _plateColorCache;
        }

        public static void InvalidatePlateColorCache() {
            _plateColorCache = null;
            _plateCacheResolution = -1;
        }

        private static void RebuildPlateColorCache(int resolution) {
            _plateColorCache = new Dictionary<int, Color>();
            _plateCacheResolution = resolution;

            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;

            foreach (Feature feature in featuresManager.Features) {
                if (!Timeline.Instance.IsFeatureActive(feature)) continue;
                if (feature.Type != FeatureType.Plate) continue;

                CellCollection cellCollection = FeatureDataCache.GetCellCollection(feature, resolution);
                if (cellCollection == null) continue;

                foreach (int cellIndex in cellCollection.Set) {
                    if (!_plateColorCache.ContainsKey(cellIndex)) {
                        _plateColorCache[cellIndex] = feature.FillColor;
                    }
                }
            }
        }
        #endregion

        private static Color ComputePlate(int cellIndex, int resolution) {
            Dictionary<int, Color> plateColorMap = GetPlateColorMap(resolution);
            if (plateColorMap.TryGetValue(cellIndex, out Color color)) return color;
            return new Color(0.4f, 0.4f, 0.4f);
        }

        private static Color ComputeCrustType(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);

                // CrustType visualization now uses CrustalBasement + ContinentalKind
                if (data.CrustalBasement == CrustalBasementType.Oceanic) return OceanicColor;
                return data.ContinentalKind == ContinentalKind.Craton ? CratonColor : GenericContinentalColor;
            } catch {
                return ReportNeutralFallback("Crust type coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeSupercontinentBreakup(int cellIndex) {
            // Supercontinent Breakup is owned by the transient shared analysis overlay.
            // The active overlay may paint cluster fills, black internal cluster boundaries,
            // or resolved oceanic crust, depending on the active analysis visualization mode.
            // A direct color lookup here is only a neutral fallback for callers outside the
            // shared overlay pipeline.
            return new Color(0.86f, 0.86f, 0.86f, 1f);
        }

        private static Color ComputeNormalStiffness(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);

                // Stiffness in Pa/m, visualize log scale from 10^7 to 10^8
                float t = (data.NormalStiffness - StiffnessMin) / (StiffnessMax - StiffnessMin);
                return Color.Lerp(Color.blue, Color.red, Mathf.Clamp01(t));
            } catch {
                return ReportNeutralFallback("Normal stiffness coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeTangentialStiffness(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);

                // Stiffness in Pa/m, visualize log scale from 10^7 to 10^8
                float t = (data.TangentialStiffness - StiffnessMin) / (StiffnessMax - StiffnessMin);
                return Color.Lerp(Color.blue, Color.red, Mathf.Clamp01(t));
            } catch {
                return ReportNeutralFallback("Tangential stiffness coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeGeothermalGradient(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);

                // Geothermal gradient: blue (cold/low) -> red (hot/high)
                float t = (data.GeothermalGradient - GeothermalGradientMin) / (GeothermalGradientMax - GeothermalGradientMin);
                return Color.Lerp(new Color(0.2f, 0.3f, 0.8f), new Color(0.9f, 0.2f, 0.1f), Mathf.Clamp01(t));
            } catch {
                return ReportNeutralFallback("Geothermal gradient coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputePorePressureRatio(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);

                // Pore pressure ratio: green (dry) -> purple (overpressured)
                float t = (data.PorePressureRatio - PorePressureMin) / (PorePressureMax - PorePressureMin);
                return Color.Lerp(new Color(0.3f, 0.7f, 0.3f), new Color(0.7f, 0.2f, 0.8f), Mathf.Clamp01(t));
            } catch {
                return ReportNeutralFallback("Pore pressure ratio coloring could not read MaterialData", cellIndex, resolution);
            }
        }

        private static Color ComputeDebug(int cellIndex, int resolution) {
            try {
                MaterialData data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return data.Color;
            } catch {
                return new Color(1f, 0f, 1f); // Magenta indicates missing data
            }
        }

        private static Color ReportNeutralFallback(string classification, int cellIndex, int resolution) {
            if (_captureFallbackDiagnostics) {
                string key = $"{classification}|{resolution}";
                if (_capturedFallbackDiagnostics.TryGetValue(key, out FallbackDiagnostic diagnostic)) {
                    diagnostic.Count++;
                    _capturedFallbackDiagnostics[key] = diagnostic;
                } else {
                    _capturedFallbackDiagnostics[key] = new FallbackDiagnostic {
                        Classification = classification,
                        Resolution = resolution,
                        Count = 1,
                        FirstCellIndex = cellIndex
                    };
                }
            }

            return NeutralFallbackColor;
        }
        #endregion
    }
}
