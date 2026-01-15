using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
namespace Basanos.Topology.Runtime.DualSubdividedIcosahedron {
    public class Dual {
        #region Properties
        
        public Primal Primal { get; }
        
        public int Resolution => Primal.Resolution;
        public int Frequency => Primal.Frequency;
        
        /// <summary>
        /// Array of cells indexed by primal vertex index.
        /// Each primal vertex corresponds to exactly one dual cell.
        /// </summary>
        public readonly Cell[] Cells;

        public readonly int[][] Neighbourhood;
        public readonly int[][] ReciprocalNeighbourhood;
        
        #endregion

        #region Constructor
        
        public Dual(Primal primal) {
            Primal = primal;
            Cells = new Cell[primal.Vertices.Length];
            Neighbourhood = new int[primal.Vertices.Length][];
            ReciprocalNeighbourhood = new int[primal.Vertices.Length][];
        }
        
        #endregion

        #region ????

        public static int NumberOfCells(int resolution) => Primal.NumberOfVertices(resolution);
        public static int NumberOfVertices(int resolution) => Primal.NumberOfTriangles(resolution);
        public static int NumberOfEdges(int resolution) => Primal.NumberOfEdges(resolution);
        
        /// <summary>
        /// Approximate average edge length for dual cells on a unit sphere.
        /// Multiply by planet radius to get actual length.
        /// </summary>
        public static double ApproximateEdgeLength(int resolution) {
            // Surface area of sphere = 4πR², divided by cell count gives avg cell area
            // For hex cells, edge ~ sqrt(area * 2 / (3 * sqrt(3))) ≈ sqrt(area) * 0.62
            
            // double sphereAreaKm2 = 4.0 * System.Math.PI * 1d * 1d;
            // double avgCellAreaKm2 = sphereAreaKm2 / NumberOfCells(resolution);
            // return System.Math.Sqrt(avgCellAreaKm2) * 0.62;
            
            // just multiply by the radius for the final length
            return Math.Sqrt((4 * Math.PI) / NumberOfCells(resolution)) * 0.62; 
        }
        
        /// <summary>
        /// Approximate average cell area for dual cells on a unit sphere.
        /// Multiply by planet radius squared to get actual area.
        /// </summary>
        public static double ApproximateCellArea(int resolution) => 4.0 * Math.PI / NumberOfCells(resolution);

        #endregion

        #region Cell
        
        /// <summary>
        /// Gets the cell corresponding to the specified primal vertex index.
        /// </summary>
        public Cell GetCell(int vertexIndex) => Cells[vertexIndex];

        /// <summary>
        /// Gets the cell at the specified face coordinates by looking up the vertex index first.
        /// </summary>
        public Cell GetCellByCoordinates(int face, int i, int j) {
            int vertexIndex = Primal.GetVertexIndex(face, i, j);
            if (vertexIndex == -1) return null;
            return Cells[vertexIndex];
        }
        
        public Cell GetCellByVertex(Vertex vertex) => GetCellByCoordinates(vertex.Face, vertex.i, vertex.j);

        public Cell GetClosestCell(Double3 position) {
            // Efficient lookup using face picking + barycentric coordinates
            // Same approach as InteractionManager.LatLonToVertex
            var direction = position.normalized;
            
            var face = Basanos.Topology.Icosahedron.Icosahedron.PickFace(direction);
            var barycentric = face.ToBarycentric(direction);
            
            double uf = barycentric.x * Frequency;
            double vf = barycentric.y * Frequency;
            
            int i = (int)Math.Round(uf);
            int j = (int)Math.Round(vf);
            
            return Cells[Primal.GetVertexIndex(face.ID, i, j)];
        }
        
        #endregion
        
        #region Boundary
        
        /// <summary>
        /// Get boundary vertices for a cell (identified as a vertex in primal mesh) in an identity sphere (radius 1d)
        /// Basically returns the faces touching the corresponding vertex (since the faces centroids are the boundary vertices)
        /// </summary>
        public List<Double3> GetBoundary(Vertex anchor) {
            var anchorPosition = Primal.GetVertex(anchor);
            
            var neighbourhoodOffsets = Primal.GetNeighbourhoodOffsets(anchor);
            var neighbourhood = neighbourhoodOffsets.ConvertAll(offset => anchor.Offset(offset));
            var positions = neighbourhood.Select(vertex => Primal.GetVertex(vertex)).ToList();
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
        public List<Triangle> GetTriangleBoundary(Vertex anchor) {
            // Get the triangle offsets around this vertex (handles corner/pentagon cases)
            var triangleOffsets = Primal.GetNeighbouringTriangles(anchor);
            
            // Convert offsets to actual Triangle objects
            var triangles = triangleOffsets.ConvertAll(offset => {
                Vertex triangleVertex = anchor.Offset(offset.xy);
                return Triangle.AtVertex(triangleVertex, (byte)offset.z);
            });
            
            return triangles;
        }
        
        #endregion

        #region Neighbourhood
        
        /// <summary>
        /// Get all neighbouring cells for a vertex (i.e. a hexa-cell)
        /// So returns the vertices surrounding the vertex of the cell.
        /// Returns 6 neighbors for hexagons, 5 for pentagons at icosahedron vertices.
        /// </summary>
        public List<Vertex> GetNeighbourhood(Vertex vertex) {
            // 6 possible neighbor offsets (or 5 for pentagons at icosahedron vertices)
            var offsets = Primal.GetNeighbourhoodOffsets(vertex);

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
        /// <param name="centroidPolygon">Ordered list of centroids forming a closed polygon (normalized to unit sphere).</param>
        /// <param name="candidateCellIndices">Cell indices to check.</param>
        /// <returns>List of cell indices that are inside the polygon.</returns>
        public HashSet<int> GetCellsWithinPolygon(List<Double3> centroidPolygon, IEnumerable<int> candidateCellIndices) {
            if (centroidPolygon == null || centroidPolygon.Count < 3) return new HashSet<int>();

            var result = new HashSet<int>();

            // Normalize the polygon points for containment test
            var normalizedPolygon = centroidPolygon.Select(p => p.normalized).ToList();

            foreach (var cellIndex in candidateCellIndices) {
                var cellCenter = Cells[cellIndex].Centre;
                
                if (Double3.IsInsideSphericalPolygon(cellCenter, normalizedPolygon))
                    result.Add(cellIndex);
            }

            return result;
        }
        
        #endregion
    }
}
