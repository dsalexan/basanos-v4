using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Utilities.Spherical {
    /// <summary>
    /// Represents which side of the anti-meridian a polygon segment belongs to.
    /// Left corresponds to λ=-180° side, Right corresponds to λ=+180° side.
    /// </summary>
    public enum Side {
        Centre,
        Left,
        Right
    }

    /// <summary>
    /// Utility functions for geographic coordinate manipulation and anti-meridian handling.
    /// Geographic coordinates use tuples: (double longitude, double latitude) in degrees.
    /// ALWAYS IN DEGREES. Angles are radians. Geographic coordinates are in degrees.
    /// </summary>
    public static class Geographic {
        #region Constants

        const double ε = 1e-9;  // Epsilon for duplicate detection
        const double SQRT2 = 1.4142135623730951;
        const double TWO_SQRT2 = 2.8284271247461903;
        const double PI2 = System.Math.PI * 2.0;
        const double PI = System.Math.PI;
        const double HALF_PI = System.Math.PI / 2.0;

        #endregion
        
        #region Coordinate Conversions

        /// <summary>
        /// Extracts latitude φ in radians from a unit vector.
        /// </summary>
        /// <param name="u">Unit vector on sphere.</param>
        /// <returns>Latitude in radians [-π/2, π/2].</returns>
        public static double GetLatitude(Double3 u) => Math.Asin(Math.Clamp(u.y, -1d, 1d));

        public static List<(double latitude, double longitude)> ProjectPolyline(IEnumerable<Double3> cartesian) {
            double Repeat(double t, double length) {
                return Math.Clamp(t - Math.Floor(t / length) * length, 0.0d, length);
            }

            int WrapIndex(int index, int count) {
                int wrapped = index % count;
                return wrapped < 0 ? wrapped + count : wrapped;
            }
            
            var geographic = cartesian.Select(position => {
                // var projected = Mollweide.Project(position, new () { Longitude = quadrant });
                double latitude = Math.Asin(Math.Clamp(position.y, -1f, 1f)); // Latitude φ (radians), Y-up: y = sin(φ)
                double longitude = Math.Atan2(position.z, position.x); // Longitude λ in [-π, π], using XZ-plane
                longitude += Math.PI / 2d; // Shift by central meridian: we want "centralMeridian" to appear at λ' = 0
                longitude = Repeat((longitude + Math.PI), (2 * Math.PI)) - Math.PI; // Normalize back to [-π, π] to avoid huge values

                return (latitude, longitude);
            }).ToList();
            
            // Adjust antimeridian points based on LOCAL context (neighboring points).
            // This allows shapes that span both hemispheres to work correctly.
            for (int j = 0; j < geographic.Count; j++) {
                var (latitude, longitude) = geographic[j];
                
                bool nearAntimeridian = Math.Abs(Math.Abs(longitude) - Math.PI) < 1e-9;
                if (!nearAntimeridian) continue;
                
                // Find local hemisphere sign based on neighbors (check up to 3 in each direction, interleaved)
                int localSign = 0;
                for (int k = 1; k <= 3 && localSign == 0; k++) {
                    // Check previous neighbor at distance k
                    int prev = WrapIndex(j - k, geographic.Count);
                    var (_, prevLambda) = geographic[prev];
                    if (Math.Abs(Math.Abs(prevLambda) - Math.PI) >= 1e-9) {
                        localSign = prevLambda > 0 ? +1 : -1;
                        break;
                    }
                    
                    // Check next neighbor at distance k
                    int next = WrapIndex(j + k, geographic.Count);
                    var (_, nextLambda) = geographic[next];
                    if (Math.Abs(Math.Abs(nextLambda) - Math.PI) >= 1e-9) {
                        localSign = nextLambda > 0 ? +1 : -1;
                        break;
                    }
                }
                
                // Fallback if all checked neighbors are also on antimeridian
                if (localSign == 0) localSign = +1;
                
                // Nudge into the local hemisphere
                geographic[j] = (latitude, localSign * (Math.PI - 1e-9));
            }

            return geographic;
        }
        
        #endregion
        
        #region Longitude Normalization

        /// <summary>
        /// Normalizes longitude to the range [-180, 180).
        /// </summary>
        /// <param name="longitude">Longitude in degrees.</param>
        /// <returns>Normalized longitude in degrees.</returns>
        public static double NormalizeLongitude(double longitude) {
            longitude %= 360.0;
            if (longitude < -180.0) longitude += 360.0;
            if (longitude >= 180.0) longitude -= 360.0;
            return longitude;
        }

        /// <summary>
        /// Normalizes a geographic coordinate by wrapping longitude to [-180, 180).
        /// </summary>
        /// <param name="longitude">Longitude in degrees.</param>
        /// <param name="latitude">Latitude in degrees.</param>
        /// <returns>Normalized geographic coordinate (longitude, latitude).</returns>
        public static (double longitude, double latitude) Normalize(double longitude, double latitude) => (NormalizeLongitude(longitude), latitude);

        /// <summary>
        /// Unwraps B's longitude relative to A so the segment A->B takes the shortest path (|Δλ| ≤ 180°).
        /// </summary>
        /// <param name="longitudeA">Longitude of first point.</param>
        /// <param name="latitudeA">Latitude of first point.</param>
        /// <param name="longitudeB">Longitude of second point.</param>
        /// <param name="latitudeB">Latitude of second point.</param>
        /// <returns>Tuple of unwrapped coordinates.</returns>
        public static ((double longitude, double latitude) A, (double longitude, double latitude) B) UnwrapTowards(double longitudeA, double latitudeA, double longitudeB, double latitudeB) {
            var lon1 = NormalizeLongitude(longitudeA);
            var lon2 = NormalizeLongitude(longitudeB);
            var d = lon2 - lon1;
            if (d > 180.0) lon2 -= 360.0;
            else if (d < -180.0) lon2 += 360.0;
            return ((lon1, latitudeA), (lon2, latitudeB));
        }

        #endregion

        #region Anti-Meridian

        /// <summary>
        /// Decides which side of the anti-meridian to start emitting vertices into.
        /// Any consistent rule is acceptable; here we use longitude sign.
        /// </summary>
        /// <param name="longitude">Longitude in degrees.</param>
        /// <returns>Side.Right if longitude >= 0, otherwise Side.Left.</returns>
        public static Side DecideInitialSide(double longitude) => NormalizeLongitude(longitude) >= 0.0 ? Side.Right : Side.Left;

        // /// <summary>
        // /// Classifies which side of the anti-meridian cut a vertex lies on by the sign of x.
        // /// Right side corresponds to λ ∈ (0, π), Left side to λ ∈ (-π, 0).
        // /// Points on the seam plane (x ≈ 0) are classified by z to reduce flicker.
        // /// </summary>
        // /// <param name="cartesian">Point on unit sphere.</param>
        // /// <returns>Side.Right if x > eps, Side.Left if x &lt; -eps, otherwise classified by z sign.</returns>
        // public static Side SideOfCut(Double3 cartesian) {
        //     if (cartesian.x > ε) return Side.Right;
        //     if (cartesian.x < -ε) return Side.Left;
        //     return (cartesian.z > 0d) ? Side.Right : Side.Left;
        // }
        //
        // /// <summary>
        // /// Checks if a 3D point is on or very close to the anti-meridian (x ≈ 0, z > 0).
        // /// </summary>
        // /// <param name="cartesian">Point to check (will be normalized internally).</param>
        // /// <returns>True if point lies on the anti-meridian semicircle.</returns>
        // public static bool IsOnAntimeridian(Double3 cartesian) {
        //     Double3 normalized = cartesian.normalized;
        //     return Math.Abs(normalized.x) < ε && normalized.z > 0;
        // }
        //
        // /// <summary>
        // /// Attempts to find the anti-meridian intersection point for the minor arc from p to q.
        // /// The anti-meridian semicircle is defined as x = 0 and z > 0.
        // /// </summary>
        // /// <param name="p">First endpoint on unit sphere.</param>
        // /// <param name="q">Second endpoint on unit sphere.</param>
        // /// <param name="pStar">Output: intersection point on anti-meridian if crossing detected.</param>
        // /// <returns>True if the minor arc crosses the anti-meridian, false otherwise.</returns>
        // public static bool TryMinorArcAntiMeridianIntersection(Double3 p, Double3 q, out Double3 pStar) {
        //     pStar = default;
        //
        //     // Quick reject: both points on same side of YZ plane
        //     if ((p.x > ε && q.x > ε) || (p.x < -ε && q.x < -ε))
        //         return false;
        //
        //     var g = Sphere.GreatCircleNormal(p, q, ε);
        //     if (g == Double3.zero) return false;
        //
        //     // Anti-meridian plane normal is (1, 0, 0)
        //     var s = new Double3(1d, 0d, 0d);
        //
        //     // Intersection of two great circles: cross product of their normals
        //     var cross = Double3.Cross(s, g);
        //     double mc = cross.magnitude;
        //     if (mc < ε) return false;
        //
        //     var cand = cross / mc;
        //
        //     // Pick the candidate on the anti-meridian (z > 0)
        //     var seam = (cand.z > 0d) ? cand : -cand;
        //
        //     // Verify seam lies on the minor arc (sum of sub-arcs equals total arc)
        //     double a = Sphere.AngleBetween(p, q);
        //     double a1 = Sphere.AngleBetween(p, seam);
        //     double a2 = Sphere.AngleBetween(seam, q);
        //     if (Math.Abs((a1 + a2) - a) > 1e-5d) return false;
        //
        //     pStar = seam;
        //     return true;
        // }

        /// <summary>
        /// Builds a point on the anti-meridian semicircle for a given latitude φ.
        /// Anti-meridian at λ = 180° corresponds to x = 0, y = sin(φ), z = cos(φ).
        /// </summary>
        /// <param name="latitudeInRadians">Latitude in radians.</param>
        /// <returns>Unit vector on anti-meridian at the specified latitude.</returns>
        public static Double3 GetAntiMeridianPoint(double latitudeInRadians) {
            double c = Math.Cos(latitudeInRadians);
            double s = Math.Sin(latitudeInRadians);
            return new Double3(0d, s, c);
        }

        #endregion

        #region Crossing Detection

        /// <summary>
        /// Checks if the segment A->B crosses the specified seam longitude (±180°) in the unwrapped frame.
        /// </summary>
        /// <param name="longitudeA">Longitude of first point (unwrapped).</param>
        /// <param name="latitudeA">Latitude of first point.</param>
        /// <param name="longitudeB">Longitude of second point (unwrapped).</param>
        /// <param name="latitudeB">Latitude of second point.</param>
        /// <param name="seamLongitude">Seam longitude to test against (typically ±180°).</param>
        /// <param name="epsilon">Epsilon for numerical tolerance.</param>
        /// <param name="latitudeAtCross">Output: latitude at the crossing point.</param>
        /// <returns>True if the segment crosses the seam, false otherwise.</returns>
        public static bool TryCrossingAt(double longitudeA, double latitudeA, double longitudeB, double latitudeB, double seamLongitude, double epsilon, out double latitudeAtCross) {
            latitudeAtCross = 0.0;
            var denom = longitudeB - longitudeA;
            if (Math.Abs(denom) < epsilon) return false;
            var t = (seamLongitude - longitudeA) / denom;
            if (t <= 0.0 || t >= 1.0) return false;
            latitudeAtCross = latitudeA + t * (latitudeB - latitudeA);
            return true;
        }

        #endregion

        #region List Operations

        /// <summary>
        /// Appends a geographic coordinate to the list if it is not a duplicate of the last point (within epsilon).
        /// </summary>
        /// <param name="list">List to append to.</param>
        /// <param name="longitude">Longitude in degrees.</param>
        /// <param name="latitude">Latitude in degrees.</param>
        public static void EmitUnique(List<(double longitude, double latitude)> list, double longitude, double latitude) {
            if (list.Count == 0) {
                list.Add((longitude, latitude));
                return;
            }
            var last = list[list.Count - 1];
            if (Math.Abs(last.longitude - longitude) < ε && Math.Abs(last.latitude - latitude) < ε) return;
            list.Add((longitude, latitude));
        }

        /// <summary>
        /// Closes a geographic ring by appending the first point if the ring is not already closed (within epsilon).
        /// </summary>
        /// <param name="list">List representing the ring.</param>
        /// <param name="epsilon">Epsilon for closure detection.</param>
        public static void CloseRingIfNeeded(List<(double longitude, double latitude)> list, double epsilon) {
            if (list.Count <= 2) return;
            var first = list[0];
            var last = list[list.Count - 1];
            if (Math.Abs(first.longitude - last.longitude) > epsilon || Math.Abs(first.latitude - last.latitude) > epsilon)
                list.Add(first);
        }

        /// <summary>
        /// Inserts intermediate seam arc sample points between two latitudes on a fixed seam longitude.
        /// Linear interpolation is used for latitude.
        /// </summary>
        /// <param name="latitudeA">Starting latitude (degrees).</param>
        /// <param name="latitudeB">Ending latitude (degrees).</param>
        /// <param name="seamLongitude">Seam longitude (typically ±180°).</param>
        /// <param name="seamResolution">Number of segments to divide the arc into.</param>
        /// <param name="into">List to insert points into.</param>
        public static void InsertSeamArc(double latitudeA, double latitudeB, double seamLongitude, int seamResolution, List<(double longitude, double latitude)> into) {
            if (seamResolution <= 1) return;
            for (int k = 1; k <= seamResolution - 1; k++) {
                double u = (double)k / seamResolution;
                double latitude = (1.0 - u) * latitudeA + u * latitudeB;
                into.Add((seamLongitude, latitude));
            }
        }

        #endregion
    }
}
