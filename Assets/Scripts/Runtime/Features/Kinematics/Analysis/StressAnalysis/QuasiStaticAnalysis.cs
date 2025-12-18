using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Analysis.StressAnalysis {
    #region QuasiStaticAnalysis
    
    /// <summary>
    /// Main orchestrator for quasi-static stress analysis.
    /// Assembles the system K*z = F, solves for displacements, and computes stresses.
    /// </summary>
    public class QuasiStaticAnalysis {
        #region Nested Types
        
        /// <summary>
        /// Results of the stress analysis.
        /// </summary>
        public class AnalysisResult {
            /// <summary>Whether the solve was successful.</summary>
            public bool Success;
            
            /// <summary>Error message if solve failed.</summary>
            public string ErrorMessage;
            
            /// <summary>Solution vector (all DOFs).</summary>
            public double[] SolutionVector;
            
            /// <summary>Displacement vectors for each deformable cell (in 3D).</summary>
            public Dictionary<int, Double3> CellDisplacements = new();
            
            /// <summary>Rotation vectors for each craton block.</summary>
            public Dictionary<string, Double3> CratonRotations = new();
            
            /// <summary>Edge forces.</summary>
            public List<EdgeForce> EdgeForces = new();
            
            /// <summary>Per-cell stress scalars (max principal stress).</summary>
            public Dictionary<int, double> CellStress = new();
            
            /// <summary>Per-cell 2x2 stress tensors (in tangent plane).</summary>
            public Dictionary<int, (double sxx, double sxy, double syy)> CellStressTensors = new();
            
            /// <summary>Minimum stress value (for visualization scaling).</summary>
            public double MinStress;
            
            /// <summary>Maximum stress value (for visualization scaling).</summary>
            public double MaxStress;
            
            /// <summary>Maximum displacement magnitude.</summary>
            public double MaxDisplacement;
        }
        
        /// <summary>
        /// Force along an edge.
        /// </summary>
        public struct EdgeForce {
            public int CellI;
            public int CellJ;
            public Double3 ForceOnI; // Force on cell I from cell J
            public double AxialForce; // Scalar (tension positive)
        }
        
        #endregion
        
        #region Fields
        
        private Feature _feature;
        private CellCollection _cellCollection;
        private Dual _dual;
        private int _resolution;
        
        private DOFMapper _dofMapper;
        private StiffnessAssembler _stiffnessAssembler;
        
        private SparseMatrix _K;
        private double[] _F;
        
        #endregion
        
        #region Properties
        
        /// <summary>DOF mapper for this analysis.</summary>
        public DOFMapper DOFMapper => _dofMapper;
        
        /// <summary>Stiffness assembler for this analysis.</summary>
        public StiffnessAssembler StiffnessAssembler => _stiffnessAssembler;
        
        #endregion
        
        #region Main API
        
        /// <summary>
        /// Runs the full quasi-static stress analysis for a feature.
        /// Uses PlanetDataProvider for cell material properties with feature-level overrides.
        /// </summary>
        /// <param name="feature">The feature to analyze.</param>
        /// <param name="cellCollection">The cell collection for the feature.</param>
        /// <param name="nestedCratonCells">Dictionary of craton ID -> cells for rigid blocks.</param>
        /// <param name="globalScale">Global stiffness scale factor.</param>
        /// <returns>Analysis results including displacements and stresses.</returns>
        public AnalysisResult Analyze(Feature feature, CellCollection cellCollection, 
            Dictionary<string, HashSet<int>> nestedCratonCells = null, double globalScale = 1.0) {
            
            var result = new AnalysisResult();
            
            try {
                _feature = feature;
                _cellCollection = cellCollection;
                _dual = cellCollection.Dual;
                _resolution = _dual.Resolution;
                
                // Step 1: Build DOF map
                _dofMapper = new DOFMapper();
                _dofMapper.Build(cellCollection.Set, nestedCratonCells);
                
                if (_dofMapper.TotalDOFs == 0) {
                    result.Success = false;
                    result.ErrorMessage = "No degrees of freedom - all cells may be in cratons with no boundary forces.";
                    return result;
                }
                
                // Step 2: Assemble stiffness matrix using PlanetDataProvider (global source of truth)
                _stiffnessAssembler = new StiffnessAssembler(_dofMapper, _dual, _resolution);
                _stiffnessAssembler.GlobalScale = globalScale;
                _stiffnessAssembler.ComputeEdges();
                _K = _stiffnessAssembler.AssembleStiffnessMatrix();
                
                // Step 4: Assemble force vector
                _F = new double[_dofMapper.TotalDOFs];
                AssembleForceVector();
                
                // Step 5: Apply gauge fixing (pin DOFs)
                // Pass dual mesh so gauge fixing can pick geometrically distant cells
                var pinnedDOFs = _dofMapper.SetupGaugeFixing(_dual);
                foreach (int dof in pinnedDOFs) {
                    _K.PinDOF(dof);
                    _F[dof] = 0.0;
                }
                
                // Step 6: Solve the system
                _K.Finalize();
                
                // Diagnostic: Check matrix state before solve
                #if UNITY_EDITOR
                DiagnoseMatrixState();
                #endif
                
                double[] solution = CholeskySolver.Solve(_K, _F);
                
                if (solution == null) {
                    result.Success = false;
                    result.ErrorMessage = "Cholesky factorization failed - matrix may not be positive definite.";
                    return result;
                }
                
                result.SolutionVector = solution;
                
                // Step 7: Extract displacements
                ExtractDisplacements(solution, result);
                
                // Step 8: Compute edge forces
                ComputeEdgeForces(result);
                
                // Step 9: Compute cell stresses
                ComputeCellStresses(result);
                
                result.Success = true;
            }
            catch (Exception ex) {
                result.Success = false;
                result.ErrorMessage = $"Analysis failed: {ex.Message}";
                Debug.LogError($"QuasiStaticAnalysis error: {ex}");
            }
            
            return result;
        }
        
        #endregion
        
        #region Force Assembly
        
        /// <summary>
        /// Assembles the force vector from all forces defined on the feature.
        /// </summary>
        private void AssembleForceVector() {
            Array.Clear(_F, 0, _F.Length);
            
            // Get boundary cells
            var boundaryCells = new HashSet<int>(_cellCollection.TraceBoundary());
            
            // Process point forces
            if (_feature.HasPointForces) {
                foreach (var force in _feature.PointForces) {
                    ApplyPointForce(force, boundaryCells);
                }
            }
            
            // Process trench forces
            if (_feature.HasTrenchForces) {
                foreach (var trench in _feature.TrenchForces) {
                    ApplyTrenchForce(trench, boundaryCells);
                }
            }
            
            // Process rotational forces (converted to tangential traction)
            if (_feature.HasRotationalForces) {
                foreach (var rotForce in _feature.RotationalForces) {
                    ApplyRotationalForce(rotForce, boundaryCells);
                }
            }
        }
        
        /// <summary>
        /// Applies a point traction force to boundary cells.
        /// </summary>
        private void ApplyPointForce(PointTractionForce force, HashSet<int> boundaryCells) {
            if (Math.Abs(force.Velocity) < Double3.kEpsilon) return;
            
            // Find boundary cells facing the anchor
            var facingCells = GetBoundaryCellsFacingAnchor(boundaryCells, force.AnchorPoint);
            if (facingCells.Count == 0) facingCells = boundaryCells; // Fallback to all boundary
            
            // Force magnitude (velocity is proxy for force intensity)
            double forceMag = force.Velocity;
            
            foreach (int cellIndex in facingCells) {
                var cell = _dual.GetCell(cellIndex);
                
                // Direction toward anchor
                Double3 toAnchor = (force.AnchorPoint - cell.Centre).normalized;
                
                // Project to tangent plane
                Double3 f_tangent = toAnchor - cell.Centre * Double3.Dot(toAnchor, cell.Centre);
                if (f_tangent.sqrMagnitude < Double3.kEpsilon) continue;
                f_tangent = f_tangent.normalized * forceMag;
                
                AddForceToCell(cellIndex, f_tangent);
            }
        }
        
        /// <summary>
        /// Applies a trench force to boundary cells.
        /// </summary>
        private void ApplyTrenchForce(TrenchTractionForce trench, HashSet<int> boundaryCells) {
            if (Math.Abs(trench.Velocity) < Double3.kEpsilon) return;
            
            double forceMag = trench.Velocity;
            
            foreach (int cellIndex in boundaryCells) {
                var cell = _dual.GetCell(cellIndex);
                
                // Get traction direction from trench
                Double3 tractionDir = trench.GetTractionDirection(cell.Centre);
                if (tractionDir.sqrMagnitude < Double3.kEpsilon) continue;
                
                // Apply force with distance-based weighting
                double dist = trench.GetDistanceToTrench(cell.Centre);
                double weight = 1.0 / (1.0 + dist * dist * 10.0); // Distance falloff
                
                Double3 f_tangent = tractionDir * forceMag * weight;
                AddForceToCell(cellIndex, f_tangent);
            }
        }
        
        /// <summary>
        /// Applies a rotational force as tangential traction on boundary.
        /// </summary>
        private void ApplyRotationalForce(RotationalAxisForce rotForce, HashSet<int> boundaryCells) {
            if (Math.Abs(rotForce.Velocity) < Double3.kEpsilon) return;
            
            Double3 axis = rotForce.Axis;
            double omega = rotForce.Velocity * Double3.Deg2Rad; // Convert to radians
            
            foreach (int cellIndex in boundaryCells) {
                var cell = _dual.GetCell(cellIndex);
                
                // Velocity at this point from rotation: v = omega × r
                Double3 velocity = Double3.Cross(axis * omega, cell.Centre);
                
                // Project to tangent plane (should already be tangent for pure rotation)
                Double3 f_tangent = velocity - cell.Centre * Double3.Dot(velocity, cell.Centre);
                
                AddForceToCell(cellIndex, f_tangent);
            }
        }
        
        /// <summary>
        /// Adds a force contribution to a cell's DOFs.
        /// </summary>
        private void AddForceToCell(int cellIndex, Double3 f_tangent) {
            var cell = _dual.GetCell(cellIndex);
            if (_dofMapper.IsDeformable(cellIndex)) {
                var dof = _dofMapper.GetDeformableDOF(cellIndex);
                var (f0, f1) = TangentBasis.ApplyBTranspose(cell, f_tangent);
                _F[dof.Q0] += f0;
                _F[dof.Q1] += f1;
            } else if (_dofMapper.IsInCraton(cellIndex)) {
                var dof = _dofMapper.GetCratonDOFForCell(cellIndex);
                Double3 torque = TangentBasis.ApplyGTranspose(cell.Centre, f_tangent);
                _F[dof.OmegaX] += torque.x;
                _F[dof.OmegaY] += torque.y;
                _F[dof.OmegaZ] += torque.z;
            }
        }
        
        /// <summary>
        /// Gets boundary cells that face toward an anchor point.
        /// </summary>
        private HashSet<int> GetBoundaryCellsFacingAnchor(HashSet<int> boundaryCells, Double3 anchor) {
            var result = new HashSet<int>();
            
            // Compute feature centroid
            Double3 centroid = Double3.zero;
            foreach (int cellIndex in _cellCollection.Set) {
                centroid += _dual.GetCell(cellIndex).Centre;
            }
            centroid = (centroid / _cellCollection.Set.Count).normalized;
            
            foreach (int cellIndex in boundaryCells) {
                Double3 cellCenter = _dual.GetCell(cellIndex).Centre;
                Double3 outwardNormal = (cellCenter - centroid).normalized;
                Double3 toAnchor = (anchor - cellCenter).normalized;
                
                if (Double3.Dot(outwardNormal, toAnchor) > 0) {
                    result.Add(cellIndex);
                }
            }
            
            return result;
        }
        
        #endregion
        
        #region Displacement Extraction
        
        /// <summary>
        /// Extracts 3D displacement vectors from the solution.
        /// </summary>
        private void ExtractDisplacements(double[] solution, AnalysisResult result) {
            result.MaxDisplacement = 0;
            
            // Deformable cells
            foreach (var kvp in _dofMapper.DeformableCells) {
                int cellIndex = kvp.Key;
                var dof = kvp.Value;
                
                double q0 = solution[dof.Q0];
                double q1 = solution[dof.Q1];
                
                Double3 u = TangentBasis.ApplyB(_dual.GetCell(cellIndex), q0, q1);
                result.CellDisplacements[cellIndex] = u;
                
                double mag = u.magnitude;
                if (mag > result.MaxDisplacement) result.MaxDisplacement = mag;
            }
            
            // Craton cells
            foreach (var kvp in _dofMapper.Cratons) {
                string cratonId = kvp.Key;
                var dof = kvp.Value;
                
                Double3 omega = new Double3(
                    solution[dof.OmegaX],
                    solution[dof.OmegaY],
                    solution[dof.OmegaZ]
                );
                
                result.CratonRotations[cratonId] = omega;
            }
            
            // Compute displacements for craton cells
            foreach (var kvp in _dofMapper.CellToCraton) {
                int cellIndex = kvp.Key;
                string cratonId = kvp.Value;
                
                Double3 omega = result.CratonRotations[cratonId];
                Double3 x = _dual.GetCell(cellIndex).Centre;
                Double3 u = TangentBasis.ApplyG(x, omega);
                
                result.CellDisplacements[cellIndex] = u;
                
                double mag = u.magnitude;
                if (mag > result.MaxDisplacement) result.MaxDisplacement = mag;
            }
        }
        
        #endregion
        
        #region Edge Force Computation
        
        /// <summary>
        /// Computes forces along each edge from the displacements.
        /// </summary>
        private void ComputeEdgeForces(AnalysisResult result) {
            foreach (var edge in _stiffnessAssembler.Edges) {
                Double3 ui = result.CellDisplacements[edge.CellI];
                Double3 uj = result.CellDisplacements[edge.CellJ];
                
                // Extension: Δℓ = t · (u_j - u_i)
                double delta = Double3.Dot(edge.TangentDirection, uj - ui);
                
                // Axial force: f = k * Δℓ (tension positive)
                double axialForce = edge.Stiffness * delta;
                
                // Force vector on cell I from cell J
                Double3 forceOnI = edge.TangentDirection * axialForce;
                
                result.EdgeForces.Add(new EdgeForce {
                    CellI = edge.CellI,
                    CellJ = edge.CellJ,
                    ForceOnI = forceOnI,
                    AxialForce = axialForce
                });
            }
        }
        
        #endregion
        
        #region Cell Stress Computation
        
        /// <summary>
        /// Computes per-cell stress from the edge forces.
        /// </summary>
        private void ComputeCellStresses(AnalysisResult result) {
            // Accumulate forces per cell
            var cellForces = new Dictionary<int, List<(Double3 r_ij, Double3 f_ij)>>();
            
            foreach (int cellIndex in _cellCollection.Set) {
                cellForces[cellIndex] = new List<(Double3, Double3)>();
            }
            
            foreach (var edgeForce in result.EdgeForces) {
                var cellI = _dual.GetCell(edgeForce.CellI);
                var cellJ = _dual.GetCell(edgeForce.CellJ);
                
                // For cell I
                Double3 r_ij = cellI.ProjectToTangent(cellJ.Centre - cellI.Centre);
                Double3 f_ij_t = cellI.ProjectToTangent(edgeForce.ForceOnI);
                cellForces[edgeForce.CellI].Add((r_ij, f_ij_t));
                
                // For cell J (reaction force)
                Double3 r_ji = cellJ.ProjectToTangent(cellI.Centre - cellJ.Centre);
                Double3 f_ji_t = cellJ.ProjectToTangent(-edgeForce.ForceOnI);
                cellForces[edgeForce.CellJ].Add((r_ji, f_ji_t));
            }
            
            result.MinStress = double.MaxValue;
            result.MaxStress = double.MinValue;
            
            // Compute stress tensor for each cell
            foreach (int cellIndex in _cellCollection.Set) {
                var cell = _dual.GetCell(cellIndex);
                var forces = cellForces[cellIndex];
                
                if (forces.Count == 0) {
                    result.CellStress[cellIndex] = 0;
                    result.CellStressTensors[cellIndex] = (0, 0, 0);
                    continue;
                }
                
                // Compute stress tensor: σ = (1/2A) * Σ (r ⊗ f)
                // Using A = 1 for unit cell area (can be scaled later)
                Matrix3x3 sigma3D = Matrix3x3.zero;
                
                foreach (var (r_ij, f_ij) in forces) {
                    sigma3D = sigma3D + Matrix3x3.OuterProduct(r_ij, f_ij);
                }
                
                sigma3D = sigma3D * 0.5; // 1/(2*A) with A=1
                
                // Project to 2x2 tangent plane tensor: Σ2 = B^T σ B
                double sxx = Double3.Dot(cell.E1, sigma3D * cell.E1);
                double sxy = Double3.Dot(cell.E1, sigma3D * cell.E2);
                double syy = Double3.Dot(cell.E2, sigma3D * cell.E2);
                
                result.CellStressTensors[cellIndex] = (sxx, sxy, syy);
                
                // Compute scalar stress (max principal stress)
                double stress = Matrix3x3.MaxEigenvalue2x2Symmetric(sxx, sxy, syy);
                stress = Math.Abs(stress); // Use absolute value for visualization
                
                result.CellStress[cellIndex] = stress;
                
                if (stress < result.MinStress) result.MinStress = stress;
                if (stress > result.MaxStress) result.MaxStress = stress;
            }
            
            // Handle edge case where all stresses are equal
            if (Math.Abs(result.MaxStress - result.MinStress) < Double3.kEpsilon) {
                result.MinStress = 0;
                if (result.MaxStress < Double3.kEpsilon) result.MaxStress = 1;
            }
        }
        
        #endregion
        
        #region Diagnostics
        
#if UNITY_EDITOR
        /// <summary>
        /// Diagnoses the stiffness matrix state before solving.
        /// Helps identify why Cholesky factorization might fail.
        /// </summary>
        private void DiagnoseMatrixState() {
            int n = _dofMapper.TotalDOFs;
            var diag = _K.GetDiagonal();
            
            // Check for zero/negative diagonals
            var problemDOFs = new List<(int dof, double value, string info)>();
            
            for (int i = 0; i < n; i++) {
                if (diag[i] <= 0.0) {
                    string info = GetDOFInfo(i);
                    problemDOFs.Add((i, diag[i], info));
                }
            }
            
            if (problemDOFs.Count > 0) {
                Debug.LogWarning($"[StressAnalysis] Found {problemDOFs.Count} DOFs with zero/negative diagonal:");
                foreach (var (dof, value, info) in problemDOFs) {
                    Debug.LogWarning($"  DOF {dof}: diagonal = {value:E4} ({info})");
                }
            }
            
            // Summary stats
            double minDiag = double.MaxValue, maxDiag = double.MinValue;
            for (int i = 0; i < n; i++) {
                if (diag[i] < minDiag) minDiag = diag[i];
                if (diag[i] > maxDiag) maxDiag = diag[i];
            }
            
            Debug.Log($"[StressAnalysis] Matrix: {n}x{n}, {_K.NonZeroCount} non-zeros, diag range [{minDiag:E4}, {maxDiag:E4}], {_stiffnessAssembler.Edges.Count} edges");
            
            // Log pinned cell locations for debugging gauge fixing
            var pinnedCells = new List<int>();
            foreach (var kvp in _dofMapper.DeformableCells) {
                if (_dofMapper.IsPinned(kvp.Value.Q0) || _dofMapper.IsPinned(kvp.Value.Q1)) {
                    pinnedCells.Add(kvp.Key);
                }
            }
            if (pinnedCells.Count > 0) {
                var positions = pinnedCells.Select(c => {
                    var cell = _dual.GetCell(c);
                    return $"Cell {c} @ ({cell.Centre.x:F2}, {cell.Centre.y:F2}, {cell.Centre.z:F2})";
                });
                Debug.Log($"[StressAnalysis] Pinned cells: {string.Join(", ", positions)}");
            }
        }
        
        /// <summary>
        /// Gets human-readable info about what a DOF represents.
        /// </summary>
        private string GetDOFInfo(int dof) {
            // Check deformable cells
            foreach (var kvp in _dofMapper.DeformableCells) {
                if (kvp.Value.Q0 == dof) return $"Cell {kvp.Key} tangent Q0";
                if (kvp.Value.Q1 == dof) return $"Cell {kvp.Key} tangent Q1";
            }
            
            // Check cratons
            foreach (var kvp in _dofMapper.Cratons) {
                if (kvp.Value.OmegaX == dof) return $"Craton '{kvp.Key}' ωx";
                if (kvp.Value.OmegaY == dof) return $"Craton '{kvp.Key}' ωy";
                if (kvp.Value.OmegaZ == dof) return $"Craton '{kvp.Key}' ωz";
            }
            
            return "Unknown";
        }
#endif
        
        #endregion
    }
    
    #endregion
}
