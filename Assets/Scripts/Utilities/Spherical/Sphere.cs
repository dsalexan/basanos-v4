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
    ///   UV: u = (lon + Math.PI) / (2f * Math.PI); // 0..1 around equator
    ///       v = (lat + Math.PI/2f) / Math.PI;     // 0..1 from south to north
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
        const double Ε = 1d - 1e-9;  // Epsilon for duplicate detection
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
        /// <param name="ε">Epsilon for degeneracy check.</param>
        /// <returns>Unit normal vector, or zero vector if points are coincident or antipodal.</returns>
        public static Double3 GreatCircleNormal(Double3 p, Double3 q, double ε = 1e-12) {
            var g = Double3.Cross(p, q);
            double m = g.magnitude;
            if (m < ε) return Double3.zero;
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
        
        /// <summary>
        /// Checks if a 3D point is on or very close to the anti-meridian (x ≈ 0, z > 0).
        /// </summary>
        /// <param name="cartesian">Point to check (will be normalized internally).</param>
        /// <returns>True if point lies on the anti-meridian semicircle.</returns>
        public static bool IsOnPole(Double3 A) {
            if ((A - Double3.up).sqrMagnitude < ε2) return true;
            if ((A - Double3.down).sqrMagnitude < ε2) return true;

            return false;
        }
        
        /// <summary>
        /// Returns true if the shortest great-circle arc between a and b
        /// crosses either pole defined by poleAxis (i.e. +poleAxis or -poleAxis)
        /// on the unit sphere.
        ///
        /// Assumes a, b, poleAxis are directions from the origin
        /// (any length; they will be normalized).
        /// </summary>
        public static bool CrossesPole(Double3 a, Double3 b) {
            Double3 A = a.normalized;
            Double3 B = b.normalized;

            // Great-circle plane normal
            Double3 normal = Double3.Cross(A, B);
            // Degenerate: A and B almost parallel or antipodal
            if (normal.sqrMagnitude < ε2) return false;

            Double3 planeNormal = normal.normalized;

            // Two poles on Y-axis
            Double3[] poles = { Double3.up, Double3.down };
            foreach (var pole in poles) {
                // 1) Endpoint is effectively at the pole? -> crossing
                if ((A - pole).sqrMagnitude < ε2) return true;
                if ((B - pole).sqrMagnitude < ε2) return true;

                // 2) Is this pole on the great-circle plane?
                double planeDot = Double3.Dot(planeNormal, pole);
                if (Math.Abs(planeDot) > ε) continue; // this pole not on this great circle

                // 3) Check if the pole lies on the *shortest arc* A-B
                double dAB = AngleBetween(A, B);
                double dAP = AngleBetween(A, pole);
                double dPB = AngleBetween(pole, B);

                if (Math.Abs((dAP + dPB) - dAB) < ε) return true;
            }

            return false;
        }
        
        /// <summary>
        /// Attempts to find if the minor arc from p to q passes through a pole (north or south).
        /// Poles are on the Y axis: north = (0,1,0), south = (0,-1,0).
        /// </summary>
        /// <param name="p">First endpoint on unit sphere.</param>
        /// <param name="q">Second endpoint on unit sphere.</param>
        /// <param name="intersectionAtPole">Output: the pole (north or south) if the arc crosses it.</param>
        /// <returns>True if the minor arc passes through a pole, false otherwise.</returns>
        public static bool TryMinorArcPoleIntersection(Double3 p, Double3 q, out Double3 intersectionAtPole) {
            intersectionAtPole = default;

            // Great circle normal N = p × q
            // For the great circle to pass through poles (Y axis), N.y must be ≈ 0
            var g = GreatCircleNormal(p, q, ε);
            if (g == Double3.zero) return false;

            // If N.y is not near zero, great circle doesn't pass through poles
            if (Math.Abs(g.y) > ε) return false;

            // Great circle is a meridian (passes through both poles)
            // Check which pole (if any) lies on the minor arc
            double arcAngle = AngleBetween(p, q);

            // Check north pole
            double a1n = AngleBetween(p, Double3.up);
            double a2n = AngleBetween(Double3.up, q);
            if (Math.Abs((a1n + a2n) - arcAngle) < 1e-5d) {
                intersectionAtPole = Double3.up;
                return true;
            }

            // Check south pole
            double a1s = AngleBetween(p, Double3.down);
            double a2s = AngleBetween(Double3.down, q);
            if (Math.Abs((a1s + a2s) - arcAngle) < 1e-5d) {
                intersectionAtPole = Double3.down;
                return true;
            }

            return false;
        }

        #endregion

        #region Small Circle

        /// <summary>
        /// Generates points along a small circle on the unit sphere.
        /// A small circle is the set of all points at a constant angular distance from a center point.
        /// </summary>
        /// <param name="centerDir">Center direction as a unit vector on the sphere.</param>
        /// <param name="angularRadius">Angular radius in radians.</param>
        /// <param name="sampleCount">Number of points to generate around the circle.</param>
        /// <returns>List of unit vectors representing points on the small circle.</returns>
        public static List<Double3> GenerateSmallCircle(Double3 centerDir, double angularRadius, int sampleCount) {
            if (sampleCount < 3) sampleCount = 3;

            var points = new List<Double3>(sampleCount);
            Double3 center = centerDir.normalized;

            if (angularRadius <= 0) {
                points.Add(center);
                return points;
            }

            if (angularRadius > PI) angularRadius = PI;

            // Construct orthonormal tangent basis at center
            Double3 reference = Math.Abs(center.y) < 0.9 ? Double3.up : Double3.forward;

            Double3 tangent = Double3.Cross(reference, center);
            if (tangent.sqrMagnitude < 1e-12) tangent = Double3.Cross(Double3.forward, center);
            tangent = tangent.normalized;

            Double3 bitangent = Double3.Cross(center, tangent).normalized;

            double cosAlpha = Math.Cos(angularRadius);
            double sinAlpha = Math.Sin(angularRadius);

            // P(t) = center * cos(α) + (tangent * cos(t) + bitangent * sin(t)) * sin(α)
            for (int i = 0; i < sampleCount; i++) {
                double t = (PI2 * i) / sampleCount;
                Double3 offset = (tangent * Math.Cos(t) + bitangent * Math.Sin(t)) * sinAlpha;
                Double3 point = center * cosAlpha + offset;
                points.Add(point.normalized);
            }

            return points;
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
        /// Returns true if the shortest great-circle arc between a and b
        /// crosses the antimeridian (longitude ±π) on a Y-up unit sphere.
        ///
        /// a and b can have any length; they are normalized internally.
        /// This uses longitudes derived from (x, z).
        /// </summary>
        public static bool SegmentCrossesAntimeridian(Double3 a, Double3 b) {
            // Normalize to unit sphere
            var A = a.normalized;
            var B = b.normalized;

            // Quick check: if any endpoint already lies on the half-meridian, we say it "crosses".
            // bool aOnMeridian = Math.Abs(A.x) <= ε && A.z >= -ε; 
            // bool bOnMeridian = Math.Abs(B.x) <= ε && B.z >= -ε;
            bool aOnMeridian = Sphere.IsOnAntimeridian(A);
            bool bOnMeridian = Sphere.IsOnAntimeridian(B);
            if (aOnMeridian || bOnMeridian) return false;

            // Great-circle plane normal for arc A-B
            Double3 n = Double3.Cross(A, B);
            double nSqr = n.sqrMagnitude;
            if (nSqr <= ε2) {
                // A and B are almost identical or antipodal: arc is degenerate/ambiguous.
                // With endpoints not on the meridian, we treat as "no crossing".
                return false;
            }

            // Plane normal of the meridian x = 0 is just +X
            Double3 m = Double3.right;

            // Direction of intersection line of the two planes
            Double3 l = Double3.Cross(n, m);
            double lSqr = l.sqrMagnitude;
            if (lSqr <= ε2) {
                // Planes are nearly parallel or coincident.
                // If the whole great circle lies in x=0, we already caught endpoints above;
                // otherwise, there is no unique intersection.
                return false;
            }

            // Intersection direction -> candidate point on the unit sphere
            Double3 P = l.normalized;

            // We want the half with z <= 0 (back side). Flip if necessary.
            if (P.z < 0f) P = -P;

            // Ensure P is actually on x=0 (meridian) within tolerance
            if (Math.Abs(P.x) > 1e-4f) return false;

            // Ensure it is on the chosen half (z <= 0)
            if (P.z < -ε) return false;

            // Now check whether P lies on the *minor* great-circle arc from A to B.
            // Using spherical distances (angles) and the fact that for points on the
            // shortest path: angle(AP) + angle(PB) == angle(AB).
            double dotAB = Math.Clamp(Double3.Dot(A, B), -1f, 1f);
            double dotAP = Math.Clamp(Double3.Dot(A, P), -1f, 1f);
            double dotPB = Math.Clamp(Double3.Dot(P, B), -1f, 1f);

            double angleAB = Math.Acos(dotAB);
            double angleAP = Math.Acos(dotAP);
            double anglePB = Math.Acos(dotPB);

            // If the point is between A and B along the minor arc, AP + PB ~= AB.
            const double angleEps = 1e-4f;
            bool onMinorArc = Math.Abs((angleAP + anglePB) - angleAB) <= angleEps;

            return onMinorArc;
        }
        
        /// <summary>
        /// Classifies which side of the anti-meridian cut a vertex lies on by the sign of x.
        /// Right side corresponds to λ ∈ (0, π), Left side to λ ∈ (-π, 0).
        /// Points on the seam plane (x ≈ 0) are classified by z to reduce flicker.
        /// </summary>
        /// <param name="cartesian">Point on unit sphere.</param>
        /// <returns>Side.Right if x > ε, Side.Left if x &lt; -ε, otherwise classified by z sign.</returns>
        public static Side SideOfCut(Double3 cartesian) {
            return cartesian.x > ε ? Side.Right : cartesian.x < -ε ? Side.Left : Side.Centre;
            // if (cartesian.x > ε) return Side.Right;
            // if (cartesian.x < -ε) return Side.Left;
            // return (cartesian.z > 0d) ? Side.Right : Side.Left;
        }

        public enum AntimeridianElementType {
            Vertex,
            Edge,
        }

        public struct AntimeridianCrossing {
            public AntimeridianElementType Type;
            public int Index;
        }
        
        /// <summary>
        /// Checks if polygon crosses antimeridian and distinguishes between:
        /// - Colinear: edge/vertices on antimeridian but polygon on one side (no split needed)
        /// - Divides: polygon has vertices on both sides (requires splitting)
        /// </summary>
        public static bool CrossesAntimeridian(List<Double3> polygon, out List<AntimeridianCrossing> crossing) {
            // indicates the edge (vertex A -> vertex B) that crosses the antimeridian
            crossing = new List<AntimeridianCrossing>();

            for (int i = 0; i < polygon.Count; i++) {
                var A = polygon[i];
                
                // 1. First check if vertex is AT antimeridian
                if (Sphere.IsOnAntimeridian(A)) {
                    crossing.Add(new AntimeridianCrossing() {
                        Type = AntimeridianElementType.Vertex,
                        Index = i
                    });
                    
                    continue;
                }
                
                // 2. Edge check — is B at the other side?
                int j = (i + 1) % polygon.Count;
                var B = polygon[j];
                
                // z > 0 is the antimeridian-facing hemisphere; only that half can
                // cross the projected Mollweide cut.
                var sideA = A.z > 0 ? Sphere.SideOfCut(A) : Side.Centre;
                var sideB = B.z > 0 ? Sphere.SideOfCut(B) : Side.Centre;
                
                if (sideA != Side.Centre && sideB != Side.Centre && sideA != sideB) {
                    crossing.Add(new AntimeridianCrossing() {
                        Type = AntimeridianElementType.Edge,
                        Index = i
                    });
                }
            }

            // if only a single element (vertex or edge) is on the antimeridian, we don't need to split'
            if (crossing.Count < 2) return false;
            
            // A polygon can legitimately touch or cross the Mollweide cut more than
            // twice, especially for high-resolution border bands and contour loops.
            // SplitShape handles multiple cut points. A single existing
            // antimeridian contour segment between adjacent vertices is not a split
            // only when the rest of the polygon remains on one side of the cut.
            bool isSingleAntimeridianEdge =
                crossing.Count == 2 &&
                crossing[0].Type == AntimeridianElementType.Vertex &&
                crossing[1].Type == AntimeridianElementType.Vertex &&
                AreAdjacentPolygonVertices(crossing[0].Index, crossing[1].Index, polygon.Count) &&
                !HasVerticesOnBothAntimeridianSides(polygon);
            if (isSingleAntimeridianEdge) return false;

            return true;
        }

        static bool HasVerticesOnBothAntimeridianSides(List<Double3> polygon) {
            bool hasLeft = false;
            bool hasRight = false;

            for (int i = 0; i < polygon.Count; i++) {
                Double3 point = polygon[i];
                if (Sphere.IsOnAntimeridian(point) || point.z <= 0d) {
                    continue;
                }

                Side side = Sphere.SideOfCut(point);
                hasLeft |= side == Side.Left;
                hasRight |= side == Side.Right;

                if (hasLeft && hasRight) {
                    return true;
                }
            }

            return false;
        }

        static bool AreAdjacentPolygonVertices(int firstIndex, int secondIndex, int vertexCount) {
            if (vertexCount <= 1) return false;

            int distance = Math.Abs(firstIndex - secondIndex);
            return distance == 1 || distance == vertexCount - 1;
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
            // Using 1e-5d tolerance to handle grazing angles near poles (matches TryMinorArcPoleIntersection)
            double a = Sphere.AngleBetween(p, q);
            double a1 = Sphere.AngleBetween(p, seam);
            double a2 = Sphere.AngleBetween(seam, q);
            if (Math.Abs((a1 + a2) - a) > 1e-5d) return false;

            pStar = seam;
            return true;
        }
        
        public struct Segment {
            // vertex address
            public bool IsSeam;
            public int Index;
            //
            public bool isCutPoint;
        }
        
        public static bool SplitShape(List<Double3> originalShape, out List<Double3> seams, out List<List<Segment>> shapes) {
            const int seamResolution = 1;

            seams = new List<Double3>();
            // shape.Count > 1  === segment
            // shape.Count == 1 === cut point

            bool isLoop = true;
            
            // 1. Cut original shape
            int N = originalShape.Count;
            
            var segmentsAndCutPoints = new List<List<Segment>>();
            List<Segment> currentSegment = new List<Segment>();
            for (int i = 0; i < N; i++) {
                var A = originalShape[i];
                
                // 1. Check if vertex is at some relevant landmark
                bool isAtPole = Sphere.IsOnPole(A);
                bool isAtAntimeridian = Sphere.IsOnAntimeridian(A);

                if (isAtPole || isAtAntimeridian) {
                    if (currentSegment.Count > 0) segmentsAndCutPoints.Add(currentSegment); // store previous segment
                    segmentsAndCutPoints.Add(new List<Segment>() { new () { IsSeam = false, Index = i, isCutPoint = true } }); // cut point
                    currentSegment = new List<Segment>(); // start new segment (empty as of now)
                    
                    isLoop = false;
                    
                    continue;
                }
                
                // 2. Check if edge crosses some relevant landmark
                int j = (i + 1) % N;
                var B = originalShape[j];

                bool crossesPole = CrossesPole(A, B);
                bool crossesAntimeridian = SegmentCrossesAntimeridian(A, B);

                if (crossesPole || crossesAntimeridian) {
                    // create new seam at intersection point
                    Double3 seamPoint;
                    if (crossesPole) {
                        if (!Sphere.TryMinorArcPoleIntersection(A, B, out seamPoint)) throw new Exception("Failed to calculate intersection at poles");
                    } else {
                        if (!Sphere.TryMinorArcAntiMeridianIntersection(A, B, out seamPoint)) {
                            // Keep feature meshes stable when the broad crossing detector and
                            // intersection solver disagree on a near-seam great-circle segment.
                            currentSegment.Add(new () { IsSeam = false, Index = i });
                            continue;
                        }
                    }
                    seams.Add(seamPoint);
                    
                    currentSegment.Add(new () { IsSeam = false, Index = i }); // add A to segment
                    
                    segmentsAndCutPoints.Add(currentSegment); // store segment (we will make a new one)
                    segmentsAndCutPoints.Add(new List<Segment>() { new () { IsSeam = true, Index = seams.Count - 1, isCutPoint = true} }); // cut point
                    
                    currentSegment = new List<Segment>(); // start new segment (let next loop handle B point)

                    isLoop = false;
                    
                    continue;
                }
                
                // 3. Just add point to current shape
                currentSegment.Add(new () { IsSeam = false, Index = i }); // add A to segment
            }
            
            // 4. Add last segment if it exists
            if (currentSegment.Count > 0) {
                // segment closes with last original point
                var last = currentSegment[^1];
                bool isLast = !last.IsSeam && last.Index == originalShape.Count - 1 && !last.isCutPoint;
                
                // segment starts with first original point
                bool isFirst = segmentsAndCutPoints.Count > 0 && (!segmentsAndCutPoints[0][0].IsSeam && segmentsAndCutPoints[0][0].Index == 0 && !segmentsAndCutPoints[0][0].isCutPoint);
                
                // merge segment into first shape for continuity
                if (isLast && isFirst) {
                    for (int j = currentSegment.Count - 1; j >= 0; j--) segmentsAndCutPoints[0].Insert(0, currentSegment[j]);
                } else {
                    segmentsAndCutPoints.Add(currentSegment);
                }
            }
            
            // 5. Compute shapes from segments and cut points
            var _segmentsAndCutPoints = new List<List<Segment>>(segmentsAndCutPoints);
            for (int i = 0; i < segmentsAndCutPoints.Count; i++) {
                var segment = segmentsAndCutPoints[i];
                if (segment.Count > 1 || !segment[0].isCutPoint) continue;

                var cutPoint = segment[0];
                
                // if adjacent segment IS NOT a cut point, add cut point to it
                var previousSegment = segmentsAndCutPoints[(i - 1 + segmentsAndCutPoints.Count) % segmentsAndCutPoints.Count];
                if (previousSegment.Count > 1 || !previousSegment[0].isCutPoint) {
                    previousSegment.Add(cutPoint);
                }
                
                var nextSegment = segmentsAndCutPoints[(i + 1) % segmentsAndCutPoints.Count];
                if (nextSegment.Count > 1 || !nextSegment[0].isCutPoint) {
                    nextSegment.Insert(0, cutPoint);
                }
            }
            
            // 6. Copy to shapes
            shapes = new List<List<Segment>>();
            for (int i = 0; i < segmentsAndCutPoints.Count; i++) {
                var segment = segmentsAndCutPoints[i];
                if (segment.Count == 1 && segment[0].isCutPoint) continue;
                
                shapes.Add(segment);
            }

            return isLoop;
        }
        
        #endregion
        
        #region Random

        public static Double3 RandomPointOnSphere(double θ, double φ) {
            // rng.NextDouble()
            double theta = θ * 2.0 * Math.PI;
            double phi = Math.Acos(1f - 2f * φ);
            
            double cx = Math.Sin(phi) * Math.Cos(theta);
            double cy = Math.Sin(phi) * Math.Sin(theta);
            double cz = Math.Cos(phi);
            
            return new Double3(cx, cy, cz);
        }
        
        #endregion
    }
}
