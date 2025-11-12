using System;
using UnityEngine;

namespace GeoProjection {
    /// <summary>
    /// Implements Mollweide equal-area projection for 3D unit vectors.
    /// Converts cartesian coordinates to lon/lat, then applies standard Mollweide formulas.
    /// </summary>
    public static class MollweideProjector3D {
        const double SQRT2 = 1.4142135623730951;
        const double TWO_SQRT2 = 2.8284271247461903;
        const double PI = Math.PI;
        const double HALF_PI = Math.PI / 2.0;

        /// <summary>
        /// Numerically solves for θ given latitude φ using Newton-Raphson iteration.
        /// Equation: 2θ + sin 2θ = π sin φ.
        /// </summary>
        /// <param name="phi">Latitude in radians.</param>
        /// <returns>Auxiliary angle θ in radians.</returns>
        static double SolveTheta(double phi) {
            // if (Math.Abs(Math.Abs(phi) - HALF_PI) < 1e-12)
            //     return Math.CopySign(HALF_PI, phi);

            double s = Math.Sin(phi);
            double theta = phi;
            for (int i = 0; i < 12; i++) {
                double f = 2.0 * theta + Math.Sin(2.0 * theta) - PI * s;
                double fp = 2.0 + 2.0 * Math.Cos(2.0 * theta);
                double d = f / fp;
                theta -= d;
                if (Math.Abs(d) < 1e-12) break;
            }
            return theta;
        }

        /// <summary>
        /// Projects a 3D unit vector to 2D Mollweide coordinates.
        /// Extracts lon/lat from cartesian, then applies Mollweide projection.
        /// </summary>
        /// <param name="u">Unit vector on the sphere.</param>
        /// <returns>Projected 2D point in Mollweide space.</returns>
        public static Vector2 ProjectUnit(Vector3 u) {
            return ProjectUnit(u, null);
        }

        /// <summary>
        /// Projects a 3D unit vector to 2D Mollweide coordinates with optional longitude override.
        /// Extracts lon/lat from cartesian, then applies Mollweide projection.
        /// </summary>
        /// <param name="u">Unit vector on the sphere.</param>
        /// <param name="forceLongitude">Optional longitude in radians [-π, π]. If provided, overrides the calculated longitude for ambiguous points on the antimeridian.</param>
        /// <returns>Projected 2D point in Mollweide space.</returns>
        public static Vector2 ProjectUnit(Vector3 u, double? forceLongitude) {
            double phi = Math.Asin(Mathf.Clamp(u.y, -1f, 1f));
            double lam = forceLongitude ?? Math.Atan2(u.x, -u.z);

            const double EPS = 1e-12;
            if (lam > Math.PI - EPS) lam = Math.PI - EPS;
            if (lam < -Math.PI + EPS) lam = -Math.PI + EPS;

            double theta = SolveTheta(phi);
            float x = (float)((TWO_SQRT2 / PI) * lam * Math.Cos(theta));
            float y = (float)(SQRT2 * Math.Sin(theta));
            return new Vector2(x, y);
        }
    }
}

