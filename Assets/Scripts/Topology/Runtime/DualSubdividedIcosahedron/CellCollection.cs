using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Noise;
using UnityEngine;
using Random = Basanos.Utilities.Mathematics.Random;

namespace Basanos.Topology.Runtime.DualSubdividedIcosahedron {
    public class CellCollection {

        #region Fields and Properties

        /// <summary>
        /// The dual mesh (hexagonal grid) used for this polygon.
        /// </summary>
        public Dual Dual { get; private set; }

        /// <summary>
        /// The mesh resolution used for this polygon.
        /// </summary>
        public Primal Primal => Dual.Primal;
        
        /// <summary>
        /// All cell indices covered by this polygon.
        /// </summary>
        public HashSet<int> Set { get; set; }

        /// <summary>
        /// Ordered vertices forming the outer boundary.
        /// </summary>
        public List<int> Boundary { get; set; }

        #endregion

        #region Constructors

        public CellCollection(Dual dual, IEnumerable<int> cells) {
            Dual = dual;
            Set = new HashSet<int>(cells);
            Boundary = new List<int>();
        }

        public CellCollection(Dual dual, int cell) {
            Dual = dual;
            Set = new HashSet<int>();
            Boundary = new List<int>();
            
            Set.Add(cell);
        }
        
        public CellCollection(int resolution, IEnumerable<int> cells) {
            Dual = Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(resolution);
            Set = new HashSet<int>();
            Boundary = new List<int>();
            
            Set.UnionWith(cells);
        }
        
        public CellCollection(int resolution, int cell) {
            Dual = Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(resolution);
            Set = new HashSet<int>();
            Boundary = new List<int>();
            
            Set.Add(cell);
        }
        
        public CellCollection(int resolution) {
            Dual = Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(resolution);
            Set = new HashSet<int>();
            Boundary = new List<int>();
        }

        #endregion

        #region Static Helpers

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

        #endregion

        #region Creation

        /// <summary>
        /// Creates a barycentric polygon from cartesian points.
        /// Finds which cells contain the points and traces the boundary.
        /// </summary>
        /// <param name="cartesianPolygon">Normalized cartesian direction vectors.</param>
        /// <param name="resolution">Mesh resolution.</param>
        /// <returns>BarycentricPolygon representation.</returns>
        public static CellCollection FromPolygon(int resolution, List<Double3> cartesianPolygon) {
            if (cartesianPolygon == null || cartesianPolygon.Count == 0) {
                Debug.LogWarning("Cannot create BarycentricPolygon from empty point list");
                return null;
            }
            
            var collection = new CellCollection(resolution);
            var Primal = collection.Primal;
            var Dual = collection.Dual;

            // Map polygon points to primal mesh triangle centroids
            var triangles = Primal.GetCentroidsForPoints(cartesianPolygon);
            var centroidPolygon = triangles.ConvertAll(triangle => triangle.centroid);
            
            // Collect seed cells from triangles containing polygon vertices
            var seedCells = new HashSet<int>();
            var centre = Double3.zero;
            double maxDistFromCenter = 0;
            
            foreach (var triangle in triangles) {
                var vertices = triangle.triangle.GetVertices();
                foreach (var vertex in vertices) {
                    var cell = Dual.GetCellByVertex(vertex);
                    seedCells.Add(cell.Index);
                }
                centre += triangle.centroid;
            }
            triangles.Clear();
            
            // Calculate polygon center and maximum extent for expansion depth
            centre = (centre / cartesianPolygon.Count).normalized;
            foreach (var p in cartesianPolygon) {
                double dist = Double3.Distance(centre, p);
                if (dist > maxDistFromCenter) maxDistFromCenter = dist;
            }
            
            // Calculate expansion depth based on polygon size
            int frequency = 1 << resolution;
            double cellSpacing = 1.051 / frequency;
            int expansionDepth = (int)Math.Ceiling(maxDistFromCenter / cellSpacing) + 1;
            
            // Expand outward from seed cells to get candidates
            collection.Set.UnionWith(seedCells);
            var candidateCells = collection.Grow(expansionDepth);
            
            // Find cells inside the polygon using winding number test
            var insideCells = Dual.GetCellsWithinPolygon(centroidPolygon, candidateCells);
            
            // Keep only cells connected to seeds (ensures single connected region)
            var result = new HashSet<int>();
            var visited = new HashSet<int>();
            var queue = new Queue<int>();
            
            foreach (var seed in seedCells) {
                if (insideCells.Contains(seed)) {
                    queue.Enqueue(seed);
                    break;
                }
            }
            
            while (queue.Count > 0) {
                var cell = queue.Dequeue();
                if (!visited.Add(cell)) continue;
                if (!insideCells.Contains(cell)) continue;
                
                result.Add(cell);
                foreach (var neighbor in Dual.Neighbourhood[cell]) {
                    if (!visited.Contains(neighbor) && insideCells.Contains(neighbor)) {
                        queue.Enqueue(neighbor);
                    }
                }
            }
            
            collection.Set = result;
            collection.Boundary = collection.TraceBoundary();

            return collection;
        }

        #endregion

        #region Conversions

        /// <summary>
        /// Converts boundary to normalized cartesian coordinates.
        /// Computes the actual outer boundary formed by the edges of boundary cells.
        /// </summary>
        /// <returns>List of normalized Double3 positions forming the outer perimeter.</returns>
        public List<Double3> ToPolygon() {
            if (Set.Count == 0) return new List<Double3>();

            var contour = TraceContour(true);
            return contour.ConvertAll(entry => entry.Position);
        }
        
        /// <summary>
        /// Splits the cell collection into separate connected components and returns polygons.
        /// Returns a list of polygons, one per connected region.
        /// </summary>
        public List<List<Double3>> ToPolygons() {
            var components = GetConnectedComponents();
            var polygons = new List<List<Double3>>();
            foreach (var component in components) {
                var subCollection = new CellCollection(Dual, component);
                subCollection.Boundary = subCollection.TraceBoundary();
                var polygon = subCollection.ToPolygon();
                if (polygon.Count >= 3) polygons.Add(polygon);
            }
            return polygons;
        }
        
        /// <summary>
        /// Finds all connected components in the cell set using BFS.
        /// </summary>
        public List<HashSet<int>> GetConnectedComponents() {
            var components = new List<HashSet<int>>();
            var visited = new HashSet<int>();
            
            foreach (var startCell in Set) {
                if (visited.Contains(startCell)) continue;
                
                // BFS to find all connected cells
                var component = new HashSet<int>();
                var queue = new Queue<int>();
                queue.Enqueue(startCell);
                
                while (queue.Count > 0) {
                    var cell = queue.Dequeue();
                    if (!component.Add(cell)) continue;
                    visited.Add(cell);
                    
                    foreach (var neighbor in Dual.Neighbourhood[cell]) {
                        if (Set.Contains(neighbor) && !visited.Contains(neighbor)) {
                            queue.Enqueue(neighbor);
                        }
                    }
                }
                
                components.Add(component);
            }
            
            return components;
        }

        #endregion
        
        #region ???

        public Double3 GetCentre() {
            Double3 collectionCentre = Double3.zero;
            
            var dual = Dual;
            foreach (int cellIndex in Set) collectionCentre += dual.GetCell(cellIndex).Centre;
            collectionCentre = (collectionCentre / Set.Count).normalized;

            return collectionCentre;
        }
        
        
        #endregion

        #region Expansion and Growth

        public enum FrontierType {
            Random,
            Noise
        }
        
        public struct FrontierOptions {
            public Random.Options? Random;
            public FrontierType? Type;
            
            public FrontierOptions(float randomness) {
                Random = new Random.Options(randomness);
                Type = FrontierType.Noise;
            }
            
            public FrontierOptions(FrontierType type, float randomness, int? seed = null) {
                Random = new Random.Options(randomness, seed);
                Type = type;
            }
        }
        
        /// <summary>
        /// Grow a set of cells outward by a given radius.
        /// </summary>
        public HashSet<int> Grow(int radius, FrontierOptions? options = null) {
            // Start result set with current set
            var result = new HashSet<int>(Set);
            if (radius <= 0) return result;

            // Prepare indices for frontier growth
            options ??= new FrontierOptions();
            
            var type = options?.Type ?? FrontierType.Noise;
            var seed = options?.Random?.Seed ?? (int)(UnityEngine.Random.value * int.MaxValue);
            var randomness = options?.Random?.Weight;
            var randomNumberGenerator = new System.Random(seed);
            
            var includeChance = Mathf.Clamp01((float)(randomness.HasValue ? 1f - Mathf.Clamp01((float)randomness.Value) : 1d)) * 0.5;
            
            var frontier = new List<int>(Set);
            
            // Track rejected candidates for reconsideration in subsequent waves
            var rejectedCandidates = new HashSet<int>();
            
            int cellCount = Math.Min(Dual.Cells.Length, (int)10e6);
            var noiseCache = new double[cellCount];
            var noiseCacheFlag = new bool[cellCount];

            var perlinNoise = new PerlinNoise3D(seed);
            
            for (int wave = 1; wave <= radius; wave++) {
                // 1. Build raw next frontier from current frontier + reconsider rejected candidates
                var candidates = new List<int>();
                var candidatesSet = new HashSet<int>();
                
                // Add previously rejected candidates for reconsideration
                foreach (var cell in rejectedCandidates) {
                    if (!result.Contains(cell)) {
                        candidates.Add(cell);
                        candidatesSet.Add(cell);
                    }
                }
                rejectedCandidates.Clear();
                
                foreach (var cell in frontier) {
                    foreach(var neighbour in Dual.Neighbourhood[cell]) {
                        if (candidatesSet.Contains(neighbour) || result.Contains(neighbour)) continue;
                        candidates.Add(neighbour);
                        candidatesSet.Add(neighbour);
                    }
                }
                
                if (candidates.Count == 0) break; // nothing more to grow
                
                // 2. Initial filtering pass
                var nextWave = new List<int>();
                var nextWaveSet = new HashSet<int>();
                var pendingCandidates = new HashSet<int>(); // candidates not yet decided

                if (randomness is null or 0) {
                    // No randomness - include all candidates
                    foreach(var cell in candidates) {
                        nextWave.Add(cell);
                        nextWaveSet.Add(cell);
                    }
                } else if (type == FrontierType.Random) {
                    // RANDOM GROWTH — random chance to include each neighbouring cell in wave
                    foreach(var cell in candidates) {
                        // Random inclusion check
                        if (randomNumberGenerator.NextDouble() < includeChance) {
                            nextWave.Add(cell);
                            nextWaveSet.Add(cell);
                        } else {
                            pendingCandidates.Add(cell);
                        }
                    }
                } else {
                    // NOISE-BASED GROWTH
                    Debug.Assert(randomness is not null or 0, "Randomness must be set for fractal growth.");
                    
                    // Calculate wave frequency
                    double t = radius > 0 ? (double)wave / radius : 0.0;
                    double baseThreshold = 1.0 - 0.5 * (t * t);
                    float baseFrequency = 1.5f;
                    float highFrequency = 5.0f;
                    double frequency = DoubleUtils.Lerp(baseFrequency, highFrequency, randomness ?? 0);
                    
                    foreach (var cell in candidates) {
                        if (randomness <= 0) {
                            nextWave.Add(cell);
                            nextWaveSet.Add(cell);
                            continue;
                        }

                        // Noise-based filtering
                        if (!noiseCacheFlag[cell]) {
                            noiseCache[cell] = Math.Clamp(perlinNoise.Sample(Dual.Cells[cell].Centre * frequency), -1d, 1d);
                            noiseCacheFlag[cell] = true;
                        }
                        double noise = noiseCache[cell];
                        double landAffinity = 0.5 * (noise + 1.0);
                        double sharpness = DoubleUtils.Lerp(1.0, 2.5, randomness ?? 0);
                        landAffinity = Math.Pow(landAffinity, 1d / sharpness);

                        if (landAffinity <= baseThreshold) {
                            nextWave.Add(cell);
                            nextWaveSet.Add(cell);
                        } else {
                            pendingCandidates.Add(cell);
                        }
                    }
                }
                
                // 3. Within-wave cascade: repeatedly add pending candidates that are now surrounded
                //    This catches candidates that became surrounded due to other candidates being added
                if (pendingCandidates.Count > 0) {
                    bool addedAny;
                    do {
                        addedAny = false;
                        var toAdd = new List<int>();
                        
                        foreach (var cell in pendingCandidates) {
                            var neighbourhood = Dual.Neighbourhood[cell];
                            int solidNeighbors = 0;
                            foreach (var n in neighbourhood) {
                                if (result.Contains(n) || nextWaveSet.Contains(n)) solidNeighbors++;
                            }
                            
                            // If surrounded by >= 4 solid neighbors, must include to prevent hole
                            if (solidNeighbors >= 4) {
                                toAdd.Add(cell);
                            }
                        }
                        
                        foreach (var cell in toAdd) {
                            nextWave.Add(cell);
                            nextWaveSet.Add(cell);
                            pendingCandidates.Remove(cell);
                            addedAny = true;
                        }
                    } while (addedAny && pendingCandidates.Count > 0);
                    
                    // Track remaining rejected candidates for next wave
                    foreach (var cell in pendingCandidates) {
                        rejectedCandidates.Add(cell);
                    }
                }
                
                // 4. Add wave to result, and set as new frontier
                result.UnionWith(nextWave);
                frontier = nextWave;

                if (frontier.Count == 0) break; // growth "died out"
            }
            
            return result;
        }

        public HashSet<int> Shrink(int radius, FrontierOptions? options = null) {
            var result = new HashSet<int>(Set);
            if (radius <= 0 || result.Count == 1) return result;
            
            options ??= new FrontierOptions();
            
            var type = options?.Type ?? FrontierType.Noise;
            var seed = options?.Random?.Seed ?? (int)(UnityEngine.Random.value * int.MaxValue);
            var randomness = options?.Random?.Weight;
            var randomNumberGenerator = new System.Random(seed);
            
            var removeChance = Mathf.Clamp01((float)(randomness.HasValue ? 1f - Mathf.Clamp01((float)randomness.Value) : 1d)) * 0.5;
            
            // Track cells we decided NOT to remove - they may need reconsidering
            var retainedBoundaryCells = new HashSet<int>();

            for (int wave = 1; wave <= radius; wave++) {
                // Get current boundary (including previously retained cells that are now on boundary)
                var currentBoundary = new HashSet<int>(TraceBoundary(Dual, result, false));
                
                // Re-add retained boundary cells that are still on the boundary
                foreach (var cell in retainedBoundaryCells) {
                    if (result.Contains(cell) && currentBoundary.Contains(cell)) {
                        // Still on boundary - will be reconsidered
                    }
                }
                retainedBoundaryCells.Clear();
                
                var frontier = currentBoundary.ToList();
                if (frontier.Count == 0) break;
                
                // 1. Initial filtering pass - decide which cells to remove
                var toRemove = new HashSet<int>();
                var pendingCells = new HashSet<int>(); // cells not yet decided
                
                if (randomness is null or 0) {
                    // No randomness - remove all boundary cells
                    foreach (var cell in frontier) {
                        toRemove.Add(cell);
                    }
                } else if (type == FrontierType.Random) {
                    // RANDOM SHRINK — random chance to remove each boundary cell
                    foreach (var cell in frontier) {
                        if (randomNumberGenerator.NextDouble() < removeChance) {
                            toRemove.Add(cell);
                        } else {
                            pendingCells.Add(cell);
                        }
                    }
                } else {
                    throw new Exception("Unsupported shrink type: " + type);
                }
                
                // 2. Within-wave cascade: check if pending cells would become isolated
                //    A cell that's not being removed but would only have <= 2 neighbors remaining
                //    after the removal should also be removed to prevent protrusions
                if (pendingCells.Count > 0) {
                    bool addedAny;
                    do {
                        addedAny = false;
                        var toAlsoRemove = new List<int>();
                        
                        foreach (var cell in pendingCells) {
                            var neighbourhood = Dual.Neighbourhood[cell];
                            int remainingNeighbors = 0;
                            foreach (var n in neighbourhood) {
                                // Will this neighbor remain after removal?
                                if (result.Contains(n) && !toRemove.Contains(n)) {
                                    remainingNeighbors++;
                                }
                            }
                            
                            // If cell would only have <= 2 neighbors remaining, remove it too
                            // (would create a thin protrusion)
                            if (remainingNeighbors <= 2) {
                                toAlsoRemove.Add(cell);
                            }
                        }
                        
                        foreach (var cell in toAlsoRemove) {
                            toRemove.Add(cell);
                            pendingCells.Remove(cell);
                            addedAny = true;
                        }
                    } while (addedAny && pendingCells.Count > 0);
                    
                    // Track retained boundary cells for next wave
                    foreach (var cell in pendingCells) {
                        retainedBoundaryCells.Add(cell);
                    }
                }
                
                // 3. Remove the cells from result
                if (toRemove.Count == 0) break;
                result.ExceptWith(toRemove);
                
                if (result.Count <= 1) break; // Don't shrink to nothing
            }
            
            return result;
        }

        #endregion

        #region Boundary and Contours

        /// <summary>
        /// Traces the outer boundary of a set of cells by walking the perimeter.
        /// Returns boundary vertices ordered to form a closed polygon.
        /// Uses boundary-walking algorithm for O(b) complexity instead of O(b log b) sorting.
        /// </summary>
        public List<int> TraceBoundary(bool sort = false) => TraceBoundary(Dual, Set, sort);
            
        /// <summary>
        /// Traces the outer boundary of a set of cells by walking the perimeter.
        /// Returns boundary vertices ordered to form a closed polygon.
        /// Uses boundary-walking algorithm for O(b) complexity instead of O(b log b) sorting.
        /// </summary>
        public static List<int> TraceBoundary(Dual Dual, HashSet<int> Set, bool sort = false) {
            if (Set == null || Set.Count == 0) return new List<int>();
            
            // Step 1: Identify all boundary cells (cells with at least one neighbor outside the set)
            var boundarySet = new HashSet<int>();
            foreach (int cellIndex in Set) {
                var neighbourhood = Dual.Neighbourhood[cellIndex];
                if (neighbourhood.Any(neighbour => !Set.Contains(neighbour))) boundarySet.Add(cellIndex);
            }
            
            if (boundarySet.Count == 0) return new List<int>();
            if (boundarySet.Count == 1) return new List<int>(boundarySet);
            
            if (!sort) return boundarySet.ToList();
            var sorted = SortByPolarAngleWithData(boundarySet.ToList(), i => Dual.GetCell(i).Centre);
            return sorted.ConvertAll(index => index);
        }
        
        
        /// <summary>
        /// Traces the outer contour by extracting the external vertices of a cell's polygon.
        /// Returns vertices with their associated outward cell reference for offset calculations.
        /// </summary>
        /// <param name="Dual"></param>
        /// <param name="Boundary"></param>
        /// <returns>List of vertices with their outward cell indices (B cell)</returns>
        public List<(Double3 Position, int Cell, Double3 Vector)> TraceContour(bool outer = true) {
            // 1. Extract frontier edges from cell boundary
            var boundarySet = new HashSet<int>(Boundary);
            var edges = new List<(int a, int b, int d0, int d1)>(); // ABD -> BCD, D is the cell center, the rest are D's neighbours
            
            var referenceCellToEdges = new Dictionary<int, List<int>>(); // maps each reference cell to the edge index that touches it
            void RecordEdge(int a, int b, int d, int d1) {
                int edgeIndex = edges.Count;
                
                // int d1 = boundarySet.Contains(d) ? d : -1;
                // store canonical form
                edges.Add((a, b, d0: d, d1));
                
                if (!referenceCellToEdges.ContainsKey(a)) referenceCellToEdges[a] = new List<int>();
                referenceCellToEdges[a].Add(edgeIndex);

                if (d1 != -1) {
                    if (!referenceCellToEdges.ContainsKey(b)) referenceCellToEdges[b] = new List<int>();
                    referenceCellToEdges[b].Add(edgeIndex);
                }
                
                
                // if (!referenceCellToEdges.ContainsKey(c)) referenceCellToEdges[c] = new List<int>();
                // referenceCellToEdges[c].Add(edge);
            }

            (int index, int offset) previousB = (-1, 0);
            for (int i = 0; i < Boundary.Count; i++) {
                int D = Boundary[i];
                var neighbours = Dual.Neighbourhood[D];

                // Find starting index: if previousB exists in neighbours, start from there
                int startIndex = 0;
                for (int offset = 0; offset < neighbours.Length; offset++) {
                    int a = (startIndex + offset) % neighbours.Length;
                    int b = (a + 1) % neighbours.Length;

                    int A = neighbours[a];
                    int B = neighbours[b];

                    // find neighbouring vertex across edge ABD->BCD
                    // ... wouldnt this just be "B"?

                    // if neighbor is outside region => this edge is a boundary edge
                    // C is only relevant if we want the NEXT vertex too, to get the edge
                    // since we are sorting by polar angle at the end, not relevant here

                    // counter reference === cell reference "B" to calculate centroid
                    bool isContourReference = outer ? !Set.Contains(B) : (!boundarySet.Contains(B) && Set.Contains(B));
                    if (!isContourReference) continue;

                    // if "A" is part of the boundary, consider it as secondary cell centre for vector calculation
                    int D1 = boundarySet.Contains(A) ? A : -1;
                    RecordEdge(A, B, D, D1); // build edge adjacency structure for ordered walking

                    previousB = (B, D1 != -1 ? -1 : 0);
                }
            }
            boundarySet.Clear();
            
            var contour = new List<(Double3 Position, int Cell, Double3 Vector)>();
            void AddToContour((int a, int b, int d0, int d1) edge) {
                var A = Dual.Cells[edge.a].Centre;
                var B = Dual.Cells[edge.b].Centre;
                var D = Dual.Cells[edge.d0].Centre;
                // ABD -> BCD
                var v1 = ((A + B + D) / 3d).normalized;
                
                // Calculate average cell centre for vector
                Double3 D1 = edge.d1 == -1 ? Double3.zero : Dual.Cells[edge.d1].Centre;
                double N = edge.d1 == -1 ? 1 : 2;
                Double3 V0 = (D + D1) / N;
                var V = (v1 - V0) * N;
                
                // Store vertex with its outward cell reference (B cell)
                contour.Add((Position: v1, Cell: edge.d0, Vector: V));
            }

            int iteration = -1;
            int currentEdge = 0;
            var visited = new HashSet<int>();
            while (visited.Count < edges.Count) {
                iteration++;
                
                var edge = edges[currentEdge];
                if (visited.Add(currentEdge)) AddToContour(edge);
                
                // choose next edge
                int nextReferenceCell = edge.b;
                int nextEdge = -1;
                if (referenceCellToEdges.TryGetValue(nextReferenceCell, out List<int> nextEdges)) {
                    List<int> sameCell = new List<int>();
                    List<int> differentCell = new List<int>();

                    var _nextEdges = nextEdges.ConvertAll(index => edges[index]);
                    foreach (var index in nextEdges) {
                        if (visited.Contains(index)) continue;
                        if (edges[index].d0 == edge.d0 || edges[index].d1 == edge.d0) sameCell.Add(index);
                        else differentCell.Add(index);
                    }

                    var unvisited = new List<int>(sameCell);
                    unvisited.AddRange(differentCell);
                    
                    if (unvisited.Count > 0) nextEdge = unvisited[0];
                }
                
                if (nextEdge == -1) {
                    if (visited.Count < edges.Count) {
                        for (int i = 0; i < edges.Count; i++) {
                            if (visited.Contains(i)) continue;
                            nextEdge = i;
                            break;
                        }
                    }
                    
                    if (nextEdge == -1) break; // All edges visited or no more edges to process
                }
                // nextEdge = currentEdge + 1;
                currentEdge = nextEdge;
            }
            
            return contour;
            
            // 2. Walk the boundary edges in order to build ordered contour
            // while (visited.Count < edges.Count) {
            //     if (!visited.Add(currentEdge)) break;
            //
            //     // Calculate vertex for current edge (keep existing logic)
            //     var edge = edges[currentEdge];
            //     var A = dualMesh.Cells[edge.a].Centre;
            //     var B = dualMesh.Cells[edge.b].Centre;
            //     var D = dualMesh.Cells[edge.d0].Centre;
            //     // ABD -> BCD
            //     var v1 = ((A + B + D) / 3d).normalized;
            //     
            //     // Calculate average cell centre for vector
            //     Double3 D1 = edge.d1 == -1 ? Double3.zero : dualMesh.Cells[edge.d1].Centre;
            //     double N = edge.d1 == -1 ? 1 : 2;
            //     Double3 V0 = (D + D1) / N;
            //     var V = (v1 - V0) * N;
            //     
            //     // Store vertex with its outward cell reference (B cell)
            //     contour.Add((Position: v1, Cell: edge.d0, Vector: V));
            //     
            //     // Find next edge: where nextEdge.a == currentEdge.b
            //     int nextReferenceCell = edge.b;
            //     int nextEdge = -1;
            //     if (referenceCellToEdges.TryGetValue(nextReferenceCell, out List<int> nextEdges)) {
            //         foreach (var candidate in nextEdges) {
            //             if (!visited.Contains(candidate) && edges[candidate].a == nextReferenceCell) {
            //                 nextEdge = candidate;
            //                 break;
            //             }
            //         }
            //     }
            //
            //     if (nextEdge == -1) {
            //         // End of current chain - check if there are unvisited edges
            //         if (visited.Count < edges.Count) {
            //             // Find first unvisited edge and continue from there
            //             for (int i = 0; i < edges.Count; i++) {
            //                 if (!visited.Contains(i)) {
            //                     nextEdge = i;
            //                     break;
            //                 }
            //             }
            //         }
            //         
            //         if (nextEdge == -1) break; // All edges visited or no more edges to process
            //     }
            //     currentEdge = nextEdge;
            // }

            if (visited.Count < edges.Count) {
                throw new Exception("Contour walk failed!");
            }

            return contour;
            // return SortByPolarAngleWithData(contour, p => p.Position);
        }

        public List<(Double3 Centroid, Double3 Offset)> _TraceContour(bool outer, double offset) {
            List<(Double3 Centroid, Double3 Offset)> contour = new();
                    
            // 1. Extract contour centroids from cell boundary (as reference cell, since we can reference cell > triangle > centroid)
            var boundarySet = new HashSet<int>(Boundary);
            var centroids = new List<(int I, int n, int inSetA)>(); // I === cell index; n === neighbour index 
            var cellToCentroids = new Dictionary<int, List<int>>(); // maps some weirdly specific neighbouring cells (A and maybe B) to centroid
            
            for (int i = 0; i < Boundary.Count; i++) {
                int I = Boundary[i]; // cell centre vertex
                var neighbourhood = Dual.Neighbourhood[I];

                for (int j = 0; j < neighbourhood.Length; j++) {
                    int a = j;
                    int b = (j + 1) % neighbourhood.Length;

                    // ABI === triangle. It's centroid is party of the boundary for cell I
                    int A = neighbourhood[a];
                    int B = neighbourhood[b];
                    
                    // counter reference === cell reference "B" to calculate centroid
                    bool isContourReference = outer ? !Set.Contains(B) : (!boundarySet.Contains(B) && Set.Contains(B));
                    if (!isContourReference) continue;
                    
                    bool isAInSet = boundarySet.Contains(A);

                    int centroidIndex = centroids.Count;
                    centroids.Add((I, b, isAInSet ? A : -1));

                    // Map cells to centroids
                    if (!cellToCentroids.ContainsKey(A)) cellToCentroids[A] = new List<int>();
                    cellToCentroids[A].Add(centroidIndex);

                    if (isAInSet) {
                        if (!cellToCentroids.ContainsKey(B)) cellToCentroids[B] = new List<int>();
                        cellToCentroids[B].Add(centroidIndex);
                    }

                }
            }
            
            boundarySet.Clear(); // kill boundary set for performance
            
            // (Visit each centroid)
            var visitedIndexes = new HashSet<int>();
            int currentCentroidIndex = 0; // vertexIndex % 2 == 0 ? 0 : 1;
            while (visitedIndexes.Count < centroids.Count) {
                var centroid = centroids[currentCentroidIndex];
                        
                var neighbourhood = Dual.Neighbourhood[centroid.I];
                var n_1 = (centroid.n - 1 + neighbourhood.Length) % neighbourhood.Length;
                            
                var triangle = new[] { neighbourhood[n_1], neighbourhood[centroid.n], centroid.I };
                            
                var A = Dual.Cells[triangle[0]].Centre; // who knows
                var B = Dual.Cells[triangle[1]].Centre; // always contour
                var I = Dual.Cells[triangle[2]].Centre; // always set

                bool isAInSet = centroid.inSetA != -1;

                // 2. On first visit, just add centroid to contour
                if (visitedIndexes.Add(currentCentroidIndex)) {
                    var c = ((A + B + I) / 3d).normalized; // centroid effective position
                    
                    // Classify centroids by their reference cells
                    var kp = new List<int>();
                    var kn = new List<int>();
                    for (int j = 0; j < 3; j++) {
                        int k = -1;
                        if (outer) {
                            // B === always outside of the set
                            if (j == 1) k = 1;
                            // I === cell centre, always inside set
                            else if (j == 2) k = 0;
                            // A === could be outside of the set
                            else if (j == 0) k = !isAInSet ? 1 : 0;
                        } else throw new Exception("Not implemented");

                        if (k == 1) kp.Add(triangle[j]);
                        else if (k == 0) kn.Add(triangle[j]);
                    }
                    
                    // Based on classification, choose final points for contour
                    var kl = (offset < 0 ? kn : kp);
                    if (kl.Count == 1) {
                        contour.Add((Centroid: c, Offset: Dual.Cells[kl[0]].Centre));
                    } else {
                        var ca0 = Dual.Cells[kl[0]].Centre;
                        var ca1 = Dual.Cells[kl[1]].Centre;
                        contour.Add((Centroid: c, Offset: CellCollection.CalculateMidpoint(c, ca0, ca1)));
                    }
                    
                    // Handles.color = HandlesHelper.COLORS[(contourPoints.Count) % HandlesHelper.COLORS.Length];
                    // Handles.DrawSolidDisc(sk.ToVector3() * radius, sk.normalized.ToVector3(), radius * 0.01f * 0.125f);
                }
                
                // 3. Choose next edge
                int nextReferenceCell = triangle[1]; // B
                int nextEdge = -1;
                if (cellToCentroids.TryGetValue(nextReferenceCell, out var nextCentroids)) {
                    List<int> sameCell = new List<int>();
                    List<int> differentCell = new List<int>();

                    var _nextCentroids = nextCentroids.Select(centroidIndex => {
                        var (I, n, inSetA) = centroids[centroidIndex];
                        var neighbourhood = Dual.Neighbourhood[I];
                        return (neighbourhood[(n - 1 + neighbourhood.Length) % neighbourhood.Length], neighbourhood[n]);
                    }).ToList();
                    
                    foreach (int centroidIndex in nextCentroids) {
                        if (visitedIndexes.Contains(centroidIndex)) continue;
                        
                        var definition = centroids[centroidIndex];
                        if (definition.I == triangle[2] || definition.inSetA == triangle[2]) sameCell.Add(centroidIndex);
                        else differentCell.Add(centroidIndex);
                    }

                    var unvisited = new List<int>(sameCell);
                    unvisited.AddRange(differentCell);
            
                    if (unvisited.Count > 0) nextEdge = unvisited[0];
                }
        
                if (nextEdge == -1) {
                    if (visitedIndexes.Count < centroids.Count) {
                        for (int i = 0; i < centroids.Count; i++) {
                            if (visitedIndexes.Contains(i)) continue;
                            nextEdge = i;
                            break;
                        }
                    }
            
                    if (nextEdge == -1) break; // All edges visited or no more edges to process
                }
                
                currentCentroidIndex = nextEdge;
            }

            return contour;
        }
        
        public static Double3 CalculateMidpoint(Double3 c, Double3 s0, Double3 s1) {
            // 1. Get the spherical arc distances from c to s0 and s1
            double arcDist0 = Math.Acos(Math.Clamp(Double3.Dot(c, s0), -1.0, 1.0));
            double arcDist1 = Math.Acos(Math.Clamp(Double3.Dot(c, s1), -1.0, 1.0));
            double avgArcDist = (arcDist0 + arcDist1) / 2.0;
                        
            // 2. Find the direction from c toward the midpoint between s0 and s1
            var midpointDirection = Double3.Slerp(s0, s1, 0.5);
                        
            // 3. Use Slerp from c toward midpoint direction with the average arc distance
            double arcDistance = Math.Acos(Math.Clamp(Double3.Dot(c, midpointDirection), -1.0, 1.0));
            double t = avgArcDist / arcDistance;
            return Double3.SlerpUnclamped(c, midpointDirection, t);
        }
        
        #endregion
    }
}
