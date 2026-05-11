using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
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
            Dual = Builder.GetOrBuild(resolution);
            Set = new HashSet<int>();
            Boundary = new List<int>();
            
            Set.UnionWith(cells);
        }
        
        public CellCollection(int resolution, int cell) {
            Dual = Builder.GetOrBuild(resolution);
            Set = new HashSet<int>();
            Boundary = new List<int>();
            
            Set.Add(cell);
        }
        
        public CellCollection(int resolution) {
            Dual = Builder.GetOrBuild(resolution);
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
        /// Canonical single-loop convenience accessor.
        /// Resolves from the deterministic perimeter-loop walk and currently selects the
        /// first loop from the shared loop ordering for compatibility with single-loop callers.
        /// </summary>
        public List<int> TraceOrderedBoundary() => TraceOrderedBoundary(Dual, Set);

        /// <summary>
        /// Returns deterministic ordered perimeter loops for the region.
        /// Each disconnected exterior or hole loop keeps its own loop identity.
        /// </summary>
        public List<List<int>> TraceOrderedBoundaryLoops() => TraceOrderedBoundaryLoops(Dual, Set);

        /// <summary>
        /// Canonical single-loop convenience accessor.
        /// Resolves from the deterministic perimeter-loop walk and currently selects the
        /// first loop from the shared loop ordering for compatibility with single-loop callers.
        /// </summary>
        public static List<int> TraceOrderedBoundary(Dual dual, HashSet<int> set) {
            List<PerimeterLoop> loops = BuildCanonicalPerimeterLoops(dual, set);
            return loops.Count == 0
                ? new List<int>()
                : new List<int>(loops[0].OrderedCells);
        }

        /// <summary>
        /// Returns deterministic ordered perimeter loops for the region.
        /// Each disconnected exterior or hole loop keeps its own loop identity.
        /// </summary>
        public static List<List<int>> TraceOrderedBoundaryLoops(Dual dual, HashSet<int> set) {
            List<PerimeterLoop> loops = BuildCanonicalPerimeterLoops(dual, set);
            return loops.ConvertAll(loop => new List<int>(loop.OrderedCells));
        }

        readonly struct BoundaryVertexKey : IEquatable<BoundaryVertexKey> {
            public BoundaryVertexKey(int a, int b, int c) {
                if (a > b) (a, b) = (b, a);
                if (b > c) (b, c) = (c, b);
                if (a > b) (a, b) = (b, a);

                A = a;
                B = b;
                C = c;
            }

            public int A { get; }
            public int B { get; }
            public int C { get; }

            public bool Equals(BoundaryVertexKey other) => A == other.A && B == other.B && C == other.C;
            public override bool Equals(object obj) => obj is BoundaryVertexKey other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(A, B, C);
        }

        readonly struct BoundarySide {
            public BoundarySide(
                int cell,
                int neighbourIndex,
                int outsideCell,
                BoundaryVertexKey startVertex,
                BoundaryVertexKey endVertex) {
                Cell = cell;
                NeighbourIndex = neighbourIndex;
                OutsideCell = outsideCell;
                StartVertex = startVertex;
                EndVertex = endVertex;
            }

            public int Cell { get; }
            public int NeighbourIndex { get; }
            public int OutsideCell { get; }
            public BoundaryVertexKey StartVertex { get; }
            public BoundaryVertexKey EndVertex { get; }

            public BoundarySide Reverse() => new(Cell, NeighbourIndex, OutsideCell, EndVertex, StartVertex);
        }

        readonly struct OrientedBoundarySide {
            public OrientedBoundarySide(int sideIndex, bool forward) {
                SideIndex = sideIndex;
                Forward = forward;
            }

            public int SideIndex { get; }
            public bool Forward { get; }
        }

        readonly struct PerimeterLoop {
            public PerimeterLoop(List<BoundarySide> orderedSides, List<int> orderedCells) {
                OrderedSides = orderedSides ?? new List<BoundarySide>();
                OrderedCells = orderedCells ?? new List<int>();
                UniqueCellCount = OrderedCells.Count == 0 ? 0 : new HashSet<int>(OrderedCells).Count;
            }

            public List<BoundarySide> OrderedSides { get; }
            public List<int> OrderedCells { get; }
            public int UniqueCellCount { get; }
        }

        public readonly struct ContourSample {
            public ContourSample(Double3 position, int cell, Double3 vector, int sourceIndex) {
                Position = position;
                Cell = cell;
                Vector = vector;
                SourceIndex = sourceIndex;
            }

            public Double3 Position { get; }
            public int Cell { get; }
            public Double3 Vector { get; }
            public int SourceIndex { get; }
        }

        public readonly struct ContourLoop {
            public ContourLoop(
                int loopId,
                IReadOnlyList<int> boundaryCells,
                IReadOnlyList<ContourSample> samples,
                IReadOnlyList<int> sourceIndices) {
                LoopId = loopId;
                BoundaryCells = boundaryCells ?? Array.Empty<int>();
                Samples = samples ?? Array.Empty<ContourSample>();
                SourceIndices = sourceIndices ?? Array.Empty<int>();
            }

            public int LoopId { get; }
            public IReadOnlyList<int> BoundaryCells { get; }
            public IReadOnlyList<ContourSample> Samples { get; }
            public IReadOnlyList<int> SourceIndices { get; }
            public int Count => Samples?.Count ?? 0;
        }

        public readonly struct ContourCorridor {
            public ContourCorridor(int loopId, IReadOnlyList<int> boundaryCells, ContourLoop outerLoop, ContourLoop innerLoop) {
                LoopId = loopId;
                BoundaryCells = boundaryCells ?? Array.Empty<int>();
                OuterLoop = outerLoop;
                InnerLoop = innerLoop;
            }

            public int LoopId { get; }
            public IReadOnlyList<int> BoundaryCells { get; }
            public ContourLoop OuterLoop { get; }
            public ContourLoop InnerLoop { get; }
            public int Count => Math.Min(OuterLoop.Count, InnerLoop.Count);
        }

        static readonly ContourCorridor EmptyContourCorridor = new(
            -1,
            Array.Empty<int>(),
            new ContourLoop(-1, Array.Empty<int>(), Array.Empty<ContourSample>(), Array.Empty<int>()),
            new ContourLoop(-1, Array.Empty<int>(), Array.Empty<ContourSample>(), Array.Empty<int>()));

        /// <summary>
        /// Builds canonical perimeter loops from exposed cell sides and the boundary-vertex
        /// topology they induce. Later contour phases should consume the ordered side walk
        /// rather than reconstructing loop ownership from cell-only convenience lists.
        /// </summary>
        static List<PerimeterLoop> BuildCanonicalPerimeterLoops(Dual dual, HashSet<int> set) {
            if (dual == null || set == null || set.Count == 0) {
                return new List<PerimeterLoop>();
            }

            List<BoundarySide> boundarySides = BuildBoundarySides(dual, set, out Dictionary<BoundaryVertexKey, List<int>> vertexToSideIndices);
            if (boundarySides.Count == 0) {
                return new List<PerimeterLoop>();
            }

            bool[] visitedSides = new bool[boundarySides.Count];
            List<PerimeterLoop> loops = new();

            while (true) {
                int seedSideIndex = FindNextUnvisitedSideIndex(visitedSides);
                if (seedSideIndex < 0) {
                    break;
                }

                List<OrientedBoundarySide> forward = TraversePerimeterLoop(
                    dual,
                    set,
                    boundarySides,
                    vertexToSideIndices,
                    seedSideIndex,
                    forward: true);
                List<OrientedBoundarySide> backward = TraversePerimeterLoop(
                    dual,
                    set,
                    boundarySides,
                    vertexToSideIndices,
                    seedSideIndex,
                    forward: false);

                List<OrientedBoundarySide> chosenTraversal =
                    CompareTraversalSignatures(forward, backward, boundarySides) <= 0
                        ? forward
                        : backward;

                foreach (OrientedBoundarySide step in chosenTraversal) {
                    visitedSides[step.SideIndex] = true;
                }

                loops.Add(BuildPerimeterLoop(chosenTraversal, boundarySides));
            }

            loops.Sort(ComparePerimeterLoops);
            return loops;
        }

        static List<BoundarySide> BuildBoundarySides(
            Dual dual,
            HashSet<int> set,
            out Dictionary<BoundaryVertexKey, List<int>> vertexToSideIndices) {
            List<BoundarySide> boundarySides = new();
            vertexToSideIndices = new Dictionary<BoundaryVertexKey, List<int>>();

            foreach (int cell in set.OrderBy(index => index)) {
                int[] neighbours = dual.Neighbourhood[cell];
                if (neighbours == null || neighbours.Length == 0) {
                    continue;
                }

                for (int neighbourIndex = 0; neighbourIndex < neighbours.Length; neighbourIndex++) {
                    int outsideCell = neighbours[neighbourIndex];
                    if (set.Contains(outsideCell)) {
                        continue;
                    }

                    int prevNeighbour = neighbours[(neighbourIndex - 1 + neighbours.Length) % neighbours.Length];
                    int nextNeighbour = neighbours[(neighbourIndex + 1) % neighbours.Length];

                    BoundarySide side = new(
                        cell,
                        neighbourIndex,
                        outsideCell,
                        new BoundaryVertexKey(cell, prevNeighbour, outsideCell),
                        new BoundaryVertexKey(cell, outsideCell, nextNeighbour));

                    int sideIndex = boundarySides.Count;
                    boundarySides.Add(side);
                    AddIncidentSide(vertexToSideIndices, side.StartVertex, sideIndex);
                    AddIncidentSide(vertexToSideIndices, side.EndVertex, sideIndex);
                }
            }

            return boundarySides;
        }

        static void AddIncidentSide(
            Dictionary<BoundaryVertexKey, List<int>> vertexToSideIndices,
            BoundaryVertexKey vertex,
            int sideIndex) {
            if (!vertexToSideIndices.TryGetValue(vertex, out List<int> indices)) {
                indices = new List<int>();
                vertexToSideIndices[vertex] = indices;
            }

            indices.Add(sideIndex);
        }

        static int FindNextUnvisitedSideIndex(bool[] visitedSides) {
            for (int sideIndex = 0; sideIndex < visitedSides.Length; sideIndex++) {
                if (!visitedSides[sideIndex]) {
                    return sideIndex;
                }
            }

            return -1;
        }

        static List<OrientedBoundarySide> TraversePerimeterLoop(
            Dual dual,
            HashSet<int> set,
            IReadOnlyList<BoundarySide> boundarySides,
            IReadOnlyDictionary<BoundaryVertexKey, List<int>> vertexToSideIndices,
            int seedSideIndex,
            bool forward) {
            List<OrientedBoundarySide> traversal = new();
            int currentSideIndex = seedSideIndex;
            bool currentForward = forward;

            for (int guard = 0; guard <= boundarySides.Count; guard++) {
                traversal.Add(new OrientedBoundarySide(currentSideIndex, currentForward));

                BoundarySide currentSide = boundarySides[currentSideIndex];
                BoundaryVertexKey exitVertex = currentForward ? currentSide.EndVertex : currentSide.StartVertex;
                (int nextSideIndex, bool nextForward) = GetNextTraversalStep(
                    dual,
                    set,
                    boundarySides,
                    vertexToSideIndices,
                    currentSideIndex,
                    currentForward,
                    exitVertex);

                if (nextSideIndex == seedSideIndex && nextForward == forward) {
                    return traversal;
                }

                currentSideIndex = nextSideIndex;
                currentForward = nextForward;
            }

            throw new InvalidOperationException("Deterministic perimeter walk failed to close a loop.");
        }

        static (int SideIndex, bool Forward) GetNextTraversalStep(
            Dual dual,
            HashSet<int> set,
            IReadOnlyList<BoundarySide> boundarySides,
            IReadOnlyDictionary<BoundaryVertexKey, List<int>> vertexToSideIndices,
            int currentSideIndex,
            bool currentForward,
            BoundaryVertexKey sharedVertex) {
            if (!vertexToSideIndices.TryGetValue(sharedVertex, out List<int> incidentSides) || incidentSides.Count < 2) {
                throw new InvalidOperationException("Perimeter walk encountered an open boundary vertex.");
            }

            BoundarySide currentSide = boundarySides[currentSideIndex];
            int[] neighbours = dual.Neighbourhood[currentSide.Cell];
            int continuationOutsideCell;
            int continuationCell;
            if (currentForward) {
                int nextNeighbour = neighbours[(currentSide.NeighbourIndex + 1) % neighbours.Length];
                bool continueIntoAdjacentBoundaryCell = set.Contains(nextNeighbour);
                continuationCell = continueIntoAdjacentBoundaryCell ? nextNeighbour : currentSide.Cell;
                continuationOutsideCell = continueIntoAdjacentBoundaryCell ? currentSide.OutsideCell : nextNeighbour;
            } else {
                int previousNeighbour = neighbours[(currentSide.NeighbourIndex - 1 + neighbours.Length) % neighbours.Length];
                bool continueIntoAdjacentBoundaryCell = set.Contains(previousNeighbour);
                continuationCell = continueIntoAdjacentBoundaryCell ? previousNeighbour : currentSide.Cell;
                continuationOutsideCell = continueIntoAdjacentBoundaryCell ? currentSide.OutsideCell : previousNeighbour;
            }

            int nextSideIndex = -1;
            bool nextForward = true;
            for (int index = 0; index < incidentSides.Count; index++) {
                int candidateIndex = incidentSides[index];
                if (candidateIndex == currentSideIndex) {
                    continue;
                }

                BoundarySide candidate = boundarySides[candidateIndex];
                if (candidate.Cell != continuationCell || candidate.OutsideCell != continuationOutsideCell) {
                    continue;
                }

                nextSideIndex = candidateIndex;
                if (candidate.StartVertex.Equals(sharedVertex)) {
                    nextForward = true;
                    return (nextSideIndex, nextForward);
                }

                if (candidate.EndVertex.Equals(sharedVertex)) {
                    nextForward = false;
                    return (nextSideIndex, nextForward);
                }
            }

            if (nextSideIndex < 0) {
                // Fallback to the old deterministic tie-breaker if a degenerate boundary
                // configuration does not match the expected continuation rule exactly.
                for (int index = 0; index < incidentSides.Count; index++) {
                    int candidateIndex = incidentSides[index];
                    if (candidateIndex == currentSideIndex) {
                        continue;
                    }

                    BoundarySide candidate = boundarySides[candidateIndex];
                    nextSideIndex = candidateIndex;
                    if (candidate.StartVertex.Equals(sharedVertex)) {
                        return (nextSideIndex, true);
                    }

                    if (candidate.EndVertex.Equals(sharedVertex)) {
                        return (nextSideIndex, false);
                    }
                }

                throw new InvalidOperationException("Perimeter walk could not resolve the next boundary side.");
            }

            return (nextSideIndex, nextForward);
        }

        static PerimeterLoop BuildPerimeterLoop(
            IReadOnlyList<OrientedBoundarySide> traversal,
            IReadOnlyList<BoundarySide> boundarySides) {
            List<BoundarySide> orderedSides = new(traversal.Count);
            for (int index = 0; index < traversal.Count; index++) {
                OrientedBoundarySide step = traversal[index];
                BoundarySide side = boundarySides[step.SideIndex];
                orderedSides.Add(step.Forward ? side : side.Reverse());
            }

            List<int> orderedCells = new();
            for (int index = 0; index < orderedSides.Count; index++) {
                int cell = orderedSides[index].Cell;
                if (orderedCells.Count == 0 || orderedCells[^1] != cell) {
                    orderedCells.Add(cell);
                }
            }

            if (orderedCells.Count > 1 && orderedCells[0] == orderedCells[^1]) {
                orderedCells.RemoveAt(orderedCells.Count - 1);
            }

            return new PerimeterLoop(orderedSides, orderedCells);
        }

        static int ComparePerimeterLoops(PerimeterLoop left, PerimeterLoop right) {
            int cellCountComparison = right.UniqueCellCount.CompareTo(left.UniqueCellCount);
            if (cellCountComparison != 0) {
                return cellCountComparison;
            }

            int sideCountComparison = right.OrderedSides.Count.CompareTo(left.OrderedSides.Count);
            if (sideCountComparison != 0) {
                return sideCountComparison;
            }

            int sideComparison = CompareBoundarySideSequences(left.OrderedSides, right.OrderedSides);
            if (sideComparison != 0) {
                return sideComparison;
            }

            return CompareIntSequences(left.OrderedCells, right.OrderedCells);
        }

        static int CompareTraversalSignatures(
            IReadOnlyList<OrientedBoundarySide> left,
            IReadOnlyList<OrientedBoundarySide> right,
            IReadOnlyList<BoundarySide> boundarySides) {
            int count = Math.Min(left.Count, right.Count);
            for (int index = 0; index < count; index++) {
                BoundarySide leftSide = left[index].Forward
                    ? boundarySides[left[index].SideIndex]
                    : boundarySides[left[index].SideIndex].Reverse();
                BoundarySide rightSide = right[index].Forward
                    ? boundarySides[right[index].SideIndex]
                    : boundarySides[right[index].SideIndex].Reverse();

                int sideComparison = CompareBoundarySides(leftSide, rightSide);
                if (sideComparison != 0) {
                    return sideComparison;
                }
            }

            return left.Count.CompareTo(right.Count);
        }

        static int CompareBoundarySideSequences(
            IReadOnlyList<BoundarySide> left,
            IReadOnlyList<BoundarySide> right) {
            int count = Math.Min(left.Count, right.Count);
            for (int index = 0; index < count; index++) {
                int comparison = CompareBoundarySides(left[index], right[index]);
                if (comparison != 0) {
                    return comparison;
                }
            }

            return left.Count.CompareTo(right.Count);
        }

        static int CompareBoundarySides(BoundarySide left, BoundarySide right) {
            int cellComparison = left.Cell.CompareTo(right.Cell);
            if (cellComparison != 0) {
                return cellComparison;
            }

            int outsideComparison = left.OutsideCell.CompareTo(right.OutsideCell);
            if (outsideComparison != 0) {
                return outsideComparison;
            }

            int neighbourComparison = left.NeighbourIndex.CompareTo(right.NeighbourIndex);
            if (neighbourComparison != 0) {
                return neighbourComparison;
            }

            int startComparison = CompareBoundaryVertexKeys(left.StartVertex, right.StartVertex);
            if (startComparison != 0) {
                return startComparison;
            }

            return CompareBoundaryVertexKeys(left.EndVertex, right.EndVertex);
        }

        static int CompareBoundaryVertexKeys(BoundaryVertexKey left, BoundaryVertexKey right) {
            int aComparison = left.A.CompareTo(right.A);
            if (aComparison != 0) {
                return aComparison;
            }

            int bComparison = left.B.CompareTo(right.B);
            if (bComparison != 0) {
                return bComparison;
            }

            return left.C.CompareTo(right.C);
        }

        static int CompareIntSequences(IReadOnlyList<int> left, IReadOnlyList<int> right) {
            int count = Math.Min(left.Count, right.Count);
            for (int index = 0; index < count; index++) {
                int comparison = left[index].CompareTo(right[index]);
                if (comparison != 0) {
                    return comparison;
                }
            }

            return left.Count.CompareTo(right.Count);
        }

        /// <summary>
        /// Historical cutover stub retained only to keep the phase-2 edit small.
        /// This delegates straight back to the canonical perimeter walk and should be
        /// deleted once the later border-corridor phases stop needing nearby diff context.
        /// </summary>
        static List<int> TraceOrderedBoundaryHistoricalStub(Dual dual, HashSet<int> set) {
            return TraceOrderedBoundary(dual, set);
#if false

            // Build boundary set
            var boundarySet = new HashSet<int>();
            foreach (int cellIndex in set) {
                int[] neighbourhood = dual.Neighbourhood[cellIndex];
                for (int i = 0; i < neighbourhood.Length; i++) {
                    if (!set.Contains(neighbourhood[i])) {
                        boundarySet.Add(cellIndex);
                        break;
                    }
                }
            }

            if (boundarySet.Count == 0) return new List<int>();
            if (boundarySet.Count == 1) return new List<int>(boundarySet);

            // Walk via adjacency — find connected components and return the largest
            var visited = new HashSet<int>();
            List<int> largestComponent = null;

            foreach (int seed in boundarySet) {
                if (visited.Contains(seed)) continue;

                // Walk one connected boundary component starting from seed
                var component = new List<int>();
                int current = seed;

                while (true) {
                    component.Add(current);
                    visited.Add(current);

                    // Find an unvisited boundary neighbour
                    int next = -1;
                    int[] neighbours = dual.Neighbourhood[current];
                    for (int i = 0; i < neighbours.Length; i++) {
                        if (boundarySet.Contains(neighbours[i]) && !visited.Contains(neighbours[i])) {
                            next = neighbours[i];
                            break;
                        }
                    }

                    if (next == -1) break; // no unvisited boundary neighbour — end of component
                    current = next;
                }

                if (largestComponent == null || component.Count > largestComponent.Count)
                    largestComponent = component;
            }

            return largestComponent ?? new List<int>();
#endif
        }

        /// <summary>
        /// Historical cutover stub retained only to keep the phase-2 edit small.
        /// This delegates straight back to the canonical perimeter walk and should be
        /// deleted once the later border-corridor phases stop needing nearby diff context.
        /// </summary>
        static List<List<int>> TraceOrderedBoundaryLoopsHistoricalStub(Dual dual, HashSet<int> set) {
            return TraceOrderedBoundaryLoops(dual, set);
#if false

            var boundarySet = new HashSet<int>();
            foreach (int cellIndex in set) {
                int[] neighbourhood = dual.Neighbourhood[cellIndex];
                for (int i = 0; i < neighbourhood.Length; i++) {
                    if (!set.Contains(neighbourhood[i])) {
                        boundarySet.Add(cellIndex);
                        break;
                    }
                }
            }

            if (boundarySet.Count == 0) return new List<List<int>>();
            if (boundarySet.Count == 1) return new List<List<int>> { new(boundarySet) };

            var visited = new HashSet<int>();
            List<List<int>> components = new();

            foreach (int seed in boundarySet) {
                if (visited.Contains(seed)) continue;

                var component = new List<int>();
                int current = seed;

                while (true) {
                    component.Add(current);
                    visited.Add(current);

                    int next = -1;
                    int[] neighbours = dual.Neighbourhood[current];
                    for (int i = 0; i < neighbours.Length; i++) {
                        if (boundarySet.Contains(neighbours[i]) && !visited.Contains(neighbours[i])) {
                            next = neighbours[i];
                            break;
                        }
                    }

                    if (next == -1) break;
                    current = next;
                }

                if (component.Count > 0) {
                    components.Add(component);
                }
            }

            components.Sort((a, b) => b.Count.CompareTo(a.Count));
            return components;
#endif
        }
        
        
        /// <summary>
        /// Returns canonical contour corridors for every deterministic perimeter loop in the region.
        /// Each corridor keeps the perimeter-loop identity plus shared source sample indices for its
        /// paired outer and inner loops, so downstream border stitching never has to infer ownership
        /// back from projected positions or flat run reconstruction.
        /// </summary>
        public List<ContourCorridor> TraceContourCorridors() => TraceContourCorridors(Dual, Set);

        /// <summary>
        /// Returns feature-border contour corridors that preserve the historical
        /// border-ribbon geometry (boundary-triangle centroids plus outward offset
        /// targets) while consuming the canonical deterministic perimeter loops.
        /// </summary>
        public List<ContourCorridor> TraceFeatureBorderCorridors() => TraceFeatureBorderCorridors(Dual, Set);

        /// <summary>
        /// Returns the canonical contour corridor for the current Boundary selection.
        /// This preserves the single-loop caller contract while selecting from the shared multi-loop result.
        /// </summary>
        public ContourCorridor TraceContourCorridor() => TraceContourCorridor(Dual, Set, Boundary);

        public static List<ContourCorridor> TraceContourCorridors(Dual dual, HashSet<int> set) {
            List<PerimeterLoop> loops = BuildCanonicalPerimeterLoops(dual, set);
            List<ContourCorridor> corridors = new(loops.Count);

            for (int loopIndex = 0; loopIndex < loops.Count; loopIndex++) {
                corridors.Add(BuildContourCorridor(dual, set, loopIndex, loops[loopIndex]));
            }

            return corridors;
        }

        public static List<ContourCorridor> TraceFeatureBorderCorridors(Dual dual, HashSet<int> set) {
            List<PerimeterLoop> loops = BuildCanonicalPerimeterLoops(dual, set);
            List<ContourCorridor> corridors = new(loops.Count);

            for (int loopIndex = 0; loopIndex < loops.Count; loopIndex++) {
                corridors.Add(BuildFeatureBorderContourCorridor(dual, loopIndex, loops[loopIndex]));
            }

            return corridors;
        }

        public static ContourCorridor TraceContourCorridor(Dual dual, HashSet<int> set, IReadOnlyList<int> boundarySelection) {
            List<PerimeterLoop> loops = BuildCanonicalPerimeterLoops(dual, set);
            if (loops.Count == 0) {
                return EmptyContourCorridor;
            }

            int selectedLoopIndex = ResolveContourLoopIndex(loops, boundarySelection);
            return BuildContourCorridor(dual, set, selectedLoopIndex, loops[selectedLoopIndex]);
        }

        static int ResolveContourLoopIndex(IReadOnlyList<PerimeterLoop> loops, IReadOnlyList<int> boundarySelection) {
            if (boundarySelection == null || boundarySelection.Count == 0) {
                return 0;
            }

            for (int loopIndex = 0; loopIndex < loops.Count; loopIndex++) {
                if (LoopMatchesBoundarySelection(loops[loopIndex].OrderedCells, boundarySelection)) {
                    return loopIndex;
                }
            }

            return 0;
        }

        static bool LoopMatchesBoundarySelection(IReadOnlyList<int> orderedCells, IReadOnlyList<int> boundarySelection) {
            if (orderedCells == null || boundarySelection == null || orderedCells.Count != boundarySelection.Count) {
                return false;
            }

            int count = orderedCells.Count;
            for (int startIndex = 0; startIndex < count; startIndex++) {
                if (orderedCells[startIndex] != boundarySelection[0]) {
                    continue;
                }

                bool forwardMatches = true;
                for (int offset = 0; offset < count; offset++) {
                    if (orderedCells[(startIndex + offset) % count] != boundarySelection[offset]) {
                        forwardMatches = false;
                        break;
                    }
                }

                if (forwardMatches) {
                    return true;
                }

                bool reverseMatches = true;
                for (int offset = 0; offset < count; offset++) {
                    int orderedIndex = (startIndex - offset + count) % count;
                    if (orderedCells[orderedIndex] != boundarySelection[offset]) {
                        reverseMatches = false;
                        break;
                    }
                }

                if (reverseMatches) {
                    return true;
                }
            }

            return false;
        }

        static ContourCorridor BuildContourCorridor(Dual dual, HashSet<int> set, int loopId, PerimeterLoop loop) {
            List<int> boundaryCells = new(loop.OrderedCells);
            List<ContourSample> outerSamples = new(loop.OrderedSides.Count);
            List<ContourSample> innerSamples = new(loop.OrderedSides.Count);
            List<int> sourceIndices = new(loop.OrderedSides.Count);

            for (int sampleIndex = 0; sampleIndex < loop.OrderedSides.Count; sampleIndex++) {
                BoundarySide side = loop.OrderedSides[sampleIndex];
                Double3 outerPosition = GetBoundaryVertexPosition(dual, side.StartVertex);
                Double3 innerPosition = GetInteriorVertexPosition(dual, set, side.StartVertex, side.Cell);
                Double3 direction = outerPosition - innerPosition;

                if (direction.sqrMagnitude <= Double3.kEpsilon) {
                    direction = outerPosition - dual.Cells[side.Cell].Centre;
                }

                outerSamples.Add(new ContourSample(
                    outerPosition,
                    side.Cell,
                    direction,
                    sampleIndex));
                innerSamples.Add(new ContourSample(
                    innerPosition,
                    side.Cell,
                    -direction,
                    sampleIndex));
                sourceIndices.Add(sampleIndex);
            }

            return new ContourCorridor(
                loopId,
                boundaryCells,
                new ContourLoop(loopId, boundaryCells, outerSamples, sourceIndices),
                new ContourLoop(loopId, boundaryCells, innerSamples, sourceIndices));
        }

        static ContourCorridor BuildFeatureBorderContourCorridor(Dual dual, int loopId, PerimeterLoop loop) {
            List<int> boundaryCells = new(loop.OrderedCells);
            HashSet<int> boundaryCellSet = new(boundaryCells);
            List<ContourSample> outerSamples = new(loop.OrderedSides.Count);
            List<ContourSample> innerSamples = new(loop.OrderedSides.Count);
            List<int> sourceIndices = new(loop.OrderedSides.Count);

            for (int sampleIndex = 0; sampleIndex < loop.OrderedSides.Count; sampleIndex++) {
                BoundarySide side = loop.OrderedSides[sampleIndex];
                int previousReferenceCell = GetThirdVertexCell(side.StartVertex, side.Cell, side.OutsideCell);

                Double3 previous = dual.Cells[previousReferenceCell].Centre;
                Double3 outside = dual.Cells[side.OutsideCell].Centre;
                Double3 inside = dual.Cells[side.Cell].Centre;
                Double3 centroid = ((previous + outside + inside) / 3d).normalized;

                Double3 outwardTarget = boundaryCellSet.Contains(previousReferenceCell)
                    ? outside
                    : CalculateMidpoint(centroid, previous, outside).normalized;

                outerSamples.Add(new ContourSample(
                    outwardTarget.normalized,
                    side.Cell,
                    outwardTarget - centroid,
                    sampleIndex));
                innerSamples.Add(new ContourSample(
                    centroid,
                    side.Cell,
                    centroid - outwardTarget,
                    sampleIndex));
                sourceIndices.Add(sampleIndex);
            }

            return new ContourCorridor(
                loopId,
                boundaryCells,
                new ContourLoop(loopId, boundaryCells, outerSamples, sourceIndices),
                new ContourLoop(loopId, boundaryCells, innerSamples, sourceIndices));
        }

        static Double3 GetBoundaryVertexPosition(Dual dual, BoundaryVertexKey vertex) {
            Double3 sum = dual.Cells[vertex.A].Centre +
                          dual.Cells[vertex.B].Centre +
                          dual.Cells[vertex.C].Centre;
            return sum.sqrMagnitude > Double3.kEpsilon
                ? sum.normalized
                : dual.Cells[vertex.A].Centre;
        }

        static Double3 GetInteriorVertexPosition(
            Dual dual,
            HashSet<int> set,
            BoundaryVertexKey vertex,
            int fallbackCell) {
            Double3 sum = Double3.zero;
            int insideCount = 0;

            if (set.Contains(vertex.A)) {
                sum += dual.Cells[vertex.A].Centre;
                insideCount++;
            }

            if (set.Contains(vertex.B)) {
                sum += dual.Cells[vertex.B].Centre;
                insideCount++;
            }

            if (set.Contains(vertex.C)) {
                sum += dual.Cells[vertex.C].Centre;
                insideCount++;
            }

            if (insideCount == 0) {
                return dual.Cells[fallbackCell].Centre;
            }

            return (sum / insideCount).normalized;
        }

        static int GetThirdVertexCell(BoundaryVertexKey vertex, int knownA, int knownB) {
            if (vertex.A != knownA && vertex.A != knownB) {
                return vertex.A;
            }

            if (vertex.B != knownA && vertex.B != knownB) {
                return vertex.B;
            }

            if (vertex.C != knownA && vertex.C != knownB) {
                return vertex.C;
            }

            throw new InvalidOperationException("Boundary vertex key did not contain a distinct third cell.");
        }

        /// <summary>
        /// Compatibility accessor that flattens the selected canonical contour loop back into the
        /// legacy tuple form used by older contour consumers. New border code should use the richer
        /// corridor result instead so loop identity and source indices stay explicit.
        /// </summary>
        public List<(Double3 Position, int Cell, Double3 Vector)> TraceContour(bool outer = true) {
            ContourCorridor corridor = TraceContourCorridor();
            ContourLoop loop = outer ? corridor.OuterLoop : corridor.InnerLoop;
            List<(Double3 Position, int Cell, Double3 Vector)> contour = new(loop.Count);
            for (int index = 0; index < loop.Samples.Count; index++) {
                ContourSample sample = loop.Samples[index];
                contour.Add((sample.Position, sample.Cell, sample.Vector));
            }

            return contour;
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
