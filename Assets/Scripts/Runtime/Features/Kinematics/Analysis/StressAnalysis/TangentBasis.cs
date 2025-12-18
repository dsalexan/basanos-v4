using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.Analysis.StressAnalysis {
    #region TangentBasis
    
    /// <summary>
    /// Static utility class for tangent plane transformations in stress analysis.
    /// Provides helper methods for mapping between 3D and local tangent coordinates.
    /// 
    /// Note: Tangent basis vectors (E1, E2) are now stored directly on Cell and computed
    /// during topology building. This class provides mechanics-specific transformations.
    /// </summary>
    public static class TangentBasis {
        #region B Matrix Operations (Deformable Cells)
        
        /// <summary>
        /// Gets the B_i matrix columns (3x2) that maps local DOFs to 3D displacement.
        /// u = B_i * [q0; q1] = e1*q0 + e2*q1.
        /// Returns the two columns as Double3 vectors.
        /// </summary>
        public static (Double3 col0, Double3 col1) GetBMatrix(Cell cell) {
            return (cell.E1, cell.E2);
        }
        
        /// <summary>
        /// Computes B_i^T * v for a deformable cell.
        /// Maps a 3D force vector to local (2D) force components.
        /// </summary>
        public static (double f0, double f1) ApplyBTranspose(Cell cell, Double3 v) {
            return (Double3.Dot(cell.E1, v), Double3.Dot(cell.E2, v));
        }
        
        /// <summary>
        /// Computes B_i * q for a deformable cell.
        /// Maps local (2D) displacement to 3D.
        /// </summary>
        public static Double3 ApplyB(Cell cell, double q0, double q1) {
            return cell.E1 * q0 + cell.E2 * q1;
        }
        
        #endregion
        
        #region G Matrix Operations (Craton/Rigid Cells)
        
        /// <summary>
        /// Computes the G matrix for a craton cell: G = -skew(x).
        /// For rigid rotation: u = omega × x = -[x]_× omega = G omega.
        /// </summary>
        public static Matrix3x3 GetGMatrix(Double3 cellCenter) {
            // G = -skew(cellCenter)
            return Matrix3x3.NegativeSkew(cellCenter);
        }
        
        /// <summary>
        /// Computes G^T * v for a craton cell.
        /// Maps a 3D force to torque contribution.
        /// G^T = skew(x), so G^T * f = x × f.
        /// </summary>
        public static Double3 ApplyGTranspose(Double3 cellCenter, Double3 v) {
            return Double3.Cross(cellCenter, v);
        }
        
        /// <summary>
        /// Computes G * omega for a craton cell.
        /// Maps rotation vector to displacement: u = omega × x.
        /// </summary>
        public static Double3 ApplyG(Double3 cellCenter, Double3 omega) {
            return Double3.Cross(omega, cellCenter);
        }
        
        #endregion
    }
    
    #endregion
}
