using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Analysis;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure {
    /// <summary>
    /// Analysis for edge failure detection.
    /// </summary>
    public class EdgeFailureAnalysis : IAnalysis {        
        /// <summary>
        /// Analyzes edge failure for the given cells and materials.
        /// </summary>
        /// <param name="cells">The cell collection to analyze.</param>
        /// <param name="materials">Dictionary of material data by material ID.</param>
        /// <param name="settings">Analysis settings.</param>
        /// <returns>Analysis results.</returns>
        public IAnalysisResult Analyze(Feature feature, IAnalysisSettings settings) {
            var edgeFailureSettings = settings as EdgeFailureAnalysisSettings ?? new EdgeFailureAnalysisSettings();
            return AnalyzeInternal(feature, edgeFailureSettings);
        }
        
        /// <summary>
        /// Internal analysis method with strongly-typed settings.
        /// </summary>
        /// <param name="cells">The cell collection to analyze.</param>
        /// <param name="materials">Dictionary of material data by material ID.</param>
        /// <param name="settings">Edge failure analysis settings.</param>
        /// <returns>Edge failure analysis results.</returns>
        public EdgeFailureAnalysisResult AnalyzeInternal(Feature feature, EdgeFailureAnalysisSettings settings) {
            var velocityResolver = new VelocityResolver();
            
            CellCollection cells = CellCollection.FromPolygon(settings.Resolution, feature.SphericalPolygon);
            Dictionary<int, MaterialData> materials = feature.BuildMaterialMap(cells);
            var velocities = velocityResolver.ComputeCellVelocities(cells, materials, feature.Forces, settings.TimeScale);

            Dual dual = cells.Dual;
            
            var result = new EdgeFailureAnalysisResult() {
                Edges = new(),
                EdgeAnalysisRecords = new(),
                HalfEdges = new(),
                FailedEdges = new()
            };
            
            // Step A: Fit rigid motion (i.e. get best vector describing feature velocity from individual cell velocities)
            //         (This is just calculating a best-fit angular velocity FOR THE ENTIRE FEATURE AS A RIGIT BODY)
            var fitResult = RigidMotionFitter.FitRigidMotion(dual, cells.Set, velocities);
            if (!fitResult.Success) {
                result.Success = false;
                result.ErrorMessage = $"Rigid motion fit failed: {fitResult.ErrorMessage}";
                return result;
            }

            result.RigidFit = fitResult;
            
            // Step B: Edge-first analysis using canonical iteration
            ComputeEdgeAnalysis(ref result, dual, cells.Set, materials, settings.ObliqueThreshold);
            
            result.Success = true;
            return result;
        }
        
        private void ComputeEdgeAnalysis(ref EdgeFailureAnalysisResult result, Dual topology, HashSet<int> cells, Dictionary<int, MaterialData> materials, double obliqueThreshold) {
            Dictionary<int, Double3> residuals = result.RigidFit.CellResiduals;
            
            // Iterate over each cell in feature
            foreach (int cell in cells) {
                var neighbours = topology.Neighbourhood[cell];
                for (int ni = 0; ni < neighbours.Length; ni++) {
                    int neighbour = neighbours[ni];
                    
                    if (!cells.Contains(neighbour)) continue; // Skip external edges (neighbour not in feature)
                    if (!Edge.TryMake(topology, cell, ni, out var edge)) continue; // Create canonical edge key
                    if (edge.ACell != cell) continue;  // Only process from canonical A-side to avoid duplicates
                    
                    // Compute edge analysis record
                    var record = AnalyzeEdge(topology, materials, residuals, edge, obliqueThreshold);
                    
                    // Store in result (canonical key)
                    var edgeIndex = result.Edges.Count;
                    result.Edges.Add(edge);
                    result.EdgeAnalysisRecords.Add(record);
                    result.HalfEdges.Add((edge.ACell, edge.ANeighbourIndex), edgeIndex);
                    result.HalfEdges.Add((edge.BCell, edge.BNeighbourIndex), edgeIndex);
                    
                    if (record.WouldFailNow) result.FailedEdges.Add(edgeIndex);
                }
            }
        }

        private EdgeAnalysisRecord AnalyzeEdge(Dual topology, Dictionary<int, MaterialData> materials, Dictionary<int, Double3> residuals, Edge edge, double obliqueThreshold) {
            var record = new EdgeAnalysisRecord { Edge = edge };
            
            var posA = topology.Cells[edge.ACell].Centre;
            var posB = topology.Cells[edge.BCell].Centre;
            
            // Compute geometry and kinematics required information
            record.ComputeEdgeGeometry(posA, posB);
            record.ComputeEdgeKinematics(residuals);
            
            // Applies failure criteria to compute failure ratios and determine mode.
            var dataA = materials[edge.ACell];
            var dataB = materials[edge.BCell];
            
            // Compute effective edge properties using harmonic mean (weaker-wins)
            double mean_μ = 0.5 * (dataA.FrictionCoefficient + dataB.FrictionCoefficient);
            
            double H_T0 = Statistics.HarmonicMean(dataA.OpeningTensileStrength, dataB.OpeningTensileStrength); // higher = harder to rift/extend
            double H_c = Statistics.HarmonicMean(dataA.Cohesion, dataB.Cohesion); // Higher = harder to shear without normal stress
            double H_C0 = Statistics.HarmonicMean(dataA.CompressYieldThreshold, dataB.CompressYieldThreshold); // Higher = harder to thrust/pile up
            
            // (A) Sediment Weakening Modifier
            // Rationale: Unlithified sediment lacks the internal "glue" (cohesion) and pulling-strength (tensile)
            // of solid rock. However, it is not applied to friction (μ) because grain-to-grain contact 
            // under pressure still resists motion, nor to compression yield (C0) as bulk compressive 
            // support is typically dominated by the thick, crystalline lithosphere below.
            double maxSediment = Math.Max(dataA.SedimentThickness, dataB.SedimentThickness);
            if (maxSediment > 0) {
                double sedimentWeakeningModifier = 1.0 - 0.3 * Math.Min(maxSediment, 1.0);
                H_T0 *= sedimentWeakeningModifier;
                H_c *= sedimentWeakeningModifier;
            }
            
            // (ensure minimum values)
            // Rationale: No material has literally zero strength; enforcing a floor prevents 
            // division-by-zero (NaN) when computing failure ratios and avoids visualization 
            // "spikes" from infinitesimal denominations.
            H_T0 = Math.Max(H_T0, 0.01);
            H_c = Math.Max(H_c, 0.01);
            H_C0 = Math.Max(H_C0, 0.01);
            
            // (B) Convert strain rates to traction proxies (kinematics -> dynamic stress stand-ins)
            // Instead of a global stiffness, we now use per-cell stiffness values averaged for the edge.
            double mean_nk = 0.5 * (dataA.NormalStiffness + dataB.NormalStiffness);
            double mean_tk = 0.5 * (dataA.TangentialStiffness + dataB.TangentialStiffness);
            
            // sigmaOpen: Tensile stress proxy. Only active if strain is positive (diverging).
            double σTensile = mean_nk * Math.Max(0, record.StrainRateNormal);
            
            // sigmaClose: Compressive stress proxy. Only active if strain is negative (converging).
            double σCompressive = mean_nk * Math.Max(0, -record.StrainRateNormal);
            
            // tau: Shear stress proxy. Magnitude of sliding motion irrespective of direction.
            double τ = mean_tk * Math.Abs(record.StrainRateTangent);
            
            // sigmaConf: Confinement stress. Used in the Mohr-Coulomb shear strength calc.
            // Under compression (convergence), friction increases shear resistance.
            double σConfinement = σCompressive; 
            
            // (C) Compute failure ratios
            record.RiftRatio = σTensile / H_T0;
            record.ThrustRatio = σCompressive / H_C0;
            
            double shearStrength = H_c + mean_μ * σConfinement;
            shearStrength = Math.Max(shearStrength, 0.01);
            record.TransformRatio = τ / shearStrength;
            
            // Max ratio and dominant mode
            record.MaximumRatio = Math.Max(Math.Max(record.RiftRatio, record.ThrustRatio), record.TransformRatio);
            record.DominantMode = EdgeAnalysisRecord.DetermineDominantMode(record.RiftRatio, record.ThrustRatio, record.TransformRatio, obliqueThreshold);
            
            record.WouldFailNow = record.MaximumRatio >= 1.0;

            return record;
        }
    }
}
