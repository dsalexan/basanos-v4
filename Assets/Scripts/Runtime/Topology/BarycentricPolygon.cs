using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using UnityEngine.Analytics;
using Debug = UnityEngine.Debug;

namespace Basanos.Runtime.Topology {
    /// <summary>
    /// Computational helper for topology-aware operations on hexagonal mesh.
    /// Represents a polygon as a set of cells and their boundary vertices.
    /// Created from cartesian points, enables operations like grow, then converts back to cartesian.
    /// </summary>
    public class BarycentricPolygon {
        /// <summary>
        /// All cell indices covered by this polygon.
        /// </summary>
        public HashSet<int> CellIndices { get; private set; }

        /// <summary>
        /// Ordered vertices forming the outer boundary.
        /// </summary>
        public List<int> Boundary { get; private set; }

        /// <summary>
        /// The mesh resolution used for this polygon.
        /// </summary>
        public MeshResolution PrimalMesh { get; private set; }

        /// <summary>
        /// The dual mesh (hexagonal grid) used for this polygon.
        /// </summary>
        public DualSubdividedIcosahedronResolution DualMesh { get; private set; }

        /// <summary>
        /// Creates an empty barycentric polygon.
        /// </summary>
        BarycentricPolygon() {
            CellIndices = new HashSet<int>();
            Boundary = new List<int>();
        }

        /// <summary>
        /// Creates a barycentric polygon from a single cell.
        /// </summary>
        /// <param name="cell">The cell to create the polygon from.</param>
        /// <param name="resolution">Mesh resolution.</param>
        /// <returns>BarycentricPolygon representation.</returns>
        public static BarycentricPolygon FromCell(Cell cell, int resolution) {
            if (cell == null) {
                Debug.LogWarning("Cannot create BarycentricPolygon from null cell");
                return null;
            }

            // Build mesh structures
            var primalMesh = SubdividedIcosahedronBuilder.GetOrBuild(resolution);
            var dualMesh = DualSubdividedIcosahedronBuilder.GetOrBuild(resolution);

            var polygon = new BarycentricPolygon {
                PrimalMesh = primalMesh,
                DualMesh = dualMesh
            };

            // Single cell
            polygon.CellIndices = new HashSet<int> { cell.Index };
            
            // Get boundary vertices from the cell structure
            // The cell's Neighbourhood contains the vertices of surrounding cells, but we want the cell's own boundary
            // For now, trace the boundary properly using our existing method
            polygon.Boundary = TraceBoundary(dualMesh, polygon.CellIndices);

            return polygon;
        }

        /// <summary>
        /// Creates a barycentric polygon from cartesian points.
        /// Finds which cells contain the points and traces the boundary.
        /// </summary>
        /// <param name="cartesianPoints">Normalized cartesian direction vectors.</param>
        /// <param name="resolution">Mesh resolution.</param>
        /// <returns>BarycentricPolygon representation.</returns>
        public static BarycentricPolygon FromCartesian(List<Double3> cartesianPoints, int resolution) {
            if (cartesianPoints == null || cartesianPoints.Count == 0) {
                Debug.LogWarning("Cannot create BarycentricPolygon from empty point list");
                return null;
            }

            // Build mesh structures
            var primalMesh = SubdividedIcosahedronBuilder.GetOrBuild(resolution);
            var dualMesh = DualSubdividedIcosahedronBuilder.GetOrBuild(resolution);

            var polygon = new BarycentricPolygon {
                PrimalMesh = primalMesh,
                DualMesh = dualMesh
            };

            // Find cells containing each point
            polygon.CellIndices = FindCellsContainingPoints(dualMesh, cartesianPoints);

            // Trace boundary around the cell set
            polygon.Boundary = TraceBoundary(dualMesh, polygon.CellIndices);

            return polygon;
        }

        /// <summary>
        /// Converts boundary to normalized cartesian coordinates.
        /// Computes the actual outer boundary formed by the edges of boundary cells.
        /// </summary>
        /// <returns>List of normalized Double3 positions forming the outer perimeter.</returns>
        public List<Double3> ToCartesian() {
            if (CellIndices.Count == 0) return new List<Double3>();

            // Collect all boundary points from cells on the perimeter
            var outerBoundaryPoints = new List<Double3>();

            // For each boundary cell, get its actual geometric boundary vertices
            foreach (int cellIndex in CellIndices) {
                var cell = DualMesh.Cells[cellIndex];
                if (cell == null || cell.Boundary == null) continue;

                // Check if this cell is on the boundary (has neighbors outside our set)
                bool isOnBoundary = false;
                foreach (var neighborVertex in cell.Neighbourhood) {
                    int neighborIndex = PrimalMesh.GetVertexIndex(neighborVertex.Face, neighborVertex.i, neighborVertex.j);
                    if (neighborIndex < 0 || !CellIndices.Contains(neighborIndex)) {
                        isOnBoundary = true;
                        break;
                    }
                }

                // If this cell is on the boundary, add its boundary vertices
                if (isOnBoundary) {
                    foreach (var boundaryPoint in cell.Boundary) {
                        outerBoundaryPoints.Add(boundaryPoint.normalized);
                    }
                }
            }

            // Remove duplicates and order the points to form a closed polygon
            if (outerBoundaryPoints.Count > 0) {
                // Compute centroid
                Double3 centroid = Double3.zero;
                foreach (var point in outerBoundaryPoints) centroid += point;
                centroid = (centroid / outerBoundaryPoints.Count).normalized;

                // Remove near-duplicates
                var uniquePoints = new List<Double3>();
                const double epsilon = 1e-9;
                
                foreach (var point in outerBoundaryPoints) {
                    bool isDuplicate = false;
                    foreach (var existing in uniquePoints) {
                        if (Double3.Distance(point, existing) < epsilon) {
                            isDuplicate = true;
                            break;
                        }
                    }
                    if (!isDuplicate) uniquePoints.Add(point);
                }

                // Sort by angle around centroid
                uniquePoints.Sort((a, b) => {
                    double angleA = Math.Atan2(Double3.Dot(Double3.Cross(centroid, a), centroid), Double3.Dot(a, centroid));
                    double angleB = Math.Atan2(Double3.Dot(Double3.Cross(centroid, b), centroid), Double3.Dot(b, centroid));
                    return angleA.CompareTo(angleB);
                });

                return uniquePoints;
            }

            return new List<Double3>();
        }

        /// <summary>
        /// Gets mesh vertices scaled by sphere radius for rendering.
        /// </summary>
        /// <param name="sphereRadius">Radius to scale vertices by.</param>
        /// <returns>List of cartesian positions as Double3.</returns>
        public List<Double3> GetMeshVertices(float sphereRadius) {
            var meshVertices = new List<Double3>();
            foreach (var vertexIndex in Boundary) {
                var vertex = DualMesh.Cells[vertexIndex].Vertex;
                var position = PrimalMesh.GetVertex(vertex) * sphereRadius;
                meshVertices.Add(position);
            }
            return meshVertices;
        }

        /// <summary>
        /// Expands the polygon by growing the cell set outward by the specified radius.
        /// Uses breadth-first search with optional randomness.
        /// </summary>
        /// <param name="cellRadius">Number of cells to grow outward.</param>
        /// <param name="randomness">0-1 value for probabilistic inclusion (0 = include all, 1 = random).</param>
        /// <param name="seed">Random seed for reproducible results (use 0 for Unity's random).</param>
        public void Grow(int cellRadius, Random.Options random) {
            if (cellRadius <= 0) return;

            // Use the static GrowSet method for consistent behavior
            CellIndices = GrowSet(DualMesh, CellIndices, cellRadius, random);
            
            // Retrace boundary
            Boundary = TraceBoundary(DualMesh, CellIndices);
        }

        /// <summary>
        /// Finds which cells contain the given cartesian points.
        /// </summary>
        static HashSet<int> FindCellsContainingPoints(DualSubdividedIcosahedronResolution dualMesh, List<Double3> points) {
            var cellSet = new HashSet<int>();

            foreach (var point in points) {
                // Find nearest cell by checking distance to cell centers
                int nearestCellIndex = -1;
                double minDistance = double.MaxValue;

                for (int i = 0; i < dualMesh.Cells.Length; i++) {
                    var cell = dualMesh.Cells[i];
                    if (cell == null) continue;

                    double distance = Double3.Distance(point.normalized, cell.Centre.normalized);
                    if (distance < minDistance) {
                        minDistance = distance;
                        nearestCellIndex = i;
                    }
                }

                if (nearestCellIndex >= 0) cellSet.Add(nearestCellIndex);
            }

            return cellSet;
        }

        /// <summary>
        /// Traces the outer boundary of a set of cells.
        /// Returns boundary vertices ordered to form a closed polygon.
        public static List<int> TraceBoundary(DualSubdividedIcosahedronResolution dualMesh, HashSet<int> cellSet) {
            var boundary = new List<int>();
            
            var cellList = cellSet.ToList();
            for (int i = 0; i < cellList.Count; i++) {
                int cellIndex = cellList[i];
                var cell = dualMesh.Cells[cellIndex];
                
                var vertices = DualSubdividedIcosahedron.GetNeighbourhood(cell.Vertex);
                var cells = vertices.ConvertAll(vertex => dualMesh.GetCellByVertex(vertex));
                if (cells.Any(cell => !cellSet.Contains(cell.Index))) {
                    if (!boundary.Contains(cell.Index)) boundary.Add(cell.Index);
                }
            }

            return boundary;
        }

        public static HashSet<int> GrowSet(DualSubdividedIcosahedronResolution dual, HashSet<int> seedSet, int radius, Random.Options fractal) {
            double minFraction = 0.2;
            
            var result = new HashSet<int>(seedSet);
            
            var frontier = new List<int>(seedSet);
            result.UnionWith(seedSet);
            
            int cellCount = Math.Min(dual.Cells.Length, (int)10e6);
            var noiseCache = new double[cellCount];
            var noiseCacheFlag = new bool[cellCount];

            var perlinNoise = new PerlinNoise3D(fractal.Seed ?? (int)(UnityEngine.Random.value * int.MaxValue));

            for (int wave = 1; wave <= radius; wave++) {
                // 1. Build raw next frontier from current frontier
                var candidates = new List<int>();
                var candidatesSet = new HashSet<int>();
                
                foreach (var cell in frontier) {
                    var neighbourhood = dual.Neighbourhood[cell];
                    foreach (var neighbour in neighbourhood) {
                        if (!candidatesSet.Contains(neighbour) && !result.Contains(neighbour)) {
                            candidates.Add(neighbour);
                            candidatesSet.Add(neighbour);
                        }
                    }
                }

                if (candidates.Count == 0) break; // nothing more to grow
                
                // 2. Apply fractal/random filter to the nextWave
                
                // 2.A. Calculate wave frequency
                //
                //  0..1 wave depth (0 near seed, 1 at outermost)
                double t = radius > 0 ? (double)wave / radius : 0.0;

                // Base keep chance curve (before noise influence):
                // near center: 1.0; near edge: ~0.5
                double baseThreshold = 1.0 - 0.5 * (t * t);

                // Frequency controls how wiggly the continents are.
                // You can expose these as parameters if you want.
                float baseFrequency = 1.5f;    // low-ish: big blobs
                float highFrequency = 5.0f;    // higher: more noisy coasts
                double frequency = Utils.Lerp(baseFrequency, highFrequency, fractal.Weight);
                
                var nextWave = new List<int>();
                var nextWaveSet = new HashSet<int>();
                
                foreach (var cell in candidates) {
                    // (pure BFS)
                    if (fractal.Weight <= 0) {
                        nextWave.Add(cell);
                        nextWaveSet.Add(cell);
                        continue;
                    }

                    // --- 1) Hole-filling / smoothing: if almost surrounded, always keep ---
                    var neighbourhood = dual.Neighbourhood[cell];
                    int solidNeighbors = 0;
                    foreach (var n in neighbourhood) {
                        if (result.Contains(n) || nextWaveSet.Contains(n)) solidNeighbors++;
                    }

                    // Tune this threshold:
                    //  - 3 is lenient (fills small bays/holes easily)
                    //  - 4 is stricter
                    if (solidNeighbors >= 4) {
                        nextWave.Add(cell);
                        nextWaveSet.Add(cell);
                        continue;
                    }

                    // --- 2) Fractal/noise-based coastal shaping ---
                    
                    // Coherent noise in [-1, 1]
                    if (!noiseCacheFlag[cell]) {
                        noiseCache[cell] = Math.Clamp(perlinNoise.Sample(dual.Cells[cell].Centre * frequency), -1d, 1d);
                        noiseCacheFlag[cell] = true;
                    }
                    double noise = noiseCache[cell];
                    
                    // Convert to "land affinity" in [0, 1] (0: sea, 1: land)
                    //       We build a landAffinity value in [0,1] where high = easier to grow.
                    double landAffinity = 0.5 * (noise + 1.0);
                    
                    // Optionally sharpen landAffinity to create clearer land/sea bands:
                    double sharpness = Utils.Lerp(1.0, 2.5, fractal.Weight);
                    landAffinity = Math.Pow(landAffinity, 1d / sharpness);

                    double effectiveThreshold = baseThreshold;
                    if (landAffinity <= effectiveThreshold) nextWave.Add(cell);
                }
                
                // 3. Ensure minimum coverage of this wave
                // var minimumCoverageWave = new List<int>();
                // int minCount = (int)Math.Ceiling(minFraction * nextWave.Count);
                // if (nextWave.Count >= minCount) minimumCoverageWave = nextWave;
                // else {
                //     int needed = minCount - nextWave.Count;
                //     
                //     for (int i = 0; i < nextWave.Count && needed > 0; i++)
                //     {
                //         int cell = nextWave[i];
                //         if (!isInFiltered.Contains(cell))
                //         {
                //             result.Add(cell);
                //             isInFiltered.Add(cell);
                //             needed--;
                //         }
                //     }
                // }
                
                // 4. Ensure connectivity to existing region
                // var candidateSet = new HashSet<int>(candidates);
                // var connected = new List<int>();
                // var queue = new Queue<int>();
                // var visitedLocal = new HashSet<int>();
                //
                // // Seed from candidates that touch currentRegion
                // foreach (var c in candidates)
                // {
                //     if (visitedLocal.Contains(c))
                //         continue;
                //
                //     bool touchesRegion = false;
                //     foreach (var n in grid.GetNeighbors(c))
                //     {
                //         if (currentRegion.Contains(n))
                //         {
                //             touchesRegion = true;
                //             break;
                //         }
                //     }
                //
                //     if (touchesRegion)
                //     {
                //         queue.Enqueue(c);
                //         visitedLocal.Add(c);
                //         connected.Add(c);
                //     }
                // }
                //
                // // Expand connectivity inside candidates
                // while (queue.Count > 0)
                // {
                //     int x = queue.Dequeue();
                //     foreach (var n in grid.GetNeighbors(x))
                //     {
                //         if (candidateSet.Contains(n) && !visitedLocal.Contains(n))
                //         {
                //             visitedLocal.Add(n);
                //             connected.Add(n);
                //             queue.Enqueue(n);
                //         }
                //     }
                // }

                // 5. Add this wave to result, and set as new frontier
                result.UnionWith(nextWave);
                frontier = nextWave;

                if (frontier.Count == 0) break; // growth "died out"
            }
            
            return result;
        }
    }
}

