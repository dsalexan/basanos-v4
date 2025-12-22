using System;
using System.Collections.Generic;
using Basanos.Topology.DualSubdividedIcosahedron;
using JetBrains.Annotations;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    public static class CellColor {
        #region Types
        public struct ComputeOptions {
            [CanBeNull] public Func<int, bool> IsSelected;
            public PlanetMeshSettings.CellColorMode ColorMode;
            public int Resolution;
        }
        #endregion

            #region Constants
        /// <summary>Minimum stiffness value for color mapping (oceanic).</summary>
        const double StiffnessMin = PlanetCellData.DefaultOceanicStiffness;
        
        /// <summary>Maximum stiffness value for color mapping (craton).</summary>
        const double StiffnessMax = PlanetCellData.DefaultCratonStiffness;
        
        /// <summary>Minimum thickness value for color mapping.</summary>
        const double ThicknessMin = 0.5;
        
        /// <summary>Maximum thickness value for color mapping.</summary>
        const double ThicknessMax = 2.0;
        
        /// <summary>Minimum tensile strength for color mapping.</summary>
        const float TensileStrengthMin = 0.3f;
        
        /// <summary>Maximum tensile strength for color mapping.</summary>
        const float TensileStrengthMax = PlanetCellData.DefaultCratonTensileStrength;
        
        /// <summary>Minimum cohesion for color mapping.</summary>
        const float CohesionMin = 0.2f;
        
        /// <summary>Maximum cohesion for color mapping.</summary>
        const float CohesionMax = PlanetCellData.DefaultCratonCohesion;
        
        /// <summary>Minimum friction coefficient for color mapping.</summary>
        const float FrictionMin = 0.3f;
        
        /// <summary>Maximum friction coefficient for color mapping.</summary>
        const float FrictionMax = 0.9f;
        
        /// <summary>Minimum compressive yield for color mapping.</summary>
        const float CompressYieldMin = 1.0f;
        
        /// <summary>Maximum compressive yield for color mapping.</summary>
        const float CompressYieldMax = 4.0f;
        
        /// <summary>Minimum mobility for color mapping.</summary>
        const float MobilityMin = PlanetCellData.DefaultCratonMobility;
        
        /// <summary>Maximum mobility for color mapping.</summary>
        const float MobilityMax = PlanetCellData.DefaultOrogenMobility;
        
        /// <summary>Minimum density proxy for color mapping.</summary>
        const float DensityMin = 0.5f;
        
        /// <summary>Maximum density proxy for color mapping.</summary>
        const float DensityMax = 1.2f;

        /// <summary>Light grey color for cells not part of any feature.</summary>
        static readonly Color NoFeatureColor = new Color(0.85f, 0.85f, 0.85f);
        
        /// <summary>Color for oceanic basement.</summary>
        static readonly Color OceanicColor = new Color(0.2f, 0.4f, 0.8f);
        
        /// <summary>Color for continental basement.</summary>
        static readonly Color ContinentalColor = new Color(0.6f, 0.4f, 0.2f);
        
        /// <summary>Color for generic continental kind.</summary>
        static readonly Color GenericContinentalColor = new Color(0.6f, 0.5f, 0.3f);
        
        /// <summary>Color for craton continental kind.</summary>
        static readonly Color CratonColor = new Color(0.8f, 0.2f, 0.2f);
        
        /// <summary>Color for orogen continental kind.</summary>
        static readonly Color OrogenColor = new Color(0.9f, 0.6f, 0.2f);
        #endregion

        #region Feature Color Cache
        /// <summary>Cached map from cell index to feature color for the current resolution.</summary>
        static Dictionary<int, Color> _featureColorCache;
        static int _featureCacheResolution = -1;

        /// <summary>
        /// Builds or retrieves the feature color cache for the given resolution.
        /// </summary>
        public static Dictionary<int, Color> GetFeatureColorMap(int resolution) {
            // Rebuild cache if resolution changed or cache is null
            if (_featureColorCache == null || _featureCacheResolution != resolution) {
                RebuildFeatureColorCache(resolution);
            }
            return _featureColorCache;
        }

        /// <summary>
        /// Forces a rebuild of the feature color cache.
        /// Call this when features change.
        /// </summary>
        public static void InvalidateFeatureColorCache() {
            _featureColorCache = null;
            _featureCacheResolution = -1;
        }

        /// <summary>
        /// Rebuilds the feature color cache from the current features.
        /// </summary>
        static void RebuildFeatureColorCache(int resolution) {
            _featureColorCache = new Dictionary<int, Color>();
            _featureCacheResolution = resolution;

            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;

            // Iterate through all active features and map their cells to colors
            foreach (var feature in featuresManager.Features) {
                // Check if feature is currently active
                if (Timeline.Instance != null && !Timeline.Instance.IsFeatureActive(feature)) continue;

                // Get cell collection for this feature
                var cellCollection = CellCollection.FromPolygon(resolution, feature.SphericalPolygon);
                if (cellCollection == null) continue;

                // Map each cell in the feature to its visual color
                foreach (int cellIndex in cellCollection.Set) {
                    // First feature wins if there are overlaps
                    if (!_featureColorCache.ContainsKey(cellIndex)) {
                        _featureColorCache[cellIndex] = feature.VisualColor;
                    }
                }
            }
        }
        #endregion

        #region Public Methods
        /// <summary>
        /// Generate color based on index (rainbow distribution).
        /// </summary>
        public static Color GenerateFromIndex(int cellIndex) {
            // Use golden ratio for good hue distribution
            float hue = (cellIndex * 0.618033988749895f) % 1.0f;

            // Vary saturation between 0.5 and 0.95 using a different irrational number
            float saturation = 0.5f + 0.45f * ((cellIndex * 0.5443310539518174f) % 1.0f);

            // Vary value/brightness between 0.7 and 0.95 using another irrational offset
            float value = 0.5f + 0.45f * ((cellIndex * 0.3249196962329063f) % 1.0f);

            return Color.HSVToRGB(hue, saturation, value);
        }

        /// <summary>
        /// Generate blue gradient color for selected cells.
        /// Uses cell index to create variation within the blue spectrum.
        /// </summary>
        public static Color GenerateBlueGradient(int cellIndex) {
            // Use golden ratio for good distribution within blue hues
            // Blue hue range: approximately 0.55 to 0.7 (cyan to blue-violet)
            float hueBase = 0.55f;
            float hueRange = 0.15f;
            float hue = hueBase + hueRange * ((cellIndex * 0.618033988749895f) % 1.0f);

            // High saturation for vivid blues
            float saturation = 0.6f + 0.35f * ((cellIndex * 0.5443310539518174f) % 1.0f);

            // Good brightness for visibility
            float value = 0.6f + 0.35f * ((cellIndex * 0.3249196962329063f) % 1.0f);

            return Color.HSVToRGB(hue, saturation, value);
        }

        /// <summary>
        /// Generate color based on stiffness value.
        /// Blue (oceanic) -> Green (continental) -> Red (craton).
        /// </summary>
        public static Color GenerateFromStiffness(double stiffness) {
            // Normalize stiffness to 0-1 range (log scale for better distribution)
            double logMin = Math.Log(StiffnessMin);
            double logMax = Math.Log(StiffnessMax);
            double logValue = Math.Log(Math.Max(stiffness, StiffnessMin));
            float t = (float)((logValue - logMin) / (logMax - logMin));
            t = Mathf.Clamp01(t);

            // Blue (0) -> Green (0.5) -> Red (1)
            if (t < 0.5f) {
                // Blue to Green
                float localT = t * 2f;
                return Color.Lerp(new Color(0.2f, 0.4f, 0.9f), new Color(0.2f, 0.8f, 0.3f), localT);
            } else {
                // Green to Red
                float localT = (t - 0.5f) * 2f;
                return Color.Lerp(new Color(0.2f, 0.8f, 0.3f), new Color(0.9f, 0.3f, 0.2f), localT);
            }
        }

        /// <summary>
        /// Generate color based on thickness value.
        /// Yellow (thin) -> Purple (thick).
        /// </summary>
        public static Color GenerateFromThickness(double thickness) {
            // Normalize thickness to 0-1 range
            float t = (float)((thickness - ThicknessMin) / (ThicknessMax - ThicknessMin));
            t = Mathf.Clamp01(t);

            // Yellow (thin) -> Purple (thick)
            return Color.Lerp(new Color(0.95f, 0.85f, 0.2f), new Color(0.6f, 0.2f, 0.8f), t);
        }
        
        /// <summary>
        /// Generate color based on basement type.
        /// </summary>
        public static Color GenerateFromBasement(CrustalBasementType crustalBasement) {
            return crustalBasement == CrustalBasementType.Oceanic ? OceanicColor : ContinentalColor;
        }
        
        /// <summary>
        /// Generate color based on continental kind.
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
        /// Generate color based on sediment thickness (0-1).
        /// Light tan (none) -> Dark brown (thick sediment).
        /// </summary>
        public static Color GenerateFromSedimentThickness(float sedimentThickness) {
            float t = Mathf.Clamp01(sedimentThickness);
            return Color.Lerp(new Color(0.9f, 0.85f, 0.7f), new Color(0.4f, 0.3f, 0.15f), t);
        }
        
        /// <summary>
        /// Generate color based on oceanic age (0-1).
        /// Red (young/hot) -> Blue (old/cold).
        /// </summary>
        public static Color GenerateFromOceanicAge(float oceanicAge) {
            float t = Mathf.Clamp01(oceanicAge);
            return Color.Lerp(new Color(0.9f, 0.2f, 0.1f), new Color(0.1f, 0.3f, 0.8f), t);
        }
        
        /// <summary>
        /// Generate color based on tensile strength.
        /// Green (weak) -> Red (strong).
        /// </summary>
        public static Color GenerateFromTensileStrength(float tensileStrength) {
            float t = (tensileStrength - TensileStrengthMin) / (TensileStrengthMax - TensileStrengthMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.3f, 0.8f, 0.3f), new Color(0.9f, 0.2f, 0.2f), t);
        }
        
        /// <summary>
        /// Generate color based on cohesion.
        /// Cyan (weak) -> Magenta (strong).
        /// </summary>
        public static Color GenerateFromCohesion(float cohesion) {
            float t = (cohesion - CohesionMin) / (CohesionMax - CohesionMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.2f, 0.8f, 0.8f), new Color(0.8f, 0.2f, 0.8f), t);
        }
        
        /// <summary>
        /// Generate color based on friction coefficient.
        /// Yellow (low friction) -> Brown (high friction).
        /// </summary>
        public static Color GenerateFromFriction(float frictionCoeff) {
            float t = (frictionCoeff - FrictionMin) / (FrictionMax - FrictionMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.95f, 0.9f, 0.3f), new Color(0.5f, 0.3f, 0.1f), t);
        }
        
        /// <summary>
        /// Generate color based on compressive yield threshold.
        /// Light blue (weak) -> Dark blue (strong).
        /// </summary>
        public static Color GenerateFromCompressYield(float compressYield) {
            float t = (compressYield - CompressYieldMin) / (CompressYieldMax - CompressYieldMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.6f, 0.8f, 1.0f), new Color(0.1f, 0.2f, 0.6f), t);
        }
        
        /// <summary>
        /// Generate color based on mobility.
        /// Blue (sluggish/craton) -> Orange (responsive/orogen).
        /// </summary>
        public static Color GenerateFromMobility(float mobility) {
            float t = (mobility - MobilityMin) / (MobilityMax - MobilityMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.2f, 0.3f, 0.7f), new Color(1.0f, 0.6f, 0.1f), t);
        }
        
        /// <summary>
        /// Generate color based on density proxy.
        /// Light (continental/buoyant) -> Dark (oceanic/dense).
        /// </summary>
        public static Color GenerateFromDensity(float densityProxy) {
            float t = (densityProxy - DensityMin) / (DensityMax - DensityMin);
            t = Mathf.Clamp01(t);
            return Color.Lerp(new Color(0.9f, 0.8f, 0.6f), new Color(0.2f, 0.25f, 0.35f), t);
        }

        /// <summary>
        /// Compute cell color based on the specified mode.
        /// </summary>
        public static Color Compute(Dual topology, int cellIndex, ComputeOptions options) {
            switch (options.ColorMode) {
                case PlanetMeshSettings.CellColorMode.CellIndex:
                    return ComputeCellIndex(cellIndex, options.IsSelected);

                case PlanetMeshSettings.CellColorMode.Stiffness:
                    return ComputeStiffness(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Thickness:
                    return ComputeThickness(cellIndex, options.Resolution);

                case PlanetMeshSettings.CellColorMode.Features:
                    return ComputeFeatures(cellIndex, options.Resolution);
                
                case PlanetMeshSettings.CellColorMode.Basement:
                    return ComputeBasement(cellIndex, options.Resolution);
                
                case PlanetMeshSettings.CellColorMode.ContinentalKind:
                    return ComputeContinentalKind(cellIndex, options.Resolution);
                
                case PlanetMeshSettings.CellColorMode.SedimentThickness:
                    return ComputeSedimentThickness(cellIndex, options.Resolution);
                
                case PlanetMeshSettings.CellColorMode.OceanicAge:
                    return ComputeOceanicAge(cellIndex, options.Resolution);
                
                case PlanetMeshSettings.CellColorMode.TensileStrength:
                    return ComputeTensileStrength(cellIndex, options.Resolution);
                
                case PlanetMeshSettings.CellColorMode.Cohesion:
                    return ComputeCohesion(cellIndex, options.Resolution);
                
                case PlanetMeshSettings.CellColorMode.FrictionCoeff:
                    return ComputeFrictionCoeff(cellIndex, options.Resolution);
                
                case PlanetMeshSettings.CellColorMode.CompressYield:
                    return ComputeCompressYield(cellIndex, options.Resolution);
                
                case PlanetMeshSettings.CellColorMode.Mobility:
                    return ComputeMobility(cellIndex, options.Resolution);
                
                case PlanetMeshSettings.CellColorMode.DensityProxy:
                    return ComputeDensityProxy(cellIndex, options.Resolution);

                default:
                    return GenerateFromIndex(cellIndex);
            }
        }

        /// <summary>
        /// Legacy method for backward compatibility.
        /// </summary>
        public static Color Generate(int cellIndex) => GenerateFromIndex(cellIndex);
        #endregion

        #region Private Methods
        static Color ComputeCellIndex(int cellIndex, Func<int, bool> isSelected) {
            // If cell is part of the selected region, use blue gradient
            if (isSelected != null && isSelected(cellIndex)) {
                return GenerateBlueGradient(cellIndex);
            }
            // Otherwise use rainbow distribution
            return GenerateFromIndex(cellIndex);
        }

        static Color ComputeStiffness(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromStiffness(data.Stiffness);
            } catch {
                // No data available, return default color
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }

        static Color ComputeThickness(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromThickness(data.Thickness);
            } catch {
                // No data available, return default color
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }

        static Color ComputeFeatures(int cellIndex, int resolution) {
            var featureColorMap = GetFeatureColorMap(resolution);
            if (featureColorMap.TryGetValue(cellIndex, out Color featureColor)) {
                return featureColor;
            }
            // Cell is not part of any feature, use light grey
            return NoFeatureColor;
        }
        
        static Color ComputeBasement(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromBasement(data.crustalBasement);
            } catch {
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }
        
        static Color ComputeContinentalKind(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromContinentalKind(data.crustalBasement, data.ContinentalKind);
            } catch {
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }
        
        static Color ComputeSedimentThickness(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromSedimentThickness(data.SedimentThickness);
            } catch {
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }
        
        static Color ComputeOceanicAge(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromOceanicAge(data.OceanicAge);
            } catch {
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }
        
        static Color ComputeTensileStrength(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromTensileStrength(data.TensileStrength);
            } catch {
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }
        
        static Color ComputeCohesion(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromCohesion(data.Cohesion);
            } catch {
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }
        
        static Color ComputeFrictionCoeff(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromFriction(data.FrictionCoeff);
            } catch {
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }
        
        static Color ComputeCompressYield(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromCompressYield(data.CompressYield);
            } catch {
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }
        
        static Color ComputeMobility(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromMobility(data.Mobility);
            } catch {
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }
        
        static Color ComputeDensityProxy(int cellIndex, int resolution) {
            try {
                var data = PlanetDataProvider.Instance.GetCellData(cellIndex, resolution);
                return GenerateFromDensity(data.DensityProxy);
            } catch {
                return new Color(0.5f, 0.5f, 0.5f);
            }
        }
        #endregion
    }
}
