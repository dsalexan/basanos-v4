using System;
using System.Collections.Generic;
using Basanos.Topology.DualSubdividedIcosahedron;

namespace Basanos.Runtime.Planet.Kinematics.StressAnalysis {
    #region DOFMapper
    
    /// <summary>
    /// Maps cells and cratons to degrees of freedom (DOF) indices for the stress analysis system.
    /// Deformable cells get 2 DOFs (tangent plane displacements q0, q1).
    /// Craton blocks get 3 DOFs (rigid rotation vector omega).
    /// </summary>
    public class DOFMapper {
        #region Nested Types
        
        /// <summary>
        /// DOF indices for a deformable cell (2 DOFs in tangent plane).
        /// </summary>
        public struct DeformableDOF {
            public int Q0; // First tangent direction
            public int Q1; // Second tangent direction
            
            public DeformableDOF(int q0, int q1) {
                Q0 = q0;
                Q1 = q1;
            }
        }
        
        /// <summary>
        /// DOF indices for a craton block (3 DOFs for rigid rotation).
        /// </summary>
        public struct CratonDOF {
            public int OmegaX;
            public int OmegaY;
            public int OmegaZ;
            
            public CratonDOF(int wx, int wy, int wz) {
                OmegaX = wx;
                OmegaY = wy;
                OmegaZ = wz;
            }
        }
        
        #endregion
        
        #region Fields
        
        // Cell index -> DOF indices for deformable cells
        private readonly Dictionary<int, DeformableDOF> _deformableDOFs = new();
        
        // Craton feature ID -> DOF indices
        private readonly Dictionary<string, CratonDOF> _cratonDOFs = new();
        
        // Cell index -> craton feature ID (for cells inside cratons)
        private readonly Dictionary<int, string> _cellToCraton = new();
        
        // All cells in this analysis
        private readonly HashSet<int> _allCells = new();
        
        // Total number of DOFs
        private int _totalDOFs;
        
        // Pinned DOFs for gauge fixing
        private int _pinnedDeformableCell = -1;
        private string _pinnedCraton = null;
        
        #endregion
        
        #region Properties
        
        /// <summary>Total number of DOFs in the system.</summary>
        public int TotalDOFs => _totalDOFs;
        
        /// <summary>Number of deformable cells.</summary>
        public int DeformableCellCount => _deformableDOFs.Count;
        
        /// <summary>Number of craton blocks.</summary>
        public int CratonCount => _cratonDOFs.Count;
        
        /// <summary>All cell indices included in this analysis.</summary>
        public IReadOnlyCollection<int> AllCells => _allCells;
        
        /// <summary>Deformable cell indices.</summary>
        public IReadOnlyDictionary<int, DeformableDOF> DeformableCells => _deformableDOFs;
        
        /// <summary>Craton DOFs by feature ID.</summary>
        public IReadOnlyDictionary<string, CratonDOF> Cratons => _cratonDOFs;
        
        /// <summary>Mapping from cell to craton ID.</summary>
        public IReadOnlyDictionary<int, string> CellToCraton => _cellToCraton;
        
        #endregion
        
        #region Building
        
        /// <summary>
        /// Builds the DOF map from a feature and its nested cratons.
        /// </summary>
        /// <param name="featureCells">All cell indices in the main feature.</param>
        /// <param name="nestedCratons">Dictionary of craton ID -> set of cell indices in that craton.</param>
        public void Build(HashSet<int> featureCells, Dictionary<string, HashSet<int>> nestedCratons) {
            _deformableDOFs.Clear();
            _cratonDOFs.Clear();
            _cellToCraton.Clear();
            _allCells.Clear();
            _totalDOFs = 0;
            
            // First, mark all craton cells
            if (nestedCratons != null) {
                foreach (var kvp in nestedCratons) {
                    string cratonId = kvp.Key;
                    HashSet<int> cratonCells = kvp.Value;
                    
                    foreach (int cellIndex in cratonCells) {
                        if (featureCells.Contains(cellIndex)) {
                            _cellToCraton[cellIndex] = cratonId;
                            _allCells.Add(cellIndex);
                        }
                    }
                }
            }
            
            // Assign DOFs to deformable cells (not in any craton)
            foreach (int cellIndex in featureCells) {
                _allCells.Add(cellIndex);
                
                if (!_cellToCraton.ContainsKey(cellIndex)) {
                    _deformableDOFs[cellIndex] = new DeformableDOF(_totalDOFs, _totalDOFs + 1);
                    _totalDOFs += 2;
                }
            }
            
            // Assign DOFs to craton blocks
            if (nestedCratons != null) {
                foreach (var cratonId in nestedCratons.Keys) {
                    // Only add craton if it has cells in the feature
                    bool hasCells = false;
                    foreach (int cellIndex in nestedCratons[cratonId]) {
                        if (featureCells.Contains(cellIndex)) {
                            hasCells = true;
                            break;
                        }
                    }
                    
                    if (hasCells) {
                        _cratonDOFs[cratonId] = new CratonDOF(_totalDOFs, _totalDOFs + 1, _totalDOFs + 2);
                        _totalDOFs += 3;
                    }
                }
            }
        }
        
        /// <summary>
        /// Simple build with no nested cratons (all cells are deformable).
        /// </summary>
        public void Build(HashSet<int> featureCells) {
            Build(featureCells, null);
        }
        
        #endregion
        
        #region Queries
        
        /// <summary>
        /// Checks if a cell is deformable (not in a craton).
        /// </summary>
        public bool IsDeformable(int cellIndex) {
            return _deformableDOFs.ContainsKey(cellIndex);
        }
        
        /// <summary>
        /// Checks if a cell is part of a craton.
        /// </summary>
        public bool IsInCraton(int cellIndex) {
            return _cellToCraton.ContainsKey(cellIndex);
        }
        
        /// <summary>
        /// Gets the craton ID for a cell, or null if not in a craton.
        /// </summary>
        public string GetCratonId(int cellIndex) {
            return _cellToCraton.TryGetValue(cellIndex, out var id) ? id : null;
        }
        
        /// <summary>
        /// Gets the DOF indices for a deformable cell.
        /// </summary>
        public DeformableDOF GetDeformableDOF(int cellIndex) {
            if (!_deformableDOFs.TryGetValue(cellIndex, out var dof))
                throw new ArgumentException($"Cell {cellIndex} is not a deformable cell");
            return dof;
        }
        
        /// <summary>
        /// Gets the DOF indices for a craton block.
        /// </summary>
        public CratonDOF GetCratonDOF(string cratonId) {
            if (!_cratonDOFs.TryGetValue(cratonId, out var dof))
                throw new ArgumentException($"Craton {cratonId} not found");
            return dof;
        }
        
        /// <summary>
        /// Gets the craton DOF indices for a cell inside a craton.
        /// </summary>
        public CratonDOF GetCratonDOFForCell(int cellIndex) {
            if (!_cellToCraton.TryGetValue(cellIndex, out var cratonId))
                throw new ArgumentException($"Cell {cellIndex} is not in a craton");
            return GetCratonDOF(cratonId);
        }
        
        #endregion
        
        #region Gauge Fixing
        
        /// <summary>
        /// Sets up gauge fixing (pinning DOFs to prevent rigid body motion).
        /// Pins one deformable cell's q values to 0 and one craton omega component.
        /// Returns the list of DOF indices that should be pinned.
        /// </summary>
        public List<int> SetupGaugeFixing() {
            var pinnedDOFs = new List<int>();
            
            // Pin first deformable cell (if any)
            foreach (var kvp in _deformableDOFs) {
                _pinnedDeformableCell = kvp.Key;
                pinnedDOFs.Add(kvp.Value.Q0);
                pinnedDOFs.Add(kvp.Value.Q1);
                break;
            }
            
            // Pin first craton's omega_z (if any)
            foreach (var kvp in _cratonDOFs) {
                _pinnedCraton = kvp.Key;
                pinnedDOFs.Add(kvp.Value.OmegaZ);
                break;
            }
            
            return pinnedDOFs;
        }
        
        /// <summary>
        /// Checks if a DOF should be pinned.
        /// </summary>
        public bool IsPinned(int dofIndex) {
            if (_pinnedDeformableCell >= 0) {
                var dof = _deformableDOFs[_pinnedDeformableCell];
                if (dofIndex == dof.Q0 || dofIndex == dof.Q1) return true;
            }
            
            if (_pinnedCraton != null) {
                var dof = _cratonDOFs[_pinnedCraton];
                if (dofIndex == dof.OmegaZ) return true;
            }
            
            return false;
        }
        
        #endregion
    }
    
    #endregion
}
