using System;
using System.Collections.Generic;
using System.Linq;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.AppliedMotion;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;
using Basanos.Runtime.Visualization.Projection;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Planet;

using UnityEngine;
using UnityEngine.Rendering;
namespace Basanos.Runtime.Features {
    /// <summary>
    ///     MonoBehaviour that renders a root-level edge feature's polyline in the SceneView.
    ///     Supports both 3D sphere and Mollweide projection modes.
    ///     Created/destroyed by FeaturesManager based on temporal activity.
    /// </summary>
    [ExecuteAlways]
    public class EdgeFeatureObject : MonoBehaviour {
        // Physical and cartographic display constants for edge rendering.
        private const double AnchorMarginSpacingScale = 1.051d;

        // Permanent subduction teeth are schematic display markers, not motion-magnitude readouts.
        private const double SubductionToothSpacingKm = 1500.0d;

        #region Type Colors
        private static Color GetTypeColor(FeatureType type) {
            return type switch {
                FeatureType.RiftZone => new Color(0.3f, 0.8f, 1.0f), // Cyan
                FeatureType.SubductionZone => new Color(0.9f, 0.2f, 0.2f), // Crimson
                FeatureType.TransformFault => new Color(1.0f, 0.85f, 0.1f), // Gold
                _ => Color.white
            };
        }
        #endregion

        #region Public API
        public string FeatureID { get; private set; }

        public void Initialize(string featureID) {
            FeatureID = featureID;
            _needsRebuild = true;
        }

        public void MarkDirty() {
            _needsRebuild = true;
        }
        #endregion

        #region Fields
        private bool _needsRebuild = true;
        private Material _lineMaterial;

        // Cached line segments for rendering
        // Each entry is a pair (start, end) in world-space
        private readonly List<(Vector3 a, Vector3 b)> _segments = new();
        private readonly List<(Vector3 a, Vector3 b)> _appendageSegments = new();

        // Permanent subduction teeth rendered on the overriding side of the main trench polyline.
        private readonly List<(Vector3 a, Vector3 b, Vector3 c)> _subductionTeeth = new();
        
        // Ghost segments for Anchor Mode original line when margin > 0
        private readonly List<(Vector3 a, Vector3 b)> _ghostSegments = new();
        private readonly List<Double3> _mainPolylinePoints = new();
        #endregion

        #region Unity Lifecycle
        private void OnEnable() {
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            VisualizationService.OnVisualizationContextChanged += HandleVisualizationChanged;
            _needsRebuild = true;
        }

        private void OnDisable() {
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            VisualizationService.OnVisualizationContextChanged -= HandleVisualizationChanged;
        }

        private void Update() {
            if (_needsRebuild) RebuildLines();
        }

        private void HandleVisualizationChanged(VisualizationContext _) {
            _needsRebuild = true;
        }
        #endregion

        #region Line Building
        private void RebuildLines() {
            _needsRebuild = false;
            _segments.Clear();
            _appendageSegments.Clear();
            _subductionTeeth.Clear();
            _ghostSegments.Clear();
            _mainPolylinePoints.Clear();

            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;

            Feature feature = featuresManager.FindFeatureById(FeatureID);
            if (feature == null || feature.EdgeData == null) return;

            VisualizationContext visualizationContext = VisualizationService.GetCurrentContext();
            int resolution = visualizationContext.Resolution;

            // Build the dual mesh at the current resolution
            Dual dual = Builder.GetOrBuild(resolution);

            if (AnchorPolylineResolver.TryResolve(feature.EdgeData, resolution, out AnchorPolylineResolution anchorPolyline)) {
                AppendPolylinePoints(_mainPolylinePoints, anchorPolyline.MainPoints);
                EmitProjectedPolylineSegments(anchorPolyline.MainPoints, visualizationContext, _segments);
                EmitProjectedPolylineSegments(anchorPolyline.GhostPoints, visualizationContext, _ghostSegments);

                if (feature.EdgeData is SubductionZoneData resolvedSubductionData) {
                    EmitAnchorAppendages(resolvedSubductionData, dual, visualizationContext);
                }
            } else {
                RebuildLinesFreeMode(feature, dual, visualizationContext);
            }

            if (feature.EdgeData is SubductionZoneData subductionData) {
                BuildSubductionTeeth(subductionData, resolution, visualizationContext);
            }
        }

        private void RebuildLinesFreeMode(Feature feature, Dual dual, VisualizationContext visualizationContext) {
            List<Double3> pts = GetRenderedPoints(feature);
            if (pts == null || pts.Count < 2) return;

            // Snap each control point to its nearest cell
            int ptCount = pts.Count;
            int[] snappedCells = new int[ptCount];
            for (int i = 0; i < ptCount; i++) {
                snappedCells[i] = dual.GetClosestCell(pts[i]).Index;
            }

            // For each segment, find the A* cell path and emit arc segments
            int segCount = GetRenderedSegmentCount(feature, pts);
            for (int i = 0; i < segCount; i++) {
                int startIdx = snappedCells[i];
                int endIdx = snappedCells[(i + 1) % ptCount];
                if (startIdx == endIdx) continue;

                List<int> path = AStarCellPath(dual, startIdx, endIdx);
                bool isAppendageSegment = IsAppendageSegment(feature, i, ptCount);
                List<(Vector3 a, Vector3 b)> target = isAppendageSegment ? _appendageSegments : _segments;
                if (!isAppendageSegment) {
                    AppendCellPathCenters(_mainPolylinePoints, path, dual);
                }
                EmitCellSegments(path, dual, visualizationContext, target);
            }
        }

        private void RebuildLinesAnchorMode(Feature feature, Dual dual, VisualizationContext visualizationContext) {
            var edgeData = feature.EdgeData;
            if (edgeData.HasAnchorPointMarginOverrides() &&
                AnchorPolylineResolver.TryResolve(edgeData, visualizationContext.Resolution, out AnchorPolylineResolution anchorPolyline)) {
                AppendPolylinePoints(_mainPolylinePoints, anchorPolyline.MainPoints);
                EmitProjectedPolylineSegments(anchorPolyline.MainPoints, visualizationContext, _segments);
                EmitProjectedPolylineSegments(anchorPolyline.GhostPoints, visualizationContext, _ghostSegments);

                if (feature.EdgeData is SubductionZoneData resolvedSubductionData) {
                    EmitAnchorAppendages(resolvedSubductionData, dual, visualizationContext);
                }

                return;
            }

            var anchorIndices = edgeData.AnchorCellIndices;
            if (anchorIndices == null || anchorIndices.Count < 2) return;

            // Resolve anchor feature and its cell collection
            FeaturesManager featuresManager = FeaturesManager.Instance;
            Feature anchorFeature = featuresManager?.FindFeatureById(edgeData.AnchorFeatureID);
            if (anchorFeature == null) return;

            PlanetSettings ps = PlanetSettings.GetInstance();
            int resolution = ps?.GetResolution() ?? 3;
            var cc = FeatureDataCache.GetCellCollectionForFeatureOrDescendants(anchorFeature, resolution);
            if (cc?.Set == null || cc.Set.Count == 0) return;

            bool hasMargin = edgeData.AnchorMarginKm > 0.0;

            // Determine which cell set to trace the boundary from
            HashSet<int> traceSet;
            if (hasMargin) {
                // Grow the cell set outward — the grown set's boundary IS the offset boundary
                int growthRings = MarginKmToRings(edgeData.AnchorMarginKm, resolution);
                growthRings = Math.Max(1, growthRings);
                var grownCollection = new CellCollection(dual, cc.Set);
                traceSet = grownCollection.Grow(growthRings);
            } else {
                traceSet = cc.Set;
            }

            // Get the canonical ordered perimeter of the (possibly grown) set
            List<int> orderedBoundary = CellCollection.TraceOrderedBoundary(dual, traceSet);
            if (orderedBoundary.Count < 2) return;

            // Build lookup for the offset boundary
            var boundaryPosMap = new Dictionary<int, int>(orderedBoundary.Count);
            for (int i = 0; i < orderedBoundary.Count; i++)
                boundaryPosMap[orderedBoundary[i]] = i;

            // Map each anchor cell to the appropriate boundary
            int n = anchorIndices.Count;
            var mappedAnchors = new int[n];
            AnchorContourMode contourMode = edgeData.GetContourMode();
            bool remapAnchorsToBoundary = hasMargin || contourMode != AnchorContourMode.Centre;
            for (int i = 0; i < n; i++) {
                int origCell = anchorIndices[i];
                if (remapAnchorsToBoundary) {
                    // Contour-based rendering should follow the traced boundary cells even when margin is zero,
                    // because ordered boundary walks and contour runs are built from that boundary representation.
                    mappedAnchors[i] = FindNearestInList(dual.Cells[origCell].Centre, orderedBoundary, dual);
                } else {
                    mappedAnchors[i] = origCell;
                }
            }

            int segCount = edgeData.Closed ? n : n - 1;

            // Emit main line segments along the (offset) boundary
            if (contourMode == AnchorContourMode.Centre) {
                // Cell-center mode: connect cell centres along the boundary walk
                for (int seg = 0; seg < segCount; seg++) {
                    int fromCell = mappedAnchors[seg];
                    int toCell = mappedAnchors[(seg + 1) % n];

                    List<int> boundarySegment = GetBoundarySegment(
                        orderedBoundary, boundaryPosMap, fromCell, toCell);

                    AppendCellPathCenters(_mainPolylinePoints, boundarySegment, dual);
                    EmitCellSegments(boundarySegment, dual, visualizationContext, _segments);
                }
            } else {
                // Inner / Outer contour mode: trace actual hex edge vertices
                if (contourMode == AnchorContourMode.Inner) {
                    List<BoundaryContourPoint> innerContour = BuildInnerBoundaryContour(orderedBoundary, traceSet, dual);
                    if (innerContour.Count < 2) return;

                // Build cell → first contour index lookup
                // Snap each anchor onto the selected contour loop itself so inner/outer
                // mode stays on the intended side of the boundary corridor.
                    List<ContourRun> contourRuns = BuildContourRuns(innerContour);
                    for (int seg = 0; seg < segCount; seg++) {
                        int fromCell = mappedAnchors[seg];
                        int toCell = mappedAnchors[(seg + 1) % n];
                        List<int> boundarySegment = GetBoundarySegment(
                            orderedBoundary, boundaryPosMap, fromCell, toCell);
                        List<Double3> contourSegment = GetContourSegment(
                            innerContour,
                            contourRuns,
                            boundarySegment);

                        AppendPolylinePoints(_mainPolylinePoints, contourSegment);
                        EmitContourSegments(contourSegment, visualizationContext, _segments);
                    }
                } else {
                    var contourCC = new CellCollection(dual, traceSet) { Boundary = orderedBoundary };
                    CellCollection.ContourCorridor contourCorridor = contourCC.TraceContourCorridor();
                    CellCollection.ContourLoop contourLoop = contourCorridor.OuterLoop;
                    if (contourLoop.Count < 2) return;

                    int[] anchorSampleIndices = new int[n];
                    for (int i = 0; i < n; i++) {
                        int anchorCell = mappedAnchors[i];
                        anchorSampleIndices[i] = FindNearestContourSampleIndex(
                            contourLoop.Samples,
                            dual.Cells[anchorCell].Centre,
                            anchorCell);
                    }

                    for (int seg = 0; seg < segCount; seg++) {
                        List<Double3> contourSegment = GetContourSegment(
                            contourLoop.Samples,
                            anchorSampleIndices[seg],
                            anchorSampleIndices[(seg + 1) % n]);

                        AppendPolylinePoints(_mainPolylinePoints, contourSegment);
                        EmitContourSegments(contourSegment, visualizationContext, _segments);
                    }
                }
            }

            // Ghost: show original (un-offset) boundary when margin > 0 (always cell-centre)
            if (hasMargin) {
                List<int> origBoundary = CellCollection.TraceOrderedBoundary(dual, cc.Set);
                if (origBoundary.Count >= 2) {
                    var origPosMap = new Dictionary<int, int>(origBoundary.Count);
                    for (int i = 0; i < origBoundary.Count; i++)
                        origPosMap[origBoundary[i]] = i;

                    for (int seg = 0; seg < segCount; seg++) {
                        int fromCell = anchorIndices[seg];
                        int toCell = anchorIndices[(seg + 1) % n];

                        List<int> ghostSegment = GetBoundarySegment(
                            origBoundary, origPosMap, fromCell, toCell);

                        EmitCellSegments(ghostSegment, dual, visualizationContext, _ghostSegments);
                    }
                }
            }

            if (feature.EdgeData is SubductionZoneData subductionData) {
                EmitAnchorAppendages(subductionData, dual, visualizationContext);
            }
        }

        /// <summary>
        /// Emits line segments between consecutive cells in a list into the target segment list.
        /// </summary>
        private void EmitCellSegments(List<int> cells, Dual dual, VisualizationContext visualizationContext,
            List<(Vector3 a, Vector3 b)> target) {
            if (cells == null || cells.Count < 2) {
                return;
            }

            List<Double3> points = new(cells.Count);
            for (int i = 0; i < cells.Count; i++) {
                int cellIndex = cells[i];
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                AppendPolylinePoint(points, dual.Cells[cellIndex].Centre);
            }

            EmitProjectedPolylineSegments(points, visualizationContext, target);
        }

        /// <summary>
        /// Emits line segments between consecutive Double3 positions into the target segment list.
        /// </summary>
        private void EmitContourSegments(List<Double3> points, VisualizationContext visualizationContext,
            List<(Vector3 a, Vector3 b)> target) {
            EmitProjectedPolylineSegments(points, visualizationContext, target);
        }

        /// <summary>
        /// Extracts a contour sub-sequence between two sample indices, choosing the shorter arc.
        /// </summary>
        private static List<Double3> GetContourSegment(
            IReadOnlyList<CellCollection.ContourSample> contourSamples,
            int fromIndex,
            int toIndex) {
            if (contourSamples == null || contourSamples.Count == 0 || fromIndex < 0 || toIndex < 0) {
                return new List<Double3>();
            }

            int count = contourSamples.Count;
            if (fromIndex >= count || toIndex >= count) {
                return new List<Double3>();
            }

            int forwardDistance = (toIndex - fromIndex + count) % count;
            int backwardDistance = (fromIndex - toIndex + count) % count;
            bool forward = forwardDistance <= backwardDistance;
            int stepCount = forward ? forwardDistance : backwardDistance;
            List<Double3> segment = new();

            for (int step = 0; step <= stepCount; step++) {
                int sampleIndex = forward
                    ? (fromIndex + step) % count
                    : (fromIndex - step + count) % count;
                AppendPolylinePoint(segment, contourSamples[sampleIndex].Position);
            }

            return segment;
        }

        private readonly struct BoundaryContourPoint {
            public BoundaryContourPoint(Double3 position, int cell) {
                Position = position;
                Cell = cell;
            }

            public Double3 Position { get; }
            public int Cell { get; }
        }

        private readonly struct ContourRun {
            public ContourRun(int cell, int startIndex, int endIndex) {
                Cell = cell;
                StartIndex = startIndex;
                EndIndex = endIndex;
            }

            public int Cell { get; }
            public int StartIndex { get; }
            public int EndIndex { get; }
        }

        private static List<BoundaryContourPoint> BuildInnerBoundaryContour(
            IReadOnlyList<int> orderedBoundary,
            HashSet<int> traceSet,
            Dual dual) {
            List<BoundaryContourPoint> contour = new();
            if (orderedBoundary == null || orderedBoundary.Count < 2 || traceSet == null || dual == null) {
                return contour;
            }

            int count = orderedBoundary.Count;
            for (int index = 0; index < count; index++) {
                int cell = orderedBoundary[index];
                int previousBoundaryCell = orderedBoundary[(index - 1 + count) % count];
                int nextBoundaryCell = orderedBoundary[(index + 1) % count];
                List<Double3> insideVertices = GetInsideOnlyBoundaryVerticesForCell(
                    cell,
                    previousBoundaryCell,
                    nextBoundaryCell,
                    traceSet,
                    dual);

                for (int vertexIndex = 0; vertexIndex < insideVertices.Count; vertexIndex++) {
                    AppendBoundaryContourPoint(contour, insideVertices[vertexIndex], cell);
                }
            }

            return contour;
        }

        private static List<Double3> GetInsideOnlyBoundaryVerticesForCell(
            int cellIndex,
            int previousBoundaryCell,
            int nextBoundaryCell,
            HashSet<int> traceSet,
            Dual dual) {
            List<Double3> empty = new();
            if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                return empty;
            }

            int[] neighbours = dual.Neighbourhood[cellIndex];
            List<Double3> boundary = dual.Cells[cellIndex].Boundary;
            if (neighbours == null || boundary == null || neighbours.Length == 0 || boundary.Count != neighbours.Length) {
                return empty;
            }

            int previousIndex = Array.IndexOf(neighbours, previousBoundaryCell);
            int nextIndex = Array.IndexOf(neighbours, nextBoundaryCell);
            if (previousIndex < 0 || nextIndex < 0) {
                return empty;
            }

            List<Double3> backwardArc = CollectInsideArcVertices(boundary, neighbours, previousIndex, nextIndex, -1, traceSet);
            if (backwardArc.Count > 0) {
                return backwardArc;
            }

            List<Double3> forwardArc = CollectInsideArcVertices(boundary, neighbours, previousIndex, nextIndex, 1, traceSet);
            if (forwardArc.Count > 0) {
                return forwardArc;
            }

            return empty;
        }

        private static List<Double3> CollectInsideArcVertices(
            IReadOnlyList<Double3> boundary,
            IReadOnlyList<int> neighbours,
            int startNeighbourIndex,
            int endNeighbourIndex,
            int step,
            HashSet<int> traceSet) {
            List<Double3> vertices = new();
            int count = neighbours.Count;
            int currentIndex = startNeighbourIndex;

            while (currentIndex != endNeighbourIndex) {
                int nextIndex = (currentIndex + step + count) % count;
                if (!traceSet.Contains(neighbours[currentIndex]) || !traceSet.Contains(neighbours[nextIndex])) {
                    vertices.Clear();
                    return vertices;
                }

                int boundaryIndex = step > 0 ? currentIndex : nextIndex;
                AppendPolylinePoint(vertices, boundary[boundaryIndex]);
                currentIndex = nextIndex;
            }

            return vertices;
        }

        private static List<ContourRun> BuildContourRuns(IReadOnlyList<BoundaryContourPoint> contour) {
            List<ContourRun> runs = new();
            if (contour == null || contour.Count == 0) {
                return runs;
            }

            int runStart = 0;
            int currentCell = contour[0].Cell;
            for (int index = 1; index <= contour.Count; index++) {
                if (index < contour.Count && contour[index].Cell == currentCell) {
                    continue;
                }

                runs.Add(new ContourRun(currentCell, runStart, index - 1));
                if (index < contour.Count) {
                    runStart = index;
                    currentCell = contour[index].Cell;
                }
            }

            return runs;
        }

        private static List<Double3> GetContourSegment(
            IReadOnlyList<BoundaryContourPoint> contour,
            IReadOnlyList<ContourRun> contourRuns,
            IReadOnlyList<int> boundarySegment) {
            if (contour == null || contour.Count == 0 || contourRuns == null || contourRuns.Count == 0 || boundarySegment == null || boundarySegment.Count == 0) {
                return new List<Double3>();
            }

            int startRunIndex = FindBestStartRunIndex(contourRuns, boundarySegment);
            if (startRunIndex < 0) {
                return new List<Double3>();
            }

            bool forward = IsForwardContourWalk(contourRuns, startRunIndex, boundarySegment);
            int currentRunIndex = startRunIndex;
            List<Double3> segment = new();

            for (int boundaryIndex = 0; boundaryIndex < boundarySegment.Count; boundaryIndex++) {
                int targetCell = boundarySegment[boundaryIndex];
                currentRunIndex = FindNextRunIndex(contourRuns, currentRunIndex, targetCell, forward);
                if (currentRunIndex < 0) {
                    return new List<Double3>();
                }

                AppendContourRun(segment, contour, contourRuns[currentRunIndex], forward);
            }

            return segment;
        }

        private static int FindBestStartRunIndex(IReadOnlyList<ContourRun> contourRuns, IReadOnlyList<int> boundarySegment) {
            if (boundarySegment == null || boundarySegment.Count == 0) {
                return -1;
            }

            int targetCell = boundarySegment[0];
            int bestRunIndex = -1;
            int bestDistance = int.MaxValue;
            for (int runIndex = 0; runIndex < contourRuns.Count; runIndex++) {
                if (contourRuns[runIndex].Cell != targetCell) {
                    continue;
                }

                if (boundarySegment.Count == 1) {
                    return runIndex;
                }

                int nextCell = boundarySegment[1];
                int forwardDistance = DistanceToRunCell(contourRuns, runIndex, nextCell, true);
                int backwardDistance = DistanceToRunCell(contourRuns, runIndex, nextCell, false);
                int distance = Math.Min(forwardDistance, backwardDistance);
                if (distance < bestDistance) {
                    bestDistance = distance;
                    bestRunIndex = runIndex;
                }
            }

            return bestRunIndex;
        }

        private static bool IsForwardContourWalk(IReadOnlyList<ContourRun> contourRuns, int startRunIndex, IReadOnlyList<int> boundarySegment) {
            if (startRunIndex < 0 || boundarySegment == null || boundarySegment.Count < 2) {
                return true;
            }

            int nextCell = boundarySegment[1];
            int forwardDistance = DistanceToRunCell(contourRuns, startRunIndex, nextCell, true);
            int backwardDistance = DistanceToRunCell(contourRuns, startRunIndex, nextCell, false);
            return forwardDistance <= backwardDistance;
        }

        private static int DistanceToRunCell(IReadOnlyList<ContourRun> contourRuns, int startRunIndex, int targetCell, bool forward) {
            int currentRunIndex = startRunIndex;
            for (int distance = 0; distance < contourRuns.Count; distance++) {
                if (distance > 0) {
                    currentRunIndex = StepRunIndex(contourRuns, currentRunIndex, forward);
                }

                if (contourRuns[currentRunIndex].Cell == targetCell) {
                    return distance;
                }
            }

            return int.MaxValue;
        }

        private static int FindNextRunIndex(IReadOnlyList<ContourRun> contourRuns, int startRunIndex, int targetCell, bool forward) {
            int currentRunIndex = startRunIndex;
            for (int distance = 0; distance < contourRuns.Count; distance++) {
                if (contourRuns[currentRunIndex].Cell == targetCell) {
                    return currentRunIndex;
                }

                currentRunIndex = StepRunIndex(contourRuns, currentRunIndex, forward);
            }

            return -1;
        }

        private static int StepRunIndex(IReadOnlyList<ContourRun> contourRuns, int runIndex, bool forward) {
            int count = contourRuns.Count;
            return forward
                ? (runIndex + 1) % count
                : (runIndex - 1 + count) % count;
        }

        private static void AppendContourRun(
            ICollection<Double3> target,
            IReadOnlyList<BoundaryContourPoint> contour,
            ContourRun run,
            bool forward) {
            if (forward) {
                for (int index = run.StartIndex; index <= run.EndIndex; index++) {
                    AppendPolylinePoint(target, contour[index].Position);
                }
            } else {
                for (int index = run.EndIndex; index >= run.StartIndex; index--) {
                    AppendPolylinePoint(target, contour[index].Position);
                }
            }
        }

        private static void AppendBoundaryContourPoint(
            ICollection<BoundaryContourPoint> target,
            Double3 position,
            int cell) {
            if (target is List<BoundaryContourPoint> list &&
                list.Count > 0 &&
                list[^1].Cell == cell &&
                (list[^1].Position - position).sqrMagnitude <= 1e-12) {
                return;
            }

            target.Add(new BoundaryContourPoint(position.normalized, cell));
        }

        private static int FindNearestContourSampleIndex(
            IReadOnlyList<CellCollection.ContourSample> contourSamples,
            Double3 referencePoint,
            int preferredCell) {
            if (contourSamples == null || contourSamples.Count == 0) {
                return -1;
            }

            int bestIndex = -1;
            double bestDot = double.NegativeInfinity;
            for (int index = 0; index < contourSamples.Count; index++) {
                CellCollection.ContourSample sample = contourSamples[index];
                if (sample.Cell != preferredCell) {
                    continue;
                }

                double dot = Double3.Dot(referencePoint, sample.Position);
                if (dot > bestDot) {
                    bestDot = dot;
                    bestIndex = index;
                }
            }

            if (bestIndex >= 0) {
                return bestIndex;
            }

            for (int index = 0; index < contourSamples.Count; index++) {
                double dot = Double3.Dot(referencePoint, contourSamples[index].Position);
                if (dot > bestDot) {
                    bestDot = dot;
                    bestIndex = index;
                }
            }

            return bestIndex;
        }

        /// <summary>
        /// Converts a margin distance in km to a number of cell growth rings at the given resolution.
        /// </summary>
        private static int MarginKmToRings(double marginKm, int resolution) {
            int frequency = 1 << resolution;
            double cellSpacingKm = Earth.RadiusKm * AnchorMarginSpacingScale / frequency;
            return Math.Max(0, (int)Math.Round(Math.Max(0d, marginKm) / cellSpacingKm));
        }

        /// <summary>
        /// Finds the cell in the list whose centre is nearest to the given position (by dot product).
        /// </summary>
        private static int FindNearestInList(Double3 pos, List<int> cellIndices, Dual dual) {
            int nearest = cellIndices[0];
            double maxDot = -2.0;
            for (int i = 0; i < cellIndices.Count; i++) {
                double dot = Double3.Dot(pos, dual.Cells[cellIndices[i]].Centre);
                if (dot > maxDot) {
                    maxDot = dot;
                    nearest = cellIndices[i];
                }
            }
            return nearest;
        }

        /// <summary>
        /// Walks the ordered boundary from fromCell to toCell, choosing the shorter direction.
        /// Returns an ordered list of boundary cell indices forming the segment.
        /// </summary>
        private static List<int> GetBoundarySegment(
            List<int> orderedBoundary, Dictionary<int, int> posMap, int fromCell, int toCell) {

            if (!posMap.TryGetValue(fromCell, out int fromPos) ||
                !posMap.TryGetValue(toCell, out int toPos)) {
                // Fallback: anchor cells not on boundary — just return endpoints
                return new List<int> { fromCell, toCell };
            }

            int count = orderedBoundary.Count;
            int fwd = (toPos - fromPos + count) % count;
            int bwd = count - fwd;

            var segment = new List<int>();

            if (fwd <= bwd) {
                for (int i = 0; i <= fwd; i++)
                    segment.Add(orderedBoundary[(fromPos + i) % count]);
            } else {
                for (int i = 0; i <= bwd; i++)
                    segment.Add(orderedBoundary[(fromPos - i + count) % count]);
            }

            return segment;
        }

        /// <summary>
        ///     A* shortest hop path between two cells in the dual mesh.
        ///     Returns a list of cell indices from startIdx to endIdx (inclusive).
        ///     Heuristic: dot product of cell centre with target centre (geodesic proximity).
        ///     Caps at maxHops = 10 * number of cells for safety.
        /// </summary>
        private static List<int> AStarCellPath(Dual dual, int startIdx, int endIdx) {
            if (startIdx == endIdx) return new List<int> { startIdx };

            Double3 targetCentre = dual.Cells[endIdx].Centre;

            // Priority queue: (priority, cellIndex)
            // Lower priority = explored first. We use negative dot product (closer = higher dot = lower cost).
            SortedList<double, int> openSet = new(Comparer<double>.Create((a, b) =>
                a == b ? 1 : a.CompareTo(b))); // allow duplicate keys via tie-break
            Dictionary<int, int> cameFrom = new();
            Dictionary<int, int> gScore = new(); // hop count

            gScore[startIdx] = 0;
            double h0 = 1.0 - Double3.Dot(dual.Cells[startIdx].Centre, targetCentre);
            openSet.Add(h0, startIdx);

            int maxHops = dual.Cells.Length;

            while (openSet.Count > 0) {
                KeyValuePair<double, int> first = openSet.First();
                openSet.RemoveAt(0);
                int current = first.Value;

                if (current == endIdx) {
                    // Reconstruct path
                    List<int> path = new();
                    int node = endIdx;
                    while (cameFrom.TryGetValue(node, out int prev)) {
                        path.Add(node);
                        node = prev;
                    }
                    path.Add(startIdx);
                    path.Reverse();
                    return path;
                }

                int currentG = gScore.TryGetValue(current, out int cg) ? cg : int.MaxValue;
                if (currentG >= maxHops) continue;

                int[] neighbours = dual.Neighbourhood[current];
                if (neighbours == null) continue;

                foreach (int neighbour in neighbours) {
                    int tentativeG = currentG + 1;
                    if (gScore.TryGetValue(neighbour, out int existingG) && tentativeG >= existingG)
                        continue;

                    gScore[neighbour] = tentativeG;
                    cameFrom[neighbour] = current;

                    double h = 1.0 - Double3.Dot(dual.Cells[neighbour].Centre, targetCentre);
                    double f = tentativeG + h;

                    // Insert with unique key (break ties by adding small offset)
                    while (openSet.ContainsKey(f)) f += 1e-10;
                    openSet.Add(f, neighbour);
                }
            }

            // No path found (shouldn't happen on a connected mesh): return direct arc
            return new List<int> { startIdx, endIdx };
        }

        private void BuildSubductionTeeth(
            SubductionZoneData subductionData,
            int resolution,
            VisualizationContext visualizationContext) {
            if (_mainPolylinePoints.Count < 2) {
                return;
            }

            ResolveRenderedSides(
                subductionData,
                resolution,
                out _,
                out SubductionZoneTrenchSide overridingSide);

            // Tooth cadence is a schematic display/readability constant in physical units.
            // Tooth size itself tracks the active-resolution average cell diameter.
            double toothSpacingRadians = KmToRadians(SubductionToothSpacingKm);
            double averageCellDiameterKm = ResolveAverageCellDiameterKm(resolution);
            double toothBaseWidthRadians = KmToRadians(averageCellDiameterKm);
            double toothHeightRadians = KmToRadians(averageCellDiameterKm * (Math.Sqrt(3d) * 0.5d));

            double totalLengthRadians = GetPolylineLengthRadians(_mainPolylinePoints);
            if (totalLengthRadians <= Double3.kEpsilon) {
                return;
            }

            double nextSampleDistanceRadians = Math.Min(totalLengthRadians * 0.5d, toothSpacingRadians * 0.5d);
            double traversedLengthRadians = 0d;

            for (int index = 0; index < _mainPolylinePoints.Count - 1; index++) {
                Double3 a = _mainPolylinePoints[index];
                Double3 b = _mainPolylinePoints[index + 1];
                double segmentLengthRadians = GetArcLengthRadians(a, b);
                if (segmentLengthRadians <= Double3.kEpsilon) {
                    continue;
                }

                while (nextSampleDistanceRadians <= traversedLengthRadians + segmentLengthRadians + 1e-9d) {
                    double distanceAlongSegmentRadians = nextSampleDistanceRadians - traversedLengthRadians;
                    double segmentT = Math.Clamp(distanceAlongSegmentRadians / segmentLengthRadians, 0d, 1d);
                    Double3 toothAnchor = SlerpNormalized(a, b, segmentT);
                    AddSubductionTooth(
                        toothAnchor,
                        overridingSide,
                        toothBaseWidthRadians,
                        toothHeightRadians,
                        visualizationContext);
                    nextSampleDistanceRadians += toothSpacingRadians;
                }

                traversedLengthRadians += segmentLengthRadians;
            }
        }

        private static void ResolveRenderedSides(
            SubductionZoneData subductionData,
            int resolution,
            out SubductionZoneTrenchSide downgoingSide,
            out SubductionZoneTrenchSide overridingSide) {
            try {
                SubductionZoneResolvedContext context = new SubductionZoneResolvedContextResolver().Resolve(
                    subductionData,
                    resolution,
                    PlanetDataProvider.Instance);
                if (context.DowngoingSide.HasValue && context.OverridingSide.HasValue) {
                    downgoingSide = context.DowngoingSide.Value;
                    overridingSide = context.OverridingSide.Value;
                    return;
                }
            } catch {
                // Fall back to authored polarity when resolved geology is unavailable.
            }

            downgoingSide = subductionData.IsLeftSideSubducting
                ? SubductionZoneTrenchSide.Left
                : SubductionZoneTrenchSide.Right;
            overridingSide = downgoingSide == SubductionZoneTrenchSide.Left
                ? SubductionZoneTrenchSide.Right
                : SubductionZoneTrenchSide.Left;
        }

        private static (Double3 point, Double3 tangent, Double3 normal) GetPolylineFrame(
            IReadOnlyList<Double3> polylinePoints,
            Double3 position) {
            if (polylinePoints == null || polylinePoints.Count < 2) {
                return (Double3.forward, Double3.right, Double3.up);
            }

            Double3 pos = position.normalized;
            Double3 closestPoint = Double3.forward;
            int closestSegment = 0;
            double closestDistanceSquared = double.MaxValue;
            for (int index = 0; index < polylinePoints.Count - 1; index++) {
                Double3 segStart = polylinePoints[index];
                Double3 segEnd = polylinePoints[index + 1];
                Double3 candidate = GetClosestPointOnSegment(pos, segStart, segEnd);
                double distanceSquared = (candidate - pos).sqrMagnitude;
                if (distanceSquared < closestDistanceSquared) {
                    closestDistanceSquared = distanceSquared;
                    closestPoint = candidate;
                    closestSegment = index;
                }
            }

            Double3 segmentEnd = polylinePoints[closestSegment + 1];
            Double3 toEnd = segmentEnd - closestPoint * Double3.Dot(segmentEnd, closestPoint);
            Double3 tangent = toEnd.sqrMagnitude > Double3.kEpsilon
                ? toEnd.normalized
                : Double3.Cross(closestPoint, Double3.up).normalized;
            Double3 normal = Double3.Cross(closestPoint, tangent).normalized;
            return (closestPoint, tangent, normal);
        }

        private static Double3 GetClosestPointOnSegment(Double3 position, Double3 segStart, Double3 segEnd) {
            Double3 arcNormal = Double3.Cross(segStart, segEnd);
            if (arcNormal.sqrMagnitude < Double3.kEpsilon) {
                return segStart;
            }

            arcNormal = arcNormal.normalized;
            Double3 projected = position - arcNormal * Double3.Dot(position, arcNormal);
            if (projected.sqrMagnitude < Double3.kEpsilon) {
                return segStart;
            }

            projected = projected.normalized;
            Double3 startToEnd = Double3.Cross(arcNormal, segStart);
            double dotStart = Double3.Dot(projected, segStart);
            double dotTangent = Double3.Dot(projected, startToEnd);
            double angleToProjected = Math.Atan2(dotTangent, dotStart);
            double arcAngle = Math.Acos(Math.Clamp(Double3.Dot(segStart, segEnd), -1.0, 1.0));
            if (angleToProjected < 0.0) {
                return segStart;
            }

            if (angleToProjected > arcAngle) {
                return segEnd;
            }

            return projected;
        }

        private static Double3 GetSideVector(SubductionZoneTrenchSide side, Double3 normal) {
            return side == SubductionZoneTrenchSide.Left ? normal : -normal;
        }

        private void AddSubductionTooth(
            Double3 toothAnchor,
            SubductionZoneTrenchSide overridingSide,
            double toothBaseWidthRadians,
            double toothHeightRadians,
            VisualizationContext visualizationContext) {
            (_, Double3 tangent, Double3 normal) = GetPolylineFrame(_mainPolylinePoints, toothAnchor);
            if (tangent.sqrMagnitude <= Double3.kEpsilon || normal.sqrMagnitude <= Double3.kEpsilon) {
                return;
            }

            Double3 overridingVector = GetSideVector(overridingSide, normal);
            double halfBaseWidthRadians = toothBaseWidthRadians * 0.5d;

            Double3 baseStart = OffsetAlongSphereFrame(
                toothAnchor,
                tangent,
                overridingVector,
                -halfBaseWidthRadians,
                0d);
            Double3 baseEnd = OffsetAlongSphereFrame(
                toothAnchor,
                tangent,
                overridingVector,
                halfBaseWidthRadians,
                0d);
            Double3 tip = OffsetAlongSphereFrame(
                toothAnchor,
                tangent,
                overridingVector,
                0d,
                toothHeightRadians);

            if ((baseStart - tip).sqrMagnitude <= 1e-12 || (baseEnd - tip).sqrMagnitude <= 1e-12) {
                return;
            }

            AppendProjectedTriangle(
                _subductionTeeth,
                toothAnchor,
                new[] { baseStart, tip, baseEnd },
                visualizationContext);
        }

        private static Double3 OffsetAlongSphereFrame(
            Double3 position,
            Double3 tangent,
            Double3 sideNormal,
            double tangentOffsetRadians,
            double sideOffsetRadians) {
            Double3 offset = position + (tangent * tangentOffsetRadians) + (sideNormal * sideOffsetRadians);
            return offset.sqrMagnitude > Double3.kEpsilon
                ? offset.normalized
                : position;
        }

        private static void AppendProjectedTriangle(
            ICollection<(Vector3 a, Vector3 b, Vector3 c)> target,
            Double3 centre,
            IReadOnlyList<Double3> boundary,
            VisualizationContext visualizationContext) {
            if (boundary == null || boundary.Count < 3 || target == null) {
                return;
            }

            ProjectedPolygonSet projected = VisualizationService.ProjectPolygon(
                visualizationContext,
                centre,
                boundary,
                new ProjectedShapeOptions(
                    VisualizationLayer.Edge,
                    closedLoop: true,
                    duplicateLoopClosureVertex: false));

            for (int pieceIndex = 0; pieceIndex < projected.Pieces.Count; pieceIndex++) {
                IReadOnlyList<Vector3> vertices = projected.Pieces[pieceIndex].WorldVertices;
                if (vertices.Count < 3) {
                    continue;
                }

                Vector3 anchor = vertices[0];
                for (int vertexIndex = 1; vertexIndex < vertices.Count - 1; vertexIndex++) {
                    target.Add((anchor, vertices[vertexIndex], vertices[vertexIndex + 1]));
                }
            }
        }

        private static double GetPolylineLengthRadians(IReadOnlyList<Double3> polylinePoints) {
            if (polylinePoints == null || polylinePoints.Count < 2) {
                return 0d;
            }

            double totalLengthRadians = 0d;
            for (int index = 0; index < polylinePoints.Count - 1; index++) {
                totalLengthRadians += GetArcLengthRadians(polylinePoints[index], polylinePoints[index + 1]);
            }

            return totalLengthRadians;
        }

        private static double GetArcLengthRadians(Double3 a, Double3 b) {
            return Math.Acos(Math.Clamp(Double3.Dot(a, b), -1.0, 1.0));
        }

        private static double ResolveAverageCellDiameterKm(int resolution) {
            if (resolution <= 0) {
                return 0d;
            }

            int totalCellCount = Dual.NumberOfCells(resolution);
            if (totalCellCount <= 0) {
                return 0d;
            }

            // Use the same equal-area-circle diameter heuristic as other resolution-safe display glyphs.
            double averageCellAreaKm2 = Earth.SurfaceAreaKm2 / totalCellCount;
            return 2d * Math.Sqrt(averageCellAreaKm2 / Math.PI);
        }

        private static double KmToRadians(double distanceKm) {
            return Math.Max(0d, distanceKm) / Earth.RadiusKm;
        }

        private static Double3 SlerpNormalized(Double3 a, Double3 b, double t) {
            double dot = Math.Clamp(Double3.Dot(a, b), -1.0, 1.0);
            double theta = Math.Acos(dot);
            if (theta < Double3.kEpsilon) return a;
            double sinTheta = Math.Sin(theta);
            return ((a * (Math.Sin((1.0 - t) * theta) / sinTheta))
                + (b * (Math.Sin(t * theta) / sinTheta))).normalized;
        }

        private static List<Double3> GetRenderedPoints(Feature feature) {
            if (feature.EdgeData is SubductionZoneData subductionData) {
                return subductionData.GetEffectivePoints();
            }

            return feature.EdgeData.GetCorePointCentres();
        }

        private static int GetRenderedSegmentCount(Feature feature, IReadOnlyList<Double3> renderedPoints) {
            if (feature.EdgeData.Closed) {
                return renderedPoints.Count;
            }

            return Math.Max(0, renderedPoints.Count - 1);
        }

        private static bool IsAppendageSegment(Feature feature, int segmentIndex, int renderedPointCount) {
            if (feature.EdgeData is not SubductionZoneData subductionData || renderedPointCount < 2) {
                return false;
            }

            if (subductionData.UseStartAppendage && segmentIndex == 0) {
                return true;
            }

            if (subductionData.UseEndAppendage && segmentIndex == renderedPointCount - 2) {
                return true;
            }

            return false;
        }

        private void EmitAnchorAppendages(SubductionZoneData subductionData, Dual dual, VisualizationContext visualizationContext) {
            bool hasMainPolyline = _mainPolylinePoints.Count > 0;
            if (!hasMainPolyline) return;

            Double3 mainStartPoint = hasMainPolyline ? _mainPolylinePoints[0] : Double3.zero;
            Double3 mainEndPoint = hasMainPolyline ? _mainPolylinePoints[^1] : Double3.zero;
            int mainStartCell = dual.GetClosestCell(mainStartPoint).Index;
            int mainEndCell = dual.GetClosestCell(mainEndPoint).Index;
            bool contourMode = subductionData.ContourMode != AnchorContourMode.Centre;

            if (subductionData.UseStartAppendage) {
                int startCell = dual.GetClosestCell(subductionData.StartAppendagePoint).Index;
                List<int> startPath = AStarCellPath(dual, startCell, mainStartCell);
                if (contourMode && hasMainPolyline && startPath.Count > 1) {
                    EmitCellSegments(startPath.GetRange(0, startPath.Count - 1), dual, visualizationContext, _appendageSegments);
                    TryEmitBridgeSegment(dual.Cells[startPath[^2]].Centre, mainStartPoint, visualizationContext, _appendageSegments);
                } else {
                    EmitCellSegments(startPath, dual, visualizationContext, _appendageSegments);
                    if (hasMainPolyline) {
                        TryEmitBridgeSegment(dual.Cells[mainStartCell].Centre, mainStartPoint, visualizationContext, _appendageSegments);
                    }
                }
            }

            if (subductionData.UseEndAppendage) {
                int endCell = dual.GetClosestCell(subductionData.EndAppendagePoint).Index;
                List<int> endPath = AStarCellPath(dual, mainEndCell, endCell);
                if (contourMode && hasMainPolyline && endPath.Count > 1) {
                    TryEmitBridgeSegment(mainEndPoint, dual.Cells[endPath[1]].Centre, visualizationContext, _appendageSegments);
                    EmitCellSegments(endPath.GetRange(1, endPath.Count - 1), dual, visualizationContext, _appendageSegments);
                } else {
                    if (hasMainPolyline) {
                        TryEmitBridgeSegment(mainEndPoint, dual.Cells[mainEndCell].Centre, visualizationContext, _appendageSegments);
                    }
                    EmitCellSegments(endPath, dual, visualizationContext, _appendageSegments);
                }
            }
        }

        private static void TryEmitBridgeSegment(
            Double3 start,
            Double3 end,
            VisualizationContext visualizationContext,
            ICollection<(Vector3 a, Vector3 b)> target) {
            if ((start - end).sqrMagnitude <= 1e-12) {
                return;
            }

            EmitProjectedPolylineSegments(new[] { start, end }, visualizationContext, target);
        }

        private static void AppendCellPathCenters(ICollection<Double3> target, IEnumerable<int> path, Dual dual) {
            if (target == null || path == null) {
                return;
            }

            foreach (int cellIndex in path) {
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                AppendPolylinePoint(target, dual.Cells[cellIndex].Centre);
            }
        }

        private static void AppendPolylinePoints(ICollection<Double3> target, IEnumerable<Double3> points) {
            if (target == null || points == null) {
                return;
            }

            foreach (Double3 point in points) {
                AppendPolylinePoint(target, point);
            }
        }

        private static void AppendPolylinePoint(ICollection<Double3> target, Double3 point) {
            if (target is List<Double3> list &&
                list.Count > 0 &&
                (list[^1] - point).sqrMagnitude <= 1e-12) {
                return;
            }

            target.Add(point.normalized);
        }

        private static void EmitProjectedPolylineSegments(
            IReadOnlyList<Double3> points,
            VisualizationContext visualizationContext,
            ICollection<(Vector3 a, Vector3 b)> target) {
            if (points == null || points.Count < 2 || target == null) {
                return;
            }

            ProjectedPolyline projected = VisualizationService.ProjectPolyline(
                visualizationContext,
                points,
                new ProjectedShapeOptions(
                    VisualizationLayer.Edge,
                    closedLoop: false,
                    duplicateLoopClosureVertex: false));

            for (int pieceIndex = 0; pieceIndex < projected.Pieces.Count; pieceIndex++) {
                IReadOnlyList<Vector3> vertices = projected.Pieces[pieceIndex].WorldVertices;
                for (int vertexIndex = 0; vertexIndex < vertices.Count - 1; vertexIndex++) {
                    target.Add((vertices[vertexIndex], vertices[vertexIndex + 1]));
                }
            }
        }
        #endregion

        #region GL Rendering
        private void OnEndCameraRendering(ScriptableRenderContext ctx, Camera cam) {
            // Only render for scene view and game cameras
            if (cam.cameraType != CameraType.SceneView && cam.cameraType != CameraType.Game) return;

            if (_segments.Count == 0 &&
                _appendageSegments.Count == 0 &&
                _subductionTeeth.Count == 0 &&
                _ghostSegments.Count == 0) return;

            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            Feature feature = featuresManager.FindFeatureById(FeatureID);
            if (feature == null) return;

            if (!feature.UseFillColor) return;

            EnsureMaterial();
            _lineMaterial.SetPass(0);

            Color lineColor = GetRenderedLineColor(feature);
            Color toothColor = GetRenderedToothColor(feature);

            if (_subductionTeeth.Count > 0) {
                GL.Begin(GL.TRIANGLES);
                GL.Color(toothColor);
                foreach ((Vector3 a, Vector3 b, Vector3 c) in _subductionTeeth) {
                    GL.Vertex(a);
                    GL.Vertex(b);
                    GL.Vertex(c);
                }
                GL.End();
            }

            GL.Begin(GL.LINES);

            // Main polyline
            GL.Color(lineColor);
            foreach ((Vector3 a, Vector3 b) in _segments) {
                GL.Vertex(a);
                GL.Vertex(b);
            }

            // Appendage connectors use a distinct tint so they read as trench extensions.
            Color appendageColor = new Color(0.2f, 0.9f, 1.0f, 1f);
            appendageColor.a = 1f;
            GL.Color(appendageColor);
            foreach ((Vector3 a, Vector3 b) in _appendageSegments) {
                GL.Vertex(a);
                GL.Vertex(b);
            }

            GL.End();

            // Ghost segments (anchor mode, margin > 0) — same line color at 30% alpha
            if (_ghostSegments.Count > 0) {
                GL.Begin(GL.LINES);
                Color ghostColor = lineColor;
                ghostColor.a = 0.3f;
                GL.Color(ghostColor);
                foreach ((Vector3 a, Vector3 b) in _ghostSegments) {
                    GL.Vertex(a);
                    GL.Vertex(b);
                }
                GL.End();
            }
        }

        private void EnsureMaterial() {
            if (_lineMaterial != null) return;
            Shader shader = Shader.Find("Hidden/Internal-Colored");
            _lineMaterial = new Material(shader) {
                hideFlags = HideFlags.HideAndDontSave
            };
            _lineMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _lineMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _lineMaterial.SetInt("_Cull", (int)CullMode.Off);
            _lineMaterial.SetInt("_ZWrite", 0);
            _lineMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
            _lineMaterial.renderQueue = (int)RenderQueue.Overlay;
        }

        private Color GetRenderedLineColor(Feature feature) {
            Color lineColor = feature.FillColor;
            if (feature.Type != FeatureType.SubductionZone || !IsSelected(feature.ID)) {
                return lineColor;
            }

            Color highlight = new Color(1.0f, 0.95f, 0.45f, 1f);
            Color selectedColor = Color.Lerp(lineColor, highlight, 0.55f);
            selectedColor.a = 1f;
            return selectedColor;
        }

        private static Color GetRenderedToothColor(Feature feature) {
            Color toothColor = feature != null ? feature.FillColor : Color.white;
            toothColor.a = 1f;
            return toothColor;
        }

        private bool IsSelected(string featureID) {
            if (string.IsNullOrEmpty(featureID)) return false;
            return FeaturesManager.HighlightedFeatureID == featureID;
        }
        #endregion
    }
}
