using System;
using System.Collections.Generic;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
namespace Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure {
    /// <summary>
    /// Result of fitting a rigid rotation to a set of cell velocities.
    /// </summary>
    public struct RigidMotionFitResult {
        /// <summary>Whether the fit was successful.</summary>
        public bool Success;
        
        /// <summary>Error message if fit failed.</summary>
        public string ErrorMessage;
        
        /// <summary>Fitted angular velocity vector (world coordinates).</summary>
        public Double3 OmegaFit;
        
        /// <summary>RMS of residual velocity magnitudes after subtracting rigid motion.</summary>
        public double ResidualRMS;
        
        /// <summary>Mean residual velocity magnitude.</summary>
        public double ResidualMean;
        
        /// <summary>Maximum residual velocity magnitude.</summary>
        public double ResidualMax;
        
        /// <summary>Mean velocity magnitude before fit (for normalization).</summary>
        public double MeanSpeed;
        
        /// <summary>
        /// Rigid fit score: 1 - (ResidualRMS / MeanSpeed), clamped to [0, 1].
        /// Higher = more rigid-like behavior.
        /// </summary>
        public double RigidFitScore;
        
        /// <summary>Number of cells used in the fit.</summary>
        public int CellCount;
        
        /// <summary>Per-cell residual velocities (cell index -> residual velocity).</summary>
        public Dictionary<int, Double3> CellResiduals;
        
        /// <summary>Per-cell rigid velocities (cell index -> rigid velocity component).</summary>
        public Dictionary<int, Double3> CellRigidVelocities;
    }
    
    /// <summary>
    /// Fits the best rigid rotation (angular velocity ω) to a set of cell velocities on a sphere.
    /// Uses least-squares minimization: minimize Σ |v_i - ω × r_i|²
    /// </summary>
    public static class RigidMotionFitter {
        #region Constants
        
        /// <summary>Minimum regularization parameter for Tikhonov regularization.</summary>
        private const double MinRegularization = 1e-12;
        
        /// <summary>Scale factor for regularization based on matrix trace.</summary>
        private const double RegularizationScale = 1e-9;
        
        /// <summary>Minimum cells required for a valid fit.</summary>
        private const int MinCellsForFit = 2;
        
        #endregion

        /// <summary>
        /// Fits a single rigid-body rotation (angular velocity vector ω) to a set of observed cell velocities on a sphere.
        /// </summary>
        /// <remarks>
        /// The relationship between angular velocity ω, position r, and linear velocity v is:
        /// <c>v = ω × r</c>
        /// 
        /// This method finds the ω that minimizes the squared error (residuals):
        /// <c>E = Σ w_i |v_i - (ω × r_i)|²</c>
        /// 
        /// Rearranging using the property <c>ω × r = -r × ω = -[r]_x ω</c>, where [r]_x is the skew-symmetric matrix:
        /// <c>E = Σ w_i |v_i + [r_i]_x ω|²</c>
        /// 
        /// The normal equations <c>(Σ w_i [r_i]_x^T [r_i]_x) ω = Σ w_i [r_i]_x^T v_i</c> are solved.
        /// Since [r]_x is skew-symmetric, <c>[r]_x^T = -[r]_x</c>.
        /// The right hand side simplifies to: <c>Σ w_i (-[r_i]_x v_i) = Σ w_i (r_i × v_i)</c>.
        /// </remarks>
        /// <param name="topology">The spherical topology containing cell positions.</param>
        /// <param name="cells">The set of cell indices to include in the fit.</param>
        /// <param name="velocities">A mapping of cell indices to their observed velocity vectors.</param>
        /// <returns>A <see cref="RigidMotionFitResult"/> containing the fitted ω and error statistics.</returns>
        public static RigidMotionFitResult FitRigidMotion(Dual topology, HashSet<int> cells, Dictionary<int, Double3> velocities) {
            var result = new RigidMotionFitResult {
                Success = false,
                CellCount = cells?.Count ?? 0,
                CellResiduals = new Dictionary<int, Double3>(),
                CellRigidVelocities = new Dictionary<int, Double3>()
            };

            // 1. Validate inputs: We need at least 2 points to define a unique rotation axis.
            if (cells == null || cells.Count < MinCellsForFit) {
                result.ErrorMessage = $"Need at least {MinCellsForFit} cells for rigid motion fit.";
                return result;
            }

            // 2. Build the "Normal Equations": M ω = b
            // 
            // In a least-squares problem, the "normal equations" are the system of linear equations 
            // whose solution minimizes the sum of squared residuals.
            //
            // Goal: Minimize Σ |v_i - (ω × r_i)|²
            // This is equivalent to solving the overdetermined system: ω × r_i ≈ v_i
            // Using the skew-symmetric matrix [r]_x where ω × r = -[r]_x ω:
            // -[r]_x ω ≈ v_i
            //
            // Multiplying both sides by the transpose (-[r]_x)^T gives the normal equation form:
            // (Σ [r_i]_x^T [r_i]_x) ω = Σ [r_i]_x^T v_i
            //
            // M = Σ [r_i]_x^T [r_i]_x  (A 3x3 symmetric matrix representing the geometry of the points)
            // b = Σ r_i × v_i          (A 3-vector representing the net angular momentum-like term)
            BuildNormalEquations(topology, cells, velocities,
                out double m00, out double m01, out double m02, out double m11, out double m12, out double m22,
                out double b0, out double b1, out double b2,
                out double totalWeight, out double sumSpeed);

            if (totalWeight < Double3.kEpsilon) {
                result.ErrorMessage = "No valid cells with positions and velocities.";
                return result;
            }

            result.MeanSpeed = sumSpeed / totalWeight;

            // 3. Solve for the angular velocity vector ω
            if (!SolveForAngularVelocity(m00, m01, m02, m11, m12, m22, b0, b1, b2, out var omega)) {
                result.ErrorMessage = "Matrix solve failed - feature may be degenerate.";
                return result;
            }

            result.OmegaFit = omega;

            // 4. Evaluate the quality of the fit (residuals and scoring)
            EvaluateFitQuality(topology, cells, velocities, result);

            result.Success = true;
            return result;
        }

        /// <summary>
        /// Accumulates the 3x3 symmetric matrix M and 3-vector b for the normal equation Mω = b.
        /// </summary>
        private static void BuildNormalEquations(
            Dual topology, HashSet<int> cells, Dictionary<int, Double3> velocities,
            out double m00, out double m01, out double m02, out double m11, out double m12, out double m22,
            out double b0, out double b1, out double b2,
            out double totalWeight, out double sumSpeed) {

            m00 = m01 = m02 = m11 = m12 = m22 = 0;
            b0 = b1 = b2 = 0;
            totalWeight = 0;
            sumSpeed = 0;

            foreach (var cell in cells) {
                if (!velocities.TryGetValue(cell, out var v)) continue;
                var r = topology.Cells[cell].Centre;

                double w = 1.0; // Area-weighting could be injected here if needed

                // Skew-symmetric accumulation for M = Σ w * [r]_x^T [r]_x
                double rx = r.x, ry = r.y, rz = r.z;
                double rx2 = rx * rx, ry2 = ry * ry, rz2 = rz * rz;

                m00 += w * (ry2 + rz2);
                m01 += w * (-rx * ry);
                m02 += w * (-rx * rz);
                m11 += w * (rx2 + rz2);
                m12 += w * (-ry * rz);
                m22 += w * (rx2 + ry2);

                // Right-hand side accumulation for b = Σ w * (r × v)
                Double3 rxv = Double3.Cross(r, v);
                b0 += w * rxv.x;
                b1 += w * rxv.y;
                b2 += w * rxv.z;

                sumSpeed += w * v.magnitude;
                totalWeight += w;
            }
        }

        /// <summary>
        /// Solves the symmetric linear system using Tikhonov regularization for stability.
        /// </summary>
        private static bool SolveForAngularVelocity(
            double m00, double m01, double m02, double m11, double m12, double m22,
            double b0, double b1, double b2, out Double3 omega) {

            // Apply regularization to prevent singularity in collinear/point cases
            double trace = m00 + m11 + m22;
            double lambda = Math.Max(MinRegularization, RegularizationScale * trace);
            m00 += lambda;
            m11 += lambda;
            m22 += lambda;

            return LinearAlgebra.Solve3x3Symmetric(m00, m01, m02, m11, m12, m22, b0, b1, b2, out omega);
        }

        /// <summary>
        /// Computes per-cell residuals and updates the result aggregate statistics and score.
        /// </summary>
        /// <remarks>
        /// Residuals are the "leftover" velocity that can't be explained by a single rigid plate rotation.
        /// <c>v_residual = v_observed - v_rigid</c>
        /// 
        /// Physical interpretation:
        /// - Near zero: The cell is moving exactly as a rigid body would (happy spinning with the plate).
        /// - Pointing outward: The cell is stretching away from neighbors (local extension/rifting).
        /// - Pointing inward: The cell is compressing into neighbors (local shortening/thrusting).
        /// - Tangential offset: The cell is shearing relative to the bulk rotation (strike-slip zone).
        /// 
        /// If all residuals are zero, the feature is a perfectly rigid plate. Large residuals indicate
        /// internal deformation, which feeds into the TectonicFailureAnalysis for edge failure detection.
        /// </remarks>
        private static void EvaluateFitQuality(
            Dual topology, HashSet<int> cells, Dictionary<int, Double3> velocities,
            RigidMotionFitResult result) {

            double sumResidualSq = 0;
            double sumResidual = 0;
            double maxResidual = 0;
            int validCount = 0;

            foreach (int cellIndex in cells) {
                if (!velocities.TryGetValue(cellIndex, out var v)) continue;
                var r = topology.Cells[cellIndex].Centre;

                // Theoretical rigid velocity: v_rigid = ω × r
                Double3 vRigid = Double3.Cross(result.OmegaFit, r);
                // Ensure tangency (numerical drift correction)
                vRigid = vRigid - r * Double3.Dot(vRigid, r);

                // Residual = observed velocity minus the rigid contribution.
                // This is the internal deformation velocity at this cell.
                Double3 vRes = v - vRigid;

                result.CellRigidVelocities[cellIndex] = vRigid;
                result.CellResiduals[cellIndex] = vRes;

                double resMag = vRes.magnitude;
                sumResidualSq += resMag * resMag;
                sumResidual += resMag;
                maxResidual = Math.Max(maxResidual, resMag);
                validCount++;
            }

            if (validCount > 0) {
                result.ResidualRMS = Math.Sqrt(sumResidualSq / validCount);
                result.ResidualMean = sumResidual / validCount;
                result.ResidualMax = maxResidual;

                // Rigid fit score: normalized measure of how much motion is explained by rotation
                if (result.MeanSpeed > Double3.kEpsilon) {
                    result.RigidFitScore = Math.Max(0, Math.Min(1, 1.0 - result.ResidualRMS / result.MeanSpeed));
                } else {
                    result.RigidFitScore = 1.0;
                }
            }
        }
    }
}
