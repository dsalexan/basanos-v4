using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.Shared;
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
        public static List<Double3> GetBoundary(Vertex anchor) {
            // Get the 6 triangles surrounding this vertex (or 5 for pentagons)
            // var triangleOffsets = SubdividedIcosahedron.SubdividedIcosahedron.GetNeighbouringTriangles(anchor);

            // Calculate triangle centroids
            // var offsets = triangleOffsets.ConvertAll(anchorOffset => Triangle.GetOffsets(anchorOffset.z).ToList().ConvertAll(offset => anchorOffset.xy + offset));
            // var vertices = offsets.ConvertAll(offsetTriangularOffsets => offsetTriangularOffsets.ConvertAll(offset => anchor.Offset(offset)));
            // var indices = vertices.ConvertAll(offsetVertices => offsetVertices.ConvertAll(vertex => mesh.GetVertexIndex(vertex.Face, vertex.i, vertex.j)));
            // var vectors = indices.ConvertAll(offsetIndices => offsetIndices.ConvertAll(index => (mesh.Vertices[index] * radius).ToVector3()));
            // var centroids = vectors.ConvertAll(offsetVectors => (offsetVectors[0] + offsetVectors[1] + offsetVectors[2]) / 3f);
            
            // Boundary vertices = triangle centroids
            // return triangles.Select(triangle => SubdividedIcosahedron.SubdividedIcosahedron.GetCentroid(triangle, 1d)).ToList();

            var mesh = SubdividedIcosahedronBuilder.GetOrBuild(anchor.Resolution);
            var anchorPosition = mesh.GetVertex(anchor);
            
            var neighbourhood = SubdividedIcosahedron.SubdividedIcosahedron.GetNeighbourhood(anchor);
            var positions = neighbourhood.Select(vertex => mesh.GetVertex(vertex)).ToList();
            var centroids = positions.Select((position, index) => {
                var next = positions[(index + 1) % positions.Count];
                return ((position + next + anchorPosition) / 3d).normalized;
            }).ToList();

            return centroids;
        }
        
        /// <summary>
        /// Get the triangles that form the boundary around a vertex (cell).
        /// Returns 6 triangles for hexagonal cells, 5 for pentagonal cells at icosahedron vertices.
        /// </summary>
        public static List<Triangle> GetTriangleBoundary(Vertex anchor) {
            // Get the triangle offsets around this vertex (handles corner/pentagon cases)
            var triangleOffsets = SubdividedIcosahedron.SubdividedIcosahedron.GetNeighbouringTriangles(anchor);
            
            // Convert offsets to actual Triangle objects
            var triangles = triangleOffsets.ConvertAll(offset => {
                Vertex triangleVertex = anchor.Offset(offset.xy);
                return Triangle.AtVertex(triangleVertex, (byte)offset.z);
            });
            
            return triangles;
        }

        /// <summary>
        /// Get all neighbouring cells for a vertex (i.e. a hexa-cell)
        /// So returns the vertices surrounding the vertex of the cell.
        /// Returns 6 neighbors for hexagons, 5 for pentagons at icosahedron vertices.
        /// </summary>
        public static List<Vertex> GetNeighbourhood(Vertex vertex) {
            // 6 possible neighbor offsets (or 5 for pentagons at icosahedron vertices)
            var offsets = SubdividedIcosahedron.SubdividedIcosahedron.GetNeighbourhoodOffsets(vertex);

            List<Vertex> neighbourhood = new List<Vertex>();
            foreach (var offset in offsets) {
                var neighbour = vertex.Offset(offset);
                neighbourhood.Add(neighbour);
            }

            return neighbourhood;
        }

        /// <summary>
        /// Finds all cells whose center is inside the given polygon.
        /// The polygon is defined by ordered centroid points on the sphere.
        /// </summary>
        /// <param name="dual">The dual mesh.</param>
        /// <param name="centroidPolygon">Ordered list of centroids forming a closed polygon (normalized to unit sphere).</param>
        /// <param name="candidateCellIndices">Cell indices to check.</param>
        /// <returns>List of cell indices that are inside the polygon.</returns>
        public static HashSet<int> GetCellsWithinCentroidPolygon(DualSubdividedIcosahedronResolution dual, List<Double3> centroidPolygon, IEnumerable<int> candidateCellIndices) {
            if (centroidPolygon == null || centroidPolygon.Count < 3) return new HashSet<int>();

            var result = new HashSet<int>();

            // Normalize the polygon points for containment test
            var normalizedPolygon = centroidPolygon.Select(p => p.normalized).ToList();

            foreach (var cellIndex in candidateCellIndices) {
                var cellCenter = dual.Cells[cellIndex].Centre;
                
                if (Double3.IsInsideSphericalPolygon(cellCenter, normalizedPolygon))
                    result.Add(cellIndex);
            }

            return result;
        }

        /// <summary>
        /// Expands a set of cells by adding their neighbors up to a given depth.
        /// Useful for generating candidate cells for polygon containment tests.
        /// </summary>
        /// <param name="dual">The dual mesh containing neighborhood data.</param>
        /// <param name="startCells">Initial set of cell indices.</param>
        /// <param name="depth">Number of neighbor rings to add.</param>
        /// <returns>Expanded set of cell indices including all neighbors up to depth.</returns>
        public static HashSet<int> ExpandCellNeighborhood(DualSubdividedIcosahedronResolution dual, IEnumerable<int> startCells, int depth) {
            var result = new HashSet<int>(startCells);
            var frontier = new HashSet<int>(startCells);

            for (int d = 0; d < depth; d++) {
                var newFrontier = new HashSet<int>();
                foreach (var cellIndex in frontier) {
                    var neighbors = dual.Neighbourhood[cellIndex];
                    foreach (var neighborIndex in neighbors) {
                        if (!result.Contains(neighborIndex)) {
                            result.Add(neighborIndex);
                            newFrontier.Add(neighborIndex);
                        }
                    }
                }
                frontier = newFrontier;
            }

            return result;
        }
    }
}
