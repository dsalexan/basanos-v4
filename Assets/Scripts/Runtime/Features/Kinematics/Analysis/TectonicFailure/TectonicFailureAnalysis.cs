using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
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
        
        /// <summary>[OBSOLETE] Global normal stiffness. Now sourced from per-cell MaterialData.NormalStiffness.</summary>
        [Obsolete("Use per-cell MaterialData.NormalStiffness instead. This field is kept for backwards compatibility.")]
        public double Cn = 1.0;
        
        /// <summary>[OBSOLETE] Global tangential stiffness. Now sourced from per-cell MaterialData.TangentialStiffness.</summary>
        [Obsolete("Use per-cell MaterialData.TangentialStiffness instead. This field is kept for backwards compatibility.")]
        public double Ct = 1.0;
        
        /// <summary>Maximum ratio for visualization intensity normalization.</summary>
        public double VizMaxRatio = 2.0;
    }
    
    #endregion
    
    #region TectonicFailureAnalysis
    
    /// <summary>
    /// Edge-first residual-based tectonic failure analysis.
    /// Fits rigid motion to the feature, computes residual deformation velocities,
    /// and applies failure criteria to edges using residuals only.
    /// </summary>
    public class TectonicFailureAnalysis {
        #region Fields
        
        private Feature _feature;
        private CellCollection _cellCollection;
        private Dual _dual;
        private int _resolution;
        private QueryContext _queryContext;
        private VelocityResolver _velocityResolver;
        private TectonicFailureSettings _settings;
        private NeighbourIndexCache _neighbourCache;
        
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
                _neighbourCache = NeighbourIndexCache.GetOrCreate(_dual);
                
                // Store configuration used
                result.VelocityScale = _settings.VelocityScale;
                result.HotspotThreshold = _settings.HotspotThreshold;
                result.HotspotPercentile = _settings.HotspotPercentile;
                result.Cn = _settings.Cn;
                result.Ct = _settings.Ct;
                result.VizMaxRatio = _settings.VizMaxRatio;
                result.CellCount = _cellCollection.Set.Count;
                
                // Create query context for efficient cell data access
                var provider = PlanetDataProvider.Instance;
                _queryContext = provider.CreateQueryContext(_resolution);
                _velocityResolver = new VelocityResolver();
                
                // Step 1: Compute per-cell velocities from forces
                var materials = feature.BuildMaterialMap(cellCollection);
                var rawVelocities = _velocityResolver.ComputeCellVelocities(_cellCollection, materials, feature.Forces, _settings.VelocityScale);
                
                if (rawVelocities.Count == 0) {
                    result.Success = false;
                    result.ErrorMessage = "No cell velocities computed - check that feature has forces defined.";
                    return result;
                }
                
                // Step A: Ensure velocities are tangent-projected
                EnsureTangentVelocities(rawVelocities);
                
                // Step B: Build position dictionary and fit rigid motion
                var positions = BuildPositionDictionary();
                var fitResult = RigidMotionFitter.FitRigidMotion(
                    _cellCollection.Set, positions, rawVelocities);
                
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
                
                // Step C: Store per-cell debug data
                StoreCellDebugData(result, rawVelocities, fitResult, positions);
                
                // Step D-G: Edge-first analysis using canonical iteration
                ComputeEdgeAnalysis(result, fitResult.CellResiduals, positions);
                
                // Step H: Identify hotspots
                IdentifyHotspots(result);
                
                // Step I: Compute summary statistics and histograms
                ComputeStatistics(result);
                
                // Step J: Compute cell aggregation from incident edges
                ComputeCellAggregation(result);
                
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
                
                // Project to tangent plane: v = v - (v dot up) * up
                v = v - up * Double3.Dot(v, up);
                velocities[cellIndex] = v;
                
                // Assert tangent (debug)
                Debug.Assert(Math.Abs(Double3.Dot(v, up)) < 1e-9, $"Velocity not tangent at cell {cellIndex}");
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
        
        #region Step C: Cell Debug Data
        
        /// <summary>
        /// Stores per-cell debug data for velocity arrow rendering.
        /// </summary>
        private void StoreCellDebugData(TectonicFailureResult result, 
            Dictionary<int, Double3> rawVelocities,
            RigidMotionFitResult fitResult,
            Dictionary<int, Double3> positions) {
            
            foreach (int cellIndex in _cellCollection.Set) {
                var debugData = new PerCellDebugData {
                    CellIndex = cellIndex,
                    RawVelocity = rawVelocities.TryGetValue(cellIndex, out var raw) ? raw : Double3.zero,
                    RigidVelocity = fitResult.CellRigidVelocities.TryGetValue(cellIndex, out var rigid) ? rigid : Double3.zero,
                    ResidualVelocity = fitResult.CellResiduals.TryGetValue(cellIndex, out var res) ? res : Double3.zero
                };
                debugData.ResidualMagnitude = debugData.ResidualVelocity.magnitude;
                
                result.CellDebugData[cellIndex] = debugData;
                result.CellPositions[cellIndex] = positions[cellIndex];
            }
        }
        
        #endregion
        
        #region Steps D-G: Edge Analysis
        
        /// <summary>
        /// Performs edge-first analysis using canonical edge iteration.
        /// </summary>
        private void ComputeEdgeAnalysis(TectonicFailureResult result,
            Dictionary<int, Double3> residualVelocities,
            Dictionary<int, Double3> positions) {
            
            // Iterate over each cell in feature
            foreach (int cell in _cellCollection.Set) {
                var neighbours = _dual.Neighbourhood[cell];
                
                for (int ni = 0; ni < neighbours.Length; ni++) {
                    int neighbour = neighbours[ni];
                    
                    // Skip external edges (neighbour not in feature)
                    if (!_cellCollection.Set.Contains(neighbour))
                        continue;
                    
                    // Create canonical edge key
                    if (!_neighbourCache.TryMakeCanonicalEdgeKey(cell, ni, out var key))
                        continue;
                    
                    // Only process from canonical A-side to avoid duplicates
                    if (key.ACell != cell)
                        continue;
                    
                    // Compute edge analysis record
                    var record = ComputeEdgeRecord(key, residualVelocities, positions);
                    
                    // Store in result (canonical key)
                    result.EdgeRecords[key] = record;
                    result.EdgeList.Add(record);
                    
                    // Store in directed lookup (both directions for mesh painting)
                    result.DirectedEdgeLookup[(key.ACell, key.ANeighbourIndex)] = record;
                    result.DirectedEdgeLookup[(key.BCell, key.BNeighbourIndex)] = record;
                    
                    if (record.WouldFailNow)
                        result.FailedEdges.Add(record);
                }
            }
        }
        
        /// <summary>
        /// Computes the analysis record for a single edge.
        /// </summary>
        private EdgeAnalysisRecord ComputeEdgeRecord(CanonicalEdgeKey key,
            Dictionary<int, Double3> residualVelocities,
            Dictionary<int, Double3> positions) {
            
            var record = new EdgeAnalysisRecord { Key = key };
            
            int cellA = key.ACell;
            int cellB = key.BCell;
            
            Double3 posA = positions[cellA];
            Double3 posB = positions[cellB];
            
            // Step E: Compute edge geometry at midpoint
            EdgeAnalysisRecord.ComputeEdgeGeometry(posA, posB, 
                out record.Midpoint, out record.Normal, out record.Tangent);
            
            // Arc length
            record.ArcLength = Cell.ComputeArcLength(posA, posB);
            double L = Math.Max(record.ArcLength, Double3.kEpsilon);
            
            // Assert edge basis is valid
            Debug.Assert(Math.Abs(Double3.Dot(record.Normal, record.Midpoint)) < 1e-6, "Edge normal not tangent");
            Debug.Assert(Math.Abs(Double3.Dot(record.Tangent, record.Midpoint)) < 1e-6, "Edge tangent not tangent");
            Debug.Assert(Math.Abs(Double3.Dot(record.Normal, record.Tangent)) < 1e-6, "Edge n and t not orthogonal");
            
            // Step F: Residual edge kinematics
            // Retrieve the internal deformation velocities (residuals from the rigid motion fit).
            // These are the "leftover" velocities not explained by the plate's bulk rotation.
            Double3 vResA = residualVelocities.TryGetValue(cellA, out var va) ? va : Double3.zero;
            Double3 vResB = residualVelocities.TryGetValue(cellB, out var vb) ? vb : Double3.zero;
            
            // Compute relative velocity: how is cell B moving as seen from cell A?
            Double3 deltaV = vResB - vResA;
            
            // Project deltaV onto the edge's local basis:
            // - Normal: perpendicular to the edge, pointing from A towards B.
            //   Positive DvNormal => B is moving away from A (extension/rifting).
            //   Negative DvNormal => B is moving toward A (compression/thrusting).
            // - Tangent: parallel to the edge.
            //   Non-zero DvTangent => B is sliding along the edge (shear/strike-slip).
            record.DvNormal = Double3.Dot(deltaV, record.Normal);
            record.DvTangent = Double3.Dot(deltaV, record.Tangent);
            
            // Convert velocity difference to strain rate by dividing by the edge's arc length.
            // This gives a normalized rate of deformation (e.g., per My or per second).
            record.StrainRateN = record.DvNormal / L;
            record.StrainRateT = record.DvTangent / L;
            
            // Step G: Material + failure ratios
            ApplyFailureCriteria(ref record, cellA, cellB);
            
            return record;
        }
        
        /// <summary>
        /// Applies failure criteria to compute failure ratios and determine mode.
        /// </summary>
        private void ApplyFailureCriteria(ref EdgeAnalysisRecord record, int cellA, int cellB) {
            var dataA = _queryContext.GetCellData(cellA);
            var dataB = _queryContext.GetCellData(cellB);
            
            // Compute effective edge properties using harmonic mean (weaker-wins)
            double T0_eff = HarmonicMean(dataA.OpeningTensileStrength, dataB.OpeningTensileStrength);
            double c_eff = HarmonicMean(dataA.Cohesion, dataB.Cohesion);
            double mu_eff = 0.5 * (dataA.FrictionCoefficient + dataB.FrictionCoefficient);
            double C0_eff = HarmonicMean(dataA.CompressYieldThreshold, dataB.CompressYieldThreshold);
            
            // Apply sediment weakening modifier.
            // Rationale: Unlithified sediment lacks the internal "glue" (cohesion) and pulling-strength (tensile)
            // of solid rock. However, it is not applied to friction (mu) because grain-to-grain contact 
            // under pressure still resists motion, nor to compression yield (C0) as bulk compressive 
            // support is typically dominated by the thick, crystalline lithosphere below.
            double maxSediment = Math.Max(dataA.SedimentThickness, dataB.SedimentThickness);
            if (maxSediment > 0) {
                double sedimentMod = 1.0 - 0.3 * Math.Min(maxSediment, 1.0);
                T0_eff *= sedimentMod;
                c_eff *= sedimentMod;
            }
            
            // Ensure minimum values for numerical stability. 
            // Rationale: No material has literally zero strength; enforcing a floor prevents 
            // division-by-zero (NaN) when computing failure ratios and avoids visualization 
            // "spikes" from infinitesimal denominations.
            T0_eff = Math.Max(T0_eff, 0.01);
            c_eff = Math.Max(c_eff, 0.01);
            C0_eff = Math.Max(C0_eff, 0.01);
            
            // Step 2: Convert kinematics (strain rates) to traction proxies (dynamic stress stand-ins).
            // Instead of a global stiffness, we now use per-cell stiffness values averaged for the edge.
            double cn_eff = 0.5 * (dataA.NormalStiffness + dataB.NormalStiffness);
            double ct_eff = 0.5 * (dataA.TangentialStiffness + dataB.TangentialStiffness);
            
            double en = record.StrainRateN; // Positive = opening, Negative = closing
            double et = record.StrainRateT; // Sliding velocity
            
            // sigmaOpen: Tensile stress proxy. Only active if strain is positive (diverging).
            double sigmaOpen = cn_eff * Math.Max(0, en);
            
            // sigmaClose: Compressive stress proxy. Only active if strain is negative (converging).
            double sigmaClose = cn_eff * Math.Max(0, -en);
            
            // tau: Shear stress proxy. Magnitude of sliding motion irrespective of direction.
            double tau = ct_eff * Math.Abs(et);
            
            // sigmaConf: Confinement stress. Used in the Mohr-Coulomb shear strength calc.
            // Under compression (convergence), friction increases shear resistance.
            double sigmaConf = sigmaClose; 
            
            // Failure ratios
            record.RiftRatio = sigmaOpen / T0_eff;
            record.ThrustRatio = sigmaClose / C0_eff;
            
            double shearStrength = c_eff + mu_eff * sigmaConf;
            shearStrength = Math.Max(shearStrength, 0.01);
            record.ShearRatio = tau / shearStrength;
            
            // Max ratio and dominant mode
            record.MaxRatio = Math.Max(Math.Max(record.RiftRatio, record.ThrustRatio), record.ShearRatio);
            record.DominantMode = EdgeAnalysisRecord.DetermineDominantMode(
                record.RiftRatio, record.ThrustRatio, record.ShearRatio, _settings.ObliqueThreshold);
            
            // Status flags
            record.WouldFailNow = record.MaxRatio >= 1.0;
            
            // Compute normalized weights for multi-band visualization
            EdgeAnalysisRecord.ComputeBandWeights(record.RiftRatio, record.ThrustRatio, record.ShearRatio,
                out record.WeightRift, out record.WeightThrust, out record.WeightShear);
        }
        
        /// <summary>
        /// Computes harmonic mean of two values, handling edge cases.
        /// </summary>
        private static double HarmonicMean(double a, double b) {
            if (a < 1e-10 || b < 1e-10)
                return Math.Max(a, b);
            return 2.0 * a * b / (a + b);
        }
        
        #endregion
        
        #region Step H: Hotspot Identification
        
        /// <summary>
        /// Identifies future hotspot edges based on percentile and threshold.
        /// </summary>
        private void IdentifyHotspots(TectonicFailureResult result) {
            if (result.EdgeList.Count == 0)
                return;
            
            // Sort edges by max failure ratio (descending) excluding already-failed
            var candidates = result.EdgeList
                .Where(e => !e.WouldFailNow)
                .OrderByDescending(e => e.MaxRatio)
                .ToList();
            
            if (candidates.Count == 0)
                return;
            
            // Determine how many edges to mark as hotspots (top percentile)
            int topK = Math.Max(1, (int)(candidates.Count * _settings.HotspotPercentile));
            
            // Mark hotspots in the main dictionary and lists
            result.HotspotEdges.Clear();
            
            for (int i = 0; i < candidates.Count && i < topK; i++) {
                var edge = candidates[i];
                
                // Must also be above threshold
                if (edge.MaxRatio < _settings.HotspotThreshold)
                    continue;
                
                // Mark as hotspot
                edge.IsHotspot = true;
                
                // Update in dictionary
                result.EdgeRecords[edge.Key] = edge;
                
                // Update in EdgeList
                int listIndex = result.EdgeList.FindIndex(e => e.Key == edge.Key);
                if (listIndex >= 0)
                    result.EdgeList[listIndex] = edge;
                
                result.HotspotEdges.Add(edge);
            }
        }
        
        #endregion
        
        #region Step I: Statistics
        
        /// <summary>
        /// Computes summary statistics and histograms.
        /// </summary>
        private void ComputeStatistics(TectonicFailureResult result) {
            result.MaxFailureRatio = 0;
            double sumRatio = 0;
            
            foreach (var edge in result.EdgeList) {
                // Track max and sum failure ratio
                if (edge.MaxRatio > result.MaxFailureRatio)
                    result.MaxFailureRatio = edge.MaxRatio;
                sumRatio += edge.MaxRatio;
                
                // Count by mode
                result.FailureModeCounts[edge.DominantMode]++;
                
                // Build failure ratio histogram
                int bucket = GetHistogramBucket(edge.MaxRatio, 0, 2.0, TectonicFailureResult.FailureRatioHistogramBuckets);
                if (bucket >= 0 && bucket < result.FailureRatioHistogram.Length)
                    result.FailureRatioHistogram[bucket]++;
            }
            
            if (result.EdgeList.Count > 0)
                result.MeanFailureRatio = sumRatio / result.EdgeList.Count;
            
            // Build residual magnitude histogram
            if (result.MaxResidual > Double3.kEpsilon) {
                foreach (var kvp in result.CellDebugData) {
                    int bucket = GetHistogramBucket(kvp.Value.ResidualMagnitude, 0, result.MaxResidual, 
                        TectonicFailureResult.ResidualHistogramBuckets);
                    if (bucket >= 0 && bucket < result.ResidualHistogram.Length)
                        result.ResidualHistogram[bucket]++;
                }
            }
            
            // Sort EdgeList by MaxRatio descending for convenience
            result.EdgeList.Sort((a, b) => b.MaxRatio.CompareTo(a.MaxRatio));
        }
        
        /// <summary>
        /// Gets the histogram bucket index for a value.
        /// </summary>
        private static int GetHistogramBucket(double value, double min, double max, int bucketCount) {
            if (max <= min)
                return 0;
            double normalized = (value - min) / (max - min);
            int bucket = (int)(normalized * bucketCount);
            return Math.Max(0, Math.Min(bucketCount - 1, bucket));
        }
        
        #endregion
        
        #region Step J: Cell Aggregation
        
        /// <summary>
        /// Computes cell-level aggregation from incident edge records.
        /// Used for cell visualization (colors, overlays).
        /// </summary>
        private void ComputeCellAggregation(TectonicFailureResult result) {
            // Initialize aggregates for all cells
            foreach (int cell in _cellCollection.Set)
                result.CellAggregates[cell] = new CellAggregateData { CellIndex = cell };
            
            // Iterate all edges and accumulate to both endpoint cells
            foreach (var edge in result.EdgeList)
                AccumulateEdgeToCell(result, edge);
        }
        
        /// <summary>
        /// Accumulates an edge's failure data to both of its endpoint cells.
        /// </summary>
        private void AccumulateEdgeToCell(TectonicFailureResult result, EdgeAnalysisRecord edge) {
            // Accumulate to A cell
            if (result.CellAggregates.TryGetValue(edge.Key.ACell, out var aggA)) {
                aggA.RiftAccum += edge.RiftRatio;
                aggA.ThrustAccum += edge.ThrustRatio;
                aggA.ShearAccum += edge.ShearRatio;
                aggA.MaxIncidentRatio = Math.Max(aggA.MaxIncidentRatio, edge.MaxRatio);
                aggA.IncidentEdgeCount++;
                aggA.NetTnSum += edge.DvNormal; // Positive = opening from this cell's perspective
                aggA.HasFailingEdge |= edge.WouldFailNow;
                aggA.HasHotspotEdge |= edge.IsHotspot;
                result.CellAggregates[edge.Key.ACell] = aggA;
            }
            
            // Accumulate to B cell (sign of DvNormal is reversed from B's perspective)
            if (result.CellAggregates.TryGetValue(edge.Key.BCell, out var aggB)) {
                aggB.RiftAccum += edge.RiftRatio;
                aggB.ThrustAccum += edge.ThrustRatio;
                aggB.ShearAccum += edge.ShearRatio;
                aggB.MaxIncidentRatio = Math.Max(aggB.MaxIncidentRatio, edge.MaxRatio);
                aggB.IncidentEdgeCount++;
                aggB.NetTnSum -= edge.DvNormal; // Reversed sign from B's perspective
                aggB.HasFailingEdge |= edge.WouldFailNow;
                aggB.HasHotspotEdge |= edge.IsHotspot;
                result.CellAggregates[edge.Key.BCell] = aggB;
            }
        }
        
        #endregion
    }
    
    #endregion
}
