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
    /// Builds a 2D Mollweide projection mesh from dual subdivided icosahedron using ICS.
    /// The Mollweide projection is an equal-area pseudocylindrical map projection.
    /// </summary>
    public static class MollweideProjectionMeshBuilder {
        /// <summary>
        /// Builds a 2D Mollweide projection mesh with the specified scale and resolution.
        /// </summary>
        /// <param name="scale">Scale factor for the projection. The projection will span approximately [-2*scale, 2*scale] in x and [-scale, scale] in y.</param>
        /// <param name="resolution">Resolution level (0-15). Higher values produce more detailed geometry.</param>
        /// <returns>A new Mesh instance representing the Mollweide projection as a flat 2D map.</returns>
        public static Mesh BuildMollweideProjectionMesh(float scale, int resolution) {
            var dualMesh = DualSubdividedIcosahedronBuilder.GetOrBuild(resolution);

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();

            // Iterate through all cells and create polygon faces
            int cellIndex = 0;
            foreach (var kvp in dualMesh.Cells) {
                var cell = kvp.Value;
                if (cell.Boundary == null || cell.Boundary.Count < 3) continue;

                if (!(kvp.Key.face == 7 && kvp.Key.i == 0 && kvp.Key.j == 0)) continue;

                // Generate unique color per cell based on cell index
                Color cellColor = GenerateCellColor(cellIndex);

                // Project center and boundary to Mollweide coordinates
                Vector2 projectedCenter = MollweideProjection.Project(cell.Centre);
                var projectedBoundary = cell.Boundary.Select(MollweideProjection.Project).ToList();

                // Check if cell crosses the antimeridian (±180° longitude)
                // if (CrossesAntimeridian(projectedBoundary, out var crossingData)) {
                //     // Split cell into multiple polygons to handle wrapping
                //     cellColor = Color.red;
                //     CreateSplitCellPolygons(cell, projectedCenter, projectedBoundary, crossingData, cellColor, scale, ref vertices, ref triangles, ref normals, ref colors);
                //     cellIndex++;
                //     continue;
                //     
                // }

                // Sort boundary vertices in consistent angular order around the cell center
                var sortedBoundary = SortBoundaryVertices2D(projectedCenter, projectedBoundary);

                // Add center vertex
                int centerIndex = vertices.Count;
                vertices.Add(new Vector3(projectedCenter.x * scale, projectedCenter.y * scale, 0));
                normals.Add(Vector3.forward);
                colors.Add(cellColor);

                // Add boundary vertices
                int boundaryStart = vertices.Count;
                foreach (var boundaryPoint in sortedBoundary) {
                    vertices.Add(new Vector3(boundaryPoint.x * scale, boundaryPoint.y * scale, 0));
                    normals.Add(Vector3.forward);
                    // normals.Add(cell.Centre.ToVector3().normalized);
                    colors.Add(cellColor);
                }

                // Create triangles using fan triangulation with CCW winding
                int boundaryCount = sortedBoundary.Count;
                for (int i = 0; i < boundaryCount; i++) {
                    int current = boundaryStart + i;
                    int next = boundaryStart + ((i + 1) % boundaryCount);

                    // Triangle: center -> current -> next (CCW)
                    triangles.Add(centerIndex);
                    triangles.Add(current);
                    triangles.Add(next);
                }

                cellIndex++;
            }

            // Create Unity mesh
            var mesh = new Mesh();
            mesh.name = $"MollweideProjection_R{resolution}";

            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();

            return mesh;
        }

        /// <summary>
        /// Data about antimeridian crossings in a cell boundary.
        /// </summary>
        public struct AntimeridianCrossing {
            public List<int> CrossingEdges; // Indices of edges that cross
            public float Threshold;
        }

        /// <summary>
        /// Checks if a projected polygon crosses the antimeridian (±180° longitude).
        /// This is detected by looking for large jumps in x coordinates.
        /// </summary>
        public static bool CrossesAntimeridian(List<Vector2> projectedBoundary, out AntimeridianCrossing crossingData) {
            crossingData = new AntimeridianCrossing {
                CrossingEdges = new List<int>(),
                Threshold = 3.0f
            };

            if (projectedBoundary.Count < 2) return false;

            for (int i = 0; i < projectedBoundary.Count; i++) {
                int next = (i + 1) % projectedBoundary.Count;
                float dx = Math.Abs(projectedBoundary[next].x - projectedBoundary[i].x);
                if (dx > crossingData.Threshold) crossingData.CrossingEdges.Add(i);
            }

            return crossingData.CrossingEdges.Count > 0;
        }

        /// <summary>
        /// Clamps the center point's x-coordinate to stay within the specified side of the map.
        /// </summary>
        static Vector2 ClampCenterToEdge(Vector2 center, bool isLeftSide) {
            const float edgeX = 2.828f; // Approximate Mollweide x-limit: 2*sqrt(2)
            
            if (isLeftSide) {
                // Clamp to left side: [-edgeX, 0]
                if (center.x > 0) return new Vector2(-edgeX * 0.5f, center.y);
            } else {
                // Clamp to right side: [0, edgeX]
                if (center.x < 0) return new Vector2(edgeX * 0.5f, center.y);
            }
            
            return center;
        }

        /// <summary>
        /// Creates split polygons for cells that cross the antimeridian.
        /// Splits the cell into left and right portions at the map edges.
        /// </summary>
        static void CreateSplitCellPolygons(Cell cell, Vector2 projectedCenter, List<Vector2> projectedBoundary, AntimeridianCrossing crossingData, Color cellColor, float scale, ref List<Vector3> vertices, ref List<int> triangles, ref List<Vector3> normals, ref List<Color> colors) {
            const float edgeX = 2.828f; // Mollweide x-limit: 2*sqrt(2)
            const float leftEdgeX = -edgeX;
            const float rightEdgeX = edgeX;
            
            var leftBoundary = new List<Vector2>();
            var rightBoundary = new List<Vector2>();
            
            // Process each edge in the boundary
            for (int i = 0; i < projectedBoundary.Count; i++) {
                int next = (i + 1) % projectedBoundary.Count;
                Vector2 current = projectedBoundary[i];
                Vector2 nextPoint = projectedBoundary[next];
                
                bool currentIsLeft = current.x < 0;
                bool nextIsLeft = nextPoint.x < 0;
                
                // Add current point to appropriate side
                if (currentIsLeft) leftBoundary.Add(current);
                else rightBoundary.Add(current);
                
                // Check if this edge crosses the antimeridian
                if (crossingData.CrossingEdges.Contains(i)) {
                    // Get 3D coordinates for interpolation
                    Double3 point1 = cell.Boundary[i];
                    Double3 point2 = cell.Boundary[next];
                    
                    // Calculate intersection points at both edges
                    Vector2 leftIntersection = MollweideProjection.InterpolateAndProject(point1, point2, leftEdgeX);
                    Vector2 rightIntersection = MollweideProjection.InterpolateAndProject(point1, point2, rightEdgeX);
                    
                    // Add intersections to close each polygon
                    if (currentIsLeft) {
                        // Current is on left, next is on right
                        leftBoundary.Add(leftIntersection);
                        rightBoundary.Insert(0, rightIntersection); // Insert at beginning for right polygon
                    } else {
                        // Current is on right, next is on left
                        rightBoundary.Add(rightIntersection);
                        leftBoundary.Insert(0, leftIntersection); // Insert at beginning for left polygon
                    }
                }
            }
            
            // Create left polygon if it has vertices
            if (leftBoundary.Count >= 3) {
                Vector2 leftCenter = ClampCenterToEdge(projectedCenter, true);
                var sortedLeftBoundary = SortBoundaryVertices2D(leftCenter, leftBoundary);
                CreatePolygonUnsorted(leftCenter, sortedLeftBoundary, cellColor, scale, ref vertices, ref triangles, ref normals, ref colors);
            }
            
            // // Create right polygon if it has vertices
            // if (rightBoundary.Count >= 3) {
            //     Vector2 rightCenter = ClampCenterToEdge(projectedCenter, false);
            //     var sortedRightBoundary = SortBoundaryVertices2D(rightCenter, rightBoundary);
            //     CreatePolygonUnsorted(rightCenter, sortedRightBoundary, cellColor, scale, ref vertices, ref triangles, ref normals, ref colors);
            // }
        }

        /// <summary>
        /// Creates a single polygon with center vertex and triangulated boundary.
        /// Assumes boundary is already in CCW order - does not re-sort.
        /// </summary>
        static void CreatePolygonUnsorted(Vector2 center, List<Vector2> boundary, Color color, float scale, ref List<Vector3> vertices, ref List<int> triangles, ref List<Vector3> normals, ref List<Color> colors) {
            if (boundary.Count < 3) return;
            
            // Add center vertex
            int centerIndex = vertices.Count;
            vertices.Add(new Vector3(center.x * scale, center.y * scale, 0));
            normals.Add(Vector3.forward);
            colors.Add(color);
            
            // Add boundary vertices (use as-is, already sorted)
            int boundaryStart = vertices.Count;
            foreach (var point in boundary) {
                vertices.Add(new Vector3(point.x * scale, point.y * scale, 0));
                normals.Add(Vector3.forward);
                colors.Add(color);
            }
            
            // Create triangles using fan triangulation
            int boundaryCount = boundary.Count;
            for (int i = 0; i < boundaryCount; i++) {
                int current = boundaryStart + i;
                int next = boundaryStart + ((i + 1) % boundaryCount);
                
                triangles.Add(centerIndex);
                triangles.Add(current);
                triangles.Add(next);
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

        /// <summary>
        /// Generates a unique color for each cell based on its index.
        /// Uses HSV color space for visually distinct colors.
        /// </summary>
        static Color GenerateCellColor(int cellIndex) {
            // Use golden ratio for good color distribution
            float hue = (cellIndex * 0.618033988749895f) % 1.0f;
            return Color.HSVToRGB(hue, 0.7f, 0.9f);
        }
    }
}

