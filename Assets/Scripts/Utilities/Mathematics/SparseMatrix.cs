using System;
using System.Collections.Generic;

namespace Basanos.Utilities.Mathematics {
    #region SparseMatrix
    
    /// <summary>
    /// Sparse matrix implementation using Dictionary of Keys (DOK) format for assembly
    /// and Compressed Sparse Row (CSR) format for solving.
    /// Optimized for symmetric positive definite matrices used in FEM-style stress analysis.
    /// </summary>
    public class SparseMatrix {
        #region Fields
        
        private readonly int _rows;
        private readonly int _cols;
        
        // DOK storage for assembly phase: (row, col) -> value
        private readonly Dictionary<(int, int), double> _dok;
        
        // CSR storage for solve phase (populated on Finalize())
        private double[] _csrValues;
        private int[] _csrColIndices;
        private int[] _csrRowPointers;
        private bool _isFinalized;
        
        #endregion
        
        #region Properties
        
        /// <summary>Number of rows in the matrix.</summary>
        public int Rows => _rows;
        
        /// <summary>Number of columns in the matrix.</summary>
        public int Cols => _cols;
        
        /// <summary>Number of non-zero entries.</summary>
        public int NonZeroCount => _isFinalized ? _csrValues.Length : _dok.Count;
        
        /// <summary>Whether the matrix has been finalized for solving.</summary>
        public bool IsFinalized => _isFinalized;
        
        #endregion
        
        #region Constructor
        
        /// <summary>
        /// Creates a new sparse matrix with the given dimensions.
        /// </summary>
        public SparseMatrix(int rows, int cols) {
            if (rows <= 0 || cols <= 0)
                throw new ArgumentException("Matrix dimensions must be positive");
            
            _rows = rows;
            _cols = cols;
            _dok = new Dictionary<(int, int), double>();
            _isFinalized = false;
        }
        
        /// <summary>
        /// Creates a square sparse matrix.
        /// </summary>
        public SparseMatrix(int size) : this(size, size) { }
        
        #endregion
        
        #region DOK Assembly Methods
        
        /// <summary>
        /// Gets or sets the value at [row, col].
        /// Setting a value will un-finalize the matrix.
        /// </summary>
        public double this[int row, int col] {
            get {
                ValidateIndices(row, col);
                if (_isFinalized) {
                    return GetCSR(row, col);
                }
                return _dok.TryGetValue((row, col), out double val) ? val : 0.0;
            }
            set {
                ValidateIndices(row, col);
                if (_isFinalized) {
                    _isFinalized = false;
                    _csrValues = null;
                    _csrColIndices = null;
                    _csrRowPointers = null;
                }
                
                if (Math.Abs(value) < Double3.kEpsilon) {
                    _dok.Remove((row, col));
                } else {
                    _dok[(row, col)] = value;
                }
            }
        }
        
        /// <summary>
        /// Adds a value to the element at [row, col].
        /// </summary>
        public void Add(int row, int col, double value) {
            if (Math.Abs(value) < Double3.kEpsilon) return;
            
            ValidateIndices(row, col);
            if (_isFinalized) {
                _isFinalized = false;
                _csrValues = null;
                _csrColIndices = null;
                _csrRowPointers = null;
            }
            
            var key = (row, col);
            if (_dok.TryGetValue(key, out double existing)) {
                double newVal = existing + value;
                if (Math.Abs(newVal) < Double3.kEpsilon) {
                    _dok.Remove(key);
                } else {
                    _dok[key] = newVal;
                }
            } else {
                _dok[key] = value;
            }
        }
        
        /// <summary>
        /// Adds a 2x2 block at the specified starting row and column.
        /// </summary>
        public void AddBlock2x2(int startRow, int startCol, double m00, double m01, double m10, double m11) {
            Add(startRow, startCol, m00);
            Add(startRow, startCol + 1, m01);
            Add(startRow + 1, startCol, m10);
            Add(startRow + 1, startCol + 1, m11);
        }
        
        /// <summary>
        /// Adds a 3x3 block at the specified starting row and column.
        /// </summary>
        public void AddBlock3x3(int startRow, int startCol, Matrix3x3 block) {
            for (int i = 0; i < 3; i++) {
                for (int j = 0; j < 3; j++) {
                    Add(startRow + i, startCol + j, block[i, j]);
                }
            }
        }
        
        /// <summary>
        /// Adds a 2x3 block (from B^T * M where B is 3x2 and M is 3x3).
        /// </summary>
        public void AddBlock2x3(int startRow, int startCol, double[,] block) {
            for (int i = 0; i < 2; i++) {
                for (int j = 0; j < 3; j++) {
                    Add(startRow + i, startCol + j, block[i, j]);
                }
            }
        }
        
        /// <summary>
        /// Adds a 3x2 block (from M * B where B is 3x2 and M is 3x3).
        /// </summary>
        public void AddBlock3x2(int startRow, int startCol, double[,] block) {
            for (int i = 0; i < 3; i++) {
                for (int j = 0; j < 2; j++) {
                    Add(startRow + i, startCol + j, block[i, j]);
                }
            }
        }
        
        /// <summary>
        /// Sets diagonal element to 1 and zeros the corresponding row and column (for pinning DOFs).
        /// </summary>
        public void PinDOF(int dofIndex) {
            ValidateIndices(dofIndex, dofIndex);
            
            // Remove all entries in this row and column
            var keysToRemove = new List<(int, int)>();
            foreach (var key in _dok.Keys) {
                if (key.Item1 == dofIndex || key.Item2 == dofIndex) {
                    keysToRemove.Add(key);
                }
            }
            foreach (var key in keysToRemove) {
                _dok.Remove(key);
            }
            
            // Set diagonal to 1
            _dok[(dofIndex, dofIndex)] = 1.0;
            
            if (_isFinalized) {
                _isFinalized = false;
            }
        }
        
        #endregion
        
        #region CSR Conversion
        
        /// <summary>
        /// Finalizes the matrix, converting from DOK to CSR format for efficient solving.
        /// </summary>
        public void Finalize() {
            if (_isFinalized) return;
            
            // Sort entries by row, then column
            var sortedEntries = new List<((int row, int col), double value)>();
            foreach (var kvp in _dok) {
                sortedEntries.Add((kvp.Key, kvp.Value));
            }
            sortedEntries.Sort((a, b) => {
                int rowCmp = a.Item1.row.CompareTo(b.Item1.row);
                return rowCmp != 0 ? rowCmp : a.Item1.col.CompareTo(b.Item1.col);
            });
            
            int nnz = sortedEntries.Count;
            _csrValues = new double[nnz];
            _csrColIndices = new int[nnz];
            _csrRowPointers = new int[_rows + 1];
            
            int currentRow = 0;
            _csrRowPointers[0] = 0;
            
            for (int i = 0; i < nnz; i++) {
                var entry = sortedEntries[i];
                int row = entry.Item1.row;
                
                while (currentRow < row) {
                    currentRow++;
                    _csrRowPointers[currentRow] = i;
                }
                
                _csrValues[i] = entry.value;
                _csrColIndices[i] = entry.Item1.col;
            }
            
            // Fill remaining row pointers
            while (currentRow < _rows) {
                currentRow++;
                _csrRowPointers[currentRow] = nnz;
            }
            
            _isFinalized = true;
        }
        
        private double GetCSR(int row, int col) {
            int start = _csrRowPointers[row];
            int end = _csrRowPointers[row + 1];
            
            for (int i = start; i < end; i++) {
                if (_csrColIndices[i] == col) {
                    return _csrValues[i];
                }
                if (_csrColIndices[i] > col) break; // Columns are sorted
            }
            return 0.0;
        }
        
        #endregion
        
        #region Matrix-Vector Operations
        
        /// <summary>
        /// Computes matrix-vector product: y = A * x.
        /// </summary>
        public double[] Multiply(double[] x) {
            if (x.Length != _cols)
                throw new ArgumentException($"Vector length {x.Length} doesn't match matrix columns {_cols}");
            
            double[] y = new double[_rows];
            
            if (_isFinalized) {
                // Use CSR format for efficient multiplication
                for (int row = 0; row < _rows; row++) {
                    double sum = 0.0;
                    int start = _csrRowPointers[row];
                    int end = _csrRowPointers[row + 1];
                    
                    for (int i = start; i < end; i++) {
                        sum += _csrValues[i] * x[_csrColIndices[i]];
                    }
                    y[row] = sum;
                }
            } else {
                // Use DOK format
                foreach (var kvp in _dok) {
                    y[kvp.Key.Item1] += kvp.Value * x[kvp.Key.Item2];
                }
            }
            
            return y;
        }
        
        /// <summary>
        /// Computes y = y + alpha * A * x.
        /// </summary>
        public void MultiplyAdd(double[] x, double[] y, double alpha = 1.0) {
            if (x.Length != _cols)
                throw new ArgumentException($"Vector length {x.Length} doesn't match matrix columns {_cols}");
            if (y.Length != _rows)
                throw new ArgumentException($"Output vector length {y.Length} doesn't match matrix rows {_rows}");
            
            if (_isFinalized) {
                for (int row = 0; row < _rows; row++) {
                    double sum = 0.0;
                    int start = _csrRowPointers[row];
                    int end = _csrRowPointers[row + 1];
                    
                    for (int i = start; i < end; i++) {
                        sum += _csrValues[i] * x[_csrColIndices[i]];
                    }
                    y[row] += alpha * sum;
                }
            } else {
                foreach (var kvp in _dok) {
                    y[kvp.Key.Item1] += alpha * kvp.Value * x[kvp.Key.Item2];
                }
            }
        }
        
        #endregion
        
        #region Dense Conversion
        
        /// <summary>
        /// Converts the sparse matrix to a dense 2D array.
        /// Use with caution for large matrices.
        /// </summary>
        public double[,] ToDense() {
            double[,] dense = new double[_rows, _cols];
            
            if (_isFinalized) {
                for (int row = 0; row < _rows; row++) {
                    int start = _csrRowPointers[row];
                    int end = _csrRowPointers[row + 1];
                    
                    for (int i = start; i < end; i++) {
                        dense[row, _csrColIndices[i]] = _csrValues[i];
                    }
                }
            } else {
                foreach (var kvp in _dok) {
                    dense[kvp.Key.Item1, kvp.Key.Item2] = kvp.Value;
                }
            }
            
            return dense;
        }
        
        #endregion
        
        #region Utility
        
        private void ValidateIndices(int row, int col) {
            if (row < 0 || row >= _rows)
                throw new IndexOutOfRangeException($"Row index {row} out of range [0, {_rows})");
            if (col < 0 || col >= _cols)
                throw new IndexOutOfRangeException($"Column index {col} out of range [0, {_cols})");
        }
        
        /// <summary>
        /// Returns the diagonal elements as an array.
        /// </summary>
        public double[] GetDiagonal() {
            int n = Math.Min(_rows, _cols);
            double[] diag = new double[n];
            
            for (int i = 0; i < n; i++) {
                diag[i] = this[i, i];
            }
            
            return diag;
        }
        
        /// <summary>
        /// Clears all entries in the matrix.
        /// </summary>
        public void Clear() {
            _dok.Clear();
            _csrValues = null;
            _csrColIndices = null;
            _csrRowPointers = null;
            _isFinalized = false;
        }
        
        #endregion
    }
    
    #endregion
}
