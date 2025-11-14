using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Runtime.Projection {
    public static class MollweideProjection {
        /// <summary>
        /// Rotates a 3D point around the Y-axis by the specified angle.
        /// </summary>
        /// <param name="point">Point to rotate.</param>
        /// <param name="offsetDegrees">Rotation angle in degrees. Positive values rotate eastward.</param>
        /// <returns>Rotated point.</returns>
        public static Double3 RotateAroundY(Double3 point, double offsetDegrees) {
            if (Math.Abs(offsetDegrees) < 1e-9) return point;
            
            double angleRad = offsetDegrees * Math.PI / 180.0;
            double cosAngle = Math.Cos(angleRad);
            double sinAngle = Math.Sin(angleRad);
            
            return new Double3(
                point.x * cosAngle - point.z * sinAngle,
                point.y,
                point.x * sinAngle + point.z * cosAngle
            );
        }

        /// <summary>
        /// Inverse Mollweide projection: converts from plane position to vertex on the icosphere.
        /// </summary>
        /// <param name="dualMesh">The dual mesh resolution to search for the vertex.</param>
        /// <param name="planePosition">Position in 3D plane space (x, y, z where z is typically 0).</param>
        /// <param name="radius">The radius used for the projection scale.</param>
        /// <returns>The nearest vertex on the icosphere, or default if not found.</returns>
        public static Vertex? FromPlanePosition(DualSubdividedIcosahedronResolution dualMesh, Double3 planePosition, float radius) {
            // Convert from world space to normalized Mollweide coordinates
            double x = planePosition.x / radius;
            double y = planePosition.y / radius;

            // Inverse Mollweide projection
            // From y = sqrt(2) * sin(theta), solve for theta
            double sinTheta = y / Math.Sqrt(2.0);

            // Clamp to valid range [-1, 1] for arcsin
            sinTheta = Math.Max(-1.0, Math.Min(1.0, sinTheta));
            double theta = Math.Asin(sinTheta);

            // From: 2θ + sin(2θ) = π·sin(lat)
            // Solve for latitude
            double target = 2.0 * theta + Math.Sin(2.0 * theta);
            double sinLat = target / Math.PI;

            // Clamp to valid range [-1, 1] for arcsin
            sinLat = Math.Max(-1.0, Math.Min(1.0, sinLat));
            double lat = Math.Asin(sinLat); // latitude in radians

            // From: x = (2*sqrt(2)/π) * lon * cos(theta)
            // Solve for longitude
            double cosTheta = Math.Cos(theta);
            double lon;

            if (Math.Abs(cosTheta) < 1e-9) {
                // At poles, longitude is undefined; default to 0
                lon = 0.0;
            } else {
                lon = (x * Math.PI) / (2.0 * Math.Sqrt(2.0) * cosTheta);
                // Clamp longitude to valid range [-π, π]
                lon = Math.Max(-Math.PI, Math.Min(Math.PI, lon));
            }

            // Convert geographic coordinates (lat/lon in radians) to 3D direction
            Double3 direction = Sphere.Sphere.GeographicToDirection(lat * Double3.Rad2Deg, lon * Double3.Rad2Deg);

            // Get the face and barycentric coordinates
            Face face = Icosahedron.PickFace(direction);
            var barycentric = face.ToBarycentric(direction);

            // Convert to grid coordinates and quantize to nearest vertex
            int frequency = 1 << dualMesh.Resolution;
            double uf = barycentric.x * frequency;
            double vf = barycentric.y * frequency;

            int i = (int)Math.Round(uf);
            int j = (int)Math.Round(vf);

            return new Vertex(dualMesh.Resolution, face.ID, new int2(i, j));
        }

        /// <summary>
        /// Projects a 3D sphere point to 2D Mollweide coordinates.
        /// </summary>
        public static Vector2 Project(Double3 point) => Project(point, null, 0.0);

        /// <summary>
        /// Projects a 3D sphere point to 2D Mollweide coordinates with optional longitude override.
        /// </summary>
        /// <param name="point">Point on the sphere to project.</param>
        /// <param name="forceLongitude">Optional longitude in radians [-π, π]. If provided, overrides the calculated longitude for ambiguous points on the antimeridian.</param>
        public static Vector2 Project(Double3 point, double? forceLongitude) => Project(point, forceLongitude, 0.0);

        /// <summary>
        /// Projects a 3D sphere point to 2D Mollweide coordinates with optional longitude override and central meridian offset.
        /// </summary>
        /// <param name="point">Point on the sphere to project.</param>
        /// <param name="forceLongitude">Optional longitude in radians [-π, π]. If provided, overrides the calculated longitude for ambiguous points on the antimeridian.</param>
        /// <param name="centralMeridianOffsetDegrees">Central meridian offset in degrees. Positive values shift the center eastward.</param>
        public static Vector2 Project(Double3 point, double? forceLongitude, double centralMeridianOffsetDegrees) {
            // Apply central meridian offset by rotating around Y-axis (negative to shift center eastward)
            Double3 rotated = RotateAroundY(point, -centralMeridianOffsetDegrees);
            
            // Convert to latitude and longitude
            Double3 normalized = rotated.normalized;
            double lat = Math.Asin(normalized.y); // latitude in radians [-π/2, π/2]
            double lon = forceLongitude ?? Math.Atan2(normalized.x, -normalized.z); // longitude in radians [-π, π]

            // Mollweide projection
            // Solve: 2θ + sin(2θ) = π·sin(lat)
            double theta = SolveMollweideTheta(lat);

            // Calculate x and y
            double x = (2.0 * Math.Sqrt(2.0) / Math.PI) * lon * Math.Cos(theta);
            double y = Math.Sqrt(2.0) * Math.Sin(theta);

            return new Vector2((float)x, (float)y);
        }

        /// <summary>
        /// Solves for theta in the Mollweide projection equation: 2θ + sin(2θ) = π·sin(lat)
        /// Uses Newton-Raphson iteration for numerical solution.
        /// </summary>
        private static double SolveMollweideTheta(double lat) {
            const int maxIterations = 10;
            const double tolerance = 1e-7;

            double target = Math.PI * Math.Sin(lat);
            double theta = lat; // Initial guess

            for (int i = 0; i < maxIterations; i++) {
                double f = 2.0 * theta + Math.Sin(2.0 * theta) - target;
                if (Math.Abs(f) < tolerance) break;

                double fPrime = 2.0 + 2.0 * Math.Cos(2.0 * theta); // Derivative
                theta -= f / fPrime;
            }

            return theta;
        }

        /// <summary>
        /// Interpolates between two 3D sphere points to find the point that projects to a target x-coordinate.
        /// Uses spherical linear interpolation (slerp) and binary search to find the intersection.
        /// </summary>
        public static Vector2 InterpolateAndProject(Double3 point1, Double3 point2, float targetX) => InterpolateAndProject(point1, point2, targetX, 0.0);

        /// <summary>
        /// Interpolates between two 3D sphere points to find the point that projects to a target x-coordinate with central meridian offset.
        /// Uses spherical linear interpolation (slerp) and binary search to find the intersection.
        /// </summary>
        public static Vector2 InterpolateAndProject(Double3 point1, Double3 point2, float targetX, double centralMeridianOffsetDegrees) {
            const int maxIterations = 20;
            const double tolerance = 0.001;
            
            double t = 0.5; // Start at midpoint
            double tMin = 0.0;
            double tMax = 1.0;
            
            for (int i = 0; i < maxIterations; i++) {
                // Spherical linear interpolation
                Double3 interpolated = Double3.Slerp(point1, point2, t);
                Vector2 projected = Project(interpolated, null, centralMeridianOffsetDegrees);
                
                double error = projected.x - targetX;
                if (Math.Abs(error) < tolerance) return projected;
                
                // Binary search adjustment
                if (error > 0) tMax = t;
                else tMin = t;
                
                t = (tMin + tMax) * 0.5;
            }
            
            // Return best approximation
            Double3 finalInterpolated = Double3.Slerp(point1, point2, t);
            return Project(finalInterpolated, null, centralMeridianOffsetDegrees);
        }

        /// <summary>
        /// Project an entire polygon to mollweide
        /// </summary>
        /// <param name="boundary"></param>
        /// <returns></returns>
        public static List<Vector2> ProjectSimplePolygon(List<Double3> boundary) => ProjectSimplePolygon(boundary, 0.0);

        /// <summary>
        /// Project an entire polygon to mollweide with central meridian offset
        /// </summary>
        /// <param name="boundary"></param>
        /// <param name="centralMeridianOffsetDegrees">Central meridian offset in degrees. Positive values shift the center eastward.</param>
        /// <returns></returns>
        public static List<Vector2> ProjectSimplePolygon(List<Double3> boundary, double centralMeridianOffsetDegrees) {
            // Apply rotation to all boundary points before determining quadrant (negative to shift center eastward)
            List<Double3> rotatedBoundary = boundary.ConvertAll(point => RotateAroundY(point, -centralMeridianOffsetDegrees));
            double quadrant = rotatedBoundary.ConvertAll(position => position.x < 0 ? -1 : 1).Average() >= 0 ? Math.PI : -Math.PI;

            List<Vector2> projected = new List<Vector2>();
            for (int i = 0; i < rotatedBoundary.Count; i++) {
                var A = rotatedBoundary[i];

                bool isOnSeam = Sphere.Sphere.IsOnAntimeridian(A, 1e-9);
                Vector2 projectedA = isOnSeam ? Project(boundary[i], quadrant, centralMeridianOffsetDegrees) : Project(boundary[i], null, centralMeridianOffsetDegrees);
                projected.Add(projectedA);
            }

            return projected;
        }

        /// <summary>
        /// Project 3d orthographic shape to split polygons in mollweide
        /// </summary>
        public static List<List<Vector2>> ProjectSplitPolygons(Double3 centre, List<Double3> boundary, (int index, byte type)[] crossingData) => ProjectSplitPolygons(centre, boundary, crossingData, 0.0);

        /// <summary>
        /// Project 3d orthographic shape to split polygons in mollweide with central meridian offset
        /// </summary>
        public static List<List<Vector2>> ProjectSplitPolygons(Double3 centre, List<Double3> boundary, (int index, byte type)[] crossingData, double centralMeridianOffsetDegrees) {
            // Apply rotation before splitting (negative to shift center eastward)
            List<Double3> rotatedBoundary = boundary.ConvertAll(point => RotateAroundY(point, -centralMeridianOffsetDegrees));
            Double3 rotatedCentre = RotateAroundY(centre, -centralMeridianOffsetDegrees);
            
            var (left, right, seams) = MollweideProjection.AntimeridianCrossing.SplitPolygonAtAntimeridian(rotatedBoundary, crossingData);
            
            Double3 GetPosition(int index) => index == 0 ? rotatedCentre : index < 0 ? seams[(index * -1) - 1] : rotatedBoundary[index - 1];
            Vector2 ProjectToQuadrant(Double3 A, double quadrant) {
                bool isOnSeam = Sphere.Sphere.IsOnAntimeridian(A, 1e-9);
                return isOnSeam ? MollweideProjection.Project(A, quadrant, 0.0) : MollweideProjection.Project(A, null, 0.0);
            }
            
            var projected = new List<List<Vector2>> { new List<Vector2>(), new List<Vector2>() };
            var lists = new[] { left, right };
            
            for (int j = 0; j < 2; j++) {
                var list = lists[j];
                double quadrant = j == 1 ? Math.PI : -Math.PI;
                
                for (int index = 0; index < list.Count; index++) {
                    int i = list[index];
                    var A = GetPosition(i);
                    var projectedA = ProjectToQuadrant(A, quadrant);
                    projected[j].Add(projectedA);
                }
            }
            
            return projected;
        }

        /// <summary>
        /// Project polygon to mollweide.
        /// </summary>
        public static List<List<Vector2>> ProjectPolygon(Double3 centre, List<Double3> boundary) => ProjectPolygon(centre, boundary, 0.0);

        /// <summary>
        /// Project polygon to mollweide with central meridian offset.
        /// </summary>
        public static List<List<Vector2>> ProjectPolygon(Double3 centre, List<Double3> boundary, double centralMeridianOffsetDegrees) {
            // Apply rotation before checking for antimeridian crossing (negative to shift center eastward)
            List<Double3> rotatedBoundary = boundary.ConvertAll(point => RotateAroundY(point, -centralMeridianOffsetDegrees));
            bool crossesAntimeridian = MollweideProjection.AntimeridianCrossing.CrossesAntimeridian(rotatedBoundary, out var crossingData);

            List<List<Vector2>> polygons = new List<List<Vector2>>();
            if (!crossesAntimeridian) polygons.Add(ProjectSimplePolygon(boundary, centralMeridianOffsetDegrees));
            else polygons.AddRange(ProjectSplitPolygons(centre, boundary, crossingData, centralMeridianOffsetDegrees));

            return polygons;
        }

        /// <summary>
        /// Class for antimeridian crossing detection and splitting.
        /// </summary>
        public static class AntimeridianCrossing {
            const double ε = 1e-9;  // Epsilon for duplicate detection

            /// <summary>
            /// Determine which side of the antimeridian a point is on: 0=right (x>0), 1=left (x<0)
            /// </summary>
            static int SideOf(Double3 point) => point.x > 0 ? 1 : 0;
            
            /// <summary>
            /// Checks if polygon crosses antimeridian and distinguishes between:
            /// - Colinear: edge/vertices on antimeridian but polygon on one side (no split needed)
            /// - Divides: polygon has vertices on both sides (requires splitting)
            /// </summary>
            public static bool CrossesAntimeridian(List<Double3> polygon, out (int index, byte type)[] data) {
                int dataIndex = 0;
                data = new (int index, byte type)[2]; // (type) 0=vertex, 1=edge
                
                // Track which sides have vertices NOT on the antimeridian
                bool hasLeftSideVertex = false;   // x < 0 side
                bool hasRightSideVertex = false;  // x > 0 side
                
                for (int i = 0; i < polygon.Count; i++) {
                    int j = (i + 1) % polygon.Count;

                    var A = polygon[i];
                    var B = polygon[j];

                    // Track which sides have actual vertices (not just on the antimeridian)
                    if (!Sphere.Sphere.IsOnAntimeridian(A, ε) && A.z > 0) {
                        if (SideOf(A) == 0) hasLeftSideVertex = true;
                        else hasRightSideVertex = true;
                    }

                    if (dataIndex == 2) continue;

                    if (Sphere.Sphere.IsOnAntimeridian(A, ε)) {
                        data[dataIndex++] = (index: i, type: 0); // register vertex as an edge endpoint
                        continue;
                    }

                    if (Sphere.Sphere.IsOnAntimeridian(B, ε)) continue; // skip, let it check again next iteration

                    // z < 0 === prime meridian
                    int sideA = A.z > 0 ? SideOf(A) : -1;
                    int sideB = B.z > 0 ? SideOf(B) : -1;

                    if (sideA != sideB && sideA != -1 && sideB != -1) data[dataIndex++] = (index: i, type: 1);
                }

                // Only return true if:
                // 1. We found crossing data (edges or vertices on antimeridian)
                // 2. AND the polygon has vertices on BOTH sides (truly divides)
                // If vertices are only on one side, it's just colinear - no split needed
                bool hasCrossingData = dataIndex == 2;
                bool trulyDivides = hasLeftSideVertex && hasRightSideVertex;
                
                return hasCrossingData && trulyDivides;
            }

            public static (List<int> left, List<int> right, List<Double3> seams) SplitPolygonAtAntimeridian(List<Double3> polygon, (int index, byte type)[] data) {
                List<int> left = new List<int>();
                List<int> right = new List<int>();
                List<Double3> seams = new List<Double3>();

                int leftSeamIndex = -1;
                int rightSeamIndex = -1;

                void Push(int side, int vertexIndex) {
                    if (side == 1) right.Add(vertexIndex);
                    else left.Add(vertexIndex);
                }

                void Register(int side) {
                    if (side == 1) rightSeamIndex = rightSeamIndex == -1 ? right.Count : rightSeamIndex;
                    else leftSeamIndex = leftSeamIndex == -1 ? left.Count : leftSeamIndex;
                }

                int dataIndex = 0;
                int currentSide = -1;
                for (int i = 0; i < polygon.Count; i++) {
                    int j = (i + 1) % polygon.Count;

                    var A = polygon[i];
                    var B = polygon[j];
                    
                    if (currentSide == -1) currentSide = SideOf(A);
                    var (index, type) = dataIndex < data.Length ? data[dataIndex] : (-1, 0);

                    // Not at antimeridian, just add to current side
                    if (i != index) {
                        Push(currentSide, i + 1);
                        continue;
                    }

                    // Vertex is AT antimeridian, add to both sides
                    if (type == 0) {
                        Push(currentSide, i + 1);
                        
                        currentSide = currentSide == 0 ? 1 : 0;
                        Push(currentSide, i + 1);
                        
                        // revert side flip
                        currentSide = SideOf(B);
                    }
                    // Edge crosses antimeridian, calculate intersection and add it to both sides
                    else {
                        if (!Sphere.Sphere.TryMinorArcAntiMeridianIntersection(A, B, out var seamPoint, ε)) throw new Exception("Failed to calculate intersection");

                        Push(currentSide, i + 1); // only add current, next will be handled by the loop
                        
                        seams.Add(seamPoint);

                        Register(currentSide);
                        Push(currentSide, seams.Count * -1);
                        
                        currentSide = currentSide == 0 ? 1 : 0;
                        Register(currentSide);
                        Push(currentSide, seams.Count * -1);
                    }

                    dataIndex++;
                }
 
                // Detect hemisphere by checking average Y coordinate
                double avgY = 0;
                for (int i = 0; i < polygon.Count; i++) avgY += polygon[i].y;
                avgY /= polygon.Count;
                bool isNorthHemisphere = avgY > 0;
                
                // // Rotate both lists based on hemisphere
                // if (leftSeamIndex > 0 && leftSeamIndex < left.Count) {
                //     int rotateIndex = !isNorthHemisphere ? leftSeamIndex + 1 : leftSeamIndex;
                //     rotateIndex = (rotateIndex + left.Count) % left.Count;
                //
                //     var rotatedLeft = new List<int>(left.Count);
                //     rotatedLeft.AddRange(left.GetRange(rotateIndex, left.Count - rotateIndex));
                //     rotatedLeft.AddRange(left.GetRange(0, rotateIndex));
                //     left = rotatedLeft;
                // }
                //
                // if (rightSeamIndex > 0 && rightSeamIndex < right.Count) {
                //     int rotateIndex = isNorthHemisphere ? rightSeamIndex + 1 : rightSeamIndex;
                //     rotateIndex = (rotateIndex + right.Count) % right.Count;
                //     
                //     var rotatedRight = new List<int>(right.Count);
                //     rotatedRight.AddRange(right.GetRange(rotateIndex, right.Count - rotateIndex));
                //     rotatedRight.AddRange(right.GetRange(0, rotateIndex));
                //     right = rotatedRight;
                // }
                //
                // left.Insert(0, 0);
                // right.Insert(0, 0);

                return (left, right, seams);
            }
        }
    }
}
