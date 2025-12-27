using System.Collections.Generic;

namespace Basanos.Utilities.Mathematics.DataStructures {
    /// <summary>
    /// Union-Find (Disjoint Set Union) data structure with path compression and union by rank.
    /// Efficiently tracks connected components and supports near O(1) find/union operations.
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
}
