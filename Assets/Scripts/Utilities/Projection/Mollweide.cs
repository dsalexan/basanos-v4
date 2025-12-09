using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Utilities.Mathematics.Projection {

    public struct ProjectionOptions {
        public double? Longitude;
        public double? CentralMeridianOffset; // radians
    }
    
    /// <summary>
    /// Implements Mollweide equal-area projection for 3D unit vectors.
    /// Converts cartesian coordinates to lon/lat, then applies standard Mollweide formulas.
    /// </summary>
    public static class Mollweide {
        #region Constants

        const double ε = 1e-9;  // Epsilon for duplicate detection
        const double SQRT2 = 1.4142135623730951;
        const double TWO_SQRT2 = 2.8284271247461903;
        const double PI = System.Math.PI;
        const double HALF_PI = System.Math.PI / 2.0;

        #endregion

        #region Projection

        /// <summary>
        /// Numerically solves for θ given latitude φ using Newton-Raphson iteration.
        /// Equation: 2θ + sin 2θ = π sin φ.
        /// </summary>
        /// <param name="phi">Latitude in radians.</param>
        /// <returns>Auxiliary angle θ in radians.</returns>
        static double SolveTheta(double phi) {
            double s = System.Math.Sin(phi);
            double theta = phi;
            for (int i = 0; i < 12; i++) {
                double f = 2.0 * theta + System.Math.Sin(2.0 * theta) - PI * s;
                double fp = 2.0 + 2.0 * System.Math.Cos(2.0 * theta);
                double d = f / fp;
                theta -= d;
                if (System.Math.Abs(d) < 1e-12) break;
            }
            return theta;
        }

        /// <summary>
        /// Projects a 3D unit vector to 2D Mollweide coordinates.
        /// Extracts lon/lat from cartesian, then applies Mollweide projection.
        /// </summary>
        /// <param name="vector">Unit vector on the sphere.</param>
        /// <returns>Projected 2D point in Mollweide space.</returns>
        public static Vector2 Project(Double3 vector) => Project(vector, null);

        /// <summary>
        /// Projects a 3D unit vector to 2D Mollweide coordinates with optional longitude override.
        /// Extracts lon/lat from cartesian, then applies Mollweide projection.
        /// </summary>
        /// <param name="u">Unit vector on the sphere.</param>
        /// <param name="forceLongitude">Optional longitude in radians [-π, π]. If provided, overrides the calculated longitude for ambiguous points on the antimeridian.</param>
        /// <returns>Projected 2D point in Mollweide space.</returns>
        public static Vector2 Project(Double3 vector, ProjectionOptions? options = null) {
            Double3 u = options is { CentralMeridianOffset: not null } ? RotateAroundY(vector, -options.Value.CentralMeridianOffset ?? 0.0) : vector;
            
            double phi = System.Math.Asin(Math.Clamp(u.y, -1f, 1f));
            double lam = options?.Longitude ?? System.Math.Atan2(u.x, -u.z);

            const double EPS = 1e-12;
            if (lam > System.Math.PI - EPS) lam = System.Math.PI - EPS;
            if (lam < -System.Math.PI + EPS) lam = -System.Math.PI + EPS;

            double theta = SolveTheta(phi);
            float x = (float)((TWO_SQRT2 / PI) * lam * System.Math.Cos(theta));
            float y = (float)(SQRT2 * System.Math.Sin(theta));
            return new Vector2(x, y);
        }

        /// <summary>
        /// Inverse Mollweide projection: converts normalized 2D Mollweide coordinates back to a 3D unit vector.
        /// </summary>
        /// <param name="x">Normalized x coordinate in Mollweide space (range approximately [-2√2/π, 2√2/π]).</param>
        /// <param name="y">Normalized y coordinate in Mollweide space (range [-√2, √2]).</param>
        /// <returns>Unit vector on the sphere, or null if coordinates are outside valid Mollweide bounds.</returns>
        public static Double3? Unproject(double x, double y) {
            // From y = sqrt(2) * sin(theta), solve for theta
            double sinTheta = y / SQRT2;
            if (sinTheta < -1.0 || sinTheta > 1.0) return null;
            
            double theta = System.Math.Asin(sinTheta);

            // From: 2θ + sin(2θ) = π·sin(lat), solve for latitude
            double target = 2.0 * theta + System.Math.Sin(2.0 * theta);
            double sinLat = target / PI;
            sinLat = System.Math.Max(-1.0, System.Math.Min(1.0, sinLat));
            double lat = System.Math.Asin(sinLat);

            // From: x = (2*sqrt(2)/π) * lon * cos(theta), solve for longitude
            double cosTheta = System.Math.Cos(theta);
            double lon = System.Math.Abs(cosTheta) < ε ? 0.0 : (x * PI) / (TWO_SQRT2 * cosTheta);
            lon = System.Math.Max(-PI, System.Math.Min(PI, lon));

            // Convert lat/lon (radians) to 3D unit vector
            double cosLat = System.Math.Cos(lat);
            return new Double3(
                System.Math.Sin(lon) * cosLat,
                System.Math.Sin(lat),
                -System.Math.Cos(lon) * cosLat
            );
        }

        /// <summary>
        /// Inverse Mollweide projection from scaled plane position to 3D unit vector.
        /// </summary>
        /// <param name="planeX">X position on the projection plane.</param>
        /// <param name="planeY">Y position on the projection plane.</param>
        /// <param name="scale">Scale factor used for projection (typically radius).</param>
        /// <returns>Unit vector on the sphere, or null if coordinates are outside valid Mollweide bounds.</returns>
        public static Double3? UnprojectScaled(double planeX, double planeY, double scale) => Unproject(planeX / scale, planeY / scale);

        #endregion
        
        #region Rotation

        /// <summary>
        /// Rotates a 3D point around the Y-axis by the specified angle.
        /// </summary>
        /// <param name="point">Point to rotate.</param>
        /// <param name="offsetDegrees">Rotation angle in degrees. Positive values rotate eastward.</param>
        /// <returns>Rotated point.</returns>
        public static Double3 RotateAroundY(Double3 point, double offsetDegrees) {
            if (Math.Abs(offsetDegrees) < ε) return point;

            double angleRad = offsetDegrees * Double3.Deg2Rad;
            double cosAngle = Math.Cos(angleRad);
            double sinAngle = Math.Sin(angleRad);

            return new Double3(
                point.x * cosAngle - point.z * sinAngle,
                point.y,
                point.x * sinAngle + point.z * cosAngle
            );
        }
        
        #endregion

        #region Interpolation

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
                Vector2 projected = Project(interpolated, new () { CentralMeridianOffset = centralMeridianOffsetDegrees * Double3.Deg2Rad });

                double error = projected.x - targetX;
                if (Math.Abs(error) < tolerance) return projected;

                // Binary search adjustment
                if (error > 0) tMax = t;
                else tMin = t;

                t = (tMin + tMax) * 0.5;
            }

            // Return best approximation
            Double3 finalInterpolated = Double3.Slerp(point1, point2, t);
            return Project(finalInterpolated, new () { CentralMeridianOffset = centralMeridianOffsetDegrees * Double3.Deg2Rad });
        }

        #endregion
        
        #region Polygon

        /// <summary>
        /// Project an entire polygon to mollweide with central meridian offset.
        /// </summary>
        public static List<Vector2> ProjectSimplePolygon(List<Double3> boundary, double centralMeridianOffsetDegrees) {
            // Apply rotation to all boundary points before determining quadrant (negative to shift center eastward)
            List<Double3> rotatedBoundary = centralMeridianOffsetDegrees == 0 ? boundary : boundary.ConvertAll(point => Mollweide.RotateAroundY(point, -centralMeridianOffsetDegrees));
            double quadrant = rotatedBoundary.ConvertAll(position => position.x < 0 ? -1 : 1).Average() >= 0 ? Math.PI : -Math.PI;

            List<Vector2> projected = new List<Vector2>();
            for (int i = 0; i < rotatedBoundary.Count; i++) {
                var A = rotatedBoundary[i];

                bool isOnSeam = Sphere.IsOnAntimeridian(A);
                var options = new ProjectionOptions() { CentralMeridianOffset = centralMeridianOffsetDegrees * Double3.Deg2Rad };
                if (isOnSeam) options.Longitude = quadrant;
                
                Vector2 projectedA = Project(boundary[i], options);
                projected.Add(projectedA);
            }

            return projected;
        }

        public static List<Vector2>[] ProjectPolygon(Double3 centre, List<Double3> boundary, double centralMeridianOffsetDegrees) {
            // 1. Offset central medirian
            var offsetCentre = centralMeridianOffsetDegrees == 0 ? centre : Mollweide.RotateAroundY(centre, -centralMeridianOffsetDegrees);
            var offsetBoundary = centralMeridianOffsetDegrees == 0 ? boundary : boundary.ConvertAll(position => Mollweide.RotateAroundY(position, -centralMeridianOffsetDegrees));

            // 2. Check if it crosses the antimeridian
            bool crossesAntimeridian = Sphere.CrossesAntimeridian(boundary, out var crossingData);
            if (!crossesAntimeridian) return new []{ Mollweide.ProjectSimplePolygon(offsetBoundary, centralMeridianOffsetDegrees) };

            // 3. Parse spherical polygons into mollweide projections
            var (left, right, seams) = Sphere.SplitPolygonAtAntimeridian(boundary, crossingData, 1);
            
            Double3 GetPosition(int index) => index == 0 ? centre : index < 0 ? seams[(index * -1) - 1] : boundary[index - 1];
            Vector2 Project(Double3 A, double quadrant) {
                var options = new ProjectionOptions() { CentralMeridianOffset = centralMeridianOffsetDegrees * Double3.Deg2Rad };
                if (Sphere.IsOnAntimeridian(A)) options.Longitude = quadrant;
                
                return Mollweide.Project(A, options);
            }

            var array = new List<Vector2>[] { new List<Vector2>(), new List<Vector2>() };
            
            var lists = new[] { left, right };
            for (int l = 0; l < 2; l++) {
                var list = lists[l];
                double quadrant = l == 1 ? Math.PI : -Math.PI;
                
                for (int index = 0; index < list.Vertices.Count; index++) {
                    int i = list.Vertices[index];
                    var A = GetPosition(i);
                    var projectedA = Project(A, quadrant);
                    
                    array[l].Add(projectedA);
                }
            }

            return array;
        }
        
        #endregion
    }
}

