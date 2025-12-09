using System.Collections.Generic;
using UnityEngine;

namespace GeoProjection {
    /// <summary>
    /// Convenience utilities for splitting 3D unit-vector rings at the anti-meridian and projecting to 2D.
    /// </summary>
    public static class SplitAndProject3D {
        /// <summary>
        /// Splits a 3D unit-vector ring at the anti-meridian and projects both resulting rings to Mollweide 2D coordinates.
        /// </summary>
        /// <param name="ring3D">Input 3D ring of unit vectors on the sphere.</param>
        /// <param name="seamResolution">Number of intermediate points along seam arcs.</param>
        /// <param name="eps">Epsilon for duplicate detection.</param>
        /// <returns>Tuple of (left2D, right2D) projected vertex lists ready for rendering.</returns>
        public static (List<Vector2> left, List<Vector2> right) SplitAndProjectMollweide3D(IReadOnlyList<Vector3> ring3D, int seamResolution, float eps = 1e-9f) {
            var (L3, R3) = AntiMeridianSplitter3D.SplitAtAntiMeridian3D(ring3D, seamResolution, eps);
            var L2 = new List<Vector2>(L3.Count);
            var R2 = new List<Vector2>(R3.Count);
            foreach (var p in L3) L2.Add(MollweideProjector3D.ProjectUnit(p));
            foreach (var p in R3) R2.Add(MollweideProjector3D.ProjectUnit(p));
            return (L2, R2);
        }
    }
}

