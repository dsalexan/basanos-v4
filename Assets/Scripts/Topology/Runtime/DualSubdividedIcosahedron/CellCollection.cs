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

            // 1. Normalize carterian points to triangle centroids
            var triangles = Primal.GetCentroidsForPoints(cartesianPolygon);
            var centroidPolygon = triangles.ConvertAll(triangle => triangle.centroid);
            triangles.Clear();
            
            // 2. Calculate centre of polygon as a starting point
            var centre = Double3.zero;
            double maxDistFromCenter = 0;
            foreach (var p in cartesianPolygon) centre += p;
            centre = (centre / cartesianPolygon.Count).normalized;
            foreach (var p in cartesianPolygon) {
                double dist = Double3.Distance(centre, p);
                if (dist > maxDistFromCenter) maxDistFromCenter = dist;
            }
            
            // 3. Find closest vertex to centre
            var centerTriangle = Primal.GetTriangle(centre);
            var triangleVertices = centerTriangle.GetVertices();
            
            Vertex closestVertex = triangleVertices[0];
            double closestDist = Double3.Distance(centre, Primal.GetVertex(triangleVertices[0]));
            for (int v = 1; v < triangleVertices.Length; v++) {
                double dist = Double3.Distance(centre, Primal.GetVertex(triangleVertices[v]));
                if (dist < closestDist) {
                    closestDist = dist;
                    closestVertex = triangleVertices[v];
                }
            }
            
            // 4. Calculate expansion depth based on polygon size
            //      Cell spacing ≈ icosahedron edge length (1.051) / frequency, on unit sphere
            int frequency = 1 << resolution;
            double cellSpacing = 1.051 / frequency;
            int expansionDepth = (int)Math.Ceiling(maxDistFromCenter / cellSpacing) + 1; // +2 for safety buffer
            
            // 5. Get candidate cells: start from closest vertex (by index) and expand outward
            collection.Set.Add(Dual.GetCellByVertex(closestVertex).Index);
            var candidateCells = collection.Grow(expansionDepth);
                
            // 6. Find cells that have boundary centroids inside the polygon
            collection.Set = Dual.GetCellsWithinPolygon(centroidPolygon, candidateCells);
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
            
            int cellCount = Math.Min(Dual.Cells.Length, (int)10e6);
            var noiseCache = new double[cellCount];
            var noiseCacheFlag = new bool[cellCount];

            var perlinNoise = new PerlinNoise3D(seed);
            
            for (int wave = 1; wave <= radius; wave++) {
                // 1. Build raw next frontier from current frontier
                var candidates = new List<int>();
                var candidatesSet = new HashSet<int>();
                foreach (var cell in frontier) {
                    foreach(var neighbour in Dual.Neighbourhood[cell]) {
                        if (candidatesSet.Contains(neighbour) || result.Contains(neighbour)) continue;
                        candidates.Add(neighbour);
                        candidatesSet.Add(neighbour);
                    }
                }
                
                if (candidates.Count == 0) break; // nothing more to grow
                
                // 2. Filter next wave
                var nextWave = new List<int>();
                var nextWaveSet = new HashSet<int>();

                if (randomness is null or 0) {
                    foreach(var cell in candidates) {
                        nextWave.Add(cell);
                        nextWaveSet.Add(cell);
                    }
                } else if (type == FrontierType.Random) {
                    // RANDOM GROWTH — random change to include each neighbouring cell in wave
                    foreach(var cell in candidates) {
                        if (randomNumberGenerator.NextDouble() < includeChance) {
                            nextWave.Add(cell);
                            nextWaveSet.Add(cell);
                        }
                    }
                } else {
                    // 2. Apply fractal/random filter to the nextWave
                    Debug.Assert(randomness is not null or 0, "Randomness must be set for fractal growth.");
                    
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
                    double frequency = DoubleUtils.Lerp(baseFrequency, highFrequency, randomness ?? 0);
                    
                    foreach (var cell in candidates) {
                        // (pure BFS)
                        if (randomness <= 0) {
                            nextWave.Add(cell);
                            nextWaveSet.Add(cell);
                            continue;
                        }

                        // --- 1) Hole-filling / smoothing: if almost surrounded, always keep ---
                        var neighbourhood = Dual.Neighbourhood[cell];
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
                            noiseCache[cell] = Math.Clamp(perlinNoise.Sample(Dual.Cells[cell].Centre * frequency), -1d, 1d);
                            noiseCacheFlag[cell] = true;
                        }
                        double noise = noiseCache[cell];
                        
                        // Convert to "land affinity" in [0, 1] (0: sea, 1: land)
                        //       We build a landAffinity value in [0,1] where high = easier to grow.
                        double landAffinity = 0.5 * (noise + 1.0);
                        
                        // Optionally sharpen landAffinity to create clearer land/sea bands:
                        double sharpness = DoubleUtils.Lerp(1.0, 2.5, randomness ?? 0);
                        landAffinity = Math.Pow(landAffinity, 1d / sharpness);

                        double effectiveThreshold = baseThreshold;
                        if (landAffinity <= effectiveThreshold) nextWave.Add(cell);
                    }
                }
                
                // 3. Add wave to result, and set as new frontier
                result.UnionWith(nextWave);
                frontier = nextWave;

                if (frontier.Count == 0) break; // growth "died out"
            }
            
            return result;
        }
        
        /// <summary>
        /// Grow a set of cells outward by a given radius.
        /// </summary>
        public HashSet<int> _Grow(int radius, Random.Options? fractal = null) {
            // 1. Start result set with current set
            var result = new HashSet<int>(Set);
            if (radius <= 0) return result;
            
            //
            //
            //
            //
            //
            //

            bool useFractal = fractal.HasValue && fractal.Value.Weight > 0;
            if (!useFractal) {
                float? includeChance = 0.5f;
                float chance = Mathf.Clamp01(includeChance ?? 1f);
                var frontier = new HashSet<int>(Set);
                for (int d = 0; d < radius; d++) {
                    var newFrontier = new HashSet<int>();
                    foreach (var cellIndex in frontier) {
                        var neighbors = Dual.Neighbourhood[cellIndex];
                        foreach (var neighborIndex in neighbors) {
                            if (result.Contains(neighborIndex)) continue;
                            if (chance < 1f && UnityEngine.Random.value > chance) continue;
                            result.Add(neighborIndex);
                            newFrontier.Add(neighborIndex);
                        }
                    }
                    frontier = newFrontier;
                    if (frontier.Count == 0) break;
                }
                return result;
            }

            var options = fractal.Value;
            var frontierFractal = new List<int>(Set);
            result.UnionWith(Set);
            
            int cellCount = Math.Min(Dual.Cells.Length, (int)10e6);
            var noiseCache = new double[cellCount];
            var noiseCacheFlag = new bool[cellCount];

            var perlinNoise = new PerlinNoise3D(options.Seed ?? (int)(UnityEngine.Random.value * int.MaxValue));

            for (int wave = 1; wave <= radius; wave++) {
                // 1. Build raw next frontier from current frontier
                var candidates = new List<int>();
                var candidatesSet = new HashSet<int>();
                
                foreach (var cell in frontierFractal) {
                    var neighbourhood = Dual.Neighbourhood[cell];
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
                double frequency = DoubleUtils.Lerp(baseFrequency, highFrequency, options.Weight);
                
                var nextWave = new List<int>();
                var nextWaveSet = new HashSet<int>();
                
                foreach (var cell in candidates) {
                    // (pure BFS)
                    if (options.Weight <= 0) {
                        nextWave.Add(cell);
                        nextWaveSet.Add(cell);
                        continue;
                    }

                    // --- 1) Hole-filling / smoothing: if almost surrounded, always keep ---
                    var neighbourhood = Dual.Neighbourhood[cell];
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
                        noiseCache[cell] = Math.Clamp(perlinNoise.Sample(Dual.Cells[cell].Centre * frequency), -1d, 1d);
                        noiseCacheFlag[cell] = true;
                    }
                    double noise = noiseCache[cell];
                    
                    // Convert to "land affinity" in [0, 1] (0: sea, 1: land)
                    //       We build a landAffinity value in [0,1] where high = easier to grow.
                    double landAffinity = 0.5 * (noise + 1.0);
                    
                    // Optionally sharpen landAffinity to create clearer land/sea bands:
                    double sharpness = DoubleUtils.Lerp(1.0, 2.5, options.Weight);
                    landAffinity = Math.Pow(landAffinity, 1d / sharpness);

                    double effectiveThreshold = baseThreshold;
                    if (landAffinity <= effectiveThreshold) nextWave.Add(cell);
                }
                
                // DO NOT REMOVE THIS COMMENTS EVER!!!!!!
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
                frontierFractal = nextWave;

                if (frontierFractal.Count == 0) break; // growth "died out"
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
            
            var frontier = new List<int>(TraceBoundary());

            for (int wave = 1; wave <= radius; wave++) {
                var filteredFrontier = new List<int>();
                var filteredFrontierSet = new HashSet<int>();
                
                // 1. Filter frontier (since frontier will be removed from result later)
                if (randomness is null or 0) {
                    foreach(var cell in frontier) {
                        filteredFrontier.Add(cell);
                        filteredFrontierSet.Add(cell);
                    }
                } else if (type == FrontierType.Random) {
                    // RANDOM GROWTH — random change to remove frontier cell from result
                    foreach (var cell in frontier) {
                        if (randomNumberGenerator.NextDouble() < removeChance) {
                            filteredFrontier.Add(cell);
                            filteredFrontierSet.Add(cell);
                        }
                    }
                } else throw new Exception("Unsupported growth type: " + type);

                // 2. Remove frontier from result
                result.ExceptWith(filteredFrontierSet);
                frontier = TraceBoundary();
                
                if (filteredFrontier.Count == 0) break;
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
