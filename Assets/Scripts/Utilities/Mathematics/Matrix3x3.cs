using System;
using System.Runtime.CompilerServices;

namespace Basanos.Utilities.Mathematics {
    #region Matrix3x3
    
    /// <summary>
    /// Double-precision 3x3 matrix for linear algebra operations.
    /// Stored in row-major order: m[row, col] = m[row * 3 + col].
    /// Used for tangent plane transformations and stress tensor calculations.
    /// </summary>
    [Serializable]
    public struct Matrix3x3 : IEquatable<Matrix3x3> {
        #region Fields
        
        // Row-major storage: m00, m01, m02, m10, m11, m12, m20, m21, m22
        public double m00, m01, m02;
        public double m10, m11, m12;
        public double m20, m21, m22;
        
        #endregion
        
        #region Static Instances
        
        /// <summary>Zero matrix.</summary>
        public static readonly Matrix3x3 zero = new Matrix3x3(0, 0, 0, 0, 0, 0, 0, 0, 0);
        
        /// <summary>Identity matrix.</summary>
        public static readonly Matrix3x3 identity = new Matrix3x3(1, 0, 0, 0, 1, 0, 0, 0, 1);
        
        #endregion
        
        #region Constructors
        
        /// <summary>
        /// Creates a 3x3 matrix from individual elements (row-major order).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Matrix3x3(double m00, double m01, double m02,
                         double m10, double m11, double m12,
                         double m20, double m21, double m22) {
            this.m00 = m00; this.m01 = m01; this.m02 = m02;
            this.m10 = m10; this.m11 = m11; this.m12 = m12;
            this.m20 = m20; this.m21 = m21; this.m22 = m22;
        }
        
        /// <summary>
        /// Creates a 3x3 matrix from three column vectors.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 FromColumns(Double3 c0, Double3 c1, Double3 c2) {
            return new Matrix3x3(
                c0.x, c1.x, c2.x,
                c0.y, c1.y, c2.y,
                c0.z, c1.z, c2.z
            );
        }
        
        /// <summary>
        /// Creates a 3x3 matrix from three row vectors.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 FromRows(Double3 r0, Double3 r1, Double3 r2) {
            return new Matrix3x3(
                r0.x, r0.y, r0.z,
                r1.x, r1.y, r1.z,
                r2.x, r2.y, r2.z
            );
        }
        
        #endregion
        
        #region Indexer
        
        /// <summary>
        /// Gets or sets element at [row, col].
        /// </summary>
        public double this[int row, int col] {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get {
                return (row, col) switch {
                    (0, 0) => m00, (0, 1) => m01, (0, 2) => m02,
                    (1, 0) => m10, (1, 1) => m11, (1, 2) => m12,
                    (2, 0) => m20, (2, 1) => m21, (2, 2) => m22,
                    _ => throw new IndexOutOfRangeException($"Invalid Matrix3x3 index [{row}, {col}]")
                };
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set {
                switch ((row, col)) {
                    case (0, 0): m00 = value; break;
                    case (0, 1): m01 = value; break;
                    case (0, 2): m02 = value; break;
                    case (1, 0): m10 = value; break;
                    case (1, 1): m11 = value; break;
                    case (1, 2): m12 = value; break;
                    case (2, 0): m20 = value; break;
                    case (2, 1): m21 = value; break;
                    case (2, 2): m22 = value; break;
                    default: throw new IndexOutOfRangeException($"Invalid Matrix3x3 index [{row}, {col}]");
                }
            }
        }
        
        #endregion
        
        #region Row/Column Access
        
        /// <summary>Gets the specified row as a Double3.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Double3 GetRow(int row) {
            return row switch {
                0 => new Double3(m00, m01, m02),
                1 => new Double3(m10, m11, m12),
                2 => new Double3(m20, m21, m22),
                _ => throw new IndexOutOfRangeException($"Invalid row index {row}")
            };
        }
        
        /// <summary>Gets the specified column as a Double3.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Double3 GetColumn(int col) {
            return col switch {
                0 => new Double3(m00, m10, m20),
                1 => new Double3(m01, m11, m21),
                2 => new Double3(m02, m12, m22),
                _ => throw new IndexOutOfRangeException($"Invalid column index {col}")
            };
        }
        
        /// <summary>Sets the specified row from a Double3.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetRow(int row, Double3 v) {
            switch (row) {
                case 0: m00 = v.x; m01 = v.y; m02 = v.z; break;
                case 1: m10 = v.x; m11 = v.y; m12 = v.z; break;
                case 2: m20 = v.x; m21 = v.y; m22 = v.z; break;
                default: throw new IndexOutOfRangeException($"Invalid row index {row}");
            }
        }
        
        /// <summary>Sets the specified column from a Double3.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetColumn(int col, Double3 v) {
            switch (col) {
                case 0: m00 = v.x; m10 = v.y; m20 = v.z; break;
                case 1: m01 = v.x; m11 = v.y; m21 = v.z; break;
                case 2: m02 = v.x; m12 = v.y; m22 = v.z; break;
                default: throw new IndexOutOfRangeException($"Invalid column index {col}");
            }
        }
        
        #endregion
        
        #region Basic Operations
        
        /// <summary>Returns the transpose of this matrix.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Matrix3x3 Transpose() {
            return new Matrix3x3(
                m00, m10, m20,
                m01, m11, m21,
                m02, m12, m22
            );
        }
        
        /// <summary>Returns the determinant of this matrix.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double Determinant() {
            return m00 * (m11 * m22 - m12 * m21)
                 - m01 * (m10 * m22 - m12 * m20)
                 + m02 * (m10 * m21 - m11 * m20);
        }
        
        /// <summary>Returns the trace (sum of diagonal elements).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double Trace() => m00 + m11 + m22;
        
        /// <summary>Returns the Frobenius norm squared.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double FrobeniusNormSq() {
            return m00 * m00 + m01 * m01 + m02 * m02
                 + m10 * m10 + m11 * m11 + m12 * m12
                 + m20 * m20 + m21 * m21 + m22 * m22;
        }
        
        /// <summary>Returns the Frobenius norm.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double FrobeniusNorm() => Math.Sqrt(FrobeniusNormSq());
        
        #endregion
        
        #region Static Factory Methods
        
        /// <summary>
        /// Creates the outer product of two vectors: a ⊗ b = a * b^T.
        /// Result[i,j] = a[i] * b[j].
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 OuterProduct(Double3 a, Double3 b) {
            return new Matrix3x3(
                a.x * b.x, a.x * b.y, a.x * b.z,
                a.y * b.x, a.y * b.y, a.y * b.z,
                a.z * b.x, a.z * b.y, a.z * b.z
            );
        }
        
        /// <summary>
        /// Creates the skew-symmetric (cross-product) matrix for vector v.
        /// skew(v) * u = v × u for any vector u.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 Skew(Double3 v) {
            return new Matrix3x3(
                0,    -v.z,  v.y,
                v.z,   0,   -v.x,
               -v.y,  v.x,   0
            );
        }
        
        /// <summary>
        /// Creates the negative skew-symmetric matrix: -[v]_×.
        /// Used for rigid body kinematics: u = ω × x = -[x]_× ω = G ω.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 NegativeSkew(Double3 v) {
            return new Matrix3x3(
                0,     v.z, -v.y,
               -v.z,   0,    v.x,
                v.y,  -v.x,  0
            );
        }
        
        /// <summary>
        /// Creates a diagonal matrix with the given diagonal elements.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 Diagonal(double d0, double d1, double d2) {
            return new Matrix3x3(
                d0, 0,  0,
                0,  d1, 0,
                0,  0,  d2
            );
        }
        
        /// <summary>
        /// Creates a diagonal matrix with uniform diagonal.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 Diagonal(double d) => Diagonal(d, d, d);
        
        /// <summary>
        /// Creates a projection matrix onto the tangent plane at point n (assumed normalized).
        /// P = I - n ⊗ n.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 TangentProjection(Double3 n) {
            return identity - OuterProduct(n, n);
        }
        
        #endregion
        
        #region Matrix-Vector Multiplication
        
        /// <summary>
        /// Multiplies matrix by vector: result = M * v.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 operator *(Matrix3x3 m, Double3 v) {
            return new Double3(
                m.m00 * v.x + m.m01 * v.y + m.m02 * v.z,
                m.m10 * v.x + m.m11 * v.y + m.m12 * v.z,
                m.m20 * v.x + m.m21 * v.y + m.m22 * v.z
            );
        }
        
        /// <summary>
        /// Multiplies vector by matrix (row vector): result = v^T * M.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 Multiply(Double3 v, Matrix3x3 m) {
            return new Double3(
                v.x * m.m00 + v.y * m.m10 + v.z * m.m20,
                v.x * m.m01 + v.y * m.m11 + v.z * m.m21,
                v.x * m.m02 + v.y * m.m12 + v.z * m.m22
            );
        }
        
        #endregion
        
        #region Matrix-Matrix Operations
        
        /// <summary>Matrix addition.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 operator +(Matrix3x3 a, Matrix3x3 b) {
            return new Matrix3x3(
                a.m00 + b.m00, a.m01 + b.m01, a.m02 + b.m02,
                a.m10 + b.m10, a.m11 + b.m11, a.m12 + b.m12,
                a.m20 + b.m20, a.m21 + b.m21, a.m22 + b.m22
            );
        }
        
        /// <summary>Matrix subtraction.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 operator -(Matrix3x3 a, Matrix3x3 b) {
            return new Matrix3x3(
                a.m00 - b.m00, a.m01 - b.m01, a.m02 - b.m02,
                a.m10 - b.m10, a.m11 - b.m11, a.m12 - b.m12,
                a.m20 - b.m20, a.m21 - b.m21, a.m22 - b.m22
            );
        }
        
        /// <summary>Matrix negation.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 operator -(Matrix3x3 m) {
            return new Matrix3x3(
                -m.m00, -m.m01, -m.m02,
                -m.m10, -m.m11, -m.m12,
                -m.m20, -m.m21, -m.m22
            );
        }
        
        /// <summary>Scalar multiplication.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 operator *(Matrix3x3 m, double s) {
            return new Matrix3x3(
                m.m00 * s, m.m01 * s, m.m02 * s,
                m.m10 * s, m.m11 * s, m.m12 * s,
                m.m20 * s, m.m21 * s, m.m22 * s
            );
        }
        
        /// <summary>Scalar multiplication (scalar first).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 operator *(double s, Matrix3x3 m) => m * s;
        
        /// <summary>Scalar division.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 operator /(Matrix3x3 m, double s) {
            double inv = 1.0 / s;
            return m * inv;
        }
        
        /// <summary>Matrix multiplication: result = A * B.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix3x3 operator *(Matrix3x3 a, Matrix3x3 b) {
            return new Matrix3x3(
                a.m00 * b.m00 + a.m01 * b.m10 + a.m02 * b.m20,
                a.m00 * b.m01 + a.m01 * b.m11 + a.m02 * b.m21,
                a.m00 * b.m02 + a.m01 * b.m12 + a.m02 * b.m22,
                
                a.m10 * b.m00 + a.m11 * b.m10 + a.m12 * b.m20,
                a.m10 * b.m01 + a.m11 * b.m11 + a.m12 * b.m21,
                a.m10 * b.m02 + a.m11 * b.m12 + a.m12 * b.m22,
                
                a.m20 * b.m00 + a.m21 * b.m10 + a.m22 * b.m20,
                a.m20 * b.m01 + a.m21 * b.m11 + a.m22 * b.m21,
                a.m20 * b.m02 + a.m21 * b.m12 + a.m22 * b.m22
            );
        }
        
        #endregion
        
        #region 2x2 Submatrix Operations
        
        /// <summary>
        /// Extracts a 2x2 submatrix from specific rows and columns.
        /// Used for tangent-plane stress tensor operations.
        /// Returns elements as (m[r0,c0], m[r0,c1], m[r1,c0], m[r1,c1]).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (double, double, double, double) GetSubmatrix2x2(int r0, int r1, int c0, int c1) {
            return (this[r0, c0], this[r0, c1], this[r1, c0], this[r1, c1]);
        }
        
        /// <summary>
        /// Computes eigenvalues of a 2x2 symmetric matrix [a, b; b, c].
        /// Returns (lambda1, lambda2) where lambda1 >= lambda2.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (double, double) Eigenvalues2x2Symmetric(double a, double b, double c) {
            double trace = a + c;
            double det = a * c - b * b;
            double disc = Math.Sqrt(Math.Max(0, trace * trace * 0.25 - det));
            double halfTrace = trace * 0.5;
            return (halfTrace + disc, halfTrace - disc);
        }
        
        /// <summary>
        /// Computes the maximum eigenvalue of a 2x2 symmetric matrix [a, b; b, c].
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double MaxEigenvalue2x2Symmetric(double a, double b, double c) {
            var (e1, _) = Eigenvalues2x2Symmetric(a, b, c);
            return e1;
        }
        
        /// <summary>
        /// Computes 2D von Mises equivalent stress from 2x2 stress tensor [sxx, sxy; sxy, syy].
        /// σ_vm = sqrt(sxx² + syy² - sxx*syy + 3*sxy²).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double VonMises2x2(double sxx, double sxy, double syy) {
            return Math.Sqrt(sxx * sxx + syy * syy - sxx * syy + 3.0 * sxy * sxy);
        }
        
        #endregion
        
        #region Equality
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Matrix3x3 other) {
            return m00.Equals(other.m00) && m01.Equals(other.m01) && m02.Equals(other.m02)
                && m10.Equals(other.m10) && m11.Equals(other.m11) && m12.Equals(other.m12)
                && m20.Equals(other.m20) && m21.Equals(other.m21) && m22.Equals(other.m22);
        }
        
        public override bool Equals(object obj) => obj is Matrix3x3 other && Equals(other);
        
        public override int GetHashCode() => HashCode.Combine(
            HashCode.Combine(m00, m01, m02, m10),
            HashCode.Combine(m11, m12, m20, m21),
            m22
        );
        
        public static bool operator ==(Matrix3x3 a, Matrix3x3 b) => a.Equals(b);
        public static bool operator !=(Matrix3x3 a, Matrix3x3 b) => !a.Equals(b);
        
        #endregion
        
        #region ToString
        
        public override string ToString() {
            return $"[{m00:F4}, {m01:F4}, {m02:F4}]\n" +
                   $"[{m10:F4}, {m11:F4}, {m12:F4}]\n" +
                   $"[{m20:F4}, {m21:F4}, {m22:F4}]";
        }
        
        #endregion
    }
    
    #endregion
}
