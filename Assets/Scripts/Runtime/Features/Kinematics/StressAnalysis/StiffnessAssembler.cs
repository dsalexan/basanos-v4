using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Planet.Kinematics.StressAnalysis {
    using Planet;
    #region StiffnessAssembler
    
    /// <summary>
    /// Assembles the global stiffness matrix K for the quasi-static stress analysis.
    /// Uses axial (bar) spring elements between adjacent cells.
    /// Handles three cases: deformable-deformable, deformable-craton, craton-craton.
    /// </summary>
    public class StiffnessAssembler {
        #region Nested Types
        
        /// <summary>
        /// Represents an edge between two cells with precomputed properties.
        /// </summary>
        public struct EdgeData {
            public int CellI;
            public int CellJ;
            public Double3 TangentDirection; // Unit tangent t_ij
            public double ArcLength;          // L_ij in radians
            public double Stiffness;          // k_ij
        }
        
        #endregion
        
        #region Fields
        
        private readonly DOFMapper _dofMap;
        private readonly QueryContext _queryContext;
        private readonly Dual _dual;
        private readonly int _resolution;
        
        private readonly List<EdgeData> _edges = new();
        private double _globalScale = 1.0;
        
        #endregion
        
        #region Properties
        
        /// <summary>Global stiffness scale factor.</summary>
        public double GlobalScale {
            get => _globalScale;
            set => _globalScale = value;
        }
        
        /// <summary>List of all edges with computed properties.</summary>
        public IReadOnlyList<EdgeData> Edges => _edges;
        
        #endregion
        
        #region Constructor
        
        /// <summary>
        /// Creates a stiffness assembler with the required components.
        /// Uses PlanetDataProvider for cell data from the global store.
        /// </summary>
        /// <param name="dofMap">DOF mapper for the analysis.</param>
        /// <param name="dataProvider">Provider for planetary cell data.</param>
        /// <param name="dual">The dual mesh.</param>
        /// <param name="resolution">The resolution of the mesh being analyzed.</param>
        public StiffnessAssembler(DOFMapper dofMap, PlanetDataProvider dataProvider, Dual dual, int resolution) {
            _dofMap = dofMap ?? throw new ArgumentNullException(nameof(dofMap));
            _dual = dual ?? throw new ArgumentNullException(nameof(dual));
            _resolution = resolution;
            
            // Create query context with the provider
            var provider = dataProvider ?? PlanetDataProvider.Instance;
            _queryContext = provider.CreateQueryContext(resolution);
        }
        
        /// <summary>
        /// Creates a stiffness assembler using the global PlanetDataProvider.
        /// </summary>
        /// <param name="dofMap">DOF mapper for the analysis.</param>
        /// <param name="dual">The dual mesh.</param>
        /// <param name="resolution">The resolution of the mesh being analyzed.</param>
        public StiffnessAssembler(DOFMapper dofMap, Dual dual, int resolution)
            : this(dofMap, PlanetDataProvider.Instance, dual, resolution) {
        }
        
        #endregion
        
        #region Edge Computation
        
        /// <summary>
        /// Computes all edges and their stiffness values.
        /// </summary>
        public void ComputeEdges() {
            _edges.Clear();
            
            var processedEdges = new HashSet<(int, int)>();
            
            foreach (int cellI in _dofMap.AllCells) {
                var neighbors = _dual.Neighbourhood[cellI];
                
                foreach (int cellJ in neighbors) {
                    // Skip if neighbor is not in the feature
                    if (!_dofMap.AllCells.Contains(cellJ)) continue;
                    
                    // Avoid processing the same edge twice
                    var edgeKey = cellI < cellJ ? (cellI, cellJ) : (cellJ, cellI);
                    if (!processedEdges.Add(edgeKey)) continue;
                    
                    // Get cell centers
                    var cellObjI = _dual.GetCell(cellI);
                    var cellObjJ = _dual.GetCell(cellJ);
                    Double3 xi = cellObjI.Centre;
                    Double3 xj = cellObjJ.Centre;
                    
                    // Compute edge tangent direction
                    Double3 t_ij = Cell.ComputeEdgeTangent(xi, xj);
                    if (t_ij.sqrMagnitude < Double3.kEpsilon) continue; // Skip degenerate edges
                    
                    // Compute arc length
                    double L_ij = Cell.ComputeArcLength(xi, xj);
                    if (L_ij < 1e-8) continue; // Skip zero-length edges
                    
                    // Get material properties via PlanetDataProvider
                    var dataI = _queryContext.GetCellData(cellI);
                    var dataJ = _queryContext.GetCellData(cellJ);
                    
                    // Harmonic mean of stiffness
                    double E_ij;
                    if (dataI.Stiffness < 1e-10 || dataJ.Stiffness < 1e-10) {
                        E_ij = Math.Max(dataI.Stiffness, dataJ.Stiffness);
                    } else {
                        E_ij = 2.0 * dataI.Stiffness * dataJ.Stiffness / (dataI.Stiffness + dataJ.Stiffness);
                    }
                    
                    // Average thickness
                    double h_ij = 0.5 * (dataI.Thickness + dataJ.Thickness);
                    
                    // Spring stiffness: k = alpha * E * h / L
                    double k_ij = _globalScale * E_ij * h_ij / L_ij;
                    
                    _edges.Add(new EdgeData {
                        CellI = cellI,
                        CellJ = cellJ,
                        TangentDirection = t_ij,
                        ArcLength = L_ij,
                        Stiffness = k_ij
                    });
                }
            }
        }
        
        #endregion
        
        #region Matrix Assembly
        
        /// <summary>
        /// Assembles the global stiffness matrix K.
        /// </summary>
        public SparseMatrix AssembleStiffnessMatrix() {
            int n = _dofMap.TotalDOFs;
            var K = new SparseMatrix(n);
            
            foreach (var edge in _edges) {
                AssembleEdgeContribution(K, edge);
            }
            
            return K;
        }
        
        /// <summary>
        /// Assembles the contribution of a single edge to the stiffness matrix.
        /// </summary>
        private void AssembleEdgeContribution(SparseMatrix K, EdgeData edge) {
            int cellI = edge.CellI;
            int cellJ = edge.CellJ;
            double k = edge.Stiffness;
            Double3 t = edge.TangentDirection;
            
            // S = k * (t ⊗ t) - the 3x3 spring stiffness matrix
            Matrix3x3 S = Matrix3x3.OuterProduct(t, t) * k;
            
            bool iDeformable = _dofMap.IsDeformable(cellI);
            bool jDeformable = _dofMap.IsDeformable(cellJ);
            
            if (iDeformable && jDeformable) {
                AssembleDeformableDeformable(K, S, cellI, cellJ);
            } else if (iDeformable && !jDeformable) {
                AssembleDeformableCraton(K, S, cellI, cellJ);
            } else if (!iDeformable && jDeformable) {
                AssembleDeformableCraton(K, S, cellJ, cellI);
            } else {
                AssembleCratonCraton(K, S, cellI, cellJ);
            }
        }
        
        /// <summary>
        /// Case 1: Both cells are deformable.
        /// K[ii] += B_i^T S B_i, K[jj] += B_j^T S B_j
        /// K[ij] -= B_i^T S B_j, K[ji] -= B_j^T S B_i
        /// </summary>
        private void AssembleDeformableDeformable(SparseMatrix K, Matrix3x3 S, int cellI, int cellJ) {
            var dofI = _dofMap.GetDeformableDOF(cellI);
            var dofJ = _dofMap.GetDeformableDOF(cellJ);
            
            var (e1i, e2i) = TangentBasis.GetBMatrix(_dual.GetCell(cellI));
            var (e1j, e2j) = TangentBasis.GetBMatrix(_dual.GetCell(cellJ));
            
            // Compute B_i^T S B_i (2x2)
            var Kii = ComputeBTSB(S, e1i, e2i, e1i, e2i);
            AddBlock2x2(K, dofI.Q0, dofI.Q0, Kii);
            
            // Compute B_j^T S B_j (2x2)
            var Kjj = ComputeBTSB(S, e1j, e2j, e1j, e2j);
            AddBlock2x2(K, dofJ.Q0, dofJ.Q0, Kjj);
            
            // Compute -B_i^T S B_j (2x2)
            var Kij = ComputeBTSB(S, e1i, e2i, e1j, e2j);
            AddBlock2x2(K, dofI.Q0, dofJ.Q0, Kij, -1.0);
            
            // Compute -B_j^T S B_i (2x2)
            var Kji = ComputeBTSB(S, e1j, e2j, e1i, e2i);
            AddBlock2x2(K, dofJ.Q0, dofI.Q0, Kji, -1.0);
        }
        
        /// <summary>
        /// Case 2: One cell deformable, one in craton.
        /// cellD is deformable, cellC is in craton.
        /// </summary>
        private void AssembleDeformableCraton(SparseMatrix K, Matrix3x3 S, int cellD, int cellC) {
            var dofD = _dofMap.GetDeformableDOF(cellD);
            var dofC = _dofMap.GetCratonDOFForCell(cellC);
            
            var (e1d, e2d) = TangentBasis.GetBMatrix(_dual.GetCell(cellD));
            var cellObjC = _dual.GetCell(cellC);
            Matrix3x3 Gc = TangentBasis.GetGMatrix(cellObjC.Centre);
            
            // K[dd] += B_d^T S B_d
            var Kdd = ComputeBTSB(S, e1d, e2d, e1d, e2d);
            AddBlock2x2(K, dofD.Q0, dofD.Q0, Kdd);
            
            // K[dc] -= B_d^T S G_c (2x3)
            var BtS = ComputeBTS(S, e1d, e2d);
            var Kdc = Multiply2x3By3x3(BtS, Gc);
            AddBlock2x3(K, dofD.Q0, dofC.OmegaX, Kdc, -1.0);
            
            // K[cd] -= G_c^T S B_d (3x2)
            var GtS = Gc.Transpose() * S;
            var Kcd = Multiply3x3By3x2(GtS, e1d, e2d);
            AddBlock3x2(K, dofC.OmegaX, dofD.Q0, Kcd, -1.0);
            
            // K[cc] += G_c^T S G_c (3x3)
            var Kcc = Gc.Transpose() * S * Gc;
            AddBlock3x3(K, dofC.OmegaX, dofC.OmegaX, Kcc);
        }
        
        /// <summary>
        /// Case 3: Both cells in cratons (may be same or different).
        /// </summary>
        private void AssembleCratonCraton(SparseMatrix K, Matrix3x3 S, int cellI, int cellJ) {
            string cratonI = _dofMap.GetCratonId(cellI);
            string cratonJ = _dofMap.GetCratonId(cellJ);
            
            var dofI = _dofMap.GetCratonDOF(cratonI);
            var dofJ = _dofMap.GetCratonDOF(cratonJ);
            
            var cellObjI = _dual.GetCell(cellI);
            var cellObjJ = _dual.GetCell(cellJ);
            Matrix3x3 Gi = TangentBasis.GetGMatrix(cellObjI.Centre);
            Matrix3x3 Gj = TangentBasis.GetGMatrix(cellObjJ.Centre);
            
            // K[ωa,ωa] += G_i^T S G_i
            var Kii = Gi.Transpose() * S * Gi;
            AddBlock3x3(K, dofI.OmegaX, dofI.OmegaX, Kii);
            
            // K[ωb,ωb] += G_j^T S G_j
            var Kjj = Gj.Transpose() * S * Gj;
            AddBlock3x3(K, dofJ.OmegaX, dofJ.OmegaX, Kjj);
            
            // K[ωa,ωb] -= G_i^T S G_j
            var Kij = Gi.Transpose() * S * Gj;
            AddBlock3x3(K, dofI.OmegaX, dofJ.OmegaX, Kij, -1.0);
            
            // K[ωb,ωa] -= G_j^T S G_i
            var Kji = Gj.Transpose() * S * Gi;
            AddBlock3x3(K, dofJ.OmegaX, dofI.OmegaX, Kji, -1.0);
        }
        
        #endregion
        
        #region Helper Methods
        
        /// <summary>
        /// Computes B_a^T * S * B_b (2x2 result).
        /// B_a = [e1a | e2a], B_b = [e1b | e2b].
        /// </summary>
        private static (double m00, double m01, double m10, double m11) ComputeBTSB(
            Matrix3x3 S, Double3 e1a, Double3 e2a, Double3 e1b, Double3 e2b) {
            // S * B_b columns
            Double3 Sb1 = S * e1b;
            Double3 Sb2 = S * e2b;
            
            // B_a^T * (S * B_b)
            double m00 = Double3.Dot(e1a, Sb1);
            double m01 = Double3.Dot(e1a, Sb2);
            double m10 = Double3.Dot(e2a, Sb1);
            double m11 = Double3.Dot(e2a, Sb2);
            
            return (m00, m01, m10, m11);
        }
        
        /// <summary>
        /// Computes B^T * S (2x3 result).
        /// </summary>
        private static double[,] ComputeBTS(Matrix3x3 S, Double3 e1, Double3 e2) {
            var result = new double[2, 3];
            
            // Row 0: e1^T * S
            result[0, 0] = e1.x * S.m00 + e1.y * S.m10 + e1.z * S.m20;
            result[0, 1] = e1.x * S.m01 + e1.y * S.m11 + e1.z * S.m21;
            result[0, 2] = e1.x * S.m02 + e1.y * S.m12 + e1.z * S.m22;
            
            // Row 1: e2^T * S
            result[1, 0] = e2.x * S.m00 + e2.y * S.m10 + e2.z * S.m20;
            result[1, 1] = e2.x * S.m01 + e2.y * S.m11 + e2.z * S.m21;
            result[1, 2] = e2.x * S.m02 + e2.y * S.m12 + e2.z * S.m22;
            
            return result;
        }
        
        /// <summary>
        /// Multiplies 2x3 by 3x3 to get 2x3.
        /// </summary>
        private static double[,] Multiply2x3By3x3(double[,] A, Matrix3x3 B) {
            var result = new double[2, 3];
            
            for (int i = 0; i < 2; i++) {
                for (int j = 0; j < 3; j++) {
                    result[i, j] = A[i, 0] * B[0, j] + A[i, 1] * B[1, j] + A[i, 2] * B[2, j];
                }
            }
            
            return result;
        }
        
        /// <summary>
        /// Multiplies 3x3 by B (3x2) to get 3x2.
        /// </summary>
        private static double[,] Multiply3x3By3x2(Matrix3x3 A, Double3 e1, Double3 e2) {
            var result = new double[3, 2];
            
            // Column 0: A * e1
            result[0, 0] = A.m00 * e1.x + A.m01 * e1.y + A.m02 * e1.z;
            result[1, 0] = A.m10 * e1.x + A.m11 * e1.y + A.m12 * e1.z;
            result[2, 0] = A.m20 * e1.x + A.m21 * e1.y + A.m22 * e1.z;
            
            // Column 1: A * e2
            result[0, 1] = A.m00 * e2.x + A.m01 * e2.y + A.m02 * e2.z;
            result[1, 1] = A.m10 * e2.x + A.m11 * e2.y + A.m12 * e2.z;
            result[2, 1] = A.m20 * e2.x + A.m21 * e2.y + A.m22 * e2.z;
            
            return result;
        }
        
        private static void AddBlock2x2(SparseMatrix K, int startRow, int startCol, 
            (double m00, double m01, double m10, double m11) block, double scale = 1.0) {
            K.Add(startRow, startCol, block.m00 * scale);
            K.Add(startRow, startCol + 1, block.m01 * scale);
            K.Add(startRow + 1, startCol, block.m10 * scale);
            K.Add(startRow + 1, startCol + 1, block.m11 * scale);
        }
        
        private static void AddBlock3x3(SparseMatrix K, int startRow, int startCol, Matrix3x3 block, double scale = 1.0) {
            for (int i = 0; i < 3; i++) {
                for (int j = 0; j < 3; j++) {
                    K.Add(startRow + i, startCol + j, block[i, j] * scale);
                }
            }
        }
        
        private static void AddBlock2x3(SparseMatrix K, int startRow, int startCol, double[,] block, double scale = 1.0) {
            for (int i = 0; i < 2; i++) {
                for (int j = 0; j < 3; j++) {
                    K.Add(startRow + i, startCol + j, block[i, j] * scale);
                }
            }
        }
        
        private static void AddBlock3x2(SparseMatrix K, int startRow, int startCol, double[,] block, double scale = 1.0) {
            for (int i = 0; i < 3; i++) {
                for (int j = 0; j < 2; j++) {
                    K.Add(startRow + i, startCol + j, block[i, j] * scale);
                }
            }
        }
        
        #endregion
    }
    
    #endregion
}
