

using System;
using Basanos.ICS.Runtime.Core;
using Unity.Mathematics;
using UnityEngine;
namespace Basanos.ICS.Runtime.Base {
    public class Icosahedron {
        private const float PHI = 1.618033988749895f;

        public static readonly Double3[] Vertices = new Double3[12];
        public static readonly Face[] Faces = new Face[20];

        static Icosahedron() {
            Initialize();
        }
        
        /// <summary>
        /// Picks the icosahedron face with the maximum dot product to the direction.
        /// </summary>
        public static int PickFaceID(Double3 dir) {
            int bestFace = 0;
            double bestDot = -1f;
            for (int f = 0; f < 20; f++) {
                var face = Faces[f];
                Double3 normal = Double3.Cross(face.B - face.A, face.C - face.A).normalized;
                double dot = Double3.Dot(dir, normal);
                if (dot > bestDot) {
                    bestDot = dot;
                    bestFace = f;
                }
            }
            return bestFace;
        }

        /// <summary>
        /// Picks the icosahedron face with the maximum dot product to the direction.
        /// </summary>
        public static Face PickFace(Double3 dir) {
            return Faces[PickFaceID(dir)];
        }

        public static void Initialize() {
            InitializeVertices();
            InitializeFaces();
        }

        private static void InitializeVertices() {
            double a = 1f;
            double b = PHI;
            double scale = 1d / Math.Sqrt(a * a + b * b);
            
            a *= scale;
            b *= scale;

            Vertices[0] = new Double3(0, a, b);
            Vertices[1] = new Double3(0, a, -b);
            Vertices[2] = new Double3(0, -a, b);
            Vertices[3] = new Double3(0, -a, -b);
            Vertices[4] = new Double3(a, b, 0);
            Vertices[5] = new Double3(a, -b, 0);
            Vertices[6] = new Double3(-a, b, 0);
            Vertices[7] = new Double3(-a, -b, 0);
            Vertices[8] = new Double3(b, 0, a);
            Vertices[9] = new Double3(b, 0, -a);
            Vertices[10] = new Double3(-b, 0, a);
            Vertices[11] = new Double3(-b, 0, -a);
        }
        
        private static void InitializeFaces() {
            // Icosahedron face topology (20 triangular faces)
            // Each face defined by 3 vertex indices (CCW winding)
            int[][] faceIndices = new int[][] {
                // Top cap
                new int[] {0, 8, 4}, new int[] {0, 4, 6}, new int[] {0, 6, 10}, new int[] {0, 10, 2}, new int[] {0, 2, 8},
                // Upper belt
                new int[] {4, 8, 9}, new int[] {6, 4, 1}, new int[] {10, 6, 11}, new int[] {2, 10, 7}, new int[] {8, 2, 5},
                // Lower belt
                new int[] {9, 5, 3}, new int[] {1, 9, 3}, new int[] {11, 1, 3}, new int[] {7, 11, 3}, new int[] {5, 7, 3},
                // Bottom cap
                new int[] {5, 9, 8}, new int[] {9, 1, 4}, new int[] {1, 11, 6}, new int[] {11, 7, 10}, new int[] {7, 5, 2}
            };

            // Compute neighbor topology automatically
            int[][] neighbors = new int[20][];
            for (int f = 0; f < 20; f++)
                neighbors[f] = ComputeNeighborsForFace(f, faceIndices);

            // Create face descriptors with simplified edge mappings
            for (int f = 0; f < 20; f++) {
                int[] idx = faceIndices[f];
                
                Double3 a = Vertices[idx[0]];
                Double3 b = Vertices[idx[1]];
                Double3 c = Vertices[idx[2]];
                
                int n0 = neighbors[f][0];
                int n1 = neighbors[f][1];
                int n2 = neighbors[f][2];
                
                Faces[f] = new Face(f, idx[0], idx[1], idx[2], a, b, c, n0, n1, n2);
            }
            
            // Compute edge mappings
            for (int f = 0; f < 20; f++) {
                Face face = Icosahedron.Faces[f];
                
                // For each edge of face f (0: AB, 1: BC, 2: CA)
                for (int e = 0; e < 3; e++) {
                    // Get shared edge vertices for this edge
                    int v0, v1; // Edge vertices in face f's CCW order
                    switch (e) {
                        case 0: v0 = face.IV(0); v1 = face.IV(1); break; // AB
                        case 1: v0 = face.IV(1); v1 = face.IV(2); break; // BC
                        default: v0 = face.IV(2); v1 = face.IV(0); break; // CA
                    }

                    // Find a neighbour face g that shares this edge
                    Face g = Icosahedron.Faces[face.N(e)];

                    // Find how v0 and v1 appear in neighbour g's vertex list
                    // In g, the edge appears reversed: (v1, v0)
                    int v0_idx_in_g = -1, v1_idx_in_g = -1;
                    for (int i = 0; i < 3; i++) {
                        if (g.IV(i) == v0) v0_idx_in_g = i;
                        if (g.IV(i) == v1) v1_idx_in_g = i;
                    }

                    if (v0_idx_in_g == -1 || v1_idx_in_g == -1)
                        throw new Exception($"Edge vertices not found in neighbor face");
                    
                    // Compute corner permutation for reflection across this edge
                    // After reflection, barycentric coords need to be remapped from f to g
                    byte[] perm = ComputeReflectionPermutation(e, v0_idx_in_g, v1_idx_in_g);
                    
                    face.SetE(e, new EdgeMapping(g.ID, e, perm[0], perm[1], perm[2]));
                }
            }
        }
        
        /// <summary>
        /// Computes the three neighbours for a given face based on shared edges.
        /// Returns array [n0, n1, n2] where:
        /// n0 = neighbour across edge AB (vertices 0-1)
        /// n1 = neighbour across edge BC (vertices 1-2)
        /// n2 = neighbour across edge CA (vertices 2-0)
        /// </summary>
        private static int[] ComputeNeighborsForFace(int faceIndex, int[][] allFaces) {
            int[] face = allFaces[faceIndex];
            int v0 = face[0], v1 = face[1], v2 = face[2];
            
            int n0 = -1, n1 = -1, n2 = -1;
            
            for (int other = 0; other < 20; other++) {
                if (other == faceIndex) continue;
                
                int[] otherFace = allFaces[other];
                int sharedCount = 0;
                bool hasV0 = false, hasV1 = false, hasV2 = false;
                
                for (int i = 0; i < 3; i++) {
                    if (otherFace[i] == v0) { hasV0 = true; sharedCount++; }
                    if (otherFace[i] == v1) { hasV1 = true; sharedCount++; }
                    if (otherFace[i] == v2) { hasV2 = true; sharedCount++; }
                }
                
                if (sharedCount == 2) {
                    // Determine which edge is shared
                    if (hasV0 && hasV1) n0 = other;  // Edge AB
                    else if (hasV1 && hasV2) n1 = other;  // Edge BC
                    else if (hasV2 && hasV0) n2 = other;  // Edge CA
                }
            }
            
            return new int[] { n0, n1, n2 };
        }
        
        /// <summary>
        /// Returns a permutation mapping from the neighbor face's local slots (v0,v1,v2)
        /// to indices in the temporary tuple (X,Y,Z) = (shared0, shared1, neighborOpposite).
        /// That is, perm[loc] = tempIndex, so that:
        ///   i' = t[perm[0]], j' = t[perm[1]], k' = t[perm[2]]
        /// </summary>
        /// <param name="edgeIndex">Unused (edge type doesn't matter for the mapping)</param>
        /// <param name="v0IdxG">neighbor-local index of the first shared vertex</param>
        /// <param name="v1IdxG">neighbor-local index of the second shared vertex</param>
        private static byte[] ComputeReflectionPermutation(int edgeIndex, int v0IdxG, int v1IdxG)
        {
            // local->temp permutation
            // temp tuple is (X,Y,Z) = (shared0, shared1, neighbor's unshared)
            int unsharedIdxG = 3 - v0IdxG - v1IdxG; // since {0,1,2} sum to 3

            // Build mapping for neighbor-local slots:
            //   neighbor.v[v0IdxG] gets X (temp index 0)
            //   neighbor.v[v1IdxG] gets Y (temp index 1)
            //   neighbor.v[unsharedIdxG] gets Z (temp index 2)
            byte[] permLocalToTemp = new byte[3];
            permLocalToTemp[v0IdxG] = 0;
            permLocalToTemp[v1IdxG] = 1;
            permLocalToTemp[unsharedIdxG] = 2;

            // Return in neighbor-local order (v0, v1, v2)
            return new[] { permLocalToTemp[0], permLocalToTemp[1], permLocalToTemp[2] };
        }
    }
}
