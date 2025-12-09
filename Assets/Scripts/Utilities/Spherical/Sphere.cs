using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Utilities.Mathematics;
using UnityEngine.UIElements;

namespace Basanos.Utilities.Spherical {
    /// <summary>
    /// Spherical geometry operations and coordinate conversions.
    /// All geometry methods operate on unit vectors (points on the unit sphere).
    /// </summary>
    /// <remarks>
    /// CONVENTION:
    ///   Geographic: Longitude (λ) – how far around the sphere (east–west)  [-π, π]
    ///               Latitude (φ) – how far up or down (north–south)        [-π/2, π/2]
    ///   Spherical: polar (θ) and azimuthal (φ) in radians (radial distance is NOT included)
    ///   UV: u = (lon + Mathf.PI) / (2f * Mathf.PI); // 0..1 around equator
    ///       v = (lat + Mathf.PI/2f) / Mathf.PI;     // 0..1 from south to north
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
    /// </remarks>
    public static class Sphere {
        #region Constants

        const double ε = 1e-9;  // Epsilon for duplicate detection
        private const double ε2 = ε * ε;
        const double SQRT2 = 1.4142135623730951;
        const double TWO_SQRT2 = 2.8284271247461903;
        const double PI2 = System.Math.PI * 2.0;
        const double PI = System.Math.PI;
        const double HALF_PI = System.Math.PI / 2.0;

        #endregion
        
        #region Coordinate Conversions

        /// <summary>
        /// Converts latitude/longitude (in degrees) to a direction vector (normalized unit vector).
        /// </summary>
        /// <param name="latitude">Latitude in degrees [-90, 90].</param>
        /// <param name="longitude">Longitude in degrees [-180, 180].</param>
        /// <returns>Unit vector pointing to the geographic location.</returns>
        public static Double3 FromGeographic(double latitude, double longitude) {
            double lat = latitude * Double3.Deg2Rad;
            double lon = longitude * Double3.Deg2Rad;

            double cosLat = Math.Cos(lat);
            return new Double3(
                cosLat * Math.Sin(lon),
                Math.Sin(lat),
                -(cosLat * Math.Cos(lon))
            ).normalized;
        }

        /// <summary>
        /// Converts a direction vector to latitude/longitude in degrees.
        /// </summary>
        /// <param name="direction">Unit vector on the sphere (assumes normalized vector).</param>
        /// <returns>Tuple of (latitude, longitude) in degrees.</returns>
        public static (double longitude, double latitude) ToGeographic(Double3 direction) {
            double lat = Math.Asin(direction.y);
            double lon = Math.Atan2(direction.x, -direction.z);

            return (lon * Double3.Rad2Deg, lat * Double3.Rad2Deg);
        }

        #endregion
        
        #region Angles
        
        /// <summary>
        /// Computes the angle between two unit vectors using the dot product.
        /// </summary>
        /// <param name="a">First unit vector.</param>
        /// <param name="b">Second unit vector.</param>
        /// <returns>Angle in radians.</returns>
        public static double AngleBetween(Double3 a, Double3 b) {
            double dot = Math.Clamp(Double3.Dot(a, b), -1f, 1f);
            return Math.Acos(dot);
        }
        
        #endregion

        #region Great Circle

        /// <summary>
        /// Computes the unit normal vector for the great circle plane containing the arc p→q.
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
        /// Computes the angle (in radians) between two unit vectors using the dot product.
        /// </summary>
        /// <param name="a">First unit vector.</param>
        /// <param name="b">Second unit vector.</param>
        /// <returns>Angle in radians.</returns>
        public static double AngleBetween(in Double3 a, in Double3 b) {
            double dot = Math.Clamp(Double3.Dot(a, b), -1d, 1d);
            return Math.Acos(dot);
        }

        #endregion
        
        #region Antimeridian
        
        /// <summary>
        /// Checks if a 3D point is on or very close to the anti-meridian (x ≈ 0, z > 0).
        /// </summary>
        /// <param name="cartesian">Point to check (will be normalized internally).</param>
        /// <returns>True if point lies on the anti-meridian semicircle.</returns>
        public static bool IsOnAntimeridian(Double3 cartesian) {
            Double3 normalized = cartesian.normalized;
            return Math.Abs(normalized.x) < ε && normalized.z > 0;
        }
        
        /// <summary>
        /// Classifies which side of the anti-meridian cut a vertex lies on by the sign of x.
        /// Right side corresponds to λ ∈ (0, π), Left side to λ ∈ (-π, 0).
        /// Points on the seam plane (x ≈ 0) are classified by z to reduce flicker.
        /// </summary>
        /// <param name="cartesian">Point on unit sphere.</param>
        /// <returns>Side.Right if x > eps, Side.Left if x &lt; -eps, otherwise classified by z sign.</returns>
        public static Side SideOfCut(Double3 cartesian) {
            if (cartesian.x > ε) return Side.Right;
            if (cartesian.x < -ε) return Side.Left;
            return (cartesian.z > 0d) ? Side.Right : Side.Left;
        }
        
        public struct AntimeridianCrossingData {
            public bool IsEdge; // edge crosses antimeridian (not single vertex on antimeridian)
            public int[] Vertices;

            public int GetVertex(int index) {
                if (index > Vertices.Length) return -1;
                return Vertices[index];
            }
        }
        
        /// <summary>
        /// Checks if polygon crosses antimeridian and distinguishes between:
        /// - Colinear: edge/vertices on antimeridian but polygon on one side (no split needed)
        /// - Divides: polygon has vertices on both sides (requires splitting)
        /// </summary>
        public static bool CrossesAntimeridian(List<Double3> polygon, out AntimeridianCrossingData crossingData) {
            int numberOfVertices = 0;
            // indicates the edge (vertex A -> vertex B) that crosses the antimeridian
            crossingData = new AntimeridianCrossingData() {
                IsEdge = true, // starts expecting an edge
                Vertices = new int[2]
            }; 

            // Track which sides have vertices NOT on the antimeridian
            bool hasLeftSideVertex = false;   // x < 0 side
            bool hasRightSideVertex = false;  // x > 0 side

            for (int i = 0; i < polygon.Count; i++) {
                int j = (i + 1) % polygon.Count;

                var A = polygon[i];
                var B = polygon[j];

                // Track which sides have actual vertices (not just on the antimeridian)
                if (!Sphere.IsOnAntimeridian(A) && A.z > 0) {
                    if (Sphere.SideOfCut(A) == Side.Left) hasLeftSideVertex = true;
                    else hasRightSideVertex = true;
                }

                if (numberOfVertices == 2) continue;

                if (Sphere.IsOnAntimeridian(A)) {
                    crossingData.IsEdge = false; // exact match ON the antimeridian, not an crossing edge
                    crossingData.Vertices[numberOfVertices++] = i;
                    continue;
                }

                if (Sphere.IsOnAntimeridian(B)) continue; // skip, let it check again next iteration

                // z < 0 === prime meridian
                Side sideA = A.z > 0 ? Sphere.SideOfCut(A) : Side.Unknown;
                Side sideB = B.z > 0 ? Sphere.SideOfCut(B) : Side.Unknown;

                if (sideA != Side.Unknown && sideB != Side.Unknown && sideA != sideB) {
                    crossingData.IsEdge = true; // not on antimeridian line, so we are in crossing edge territory
                    crossingData.Vertices[numberOfVertices++] = i;
                }
            }

            // Only return true if:
            // 1. We found crossing data (edges or vertices on antimeridian)
            // 2. AND the polygon has vertices on BOTH sides (truly divides)
            // If vertices are only on one side, it's just colinear - no split needed
            bool hasCrossingData = numberOfVertices == 2;
            bool trulyDivides = hasLeftSideVertex && hasRightSideVertex;

            return hasCrossingData && trulyDivides;
        }
        
        /// <summary>
        /// Attempts to find the anti-meridian intersection point for the minor arc from p to q.
        /// The anti-meridian semicircle is defined as x = 0 and z > 0.
        /// </summary>
        /// <param name="p">First endpoint on unit sphere.</param>
        /// <param name="q">Second endpoint on unit sphere.</param>
        /// <param name="pStar">Output: intersection point on anti-meridian if crossing detected.</param>
        /// <returns>True if the minor arc crosses the anti-meridian, false otherwise.</returns>
        public static bool TryMinorArcAntiMeridianIntersection(Double3 p, Double3 q, out Double3 pStar) {
            pStar = default;

            // Quick reject: both points on same side of YZ plane
            if ((p.x > ε && q.x > ε) || (p.x < -ε && q.x < -ε))
                return false;

            var g = Sphere.GreatCircleNormal(p, q, ε);
            if (g == Double3.zero) return false;

            // Anti-meridian plane normal is (1, 0, 0)
            var s = new Double3(1d, 0d, 0d);

            // Intersection of two great circles: cross product of their normals
            var cross = Double3.Cross(s, g);
            double mc = cross.magnitude;
            if (mc < ε) return false;

            var cand = cross / mc;

            // Pick the candidate on the anti-meridian (z > 0)
            var seam = (cand.z > 0d) ? cand : -cand;

            // Verify seam lies on the minor arc (sum of sub-arcs equals total arc)
            double a = Sphere.AngleBetween(p, q);
            double a1 = Sphere.AngleBetween(p, seam);
            double a2 = Sphere.AngleBetween(seam, q);
            if (Math.Abs((a1 + a2) - a) > 1e-5d) return false;

            pStar = seam;
            return true;
        }
        
        public record SidedPolygon {
            public Side Side;
            public List<int> Vertices;
            public int SeamIndex; // stores the index of the seam point in the list?

            public SidedPolygon(Side side) {
                Side = side; 
                Vertices = new ();
                SeamIndex = -1;
            }
            
            /// <summary>
            /// Register current vertex as seam;
            /// </summary>
            public void Register() => SeamIndex = SeamIndex == -1 ? Vertices.Count : SeamIndex;

            /// <summary>
            /// Add vertex to the list
            /// </summary>
            /// <param name="point"></param>
            public void Add(int specialVertexIndex) => Vertices.Add(specialVertexIndex);

            public void AddSeam(int specialVertexIndex) {
                Register();
                Add(specialVertexIndex);
            }
        }

        public static (SidedPolygon left, SidedPolygon right, List<Double3> seams) SplitPolygonAtAntimeridian(List<Double3> polygon, AntimeridianCrossingData crossingData, int seamResolution) {
            var left = new SidedPolygon(Side.Left);
            var right = new SidedPolygon(Side.Right);
            
            var seams = new List<Double3>();
            
            SidedPolygon GetSide(Side side) => side == Side.Left ? left : right;

            var crossingDataIndex = 0;
            var currentSide = GetSide(Sphere.SideOfCut(polygon[0])); // start with first point's side
            for (int i = 0; i < polygon.Count; i++) {
                int j = (i + 1) % polygon.Count;

                var A = polygon[i];
                var B = polygon[j];

                // 2. Use crossing data (pre-computed) to check if current point crosses the antimeridian
                if (i != crossingData.GetVertex(crossingDataIndex)) {
                    currentSide.Add(i + 1); // NOTE: we offset vertices by 1 to accomodate seams list
                    continue;
                }
                
                // 3. Vertex is extactly AT antimeridian, add it to both sides
                if (!crossingData.IsEdge) {
                    currentSide.Add(i + 1);
                    currentSide = currentSide.Side == Side.Left ? GetSide(Side.Right) : GetSide(Side.Left);
                    currentSide.Add(i + 1);
                    
                    // jump to B point side ???
                    currentSide = GetSide(Sphere.SideOfCut(B));
                }
                // 4. Edge AB crosses antimeridian, add [A, seam] to current side and [seam, B] to next side
                else {
                    if (!Sphere.TryMinorArcAntiMeridianIntersection(A, B, out var seamPoint)) throw new Exception("Failed to calculate intersection");
                    
                    seams.Add(seamPoint); // index seam point
                    int seamPointIndex = seams.Count * -1; // special indexing
                    
                    // (this side)
                    currentSide.Add(i + 1); // A
                    currentSide.AddSeam(seamPointIndex); // seam
                    
                    // (other side)
                    currentSide = currentSide.Side == Side.Left ? GetSide(Side.Right) : GetSide(Side.Left);
                    currentSide.AddSeam(seamPointIndex);
                    // NOTE: We don't really add B here, we let the next loop handle that
                }
                
                crossingDataIndex++;
            }
            
            // 5. Detect hemisphere by checking average Y coordinate
            double avgY = 0;
            for (int i = 0; i < polygon.Count; i++) avgY += polygon[i].y;
            avgY /= polygon.Count;
            bool isNorthHemisphere = avgY > 0;

            return (left, right, seams);
        }

        // public record Hemisphere {
        //     public Side Side;
        //     public List<Double3> Points;
        //     public Double3? Pending; // NOTE: Used to compute intermediary points for seam arcs
        //
        //     public Hemisphere(Side side, int capacity) {
        //         Side = side; 
        //         Points = new (capacity);
        //         Pending = null;
        //     }
        //
        //     /// <summary>
        //     /// Add point to list, checking for duplicate points.
        //     /// </summary>
        //     /// <param name="point"></param>
        //     public void Add(Double3 point) {
        //         if (Points.Count > 1) {
        //             var last = Points[^1];
        //             if ((last - point).sqrMagnitude < ε2) return;
        //         }
        //         
        //         Points.Add(point);
        //     }
        //
        //     /// <summary>
        //     /// Close ring??
        //     /// </summary>
        //     public void Close() {
        //         if (Points.Count <= 2) return;
        //         
        //         var first = Points[0];
        //         var last = Points[^1];
        //         
        //         if ((first - last).sqrMagnitude > ε2) Points.Add(first);
        //     }
        // }
        //
        // /// <summary>
        // /// Splits a 3D cartesian unit-vector ring at the anti-meridian into left and right closed rings.
        // /// The input ring is a sequence of Double3 points on the unit sphere, possibly open.
        // /// The output rings are closed and ready for projection.
        // /// </summary>
        // /// <param name="ring">Input ring of 3D unit vectors on the sphere.</param>
        // /// <param name="seamResolution">Number of intermediate points to insert along seam arcs (0 = only crossing points).</param>
        // /// <returns>Tuple of (left ring, right ring). Rings may be empty if no vertices fall on that side.</returns>
        // public static (List<Double3> left, List<Double3> right) SplitRingAtAntimeridian(IReadOnlyList<Double3> ring, int seamResolution) {
        //     // 1. Prepare sides
        //     int N = ring.Count;
        //     int C = N + Math.Max(4, seamResolution);
        //     
        //     var left = new Hemisphere(Side.Left, C);
        //     var right = new Hemisphere(Side.Right, C);
        //
        //     Hemisphere GetHemisphere(Side side) => side == Side.Left ? left : right;
        //     
        //     var u = ring.ToArray();
        //     var active = GetHemisphere(SideOfCut(u[0]));
        //
        //     for (int i = 0; i < N; i++) {
        //         var A = u[i];
        //         var B = u[(i + 1) % N];
        //
        //         // 2. If arc DOES NOT crosses the anti-meridian, add point to active side
        //         if (!TryMinorArcAntiMeridianIntersection(A, B, out var seamPoint)) {
        //             active.Add(seamPoint);
        //             continue;
        //         }
        //         
        //         // 3. Add antimeridian seam point to active side
        //         double phiStar = Geographic.GetLatitude(seamPoint);
        //         if (active.Pending.HasValue) {
        //             // TODO: Add intermediary points for seamResolution
        //             active.Pending = null;
        //         }
        //         active.Add(seamPoint);
        //         
        //         // 4. Change sides (and also add antimeridian seam point there)
        //         active = active.Side == Side.Left ? GetHemisphere(Side.Right) : GetHemisphere(Side.Left);
        //         active.Add(seamPoint);
        //         active.Pending = seamPoint;
        //         
        //     }
        //     
        //     // 5. Close side rings
        //     left.Close();
        //     right.Close();
        //     
        //     return (left.Points, right.Points);
        // }
        
        #endregion
    }
}

