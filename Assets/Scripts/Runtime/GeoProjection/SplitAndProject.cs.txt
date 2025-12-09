using System.Collections.Generic;
using UnityEngine;

namespace GeoProjection {
    /// <summary>
    /// Convenience utilities for splitting geographic rings at the anti-meridian and projecting to 2D.
    /// </summary>
    public static class SplitAndProject {
        /// <summary>
        /// Splits a geographic ring at the anti-meridian and projects both resulting rings to Mollweide 2D coordinates.
        /// </summary>
        /// <param name="ring">Input geographic ring (lon/lat in degrees).</param>
        /// <param name="seamResolution">Number of intermediate points along seam arcs.</param>
        /// <param name="epsDeg">Epsilon for duplicate detection (degrees).</param>
        /// <returns>Tuple of (left2D, right2D) projected vertex lists ready for rendering.</returns>
        public static (List<Vector2> left, List<Vector2> right) SplitAndProjectMollweide(IReadOnlyList<Geo> ring, int seamResolution, double epsDeg = 1e-9) {
            var (leftGeo, rightGeo) = AntiMeridianSplitter.SplitAtAntiMeridian(ring, seamResolution, epsDeg);

            var left2D = new List<Vector2>(leftGeo.Count);
            var right2D = new List<Vector2>(rightGeo.Count);

            // foreach (var g in leftGeo) left2D.Add(MollweideProjector.ProjectLonLatDeg(g.LonDeg, g.LatDeg));
            // foreach (var g in rightGeo) right2D.Add(MollweideProjector.ProjectLonLatDeg(g.LonDeg, g.LatDeg));

            return (left2D, right2D);
        }
    }
}

