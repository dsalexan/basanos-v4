using System;
namespace Basanos.Utilities.Mathematics {
    public static class LinearAlgebra {
        
        /// <summary>
        /// Solves a 3x3 symmetric positive definite system Mx = b using explicit inverse.
        /// </summary>
        public static bool Solve3x3Symmetric(
            double m00, double m01, double m02,
            double m11, double m12, double m22,
            double b0, double b1, double b2,
            out Double3 result) {
            
            // Compute determinant using cofactor expansion
            // M = [ m00 m01 m02 ]
            //     [ m01 m11 m12 ]  (symmetric: m10=m01, m20=m02, m21=m12)
            //     [ m02 m12 m22 ]
            
            double c00 = m11 * m22 - m12 * m12;  // cofactor of m00
            double c01 = m02 * m12 - m01 * m22;  // cofactor of m01 (negated for adjugate)
            double c02 = m01 * m12 - m02 * m11;  // cofactor of m02
            
            double det = m00 * c00 + m01 * c01 + m02 * c02;
            
            if (Math.Abs(det) < 1e-20) {
                result = Double3.zero;
                return false;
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
            
            result = new Double3(x0, x1, x2);
            return true;
        }

    }
}
