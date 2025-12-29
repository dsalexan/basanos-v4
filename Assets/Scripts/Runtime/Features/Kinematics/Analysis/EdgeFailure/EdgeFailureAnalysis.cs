using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Analysis;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.DataStructures;

namespace Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure {
    /// <summary>
    /// Analysis for half-edge failure detection.
    /// Each directed half-edge (cell -> neighbor) is analyzed independently using the from-cell's material properties.
    /// </summary>
    public class EdgeFailureAnalysis : IAnalysis {        
        /// <summary>
        /// Analyzes half-edge failure for the given feature.
        /// </summary>
        /// <param name="feature">The feature to analyze.</param>
        /// <param name="settings">Analysis settings.</param>
        /// <returns>Analysis results.</returns>
        public IAnalysisResult Analyze(Feature feature, IAnalysisSettings settings) {
            var edgeFailureSettings = settings as EdgeFailureAnalysisSettings ?? new EdgeFailureAnalysisSettings();
            return AnalyzeInternal(feature, edgeFailureSettings);
        }
        
        /// <summary>
        /// Internal analysis method with strongly-typed settings.
        /// </summary>
        /// <param name="feature">The feature to analyze.</param>
        /// <param name="settings">Edge failure analysis settings.</param>
        /// <returns>Edge failure analysis results.</returns>
        public EdgeFailureAnalysisResult AnalyzeInternal(Feature feature, EdgeFailureAnalysisSettings settings) {
            var velocityResolver = new VelocityResolver();
            
            CellCollection cells = feature.BuildCellCollection(settings.Resolution);
            Dictionary<int, MaterialData> materials = feature.BuildMaterialMap(cells);
            var velocities = velocityResolver.ComputeCellVelocities(feature, feature, cells, materials, settings.TimeScale);

            Dual dual = cells.Dual;
            
            var result = new EdgeFailureAnalysisResult() {
                HalfEdgeRecords = new(),
                HalfEdgeIndexByKey = new(),
                FailedHalfEdges = new()
            };
            
            // Step A: Fit rigid motion (i.e. get best vector describing feature velocity from individual cell velocities)
            //         (This is just calculating a best-fit angular velocity FOR THE ENTIRE FEATURE AS A RIGID BODY)
            var fitResult = RigidMotionFitter.FitRigidMotion(dual, cells.Set, velocities);
            if (!fitResult.Success) {
                result.Success = false;
                result.ErrorMessage = $"Rigid motion fit failed: {fitResult.ErrorMessage}";
                return result;
            }

            result.RigidFit = fitResult;
            
            // Step B: Half-edge analysis - iterate all directed half-edges
            ComputeHalfEdgeAnalysis(ref result, dual, cells.Set, materials, settings.ObliqueThreshold);

            // Step C: Cluster cells into groups based on residual velocity similarity
            ClusterCells(ref result, dual, cells.Set, settings.ClusteringThreshold, settings.MagnitudeRatioThreshold);
            
            result.Success = true;
            return result;
        }
        
        /// <summary>
        /// Iterates all directed half-edges within the feature and computes analysis for each.
        /// Each half-edge (FromCell -> ToCell) is analyzed independently using FromCell's material properties.
        /// </summary>
        private void ComputeHalfEdgeAnalysis(ref EdgeFailureAnalysisResult result, Dual topology, HashSet<int> cells, Dictionary<int, MaterialData> materials, double obliqueThreshold) {
            Dictionary<int, Double3> residuals = result.RigidFit.CellResiduals;
            
            // Iterate over each cell in feature
            foreach (int cell in cells) {
                var neighbours = topology.Neighbourhood[cell];
                for (int ni = 0; ni < neighbours.Length; ni++) {
                    int neighbour = neighbours[ni];
                    
                    // Skip external half-edges (neighbour not in feature)
                    if (!cells.Contains(neighbour)) continue;
                    
                    // Get reciprocal neighbour index for the twin half-edge
                    int reciprocalNI = topology.ReciprocalNeighbourhood[cell][ni];
                    
                    // Compute half-edge analysis record using from-cell (cell) properties only
                    var from = new HalfEdge(cell, ni);
                    var to = new HalfEdge(neighbour, reciprocalNI);
                    var record = AnalyzeHalfEdge(topology, materials, residuals, from, to, obliqueThreshold);
                    
                    // Store in result
                    int halfEdgeIndex = result.HalfEdgeRecords.Count;
                    result.HalfEdgeRecords.Add(record);
                    result.HalfEdgeIndexByKey[(cell, ni)] = halfEdgeIndex;
                    
                    if (record.WouldFailNow) result.FailedHalfEdges.Add(halfEdgeIndex);
                }
            }
        }

        /// <summary>
        /// Analyzes a single directed half-edge using the from-cell's material properties.
        /// </summary>
        /// <param name="topology">The dual topology.</param>
        /// <param name="materials">Material data by cell index.</param>
        /// <param name="residuals">Residual velocities by cell index.</param>
        /// <param name="fromCell">The source cell of this half-edge.</param>
        /// <param name="fromNeighbourIndex">Index into Neighbourhood[fromCell] pointing to toCell.</param>
        /// <param name="toCell">The destination cell of this half-edge.</param>
        /// <param name="toNeighbourIndex">Index into Neighbourhood[toCell] pointing back to fromCell.</param>
        /// <param name="obliqueThreshold">Threshold for oblique mode detection.</param>
        /// <returns>The analysis record for this half-edge.</returns>
        private HalfEdgeAnalysisRecord AnalyzeHalfEdge(Dual topology, Dictionary<int, MaterialData> materials, Dictionary<int, Double3> residuals, HalfEdge from, HalfEdge to, double obliqueThreshold) {
            var record = new HalfEdgeAnalysisRecord {
                From = from,
                To = to,
            };
            
            var posFrom = topology.Cells[from.Cell].Centre;
            var posTo = topology.Cells[to.Cell].Centre;
            
            // Compute geometry: normal points from FromCell toward ToCell
            record.ComputeEdgeGeometry(posFrom, posTo);
            
            // Compute kinematics from residual velocities
            record.ComputeEdgeKinematics(residuals);
            
            // Get material properties from FROM-CELL ONLY (asymmetric, directional)
            var data = materials[from.Cell];
            
            double μ = data.FrictionCoefficient;
            double T0 = data.OpeningTensileStrength;
            double c = data.Cohesion;
            double C0 = data.CompressYieldThreshold;
            double nk = data.NormalStiffness;
            double tk = data.TangentialStiffness;
            
            // (A) Sediment Weakening Modifier - applies to from-cell only
            // Rationale: Unlithified sediment lacks the internal "glue" (cohesion) and pulling-strength (tensile)
            // of solid rock. However, it is not applied to friction (μ) because grain-to-grain contact 
            // under pressure still resists motion, nor to compression yield (C0) as bulk compressive 
            // support is typically dominated by the thick, crystalline lithosphere below.
            double sediment = data.SedimentThickness;
            if (sediment > 0) {
                double sedimentWeakeningModifier = 1.0 - 0.3 * Math.Min(sediment, 1.0);
                T0 *= sedimentWeakeningModifier;
                c *= sedimentWeakeningModifier;
            }
            
            // (ensure minimum values)
            // Rationale: No material has literally zero strength; enforcing a floor prevents 
            // division-by-zero (NaN) when computing failure ratios and avoids visualization 
            // "spikes" from infinitesimal denominations.
            T0 = Math.Max(T0, 0.01);
            c = Math.Max(c, 0.01);
            C0 = Math.Max(C0, 0.01);
            
            // (B) Convert strain rates to traction proxies (kinematics -> dynamic stress stand-ins)
            // Using from-cell stiffness only (directional)
            
            // σTensile: Tensile stress proxy. Only active if strain is positive (diverging).
            double σTensile = nk * Math.Max(0, record.StrainRateNormal);
            
            // σCompressive: Compressive stress proxy. Only active if strain is negative (converging).
            double σCompressive = nk * Math.Max(0, -record.StrainRateNormal);
            
            // τ: Shear stress proxy. Magnitude of sliding motion irrespective of direction.
            double τ = tk * Math.Abs(record.StrainRateTangent);
            
            // σConfinement: Confinement stress. Used in the Mohr-Coulomb shear strength calc.
            // Under compression (convergence), friction increases shear resistance.
            double σConfinement = σCompressive; 
            
            // (C) Compute failure ratios
            record.RiftRatio = σTensile / T0;
            record.ThrustRatio = σCompressive / C0;
            
            double shearStrength = c + μ * σConfinement;
            shearStrength = Math.Max(shearStrength, 0.01);
            record.TransformRatio = τ / shearStrength;
            
            // Max ratio and dominant mode
            record.MaximumRatio = Math.Max(Math.Max(record.RiftRatio, record.ThrustRatio), record.TransformRatio);
            record.DominantMode = HalfEdgeAnalysisRecord.DetermineDominantMode(record.RiftRatio, record.ThrustRatio, record.TransformRatio, obliqueThreshold);
            
            record.WouldFailNow = record.MaximumRatio >= 1.0;

            return record;
        }

        private void ClusterCells(ref EdgeFailureAnalysisResult edgeFailureAnalysisResult, Dual topology, HashSet<int> cells, double clusterThreshold, double magnitudeRatioThreshold) {
            var residuals = edgeFailureAnalysisResult.RigidFit.CellResiduals;
            var rigidVelocities = edgeFailureAnalysisResult.RigidFit.CellRigidVelocities;
            edgeFailureAnalysisResult.Clustering = new CellClusteringResult();
            
            // Use MeanSpeed as the base: if residuals are small compared to overall motion, cells move together
            double absoluteThreshold = clusterThreshold * Math.Max(edgeFailureAnalysisResult.RigidFit.MeanSpeed, Double3.kEpsilon);
            
            // Pre-compute residual-to-rigid ratio for each cell
            // This ratio indicates how much a cell deviates from rigid motion:
            // - Low ratio (near 0): Cell is moving rigidly with the feature
            // - High ratio (near 1 or above): Cell is "snapping away" / significantly deforming
            var residualRatios = new Dictionary<int, double>();
            foreach (int cell in cells) {
                if (!residuals.TryGetValue(cell, out Double3 vRes)) continue;
                if (!rigidVelocities.TryGetValue(cell, out Double3 vRigid)) continue;
                
                double rigidMag = vRigid.magnitude;
                double residualMag = vRes.magnitude;
                double ratio = rigidMag > Double3.kEpsilon ? residualMag / rigidMag : 0;
                residualRatios[cell] = ratio;
            }
            
            // Initialize Union-Find structure
            var uf = new UnionFind<int>();
            foreach (int cell in cells) uf.MakeSet(cell); 
            
            // Process each cell and its neighbors
            foreach (int cell in cells) {
                if (!residuals.TryGetValue(cell, out Double3 vCell)) continue;
                
                var neighbours = topology.Neighbourhood[cell];
                for (int ni = 0; ni < neighbours.Length; ni++) {
                    int neighbour = neighbours[ni];
                    
                    if (!cells.Contains(neighbour)) continue; // Only process internal edges (neighbour in feature)
                    if (cell >= neighbour) continue; // Only process each edge once (cell < neighbour)
                    if (!residuals.TryGetValue(neighbour, out Double3 vNeighbour)) continue;
                    
                    // Check 1: Velocity vector similarity (existing criterion)
                    double diff = (vCell - vNeighbour).magnitude;
                    if (diff >= absoluteThreshold) continue;
                    
                    // Check 2: Magnitude ratio similarity (new criterion)
                    // Only cluster if both cells have similar residual/rigid ratios
                    double ratioCell = residualRatios.TryGetValue(cell, out var rC) ? rC : 0;
                    double ratioNeighbour = residualRatios.TryGetValue(neighbour, out var rN) ? rN : 0;
                    
                    if (Math.Abs(ratioCell - ratioNeighbour) >= magnitudeRatioThreshold) continue;
                    
                    // Both checks passed - union the cells
                    uf.Union(cell, neighbour);
                }
            }
            
            // Build clusters from Union-Find result
            var clustersByRoot = new Dictionary<int, CellEdgeCluster>();
            foreach (int cell in cells) {
                int root = uf.Find(cell);
                
                if (!clustersByRoot.TryGetValue(root, out CellEdgeCluster cluster)) {
                    cluster = new CellEdgeCluster { ClusterId = clustersByRoot.Count };
                    clustersByRoot[root] = cluster;
                }
                
                cluster.Cells.Add(cell);
            }
            
            // Compute cluster statistics and build result
            foreach (var kvp in clustersByRoot) {
                var cluster = kvp.Value;
                cluster.ComputeStatistics(residuals);
                
                int clusterIndex = edgeFailureAnalysisResult.Clustering.Clusters.Count;
                edgeFailureAnalysisResult.Clustering.Clusters.Add(cluster);
                
                foreach (int cell in cluster.Cells) edgeFailureAnalysisResult.Clustering.CellToClusterIndex[cell] = clusterIndex;
            }
            
            // Sort clusters by size (largest first)
            edgeFailureAnalysisResult.Clustering.Clusters.Sort((a, b) => b.CellCount.CompareTo(a.CellCount));
            
            // Rebuild lookup after sorting
            edgeFailureAnalysisResult.Clustering.CellToClusterIndex.Clear();
            for (int i = 0; i < edgeFailureAnalysisResult.Clustering.Clusters.Count; i++) {
                edgeFailureAnalysisResult.Clustering.Clusters[i].ClusterId = i;
                
                foreach (int cell in edgeFailureAnalysisResult.Clustering.Clusters[i].Cells) edgeFailureAnalysisResult.Clustering.CellToClusterIndex[cell] = i;
            }
            
            edgeFailureAnalysisResult.Clustering.Success = true;
        }
    }
}
