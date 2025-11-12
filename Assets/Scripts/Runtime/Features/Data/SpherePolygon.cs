using System.Collections.Generic;
using Basanos.ICS.Runtime.Base;

namespace Basanos.Runtime.Features {
    /// <summary>
    /// Represents a polygon on the surface of a sphere.
    /// Vertices are stored as normalized direction vectors (Double3).
    /// </summary>
    public class SpherePolygon {
        /// <summary>
        /// Outer boundary vertices of the polygon.
        /// Each vertex is a normalized direction vector from sphere center.
        /// </summary>
        public List<Double3> Vertices = new();

        /// <summary>
        /// Creates an empty sphere polygon.
        /// </summary>
        public SpherePolygon() { }

        /// <summary>
        /// Creates a sphere polygon with initial vertices.
        /// </summary>
        /// <param name="vertices">Initial vertices (will be normalized).</param>
        public SpherePolygon(List<Double3> vertices) {
            Vertices = new List<Double3>();
            foreach (var v in vertices) Vertices.Add(v.normalized);
        }

        /// <summary>
        /// Adds a vertex to the polygon.
        /// </summary>
        /// <param name="vertex">Vertex to add (will be normalized).</param>
        public void AddVertex(Double3 vertex) {
            Vertices.Add(vertex.normalized);
        }

        /// <summary>
        /// Gets the number of vertices in the polygon.
        /// </summary>
        public int VertexCount => Vertices.Count;
    }
}

