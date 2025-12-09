using System;
namespace Basanos.Topology.Icosahedron {
    public struct Edge : IEquatable<Edge> {
        public int a, b; // icosahedron vertex IDs
        public Edge(int u, int v) { a = Math.Min(u, v); b = Math.Max(u, v); }
        public bool Equals(Edge other) => a == other.a && b == other.b;
        public override bool Equals(object obj) => obj is Edge ek && Equals(ek);
        public override int GetHashCode() => (a * 73856093) ^ (b * 19349663);
    }
}
