using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Builds a 2D Mollweide projection mesh from dual subdivided icosahedron.
    /// The Mollweide projection is an equal-area pseudocylindrical map projection.
    /// </summary>
    public static class MollweideProjectionMeshBuilder {
        /// <summary>
        /// Builds a 2D Mollweide projection mesh with the specified scale and resolution.
        /// Returns mesh and cell index array for use with structured buffer in shader.
        /// </summary>
        /// <param name="scale">Scale factor for the projection. The projection will span approximately [-2*scale, 2*scale] in x and [-scale, scale] in y.</param>
        /// <param name="resolution">Resolution level (0-15). Higher values produce more detailed geometry.</param>
        /// <param name="centralMeridianOffset">Central meridian offset in degrees. Positive values rotate eastward.</param>
        /// <param name="cellIndices">Output array mapping vertex index to cell index.</param>
        /// <returns>A new Mesh instance representing the Mollweide projection as a flat 2D map.</returns>
        public static Mesh BuildMollweideProjectionMesh(float scale, int resolution, float centralMeridianOffset, out int[] cellIndices) {
            var dualMesh = Builder.GetOrBuild(resolution);

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var normals = new List<Vector3>();
            var cellIndexList = new List<int>();

            // Iterate through all cells and create polygon faces
            for (int cellIndex = 0; cellIndex < dualMesh.Cells.Length; cellIndex++) {
                var cell = dualMesh.Cells[cellIndex];
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;

                // if (cellIndex != 71) continue;

                // Use ProjectPolygon which handles both simple and split polygons
                var projectedPolygons = Mollweide.ProjectPolygon(cell.Centre, cell.Boundary, centralMeridianOffset);

                // Process each projected polygon (1 for simple cells, 2 for antimeridian-crossing cells)
                foreach (var projectedBoundary in projectedPolygons) {
                    if (projectedBoundary.Count < 3) continue;
                    
                    // Calculate centroid as center point for this polygon
                    Vector2 projectedCenter = CalculateCentroid(projectedBoundary);
                    
                    // Sort boundary and create mesh geometry
                    var sortedBoundary = SortBoundaryVertices2D(projectedCenter, projectedBoundary);
                    CreatePolygon(projectedCenter, sortedBoundary, cellIndex, scale, 
                                  ref vertices, ref triangles, ref normals, ref cellIndexList);
                }
            }

            // Create Unity mesh
            var mesh = new Mesh();
            mesh.name = $"MollweideProjection_R{resolution}";

            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();

            cellIndices = cellIndexList.ToArray();
            return mesh;
        }

        /// <summary>
        /// Calculates the centroid of a 2D polygon.
        /// </summary>
        static Vector2 CalculateCentroid(List<Vector2> boundary) {
            Vector2 sum = Vector2.zero;
            foreach (var point in boundary) sum += point;
            return sum / boundary.Count;
        }

        /// <summary>
        /// Creates a single polygon with center vertex and triangulated boundary.
        /// </summary>
        static void CreatePolygon(Vector2 center, List<Vector2> boundary, int cellIndex, float scale, ref List<Vector3> vertices, ref List<int> triangles, ref List<Vector3> normals, ref List<int> cellIndices) {
            if (boundary.Count < 3) return;
            
            // Add center vertex
            int centerIndex = vertices.Count;
            vertices.Add(new Vector3(center.x * scale, center.y * scale, 0));
            normals.Add(Vector3.back);
            cellIndices.Add(cellIndex);
            
            // Add boundary vertices
            int boundaryStart = vertices.Count;
            foreach (var point in boundary) {
                vertices.Add(new Vector3(point.x * scale, point.y * scale, 0));
                normals.Add(Vector3.back);
                cellIndices.Add(cellIndex);
            }
            
            // Create triangles using fan triangulation with CCW winding
            int boundaryCount = boundary.Count;
            for (int i = 0; i < boundaryCount; i++) {
                int current = boundaryStart + i;
                int next = boundaryStart + ((i + 1) % boundaryCount);
                
                // Triangle: center -> next -> current (CCW when viewed from -Z)
                triangles.Add(centerIndex);
                triangles.Add(next);
                triangles.Add(current);
            }
        }

        /// <summary>
        /// Sorts 2D boundary vertices in counter-clockwise order around the center point.
        /// </summary>
        static List<Vector2> SortBoundaryVertices2D(Vector2 center, List<Vector2> boundary) {
            if (boundary.Count < 3) return boundary;

            // Compute angle for each boundary point relative to center
            var anglesAndPoints = boundary.Select(point => {
                Vector2 offset = point - center;
                double angle = Math.Atan2(offset.y, offset.x);
                return (angle, point);
            }).ToList();

            // Sort by angle
            anglesAndPoints.Sort((a, b) => a.angle.CompareTo(b.angle));

            return anglesAndPoints.Select(ap => ap.point).ToList();
        }
    }
}

