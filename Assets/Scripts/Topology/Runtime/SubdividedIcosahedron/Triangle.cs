using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Unity.Mathematics;

namespace Basanos.Topology.Runtime.SubdividedIcosahedron {
    /// <summary>
    /// Identifies a unit triangle on a subdivided icosahedron face using integer barycentric coordinates.
    /// Each face at frequency N contains exactly N² unit triangles.
    /// Valid ranges per face:
    /// - Up:   i ≥ 0, j ≥ 0, i + j ≤ N - 1
    /// - Down: i ≥ 0, j ≥ 0, i + j ≤ N - 2
    /// </summary>
    public struct Triangle {
        public readonly int Resolution; // NOTE: we pass resolution here since a TRIANGLE variable goes deeper in the stack than the reference to the resolution instance
        public readonly int Face;
        public readonly int i, j;
        public readonly byte r; // orientation, rhombus index, sub-triangle index

        public readonly int Frequency => 1 << Resolution;

        public Triangle(int resolution, int face, int i, int j, byte r) {
            Resolution = resolution;
            Face = face;
            this.i = i;
            this.j = j;

            this.r = r;
            int N = Frequency;
            
            #if DEBUG
            // Validity checks
            if (face < 0 || face >= 20) throw new ArgumentException($"Face index {face} out of range [0, 19]");
            
            if (i < 0 || j < 0) throw new ArgumentException($"Barycentric coordinates ({i}, {j}) must be non-negative");
            
            if (r == 0) {
                if (i + j > N - 1) throw new ArgumentException($"Up triangle ({i}, {j}) invalid: i + j = {i + j} > N - 1 = {N - 1}");
            } else {
                if (i + j > N - 2) throw new ArgumentException($"Down triangle ({i}, {j}) invalid: i + j = {i + j} > N - 2 = {N - 2}");
            }
            #endif
        }

        public Vertex Vertex() => new Vertex(Resolution, Face, new int2(i, j));
        public Vertex Vertex(int2 coordinate) => new Vertex(Resolution, Face, coordinate);

        public static Triangle FromBarycentric(int face, Double3 barycentric, int frequency) {
            int resolution =  (int)Math.Log(frequency, 2);

            // Scale barycentric coords to grid frequency
            double uf = barycentric.x * frequency;
            double vf = barycentric.y * frequency;

            // Floor to get the grid cell (quad) containing this point
            int i = (int)Math.Floor(uf);
            int j = (int)Math.Floor(vf);

            // Clamp to valid range
            i = Math.Max(0, Math.Min(i, frequency - 1));
            j = Math.Max(0, Math.Min(j, frequency - 1));
            int k = frequency - i - j;
            if (k <= 0) {
                // Edge case: clamp to boundary
                j = Math.Max(0, frequency - i - 1);
            }

            // Determine which triangle within the quad by checking fractional parts
            double fracU = uf - i;
            double fracV = vf - j;

            // Triangle 0: (i,j) -> (i+1,j) -> (i,j+1)
            // Triangle 1: (i+1,j) -> (i+1,j+1) -> (i,j+1)
            // If fracU + fracV <= 1, point is in triangle 0, otherwise triangle 1
            byte orientation = (fracU + fracV <= 1.0) ? (byte)0 : (byte)1;
            if (orientation == 0) {
                if (i + j > frequency - 1) orientation = 1;
            }
            else {
                if (i + j > frequency - 2) orientation = 0;
            }

            return new Triangle(resolution, face, i, j, orientation);
        }

        /// <summary>
        /// Returns the three vertices of this triangle based on its orientation.
        /// Orientation 0: (i,j), (i+1,j), (i,j+1)
        /// Orientation 1: (i+1,j), (i+1,j+1), (i,j+1)
        /// </summary>
        public Vertex[] GetVertices() {
            if (r == 0) {
                return new Vertex[] {
                    Vertex(new int2(i, j)),
                    Vertex(new int2(i + 1, j)),
                    Vertex(new int2(i, j + 1))
                };
            }
            else {
                return new Vertex[] {
                    Vertex(new int2(i + 1, j)),
                    Vertex(new int2(i + 1, j + 1)),
                    Vertex(new int2(i, j + 1))
                };
            }
        }

        /// <summary>
        /// Returns the three vertices of this triangle based on its orientation.
        /// Orientation 0: (i,j), (i+1,j), (i,j+1)
        /// Orientation 1: (i+1,j), (i+1,j+1), (i,j+1)
        /// </summary>
        public static int2[] GetOffsets(int targetOrientation) {
            if (targetOrientation == 0) {
                return new int2[] {
                    new int2(0, 0),
                    new int2(+1, 0),
                    new int2(0, +1)
                };
            }
            
            return new int2[] {
                new int2(+1, 0),
                new int2(+1, +1),
                new int2(0, +1)
            };
        }

        public static Triangle AtVertex(Vertex vertex, byte orientation) => new Triangle(vertex.Resolution, vertex.Face, vertex.i, vertex.j, orientation);
        public Triangle AtVertex(int2 coords, byte orientation) => new Triangle(Resolution, Face, coords.x, coords.y, orientation);
        
        /// <summary>
        /// Attempts to construct a Triangle from three vertices on the same face.
        /// Vertices must form a valid Up or Down triangle pattern.
        /// </summary>
        public static bool TryFromVertices(int face, in Vertex a, in Vertex b, in Vertex c, out Triangle triangle) {
            triangle = default;

            // Ensure all vertices are on the same face and have same frequency
            if (a.Face != face || b.Face != face || c.Face != face) return false;
            if (a.Frequency != b.Frequency || b.Frequency != c.Frequency) return false;

            int resolution = a.Resolution;
            int N = a.Frequency;

            // Extract (i,j) pairs
            var coords = new (int i, int j)[] { (a.i, a.j), (b.i, b.j), (c.i, c.j) };

            // Sort by (j, then i) for stable pattern matching
            Array.Sort(coords, (x, y) => {
                int cmp = x.j.CompareTo(y.j);
                if (cmp != 0) return cmp;
                return x.i.CompareTo(y.i);
            });

            var (i0, j0) = coords[0];
            var (i1, j1) = coords[1];
            var (i2, j2) = coords[2];

            // Try Up pattern: {(i,j), (i+1,j), (i,j+1)} when sorted by (j,i)
            // Sorted: (i,j), (i+1,j), (i,j+1)
            if (j0 == j1 && j2 == j0 + 1 && i1 == i0 + 1 && i2 == i0) {
                triangle = new Triangle(resolution, face, i0, j0, 0);
                return true;
            }

            // Try Down pattern: {(i+1,j), (i+1,j+1), (i,j+1)} when sorted by (j,i)
            // Sorted: (i,j+1), (i+1,j), (i+1,j+1)
            if (j0 == j1 + 1 && j2 == j1 + 1 && i0 < i1 && i1 == i2) {
                triangle = new Triangle(resolution, face, i1, j1, 1);
                return true;
            }

            return false;
        }
        
        /// <summary>
        /// Converts this triangle to a serial index within its face (0 .. N²-1).
        /// Up triangles occupy indices [0 .. N(N+1)/2 - 1],
        /// Down triangles occupy indices [N(N+1)/2 .. N² - 1].
        /// </summary>
        public static int ToIndex(in Triangle t) {
            int upCount = t.Frequency * (t.Frequency + 1) / 2;
            
            if (t.r == 0) return UpPrefix(t.j, t.Frequency) + t.i;
            else return DownPrefix(t.j, t.Frequency) + t.i + upCount;
        }
        
        /// <summary>
        /// Computes the prefix sum for Up triangles: count of Up triangles in rows before j.
        /// Up row j has (N - j) triangles.
        /// </summary>
        private static int UpPrefix(int j, int N) => j * N - j * (j - 1) / 2;

        /// <summary>
        /// Computes the prefix sum for Down triangles: count of Down triangles in rows before j.
        /// Down row j has (N - 1 - j) triangles.
        /// </summary>
        private static int DownPrefix(int j, int N) => j * (N - 1) - j * (j - 1) / 2;

        /// <summary>
        /// Gets in-face neighbours of this triangle (does not cross face boundaries).
        /// Returns count of neighbours found [0..3].
        /// For Up triangles:
        ///   - Neighbour 0 (edge AB): Down(f, i, j-1) if j > 0
        ///   - Neighbour 1 (edge AC): Down(f, i-1, j) if i > 0
        ///   - Neighbour 2 (edge BC): Down(f, i, j) if i + j <= N - 2
        /// For Down triangles:
        ///   - Neighbour 0 (edge AB): Up(f, i+1, j) if i+1 + j <= N - 1
        ///   - Neighbour 1 (edge BC): Up(f, i, j+1) if i + (j+1) <= N - 1
        ///   - Neighbour 2 (edge CA): Up(f, i, j) (always valid for valid Down)
        /// </summary>
        public static List<Triangle> GetNeighborsInFace(Triangle t) {
            List<Triangle> out3 = new List<Triangle>();

            if (t.r == 0) {
                // Up(f,i,j) vertices: (i,j), (i+1,j), (i,j+1)
                
                // Neighbour across edge AB: (i,j) - (i+1,j)
                if (t.j > 0) out3.Add(t.AtVertex(new int2(t.i, t.j - 1), 1));
                
                // Neighbour across edge AC: (i,j) - (i,j+1)
                if (t.i > 0) out3.Add(t.AtVertex(new int2(t.i - 1, t.j), 1));
                
                // Neighbour across edge BC: (i+1,j) - (i,j+1)
                if (t.i + t.j <= t.Frequency - 2) out3.Add(t.AtVertex(new int2(t.i, t.j), 1));
            } else {
                // Down(f,i,j) vertices: (i+1,j), (i+1,j+1), (i,j+1)
                
                // Neighbour across edge AB: (i+1,j) - (i+1,j+1)
                if (t.i + 1 + t.j <= t.Frequency - 1) out3.Add(t.AtVertex(new int2(t.i + 1, t.j), 0));
                
                // Neighbour across edge BC: (i+1,j+1) - (i,j+1)
                if (t.i + (t.j + 1) <= t.Frequency - 1) out3.Add(t.AtVertex(new int2(t.i, t.j + 1), 0));
                
                // Neighbour across edge CA: (i,j+1) - (i+1,j)
                // This is always valid for a valid Down triangle
                out3.Add(t.AtVertex(new int2(t.i, t.j), 0));
            }

            return out3;
        }

        /// <summary>
        /// Gets all three neighbouring triangles of this triangle, including cross-face neighbours.
        /// Always returns exactly 3 neighbours by crossing face boundaries when necessary.
        /// Uses Vertex.Offset to handle face-boundary crossing automatically.
        /// </summary>
        public List<int3> GetNeighbours() {
            List<int3> neighbours = new List<int3>(3);

            if (r == 0) {
                // Up(f,i,j) vertices: (i,j), (i+1,j), (i,j+1)
                // Neighbour across edge AB: Down(i, j-1) - offset (0, -1) from vertex (i,j)
                neighbours.Add(new int3(0, -1, 1));
                // Vertex v0 = t.Vertex(new int2(t.i, t.j)).Offset(0, -1);
                // neighbours.Add(AtVertex(v0, 1));
                
                // Neighbour across edge BC: Down(i, j) - offset (0, 0) from vertex (i,j), but need to check orientation
                neighbours.Add(new int3(0, 0, 1));
                // neighbours.Add(AtVertex(t.Vertex(new int2(t.i, t.j)), 1));
                
                // Neighbour across edge AC: Down(i-1, j) - offset (-1, 0) from vertex (i,j)
                neighbours.Add(new int3(-1, 0, 1));
                // Vertex v1 = t.Vertex(new int2(t.i, t.j)).Offset(-1, 0);
                // neighbours.Add(AtVertex(v1, 1));
            } else {
                // Down(f,i,j) vertices: (i+1,j), (i+1,j+1), (i,j+1)
                // Neighbour across edge AB: Up(i+1, j) - offset (1, 0) from vertex (i,j)
                neighbours.Add(new int3(1, 0, 0));
                // Vertex v0 = t.Vertex(new int2(t.i, t.j)).Offset(1, 0);
                // neighbours.Add(AtVertex(v0, 0));
                
                // Neighbour across edge BC: Up(i, j+1) - offset (0, 1) from vertex (i,j)
                neighbours.Add(new int3(0, 1, 0));
                // Vertex v1 = t.Vertex(new int2(t.i, t.j)).Offset(0, 1);
                // neighbours.Add(AtVertex(v1, 0));
                
                // Neighbour across edge CA: Up(i, j) - same vertex, different orientation
                neighbours.Add(new int3(0, 0, 0));
                // neighbours.Add(AtVertex(t.Vertex(new int2(t.i, t.j)), 0));
            }

            return neighbours;
        }
    }
}
