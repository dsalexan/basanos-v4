using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using UnityEditor;
using UnityEngine;
using UnityEngine.Analytics;
using UnityEngine.UIElements;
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
        /// Grow a set of cells outward by a given radius.
        /// </summary>
        public static HashSet<int> GrowSet(DualSubdividedIcosahedronResolution dual, HashSet<int> seedSet, int radius, Random.Options fractal) {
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

        /// <summary>
        /// Sorts a set of cells by polar angle around their centroid;
        /// </summary>
        /// <param name="dualMesh"></param>
        /// <param name="cellSet"></param>
        /// <returns></returns>
        public static List<int> SortByPolarAngle(DualSubdividedIcosahedronResolution dualMesh, HashSet<int> cellSet) {
            // Step 2: Calculate centroid for the entire boundary to establish reference plane
            Double3 centroid = Double3.zero;
            foreach (int cellIndex in cellSet) centroid += dualMesh.Cells[cellIndex].Centre;
            centroid = (centroid / cellSet.Count).normalized;
            
            //         (create orthonormal basis on tangent plane at centroid)
            Double3 north = Double3.up;
            if (Math.Abs(Double3.Dot(centroid, north)) > 0.95) north = Double3.forward;
            
            Double3 tangentX = Double3.Cross(north, centroid).normalized;
            Double3 tangentY = Double3.Cross(centroid, tangentX).normalized;
            
            // Step 3: Project vertices onto tangent plane and sort by polar angle
            var boundaryAngles = cellSet.Select((int cell, int i) => {
                var projected = dualMesh.Cells[cell].Centre.normalized - centroid;
                
                double xA = Double3.Dot(projected, tangentX);
                double yA = Double3.Dot(projected, tangentY);
                double angle = Math.Atan2(yA, xA);

                return (Index: cell, Angle: angle);
            });
            
            return boundaryAngles.OrderBy(p => p.Angle).Select(p => p.Index).ToList();
        }

        /// <summary>
        /// Sorts a set of vertices by polar angle around their centroid;
        /// </summary>
        public static List<Double3> SortByPolarAngle(List<(Double3 Position, double Angle)> vertices) {
            Double3 centroid = Double3.zero;
            foreach (var (position, angle) in vertices) centroid += position;
            centroid = (centroid / vertices.Count).normalized;
            
            //         (create orthonormal basis on tangent plane at centroid)
            Double3 north = Double3.up;
            if (Math.Abs(Double3.Dot(centroid, north)) > 0.95) north = Double3.forward;
            
            Double3 tangentX = Double3.Cross(north, centroid).normalized;
            Double3 tangentY = Double3.Cross(centroid, tangentX).normalized;

            for (int i = 0; i < vertices.Count; i++) {
                var entry = vertices[i];
                var projected = entry.Position - centroid;

                double xA = Double3.Dot(projected, tangentX);
                double yA = Double3.Dot(projected, tangentY);
                vertices[i] = (Position: entry.Position, Angle: Math.Atan2(yA, xA));
            }

            return vertices.OrderBy(p => p.Angle).Select(p => p.Position).ToList();
        }
        
        /// <summary>
        /// Sorts a set of vertices with associated data by polar angle around their centroid.
        /// Preserves the associated data during sorting.
        /// </summary>
        public static List<T> SortByPolarAngleWithData<T>(List<T> vertices, Func<T, Double3> getPosition) {
            if (vertices.Count == 0) return vertices;
            
            Double3 centroid = Double3.zero;
            foreach (var vertex in vertices) centroid += getPosition(vertex);
            centroid = (centroid / vertices.Count).normalized;
            
            //         (create orthonormal basis on tangent plane at centroid)
            Double3 north = Double3.up;
            if (Math.Abs(Double3.Dot(centroid, north)) > 0.95) north = Double3.forward;
            
            Double3 tangentX = Double3.Cross(north, centroid).normalized;
            Double3 tangentY = Double3.Cross(centroid, tangentX).normalized;

            var withAngles = new List<(T Data, double Angle)>();
            foreach (var vertex in vertices) {
                var position = getPosition(vertex);
                var projected = position - centroid;
                double xA = Double3.Dot(projected, tangentX);
                double yA = Double3.Dot(projected, tangentY);
                double angle = Math.Atan2(yA, xA);
                
                withAngles.Add((Data: vertex, angle));
            }

            return withAngles.OrderBy(p => p.Angle).Select(p => p.Data).ToList();
        }
        
        /// <summary>
        /// Traces the outer boundary of a set of cells by walking the perimeter.
        /// Returns boundary vertices ordered to form a closed polygon.
        /// Uses boundary-walking algorithm for O(b) complexity instead of O(b log b) sorting.
        /// </summary>
        public static List<int> TraceBoundary(DualSubdividedIcosahedronResolution dualMesh, HashSet<int> cellSet, bool sort = false) {
            if (cellSet == null || cellSet.Count == 0) return new List<int>();
            
            // Step 1: Identify all boundary cells (cells with at least one neighbor outside the set)
            var boundarySet = new HashSet<int>();
            foreach (int cellIndex in cellSet) {
                var neighbourhood = dualMesh.Neighbourhood[cellIndex];
                if (neighbourhood.Any(neighbour => !cellSet.Contains(neighbour))) boundarySet.Add(cellIndex);
            }
            
            if (boundarySet.Count == 0) return new List<int>();
            if (boundarySet.Count == 1) return new List<int>(boundarySet);
            
            return sort ? SortByPolarAngle(dualMesh, boundarySet) : boundarySet.ToList();
        }

        /// <summary>
        /// Traces the outer contour by extracting the external vertices of a cell's polygon.
        /// Returns vertices with their associated outward cell reference for offset calculations.
        /// </summary>
        /// <param name="dualMesh"></param>
        /// <param name="boundary"></param>
        /// <returns>List of vertices with their outward cell indices (B cell)</returns>
        public static List<(Double3 Position, int Cell, Double3 Vector)> TraceContour(DualSubdividedIcosahedronResolution dualMesh, List<int> boundary, HashSet<int> set, bool outer = true) {
            // 1. Extract frontier edges from cell boundary
            var boundarySet = new HashSet<int>(boundary);
            var edges = new List<(int a, int b, int c)>(); // ABD -> BCD, D is the cell center, the rest are D's neighbours
            var cells = new Dictionary<int, HashSet<int>>();

            void PushCell(int edgeIndex, int cellIndex, int A, int B) {
                if (!cells.ContainsKey(edgeIndex)) cells[edgeIndex] = new HashSet<int>();
                var set = cells[edgeIndex];
                set.Add(cellIndex);
                
                if (boundarySet.Contains(A)) set.Add(A);
                if (boundarySet.Contains(B)) set.Add(B);
            }
            
            foreach (var D in boundary) {
                var neighbours = dualMesh.Neighbourhood[D];

                for (int a = 0; a < neighbours.Length; a++) {
                    int b = (a + 1) % neighbours.Length;
                    int c = (b + 1) % neighbours.Length;

                    int A = neighbours[a];
                    int B = neighbours[b];
                    int C = neighbours[c];

                    // ABD -> BCD
                    var v1 = (a: A, b: B);
                    var v2 = (a: B, b: C);

                    // find neighbouring vertex across edge ABD->BCD
                    // ... wouldnt this just be "B"?
                                
                    // if neighbor is outside region => this edge is a boundary edge
                    // C is only relevant if we want the NEXT vertex too, to get the edge
                    // since we are sorting by polar angle at the end, not relevant here
                    if (outer) {
                        if (!set.Contains(B)) {
                            var edgeIndex = edges.Count;
                            edges.Add((A, B, C));
                            PushCell(edgeIndex, D, A, B);
                        }
                    }
                    else {
                        if (!boundary.Contains(B) && set.Contains(B)) {
                            var edgeIndex = edges.Count;
                            edges.Add((A, B, C));
                            PushCell(edgeIndex, D, A, B);
                        }
                    }
                }
            }
            boundarySet.Clear();
            
            // 2. Compute centroids between edges and cell centre

            // NOTE: If I want an ordered list of edges I could build an adjacency table for edges and walk edges list.
            //       Probably faster than the sort, since the boundary will never hold a significant number of cells/edges

            var contour = new List<(Double3 Position, int Cell, Double3 Vector)>();
            for (int index = 0; index < edges.Count; index++) {
                var edge = edges[index];
                
                var A = dualMesh.Cells[edge.a].Centre;
                var B = dualMesh.Cells[edge.b].Centre;
                // var C = dualMesh.Cells[edge.c].Centre;

                var edgeCells = cells[index].ToList();
                var d = edgeCells[0];
                var D = dualMesh.Cells[d].Centre;

                // ABD -> BCD
                var v1 = ((A + B + D) / 3d).normalized;
                
                // Calculate average cell centre for vector

                double N = cells[index].Count;
                Double3 V0 = Double3.Sum(edgeCells, (cellIndex => dualMesh.Cells[cellIndex].Centre)) / N;
                
                var V = v1 + (v1 - V0) * N;
                V = (v1 - V0) * N;
                
                // Store vertex with its outward cell reference (B cell)
                contour.Add((Position: v1, Cell: d, Vector: V));
            }

            return SortByPolarAngleWithData(contour, p => p.Position);
        }

        /// <summary>
        /// Traces a polygon using cell centres as vertices
        /// </summary>
        /// <param name="dualMesh"></param>
        /// <param name="boundary"></param>
        /// <returns></returns>
        public static List<Double3> TracePolygon(DualSubdividedIcosahedronResolution dualMesh, List<int> boundary) {
            var vertices = boundary.Select(cellIndex => (Position: dualMesh.Cells[cellIndex].Centre, Angle: 0d)).ToList();
            return SortByPolarAngle(vertices);
        }
    }
}

