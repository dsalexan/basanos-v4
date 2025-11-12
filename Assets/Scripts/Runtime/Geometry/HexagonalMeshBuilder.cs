using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Projection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Basanos.Runtime {
    /// <summary>
    /// Builds hexagonal mesh from dual subdivided icosahedron using ICS.
    /// </summary>
    public static class HexagonalMeshBuilder {
        /// <summary>
        /// Builds a hexagonal mesh with the specified radius and resolution.
        /// </summary>
        /// <param name="radius">Radius of the sphere in Unity units.</param>
        /// <param name="resolution">Resolution level (0-15). Higher values produce more detailed geometry.</param>
        /// <returns>A new Mesh instance representing the hexagonal sphere.</returns>
        public static Mesh BuildHexagonalMesh(float radius, int resolution) {
            var dualMesh = DualSubdividedIcosahedronBuilder.GetOrBuild(resolution);

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();

            // Iterate through all cells and create polygon faces
            for (int cellIndex = 0; cellIndex < dualMesh.Cells.Length; cellIndex++) {
                var cell = dualMesh.Cells[cellIndex];
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;

                // Generate unique color per cell based on cell index
                Color cellColor = GenerateCellColor(cellIndex);
                
                // Project center and boundary to Mollweide coordinates
                // Vector2 projectedCenter = MollweideProjection.Project(cell.Centre);
                // var projectedBoundary = cell.Boundary.Select(MollweideProjection.Project).ToList();

                // Check if cell crosses the antimeridian (±180° longitude)
                // if (MollweideProjectionMeshBuilder.CrossesAntimeridian(projectedBoundary, out var crossingData)) {
                //     // Split cell into multiple polygons to handle wrapping
                //     // CreateSplitCellPolygons(cell, projectedCenter, projectedBoundary, crossingData, cellColor, scale, ref vertices, ref triangles, ref normals, ref colors);
                //     // cellIndex++;
                //     // continue;
                //     cellColor = Color.red;
                // }

                // Sort boundary vertices in consistent angular order around the cell center
                var sortedBoundary = SortBoundaryVertices(cell.Centre, cell.Boundary);

                // Add center vertex
                int centerIndex = vertices.Count;
                vertices.Add((cell.Centre * radius).ToVector3());
                normals.Add(cell.Centre.ToVector3());
                colors.Add(cellColor);

                // Add boundary vertices
                int boundaryStart = vertices.Count;
                foreach (var boundaryPoint in sortedBoundary) {
                    vertices.Add((boundaryPoint * radius).ToVector3());
                    // normals.Add(boundaryPoint.ToVector3());
                    normals.Add(cell.Centre.ToVector3());
                    colors.Add(cellColor);
                }

                // Create triangles using fan triangulation with CCW winding
                int boundaryCount = sortedBoundary.Count;
                for (int i = 0; i < boundaryCount; i++) {
                    int current = boundaryStart + i;
                    int next = boundaryStart + ((i + 1) % boundaryCount);

                    // Triangle: center -> current -> next (CCW when viewed from outside)
                    triangles.Add(centerIndex);
                    triangles.Add(current);
                    triangles.Add(next);
                }
            }

            // Create Unity mesh
            var mesh = new Mesh();
            mesh.name = $"HexagonalMesh_R{resolution}";

            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();

            return mesh;
        }

        /// <summary>
        /// Generates a unique color for each cell based on its index.
        /// Uses HSV color space for visually distinct colors.
        /// </summary>
        static Color GenerateCellColor(int cellIndex) {
            // Use golden ratio for good color distribution
            float hue = (cellIndex * 0.618033988749895f) % 1.0f;
            return Color.HSVToRGB(hue, 0.7f, 0.9f);
        }

        /// <summary>
        /// Sorts boundary vertices in counter-clockwise order around the cell center.
        /// </summary>
        static List<Double3> SortBoundaryVertices(Double3 center, List<Double3> boundary) {
            if (boundary.Count < 3) return boundary;

            // Create local coordinate system at cell center
            Double3 normal = center.normalized;
            
            // Pick an arbitrary tangent vector perpendicular to normal
            Double3 tangent = Math.Abs(normal.y) < 0.9 
                ? Double3.Cross(new Double3(0, 1, 0), normal).normalized
                : Double3.Cross(new Double3(1, 0, 0), normal).normalized;
            
            Double3 bitangent = Double3.Cross(normal, tangent);

            // Compute angle for each boundary point
            var anglesAndPoints = boundary.Select(point => {
                Double3 offset = point - center;
                double x = Double3.Dot(offset, tangent);
                double y = Double3.Dot(offset, bitangent);
                double angle = Math.Atan2(y, x);
                return (angle, point);
            }).ToList();

            // Sort by angle
            anglesAndPoints.Sort((a, b) => a.angle.CompareTo(b.angle));

            return anglesAndPoints.Select(ap => ap.point).ToList();
        }
    }
}

