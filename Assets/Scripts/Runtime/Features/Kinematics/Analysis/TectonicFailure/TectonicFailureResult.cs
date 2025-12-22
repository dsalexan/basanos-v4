using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.Analysis.TectonicFailure {
    #region PerCellDebugData
    
    /// <summary>
    /// Optional per-cell debug data for velocity arrow rendering.
    /// Does not contain failure mode classification - that is edge-only.
    /// </summary>
    public struct PerCellDebugData {
        /// <summary>Cell index.</summary>
        public int CellIndex;
        
        /// <summary>Original velocity (tangent to sphere).</summary>
        public Double3 RawVelocity;
        
        /// <summary>Rigid component of velocity (omega cross r).</summary>
        public Double3 RigidVelocity;
        
        /// <summary>Residual velocity (raw minus rigid).</summary>
        public Double3 ResidualVelocity;
        
        /// <summary>Magnitude of residual velocity.</summary>
        public double ResidualMagnitude;
    }
    
    #endregion
    
    #region CellAggregateData
    
    /// <summary>
    /// Aggregated failure data for a cell, derived from incident edge records.
    /// Used for cell-level visualization (colors, overlays).
    /// </summary>
    public struct CellAggregateData {
        /// <summary>Cell index.</summary>
        public int CellIndex;
        
        /// <summary>Sum of incident edge rift ratios.</summary>
        public double RiftAccum;
        
        /// <summary>Sum of incident edge thrust ratios.</summary>
        public double ThrustAccum;
        
        /// <summary>Sum of incident edge shear ratios.</summary>
        public double ShearAccum;
        
        /// <summary>Maximum ratio among all incident edges.</summary>
        public double MaxIncidentRatio;
        
        /// <summary>Number of internal edges incident to this cell.</summary>
        public int IncidentEdgeCount;
        
        /// <summary>Sum of normal traction Tn values (positive = net opening, negative = net closing).</summary>
        public double NetTnSum;
        
        /// <summary>Whether any incident edge would fail now.</summary>
        public bool HasFailingEdge;
        
        /// <summary>Whether any incident edge is a hotspot.</summary>
        public bool HasHotspotEdge;
    }
    
    #endregion
    
    #region TectonicFailureResult
    
    /// <summary>
    /// Complete results of edge-first residual-based tectonic failure analysis for a feature.
    /// All failure metrics are per-edge; cell-level data is derived from edge aggregation.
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
        /// Rigid fit score: 1 minus (RMS / MeanSpeed), clamped to [0, 1].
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
        
        #region Edge Results
        
        /// <summary>Results for all internal edges analyzed, keyed by canonical edge key.</summary>
        public Dictionary<CanonicalEdgeKey, EdgeAnalysisRecord> EdgeRecords = new();
        
        /// <summary>List of all edge records for ordered iteration (sorted by MaxRatio descending after analysis).</summary>
        public List<EdgeAnalysisRecord> EdgeList = new();
        
        /// <summary>Edges that have failed (ratio >= 1).</summary>
        public List<EdgeAnalysisRecord> FailedEdges = new();
        
        /// <summary>Future hotspot edges (high ratio but less than 1).</summary>
        public List<EdgeAnalysisRecord> HotspotEdges = new();
        
        /// <summary>
        /// Lookup by directed edge (cell, neighbourIndex) for mesh painting.
        /// Maps both directions of each edge for efficient access during visualization.
        /// </summary>
        public Dictionary<(int cell, int neighbourIndex), EdgeAnalysisRecord> DirectedEdgeLookup = new();
        
        #endregion
        
        #region Cell Aggregation Results
        
        /// <summary>
        /// Aggregated failure data per cell, derived from incident edge records.
        /// Used for cell-level visualization (colors, overlays).
        /// </summary>
        public Dictionary<int, CellAggregateData> CellAggregates = new();
        
        #endregion
        
        #region Per-Cell Debug Data (Optional)
        
        /// <summary>Per-cell velocity data for debug arrow rendering.</summary>
        public Dictionary<int, PerCellDebugData> CellDebugData = new();
        
        /// <summary>Cell positions for arrow positioning.</summary>
        public Dictionary<int, Double3> CellPositions = new();
        
        #endregion
        
        #region Summary Statistics
        
        /// <summary>Number of edges analyzed.</summary>
        public int TotalEdges => EdgeList.Count;
        
        /// <summary>Number of failed edges (ratio >= 1).</summary>
        public int FailedEdgeCount => FailedEdges.Count;
        
        /// <summary>Number of hotspot edges (high ratio, less than 1).</summary>
        public int HotspotEdgeCount => HotspotEdges.Count;
        
        /// <summary>Number of edges that would cause feature splitting.</summary>
        public int SplittingEdgeCount {
            get {
                int count = 0;
                foreach (var edge in FailedEdges)
                    if (edge.CausesSplit)
                        count++;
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
        
        #region Histogram Data
        
        /// <summary>Histogram of residual magnitudes (bucket index to count).</summary>
        public int[] ResidualHistogram;
        
        /// <summary>Number of buckets in the residual histogram.</summary>
        public const int ResidualHistogramBuckets = 10;
        
        /// <summary>Histogram of failure ratios (bucket index to count).</summary>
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
        
        /// <summary>Normal traction coefficient used (cn).</summary>
        public double Cn;
        
        /// <summary>Tangential traction coefficient used (ct).</summary>
        public double Ct;
        
        /// <summary>Maximum ratio for visualization normalization.</summary>
        public double VizMaxRatio;
        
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
            foreach (FailureMode mode in Enum.GetValues(typeof(FailureMode)))
                FailureModeCounts[mode] = 0;
        }
        
        #endregion
        
        #region Query Methods
        
        /// <summary>
        /// Tries to get the edge record for a directed edge reference.
        /// </summary>
        /// <param name="cell">Source cell index.</param>
        /// <param name="neighbourIndex">Index into Dual.Neighbourhood[cell].</param>
        /// <param name="cache">Neighbour index cache for key lookup.</param>
        /// <param name="record">The edge analysis record if found.</param>
        /// <param name="isCanonicalSide">Whether the queried cell is the canonical A-side.</param>
        /// <returns>True if edge record was found.</returns>
        public bool TryGetEdgeRecord(int cell, int neighbourIndex, NeighbourIndexCache cache,
            out EdgeAnalysisRecord record, out bool isCanonicalSide) {
            
            if (!cache.TryMakeCanonicalEdgeKey(cell, neighbourIndex, out var key)) {
                record = default;
                isCanonicalSide = false;
                return false;
            }
            
            isCanonicalSide = key.ACell == cell;
            return EdgeRecords.TryGetValue(key, out record);
        }
        
        /// <summary>
        /// Gets all edge records as a list sorted by MaxRatio descending.
        /// </summary>
        public List<EdgeAnalysisRecord> GetEdgesSortedByRatio() {
            var sorted = new List<EdgeAnalysisRecord>(EdgeList);
            sorted.Sort((a, b) => b.MaxRatio.CompareTo(a.MaxRatio));
            return sorted;
        }
        
        /// <summary>
        /// Tries to get the edge record using the directed edge lookup.
        /// More efficient than TryGetEdgeRecord when NeighbourIndexCache is not available.
        /// </summary>
        /// <param name="cell">Source cell index.</param>
        /// <param name="neighbourIndex">Index into Dual.Neighbourhood[cell].</param>
        /// <param name="record">The edge analysis record if found.</param>
        /// <returns>True if edge record was found.</returns>
        public bool TryGetDirectedEdgeRecord(int cell, int neighbourIndex, out EdgeAnalysisRecord record) {
            return DirectedEdgeLookup.TryGetValue((cell, neighbourIndex), out record);
        }
        
        #endregion
    }
    
    #endregion
}

