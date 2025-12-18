using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Analysis.TectonicFailure {
    #region AnalysisSettings
    
    /// <summary>
    /// Configuration settings for tectonic failure analysis.
    /// </summary>
    public class TectonicFailureSettings {
        /// <summary>Global scale factor for velocities.</summary>
        public double VelocityScale = 1.0;
        
        /// <summary>Threshold for hotspot detection (ratio value, e.g., 0.7).</summary>
        public double HotspotThreshold = 0.7;
        
        /// <summary>Top percentile of edges to consider for hotspots (0-1, e.g., 0.1 = top 10%).</summary>
        public double HotspotPercentile = 0.1;
        
        /// <summary>Threshold for considering motion oblique (fraction of max ratio).</summary>
        public double ObliqueThreshold = 0.3;
    }
    
    #endregion
    
    #region TectonicFailureAnalysis
    
    /// <summary>
    /// Main orchestrator for residual-based tectonic failure analysis.
    /// Fits rigid motion to the feature, computes residual deformation velocities,
    /// and applies failure criteria to residuals only.
    /// </summary>
    public class TectonicFailureAnalysis {
        #region Fields
        
        private Feature _feature;
        private CellCollection _cellCollection;
        private Dual _dual;
        private int _resolution;
        private QueryContext _queryContext;
        private FeatureVelocityComputer _velocityComputer;
        private TectonicFailureSettings _settings;
        
        #endregion
        
        #region Main API
        
        /// <summary>
        /// Runs residual-based tectonic failure analysis for a feature.
        /// </summary>
        /// <param name="feature">The feature to analyze.</param>
        /// <param name="cellCollection">The cell collection for the feature.</param>
        /// <param name="velocityScale">Global scale factor for velocities.</param>
        /// <returns>Analysis results including rigid fit, residuals, and edge failures.</returns>
        public TectonicFailureResult Analyze(Feature feature, CellCollection cellCollection, double velocityScale = 1.0) {
            return Analyze(feature, cellCollection, new TectonicFailureSettings { VelocityScale = velocityScale });
        }
        
        /// <summary>
        /// Runs residual-based tectonic failure analysis for a feature with full settings.
        /// </summary>
        /// <param name="feature">The feature to analyze.</param>
        /// <param name="cellCollection">The cell collection for the feature.</param>
        /// <param name="settings">Analysis settings.</param>
        /// <returns>Analysis results including rigid fit, residuals, and edge failures.</returns>
        public TectonicFailureResult Analyze(Feature feature, CellCollection cellCollection, TectonicFailureSettings settings) {
            var result = new TectonicFailureResult();
            result.InitializeHistograms();
            result.InitializeFailureModeCounts();
            
            try {
                _feature = feature;
                _cellCollection = cellCollection;
                _dual = cellCollection.Dual;
                _resolution = _dual.Resolution;
                _settings = settings ?? new TectonicFailureSettings();
                
                // Store configuration used
                result.VelocityScale = _settings.VelocityScale;
                result.HotspotThreshold = _settings.HotspotThreshold;
                result.HotspotPercentile = _settings.HotspotPercentile;
                result.CellCount = _cellCollection.Set.Count;
                
                // Create query context for efficient cell data access
                var provider = PlanetDataProvider.Instance;
                _queryContext = provider.CreateQueryContext(_resolution);
                _velocityComputer = new FeatureVelocityComputer();
                
                // Step 1: Compute per-cell velocities from forces
                result.CellVelocities = _velocityComputer.ComputeCellVelocities(
                    _feature, _cellCollection, _queryContext, _settings.VelocityScale);
                
                if (result.CellVelocities.Count == 0) {
                    result.Success = false;
                    result.ErrorMessage = "No cell velocities computed - check that feature has forces defined.";
                    return result;
                }
                
                // Step A: Ensure velocities are tangent-projected
                EnsureTangentVelocities(result.CellVelocities);
                
                // Step B: Build position dictionary and fit rigid motion
                var positions = BuildPositionDictionary();
                var fitResult = RigidMotionFitter.FitRigidMotion(
                    _cellCollection.Set, positions, result.CellVelocities);
                
                if (!fitResult.Success) {
                    result.Success = false;
                    result.ErrorMessage = $"Rigid motion fit failed: {fitResult.ErrorMessage}";
                    return result;
                }
                
                // Store rigid fit results
                result.OmegaFit = fitResult.OmegaFit;
                result.RigidFitRMS = fitResult.ResidualRMS;
                result.RigidFitScore = fitResult.RigidFitScore;
                result.MeanSpeed = fitResult.MeanSpeed;
                result.MeanResidual = fitResult.ResidualMean;
                result.MaxResidual = fitResult.ResidualMax;
                
                // Step C: Store residual velocities
                result.CellResidualVelocities = fitResult.CellResiduals;
                
                // Step D: Compute edge kinematics from residuals
                ComputeEdgeFailures(result, fitResult.CellResiduals);
                
                // Step E: Compute per-cell results
                ComputeCellResults(result, fitResult);
                
                // Step F: Identify hotspots
                IdentifyHotspots(result);
                
                // Step G: Compute summary statistics and histograms
                ComputeStatistics(result);
                
                result.Success = true;
            }
            catch (Exception ex) {
                result.Success = false;
                result.ErrorMessage = $"Analysis failed: {ex.Message}";
                Debug.LogError($"TectonicFailureAnalysis error: {ex}");
            }
            
            return result;
        }
        
        #endregion
        
        #region Step A: Tangent Projection
        
        /// <summary>
        /// Ensures all velocities are projected to the tangent plane at each cell.
        /// </summary>
        private void EnsureTangentVelocities(Dictionary<int, Double3> velocities) {
            var keys = velocities.Keys.ToList();
            foreach (int cellIndex in keys) {
                var cell = _dual.GetCell(cellIndex);
                Double3 up = cell.Centre.normalized;
                Double3 v = velocities[cellIndex];
                
                // Project to tangent plane: v = v - (v · up) * up
                v = v - up * Double3.Dot(v, up);
                velocities[cellIndex] = v;
            }
        }
        
        #endregion
        
        #region Step B: Position Dictionary
        
        /// <summary>
        /// Builds a dictionary of cell positions for the rigid motion fitter.
        /// </summary>
        private Dictionary<int, Double3> BuildPositionDictionary() {
            var positions = new Dictionary<int, Double3>();
            foreach (int cellIndex in _cellCollection.Set) {
                var cell = _dual.GetCell(cellIndex);
                positions[cellIndex] = cell.Centre;
            }
            return positions;
        }
        
        #endregion
        
        #region Step D: Edge Kinematics and Failure Criteria
        
        /// <summary>
        /// Computes edge kinematics and applies failure criteria using residual velocities.
        /// </summary>
        private void ComputeEdgeFailures(TectonicFailureResult result, Dictionary<int, Double3> residualVelocities) {
            var processedEdges = new HashSet<(int, int)>();
            
            foreach (int cellA in _cellCollection.Set) {
                var neighbors = _dual.Neighbourhood[cellA];
                
                foreach (int cellB in neighbors) {
                    // Skip if neighbor is not in the feature
                    if (!_cellCollection.Set.Contains(cellB)) continue;
                    
                    // Avoid processing the same edge twice
                    var edgeKey = cellA < cellB ? (cellA, cellB) : (cellB, cellA);
                    if (!processedEdges.Add(edgeKey)) continue;
                    
                    // Compute edge kinematics from residuals
                    var edgeResult = ComputeEdgeKinematics(cellA, cellB, residualVelocities);
                    
                    // Apply failure criteria
                    ApplyFailureCriteria(ref edgeResult);
                    
                    result.EdgeResults.Add(edgeResult);
                    
                    if (edgeResult.WouldFailNow) {
                        result.FailedEdges.Add(edgeResult);
                    }
                }
            }
        }
        
        /// <summary>
        /// Computes edge kinematics (residual relative velocity decomposition) for a single edge.
        /// </summary>
        private EdgeFailureResult ComputeEdgeKinematics(int cellA, int cellB, 
            Dictionary<int, Double3> residualVelocities) {
            
            var result = new EdgeFailureResult(cellA, cellB);
            
            Double3 posA = _dual.GetCell(cellA).Centre;
            Double3 posB = _dual.GetCell(cellB).Centre;
            
            // Compute edge geometry on-the-fly
            EdgeFailureResult.ComputeEdgeGeometry(posA, posB, 
                out result.EdgeMidpoint, out result.EdgeNormal, out result.EdgeTangent);
            
            // Arc length
            result.ArcLength = Cell.ComputeArcLength(posA, posB);
            
            // Get RESIDUAL velocities
            Double3 vResA = residualVelocities.TryGetValue(cellA, out var va) ? va : Double3.zero;
            Double3 vResB = residualVelocities.TryGetValue(cellB, out var vb) ? vb : Double3.zero;
            
            // Relative residual velocity (B - A)
            Double3 deltaVRes = vResB - vResA;
            
            // Decompose into normal and tangential components
            result.ResidualDeltaV_Normal = Double3.Dot(deltaVRes, result.EdgeNormal);
            result.ResidualDeltaV_Tangent = Double3.Dot(deltaVRes, result.EdgeTangent);
            
            return result;
        }
        
        /// <summary>
        /// Applies failure criteria to determine failure ratios and mode.
        /// All criteria use RESIDUAL velocities.
        /// </summary>
        private void ApplyFailureCriteria(ref EdgeFailureResult edge) {
            var dataA = _queryContext.GetCellData(edge.CellA);
            var dataB = _queryContext.GetCellData(edge.CellB);
            
            // Compute effective edge properties using harmonic mean (weaker-wins)
            double T0_eff = HarmonicMean(dataA.TensileStrength, dataB.TensileStrength);
            double c_eff = HarmonicMean(dataA.Cohesion, dataB.Cohesion);
            double mu_eff = 0.5 * (dataA.FrictionCoeff + dataB.FrictionCoeff);
            double C0_eff = HarmonicMean(dataA.CompressYield, dataB.CompressYield);
            
            // Apply sediment weakening modifier
            double maxSediment = Math.Max(dataA.SedimentThickness, dataB.SedimentThickness);
            if (maxSediment > 0) {
                double sedimentMod = 1.0 - 0.3 * Math.Min(maxSediment, 1.0); // Up to 30% weakening
                T0_eff *= sedimentMod;
                c_eff *= sedimentMod;
            }
            
            // Ensure minimum values to avoid division by zero
            T0_eff = Math.Max(T0_eff, 0.01);
            c_eff = Math.Max(c_eff, 0.01);
            C0_eff = Math.Max(C0_eff, 0.01);
            
            // Compute all three failure ratios from RESIDUAL velocities
            
            // Rift (tensile) criterion: opening rate / tensile strength
            edge.RiftRatio = 0;
            if (edge.ResidualDeltaV_Normal > 0) {
                edge.RiftRatio = edge.ResidualDeltaV_Normal / T0_eff;
            }
            
            // Thrust (compressive) criterion: closing rate / compressive yield
            edge.ThrustRatio = 0;
            if (edge.ResidualDeltaV_Normal < 0) {
                edge.ThrustRatio = -edge.ResidualDeltaV_Normal / C0_eff;
            }
            
            // Shear (transform) criterion using Mohr-Coulomb
            // Use residual compression as confining pressure proxy
            double confiningProxy = Math.Max(0, -edge.ResidualDeltaV_Normal);
            double shearStrength = c_eff + mu_eff * confiningProxy;
            shearStrength = Math.Max(shearStrength, 0.01);
            edge.ShearRatio = Math.Abs(edge.ResidualDeltaV_Tangent) / shearStrength;
            
            // Compute maximum failure ratio
            edge.MaxFailureRatio = Math.Max(Math.Max(edge.RiftRatio, edge.ThrustRatio), edge.ShearRatio);
            
            // Determine dominant mode (including oblique detection)
            edge.Mode = EdgeFailureResult.DetermineDominantMode(
                edge.RiftRatio, edge.ThrustRatio, edge.ShearRatio, _settings.ObliqueThreshold);
            
            // Check if would fail now
            edge.WouldFailNow = edge.MaxFailureRatio >= 1.0;
        }
        
        /// <summary>
        /// Computes harmonic mean of two values, handling edge cases.
        /// </summary>
        private static double HarmonicMean(double a, double b) {
            if (a < 1e-10 || b < 1e-10) {
                return Math.Max(a, b);
            }
            return 2.0 * a * b / (a + b);
        }
        
        #endregion
        
        #region Step E: Cell Results
        
        /// <summary>
        /// Computes per-cell results from residual data and edge failures.
        /// </summary>
        private void ComputeCellResults(TectonicFailureResult result, RigidMotionFitResult fitResult) {
            // Initialize cell results
            foreach (int cellIndex in _cellCollection.Set) {
                var cellResult = new CellResidualResult {
                    CellIndex = cellIndex,
                    OriginalVelocity = result.CellVelocities.TryGetValue(cellIndex, out var origV) ? origV : Double3.zero,
                    RigidVelocity = fitResult.CellRigidVelocities.TryGetValue(cellIndex, out var rigidV) ? rigidV : Double3.zero,
                    ResidualVelocity = fitResult.CellResiduals.TryGetValue(cellIndex, out var resV) ? resV : Double3.zero,
                    DominantMode = FailureMode.None,
                    LikelyFaultDirection = Double3.zero
                };
                
                cellResult.ResidualMagnitude = cellResult.ResidualVelocity.magnitude;
                result.CellResults[cellIndex] = cellResult;
            }
            
            // Accumulate edge contributions to cells
            foreach (var edge in result.EdgeResults) {
                AccumulateEdgeToCell(result.CellResults, edge.CellA, edge);
                AccumulateEdgeToCell(result.CellResults, edge.CellB, edge);
            }
            
            // Finalize cell results (determine dominant mode, fault direction)
            FinalizeCellResults(result);
        }
        
        /// <summary>
        /// Accumulates edge contribution to a cell's proxies.
        /// </summary>
        private void AccumulateEdgeToCell(Dictionary<int, CellResidualResult> cellResults, 
            int cellIndex, EdgeFailureResult edge) {
            
            if (!cellResults.TryGetValue(cellIndex, out var cellResult)) return;
            
            // Accumulate divergence/compression from residual normal
            if (edge.ResidualDeltaV_Normal > 0) {
                cellResult.DivergenceProxy += edge.ResidualDeltaV_Normal;
            } else {
                cellResult.CompressionProxy += -edge.ResidualDeltaV_Normal;
            }
            
            // Accumulate shear from residual tangent
            cellResult.ShearProxy += Math.Abs(edge.ResidualDeltaV_Tangent);
            
            // Track maximum failure ratio
            if (edge.MaxFailureRatio > cellResult.MaxFailureRatio) {
                cellResult.MaxFailureRatio = edge.MaxFailureRatio;
                
                // Update likely fault direction based on highest-stressed edge
                cellResult.LikelyFaultDirection = edge.EdgeTangent;
            }
            
            // Track failure/hotspot flags
            if (edge.WouldFailNow) {
                cellResult.HasFailingEdge = true;
            }
            if (edge.IsFutureHotspot) {
                cellResult.HasHotspotEdge = true;
            }
            
            cellResults[cellIndex] = cellResult;
        }
        
        /// <summary>
        /// Finalizes cell results by determining dominant mode from aggregates.
        /// </summary>
        private void FinalizeCellResults(TectonicFailureResult result) {
            var keys = result.CellResults.Keys.ToList();
            foreach (int cellIndex in keys) {
                var cellResult = result.CellResults[cellIndex];
                cellResult.DominantMode = DetermineModeFromAggregates(cellResult);
                result.CellResults[cellIndex] = cellResult;
            }
        }
        
        /// <summary>
        /// Determines the dominant failure mode from aggregate cell proxies.
        /// </summary>
        private static FailureMode DetermineModeFromAggregates(CellResidualResult cell) {
            double totalNormal = cell.DivergenceProxy + cell.CompressionProxy;
            double shear = cell.ShearProxy;
            
            // Check for oblique modes
            bool hasSignificantShear = shear > 0.3 * Math.Max(totalNormal, shear);
            bool netDivergent = cell.DivergenceProxy > cell.CompressionProxy;
            bool netConvergent = cell.CompressionProxy > cell.DivergenceProxy;
            
            if (netDivergent && hasSignificantShear) {
                return FailureMode.Transtension;
            }
            if (netConvergent && hasSignificantShear) {
                return FailureMode.Transpression;
            }
            if (netDivergent) {
                return FailureMode.Rift;
            }
            if (netConvergent) {
                return FailureMode.Thrust;
            }
            if (shear > 0) {
                return FailureMode.Transform;
            }
            
            return FailureMode.None;
        }
        
        #endregion
        
        #region Step F: Hotspot Identification
        
        /// <summary>
        /// Identifies future hotspot edges based on percentile and threshold.
        /// </summary>
        private void IdentifyHotspots(TectonicFailureResult result) {
            if (result.EdgeResults.Count == 0) return;
            
            // Sort edges by max failure ratio (descending)
            var sortedEdges = result.EdgeResults
                .Where(e => !e.WouldFailNow) // Exclude already-failed edges
                .OrderByDescending(e => e.MaxFailureRatio)
                .ToList();
            
            if (sortedEdges.Count == 0) return;
            
            // Determine how many edges to mark as hotspots
            int topK = Math.Max(1, (int)(sortedEdges.Count * _settings.HotspotPercentile));
            
            // Mark hotspots
            result.HotspotEdges.Clear();
            for (int i = 0; i < result.EdgeResults.Count; i++) {
                var edge = result.EdgeResults[i];
                
                // Skip already-failed edges
                if (edge.WouldFailNow) continue;
                
                // Check if this edge is in the top percentile AND above threshold
                int sortedIndex = sortedEdges.FindIndex(e => e.CellA == edge.CellA && e.CellB == edge.CellB);
                if (sortedIndex >= 0 && sortedIndex < topK && edge.MaxFailureRatio >= _settings.HotspotThreshold) {
                    edge.IsFutureHotspot = true;
                    result.EdgeResults[i] = edge;
                    result.HotspotEdges.Add(edge);
                }
            }
            
            // Update cell hotspot flags
            foreach (var edge in result.HotspotEdges) {
                if (result.CellResults.TryGetValue(edge.CellA, out var cellA)) {
                    cellA.HasHotspotEdge = true;
                    result.CellResults[edge.CellA] = cellA;
                }
                if (result.CellResults.TryGetValue(edge.CellB, out var cellB)) {
                    cellB.HasHotspotEdge = true;
                    result.CellResults[edge.CellB] = cellB;
                }
            }
        }
        
        #endregion
        
        #region Step G: Statistics
        
        /// <summary>
        /// Computes summary statistics and histograms.
        /// </summary>
        private void ComputeStatistics(TectonicFailureResult result) {
            result.MaxFailureRatio = 0;
            double sumRatio = 0;
            
            foreach (var edge in result.EdgeResults) {
                // Track max and sum failure ratio
                if (edge.MaxFailureRatio > result.MaxFailureRatio) {
                    result.MaxFailureRatio = edge.MaxFailureRatio;
                }
                sumRatio += edge.MaxFailureRatio;
                
                // Count by mode
                result.FailureModeCounts[edge.Mode]++;
                
                // Build failure ratio histogram
                int bucket = GetHistogramBucket(edge.MaxFailureRatio, 0, 2.0, TectonicFailureResult.FailureRatioHistogramBuckets);
                if (bucket >= 0 && bucket < result.FailureRatioHistogram.Length) {
                    result.FailureRatioHistogram[bucket]++;
                }
            }
            
            if (result.EdgeResults.Count > 0) {
                result.MeanFailureRatio = sumRatio / result.EdgeResults.Count;
            }
            
            // Build residual magnitude histogram
            if (result.MaxResidual > Double3.kEpsilon) {
                foreach (var kvp in result.CellResults) {
                    int bucket = GetHistogramBucket(kvp.Value.ResidualMagnitude, 0, result.MaxResidual, 
                        TectonicFailureResult.ResidualHistogramBuckets);
                    if (bucket >= 0 && bucket < result.ResidualHistogram.Length) {
                        result.ResidualHistogram[bucket]++;
                    }
                }
            }
        }
        
        /// <summary>
        /// Gets the histogram bucket index for a value.
        /// </summary>
        private static int GetHistogramBucket(double value, double min, double max, int bucketCount) {
            if (max <= min) return 0;
            double normalized = (value - min) / (max - min);
            int bucket = (int)(normalized * bucketCount);
            return Math.Max(0, Math.Min(bucketCount - 1, bucket));
        }
        
        #endregion
    }
    
    #endregion
}
