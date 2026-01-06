using System.Collections.Generic;

namespace Basanos.Utilities.Mathematics.DataStructures {
    /// <summary>
    /// Union-Find (Disjoint Set Union) data structure with path compression and union by rank.
    /// Efficiently tracks connected components and supports near O(1) find/union operations.
    /// Generic version using dictionaries - use IntUnionFind for integer-indexed data.
    /// </summary>
    public class UnionFind<T> {
        private readonly Dictionary<T, T> _parent = new();
        private readonly Dictionary<T, int> _rank = new();
        
        /// <summary>
        /// Adds an element to the structure as its own parent (singleton set).
        /// </summary>
        public void MakeSet(T x) {
            if (!_parent.ContainsKey(x)) {
                _parent[x] = x;
                _rank[x] = 0;
            }
        }
        
        /// <summary>
        /// Finds the representative (root) of the set containing x, with path compression.
        /// </summary>
        public T Find(T x) {
            if (!_parent.TryGetValue(x, out T p)) {
                MakeSet(x);
                return x;
            }
            
            if (!EqualityComparer<T>.Default.Equals(p, x)) {
                _parent[x] = Find(p);
            }
            return _parent[x];
        }
        
        /// <summary>
        /// Unites the sets containing x and y using union by rank.
        /// </summary>
        public void Union(T x, T y) {
            T rootX = Find(x);
            T rootY = Find(y);
            
            if (EqualityComparer<T>.Default.Equals(rootX, rootY)) return;
            
            if (_rank[rootX] < _rank[rootY]) {
                _parent[rootX] = rootY;
            } else if (_rank[rootX] > _rank[rootY]) {
                _parent[rootY] = rootX;
            } else {
                _parent[rootY] = rootX;
                _rank[rootX]++;
            }
        }
        
        /// <summary>
        /// Checks if x and y are in the same set.
        /// </summary>
        public bool Connected(T x, T y) {
            return EqualityComparer<T>.Default.Equals(Find(x), Find(y));
        }
        
        /// <summary>
        /// Returns all elements grouped by their root.
        /// </summary>
        public Dictionary<T, List<T>> GetAllSets() {
            var sets = new Dictionary<T, List<T>>();
            foreach (var kvp in _parent) {
                T root = Find(kvp.Key);
                if (!sets.TryGetValue(root, out var list)) {
                    list = new List<T>();
                    sets[root] = list;
                }
                list.Add(kvp.Key);
            }
            return sets;
        }
    }
    
    /// <summary>
    /// High-performance Union-Find for contiguous integer indices [0, n).
    /// Uses arrays instead of dictionaries for O(1) access with minimal overhead.
    /// Implements path compression and union by rank for near-constant amortized operations.
    /// </summary>
    public class IntUnionFind {
        private readonly int[] _parent;
        private readonly int[] _rank;
        
        /// <summary>
        /// Creates a Union-Find structure for n elements (indices 0 to n-1).
        /// All elements start as their own singleton set.
        /// </summary>
        public IntUnionFind(int n) {
            _parent = new int[n];
            _rank = new int[n];
            for (int i = 0; i < n; i++)
                _parent[i] = i; // Each element is its own parent initially
        }
        
        /// <summary>
        /// Finds the representative (root) of the set containing x, with path compression.
        /// </summary>
        public int Find(int x) {
            if (_parent[x] != x)
                _parent[x] = Find(_parent[x]); // Path compression
            return _parent[x];
        }
        
        /// <summary>
        /// Unites the sets containing x and y using union by rank.
        /// </summary>
        public void Union(int x, int y) {
            int rootX = Find(x);
            int rootY = Find(y);
            
            if (rootX == rootY) return;
            
            if (_rank[rootX] < _rank[rootY]) {
                _parent[rootX] = rootY;
            } else if (_rank[rootX] > _rank[rootY]) {
                _parent[rootY] = rootX;
            } else {
                _parent[rootY] = rootX;
                _rank[rootX]++;
            }
        }
        
        /// <summary>
        /// Checks if x and y are in the same set.
        /// </summary>
        public bool Connected(int x, int y) => Find(x) == Find(y);
        
        /// <summary>
        /// Returns all elements grouped by their root as a list of HashSets.
        /// More efficient than dictionary approach when you need HashSet membership testing.
        /// </summary>
        public List<HashSet<int>> GetAllSets() {
            int n = _parent.Length;
            var rootToIndex = new Dictionary<int, int>();
            var sets = new List<HashSet<int>>();
            
            for (int i = 0; i < n; i++) {
                int root = Find(i);
                if (!rootToIndex.TryGetValue(root, out int idx)) {
                    idx = sets.Count;
                    rootToIndex[root] = idx;
                    sets.Add(new HashSet<int>());
                }
                sets[idx].Add(i);
            }
            
            return sets;
        }
        
        /// <summary>
        /// Returns all elements grouped by their root, filtered to only include elements
        /// where the provided predicate is true. Useful for finding components of a specific type.
        /// </summary>
        public List<HashSet<int>> GetFilteredSets(bool[] include) {
            int n = _parent.Length;
            var rootToIndex = new Dictionary<int, int>();
            var sets = new List<HashSet<int>>();
            
            for (int i = 0; i < n; i++) {
                if (!include[i]) continue;
                
                int root = Find(i);
                if (!rootToIndex.TryGetValue(root, out int idx)) {
                    idx = sets.Count;
                    rootToIndex[root] = idx;
                    sets.Add(new HashSet<int>());
                }
                sets[idx].Add(i);
            }
            
            return sets;
        }
    }
}
