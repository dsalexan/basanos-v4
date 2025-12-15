using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Configuration options for mesh subdivision.
    /// </summary>
    public sealed class SubdivisionOptions {
        /// <summary>
        /// Number of uniform midpoint subdivision steps to apply after hull (0..N).
        /// </summary>
        public int iterations = 0;

        /// <summary>
        /// If greater than 0, subdivide only edges longer than this (measured on the sphere chord, not arc).
        /// </summary>
        public float maxEdgeLength = 0f;

        /// <summary>
        /// If true, deduplicate vertices after each iteration (by direction hash) to keep mesh size in check.
        /// </summary>
        public bool deduplicate = true;

        /// <summary>
        /// If true and generateUV=true, rebuild/repair UVs each iteration (including seam duplication).
        /// </summary>
        public bool rebuildUVsEachIter = false;
    }

    /// <summary>
    /// Builds spherical triangle meshes from points using 3D convex hull (QuickHull) with optional subdivision.
    /// </summary>
    public static class SphericalMeshBuilder {
        const float DefaultEps = 1e-6f;
        const float DirectionHashEps = 1e-5f;

        #region Utilities
        //
        // /// <summary>
        // /// Projects a point onto the sphere surface.
        // /// </summary>
        // /// <param name="p">The point to project.</param>
        // /// <param name="center">Center of the sphere.</param>
        // /// <param name="radius">Radius of the sphere.</param>
        // /// <returns>The projected point on the sphere surface.</returns>
        // public static Vector3 ProjectToSphere(Vector3 p, Vector3 center, float radius) {
        //     var dir = p - center;
        //     if (dir.sqrMagnitude < 1e-12f)
        //         dir = UnityEngine.Random.onUnitSphere;
        //     return center + dir.normalized * radius;
        // }

        /// <summary>
        /// Converts a normalized direction vector to spherical UV coordinates.
        /// </summary>
        /// <param name="dir">Normalized direction vector.</param>
        /// <returns>UV coordinates where U is longitude [0,1] and V is latitude [0,1].</returns>
        public static Vector2 LonLatToUV(Vector3 dir) {
            float lon = Mathf.Atan2(dir.z, dir.x); // [-PI, PI]
            float lat = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)); // [-PI/2, PI/2]
            float u = (lon + Mathf.PI) / (2f * Mathf.PI);
            float v = (lat + Mathf.PI * 0.5f) / Mathf.PI;
            return new Vector2(u, v);
        }

        /// <summary>
        /// Computes a hash key for direction-based deduplication.
        /// </summary>
        static (int, int, int) GetDirectionHash(Vector3 dir, float eps) {
            var normalized = dir.normalized;
            int x = Mathf.RoundToInt(normalized.x / eps);
            int y = Mathf.RoundToInt(normalized.y / eps);
            int z = Mathf.RoundToInt(normalized.z / eps);
            return (x, y, z);
        }

        /// <summary>
        /// Deduplicates vertices by direction hash and remaps triangle indices.
        /// </summary>
        static void DeduplicateByDirection(List<Vector3> vertices, List<int> triangles, Vector3 center, float eps = DirectionHashEps) {
            var hashToIndex = new Dictionary<(int, int, int), int>();
            var oldToNew = new int[vertices.Count];
            var newVertices = new List<Vector3>();

            for (int i = 0; i < vertices.Count; i++) {
                var dir = vertices[i] - center;
                var hash = GetDirectionHash(dir, eps);

                if (hashToIndex.TryGetValue(hash, out int existing)) {
                    oldToNew[i] = existing;
                } else {
                    int newIndex = newVertices.Count;
                    hashToIndex[hash] = newIndex;
                    oldToNew[i] = newIndex;
                    newVertices.Add(vertices[i]);
                }
            }

            // Remap triangles
            for (int i = 0; i < triangles.Count; i++)
                triangles[i] = oldToNew[triangles[i]];

            // Replace vertices
            vertices.Clear();
            vertices.AddRange(newVertices);
        }

        #endregion

        #region QuickHull3D

        /// <summary>
        /// 3D Convex Hull implementation using QuickHull algorithm.
        /// </summary>
        static class QuickHull3D {
            struct Face {
                public int a, b, c;
                public Vector3 normal;
                public float d;
                public List<int> outside;
                public bool deleted;

                public float DistanceTo(Vector3 p) => Vector3.Dot(normal, p) + d;
            }

            struct Edge : IEquatable<Edge> {
                public int u, v;

                public Edge(int u, int v) {
                    this.u = u;
                    this.v = v;
                }

                public Edge Reversed => new Edge(v, u);

                public bool Equals(Edge other) => u == other.u && v == other.v;
                public override bool Equals(object obj) => obj is Edge e && Equals(e);
                public override int GetHashCode() => u * 73856093 ^ v * 19349663;
            }

            /// <summary>
            /// Builds a 3D convex hull from the given points.
            /// </summary>
            /// <param name="pts">List of points to compute hull from.</param>
            /// <param name="center">Center point for outward orientation.</param>
            /// <param name="eps">Epsilon for distance comparisons.</param>
            /// <returns>List of triangle indices (triplets) with outward winding.</returns>
            public static List<int> Build(IList<Vector3> pts, Vector3 center, float eps = DefaultEps) {
                int n = pts.Count;
                if (n < 4)
                    return BuildDegenerateFallback(pts, center);

                // Find initial tetrahedron from extreme points
                int[] extremes = FindExtremePoints(pts);
                int[] tetra = FindInitialTetrahedron(pts, extremes, eps);

                if (tetra == null)
                    return BuildDegenerateFallback(pts, center);

                var faces = new List<Face>();
                var usedPoints = new HashSet<int>(tetra);

                // Create initial 4 faces of tetrahedron
                int a = tetra[0], b = tetra[1], c = tetra[2], d = tetra[3];
                faces.Add(CreateFace(pts, a, b, c, center));
                faces.Add(CreateFace(pts, a, c, d, center));
                faces.Add(CreateFace(pts, a, d, b, center));
                faces.Add(CreateFace(pts, b, d, c, center));

                // Assign remaining points to faces
                for (int i = 0; i < n; i++) {
                    if (usedPoints.Contains(i)) continue;
                    AssignPointToFaces(pts[i], i, faces, eps);
                }

                // Iteratively add points
                while (true) {
                    // Find face with farthest outside point
                    int bestFace = -1;
                    int bestPoint = -1;
                    float bestDist = 0f;

                    for (int f = 0; f < faces.Count; f++) {
                        if (faces[f].deleted || faces[f].outside == null || faces[f].outside.Count == 0)
                            continue;

                        foreach (int pi in faces[f].outside) {
                            float dist = faces[f].DistanceTo(pts[pi]);
                            if (dist > bestDist) {
                                bestDist = dist;
                                bestPoint = pi;
                                bestFace = f;
                            }
                        }
                    }

                    if (bestPoint < 0)
                        break; // No more points to add

                    Vector3 eyePoint = pts[bestPoint];

                    // Find all visible faces from eye point
                    var visible = new List<int>();
                    for (int f = 0; f < faces.Count; f++) {
                        if (!faces[f].deleted && faces[f].DistanceTo(eyePoint) > eps)
                            visible.Add(f);
                    }

                    // Find horizon edges
                    var horizon = FindHorizon(faces, visible);

                    // Collect orphaned points from visible faces
                    var orphans = new List<int>();
                    foreach (int f in visible) {
                        if (faces[f].outside != null) {
                            foreach (int pi in faces[f].outside) {
                                if (pi != bestPoint)
                                    orphans.Add(pi);
                            }
                        }
                        // Mark face as deleted
                        var face = faces[f];
                        face.deleted = true;
                        face.outside = null;
                        faces[f] = face;
                    }

                    // Create new faces from horizon to eye point
                    int newFaceStart = faces.Count;
                    foreach (var edge in horizon)
                        faces.Add(CreateFace(pts, edge.u, edge.v, bestPoint, center));

                    // Reassign orphaned points
                    foreach (int pi in orphans) {
                        for (int f = newFaceStart; f < faces.Count; f++) {
                            if (faces[f].DistanceTo(pts[pi]) > eps) {
                                var face = faces[f];
                                if (face.outside == null)
                                    face.outside = new List<int>();
                                face.outside.Add(pi);
                                faces[f] = face;
                                break;
                            }
                        }
                    }
                }

                // Collect triangles from non-deleted faces
                var result = new List<int>();
                foreach (var face in faces) {
                    if (!face.deleted) {
                        result.Add(face.a);
                        result.Add(face.b);
                        result.Add(face.c);
                    }
                }

                return result;
            }

            /// <summary>
            /// Finds extreme points (min/max on each axis).
            /// </summary>
            static int[] FindExtremePoints(IList<Vector3> pts) {
                int minX = 0, maxX = 0, minY = 0, maxY = 0, minZ = 0, maxZ = 0;

                for (int i = 1; i < pts.Count; i++) {
                    if (pts[i].x < pts[minX].x) minX = i;
                    if (pts[i].x > pts[maxX].x) maxX = i;
                    if (pts[i].y < pts[minY].y) minY = i;
                    if (pts[i].y > pts[maxY].y) maxY = i;
                    if (pts[i].z < pts[minZ].z) minZ = i;
                    if (pts[i].z > pts[maxZ].z) maxZ = i;
                }

                return new[] { minX, maxX, minY, maxY, minZ, maxZ };
            }

            /// <summary>
            /// Finds 4 non-coplanar points for initial tetrahedron.
            /// </summary>
            static int[] FindInitialTetrahedron(IList<Vector3> pts, int[] extremes, float eps) {
                // Find two most distant points
                int p0 = -1, p1 = -1;
                float maxDist = 0f;

                for (int i = 0; i < extremes.Length; i++) {
                    for (int j = i + 1; j < extremes.Length; j++) {
                        float dist = (pts[extremes[i]] - pts[extremes[j]]).sqrMagnitude;
                        if (dist > maxDist) {
                            maxDist = dist;
                            p0 = extremes[i];
                            p1 = extremes[j];
                        }
                    }
                }

                if (maxDist < eps * eps) return null;

                // Find point farthest from line p0-p1
                Vector3 lineDir = (pts[p1] - pts[p0]).normalized;
                int p2 = -1;
                float maxLineDist = 0f;

                for (int i = 0; i < pts.Count; i++) {
                    if (i == p0 || i == p1) continue;
                    Vector3 toPoint = pts[i] - pts[p0];
                    float proj = Vector3.Dot(toPoint, lineDir);
                    Vector3 closest = pts[p0] + lineDir * proj;
                    float dist = (pts[i] - closest).sqrMagnitude;
                    if (dist > maxLineDist) {
                        maxLineDist = dist;
                        p2 = i;
                    }
                }

                if (p2 < 0 || maxLineDist < eps * eps) return null;

                // Find point farthest from plane p0-p1-p2
                Vector3 planeNormal = Vector3.Cross(pts[p1] - pts[p0], pts[p2] - pts[p0]).normalized;
                float planeD = -Vector3.Dot(planeNormal, pts[p0]);
                int p3 = -1;
                float maxPlaneDist = 0f;

                for (int i = 0; i < pts.Count; i++) {
                    if (i == p0 || i == p1 || i == p2) continue;
                    float dist = Mathf.Abs(Vector3.Dot(planeNormal, pts[i]) + planeD);
                    if (dist > maxPlaneDist) {
                        maxPlaneDist = dist;
                        p3 = i;
                    }
                }

                if (p3 < 0 || maxPlaneDist < eps) return null;

                return new[] { p0, p1, p2, p3 };
            }

            /// <summary>
            /// Creates a face with outward-facing normal relative to center.
            /// </summary>
            static Face CreateFace(IList<Vector3> pts, int a, int b, int c, Vector3 center) {
                Vector3 va = pts[a], vb = pts[b], vc = pts[c];
                Vector3 normal = Vector3.Cross(vb - va, vc - va).normalized;
                float d = -Vector3.Dot(normal, va);

                // Ensure outward facing
                Vector3 mid = (va + vb + vc) / 3f;
                if (Vector3.Dot(normal, mid - center) < 0) {
                    // Swap b and c to flip winding
                    (b, c) = (c, b);
                    normal = -normal;
                    d = -d;
                }

                return new Face {
                    a = a,
                    b = b,
                    c = c,
                    normal = normal,
                    d = d,
                    outside = null,
                    deleted = false
                };
            }

            /// <summary>
            /// Assigns a point to the first face it's in front of.
            /// </summary>
            static void AssignPointToFaces(Vector3 p, int index, List<Face> faces, float eps) {
                for (int i = 0; i < faces.Count; i++) {
                    if (faces[i].deleted) continue;
                    if (faces[i].DistanceTo(p) > eps) {
                        var face = faces[i];
                        if (face.outside == null)
                            face.outside = new List<int>();
                        face.outside.Add(index);
                        faces[i] = face;
                        return;
                    }
                }
            }

            /// <summary>
            /// Finds horizon edges between visible and non-visible faces.
            /// </summary>
            static List<Edge> FindHorizon(List<Face> faces, List<int> visible) {
                var visibleSet = new HashSet<int>(visible);
                var edgeCount = new Dictionary<Edge, int>();

                foreach (int f in visible) {
                    var face = faces[f];
                    var edges = new[] {
                        new Edge(face.a, face.b),
                        new Edge(face.b, face.c),
                        new Edge(face.c, face.a)
                    };

                    foreach (var e in edges) {
                        if (edgeCount.ContainsKey(e))
                            edgeCount[e]++;
                        else
                            edgeCount[e] = 1;
                    }
                }

                // Horizon edges are those shared by exactly one visible face
                // and their reverse is not in visible faces
                var horizon = new List<Edge>();
                foreach (var kv in edgeCount) {
                    if (kv.Value == 1) {
                        // Check if reverse edge exists (shared with non-visible face)
                        var reversed = kv.Key.Reversed;
                        if (!edgeCount.ContainsKey(reversed))
                            horizon.Add(kv.Key);
                    }
                }

                return horizon;
            }

            /// <summary>
            /// Fallback for degenerate cases (less than 4 points or coplanar).
            /// </summary>
            static List<int> BuildDegenerateFallback(IList<Vector3> pts, Vector3 center) {
                var result = new List<int>();
                if (pts.Count < 3) return result;

                // Simple fan triangulation from first vertex
                for (int i = 1; i < pts.Count - 1; i++) {
                    // Check winding
                    Vector3 v0 = pts[0], v1 = pts[i], v2 = pts[i + 1];
                    Vector3 normal = Vector3.Cross(v1 - v0, v2 - v0);
                    Vector3 mid = (v0 + v1 + v2) / 3f;

                    if (Vector3.Dot(normal, mid - center) < 0) {
                        result.Add(0);
                        result.Add(i + 1);
                        result.Add(i);
                    } else {
                        result.Add(0);
                        result.Add(i);
                        result.Add(i + 1);
                    }
                }

                return result;
            }
        }

        #endregion

        #region Subdivision

        /// <summary>
        /// Applies subdivision to the mesh with optional sphere re-projection.
        /// </summary>
        static void ApplySubdivision(List<Vector3> vertices, List<int> triangles, Vector3 center, float radius, SubdivisionOptions opts, bool generateUV) {
            if (opts == null) return;

            // Perform uniform subdivision iterations
            for (int iter = 0; iter < opts.iterations; iter++) {
                SubdividePass(vertices, triangles, center, radius, opts.maxEdgeLength);

                if (opts.deduplicate)
                    DeduplicateByDirection(vertices, triangles, center);
            }

            // If maxEdgeLength is set but no iterations were requested, do one selective pass
            if (opts.iterations == 0 && opts.maxEdgeLength > 0)
                SubdividePass(vertices, triangles, center, radius, opts.maxEdgeLength);
        }

        /// <summary>
        /// Performs a single subdivision pass.
        /// </summary>
        static void SubdividePass(List<Vector3> vertices, List<int> triangles, Vector3 center, float radius, float maxEdgeLength) {
            var midpointCache = new Dictionary<(int, int), int>();
            var newTriangles = new List<int>();
            bool selective = maxEdgeLength > 0;

            for (int i = 0; i < triangles.Count; i += 3) {
                int a = triangles[i];
                int b = triangles[i + 1];
                int c = triangles[i + 2];

                Vector3 va = vertices[a], vb = vertices[b], vc = vertices[c];

                if (selective) {
                    // Check which edges need subdivision
                    bool splitAB = (vb - va).magnitude > maxEdgeLength;
                    bool splitBC = (vc - vb).magnitude > maxEdgeLength;
                    bool splitCA = (va - vc).magnitude > maxEdgeLength;

                    SubdivideTriangleSelective(vertices, newTriangles, midpointCache, center, radius, a, b, c, splitAB, splitBC, splitCA);
                } else {
                    // Uniform subdivision - split all edges
                    int ab = GetOrCreateMidpoint(vertices, midpointCache, a, b, center, radius);
                    int bc = GetOrCreateMidpoint(vertices, midpointCache, b, c, center, radius);
                    int ca = GetOrCreateMidpoint(vertices, midpointCache, c, a, center, radius);

                    // 4 new triangles
                    AddTriangle(newTriangles, a, ab, ca);
                    AddTriangle(newTriangles, ab, b, bc);
                    AddTriangle(newTriangles, ca, bc, c);
                    AddTriangle(newTriangles, ab, bc, ca);
                }
            }

            triangles.Clear();
            triangles.AddRange(newTriangles);
        }

        /// <summary>
        /// Subdivides a triangle based on which edges need splitting.
        /// </summary>
        static void SubdivideTriangleSelective(List<Vector3> vertices, List<int> triangles, Dictionary<(int, int), int> cache, Vector3 center, float radius, int a, int b, int c, bool splitAB, bool splitBC, bool splitCA) {
            int splits = (splitAB ? 1 : 0) + (splitBC ? 1 : 0) + (splitCA ? 1 : 0);

            if (splits == 0) {
                // No splits needed
                AddTriangle(triangles, a, b, c);
                return;
            }

            if (splits == 3) {
                // Full subdivision
                int ab = GetOrCreateMidpoint(vertices, cache, a, b, center, radius);
                int bc = GetOrCreateMidpoint(vertices, cache, b, c, center, radius);
                int ca = GetOrCreateMidpoint(vertices, cache, c, a, center, radius);

                AddTriangle(triangles, a, ab, ca);
                AddTriangle(triangles, ab, b, bc);
                AddTriangle(triangles, ca, bc, c);
                AddTriangle(triangles, ab, bc, ca);
                return;
            }

            if (splits == 1) {
                // Split one edge into 2 triangles
                if (splitAB) {
                    int ab = GetOrCreateMidpoint(vertices, cache, a, b, center, radius);
                    AddTriangle(triangles, a, ab, c);
                    AddTriangle(triangles, ab, b, c);
                } else if (splitBC) {
                    int bc = GetOrCreateMidpoint(vertices, cache, b, c, center, radius);
                    AddTriangle(triangles, a, b, bc);
                    AddTriangle(triangles, a, bc, c);
                } else {
                    int ca = GetOrCreateMidpoint(vertices, cache, c, a, center, radius);
                    AddTriangle(triangles, a, b, ca);
                    AddTriangle(triangles, ca, b, c);
                }
                return;
            }

            // splits == 2: Split two edges into 3 triangles
            if (!splitAB) {
                int bc = GetOrCreateMidpoint(vertices, cache, b, c, center, radius);
                int ca = GetOrCreateMidpoint(vertices, cache, c, a, center, radius);
                AddTriangle(triangles, a, b, bc);
                AddTriangle(triangles, a, bc, ca);
                AddTriangle(triangles, ca, bc, c);
            } else if (!splitBC) {
                int ab = GetOrCreateMidpoint(vertices, cache, a, b, center, radius);
                int ca = GetOrCreateMidpoint(vertices, cache, c, a, center, radius);
                AddTriangle(triangles, a, ab, ca);
                AddTriangle(triangles, ab, b, c);
                AddTriangle(triangles, ab, c, ca);
            } else {
                int ab = GetOrCreateMidpoint(vertices, cache, a, b, center, radius);
                int bc = GetOrCreateMidpoint(vertices, cache, b, c, center, radius);
                AddTriangle(triangles, a, ab, bc);
                AddTriangle(triangles, a, bc, c);
                AddTriangle(triangles, ab, b, bc);
            }
        }

        /// <summary>
        /// Gets or creates a midpoint vertex between two vertices, projected onto the sphere.
        /// </summary>
        static int GetOrCreateMidpoint(List<Vector3> vertices, Dictionary<(int, int), int> cache, int i, int j, Vector3 center, float radius) {
            var key = i < j ? (i, j) : (j, i);

            if (cache.TryGetValue(key, out int existing))
                return existing;

            // Compute chord midpoint and re-project to sphere
            Vector3 mid = 0.5f * (vertices[i] + vertices[j]);
            mid = center + (mid - center).normalized * radius;

            int newIndex = vertices.Count;
            vertices.Add(mid);
            cache[key] = newIndex;

            return newIndex;
        }

        /// <summary>
        /// Adds a triangle to the list.
        /// </summary>
        static void AddTriangle(List<int> triangles, int a, int b, int c) {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        #endregion

        #region UVs

        /// <summary>
        /// Builds spherical UVs for the mesh with seam handling.
        /// </summary>
        static List<Vector2> BuildSphericalUVs(List<Vector3> vertices, List<int> triangles, Vector3 center) {
            var uvs = new List<Vector2>(vertices.Count);

            // Compute initial UVs for all vertices
            for (int i = 0; i < vertices.Count; i++) {
                Vector3 dir = (vertices[i] - center).normalized;
                uvs.Add(LonLatToUV(dir));
            }

            // Fix seam-crossing triangles
            FixSeamTriangles(vertices, triangles, uvs, center);

            return uvs;
        }

        /// <summary>
        /// Fixes triangles that cross the UV seam at u=0/1.
        /// </summary>
        static void FixSeamTriangles(List<Vector3> vertices, List<int> triangles, List<Vector2> uvs, Vector3 center) {
            const float seamThreshold = 0.5f; // If u difference > 0.5, it's a seam crossing

            for (int i = 0; i < triangles.Count; i += 3) {
                int ia = triangles[i];
                int ib = triangles[i + 1];
                int ic = triangles[i + 2];

                float ua = uvs[ia].x;
                float ub = uvs[ib].x;
                float uc = uvs[ic].x;

                float maxU = Mathf.Max(ua, Mathf.Max(ub, uc));
                float minU = Mathf.Min(ua, Mathf.Min(ub, uc));

                if (maxU - minU > seamThreshold) {
                    // This triangle crosses the seam
                    // Duplicate vertices with low U values and add 1.0 to their U

                    if (ua < 0.5f && maxU > 0.5f) {
                        int newA = DuplicateVertexWithUOffset(vertices, uvs, ia, center);
                        triangles[i] = newA;
                    }

                    if (ub < 0.5f && maxU > 0.5f) {
                        int newB = DuplicateVertexWithUOffset(vertices, uvs, ib, center);
                        triangles[i + 1] = newB;
                    }

                    if (uc < 0.5f && maxU > 0.5f) {
                        int newC = DuplicateVertexWithUOffset(vertices, uvs, ic, center);
                        triangles[i + 2] = newC;
                    }
                }
            }
        }

        /// <summary>
        /// Duplicates a vertex and adds 1.0 to its U coordinate.
        /// </summary>
        static int DuplicateVertexWithUOffset(List<Vector3> vertices, List<Vector2> uvs, int originalIndex, Vector3 center) {
            int newIndex = vertices.Count;
            vertices.Add(vertices[originalIndex]);

            Vector2 uv = uvs[originalIndex];
            uv.x += 1f;
            uvs.Add(uv);

            return newIndex;
        }

        #endregion

        #region Mesh Build

        /// <summary>
        /// Builds a triangle mesh forming the outer shell of the given points, projected to the sphere.
        /// </summary>
        /// <param name="points">Input points to form the hull from.</param>
        /// <param name="center">Center of the sphere.</param>
        /// <param name="radius">Radius of the sphere.</param>
        /// <param name="generateUV">If true, generates spherical UV coordinates with seam handling.</param>
        /// <param name="subdivision">Optional subdivision settings. Null means no subdivision.</param>
        /// <returns>A Unity Mesh representing the spherical hull.</returns>
        public static Mesh BuildMeshOnSphere(IList<Vector3> points, float radius, bool generateUV = false, SubdivisionOptions subdivision = null) {
            if (points == null || points.Count == 0) return new Mesh { name = "EmptySphericalMesh" };

            // Normalize all points to the sphere surface
            Vector3 center = Vector3.zero;
            var normalizedPoints = new List<Vector3>(points.Count);
            for (int i = 0; i < points.Count; i++) {
                var dir = points[i] - center;
                if (dir.sqrMagnitude < 1e-12f) dir = UnityEngine.Random.onUnitSphere;
                normalizedPoints.Add(center + dir.normalized * radius);
            }

            // Deduplicate by direction
            var triangles = new List<int>();
            DeduplicateByDirection(normalizedPoints, triangles, center);

            if (normalizedPoints.Count < 3) return new Mesh { name = "DegenerateSphericalMesh" };

            // Build convex hull
            var hullIndices = QuickHull3D.Build(normalizedPoints, center, DefaultEps);

            if (hullIndices.Count == 0) return new Mesh { name = "EmptyHullMesh" };

            // Convert to working lists
            var vertices = new List<Vector3>(normalizedPoints);
            triangles = new List<int>(hullIndices);

            // Apply subdivision if requested
            if (subdivision != null && (subdivision.iterations > 0 || subdivision.maxEdgeLength > 0))
                ApplySubdivision(vertices, triangles, center, radius, subdivision, generateUV);

            // Build the mesh
            var mesh = new Mesh { name = "SphericalMesh" };

            // Use 32-bit indices if needed
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);

            // Compute normals as direction from center
            var normals = new List<Vector3>(vertices.Count);
            for (int i = 0; i < vertices.Count; i++) normals.Add((vertices[i] - center).normalized);
            mesh.SetNormals(normals);

            // Generate UVs if requested
            if (generateUV) {
                var uvs = BuildSphericalUVs(vertices, triangles, center);
                
                // Update mesh with potentially new vertices from seam fixing
                mesh.Clear();
                if (vertices.Count > 65535)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);

                // Recompute normals for any new vertices
                normals.Clear();
                for (int i = 0; i < vertices.Count; i++)
                    normals.Add((vertices[i] - center).normalized);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
            }

            mesh.RecalculateBounds();

            return mesh;
        }

        #endregion
    }
}

