using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeoProjection {
    /// <summary>
    /// Splits 3D cartesian unit-vector polygon rings at the anti-meridian (y = 0, x < 0).
    /// Supports configurable seam resolution for smooth rendering along the map boundary.
    /// </summary>
    public static class AntiMeridianSplitter3D {
        /// <summary>
        /// Splits a 3D cartesian unit-vector ring at the anti-meridian into left and right closed rings.
        /// The input ring is a sequence of Vector3 points on the unit sphere, possibly open.
        /// The output rings are closed and ready for projection.
        /// </summary>
        /// <param name="ring">Input ring of 3D unit vectors on the sphere.</param>
        /// <param name="seamResolution">Number of intermediate points to insert along seam arcs (0 = only crossing points).</param>
        /// <param name="eps">Epsilon for duplicate detection and numerical tolerance.</param>
        /// <returns>Tuple of (left ring, right ring). Rings may be empty if no vertices fall on that side.</returns>
        public static (List<Vector3> left, List<Vector3> right) SplitAtAntiMeridian3D(IReadOnlyList<Vector3> ring, int seamResolution, float eps = 1e-9f) {
            var left = new List<Vector3>(ring.Count + Math.Max(4, seamResolution));
            var right = new List<Vector3>(ring.Count + Math.Max(4, seamResolution));
            if (ring == null || ring.Count < 3) return (left, right);

            var n = ring.Count;
            var u = new Vector3[n];
            for (int i = 0; i < n; i++) u[i] = Spherical3D.NormalizeUnit(ring[i]);

            Side active = Spherical3D.SideOfCut(u[0], eps);
            EmitUnique(active == Side.Left ? left : right, u[0], eps);

            double? pendingLeftLat = null;
            double? pendingRightLat = null;

            for (int i = 0; i < n; i++) {
                var A = u[i];
                var B = u[(i + 1) % n];

                if (!Spherical3D.TryMinorArcAntiMeridianIntersection(A, B, out var seamPoint, eps)) {
                    EmitUnique(active == Side.Left ? left : right, B, eps);
                    continue;
                }

                double phiStar = Spherical3D.LatRadFromUnit(seamPoint);

                if (active == Side.Left) {
                    if (pendingLeftLat.HasValue) {
                        InsertSeamArcOnAntiMeridian(pendingLeftLat.Value, phiStar, seamResolution, left);
                        pendingLeftLat = null;
                    }
                    EmitUnique(left, seamPoint, eps);
                } else {
                    if (pendingRightLat.HasValue) {
                        InsertSeamArcOnAntiMeridian(pendingRightLat.Value, phiStar, seamResolution, right);
                        pendingRightLat = null;
                    }
                    EmitUnique(right, seamPoint, eps);
                }

                active = (active == Side.Left) ? Side.Right : Side.Left;

                if (active == Side.Left) {
                    EmitUnique(left, seamPoint, eps);
                    pendingLeftLat = phiStar;
                } else {
                    EmitUnique(right, seamPoint, eps);
                    pendingRightLat = phiStar;
                }

                EmitUnique(active == Side.Left ? left : right, B, eps);
            }

            CloseRingIfNeeded(left, eps);
            CloseRingIfNeeded(right, eps);
            return (left, right);
        }

        /// <summary>
        /// Inserts intermediate seam points on the anti-meridian semicircle between two latitudes.
        /// Uses linear interpolation in latitude.
        /// </summary>
        /// <param name="phiA">Starting latitude in radians.</param>
        /// <param name="phiB">Ending latitude in radians.</param>
        /// <param name="seamResolution">Number of segments to divide the arc into.</param>
        /// <param name="into">List to insert points into.</param>
        static void InsertSeamArcOnAntiMeridian(double phiA, double phiB, int seamResolution, List<Vector3> into) {
            if (seamResolution <= 1) return;
            for (int k = 1; k <= seamResolution - 1; k++) {
                double u = (double)k / seamResolution;
                double phi = (1.0 - u) * phiA + u * phiB;
                into.Add(Spherical3D.AntiMeridianPointFromLat(phi));
            }
        }

        /// <summary>
        /// Appends a 3D point to the list if it is not a duplicate of the last point (within epsilon).
        /// Uses squared distance to avoid sqrt.
        /// </summary>
        /// <param name="list">List to append to.</param>
        /// <param name="p">Point to add.</param>
        /// <param name="eps">Epsilon for duplicate detection.</param>
        static void EmitUnique(List<Vector3> list, Vector3 p, float eps) {
            if (list.Count == 0) {
                list.Add(p);
                return;
            }
            var last = list[list.Count - 1];
            if ((last - p).sqrMagnitude < eps * eps) return;
            list.Add(p);
        }

        /// <summary>
        /// Closes a 3D ring by appending the first point if the ring is not already closed (within epsilon).
        /// </summary>
        /// <param name="list">List representing the ring.</param>
        /// <param name="eps">Epsilon for closure detection.</param>
        static void CloseRingIfNeeded(List<Vector3> list, float eps) {
            if (list.Count <= 2) return;
            var first = list[0];
            var last = list[list.Count - 1];
            if ((first - last).sqrMagnitude > eps * eps) list.Add(first);
        }
    }
}

