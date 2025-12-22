using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Analysis.TectonicFailure {
    #region FailureModeColors
    
    /// <summary>
    /// Color palette for tectonic failure mode visualization.
    /// </summary>
    public static class FailureModeColors {
        /// <summary>Rift (extension) - red.</summary>
        public static readonly Color Rift = new Color(0.898f, 0.224f, 0.208f, 1f);
        
        /// <summary>Thrust (compression) - blue.</summary>
        public static readonly Color Thrust = new Color(0.118f, 0.533f, 0.898f, 1f);
        
        /// <summary>Transform (shear) - green.</summary>
        public static readonly Color Transform = new Color(0.263f, 0.627f, 0.278f, 1f);
        
        /// <summary>Transtension (oblique divergent) - orange.</summary>
        public static readonly Color Transtension = new Color(0.984f, 0.549f, 0f, 1f);
        
        /// <summary>Transpression (oblique convergent) - purple.</summary>
        public static readonly Color Transpression = new Color(0.557f, 0.141f, 0.667f, 1f);
        
        /// <summary>None (no failure) - grey.</summary>
        public static readonly Color None = new Color(0.620f, 0.620f, 0.620f, 1f);
        
        /// <summary>
        /// Gets the color for a given failure mode.
        /// </summary>
        public static Color GetColor(FailureMode mode) {
            return mode switch {
                FailureMode.Rift => Rift,
                FailureMode.Thrust => Thrust,
                FailureMode.Transform => Transform,
                FailureMode.Transtension => Transtension,
                FailureMode.Transpression => Transpression,
                _ => None
            };
        }
        
        /// <summary>
        /// Gets the color for a specific band contribution (pure rift/thrust/shear).
        /// </summary>
        public static Color GetBandColor(int bandType) {
            return bandType switch {
                0 => Rift,      // rift contribution
                1 => Thrust,    // thrust contribution
                2 => Transform, // shear contribution
                _ => None
            };
        }
    }
    
    #endregion
    
    #region EdgeBandRenderData
    
    /// <summary>
    /// Rendering data for a single band within an edge.
    /// Each edge can have up to 3 bands showing rift/thrust/shear contributions.
    /// </summary>
    public struct EdgeBandRenderData {
        /// <summary>Directed edge reference for this band.</summary>
        public EdgeRef EdgeRef;
        
        /// <summary>Band index (0, 1, or 2).</summary>
        public int BandIndex;
        
        /// <summary>Band type: 0=rift, 1=thrust, 2=shear.</summary>
        public int BandType;
        
        /// <summary>The failure mode this band represents.</summary>
        public FailureMode Mode;
        
        /// <summary>Color for this band.</summary>
        public Color Color;
        
        /// <summary>Width of this band (scaled by contribution weight).</summary>
        public float Width;
        
        /// <summary>Alpha for this band.</summary>
        public float Alpha;
        
        /// <summary>Start point of this band on the sphere.</summary>
        public Double3 StartPoint;
        
        /// <summary>End point of this band on the sphere.</summary>
        public Double3 EndPoint;
        
        /// <summary>The ratio value for this contribution.</summary>
        public double Ratio;
        
        /// <summary>The normalized weight for this contribution.</summary>
        public float Weight;
    }
    
    #endregion
    
    #region EdgeRenderData
    
    /// <summary>
    /// Complete rendering data for a single edge (all bands combined).
    /// </summary>
    public struct EdgeRenderData {
        /// <summary>The canonical edge key.</summary>
        public CanonicalEdgeKey Key;
        
        /// <summary>Midpoint position on the sphere.</summary>
        public Double3 Midpoint;
        
        /// <summary>Edge normal direction (perpendicular to edge, in tangent plane).</summary>
        public Double3 Normal;
        
        /// <summary>Edge tangent direction (along the edge, in tangent plane).</summary>
        public Double3 Tangent;
        
        /// <summary>Arc length of the edge.</summary>
        public double ArcLength;
        
        /// <summary>Position of cell A.</summary>
        public Double3 PosA;
        
        /// <summary>Position of cell B.</summary>
        public Double3 PosB;
        
        /// <summary>The dominant failure mode at this edge.</summary>
        public FailureMode DominantMode;
        
        /// <summary>Color for the dominant mode.</summary>
        public Color DominantColor;
        
        /// <summary>
        /// Normalized intensity (0-1) based on MaxRatio.
        /// 0 = no stress, 1 = at or above failure threshold.
        /// </summary>
        public float Intensity;
        
        /// <summary>The raw MaxRatio value.</summary>
        public double MaxRatio;
        
        /// <summary>Residual normal velocity component (positive = opening).</summary>
        public double DvNormal;
        
        /// <summary>Residual tangent velocity component (signed shear).</summary>
        public double DvTangent;
        
        /// <summary>Whether this edge would fail now (ratio >= 1).</summary>
        public bool WouldFailNow;
        
        /// <summary>Whether this edge is a hotspot.</summary>
        public bool IsHotspot;
        
        /// <summary>Band data for this edge (up to 3 bands).</summary>
        public EdgeBandRenderData[] Bands;
        
        /// <summary>
        /// Creates render data from an EdgeAnalysisRecord.
        /// </summary>
        public static EdgeRenderData FromRecord(EdgeAnalysisRecord record, 
            Dictionary<int, Double3> positions,
            float maxRatioForNormalization = 2.0f,
            float bandSpacing = 0.002f,
            float baseWidth = 2f,
            float maxWidth = 6f) {
            
            var data = new EdgeRenderData {
                Key = record.Key,
                Midpoint = record.Midpoint,
                Normal = record.Normal,
                Tangent = record.Tangent,
                ArcLength = record.ArcLength,
                PosA = positions.TryGetValue(record.Key.ACell, out var pa) ? pa : Double3.zero,
                PosB = positions.TryGetValue(record.Key.BCell, out var pb) ? pb : Double3.zero,
                DominantMode = record.DominantMode,
                DominantColor = FailureModeColors.GetColor(record.DominantMode),
                Intensity = (float)Math.Clamp(record.MaxRatio / maxRatioForNormalization, 0, 1),
                MaxRatio = record.MaxRatio,
                DvNormal = record.DvNormal,
                DvTangent = record.DvTangent,
                WouldFailNow = record.WouldFailNow,
                IsHotspot = record.IsHotspot
            };
            
            // Compute band data
            data.Bands = ComputeBands(record, data.PosA, data.PosB, data.Normal, 
                bandSpacing, baseWidth, maxWidth, data.Intensity);
            
            return data;
        }
        
        /// <summary>
        /// Computes band rendering data for an edge.
        /// </summary>
        private static EdgeBandRenderData[] ComputeBands(EdgeAnalysisRecord record,
            Double3 posA, Double3 posB, Double3 normal,
            float bandSpacing, float baseWidth, float maxWidth, float intensity) {
            
            // Sort contributions by ratio descending
            var contributions = new (int type, double ratio, float weight, FailureMode mode)[] {
                (0, record.RiftRatio, record.WeightRift, FailureMode.Rift),
                (1, record.ThrustRatio, record.WeightThrust, FailureMode.Thrust),
                (2, record.ShearRatio, record.WeightShear, FailureMode.Transform)
            };
            
            Array.Sort(contributions, (a, b) => b.ratio.CompareTo(a.ratio));
            
            var bands = new EdgeBandRenderData[3];
            
            for (int bandIndex = 0; bandIndex < 3; bandIndex++) {
                var contrib = contributions[0];
                float bandOffset = (bandIndex - 1) * bandSpacing; // -1, 0, +1
                
                // Offset endpoints along normal in tangent plane
                Double3 offsetA = posA + normal * bandOffset;
                Double3 offsetB = posB + normal * bandOffset;
                
                // Project back to sphere
                Double3 startPoint = offsetA.normalized;
                Double3 endPoint = offsetB.normalized;
                
                // Width scaled by weight and intensity
                float width = Mathf.Lerp(baseWidth, maxWidth, intensity * contrib.weight);
                
                // Alpha scaled by weight
                float alpha = Mathf.Lerp(0.3f, 1f, contrib.weight);
                alpha = 1f;
                
                bands[bandIndex] = new EdgeBandRenderData {
                    EdgeRef = new EdgeRef(record.Key.ACell, record.Key.ANeighbourIndex),
                    BandIndex = bandIndex,
                    BandType = contrib.type,
                    Mode = contrib.mode,
                    Color = FailureModeColors.GetBandColor(contrib.type),
                    Width = width,
                    Alpha = alpha,
                    StartPoint = startPoint,
                    EndPoint = endPoint,
                    Ratio = contrib.ratio,
                    Weight = contrib.weight
                };
            }
            
            return bands;
        }
    }
    
    #endregion
    
    #region TectonicVisualizationSettings
    
    /// <summary>
    /// Settings for tectonic failure visualization.
    /// Controls which layers are visible and their appearance.
    /// </summary>
    [Serializable]
    public class TectonicVisualizationSettings {
        #region Edge Band Toggles
        
        /// <summary>Show edge bands (multi-color per edge).</summary>
        public bool ShowEdgeBands = true;
        
        /// <summary>Show single-color edges based on dominant mode.</summary>
        public bool ShowDominantModeEdges = false;
        
        /// <summary>Show edge intensity (thickness/alpha variation).</summary>
        public bool ShowEdgeIntensity = true;
        
        #endregion
        
        #region Directional Cue Toggles
        
        /// <summary>Show shear direction arrows along tangent.</summary>
        public bool ShowShearArrows = false;
        
        /// <summary>Show open/close ticks along normal.</summary>
        public bool ShowNormalTicks = false;
        
        #endregion
        
        #region Velocity Arrow Toggles
        
        /// <summary>Show raw velocity arrows.</summary>
        public bool ShowRawVelocity = false;
        
        /// <summary>Show rigid velocity arrows (omega cross r).</summary>
        public bool ShowRigidVelocity = false;
        
        /// <summary>Show residual velocity arrows (default on).</summary>
        public bool ShowResidualVelocity = true;
        
        #endregion
        
        #region Filters
        
        /// <summary>Only show edges that would fail now.</summary>
        public bool ShowFailNowOnly = false;
        
        /// <summary>Only show hotspot edges.</summary>
        public bool ShowHotspotsOnly = false;
        
        /// <summary>Minimum intensity threshold for displaying edges (0-1).</summary>
        public float MinIntensityThreshold = 0f;
        
        #endregion
        
        #region Appearance
        
        /// <summary>Base line thickness for edges.</summary>
        public float EdgeThickness = 2f;
        
        /// <summary>Maximum line thickness for high-intensity edges.</summary>
        public float MaxEdgeThickness = 6f;
        
        /// <summary>Spacing between bands in world units.</summary>
        public float BandSpacing = 0.002f;
        
        /// <summary>Scale factor for velocity arrows.</summary>
        public float VelocityArrowScale = 100f;
        
        /// <summary>Scale factor for directional cue arrows.</summary>
        public float CueArrowScale = 0.02f;
        
        /// <summary>Alpha multiplier for edges.</summary>
        public float EdgeAlpha = 1f;
        
        /// <summary>Alpha multiplier for velocity arrows.</summary>
        public float VelocityAlpha = 0.8f;
        
        #endregion
        
        #region Velocity Arrow Colors
        
        /// <summary>Color for raw velocity arrows.</summary>
        public Color RawVelocityColor = new Color(0.5f, 0.5f, 0.5f, 0.8f);
        
        /// <summary>Color for rigid velocity arrows.</summary>
        public Color RigidVelocityColor = new Color(0.2f, 0.6f, 1f, 0.8f);
        
        /// <summary>Color for residual velocity arrows.</summary>
        public Color ResidualVelocityColor = new Color(1f, 0.4f, 0.2f, 0.8f);
        
        #endregion
        
        #region Analysis Parameters
        
        /// <summary>Hotspot threshold for edge classification.</summary>
        public double HotspotThreshold = 0.7;
        
        /// <summary>Maximum ratio for intensity normalization.</summary>
        public double MaxRatioForNormalization = 2.0;
        
        /// <summary>Normal traction coefficient (cn).</summary>
        public double Cn = 1.0;
        
        /// <summary>Tangential traction coefficient (ct).</summary>
        public double Ct = 1.0;
        
        #endregion
        
        #region Methods
        
        /// <summary>
        /// Computes edge thickness based on intensity and settings.
        /// </summary>
        public float GetEdgeThickness(float intensity) {
            if (!ShowEdgeIntensity)
                return EdgeThickness;
            return Mathf.Lerp(EdgeThickness, MaxEdgeThickness, intensity);
        }
        
        /// <summary>
        /// Computes edge alpha based on intensity and settings.
        /// </summary>
        public float GetEdgeAlpha(float intensity) {
            if (!ShowEdgeIntensity)
                return EdgeAlpha;
            return Mathf.Lerp(0.3f, 1f, intensity) * EdgeAlpha;
        }
        
        /// <summary>
        /// Determines if an edge should be rendered based on current filter settings.
        /// </summary>
        public bool ShouldRenderEdge(EdgeRenderData edge) {
            if (ShowFailNowOnly && !edge.WouldFailNow)
                return false;
            if (ShowHotspotsOnly && !edge.IsHotspot && !edge.WouldFailNow)
                return false;
            if (edge.Intensity < MinIntensityThreshold)
                return false;
            return true;
        }
        
        #endregion
    }
    
    #endregion
    
    #region TectonicVisualizationData
    
    /// <summary>
    /// Complete visualization data for a tectonic failure analysis result.
    /// Pre-computes all rendering data for efficient Scene view drawing.
    /// </summary>
    public class TectonicVisualizationData {
        /// <summary>Pre-computed edge render data.</summary>
        public List<EdgeRenderData> Edges = new();
        
        /// <summary>Per-cell debug data for velocity arrows.</summary>
        public Dictionary<int, PerCellDebugData> CellDebugData = new();
        
        /// <summary>Per-cell positions for arrow positioning.</summary>
        public Dictionary<int, Double3> CellPositions = new();
        
        /// <summary>Fitted angular velocity vector.</summary>
        public Double3 OmegaFit;
        
        /// <summary>Rigid fit quality score (0-1).</summary>
        public double RigidFitScore;
        
        /// <summary>RMS of residual velocities.</summary>
        public double ResidualRMS;
        
        /// <summary>Mean velocity magnitude.</summary>
        public double MeanSpeed;
        
        /// <summary>Number of edges that would fail now.</summary>
        public int FailedEdgeCount;
        
        /// <summary>Number of hotspot edges.</summary>
        public int HotspotEdgeCount;
        
        /// <summary>Maximum failure ratio across all edges.</summary>
        public double MaxFailureRatio;
        
        /// <summary>
        /// Creates visualization data from a TectonicFailureResult.
        /// </summary>
        public static TectonicVisualizationData FromResult(
            TectonicFailureResult result,
            TectonicVisualizationSettings settings = null) {
            
            settings ??= new TectonicVisualizationSettings();
            
            var data = new TectonicVisualizationData {
                OmegaFit = result.OmegaFit,
                RigidFitScore = result.RigidFitScore,
                ResidualRMS = result.RigidFitRMS,
                MeanSpeed = result.MeanSpeed,
                FailedEdgeCount = result.FailedEdgeCount,
                HotspotEdgeCount = result.HotspotEdgeCount,
                MaxFailureRatio = result.MaxFailureRatio,
                CellDebugData = new Dictionary<int, PerCellDebugData>(result.CellDebugData),
                CellPositions = new Dictionary<int, Double3>(result.CellPositions)
            };
            
            // Convert edge records to render data
            float maxRatioNorm = (float)settings.MaxRatioForNormalization;
            float bandSpacing = settings.BandSpacing;
            float baseWidth = settings.EdgeThickness;
            float maxWidth = settings.MaxEdgeThickness;
            
            foreach (var record in result.EdgeList) {
                var renderData = EdgeRenderData.FromRecord(record, result.CellPositions,
                    maxRatioNorm, bandSpacing, baseWidth, maxWidth);
                data.Edges.Add(renderData);
            }
            
            return data;
        }
        
        /// <summary>
        /// Clears all data.
        /// </summary>
        public void Clear() {
            Edges.Clear();
            CellDebugData.Clear();
            CellPositions.Clear();
            OmegaFit = Double3.zero;
            RigidFitScore = 0;
            ResidualRMS = 0;
            MeanSpeed = 0;
            FailedEdgeCount = 0;
            HotspotEdgeCount = 0;
            MaxFailureRatio = 0;
        }
    }
    
    #endregion
}
