using System.Collections.Generic;
using Basanos.Topology.DualSubdividedIcosahedron;

namespace Basanos.Runtime.Features.Kinematics.Analysis.TectonicFailure {
    #region NeighbourIndexCache
    
    /// <summary>
    /// Caches reciprocal neighbour indices for efficient O(1) edge key creation.
    /// For each (cell, neighbourIndex) pair, stores the index in Neighbourhood[neighbour]
    /// that points back to cell.
    /// </summary>
    public class NeighbourIndexCache {
        #region Static Cache
        
        private static readonly Dictionary<int, NeighbourIndexCache> _cacheByResolution = new();
        
        /// <summary>
        /// Gets or creates a cache for the given Dual mesh.
        /// </summary>
        public static NeighbourIndexCache GetOrCreate(Dual dual) {
            int resolution = dual.Resolution;
            if (!_cacheByResolution.TryGetValue(resolution, out var cache)) {
                cache = new NeighbourIndexCache(dual);
                _cacheByResolution[resolution] = cache;
            }
            return cache;
        }
        
        /// <summary>
        /// Clears all cached data.
        /// </summary>
        public static void ClearAll() => _cacheByResolution.Clear();
        
        #endregion
        
        #region Fields
        
        private readonly Dual _dual;
        
        /// <summary>
        /// ReciprocalIndex[cell][neighbourIndex] = index in Neighbourhood[neighbour] that points back to cell.
        /// </summary>
        private readonly int[][] _reciprocalIndex;
        
        #endregion
        
        #region Properties
        
        /// <summary>Gets the Dual mesh this cache was built for.</summary>
        public Dual Dual => _dual;
        
        /// <summary>Gets the resolution of this cache.</summary>
        public int Resolution => _dual.Resolution;
        
        #endregion
        
        #region Constructor
        
        /// <summary>
        /// Builds the reciprocal neighbour index cache for the given Dual mesh.
        /// </summary>
        private NeighbourIndexCache(Dual dual) {
            _dual = dual;
            int cellCount = dual.Cells.Length;
            _reciprocalIndex = new int[cellCount][];
            
            // Build cache for all cells
            for (int cell = 0; cell < cellCount; cell++) {
                var neighbours = dual.Neighbourhood[cell];
                _reciprocalIndex[cell] = new int[neighbours.Length];
                
                for (int ni = 0; ni < neighbours.Length; ni++) {
                    int neighbour = neighbours[ni];
                    _reciprocalIndex[cell][ni] = FindNeighbourIndex(dual, neighbour, cell);
                }
            }
        }
        
        /// <summary>
        /// Finds the index in Neighbourhood[searchIn] that points to target.
        /// </summary>
        private static int FindNeighbourIndex(Dual dual, int searchIn, int target) {
            var neighbours = dual.Neighbourhood[searchIn];
            for (int i = 0; i < neighbours.Length; i++)
                if (neighbours[i] == target)
                    return i;
            return -1; // Should never happen in a valid mesh
        }
        
        #endregion
        
        #region Query Methods
        
        /// <summary>
        /// Gets the reciprocal neighbour index.
        /// Given (cell, neighbourIndex), returns the index in Neighbourhood[neighbour] that points back to cell.
        /// </summary>
        public int GetReciprocalIndex(int cell, int neighbourIndex) => _reciprocalIndex[cell][neighbourIndex];
        
        /// <summary>
        /// Gets the neighbour cell for the given (cell, neighbourIndex) pair.
        /// </summary>
        public int GetNeighbour(int cell, int neighbourIndex) => _dual.Neighbourhood[cell][neighbourIndex];
        
        /// <summary>
        /// Creates a canonical edge key from a directed edge reference.
        /// Returns true if the key was created successfully.
        /// </summary>
        /// <param name="cell">The source cell.</param>
        /// <param name="neighbourIndex">Index into Dual.Neighbourhood[cell].</param>
        /// <param name="key">The canonical edge key (ACell less than BCell).</param>
        /// <returns>True if key was created successfully.</returns>
        public bool TryMakeCanonicalEdgeKey(int cell, int neighbourIndex, out CanonicalEdgeKey key) {
            int neighbour = _dual.Neighbourhood[cell][neighbourIndex];
            int reciprocal = _reciprocalIndex[cell][neighbourIndex];
            
            if (reciprocal < 0) {
                key = default;
                return false;
            }
            
            if (cell < neighbour) {
                // cell is A (canonical side)
                key = new CanonicalEdgeKey(cell, neighbourIndex, neighbour, reciprocal);
            } else {
                // neighbour is A (flip)
                key = new CanonicalEdgeKey(neighbour, reciprocal, cell, neighbourIndex);
            }
            
            return true;
        }
        
        /// <summary>
        /// Checks if the given cell is the canonical A-side for the edge to its neighbour at neighbourIndex.
        /// </summary>
        public bool IsCanonicalSide(int cell, int neighbourIndex) {
            int neighbour = _dual.Neighbourhood[cell][neighbourIndex];
            return cell < neighbour;
        }
        
        /// <summary>
        /// Gets the EdgeRef for the reciprocal direction of an edge.
        /// </summary>
        public EdgeRef GetReciprocalEdgeRef(int cell, int neighbourIndex) {
            int neighbour = _dual.Neighbourhood[cell][neighbourIndex];
            int reciprocal = _reciprocalIndex[cell][neighbourIndex];
            return new EdgeRef(neighbour, reciprocal);
        }
        
        #endregion
    }
    
    #endregion
}

