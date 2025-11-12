using System;
using UnityEngine;

namespace GeoProjection {
    /// <summary>
    /// Internal utility functions for 3D spherical geometry operations.
    /// Works with unit vectors on the sphere for anti-meridian handling.
    /// </summary>
    internal static class Spherical3D {
        /// <summary>
        /// Normalizes a vector to unit length.
        /// </summary>
        /// <param name="v">Vector to normalize.</param>
        /// <returns>Unit vector, or (0,0,-1) if input is zero.</returns>
        public static Vector3 NormalizeUnit(Vector3 v) {
            float m = v.magnitude;
            if (m == 0f) return new Vector3(0, 0, -1);
            return v / m;
        }

        /// <summary>
        /// Classifies which side of the anti-meridian cut a vertex lies on by the sign of x.
        /// Right side corresponds to λ ∈ (0, π), Left side to λ ∈ (-π, 0).
        /// Points on the seam plane (x ≈ 0) are classified by z to reduce flicker.
        /// </summary>
        /// <param name="p">Point on unit sphere.</param>
        /// <param name="eps">Epsilon for seam plane proximity.</param>
        /// <returns>Side.Right if x > eps, Side.Left if x < -eps, otherwise classified by z sign.</returns>
        public static Side SideOfCut(Vector3 p, float eps = 1e-9f) {
            if (p.x > eps) return Side.Right;
            if (p.x < -eps) return Side.Left;
            return (p.z > 0f) ? Side.Right : Side.Left;
        }

        /// <summary>
        /// Computes the unit normal vector for the great circle plane containing the arc p->q.
        /// </summary>
        /// <param name="p">First point on unit sphere.</param>
        /// <param name="q">Second point on unit sphere.</param>
        /// <param name="eps">Epsilon for degeneracy check.</param>
        /// <returns>Unit normal vector, or zero vector if points are coincident or antipodal.</returns>
        public static Vector3 GreatCircleNormal(Vector3 p, Vector3 q, float eps = 1e-12f) {
            var g = Vector3.Cross(p, q);
            float m = g.magnitude;
            if (m < eps) return Vector3.zero;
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
        public static bool TryMinorArcAntiMeridianIntersection(Vector3 p, Vector3 q, out Vector3 pStar, float eps = 1e-9f) {
            pStar = default;

            if ((p.x > eps && q.x > eps) || (p.x < -eps && q.x < -eps))
                return false;

            var g = GreatCircleNormal(p, q, eps);
            if (g == Vector3.zero) return false;

            var s = new Vector3(1f, 0f, 0f);

            var cross = Vector3.Cross(s, g);
            float mc = cross.magnitude;
            if (mc < eps) return false;

            var cand = cross / mc;

            var candNeg = -cand;
            var seam = (cand.z > 0f) ? cand : candNeg;

            float a = AngleBetween(p, q);
            float a1 = AngleBetween(p, seam);
            float a2 = AngleBetween(seam, q);
            if (Mathf.Abs((a1 + a2) - a) > 1e-5f) return false;

            pStar = seam;
            return true;
        }

        /// <summary>
        /// Computes the angle between two unit vectors using the dot product.
        /// </summary>
        /// <param name="a">First unit vector.</param>
        /// <param name="b">Second unit vector.</param>
        /// <returns>Angle in radians.</returns>
        public static float AngleBetween(in Vector3 a, in Vector3 b) {
            float dot = Mathf.Clamp(Vector3.Dot(a, b), -1f, 1f);
            return Mathf.Acos(dot);
        }

        /// <summary>
        /// Extracts latitude φ in radians from a unit vector.
        /// </summary>
        /// <param name="u">Unit vector on sphere.</param>
        /// <returns>Latitude in radians.</returns>
        public static double LatRadFromUnit(Vector3 u) => Math.Asin(Mathf.Clamp(u.y, -1f, 1f));

        /// <summary>
        /// Builds a point on the anti-meridian semicircle for a given latitude φ.
        /// Anti-meridian at λ = 180° corresponds to x = 0, y = sin φ, z = cos φ.
        /// </summary>
        /// <param name="phiRad">Latitude in radians.</param>
        /// <returns>Unit vector on anti-meridian at the specified latitude.</returns>
        public static Vector3 AntiMeridianPointFromLat(double phiRad) {
            float c = (float)Math.Cos(phiRad);
            float s = (float)Math.Sin(phiRad);
            return new Vector3(0f, s, c);
        }
    }
}

