using System;
using Basanos.ICS.Runtime.Base;

namespace Basanos.ICS.Runtime.Sphere {
    public static class Sphere {
        /// CONVENTION
        ///   Geographic: latitude/longitude in degrees
        ///   Spherical: polar (θ) and aximuthal (φ) in radians (radial distance is NOT included)
        ///   Polar: Spherical and radial distance (so: polar angle, azimuthal angle, and radial distance)
        ///   Cartesian: x, y and z
        ///     - +X axis = 90°E longitude (orient)
        ///     - -X axis = 90°W longitude (ocident)
        ///     - +Y axis = 90°N latitude (north pole)
        ///     - -Y axis = 90°S latitude (south pole)
        ///     - +Z axis = 180° longitude (antimeridian)
        ///     - -Z axis = 0° longitude (prime meridian)
        ///     - Equator lies in XZ plane (Y=0)
        ///     - Antimeridian semicircle is in YZ plane where Z>0
        ///   Barycentric: u, v, w inside a triangle with vertices ABC. Each component is how much of vertex the coordinate has
        ///                P_barycentric = (u, v, w) | u + v + w = 1, P_cartesian = uA + vB + wC
        ///
        
        /// <summary>
        /// Converts latitude/longitude to a direction vector (i.e. normalized unit vector).
        /// </summary>
        public static Double3 GeographicToDirection(double latitude, double longitude) {
            double lat = latitude * Double3.Deg2Rad;
            double lon = longitude * Double3.Deg2Rad;
            
            double cosLat = Math.Cos(lat);
            return new Double3(
                (cosLat * Math.Sin(lon)),
                Math.Sin(lat),
                -(cosLat * Math.Cos(lon))
            ).normalized;
        }
        
        public static (double lat, double lon) DirectionToGeographic(Double3 direction) {
            double lat = Math.Asin(direction.y);
            double lon = Math.Atan2(direction.x, -direction.z);
            
            return (lat * Double3.Rad2Deg, lon * Double3.Rad2Deg);
        }

        /// <summary>
        /// Computes the unit normal vector for the great circle plane containing the arc p->q.
        /// </summary>
        /// <param name="p">First point on unit sphere.</param>
        /// <param name="q">Second point on unit sphere.</param>
        /// <param name="eps">Epsilon for degeneracy check.</param>
        /// <returns>Unit normal vector, or zero vector if points are coincident or antipodal.</returns>
        public static Double3 GreatCircleNormal(Double3 p, Double3 q, double eps = 1e-12) {
            var g = Double3.Cross(p, q);
            double m = g.magnitude;
            if (m < eps) return Double3.zero;
            return g / m;
        }

        /// <summary>
        /// Attempts to find the anti-meridian intersection point for the minor arc from p to q.
        /// The anti-meridian semicircle is defined as x = 0 and z > 0.
        /// </summary>
        /// <param name="p">First endpoint on unit sphere.</param>
        /// <param name="q">Second endpoint on unit sphere.</param>
        /// <param name="pStar">Output: intersection point on anti-meridian if crossing detected.</param>
        /// <param name="eps">Epsilon for numerical tolerance.</param>
        /// <returns>True if the minor arc crosses the anti-meridian, false otherwise.</returns>
        public static bool TryMinorArcAntiMeridianIntersection(Double3 p, Double3 q, out Double3 pStar, double eps = 1e-9) {
            pStar = default;

            if ((p.x > eps && q.x > eps) || (p.x < -eps && q.x < -eps))
                return false;

            var g = GreatCircleNormal(p, q, eps);
            if (g == Double3.zero) return false;

            var s = new Double3(1f, 0f, 0f);

            var cross = Double3.Cross(s, g);
            double mc = cross.magnitude;
            if (mc < eps) return false;

            var cand = cross / mc;

            var candNeg = -cand;
            var seam = (cand.z > 0f) ? cand : candNeg;

            double a = AngleBetween(p, q);
            double a1 = AngleBetween(p, seam);
            double a2 = AngleBetween(seam, q);
            if (Math.Abs((a1 + a2) - a) > 1e-5f) return false;

            pStar = seam;
            return true;
        }

        /// <summary>
        /// Computes the angle between two unit vectors using the dot product.
        /// </summary>
        /// <param name="a">First unit vector.</param>
        /// <param name="b">Second unit vector.</param>
        /// <returns>Angle in radians.</returns>
        public static double AngleBetween(in Double3 a, in Double3 b) {
            double dot = Math.Clamp(Double3.Dot(a, b), -1f, 1f);
            return Math.Acos(dot);
        }
        

        /// <summary>
        /// Checks if a 3D point is on or very close to the antimeridian (x ≈ 0, z > 0).
        /// </summary>
        public static bool IsOnAntimeridian(Double3 point, double epsilon = 1e-6) {
            Double3 normalized = point.normalized;
            return Math.Abs(normalized.x) < epsilon && normalized.z > 0;
        }
        
        /// <summary>
        /// Builds a point on the anti-meridian semicircle for a given latitude φ.
        /// Anti-meridian at λ = 180° corresponds to x = 0, y = sin φ, z = cos φ.
        /// </summary>
        /// <param name="phiRad">Latitude in radians.</param>
        /// <returns>Unit vector on anti-meridian at the specified latitude.</returns>
        public static Double3 AntiMeridianPointFromLat(double phiRad) {
            double c = (double)Math.Cos(phiRad);
            double s = (double)Math.Sin(phiRad);
            return new Double3(0f, s, c);
        }
    }
}
