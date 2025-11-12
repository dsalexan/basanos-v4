using System;
using System.Collections.Generic;

namespace GeoProjection {
    /// <summary>
    /// Utility functions for geographic coordinate manipulation and anti-meridian handling.
    /// </summary>
    internal static class GeoUtils {
        /// <summary>
        /// Normalizes longitude to the range [-180, 180).
        /// </summary>
        /// <param name="lonDeg">Longitude in degrees.</param>
        /// <returns>Normalized longitude in degrees.</returns>
        public static double NormalizeLon(double lonDeg) {
            lonDeg %= 360.0;
            if (lonDeg < -180.0) lonDeg += 360.0;
            if (lonDeg >= 180.0) lonDeg -= 360.0;
            return lonDeg;
        }

        /// <summary>
        /// Normalizes a geographic coordinate by wrapping longitude to [-180, 180).
        /// </summary>
        /// <param name="g">Geographic coordinate to normalize.</param>
        /// <returns>Normalized geographic coordinate.</returns>
        public static Geo Normalize(Geo g) => new Geo(NormalizeLon(g.LonDeg), g.LatDeg);

        /// <summary>
        /// Unwraps B's longitude relative to A so the segment A->B takes the shortest path (|Δλ| ≤ 180°).
        /// </summary>
        /// <param name="A">First geographic coordinate.</param>
        /// <param name="B">Second geographic coordinate.</param>
        /// <returns>Tuple of unwrapped coordinates (A1, B1).</returns>
        public static (Geo A1, Geo B1) UnwrapTowards(Geo A, Geo B) {
            var lon1 = NormalizeLon(A.LonDeg);
            var lon2 = NormalizeLon(B.LonDeg);
            var d = lon2 - lon1;
            if (d > 180.0) lon2 -= 360.0;
            else if (d < -180.0) lon2 += 360.0;
            return (new Geo(lon1, A.LatDeg), new Geo(lon2, B.LatDeg));
        }

        /// <summary>
        /// Decides which side of the anti-meridian to start emitting vertices into.
        /// Any consistent rule is acceptable; here we use longitude sign.
        /// </summary>
        /// <param name="lonDeg">Longitude in degrees.</param>
        /// <returns>Side.Right if longitude >= 0, otherwise Side.Left.</returns>
        public static Side DecideInitialSide(double lonDeg) => NormalizeLon(lonDeg) >= 0.0 ? Side.Right : Side.Left;

        /// <summary>
        /// Checks if the segment A1->B1 crosses the specified seam longitude (±180°) in the unwrapped frame.
        /// </summary>
        /// <param name="A1">First point (unwrapped).</param>
        /// <param name="B1">Second point (unwrapped).</param>
        /// <param name="seamLonDeg">Seam longitude to test against (typically ±180°).</param>
        /// <param name="epsDeg">Epsilon for numerical tolerance.</param>
        /// <param name="latAtCross">Output: latitude at the crossing point.</param>
        /// <returns>True if the segment crosses the seam, false otherwise.</returns>
        public static bool TryCrossingAt(Geo A1, Geo B1, double seamLonDeg, double epsDeg, out double latAtCross) {
            latAtCross = 0.0;
            var denom = (B1.LonDeg - A1.LonDeg);
            if (Math.Abs(denom) < epsDeg) return false;
            var t = (seamLonDeg - A1.LonDeg) / denom;
            if (t <= 0.0 || t >= 1.0) return false;
            latAtCross = A1.LatDeg + t * (B1.LatDeg - A1.LatDeg);
            return true;
        }

        /// <summary>
        /// Appends a geographic coordinate to the list if it is not a duplicate of the last point (within epsilon).
        /// </summary>
        /// <param name="list">List to append to.</param>
        /// <param name="g">Geographic coordinate to add.</param>
        /// <param name="epsDeg">Epsilon for duplicate detection.</param>
        public static void EmitUnique(List<Geo> list, Geo g, double epsDeg) {
            if (list.Count == 0) {
                list.Add(g);
                return;
            }
            var last = list[list.Count - 1];
            if (Math.Abs(last.LonDeg - g.LonDeg) < epsDeg && Math.Abs(last.LatDeg - g.LatDeg) < epsDeg) return;
            list.Add(g);
        }

        /// <summary>
        /// Closes a geographic ring by appending the first point if the ring is not already closed (within epsilon).
        /// </summary>
        /// <param name="list">List representing the ring.</param>
        /// <param name="epsDeg">Epsilon for closure detection.</param>
        public static void CloseRingIfNeeded(List<Geo> list, double epsDeg) {
            if (list.Count <= 2) return;
            var first = list[0];
            var last = list[list.Count - 1];
            if (Math.Abs(first.LonDeg - last.LonDeg) > epsDeg || Math.Abs(first.LatDeg - last.LatDeg) > epsDeg)
                list.Add(first);
        }

        /// <summary>
        /// Inserts intermediate seam arc sample points between two latitudes on a fixed seam longitude.
        /// Linear interpolation is used for latitude.
        /// </summary>
        /// <param name="phiA">Starting latitude (degrees).</param>
        /// <param name="phiB">Ending latitude (degrees).</param>
        /// <param name="seamLonDeg">Seam longitude (typically ±180°).</param>
        /// <param name="seamResolution">Number of segments to divide the arc into.</param>
        /// <param name="into">List to insert points into.</param>
        public static void InsertSeamArc(double phiA, double phiB, double seamLonDeg, int seamResolution, List<Geo> into) {
            if (seamResolution <= 1) return;
            for (int k = 1; k <= seamResolution - 1; k++) {
                double u = (double)k / seamResolution;
                double phi = (1.0 - u) * phiA + u * phiB;
                into.Add(new Geo(seamLonDeg, phi));
            }
        }
    }
}

