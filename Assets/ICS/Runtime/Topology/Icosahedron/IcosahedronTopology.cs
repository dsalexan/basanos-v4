using System;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;
using UnityEngine;

namespace Basanos.ICS.Runtime.Base {
    /// <summary>
    /// Stores adjacency information for cross-face edge traversal.
    /// Maps vertices from one face to another across shared edges using pure-integer permutations.
    /// </summary>
    public readonly struct FaceEdgeMap {
        public readonly int neighborFace;           // Target face index
        public readonly byte p0, p1, p2;            // Corner permutation: neighborIndex = p[ourIndex] for indices {0:i, 1:j, 2:k}

        public FaceEdgeMap(int neighborFace, byte p0, byte p1, byte p2) {
            this.neighborFace = neighborFace;
            this.p0 = p0;
            this.p1 = p1;
            this.p2 = p2;
        }

        public byte this[int idx] => idx == 0 ? p0 : (idx == 1 ? p1 : p2);
    }

    /// <summary>
    /// Provides topology information for the icosahedron base mesh,
    /// including face adjacency and vertex mapping across edges.
    /// </summary>
    public static class _IcosahedronTopology {
        // [faceIndex][edgeIndex] -> FaceEdgeMap
        // Edge indices: 0=AB, 1=BC, 2=CA
        private static FaceEdgeMap[,] EdgeMaps;

        static _IcosahedronTopology() {
            BuildEdgeMaps();
        }

        /// <summary>
        /// Gets the edge map for crossing from face f across edge e.
        /// </summary>
        public static FaceEdgeMap GetEdgeMap(int faceIndex, int edgeIndex) {
            return EdgeMaps[faceIndex, edgeIndex];
        }

        /// <summary>
        /// Builds the edge adjacency maps for all 20 faces and their 3 edges.
        /// Computes pure-integer corner permutations from base icosahedron topology.
        /// </summary>
        private static void BuildEdgeMaps() {
            EdgeMaps = new FaceEdgeMap[20, 3];

            // Get base icosahedron face topology
            int[][] faceVertices = GetFaceVertices();

            for (int f = 0; f < 20; f++) {
                int[] fVerts = faceVertices[f]; // [A, B, C] in CCW order
                Face face = Icosahedron.Faces[f];

                // For each edge of face f (0: AB, 1: BC, 2: CA)
                for (int e = 0; e < 3; e++) {
                    // Get shared edge vertices for this edge
                    int v0, v1; // Edge vertices in face f's CCW order
                    switch (e) {
                        case 0: v0 = fVerts[0]; v1 = fVerts[1]; break; // AB
                        case 1: v0 = fVerts[1]; v1 = fVerts[2]; break; // BC
                        default: v0 = fVerts[2]; v1 = fVerts[0]; break; // CA
                    }

                    // Find neighbor face g that shares this edge
                    int g = face.N(e);
                    int[] gVerts = faceVertices[g];

                    // Find how v0 and v1 appear in neighbor g's vertex list
                    // In g, the edge appears reversed: (v1, v0)
                    int v0_idx_in_g = -1, v1_idx_in_g = -1;
                    for (int i = 0; i < 3; i++) {
                        if (gVerts[i] == v0) v0_idx_in_g = i;
                        if (gVerts[i] == v1) v1_idx_in_g = i;
                    }

                    if (v0_idx_in_g == -1 || v1_idx_in_g == -1)
                        throw new Exception($"Edge vertices not found in neighbor face");

                    // Compute corner permutation for reflection across this edge
                    // After reflection, barycentric coords need to be remapped from f to g
                    byte[] perm = ComputeReflectionPermutation(e, v0_idx_in_g, v1_idx_in_g);

                    EdgeMaps[f, e] = new FaceEdgeMap(g, perm[0], perm[1], perm[2]);
                }
            }
        }

        /// <summary>
        /// Computes the permutation for mapping reflected barycentric coordinates across an edge.
        /// </summary>
        /// <param name="edgeF">Edge index in source face (0=AB/k=0, 1=BC/i=0, 2=CA/j=0)</param>
        /// <param name="v0IdxG">Index of first shared vertex in neighbor's vertex list</param>
        /// <param name="v1IdxG">Index of second shared vertex in neighbor's vertex list</param>
        private static byte[] ComputeReflectionPermutation(int edgeF, int v0IdxG, int v1IdxG) {
            // Barycentric convention: i corresponds to vertex A (idx 0), j to vertex B (idx 1), k to vertex C (idx 2)
            // Edge 0 (AB, k=0): shared vertices are A and B, unshared is C
            // Edge 1 (BC, i=0): shared vertices are B and C, unshared is A
            // Edge 2 (CA, j=0): shared vertices are C and A, unshared is B

            // After reflection:
            // - The two shared coordinates get swapped
            // - The negative coordinate becomes positive
            // Then we need to permute into the neighbor's coordinate system

            // Find unshared vertex index in neighbor
            int unsharedIdxG = 3 - v0IdxG - v1IdxG; // The third vertex (0+1+2=3)

            // Map reflected coordinates to neighbor face
            // The key insight: after reflection, the reflected triple needs to be interpreted
            // in the neighbor's barycentric frame based on vertex correspondence

            byte[] perm = new byte[3];

            // The reflection produces: (shared0, shared1, unshared) in local edge frame
            // We need to map this to (i', j', k') in neighbor g's frame
            // where i' is weight for g's vertex A, j' for g's vertex B, k' for g's vertex C

            // Edge-specific reflection mapping:
            // Key: reflected coordinates represent weights for specific BASE VERTICES,
            // and we map each to that base vertex's position in neighbor g.
            
            if (edgeF == 0) {
                // Edge AB (k<0): reflection (j, i, -k)
                // reflected[0] = j (weight for B), reflected[1] = i (weight for A), reflected[2] = -k (weight for unshared in g)
                // v0 is A, v1 is B in face f's edge
                perm[0] = (byte)v1IdxG;       // j → position of B in g
                perm[1] = (byte)v0IdxG;       // i → position of A in g
                perm[2] = (byte)unsharedIdxG; // -k → position of g's unshared vertex
            } else if (edgeF == 1) {
                // Edge BC (i<0): reflection (-i, k, j)
                // reflected[0] = -i (weight for unshared in g), reflected[1] = k (weight for C), reflected[2] = j (weight for B)
                // v0 is B, v1 is C in face f's edge
                perm[0] = (byte)unsharedIdxG; // -i → position of g's unshared vertex
                perm[1] = (byte)v1IdxG;       // k → position of C in g
                perm[2] = (byte)v0IdxG;       // j → position of B in g
            } else {
                // Edge CA (j<0): reflection (k, -j, i)
                // reflected[0] = k (weight for C), reflected[1] = -j (weight for unshared in g), reflected[2] = i (weight for A)
                // v0 is C, v1 is A in face f's edge
                perm[0] = (byte)v0IdxG;       // k → position of C in g
                perm[1] = (byte)unsharedIdxG; // -j → position of g's unshared vertex
                perm[2] = (byte)v1IdxG;       // i → position of A in g
            }

            return perm;
        }

        /// <summary>
        /// Returns the base icosahedron face topology as vertex index arrays.
        /// </summary>
        private static int[][] GetFaceVertices() {
            return new int[][] {
                // Top cap
                new int[] {0, 8, 4}, new int[] {0, 4, 6}, new int[] {0, 6, 10}, new int[] {0, 10, 2}, new int[] {0, 2, 8},
                // Upper belt
                new int[] {4, 8, 9}, new int[] {6, 4, 1}, new int[] {10, 6, 11}, new int[] {2, 10, 7}, new int[] {8, 2, 5},
                // Lower belt
                new int[] {9, 5, 3}, new int[] {1, 9, 3}, new int[] {11, 1, 3}, new int[] {7, 11, 3}, new int[] {5, 7, 3},
                // Bottom cap
                new int[] {5, 9, 8}, new int[] {9, 1, 4}, new int[] {1, 11, 6}, new int[] {11, 7, 10}, new int[] {7, 5, 2}
            };
        }

        /// <summary>
        /// Maps a vertex from face f to the neighboring face across a shared edge.
        /// Returns true if the mapping succeeds.
        /// </summary>
        public static bool TryMapVertexToNeighborFace(in Vertex vF, int neighborFace, out Vertex vG) {
            vG = default;

            // Find which edge connects vF.Face to neighborFace
            int edgeIndex = -1;
            Face face = Icosahedron.Faces[vF.Face];
            
            if (face.N0 == neighborFace) edgeIndex = 0;
            else if (face.N1 == neighborFace) edgeIndex = 1;
            else if (face.N2 == neighborFace) edgeIndex = 2;
            else return false; // Not neighbors

            FaceEdgeMap map = GetEdgeMap(vF.Face, edgeIndex);

            // Convert vertex to (i,j,k) triple
            int i = vF.i;
            int j = vF.j;
            int k = vF.k;

            // Apply permutation directly (no reflection needed for on-edge vertices)
            int[] src = { i, j, k };
            int[] dst = { 0, 0, 0 };
            dst[map[0]] = src[0];
            dst[map[1]] = src[1];
            dst[map[2]] = src[2];

            // Create the mapped vertex
            vG = new Vertex(neighborFace, new int2(dst[0], dst[1]), vF.Frequency);
            return true;
        }

        /// <summary>
        /// Attempts to find the cross-face neighbor of a boundary triangle.
        /// A boundary triangle is one that has fewer than 3 in-face neighbors.
        /// </summary>
        public static bool TryGetCrossFaceNeighbor(in Triangle t, int missingNeighborEdge, out Triangle neighbor) {
            neighbor = default;

            // Get the two vertices that form the boundary edge
            Vertex[] vertices = t.GetVertices();
            Vertex v0, v1;

            // Determine which edge based on missingNeighborEdge
            // For Up: 0=AB, 1=AC, 2=BC
            // For Down: 0=AB, 1=BC, 2=CA
            if (t.r == 0) {
                switch (missingNeighborEdge) {
                    case 0: v0 = vertices[0]; v1 = vertices[1]; break; // AB
                    case 1: v0 = vertices[0]; v1 = vertices[2]; break; // AC
                    case 2: v0 = vertices[1]; v1 = vertices[2]; break; // BC
                    default: return false;
                }
            } else {
                switch (missingNeighborEdge) {
                    case 0: v0 = vertices[0]; v1 = vertices[1]; break; // AB
                    case 1: v0 = vertices[1]; v1 = vertices[2]; break; // BC
                    case 2: v0 = vertices[2]; v1 = vertices[0]; break; // CA
                    default: return false;
                }
            }

            // Determine which face edge this boundary corresponds to
            // Check which coordinate is 0 or maxed out
            int edgeIndex = DetermineEdgeIndex(v0, v1, t.Frequency);
            if (edgeIndex < 0) return false;

            Face face = Icosahedron.Faces[t.Face];
            int neighborFaceIndex = face.N(edgeIndex);

            // Map both vertices to the neighbor face
            if (!TryMapVertexToNeighborFace(v0, neighborFaceIndex, out Vertex v0_g))
                return false;
            if (!TryMapVertexToNeighborFace(v1, neighborFaceIndex, out Vertex v1_g))
                return false;

            // Find the third vertex of the neighbor triangle
            // We need to find which triangle in face g shares this edge
            // The third vertex is the one that completes the triangle across the edge

            // Try to reconstruct the neighbor triangle by finding the third vertex
            // This is the vertex in face g that forms a triangle with v0_g and v1_g
            return TryFindNeighborTriangleAcrossEdge(neighborFaceIndex, v0_g, v1_g, t.Frequency, out neighbor);
        }

        /// <summary>
        /// Determines which edge of the face a boundary belongs to based on vertex coordinates.
        /// Returns 0 (AB/k=0), 1 (BC/i=0), or 2 (CA/j=0), or -1 if not on a boundary.
        /// </summary>
        private static int DetermineEdgeIndex(Vertex v0, Vertex v1, int N) {
            // Edge AB (k=0): i+j = N
            if (v0.k == 0 && v1.k == 0) return 0;
            
            // Edge BC (i=0)
            if (v0.i == 0 && v1.i == 0) return 1;
            
            // Edge CA (j=0)
            if (v0.j == 0 && v1.j == 0) return 2;

            return -1;
        }

        /// <summary>
        /// Attempts to find a triangle in the neighbor face that shares the given edge.
        /// </summary>
        private static bool TryFindNeighborTriangleAcrossEdge(int faceIndex, Vertex v0, Vertex v1, 
                                                              int N, out Triangle triangle) {
            triangle = default;

            // We need to find a third vertex that forms a valid triangle with v0 and v1
            // The third vertex should be adjacent to both v0 and v1
            
            // Calculate potential third vertices (there should be up to 2 triangles sharing an edge)
            // We try both possible third vertices and see which forms a valid triangle
            
            // The edge goes from v0 to v1. The two triangles on either side have third vertices
            // that differ by +/- 1 in one of the barycentric coordinates.
            
            // Compute the perpendicular direction to the edge
            int di = v1.i - v0.i;
            int dj = v1.j - v0.j;
            
            // Try offsets perpendicular to edge direction
            // For a triangle, the third vertex is typically at v0 +/- perpendicular offset
            Vertex[] candidates = new Vertex[] {
                new Vertex(faceIndex, new int2(v0.i + 1, v0.j), N),
                new Vertex(faceIndex, new int2(v0.i - 1, v0.j), N),
                new Vertex(faceIndex, new int2(v0.i, v0.j + 1), N),
                new Vertex(faceIndex, new int2(v0.i, v0.j - 1), N),
                new Vertex(faceIndex, new int2(v1.i + 1, v1.j), N),
                new Vertex(faceIndex, new int2(v1.i - 1, v1.j), N),
                new Vertex(faceIndex, new int2(v1.i, v1.j + 1), N),
                new Vertex(faceIndex, new int2(v1.i, v1.j - 1), N),
            };

            foreach (var v2 in candidates) {
                // Check if v2 is valid
                if (v2.i < 0 || v2.j < 0 || v2.i + v2.j > N) continue;

                // Try to form a triangle from v0, v1, v2
                if (Triangle.TryFromVertices(faceIndex, v0, v1, v2, out triangle))
                    return true;
            }

            return false;
        }
    }
}

