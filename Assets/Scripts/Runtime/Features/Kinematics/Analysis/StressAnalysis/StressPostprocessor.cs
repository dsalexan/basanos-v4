using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Analysis.StressAnalysis {
    #region StressPostprocessor
    
    /// <summary>
    /// Post-processing utilities for stress visualization.
    /// Converts stress results to colors and provides various stress metrics.
    /// </summary>
    public static class StressPostprocessor {
        #region Enums
        
        /// <summary>
        /// Type of stress scalar to visualize.
        /// </summary>
        public enum StressType {
            /// <summary>Maximum principal stress (largest eigenvalue).</summary>
            MaxPrincipal,
            /// <summary>Minimum principal stress (smallest eigenvalue).</summary>
            MinPrincipal,
            /// <summary>2D von Mises equivalent stress.</summary>
            VonMises,
            /// <summary>Hydrostatic (mean) stress.</summary>
            Hydrostatic,
            /// <summary>Maximum shear stress.</summary>
            MaxShear
        }
        
        /// <summary>
        /// Color scheme for stress visualization.
        /// </summary>
        public enum ColorScheme {
            /// <summary>Blue (low) to Red (high).</summary>
            BlueToRed,
            /// <summary>Cool (low) to Hot (high) thermal colors.</summary>
            Thermal,
            /// <summary>Green (low) to Yellow to Red (high).</summary>
            Traffic,
            /// <summary>White (low) to Red (high).</summary>
            Intensity,
            /// <summary>Grayscale (black low, white high).</summary>
            Grayscale
        }
        
        #endregion
        
        #region Stress Metrics
        
        /// <summary>
        /// Computes a stress scalar from the 2x2 stress tensor.
        /// </summary>
        public static double ComputeStressScalar(double sxx, double sxy, double syy, StressType type) {
            switch (type) {
                case StressType.MaxPrincipal:
                    return Matrix3x3.MaxEigenvalue2x2Symmetric(sxx, sxy, syy);
                
                case StressType.MinPrincipal:
                    var (_, e2) = Matrix3x3.Eigenvalues2x2Symmetric(sxx, sxy, syy);
                    return e2;
                
                case StressType.VonMises:
                    return Matrix3x3.VonMises2x2(sxx, sxy, syy);
                
                case StressType.Hydrostatic:
                    return 0.5 * (sxx + syy);
                
                case StressType.MaxShear:
                    var (p1, p2) = Matrix3x3.Eigenvalues2x2Symmetric(sxx, sxy, syy);
                    return 0.5 * Math.Abs(p1 - p2);
                
                default:
                    return Math.Abs(sxx) + Math.Abs(syy);
            }
        }
        
        /// <summary>
        /// Recomputes stress scalars for all cells with a different stress type.
        /// </summary>
        public static Dictionary<int, double> RecomputeStressScalars(
            QuasiStaticAnalysis.AnalysisResult result, StressType type) {
            
            var stresses = new Dictionary<int, double>();
            
            foreach (var kvp in result.CellStressTensors) {
                int cellIndex = kvp.Key;
                var (sxx, sxy, syy) = kvp.Value;
                stresses[cellIndex] = ComputeStressScalar(sxx, sxy, syy, type);
            }
            
            return stresses;
        }
        
        /// <summary>
        /// Gets the min and max stress values from a stress dictionary.
        /// </summary>
        public static (double min, double max) GetStressRange(Dictionary<int, double> stresses) {
            double min = double.MaxValue;
            double max = double.MinValue;
            
            foreach (var stress in stresses.Values) {
                if (stress < min) min = stress;
                if (stress > max) max = stress;
            }
            
            if (Math.Abs(max - min) < Double3.kEpsilon) {
                min = 0;
                if (max < Double3.kEpsilon) max = 1;
            }
            
            return (min, max);
        }
        
        #endregion
        
        #region Color Mapping
        
        /// <summary>
        /// Converts stress values to colors for visualization.
        /// </summary>
        /// <param name="result">Analysis result with stress values.</param>
        /// <param name="scheme">Color scheme to use.</param>
        /// <param name="useLogScale">Whether to use logarithmic scaling.</param>
        /// <returns>Dictionary mapping cell index to color.</returns>
        public static Dictionary<int, Color> ComputeStressColors(
            QuasiStaticAnalysis.AnalysisResult result,
            ColorScheme scheme = ColorScheme.BlueToRed,
            bool useLogScale = false) {
            
            return ComputeStressColors(result.CellStress, result.MinStress, result.MaxStress, scheme, useLogScale);
        }
        
        /// <summary>
        /// Converts stress values to colors with custom range.
        /// </summary>
        public static Dictionary<int, Color> ComputeStressColors(
            Dictionary<int, double> stresses,
            double minStress,
            double maxStress,
            ColorScheme scheme = ColorScheme.BlueToRed,
            bool useLogScale = false) {
            
            var colors = new Dictionary<int, Color>();
            
            double range = maxStress - minStress;
            if (range < Double3.kEpsilon) range = 1.0;
            
            foreach (var kvp in stresses) {
                int cellIndex = kvp.Key;
                double stress = kvp.Value;
                
                // Normalize to [0, 1]
                double t = (stress - minStress) / range;
                t = Math.Clamp(t, 0, 1);
                
                // Apply log scale if requested
                if (useLogScale && t > 0) {
                    t = Math.Log10(1 + 9 * t); // Maps [0,1] to [0,1] with log curve
                }
                
                colors[cellIndex] = GetColorFromScheme(t, scheme);
            }
            
            return colors;
        }
        
        /// <summary>
        /// Converts a normalized value [0,1] to a color based on the scheme.
        /// </summary>
        public static Color GetColorFromScheme(double t, ColorScheme scheme) {
            t = Math.Clamp(t, 0, 1);
            
            switch (scheme) {
                case ColorScheme.BlueToRed:
                    return Color.Lerp(Color.blue, Color.red, (float)t);
                
                case ColorScheme.Thermal:
                    return GetThermalColor(t);
                
                case ColorScheme.Traffic:
                    if (t < 0.5) {
                        return Color.Lerp(Color.green, Color.yellow, (float)(t * 2));
                    } else {
                        return Color.Lerp(Color.yellow, Color.red, (float)((t - 0.5) * 2));
                    }
                
                case ColorScheme.Intensity:
                    return Color.Lerp(Color.white, Color.red, (float)t);
                
                case ColorScheme.Grayscale:
                    float gray = (float)t;
                    return new Color(gray, gray, gray, 1f);
                
                default:
                    return Color.Lerp(Color.blue, Color.red, (float)t);
            }
        }
        
        /// <summary>
        /// Gets a thermal color (black -> blue -> cyan -> green -> yellow -> red -> white).
        /// </summary>
        private static Color GetThermalColor(double t) {
            if (t < 0.2) {
                // Black to blue
                float f = (float)(t / 0.2);
                return new Color(0, 0, f, 1);
            } else if (t < 0.4) {
                // Blue to cyan
                float f = (float)((t - 0.2) / 0.2);
                return new Color(0, f, 1, 1);
            } else if (t < 0.6) {
                // Cyan to green
                float f = (float)((t - 0.4) / 0.2);
                return new Color(0, 1, 1 - f, 1);
            } else if (t < 0.8) {
                // Green to yellow
                float f = (float)((t - 0.6) / 0.2);
                return new Color(f, 1, 0, 1);
            } else {
                // Yellow to red
                float f = (float)((t - 0.8) / 0.2);
                return new Color(1, 1 - f, 0, 1);
            }
        }
        
        #endregion
        
        #region Cell Color Array
        
        /// <summary>
        /// Creates a full cell color array for the entire dual mesh,
        /// with stress colors for feature cells and a default color for others.
        /// </summary>
        public static Color[] CreateCellColorArray(
            int totalCells,
            Dictionary<int, Color> stressColors,
            Color defaultColor) {
            
            var colors = new Color[totalCells];
            
            for (int i = 0; i < totalCells; i++) {
                if (stressColors.TryGetValue(i, out var stressColor)) {
                    colors[i] = stressColor;
                } else {
                    colors[i] = defaultColor;
                }
            }
            
            return colors;
        }
        
        /// <summary>
        /// Creates a cell color array highlighting craton cells differently.
        /// </summary>
        public static Color[] CreateCellColorArrayWithCratons(
            int totalCells,
            Dictionary<int, Color> stressColors,
            HashSet<int> cratonCells,
            Color defaultColor,
            Color cratonColor) {
            
            var colors = new Color[totalCells];
            
            for (int i = 0; i < totalCells; i++) {
                if (cratonCells != null && cratonCells.Contains(i)) {
                    colors[i] = cratonColor;
                } else if (stressColors.TryGetValue(i, out var stressColor)) {
                    colors[i] = stressColor;
                } else {
                    colors[i] = defaultColor;
                }
            }
            
            return colors;
        }
        
        #endregion
        
        #region Displacement Visualization
        
        /// <summary>
        /// Computes displacement magnitude colors.
        /// </summary>
        public static Dictionary<int, Color> ComputeDisplacementColors(
            QuasiStaticAnalysis.AnalysisResult result,
            ColorScheme scheme = ColorScheme.BlueToRed) {
            
            var colors = new Dictionary<int, Color>();
            double maxMag = result.MaxDisplacement;
            if (maxMag < Double3.kEpsilon) maxMag = 1;
            
            foreach (var kvp in result.CellDisplacements) {
                double mag = kvp.Value.magnitude;
                double t = mag / maxMag;
                colors[kvp.Key] = GetColorFromScheme(t, scheme);
            }
            
            return colors;
        }
        
        #endregion
        
        #region Statistics
        
        /// <summary>
        /// Computes statistics for the stress results.
        /// </summary>
        public static (double mean, double stdDev, double median) ComputeStatistics(
            Dictionary<int, double> stresses) {
            
            if (stresses.Count == 0) return (0, 0, 0);
            
            // Mean
            double sum = 0;
            foreach (var s in stresses.Values) sum += s;
            double mean = sum / stresses.Count;
            
            // Standard deviation
            double sumSqDiff = 0;
            foreach (var s in stresses.Values) {
                double diff = s - mean;
                sumSqDiff += diff * diff;
            }
            double stdDev = Math.Sqrt(sumSqDiff / stresses.Count);
            
            // Median
            var sorted = new List<double>(stresses.Values);
            sorted.Sort();
            double median = sorted[sorted.Count / 2];
            
            return (mean, stdDev, median);
        }
        
        #endregion
    }
    
    #endregion
}
