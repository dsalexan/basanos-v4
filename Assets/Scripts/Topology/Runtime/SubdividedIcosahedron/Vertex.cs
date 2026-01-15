using System;
using Basanos.Topology.Icosahedron;
using Basanos.Utilities.Mathematics;
using Unity.Mathematics;
namespace Basanos.Topology.Runtime.SubdividedIcosahedron {
    public struct Vertex {
        public int Face;
        public Barycentric Coordinates;
        
        public Vertex(int face, Barycentric coordinates) {
            Face = face;
            Coordinates = coordinates;
        }
        
        public Vertex(int face, int2 coords, int frequency) {
            Face = face;
            Coordinates = new Barycentric(coords.x, coords.y, frequency);
        }
        
        public Vertex(int resolution, int face, int2 coords) {
            Face = face;
            int frequency = 1 << resolution;
            Coordinates = new Barycentric(coords.x, coords.y, frequency);
        }

        public int Frequency => Coordinates.Frequency;
        public int Resolution => (int)Math.Log(Coordinates.Frequency, 2);
        public int i => Coordinates.i;
        public int j => Coordinates.j;
        public int k => Coordinates.k;

        public void Deconstruct(out int face, out int i, out int j, out int k, out int frequency) {
            face = Face;
            i = Coordinates.i;
            j = Coordinates.j;
            k = Coordinates.k;
            frequency = Coordinates.Frequency;
        }

        /// <summary>
        /// Returns the (i, j, k) barycentric triple for this vertex.
        /// </summary>
        public (int i, int j, int k) ToIJK() => (i, j, k);

        /// <summary>
        /// Returns a new vertex with the same coordinates but on a different face.
        /// </summary>
        public Vertex WithFace(int newFace) => new Vertex(newFace, Coordinates);
        
        /// <summary>
        /// Get safe coordinates in the grid, handling cross-face mapping.
        /// Normalizes vertices that may have negative or out-of-bounds coordinates.
        /// </summary>
        public Vertex GetSafe() => this.Offset(0, 0);
        
        /// <summary>
        /// Applies a lattice offset (di, dj) to this vertex, crossing face boundaries as needed.
        /// Uses reflection-based edge crossing with pure-integer arithmetic.
        /// </summary>
        public Vertex Offset(int2 delta) {
            int di = delta.x, dj = delta.y;
            return Offset(di, dj);
        }

        /// <summary>
        /// Applies a lattice offset (di, dj) to this vertex, crossing face boundaries as needed.
        /// Uses incremental reflection-based edge crossing with pure-integer arithmetic.
        /// Maintains the invariant i+j+k=N at every step.
        /// maxCrosses should be chosen based on max |di|+|dj|
        /// </summary>
        public Vertex Offset(int di, int dj, int maxCrosses = 64) {
            int f = Face;
            int N = Frequency;
            
            int iRaw = this.i + di;
            int jRaw = this.j + dj;

            for (int step = 0; step < maxCrosses; step++) {
                // 1. Check if we are in bounds
                int kRaw = N - iRaw - jRaw;
                if (iRaw >= 0 && jRaw >= 0 && kRaw >= 0) break; // done

                int[] crosses = new int[] { kRaw, iRaw, jRaw };
                
                // 2. Choose the MOST negative component to cross (AB ≡ k<0, BC ≡ i<0, CA ≡ j<0)
                //    0=AB, 1=BC, 2=CA
                int e = 0;         // k first        
                int minRaw = kRaw;      // most negative value
                {
                    if (iRaw < minRaw) { minRaw = iRaw; e = 1; }
                    if (jRaw < minRaw) { minRaw = jRaw; e = 2; }
                    if (minRaw >= 0) throw new Exception("There are no negative values left to cross, not possible");
                }

                // Folding, reflected "d" is the negative of the component
                int d = -crosses[e]; // magnitude of the overshoot for the offending component

                int[] t = new int[3];

                if (e == 0) t = new[] { iRaw - d, jRaw - d, d };      // crosses AB into ABD (i-d, j-d, d)
                else if (e == 1) t = new[] { jRaw - d, kRaw - d, d }; // crosses BC into BCD (j-d, k-d, d)
                else if (e == 2) t = new[] { kRaw - d, iRaw - d, d }; // crosses CA into CAD (k-d, i-d, d)
                
                // 3. Reorder (t0,t1,t2) to neighbor face's local (v0,v1,v2).
                EdgeMapping em = Icosahedron.Icosahedron.Faces[f].E(e);
                iRaw = t[em.P0];
                jRaw = t[em.P1];
                f    = em.TargetFace;
            }

            return new Vertex(f, new int2(iRaw, jRaw), N);
        }

        /// <summary>
        /// Returns vertex for 0N 0E (point at the intersection of the equator and prime meridian)
        /// </summary>
        public static Vertex NullIsland(int resolution) => resolution == 0 ? new Vertex(resolution, 12, new int2(0, 1)) : new Vertex(resolution, 12, new int2(0, (int)(Math.Pow(2, resolution - 1))));
        
        public static Vertex Pole(int resolution, bool north) {
            if (resolution == 0) {
                if (!north) return new Vertex(resolution, 19, new int2(1, 0));
                return new Vertex(resolution, 16, new int2(0, 0));
            }
            
            int value = (int)Math.Pow(2, resolution - 1);
            return new Vertex(resolution, north ? 6 : 19, new int2(value, value));
        }
        
        public static Vertex NorthPole(int resolution) => Pole(resolution, true);
        public static Vertex SouthPole(int resolution) => Pole(resolution, false);
    }
}
