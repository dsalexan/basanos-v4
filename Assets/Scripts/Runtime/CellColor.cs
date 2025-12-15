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

        /// <summary>Light grey color for cells not part of any feature.</summary>
        static readonly Color NoFeatureColor = new Color(0.85f, 0.85f, 0.85f);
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
        #endregion
    }
}
