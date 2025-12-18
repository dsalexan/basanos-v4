using System;

namespace Basanos.Utilities.Mathematics {
    #region CholeskySolver
    
    /// <summary>
    /// Cholesky decomposition solver for symmetric positive definite matrices.
    /// Uses dense storage (suitable for small-to-medium systems from stress analysis).
    /// Decomposes A = L * L^T where L is lower triangular, then solves via forward/back substitution.
    /// </summary>
    public class CholeskySolver {
        #region Fields
        
        private readonly int _n;
        private readonly double[,] _L; // Lower triangular factor
        private bool _isFactored;
        
        #endregion
        
        #region Properties
        
        /// <summary>Size of the matrix.</summary>
        public int Size => _n;
        
        /// <summary>Whether the matrix has been factored.</summary>
        public bool IsFactored => _isFactored;
        
        #endregion
        
        #region Constructor
        
        /// <summary>
        /// Creates a Cholesky solver for an n x n system.
        /// </summary>
        public CholeskySolver(int n) {
            if (n <= 0) throw new ArgumentException("Matrix size must be positive");
            _n = n;
            _L = new double[n, n];
            _isFactored = false;
        }
        
        #endregion
        
        #region Factorization
        
        /// <summary>
        /// Performs Cholesky decomposition on a symmetric positive definite matrix.
        /// The matrix is provided as a 2D array.
        /// </summary>
        /// <param name="A">Symmetric positive definite matrix (only lower triangle is used).</param>
        /// <returns>True if decomposition succeeded, false if matrix is not positive definite.</returns>
        public bool Factor(double[,] A) {
            if (A.GetLength(0) != _n || A.GetLength(1) != _n)
                throw new ArgumentException($"Matrix dimensions {A.GetLength(0)}x{A.GetLength(1)} don't match solver size {_n}");
            
            _isFactored = false;
            
            // Clear L
            Array.Clear(_L, 0, _n * _n);
            
            for (int i = 0; i < _n; i++) {
                for (int j = 0; j <= i; j++) {
                    double sum = 0.0;
                    
                    if (i == j) {
                        // Diagonal element
                        for (int k = 0; k < j; k++) {
                            sum += _L[j, k] * _L[j, k];
                        }
                        double diag = A[j, j] - sum;
                        
                        if (diag <= 0.0) {
                            // Matrix is not positive definite
                            UnityEngine.Debug.LogError($"Cholesky failed at DOF {j}: diagonal became {diag:E4} (A[{j},{j}]={A[j,j]:E4}, sum={sum:E4})");
                            return false;
                        }
                        _L[j, j] = Math.Sqrt(diag);
                    } else {
                        // Off-diagonal element
                        for (int k = 0; k < j; k++) {
                            sum += _L[i, k] * _L[j, k];
                        }
                        _L[i, j] = (A[i, j] - sum) / _L[j, j];
                    }
                }
            }
            
            _isFactored = true;
            return true;
        }
        
        /// <summary>
        /// Performs Cholesky decomposition on a sparse matrix.
        /// Converts to dense internally (suitable for small systems).
        /// </summary>
        public bool Factor(SparseMatrix A) {
            if (A.Rows != _n || A.Cols != _n)
                throw new ArgumentException($"Matrix dimensions {A.Rows}x{A.Cols} don't match solver size {_n}");
            
            return Factor(A.ToDense());
        }
        
        #endregion
        
        #region Solve
        
        /// <summary>
        /// Solves the system A * x = b using the pre-computed Cholesky factorization.
        /// A = L * L^T, so we solve L * y = b (forward) then L^T * x = y (backward).
        /// </summary>
        /// <param name="b">Right-hand side vector.</param>
        /// <returns>Solution vector x.</returns>
        public double[] Solve(double[] b) {
            if (!_isFactored)
                throw new InvalidOperationException("Matrix has not been factored. Call Factor() first.");
            if (b.Length != _n)
                throw new ArgumentException($"Vector length {b.Length} doesn't match matrix size {_n}");
            
            double[] x = new double[_n];
            double[] y = new double[_n];
            
            // Forward substitution: L * y = b
            for (int i = 0; i < _n; i++) {
                double sum = b[i];
                for (int j = 0; j < i; j++) {
                    sum -= _L[i, j] * y[j];
                }
                y[i] = sum / _L[i, i];
            }
            
            // Backward substitution: L^T * x = y
            for (int i = _n - 1; i >= 0; i--) {
                double sum = y[i];
                for (int j = i + 1; j < _n; j++) {
                    sum -= _L[j, i] * x[j]; // L^T[i,j] = L[j,i]
                }
                x[i] = sum / _L[i, i];
            }
            
            return x;
        }
        
        /// <summary>
        /// Solves the system A * x = b, storing result in-place in b.
        /// </summary>
        public void SolveInPlace(double[] b) {
            double[] x = Solve(b);
            Array.Copy(x, b, _n);
        }
        
        /// <summary>
        /// Solves multiple right-hand sides simultaneously.
        /// </summary>
        /// <param name="B">Matrix where each column is a right-hand side.</param>
        /// <returns>Matrix where each column is the corresponding solution.</returns>
        public double[,] SolveMultiple(double[,] B) {
            if (!_isFactored)
                throw new InvalidOperationException("Matrix has not been factored. Call Factor() first.");
            
            int nCols = B.GetLength(1);
            if (B.GetLength(0) != _n)
                throw new ArgumentException($"Matrix rows {B.GetLength(0)} don't match matrix size {_n}");
            
            double[,] X = new double[_n, nCols];
            double[] b = new double[_n];
            
            for (int col = 0; col < nCols; col++) {
                // Extract column
                for (int i = 0; i < _n; i++) {
                    b[i] = B[i, col];
                }
                
                // Solve
                double[] x = Solve(b);
                
                // Store result
                for (int i = 0; i < _n; i++) {
                    X[i, col] = x[i];
                }
            }
            
            return X;
        }
        
        #endregion
        
        #region Utility
        
        /// <summary>
        /// Computes the determinant of the original matrix A.
        /// det(A) = det(L)^2 = (product of diagonal elements of L)^2.
        /// </summary>
        public double Determinant() {
            if (!_isFactored)
                throw new InvalidOperationException("Matrix has not been factored");
            
            double detL = 1.0;
            for (int i = 0; i < _n; i++) {
                detL *= _L[i, i];
            }
            return detL * detL;
        }
        
        /// <summary>
        /// Computes the log determinant of the original matrix A.
        /// log(det(A)) = 2 * sum(log(L[i,i])).
        /// </summary>
        public double LogDeterminant() {
            if (!_isFactored)
                throw new InvalidOperationException("Matrix has not been factored");
            
            double logDetL = 0.0;
            for (int i = 0; i < _n; i++) {
                logDetL += Math.Log(_L[i, i]);
            }
            return 2.0 * logDetL;
        }
        
        /// <summary>
        /// Gets the lower triangular factor L (as a copy).
        /// </summary>
        public double[,] GetL() {
            if (!_isFactored)
                throw new InvalidOperationException("Matrix has not been factored");
            
            double[,] result = new double[_n, _n];
            Array.Copy(_L, result, _n * _n);
            return result;
        }
        
        /// <summary>
        /// Computes the inverse of the original matrix A.
        /// Warning: Creating the full inverse is expensive; prefer Solve() when possible.
        /// </summary>
        public double[,] Inverse() {
            if (!_isFactored)
                throw new InvalidOperationException("Matrix has not been factored");
            
            // Solve A * X = I
            double[,] I = new double[_n, _n];
            for (int i = 0; i < _n; i++) {
                I[i, i] = 1.0;
            }
            
            return SolveMultiple(I);
        }
        
        #endregion
        
        #region Static Helper
        
        /// <summary>
        /// One-shot solve: factors the matrix and solves the system.
        /// </summary>
        /// <param name="A">Symmetric positive definite matrix.</param>
        /// <param name="b">Right-hand side vector.</param>
        /// <returns>Solution vector, or null if factorization failed.</returns>
        public static double[] Solve(double[,] A, double[] b) {
            int n = A.GetLength(0);
            var solver = new CholeskySolver(n);
            if (!solver.Factor(A)) {
                return null;
            }
            return solver.Solve(b);
        }
        
        /// <summary>
        /// One-shot solve for sparse matrix.
        /// </summary>
        public static double[] Solve(SparseMatrix A, double[] b) {
            var solver = new CholeskySolver(A.Rows);
            if (!solver.Factor(A)) {
                return null;
            }
            return solver.Solve(b);
        }
        
        #endregion
    }
    
    #endregion
}
