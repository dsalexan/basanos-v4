using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.Analysis.TectonicFailure {
    #region CellResidualResult
    
    /// <summary>
    /// Per-cell results from residual-based failure analysis.
    /// </summary>
    public struct CellResidualResult {
        /// <summary>Cell index.</summary>
        public int CellIndex;
        
        /// <summary>Original velocity (tangent to sphere).</summary>
        public Double3 OriginalVelocity;
        
        /// <summary>Rigid component of velocity (ω × r).</summary>
        public Double3 RigidVelocity;
        
        /// <summary>Residual velocity (original - rigid).</summary>
        public Double3 ResidualVelocity;
        
        /// <summary>Magnitude of residual velocity.</summary>
        public double ResidualMagnitude;
        
        /// <summary>Sum of positive (opening) residual normal components from incident edges.</summary>
        public double DivergenceProxy;
        
        /// <summary>Sum of negative (closing) residual normal components from incident edges.</summary>
        public double CompressionProxy;
        
        /// <summary>Sum of absolute residual tangential components from incident edges.</summary>
        public double ShearProxy;
        
        /// <summary>Maximum failure ratio on any incident edge.</summary>
        public double MaxFailureRatio;
        
        /// <summary>Dominant failure mode among incident edges.</summary>
        public FailureMode DominantMode;
        
        /// <summary>Direction of likely fault orientation (tangent to sphere, normalized).</summary>
        public Double3 LikelyFaultDirection;
        
        /// <summary>Whether this cell has any incident edges that would fail now.</summary>
        public bool HasFailingEdge;
        
        /// <summary>Whether this cell has any incident hotspot edges.</summary>
        public bool HasHotspotEdge;
    }
    
    #endregion
    
    #region TectonicFailureResult
    
    /// <summary>
    /// Complete results of residual-based tectonic failure analysis for a feature.
    /// </summary>
    public class TectonicFailureResult {
        #region Analysis Status
        
        /// <summary>Whether the analysis completed successfully.</summary>
        public bool Success;
        
        /// <summary>Error message if analysis failed.</summary>
        public string ErrorMessage;
        
        #endregion
        
        #region Rigid Motion Fit Results
        
        /// <summary>Fitted angular velocity vector (world coordinates).</summary>
        public Double3 OmegaFit;
        
        /// <summary>RMS of residual velocity magnitudes.</summary>
        public double RigidFitRMS;
        
        /// <summary>
        /// Rigid fit score: 1 - (RMS / MeanSpeed), clamped to [0, 1].
        /// Higher = more rigid-like motion (less internal deformation).
        /// </summary>
        public double RigidFitScore;
        
        /// <summary>Mean velocity magnitude before subtracting rigid motion.</summary>
        public double MeanSpeed;
        
        /// <summary>Mean residual velocity magnitude.</summary>
        public double MeanResidual;
        
        /// <summary>Maximum residual velocity magnitude.</summary>
        public double MaxResidual;
        
        #endregion
        
        #region Velocity Data
        
        /// <summary>Per-cell original velocities (tangent to sphere).</summary>
        public Dictionary<int, Double3> CellVelocities = new();
        
        /// <summary>Per-cell residual velocities after subtracting rigid motion.</summary>
        public Dictionary<int, Double3> CellResidualVelocities = new();
        
        #endregion
        
        #region Edge Results
        
        /// <summary>Results for all internal edges analyzed.</summary>
        public List<EdgeFailureResult> EdgeResults = new();
        
        /// <summary>Edges that have failed (ratio >= 1, subset of EdgeResults).</summary>
        public List<EdgeFailureResult> FailedEdges = new();
        
        /// <summary>Future hotspot edges (high ratio but < 1, subset of EdgeResults).</summary>
        public List<EdgeFailureResult> HotspotEdges = new();
        
        #endregion
        
        #region Cell Results
        
        /// <summary>Per-cell failure proxies and residual data.</summary>
        public Dictionary<int, CellResidualResult> CellResults = new();
        
        #endregion
        
        #region Summary Statistics
        
        /// <summary>Number of edges analyzed.</summary>
        public int TotalEdges => EdgeResults.Count;
        
        /// <summary>Number of failed edges (ratio >= 1).</summary>
        public int FailedEdgeCount => FailedEdges.Count;
        
        /// <summary>Number of hotspot edges (high ratio, < 1).</summary>
        public int HotspotEdgeCount => HotspotEdges.Count;
        
        /// <summary>Number of edges that would cause feature splitting.</summary>
        public int SplittingEdgeCount {
            get {
                int count = 0;
                foreach (var edge in FailedEdges) {
                    if (edge.CausesSplit) count++;
                }
                return count;
            }
        }
        
        /// <summary>Maximum failure ratio across all edges.</summary>
        public double MaxFailureRatio;
        
        /// <summary>Mean failure ratio across all edges.</summary>
        public double MeanFailureRatio;
        
        /// <summary>Count of edges by failure mode.</summary>
        public Dictionary<FailureMode, int> FailureModeCounts = new();
        
        /// <summary>Number of cells in the feature.</summary>
        public int CellCount;
        
        #endregion
        
        #region Residual Statistics
        
        /// <summary>Histogram of residual magnitudes (bucket index -> count).</summary>
        public int[] ResidualHistogram;
        
        /// <summary>Number of buckets in the residual histogram.</summary>
        public const int ResidualHistogramBuckets = 10;
        
        /// <summary>Histogram of failure ratios (bucket index -> count).</summary>
        public int[] FailureRatioHistogram;
        
        /// <summary>Number of buckets in the failure ratio histogram.</summary>
        public const int FailureRatioHistogramBuckets = 10;
        
        #endregion
        
        #region Configuration Used
        
        /// <summary>Hotspot threshold used (ratio value).</summary>
        public double HotspotThreshold;
        
        /// <summary>Hotspot percentile used (0-1).</summary>
        public double HotspotPercentile;
        
        /// <summary>Velocity scale factor used.</summary>
        public double VelocityScale;
        
        #endregion
        
        #region Initialization
        
        /// <summary>
        /// Initializes histograms to zero.
        /// </summary>
        public void InitializeHistograms() {
            ResidualHistogram = new int[ResidualHistogramBuckets];
            FailureRatioHistogram = new int[FailureRatioHistogramBuckets];
        }
        
        /// <summary>
        /// Initializes failure mode counts.
        /// </summary>
        public void InitializeFailureModeCounts() {
            FailureModeCounts.Clear();
            foreach (FailureMode mode in Enum.GetValues(typeof(FailureMode))) {
                FailureModeCounts[mode] = 0;
            }
        }
        
        #endregion
    }
    
    #endregion
}

