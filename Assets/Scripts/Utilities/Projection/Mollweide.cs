using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Utilities.Mathematics.Projection {

    public struct ProjectionOptions {
        public double? Longitude;
        public double? CentralMeridianOffset; // radians
        public double? EquatorOffset; // radians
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
        private const double TWO_SQRT2_OVER_PI = 2 * 1.41421356237d / Math.PI;

        #endregion

        #region Projection

        /// <summary>
        /// Numerically solves for θ given latitude φ using Newton-Raphson iteration.
        /// Equation: 2θ + sin 2θ = π sin φ.
        /// </summary>
        /// <param name="phi">Latitude in radians.</param>
        /// <returns>Auxiliary angle θ in radians.</returns>
        static double SolveTheta(double phi, double? sinPhi = null) {
            double s = sinPhi ?? System.Math.Sin(phi);
            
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
            Double3 u = ApplyProjectionFrame(vector, options);
            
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

        public static Vector3 ProjectToWorld(Double3 vector, float radius, ProjectionOptions? options = null, float zOffset = 0f) {
            Vector2 projected = Project(vector, options);
            return new Vector3(projected.x * radius, projected.y * radius, zOffset);
        }

        /// <summary>
        /// Projects a (latitude, longitude) pair in radians to Mollweide (x, y).
        ///
        /// φ = latitude in radians
        /// λ = longitude in radians
        /// </summary>
        public static Vector2 Project(double phi, double lambda) {
            // Handle poles explicitly to avoid numerical issues in Newton
            const double poleEps = 1e-7;
            double sinPhi = Math.Sin(phi);

            double theta;
            
            // At the poles, θ = ±π/2
            if (Math.Abs(Math.Abs(phi) - Math.PI * 0.5d) < poleEps) {
                theta = Math.Sign(phi) * Math.PI * 0.5d;
            } else {
                theta = SolveTheta(phi, sinPhi);
            }

            double x = TWO_SQRT2_OVER_PI * lambda * Math.Cos(theta);
            double y = SQRT2 * Math.Sin(theta);

            return new Vector2((float)x, (float)y);
        }

        /// <summary>
        /// Inverse Mollweide projection: converts normalized 2D Mollweide coordinates back to a 3D unit vector.
        /// </summary>
        /// <param name="x">Normalized x coordinate in Mollweide space (range approximately [-2√2/π, 2√2/π]).</param>
        /// <param name="y">Normalized y coordinate in Mollweide space (range [-√2, √2]).</param>
        /// <returns>Unit vector on the sphere, or null if coordinates are outside valid Mollweide bounds.</returns>
        public static Double3? Unproject(double x, double y, ProjectionOptions? options = null) {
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
            Double3 result = new Double3(
                System.Math.Sin(lon) * cosLat,
                System.Math.Sin(lat),
                -System.Math.Cos(lon) * cosLat
            );

            if (options.HasValue) {
                result = RemoveProjectionFrame(result, options);
            }

            return result.normalized;
        }

        /// <summary>
        /// Inverse Mollweide projection from scaled plane position to 3D unit vector.
        /// </summary>
        /// <param name="planeX">X position on the projection plane.</param>
        /// <param name="planeY">Y position on the projection plane.</param>
        /// <param name="scale">Scale factor used for projection (typically radius).</param>
        /// <returns>Unit vector on the sphere, or null if coordinates are outside valid Mollweide bounds.</returns>
        public static Double3? UnprojectScaled(double planeX, double planeY, double scale, ProjectionOptions? options = null)
            => Unproject(planeX / scale, planeY / scale, options);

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
        
        public static Double3 RotateAroundYRadians(Double3 point, double angleRad) {
            if (Math.Abs(angleRad) < 1e-9) return point;

            double cosAngle = Math.Cos(angleRad);
            double sinAngle = Math.Sin(angleRad);

            return new Double3(
                point.x * cosAngle - point.z * sinAngle,
                point.y,
                point.x * sinAngle + point.z * cosAngle
            );
        }

        public static Double3 RotateAroundXRadians(Double3 point, double angleRad) {
            if (Math.Abs(angleRad) < 1e-9) return point;

            double cosAngle = Math.Cos(angleRad);
            double sinAngle = Math.Sin(angleRad);

            return new Double3(
                point.x,
                point.y * cosAngle - point.z * sinAngle,
                point.y * sinAngle + point.z * cosAngle
            );
        }

        public static Double3 RotateIntoProjectionFrame(Double3 point, double centralMeridianOffsetDegrees, double equatorOffsetDegrees) {
            Double3 rotated = RotateAroundY(point, -centralMeridianOffsetDegrees);
            return RotateAroundXRadians(rotated, -equatorOffsetDegrees * Double3.Deg2Rad);
        }

        public static Double3 RotateOutOfProjectionFrame(Double3 point, double centralMeridianOffsetDegrees, double equatorOffsetDegrees) {
            Double3 rotated = RotateAroundXRadians(point, equatorOffsetDegrees * Double3.Deg2Rad);
            return RotateAroundY(rotated, centralMeridianOffsetDegrees);
        }

        private static Double3 ApplyProjectionFrame(Double3 point, ProjectionOptions? options) {
            if (!options.HasValue) return point;

            ProjectionOptions value = options.Value;
            Double3 rotated = value.CentralMeridianOffset.HasValue
                ? RotateAroundYRadians(point, -(value.CentralMeridianOffset ?? 0.0))
                : point;
            return value.EquatorOffset.HasValue
                ? RotateAroundXRadians(rotated, -(value.EquatorOffset ?? 0.0))
                : rotated;
        }

        private static Double3 RemoveProjectionFrame(Double3 point, ProjectionOptions? options) {
            if (!options.HasValue) return point;

            ProjectionOptions value = options.Value;
            Double3 rotated = value.EquatorOffset.HasValue
                ? RotateAroundXRadians(point, value.EquatorOffset ?? 0.0)
                : point;
            return value.CentralMeridianOffset.HasValue
                ? RotateAroundYRadians(rotated, value.CentralMeridianOffset ?? 0.0)
                : rotated;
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
        
        #region Polyline

        /// <summary>
        /// Projects a list of 3D unit vectors to 2D Mollweide coordinates.
        /// </summary>
        /// <param name="points">List of unit vectors on the sphere.</param>
        /// <param name="options">Projection options (central meridian offset, etc.).</param>
        /// <returns>Array of projected 2D points.</returns>
        public static Vector2[] ProjectPolyline(List<Double3> points, ProjectionOptions? options = null) {
            if (points == null || points.Count == 0) return Array.Empty<Vector2>();
            
            var result = new Vector2[points.Count];
            for (int i = 0; i < points.Count; i++)
                result[i] = Project(points[i], options);
            
            return result;
        }

        /// <summary>
        /// Projects a list of 3D unit vectors to 2D Mollweide coordinates, scaled by radius.
        /// </summary>
        /// <param name="points">List of unit vectors on the sphere.</param>
        /// <param name="radius">Scale factor (typically the sphere radius).</param>
        /// <param name="options">Projection options (central meridian offset, etc.).</param>
        /// <returns>Array of projected 2D points scaled by radius.</returns>
        public static Vector2[] ProjectPolylineScaled(List<Double3> points, float radius, ProjectionOptions? options = null) {
            if (points == null || points.Count == 0) return Array.Empty<Vector2>();
            
            var result = new Vector2[points.Count];
            for (int i = 0; i < points.Count; i++) {
                Vector2 p = Project(points[i], options);
                result[i] = new Vector2(p.x * radius, p.y * radius);
            }
            
            return result;
        }

        #endregion

        #region Polygon

        /// <summary>
        /// Project an entire polygon to mollweide with central meridian offset.
        /// </summary>
        public static List<Vector2> ProjectSimplePolygon(List<Double3> boundary, double centralMeridianOffsetDegrees) {
            // Apply rotation to all boundary points before determining quadrant (negative to shift center eastward)
            return ProjectSimplePolygon(boundary, centralMeridianOffsetDegrees, 0d);
        }

        /// <summary>
        /// Project an entire polygon to Mollweide with central-meridian and equator offsets.
        /// </summary>
        public static List<Vector2> ProjectSimplePolygon(List<Double3> boundary, double centralMeridianOffsetDegrees, double equatorOffsetDegrees) {
            List<Double3> rotatedBoundary = centralMeridianOffsetDegrees == 0d && equatorOffsetDegrees == 0d
                ? boundary
                : boundary.ConvertAll(point => RotateIntoProjectionFrame(point, centralMeridianOffsetDegrees, equatorOffsetDegrees));
            double quadrant = rotatedBoundary.ConvertAll(position => position.x < 0 ? -1 : 1).Average() >= 0 ? Math.PI : -Math.PI;

            List<Vector2> projected = new List<Vector2>();
            for (int i = 0; i < rotatedBoundary.Count; i++) {
                var A = rotatedBoundary[i];

                bool isOnSeam = Sphere.IsOnAntimeridian(A);
                var options = new ProjectionOptions() {
                    CentralMeridianOffset = centralMeridianOffsetDegrees * Double3.Deg2Rad,
                    EquatorOffset = equatorOffsetDegrees * Double3.Deg2Rad
                };
                if (isOnSeam) options.Longitude = quadrant;
                
                Vector2 projectedA = Project(boundary[i], options);
                projected.Add(projectedA);
            }

            return projected;
        }

        public static List<Vector2>[] ProjectPolygon(Double3 centre, List<Double3> boundary, double centralMeridianOffsetDegrees) {
            return ProjectPolygon(centre, boundary, centralMeridianOffsetDegrees, 0d);
        }

        public static List<Vector2>[] ProjectPolygon(Double3 centre, List<Double3> boundary, double centralMeridianOffsetDegrees, double equatorOffsetDegrees) {
            _ = centre;
            // 1. Offset the projection frame.
            var offsetBoundary = centralMeridianOffsetDegrees == 0d && equatorOffsetDegrees == 0d
                ? boundary
                : boundary.ConvertAll(position => RotateIntoProjectionFrame(position, centralMeridianOffsetDegrees, equatorOffsetDegrees));

            // 2. Check if it crosses the antimeridian
            bool crossesAntimeridian = Sphere.CrossesAntimeridian(offsetBoundary, out var crossingData);
            if (!crossesAntimeridian) return new []{ Mollweide.ProjectSimplePolygon(boundary, centralMeridianOffsetDegrees, equatorOffsetDegrees) };

            // 3. Parse spherical polygons into mollweide projections
            var isLoop = Sphere.SplitShape(offsetBoundary, out var seams, out var shapes);
            
            var array = new List<Vector2>[shapes.Count];
            for (int i = 0; i < shapes.Count; i++) {
                array[i] = new List<Vector2>();
                
                var shape = shapes[i];

                var cartesian = shape.Select(point => point.IsSeam ? seams[point.Index] : offsetBoundary[point.Index]);
                var geographic = Geographic.ProjectPolyline(cartesian);
                    
                // Project geographic coordinates
                for (int j = 0; j < geographic.Count; j++) {
                    var (phi, lambda) = geographic[j];
                    var projected = Mollweide.Project(phi, lambda);
                    
                    array[i].Add(projected);
                }
            }
            
            // Vector2 Project(Double3 A, double quadrant) {
            //     var options = new ProjectionOptions() { CentralMeridianOffset = centralMeridianOffsetDegrees * Double3.Deg2Rad };
            //     if (Sphere.IsOnAntimeridian(A)) options.Longitude = quadrant;
            //     
            //     return Mollweide.Project(A, options);
            // }

            // var array = new List<Vector2>[] { new List<Vector2>(), new List<Vector2>() };
            //
            // var lists = new[] { left, right };
            // for (int l = 0; l < 2; l++) {
            //     var list = lists[l];
            //     double quadrant = l == 1 ? Math.PI : -Math.PI;
            //     
            //     for (int index = 0; index < list.Count; index++) {
            //         var i = list[index];
            //         var A = i.IsSeam ? seams[i.Index] : boundary[i.Index];
            //         var projectedA = Project(A, quadrant);
            //         
            //         array[l].Add(projectedA);
            //     }
            // }

            return array;
        }
        
        
        // Signed area: < 0 => clockwise (for typical screen coordinate system with +Y up)
        private static float SignedArea(Vector2[] p) {
            double a = 0.0;
            for (int i = 0; i < p.Length; i++) {
                Vector2 c = p[i];
                Vector2 n = p[(i + 1) % p.Length];
                a += (double)c.x * n.y - (double)n.x * c.y;
            }
            
            return (float)(0.5 * a);
        }
        
        private static Vector2 OutwardNormal(Vector2 dir, bool polygonIsClockwise) {
            // Left normal = (-y, x), Right normal = (y, -x)
            Vector2 left = new Vector2(-dir.y, dir.x);
            Vector2 right = new Vector2(dir.y, -dir.x);
            
            return polygonIsClockwise ? left : right;
        }
        
        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        
        // Returns per-vertex A such that: outerVertex = p[i] + A[i] * halfThickness
        // - points: projected polygon vertices in Mollweide XY (in order)
        // - miterLimit: clamps spikes at sharp angles (e.g., 4..10)
        public static Vector2[] ComputeOutwardStrokeVectors(Vector2[] points, float miterLimit = 6f) {
            if (points == null) throw new ArgumentNullException(nameof(points));
            int n = points.Length;
            if (n < 3) throw new ArgumentException("Need at least 3 points for a polygon.");

            bool isClockwise = SignedArea(points) < 0f;

            Vector2[] A = new Vector2[n];

            for (int i = 0; i < n; i++) {
                Vector2 prev = points[(i - 1 + n) % n];
                Vector2 curr = points[i];
                Vector2 next = points[(i + 1) % n];

                Vector2 e0 = curr - prev;
                Vector2 e1 = next - curr;

                float e0Len = e0.magnitude;
                float e1Len = e1.magnitude;

                // Degenerate handling: if a segment is too small, fall back to whatever exists
                if (e0Len < 1e-8f && e1Len < 1e-8f) {
                    A[i] = Vector2.zero;
                    continue;
                }

                Vector2 d0 = (e0Len < 1e-8f) ? e1.normalized : (e0 / e0Len);
                Vector2 d1 = (e1Len < 1e-8f) ? d0 : (e1 / e1Len);

                // Outward normals depend on polygon winding:
                // CCW polygon => interior is left => outward is right normal
                // CW polygon  => interior is right => outward is left normal
                Vector2 n0 = OutwardNormal(d0, isClockwise);
                Vector2 n1 = OutwardNormal(d1, isClockwise);

                // Determine if corner is concave (relative to polygon interior).
                // For CCW, cross(d0,d1) > 0 means left turn (convex); < 0 concave.
                // For CW it's inverted.
                float turn = Cross(d0, d1);
                bool isConcave = isClockwise ? (turn > 0f) : (turn < 0f);

                // If concave, a miter can flip/overextend outward; bevel it.
                if (isConcave) {
                    A[i] = n1; // simple, stable bevel-ish choice
                    continue;
                }

                // Miter join:
                Vector2 miter = (n0 + n1);
                float miterMag = miter.magnitude;

                // Nearly straight or 180°; use either normal
                if (miterMag < 1e-8f) {
                    A[i] = n1;
                    continue;
                }

                miter /= miterMag;

                // Scale factor so that (miter * halfThickness * miterLen) matches the offset distance.
                // Common formula: miterLen = 1 / dot(miter, n1)
                float denom = Vector2.Dot(miter, n1);
                if (Mathf.Abs(denom) < 1e-6f) {
                    A[i] = n1; // avoid blow-up
                    continue;
                }

                float miterLen = 1f / denom;

                // Miter limit (prevents long spikes at acute angles)
                if (Mathf.Abs(miterLen) > miterLimit) A[i] = n1; // bevel fallback
                else A[i] = miter * miterLen;
            }

            return A;
        }
        
        #endregion
    }
}
