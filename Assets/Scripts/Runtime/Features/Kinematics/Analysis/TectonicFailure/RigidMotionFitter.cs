using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.Analysis.TectonicFailure {
    #region RigidMotionFitResult
    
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
    
    #endregion
    
    #region RigidMotionFitter
    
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
        
        #region Main API
        
        /// <summary>
        /// Fits the best rigid rotation to the given cell velocities.
        /// </summary>
        /// <param name="cellIndices">Set of cell indices in the feature.</param>
        /// <param name="positions">Cell index -> position on sphere (normalized or at radius R).</param>
        /// <param name="velocities">Cell index -> tangent velocity.</param>
        /// <param name="weights">Optional cell index -> weight (default: uniform weights).</param>
        /// <returns>Fit result containing ω and quality metrics.</returns>
        public static RigidMotionFitResult FitRigidMotion(
            HashSet<int> cellIndices,
            Dictionary<int, Double3> positions,
            Dictionary<int, Double3> velocities,
            Dictionary<int, double> weights = null) {
            
            var result = new RigidMotionFitResult {
                Success = false,
                CellResiduals = new Dictionary<int, Double3>(),
                CellRigidVelocities = new Dictionary<int, Double3>()
            };
            
            // Validate inputs
            if (cellIndices == null || cellIndices.Count < MinCellsForFit) {
                result.ErrorMessage = $"Need at least {MinCellsForFit} cells for rigid motion fit.";
                return result;
            }
            
            result.CellCount = cellIndices.Count;
            
            // Build the normal equation: M ω = b
            // For v = ω × r, we have v = -[r]_x ω where [r]_x is the skew-symmetric matrix
            // The normal equations are: (Σ [r]_x^T [r]_x) ω = Σ [r]_x^T v
            
            // M is a 3x3 symmetric matrix, b is a 3-vector
            // M[i,j] stored as flat array: M00, M01, M02, M11, M12, M22 (symmetric)
            double m00 = 0, m01 = 0, m02 = 0, m11 = 0, m12 = 0, m22 = 0;
            double b0 = 0, b1 = 0, b2 = 0;
            double sumSqSpeed = 0;
            double sumSpeed = 0;
            double totalWeight = 0;
            
            foreach (int cellIndex in cellIndices) {
                if (!positions.TryGetValue(cellIndex, out var r)) continue;
                if (!velocities.TryGetValue(cellIndex, out var v)) continue;
                
                double w = 1.0;
                if (weights != null && weights.TryGetValue(cellIndex, out var cellWeight)) {
                    w = cellWeight;
                }
                
                // Ensure position is normalized for consistent scale
                r = r.normalized;
                
                // [r]_x is the skew-symmetric matrix:
                // [  0  -rz  ry ]
                // [ rz   0  -rx ]
                // [-ry  rx   0  ]
                //
                // [r]_x^T [r]_x = 
                // [ ry²+rz²   -rx*ry   -rx*rz ]
                // [ -rx*ry   rx²+rz²   -ry*rz ]
                // [ -rx*rz   -ry*rz   rx²+ry² ]
                
                double rx = r.x, ry = r.y, rz = r.z;
                double rx2 = rx * rx, ry2 = ry * ry, rz2 = rz * rz;
                
                // Accumulate M = Σ w * [r]_x^T [r]_x
                m00 += w * (ry2 + rz2);
                m01 += w * (-rx * ry);
                m02 += w * (-rx * rz);
                m11 += w * (rx2 + rz2);
                m12 += w * (-ry * rz);
                m22 += w * (rx2 + ry2);
                
                // [r]_x^T v = (ry*vz - rz*vy, rz*vx - rx*vz, rx*vy - ry*vx)
                // which is just r × v
                Double3 rxv = Double3.Cross(r, v);
                
                // Accumulate b = Σ w * [r]_x^T v
                b0 += w * rxv.x;
                b1 += w * rxv.y;
                b2 += w * rxv.z;
                
                // Track speed statistics
                double speed = v.magnitude;
                sumSpeed += w * speed;
                sumSqSpeed += w * speed * speed;
                totalWeight += w;
            }
            
            if (totalWeight < Double3.kEpsilon) {
                result.ErrorMessage = "No valid cells with positions and velocities.";
                return result;
            }
            
            result.MeanSpeed = sumSpeed / totalWeight;
            
            // Add Tikhonov regularization for stability
            double trace = m00 + m11 + m22;
            double lambda = Math.Max(MinRegularization, RegularizationScale * trace);
            m00 += lambda;
            m11 += lambda;
            m22 += lambda;
            
            // Solve 3x3 system using Cramer's rule or explicit inverse
            // M is symmetric positive semi-definite (after regularization, positive definite)
            Double3 omega = Solve3x3Symmetric(m00, m01, m02, m11, m12, m22, b0, b1, b2, out bool solveSuccess);
            
            if (!solveSuccess) {
                result.ErrorMessage = "Matrix solve failed - feature may be degenerate.";
                return result;
            }
            
            result.OmegaFit = omega;
            
            // Compute residuals and statistics
            double sumResidualSq = 0;
            double sumResidual = 0;
            double maxResidual = 0;
            int validCount = 0;
            
            foreach (int cellIndex in cellIndices) {
                if (!positions.TryGetValue(cellIndex, out var r)) continue;
                if (!velocities.TryGetValue(cellIndex, out var v)) continue;
                
                r = r.normalized;
                
                // Rigid velocity: v_rigid = ω × r
                Double3 vRigid = Double3.Cross(omega, r);
                
                // Project to tangent plane (numerical safety)
                vRigid = vRigid - r * Double3.Dot(vRigid, r);
                
                // Residual: v_res = v - v_rigid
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
                
                // Compute rigid fit score
                if (result.MeanSpeed > Double3.kEpsilon) {
                    result.RigidFitScore = Math.Max(0, Math.Min(1, 1.0 - result.ResidualRMS / result.MeanSpeed));
                } else {
                    // If mean speed is ~0, consider it a perfect fit (no motion)
                    result.RigidFitScore = 1.0;
                }
            }
            
            result.Success = true;
            return result;
        }
        
        #endregion
        
        #region Linear Algebra Helpers
        
        /// <summary>
        /// Solves a 3x3 symmetric positive definite system Mx = b using explicit inverse.
        /// </summary>
        private static Double3 Solve3x3Symmetric(
            double m00, double m01, double m02,
            double m11, double m12, double m22,
            double b0, double b1, double b2,
            out bool success) {
            
            // Compute determinant using cofactor expansion
            // M = [ m00 m01 m02 ]
            //     [ m01 m11 m12 ]  (symmetric: m10=m01, m20=m02, m21=m12)
            //     [ m02 m12 m22 ]
            
            double c00 = m11 * m22 - m12 * m12;  // cofactor of m00
            double c01 = m02 * m12 - m01 * m22;  // cofactor of m01 (negated for adjugate)
            double c02 = m01 * m12 - m02 * m11;  // cofactor of m02
            
            double det = m00 * c00 + m01 * c01 + m02 * c02;
            
            if (Math.Abs(det) < 1e-20) {
                success = false;
                return Double3.zero;
            }
            
            double invDet = 1.0 / det;
            
            // Compute remaining cofactors for adjugate matrix
            double c11 = m00 * m22 - m02 * m02;  // cofactor of m11
            double c12 = m01 * m02 - m00 * m12;  // cofactor of m12 (negated)
            double c22 = m00 * m11 - m01 * m01;  // cofactor of m22
            
            // x = M^(-1) b = adj(M) b / det
            // adj(M) = [ c00  c01  c02 ]
            //          [ c01  c11  c12 ]
            //          [ c02  c12  c22 ]
            
            double x0 = (c00 * b0 + c01 * b1 + c02 * b2) * invDet;
            double x1 = (c01 * b0 + c11 * b1 + c12 * b2) * invDet;
            double x2 = (c02 * b0 + c12 * b1 + c22 * b2) * invDet;
            
            success = true;
            return new Double3(x0, x1, x2);
        }
        
        #endregion
    }
    
    #endregion
}



