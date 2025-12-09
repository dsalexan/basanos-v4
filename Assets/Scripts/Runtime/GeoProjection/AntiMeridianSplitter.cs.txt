using System;
using System.Collections.Generic;

namespace GeoProjection {
    /// <summary>
    /// Splits geographic polygon rings at the anti-meridian (±180° longitude) into left and right sub-polygons.
    /// Supports configurable seam resolution for smooth rendering along the map boundary.
    /// </summary>
    public static class AntiMeridianSplitter {
        /// <summary>
        /// Splits a geographic ring at the anti-meridian into left and right closed rings.
        /// The input ring is a sequence of lon/lat coordinates (degrees), possibly open.
        /// The output rings are closed and ready for projection.
        /// </summary>
        /// <param name="ring">Input geographic ring (lon/lat in degrees).</param>
        /// <param name="seamResolution">Number of intermediate points to insert along seam arcs (0 = only crossing points).</param>
        /// <param name="epsDeg">Epsilon for duplicate detection and seam proximity (degrees).</param>
        /// <returns>Tuple of (left ring, right ring). Rings may be empty if no vertices fall on that side.</returns>
        public static (List<Geo> left, List<Geo> right) SplitAtAntiMeridian(IReadOnlyList<Geo> ring, int seamResolution, double epsDeg = 1e-9) {
            var leftRing = new List<Geo>(ring.Count + Math.Max(4, seamResolution));
            var rightRing = new List<Geo>(ring.Count + Math.Max(4, seamResolution));

            if (ring == null || ring.Count < 3) return (leftRing, rightRing);

            var a0 = GeoUtils.Normalize(ring[0]);
            var active = GeoUtils.DecideInitialSide(a0.LonDeg);

            double? pendingLeftLat = null;
            double? pendingRightLat = null;

            GeoUtils.EmitUnique(active == Side.Left ? leftRing : rightRing, a0, epsDeg);

            int n = ring.Count;
            for (int i = 0; i < n; i++) {
                var A = GeoUtils.Normalize(ring[i]);
                var B = GeoUtils.Normalize(ring[(i + 1) % n]);

                var (A1, B1) = GeoUtils.UnwrapTowards(A, B);

                bool hitPlus = GeoUtils.TryCrossingAt(A1, B1, +180.0, epsDeg, out double phiPlus);
                bool hitMinus = GeoUtils.TryCrossingAt(A1, B1, -180.0, epsDeg, out double phiMinus);

                if (!hitPlus && !hitMinus) {
                    GeoUtils.EmitUnique(active == Side.Left ? leftRing : rightRing, GeoUtils.Normalize(B1), epsDeg);
                    continue;
                }

                bool isRightSeam = hitPlus;
                double phiStar = isRightSeam ? phiPlus : phiMinus;
                double seamLon = isRightSeam ? +180.0 : -180.0;

                if (active == Side.Left) {
                    if (pendingLeftLat.HasValue) {
                        GeoUtils.InsertSeamArc(pendingLeftLat.Value, phiStar, -180.0, seamResolution, leftRing);
                        pendingLeftLat = null;
                    }
                    GeoUtils.EmitUnique(leftRing, new Geo(-180.0, phiStar), epsDeg);
                } else {
                    if (pendingRightLat.HasValue) {
                        GeoUtils.InsertSeamArc(pendingRightLat.Value, phiStar, +180.0, seamResolution, rightRing);
                        pendingRightLat = null;
                    }
                    GeoUtils.EmitUnique(rightRing, new Geo(+180.0, phiStar), epsDeg);
                }

                active = (active == Side.Left) ? Side.Right : Side.Left;
                double otherSeamLon = (active == Side.Right) ? +180.0 : -180.0;

                if (active == Side.Left) {
                    GeoUtils.EmitUnique(leftRing, new Geo(otherSeamLon, phiStar), epsDeg);
                    pendingLeftLat = phiStar;
                } else {
                    GeoUtils.EmitUnique(rightRing, new Geo(otherSeamLon, phiStar), epsDeg);
                    pendingRightLat = phiStar;
                }

                GeoUtils.EmitUnique(active == Side.Left ? leftRing : rightRing, GeoUtils.Normalize(B1), epsDeg);
            }

            GeoUtils.CloseRingIfNeeded(leftRing, epsDeg);
            GeoUtils.CloseRingIfNeeded(rightRing, epsDeg);

            return (leftRing, rightRing);
        }
    }
}

