using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;

namespace Basanos.ICS.Runtime.DualSubdividedIcosahedron {
    public class DualSubdividedIcosahedron {
        /// <summary>
        /// Ensure that the specified resolution is built
        /// </summary>
        public static void EnsureResolution(int resolution) {
            DualSubdividedIcosahedronBuilder.GetOrBuild(resolution);
        }
        
        // ===============================================================================================
        // CELLS
        // ===============================================================================================
        
        /// <summary>
        /// Get boundary vertices for a cell (identified as a vertex in primal mesh) in an identity sphere (radius 1d)
        /// Basically returns the faces touching the corresponding vertex (since the faces centroids are the boundary vertices)
        /// </summary>
        public static List<Double3> GetBoundary(Vertex vertex) {
            // Get the 6 triangles surrounding this vertex (or 5 for pentagons)
            var triangles = SubdividedIcosahedron.SubdividedIcosahedron.GetSurroundingTriangles(vertex);

            // Boundary vertices = triangle centroids
            return triangles.Select(triangle => SubdividedIcosahedron.SubdividedIcosahedron.GetCentroid(triangle, 1d)).ToList();
        }

        /// <summary>
        /// Get all neighbouring cells for a vertex (i.e. a hexa-cell)
        /// So returns the vertices surrounding the vertex of the cell
        /// </summary>
        public static List<Vertex> GetNeighbourhood(Vertex vertex) {
            // 6 possible neighbor offsets (or 5 for pentagons at icosahedron vertices)
            var offsets = new int2[] {
                new int2(1, 0), 
                new int2(0, 1), 
                new int2(-1, 1), 
                new int2(-1, 0), 
                new int2(0, -1), 
                new int2(1, -1)
            };

            List<Vertex> neighbourhood = new List<Vertex>();
            foreach (var offset in offsets) {
                var neighbour = vertex.Offset(offset);
                neighbourhood.Add(neighbour);
            }

            return neighbourhood;
        }
    }
}
