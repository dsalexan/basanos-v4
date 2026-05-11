using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Planet;

namespace Basanos.Runtime.Features {
    public sealed class AnchorPolylineResolution {
        public List<Double3> MainPoints { get; } = new();
        public List<Double3> GhostPoints { get; } = new();
        public bool UsedAnchorGeometry { get; set; }
    }

    public static class AnchorPolylineResolver {
        private const double AnchorMarginSpacingScale = 1.051d;

        public static bool TryResolve(
            EdgeFeatureData edgeData,
            int resolution,
            out AnchorPolylineResolution result) {
            result = new AnchorPolylineResolution();
            if (edgeData == null || resolution <= 0) {
                return false;
            }

            IReadOnlyList<EdgePolylinePoint> points = edgeData.GetPolylinePoints();
            bool hasAnchoredPoints = edgeData.HasAnchoredPoints;
            bool hasControlPoints = edgeData.HasControlPoints;
            if (points.Count < 2 || (!hasAnchoredPoints && !hasControlPoints)) {
                return false;
            }

            Dual dual = Builder.GetOrBuild(resolution);
            if (dual == null) {
                return false;
            }

            HashSet<int> anchorSet = null;
            if (hasAnchoredPoints) {
                if (string.IsNullOrEmpty(edgeData.AnchorFeatureID)) {
                    return false;
                }

                FeaturesManager featuresManager = FeaturesManager.Instance;
                Feature anchorFeature = featuresManager?.FindFeatureById(edgeData.AnchorFeatureID);
                if (anchorFeature == null) {
                    return false;
                }

                CellCollection anchorCollection = FeatureDataCache.GetCellCollectionForFeatureOrDescendants(anchorFeature, resolution);
                if (anchorCollection?.Set == null || anchorCollection.Set.Count == 0) {
                    return false;
                }

                anchorSet = anchorCollection.Set;
                result.UsedAnchorGeometry = true;
            }

            BuildEffectivePolyline(edgeData, points, resolution, dual, anchorSet, result);
            return result.MainPoints.Count >= 2;
        }

        public static List<Double3> BuildEffectivePolylinePoints(
            EdgeFeatureData data,
            int resolution,
            out bool usedResolvedGeometry) {
            usedResolvedGeometry = false;
            if (!TryResolve(data, resolution, out AnchorPolylineResolution resolutionResult)) {
                return data?.GetCorePointCentres() ?? new List<Double3>();
            }

            usedResolvedGeometry = resolutionResult.UsedAnchorGeometry || (data?.HasControlPoints ?? false);
            return new List<Double3>(resolutionResult.MainPoints);
        }

        public static List<Double3> BuildEffectivePolylinePoints(
            SubductionZoneData data,
            int resolution,
            out bool usedAnchorGeometry) {
            usedAnchorGeometry = false;
            if (!TryResolve(data, resolution, out AnchorPolylineResolution resolutionResult)) {
                return data?.GetEffectivePoints() ?? new List<Double3>();
            }

            usedAnchorGeometry = resolutionResult.UsedAnchorGeometry;
            List<Double3> points = new();
            Dual dual = Builder.GetOrBuild(resolution);

            if (data.UseStartAppendage && resolutionResult.MainPoints.Count > 0) {
                int startCell = dual.GetClosestCell(data.StartAppendagePoint).Index;
                int mainStartCell = dual.GetClosestCell(resolutionResult.MainPoints[0]).Index;
                AppendCellPathCenters(points, AStarCellPath(dual, startCell, mainStartCell), dual);
            }

            AppendPositions(points, resolutionResult.MainPoints);

            if (data.UseEndAppendage && resolutionResult.MainPoints.Count > 0) {
                int mainEndCell = dual.GetClosestCell(resolutionResult.MainPoints[^1]).Index;
                if ((resolutionResult.MainPoints[^1] - dual.Cells[mainEndCell].Centre).sqrMagnitude > 1e-12) {
                    AppendPosition(points, dual.Cells[mainEndCell].Centre);
                }

                int endCell = dual.GetClosestCell(data.EndAppendagePoint).Index;
                List<int> endPath = AStarCellPath(dual, mainEndCell, endCell);
                if (endPath.Count > 1) {
                    AppendCellPathCenters(points, endPath.GetRange(1, endPath.Count - 1), dual);
                }
            }

            return points.Count >= 2 ? points : data.GetEffectivePoints();
        }

        private static void BuildEffectivePolyline(
            EdgeFeatureData edgeData,
            IReadOnlyList<EdgePolylinePoint> authoredPoints,
            int resolution,
            Dual dual,
            HashSet<int> anchorSet,
            AnchorPolylineResolution result) {
            Dictionary<int, TraceContext> contextByRing = null;
            TraceContext baseContext = null;
            if (anchorSet != null) {
                contextByRing = new Dictionary<int, TraceContext>();
                baseContext = GetContextForMargin(contextByRing, dual, anchorSet, resolution, 0d);
                if (baseContext.OrderedBoundary.Count < 2) {
                    return;
                }
            }

            if (edgeData.Closed) {
                BuildClosedEffectivePolyline(
                    edgeData,
                    authoredPoints,
                    resolution,
                    dual,
                    baseContext,
                    contextByRing,
                    result);
                return;
            }

            BuildOpenEffectivePolyline(
                edgeData,
                authoredPoints,
                resolution,
                dual,
                baseContext,
                contextByRing,
                result);
        }

        private static void BuildOpenEffectivePolyline(
            EdgeFeatureData edgeData,
            IReadOnlyList<EdgePolylinePoint> authoredPoints,
            int resolution,
            Dual dual,
            TraceContext baseContext,
            IDictionary<int, TraceContext> contextByRing,
            AnchorPolylineResolution result) {
            int currentEndpointIndex = FindNextNonControlPoint(authoredPoints, 0, false);
            if (currentEndpointIndex < 0) {
                return;
            }

            while (currentEndpointIndex >= 0 && currentEndpointIndex < authoredPoints.Count - 1) {
                int nextEndpointIndex = FindNextNonControlPoint(authoredPoints, currentEndpointIndex + 1, false);
                if (nextEndpointIndex < 0) {
                    break;
                }

                AppendResolvedSpan(
                    edgeData,
                    authoredPoints,
                    currentEndpointIndex,
                    nextEndpointIndex,
                    resolution,
                    dual,
                    baseContext,
                    contextByRing,
                    result);

                currentEndpointIndex = nextEndpointIndex;
            }
        }

        private static void BuildClosedEffectivePolyline(
            EdgeFeatureData edgeData,
            IReadOnlyList<EdgePolylinePoint> authoredPoints,
            int resolution,
            Dual dual,
            TraceContext baseContext,
            IDictionary<int, TraceContext> contextByRing,
            AnchorPolylineResolution result) {
            int startEndpointIndex = FindNextNonControlPoint(authoredPoints, 0, true);
            if (startEndpointIndex < 0) {
                return;
            }

            int currentEndpointIndex = startEndpointIndex;
            bool firstSegment = true;
            do {
                int nextEndpointIndex = FindNextNonControlPoint(authoredPoints, currentEndpointIndex + 1, true);
                if (nextEndpointIndex < 0) {
                    return;
                }

                AppendResolvedSpan(
                    edgeData,
                    authoredPoints,
                    currentEndpointIndex,
                    nextEndpointIndex,
                    resolution,
                    dual,
                    baseContext,
                    contextByRing,
                    result);

                currentEndpointIndex = nextEndpointIndex;
                firstSegment = false;
            } while (firstSegment || currentEndpointIndex != startEndpointIndex);
        }

        private static void AppendResolvedSpan(
            EdgeFeatureData edgeData,
            IReadOnlyList<EdgePolylinePoint> authoredPoints,
            int fromIndex,
            int toIndex,
            int resolution,
            Dual dual,
            TraceContext baseContext,
            IDictionary<int, TraceContext> contextByRing,
            AnchorPolylineResolution result) {
            if (fromIndex < 0 || toIndex < 0 || fromIndex >= authoredPoints.Count || toIndex >= authoredPoints.Count) {
                return;
            }

            if (!HasIntermediateControlPoints(edgeData, authoredPoints, fromIndex, toIndex)) {
                AppendLinearSpan(
                    result.MainPoints,
                    result.GhostPoints,
                    edgeData,
                    dual,
                    baseContext,
                    contextByRing,
                    resolution,
                    fromIndex,
                    toIndex,
                    authoredPoints[fromIndex],
                    authoredPoints[toIndex]);
                return;
            }

            AppendCurvedSpan(
                result.MainPoints,
                edgeData,
                authoredPoints,
                fromIndex,
                toIndex,
                resolution,
                dual,
                baseContext,
                contextByRing);
        }

        private static bool HasIntermediateControlPoints(
            EdgeFeatureData edgeData,
            IReadOnlyList<EdgePolylinePoint> authoredPoints,
            int fromIndex,
            int toIndex) {
            int pointCount = authoredPoints.Count;
            int currentIndex = (fromIndex + 1) % pointCount;
            while (currentIndex != toIndex) {
                if (authoredPoints[currentIndex].IsControl) {
                    return true;
                }

                currentIndex = (currentIndex + 1) % pointCount;
            }

            return false;
        }

        private static void AppendLinearSpan(
            List<Double3> mainPoints,
            List<Double3> ghostPoints,
            EdgeFeatureData edgeData,
            Dual dual,
            TraceContext baseContext,
            IDictionary<int, TraceContext> contextByRing,
            int resolution,
            int fromIndex,
            int toIndex,
            EdgePolylinePoint fromPoint,
            EdgePolylinePoint toPoint) {
            if (!fromPoint.IsAnchored && !toPoint.IsAnchored) {
                AppendFreeSpan(mainPoints, dual, fromPoint.CellCentre, toPoint.CellCentre);
                return;
            }

            if (fromPoint.IsAnchored && toPoint.IsAnchored) {
                AppendAnchoredSpan(
                    mainPoints,
                    ghostPoints,
                    edgeData,
                    dual,
                    baseContext,
                    contextByRing,
                    resolution,
                    edgeData.GetContourMode(),
                    fromIndex,
                    toIndex,
                    fromPoint,
                    toPoint);
                return;
            }

            AppendMixedSpan(
                mainPoints,
                edgeData,
                dual,
                baseContext,
                contextByRing,
                resolution,
                edgeData.GetContourMode(),
                fromIndex,
                toIndex,
                fromPoint,
                toPoint);
        }

        private static void AppendFreeSpan(
            List<Double3> points,
            Dual dual,
            Double3 start,
            Double3 end) {
            int startCell = dual.GetClosestCell(start).Index;
            int endCell = dual.GetClosestCell(end).Index;
            AppendCellPathCenters(points, AStarCellPath(dual, startCell, endCell), dual);
        }

        private static void AppendCurvedSpan(
            List<Double3> points,
            EdgeFeatureData edgeData,
            IReadOnlyList<EdgePolylinePoint> authoredPoints,
            int fromIndex,
            int toIndex,
            int resolution,
            Dual dual,
            TraceContext baseContext,
            IDictionary<int, TraceContext> contextByRing) {
            if (!TryResolveEndpointSupport(
                    edgeData,
                    authoredPoints,
                    fromIndex,
                    resolution,
                    dual,
                    baseContext,
                    contextByRing,
                    out EndpointSupport fromSupport) ||
                !TryResolveEndpointSupport(
                    edgeData,
                    authoredPoints,
                    toIndex,
                    resolution,
                    dual,
                    baseContext,
                    contextByRing,
                    out EndpointSupport toSupport)) {
                AppendLinearSpan(
                    points,
                    new List<Double3>(),
                    edgeData,
                    dual,
                    baseContext,
                    contextByRing,
                    resolution,
                    fromIndex,
                    toIndex,
                    authoredPoints[fromIndex],
                    authoredPoints[toIndex]);
                return;
            }

            List<Double3> guidePoints = new();
            AppendPosition(guidePoints, fromSupport.SupportPosition);

            int pointCount = authoredPoints.Count;
            int currentIndex = (fromIndex + 1) % pointCount;
            while (currentIndex != toIndex) {
                EdgePolylinePoint point = authoredPoints[currentIndex];
                if (point.IsControl) {
                    AppendPosition(guidePoints, point.CellCentre);
                }

                currentIndex = (currentIndex + 1) % pointCount;
            }

            AppendPosition(guidePoints, toSupport.SupportPosition);
            if (guidePoints.Count < 2) {
                return;
            }

            List<int> realizedCells = RealizeCurveCells(guidePoints, dual, resolution);
            if (realizedCells.Count < 2) {
                AppendLinearSpan(
                    points,
                    new List<Double3>(),
                    edgeData,
                    dual,
                    baseContext,
                    contextByRing,
                    resolution,
                    fromIndex,
                    toIndex,
                    authoredPoints[fromIndex],
                    authoredPoints[toIndex]);
                return;
            }

            AppendRealizedCurve(points, dual, realizedCells, fromSupport, toSupport);
        }

        private static bool TryResolveEndpointSupport(
            EdgeFeatureData edgeData,
            IReadOnlyList<EdgePolylinePoint> authoredPoints,
            int pointIndex,
            int resolution,
            Dual dual,
            TraceContext baseContext,
            IDictionary<int, TraceContext> contextByRing,
            out EndpointSupport support) {
            support = default;
            if (pointIndex < 0 || pointIndex >= authoredPoints.Count) {
                return false;
            }

            EdgePolylinePoint point = authoredPoints[pointIndex];
            if (!point.IsAnchored) {
                int cellIndex = dual.GetClosestCell(point.CellCentre).Index;
                support = new EndpointSupport(cellIndex, dual.Cells[cellIndex].Centre);
                return true;
            }

            if (baseContext == null || contextByRing == null) {
                return false;
            }

            double marginKm = edgeData.GetEffectiveAnchorPointMarginKm(pointIndex);
            TraceContext context = GetContextForMargin(contextByRing, dual, baseContext.TraceSet, resolution, marginKm);
            int mappedAnchorCell = MapAnchorCellToContext(dual, context, edgeData.GetContourMode(), point.AnchorCellIndex);
            Double3 supportPoint = ResolveAnchorSupportPoint(edgeData.GetContourMode(), dual, context, mappedAnchorCell);
            support = new EndpointSupport(mappedAnchorCell, supportPoint);
            return true;
        }

        private static List<int> RealizeCurveCells(
            IReadOnlyList<Double3> guidePoints,
            Dual dual,
            int resolution) {
            List<int> cells = new();
            if (guidePoints == null || guidePoints.Count < 2) {
                return cells;
            }

            double sampleSpacingRadians = ResolveCurveSampleSpacingRadians(resolution);
            double guideLengthRadians = ApproximateGuideLengthRadians(guidePoints);
            int sampleCount = Math.Max(8, (int)Math.Ceiling(guideLengthRadians / Math.Max(sampleSpacingRadians, 1e-6d)));
            for (int sampleIndex = 0; sampleIndex <= sampleCount; sampleIndex++) {
                double t = sampleCount <= 0 ? 0d : sampleIndex / (double)sampleCount;
                Double3 samplePoint = EvaluateSphericalBezier(guidePoints, t);
                int cellIndex = dual.GetClosestCell(samplePoint).Index;
                if (cells.Count == 0 || cells[^1] != cellIndex) {
                    cells.Add(cellIndex);
                }
            }

            return cells;
        }

        private static void AppendRealizedCurve(
            List<Double3> points,
            Dual dual,
            IReadOnlyList<int> realizedCells,
            EndpointSupport fromSupport,
            EndpointSupport toSupport) {
            if ((fromSupport.SupportPosition - dual.Cells[fromSupport.CellIndex].Centre).sqrMagnitude > 1e-12) {
                AppendPosition(points, fromSupport.SupportPosition);
            }

            AppendStitchedCellPath(points, dual, fromSupport.CellIndex, realizedCells[0]);
            for (int index = 0; index < realizedCells.Count - 1; index++) {
                AppendStitchedCellPath(points, dual, realizedCells[index], realizedCells[index + 1]);
            }
            AppendStitchedCellPath(points, dual, realizedCells[^1], toSupport.CellIndex);

            if ((toSupport.SupportPosition - dual.Cells[toSupport.CellIndex].Centre).sqrMagnitude > 1e-12) {
                AppendPosition(points, toSupport.SupportPosition);
            }
        }

        private static void AppendStitchedCellPath(
            List<Double3> points,
            Dual dual,
            int fromCell,
            int toCell) {
            AppendCellPathCenters(points, AStarCellPath(dual, fromCell, toCell), dual);
        }

        private static void AppendAnchoredSpan(
            List<Double3> mainPoints,
            List<Double3> ghostPoints,
            EdgeFeatureData edgeData,
            Dual dual,
            TraceContext baseContext,
            IDictionary<int, TraceContext> contextByRing,
            int resolution,
            AnchorContourMode contourMode,
            int fromIndex,
            int toIndex,
            EdgePolylinePoint fromPoint,
            EdgePolylinePoint toPoint) {
            double fromMarginKm = edgeData.GetEffectiveAnchorPointMarginKm(fromIndex);
            double toMarginKm = edgeData.GetEffectiveAnchorPointMarginKm(toIndex);

            if (Math.Abs(fromMarginKm - toMarginKm) <= 1e-9) {
                TraceContext context = GetContextForMargin(contextByRing, dual, baseContext.TraceSet, resolution, fromMarginKm);
                AppendAnchoredSpanForContext(
                    mainPoints,
                    contourMode,
                    dual,
                    context,
                    fromPoint.AnchorCellIndex,
                    toPoint.AnchorCellIndex);
            } else {
                List<int> baseSegment = GetBoundarySegment(
                    baseContext.OrderedBoundary,
                    baseContext.BoundaryPositionByCell,
                    fromPoint.AnchorCellIndex,
                    toPoint.AnchorCellIndex);

                for (int pointIndex = 0; pointIndex < baseSegment.Count; pointIndex++) {
                    double t = baseSegment.Count <= 1 ? 0d : pointIndex / (double)(baseSegment.Count - 1);
                    double marginKm = Lerp(fromMarginKm, toMarginKm, t);
                    TraceContext localContext = GetContextForMargin(contextByRing, dual, baseContext.TraceSet, resolution, marginKm);
                    AppendLocalMarginPoint(mainPoints, contourMode, dual, localContext, baseSegment[pointIndex]);
                }
            }

            if (fromMarginKm > 0d || toMarginKm > 0d) {
                List<int> ghostSegment = GetBoundarySegment(
                    baseContext.OrderedBoundary,
                    baseContext.BoundaryPositionByCell,
                    fromPoint.AnchorCellIndex,
                    toPoint.AnchorCellIndex);
                AppendCellPathCenters(ghostPoints, ghostSegment, dual);
            }
        }

        private static void AppendMixedSpan(
            List<Double3> points,
            EdgeFeatureData edgeData,
            Dual dual,
            TraceContext baseContext,
            IDictionary<int, TraceContext> contextByRing,
            int resolution,
            AnchorContourMode contourMode,
            int fromIndex,
            int toIndex,
            EdgePolylinePoint fromPoint,
            EdgePolylinePoint toPoint) {
            bool anchoredFirst = fromPoint.IsAnchored;
            EdgePolylinePoint anchoredPoint = anchoredFirst ? fromPoint : toPoint;
            EdgePolylinePoint freePoint = anchoredFirst ? toPoint : fromPoint;
            int anchoredIndex = anchoredFirst ? fromIndex : toIndex;
            double marginKm = edgeData.GetEffectiveAnchorPointMarginKm(anchoredIndex);
            TraceContext context = GetContextForMargin(contextByRing, dual, baseContext.TraceSet, resolution, marginKm);
            int freeCell = dual.GetClosestCell(freePoint.CellCentre).Index;

            if (anchoredFirst) {
                AppendAnchoredToFreeSpan(points, dual, context, contourMode, anchoredPoint.AnchorCellIndex, freeCell);
                return;
            }

            AppendFreeToAnchoredSpan(points, dual, context, contourMode, freeCell, anchoredPoint.AnchorCellIndex);
        }

        private static void AppendAnchoredToFreeSpan(
            List<Double3> points,
            Dual dual,
            TraceContext context,
            AnchorContourMode contourMode,
            int anchorCellIndex,
            int freeCell) {
            if (context.OrderedBoundary.Count == 0) {
                AppendCellPathCenters(points, AStarCellPath(dual, anchorCellIndex, freeCell), dual);
                return;
            }

            int exitCell = FindNearestInList(dual.Cells[freeCell].Centre, context.OrderedBoundary, dual);
            AppendAnchoredSpanForContext(points, contourMode, dual, context, anchorCellIndex, exitCell);

            Double3 exitCellCentre = dual.Cells[exitCell].Centre;
            Double3 exitSupportPoint = ResolveAnchorSupportPoint(contourMode, dual, context, exitCell);
            if ((exitSupportPoint - exitCellCentre).sqrMagnitude > 1e-12) {
                AppendPosition(points, exitCellCentre);
            }

            AppendCellPathCenters(points, AStarCellPath(dual, exitCell, freeCell), dual);
        }

        private static void AppendFreeToAnchoredSpan(
            List<Double3> points,
            Dual dual,
            TraceContext context,
            AnchorContourMode contourMode,
            int freeCell,
            int anchorCellIndex) {
            int mappedAnchorCell = MapAnchorCellToContext(dual, context, contourMode, anchorCellIndex);
            AppendCellPathCenters(points, AStarCellPath(dual, freeCell, mappedAnchorCell), dual);
            AppendAnchoredSpanForContext(points, contourMode, dual, context, anchorCellIndex, anchorCellIndex);
        }

        private static TraceContext GetContextForMargin(
            IDictionary<int, TraceContext> contextByRing,
            Dual dual,
            HashSet<int> anchorSet,
            int resolution,
            double marginKm) {
            int rings = MarginKmToRings(marginKm, resolution);
            if (!contextByRing.TryGetValue(rings, out TraceContext context)) {
                context = BuildTraceContextForRings(dual, anchorSet, rings);
                contextByRing[rings] = context;
            }

            return context;
        }

        private static void AppendAnchoredSpanForContext(
            List<Double3> points,
            AnchorContourMode contourMode,
            Dual dual,
            TraceContext context,
            int fromAnchorCell,
            int toAnchorCell) {
            int mappedFrom = MapAnchorCellToContext(dual, context, contourMode, fromAnchorCell);
            int mappedTo = MapAnchorCellToContext(dual, context, contourMode, toAnchorCell);

            if (contourMode == AnchorContourMode.Centre) {
                List<int> boundarySegment = GetBoundarySegment(
                    context.OrderedBoundary,
                    context.BoundaryPositionByCell,
                    mappedFrom,
                    mappedTo);
                AppendCellPathCenters(points, boundarySegment, dual);
                return;
            }

            if (contourMode == AnchorContourMode.Inner) {
                context.EnsureInnerContour(dual);
                List<int> boundarySegment = GetBoundarySegment(
                    context.OrderedBoundary,
                    context.BoundaryPositionByCell,
                    mappedFrom,
                    mappedTo);
                AppendPositions(points, GetContourSegment(context.InnerContour, context.InnerContourRuns, boundarySegment));
                return;
            }

            context.EnsureOuterContour(dual);
            int fromSampleIndex = FindNearestContourSampleIndex(
                context.OuterContour.Samples,
                dual.Cells[mappedFrom].Centre,
                mappedFrom);
            int toSampleIndex = FindNearestContourSampleIndex(
                context.OuterContour.Samples,
                dual.Cells[mappedTo].Centre,
                mappedTo);
            AppendPositions(points, GetContourSegment(context.OuterContour.Samples, fromSampleIndex, toSampleIndex));
        }

        private static int MapAnchorCellToContext(
            Dual dual,
            TraceContext context,
            AnchorContourMode contourMode,
            int anchorCellIndex) {
            if (anchorCellIndex < 0 || anchorCellIndex >= dual.Cells.Length) {
                return context.OrderedBoundary.Count > 0 ? context.OrderedBoundary[0] : 0;
            }

            bool remapToBoundary = context.Rings > 0 || contourMode != AnchorContourMode.Centre;
            return remapToBoundary
                ? FindNearestInList(dual.Cells[anchorCellIndex].Centre, context.OrderedBoundary, dual)
                : anchorCellIndex;
        }

        private static Double3 ResolveAnchorSupportPoint(
            AnchorContourMode contourMode,
            Dual dual,
            TraceContext context,
            int mappedAnchorCell) {
            if (contourMode == AnchorContourMode.Centre) {
                return dual.Cells[mappedAnchorCell].Centre;
            }

            if (contourMode == AnchorContourMode.Inner) {
                context.EnsureInnerContour(dual);
                ContourRun? run = FindContourRun(context.InnerContourRuns, mappedAnchorCell);
                if (!run.HasValue) {
                    return dual.Cells[mappedAnchorCell].Centre;
                }

                Double3 bestPoint = dual.Cells[mappedAnchorCell].Centre;
                double bestDot = double.NegativeInfinity;
                for (int index = run.Value.StartIndex; index <= run.Value.EndIndex; index++) {
                    Double3 candidate = context.InnerContour[index].Position;
                    double dot = Double3.Dot(candidate, dual.Cells[mappedAnchorCell].Centre);
                    if (dot > bestDot) {
                        bestDot = dot;
                        bestPoint = candidate;
                    }
                }

                return bestPoint;
            }

            context.EnsureOuterContour(dual);
            int sampleIndex = FindNearestContourSampleIndex(
                context.OuterContour.Samples,
                dual.Cells[mappedAnchorCell].Centre,
                mappedAnchorCell);
            return sampleIndex >= 0
                ? context.OuterContour.Samples[sampleIndex].Position
                : dual.Cells[mappedAnchorCell].Centre;
        }

        private static void AppendLocalMarginPoint(
            List<Double3> points,
            AnchorContourMode contourMode,
            Dual dual,
            TraceContext context,
            int referenceCell) {
            if (referenceCell < 0 || referenceCell >= dual.Cells.Length || context.OrderedBoundary.Count == 0) {
                return;
            }

            int mappedCell = FindNearestInList(dual.Cells[referenceCell].Centre, context.OrderedBoundary, dual);
            if (contourMode == AnchorContourMode.Centre) {
                AppendPosition(points, dual.Cells[mappedCell].Centre);
                return;
            }

            if (contourMode == AnchorContourMode.Inner) {
                context.EnsureInnerContour(dual);
                ContourRun? run = FindContourRun(context.InnerContourRuns, mappedCell);
                if (run.HasValue) {
                    AppendContourRun(points, context.InnerContour, run.Value, true);
                    return;
                }

                AppendPosition(points, dual.Cells[mappedCell].Centre);
                return;
            }

            context.EnsureOuterContour(dual);
            int sampleIndex = FindNearestContourSampleIndex(
                context.OuterContour.Samples,
                dual.Cells[mappedCell].Centre,
                mappedCell);
            if (sampleIndex >= 0) {
                AppendPosition(points, context.OuterContour.Samples[sampleIndex].Position);
            } else {
                AppendPosition(points, dual.Cells[mappedCell].Centre);
            }
        }

        private static TraceContext BuildTraceContextForRings(Dual dual, HashSet<int> anchorSet, int rings) {
            HashSet<int> traceSet = rings > 0
                ? new CellCollection(dual, anchorSet).Grow(Math.Max(1, rings))
                : new HashSet<int>(anchorSet);
            List<int> orderedBoundary = CellCollection.TraceOrderedBoundary(dual, traceSet);
            return new TraceContext(traceSet, orderedBoundary, rings);
        }

        private static double Lerp(double a, double b, double t) {
            return a + (b - a) * Math.Clamp(t, 0d, 1d);
        }

        private static int FindNextNonControlPoint(
            IReadOnlyList<EdgePolylinePoint> points,
            int startIndex,
            bool wrap) {
            if (points == null || points.Count == 0) {
                return -1;
            }

            if (!wrap) {
                for (int index = Math.Max(0, startIndex); index < points.Count; index++) {
                    if (!points[index].IsControl) {
                        return index;
                    }
                }

                return -1;
            }

            int count = points.Count;
            int normalizedStart = ((startIndex % count) + count) % count;
            for (int step = 0; step < count; step++) {
                int index = (normalizedStart + step) % count;
                if (!points[index].IsControl) {
                    return index;
                }
            }

            return -1;
        }

        private static double ResolveCurveSampleSpacingRadians(int resolution) {
            return ResolveAverageCellDiameterKm(resolution) * 0.5d / Earth.RadiusKm;
        }

        private static double ResolveAverageCellDiameterKm(int resolution) {
            if (resolution <= 0) {
                return 0d;
            }

            int totalCellCount = Dual.NumberOfCells(resolution);
            if (totalCellCount <= 0) {
                return 0d;
            }

            double averageCellAreaKm2 = Earth.SurfaceAreaKm2 / totalCellCount;
            return 2d * Math.Sqrt(averageCellAreaKm2 / Math.PI);
        }

        private static double ApproximateGuideLengthRadians(IReadOnlyList<Double3> guidePoints) {
            if (guidePoints == null || guidePoints.Count < 2) {
                return 0d;
            }

            double lengthRadians = 0d;
            for (int index = 0; index < guidePoints.Count - 1; index++) {
                lengthRadians += Math.Acos(Math.Clamp(Double3.Dot(guidePoints[index], guidePoints[index + 1]), -1d, 1d));
            }

            return lengthRadians;
        }

        private static Double3 EvaluateSphericalBezier(
            IReadOnlyList<Double3> controlPoints,
            double t) {
            if (controlPoints == null || controlPoints.Count == 0) {
                return Double3.forward;
            }

            if (controlPoints.Count == 1) {
                return controlPoints[0].normalized;
            }

            List<Double3> working = new(controlPoints.Count);
            for (int index = 0; index < controlPoints.Count; index++) {
                working.Add(controlPoints[index].normalized);
            }

            while (working.Count > 1) {
                List<Double3> next = new(working.Count - 1);
                for (int index = 0; index < working.Count - 1; index++) {
                    next.Add(SlerpNormalized(working[index], working[index + 1], t));
                }

                working = next;
            }

            return working[0].normalized;
        }

        private static Double3 SlerpNormalized(Double3 from, Double3 to, double t) {
            double dot = Math.Clamp(Double3.Dot(from, to), -1d, 1d);
            if (dot > 0.999999d) {
                return (from + (to - from) * Math.Clamp(t, 0d, 1d)).normalized;
            }

            double theta = Math.Acos(dot);
            double sinTheta = Math.Sin(theta);
            double clampedT = Math.Clamp(t, 0d, 1d);
            return ((from * (Math.Sin((1d - clampedT) * theta) / sinTheta)) +
                    (to * (Math.Sin(clampedT * theta) / sinTheta))).normalized;
        }

        public static int MarginKmToRings(double marginKm, int resolution) {
            int frequency = 1 << resolution;
            double cellSpacingKm = Earth.RadiusKm * AnchorMarginSpacingScale / frequency;
            return Math.Max(0, (int)Math.Round(Math.Max(0d, marginKm) / cellSpacingKm));
        }

        private static int FindNearestInList(Double3 position, IReadOnlyList<int> cellIndices, Dual dual) {
            if (cellIndices == null || cellIndices.Count == 0) {
                return 0;
            }

            int nearest = cellIndices[0];
            double maxDot = -2d;
            for (int index = 0; index < cellIndices.Count; index++) {
                double dot = Double3.Dot(position, dual.Cells[cellIndices[index]].Centre);
                if (dot > maxDot) {
                    maxDot = dot;
                    nearest = cellIndices[index];
                }
            }

            return nearest;
        }

        private static List<int> GetBoundarySegment(
            IReadOnlyList<int> orderedBoundary,
            IReadOnlyDictionary<int, int> boundaryPositionByCell,
            int fromCell,
            int toCell) {
            if (!boundaryPositionByCell.TryGetValue(fromCell, out int fromPosition) ||
                !boundaryPositionByCell.TryGetValue(toCell, out int toPosition)) {
                return new List<int> { fromCell, toCell };
            }

            int count = orderedBoundary.Count;
            int forward = (toPosition - fromPosition + count) % count;
            int backward = count - forward;
            List<int> segment = new();

            if (forward <= backward) {
                for (int index = 0; index <= forward; index++) {
                    segment.Add(orderedBoundary[(fromPosition + index) % count]);
                }
            } else {
                for (int index = 0; index <= backward; index++) {
                    segment.Add(orderedBoundary[(fromPosition - index + count) % count]);
                }
            }

            return segment;
        }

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
                AppendPosition(segment, contourSamples[sampleIndex].Position);
            }

            return segment;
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
            return forwardArc.Count > 0 ? forwardArc : empty;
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
                AppendPosition(vertices, boundary[boundaryIndex]);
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

        private static ContourRun? FindContourRun(IReadOnlyList<ContourRun> contourRuns, int cell) {
            if (contourRuns == null) {
                return null;
            }

            for (int index = 0; index < contourRuns.Count; index++) {
                if (contourRuns[index].Cell == cell) {
                    return contourRuns[index];
                }
            }

            return null;
        }

        private static void AppendContourRun(
            ICollection<Double3> target,
            IReadOnlyList<BoundaryContourPoint> contour,
            ContourRun run,
            bool forward) {
            if (forward) {
                for (int index = run.StartIndex; index <= run.EndIndex; index++) {
                    AppendPosition(target, contour[index].Position);
                }
            } else {
                for (int index = run.EndIndex; index >= run.StartIndex; index--) {
                    AppendPosition(target, contour[index].Position);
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

        private static void AppendCellPathCenters(ICollection<Double3> output, IEnumerable<int> cellIndices, Dual dual) {
            if (output == null || cellIndices == null || dual == null) {
                return;
            }

            foreach (int cellIndex in cellIndices) {
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                AppendPosition(output, dual.Cells[cellIndex].Centre);
            }
        }

        private static void AppendPositions(ICollection<Double3> output, IEnumerable<Double3> positions) {
            if (output == null || positions == null) {
                return;
            }

            foreach (Double3 position in positions) {
                AppendPosition(output, position);
            }
        }

        private static void AppendPosition(ICollection<Double3> output, Double3 position) {
            if (output is List<Double3> points &&
                points.Count > 0 &&
                (points[^1] - position).sqrMagnitude <= 1e-12) {
                return;
            }

            output.Add(position.normalized);
        }

        public static List<int> AStarCellPath(Dual dual, int startIdx, int endIdx) {
            if (startIdx == endIdx) {
                return new List<int> { startIdx };
            }

            Double3 targetCentre = dual.Cells[endIdx].Centre;
            SortedList<double, int> openSet = new(Comparer<double>.Create((a, b) => a == b ? 1 : a.CompareTo(b)));
            Dictionary<int, int> cameFrom = new();
            Dictionary<int, int> gScore = new();

            gScore[startIdx] = 0;
            double h0 = 1d - Double3.Dot(dual.Cells[startIdx].Centre, targetCentre);
            openSet.Add(h0, startIdx);

            int maxHops = dual.Cells.Length;
            while (openSet.Count > 0) {
                KeyValuePair<double, int> first = new(openSet.Keys[0], openSet.Values[0]);
                openSet.RemoveAt(0);
                int current = first.Value;

                if (current == endIdx) {
                    List<int> path = new();
                    int node = endIdx;
                    while (cameFrom.TryGetValue(node, out int previous)) {
                        path.Add(node);
                        node = previous;
                    }

                    path.Add(startIdx);
                    path.Reverse();
                    return path;
                }

                int currentScore = gScore.TryGetValue(current, out int storedScore) ? storedScore : int.MaxValue;
                if (currentScore >= maxHops) {
                    continue;
                }

                int[] neighbours = dual.Neighbourhood[current];
                if (neighbours == null) {
                    continue;
                }

                foreach (int neighbour in neighbours) {
                    int tentativeScore = currentScore + 1;
                    if (gScore.TryGetValue(neighbour, out int existingScore) && tentativeScore >= existingScore) {
                        continue;
                    }

                    gScore[neighbour] = tentativeScore;
                    cameFrom[neighbour] = current;

                    double heuristic = 1d - Double3.Dot(dual.Cells[neighbour].Centre, targetCentre);
                    double priority = tentativeScore + heuristic;
                    while (openSet.ContainsKey(priority)) {
                        priority += 1e-10;
                    }

                    openSet.Add(priority, neighbour);
                }
            }

            return new List<int> { startIdx, endIdx };
        }

        private readonly struct EndpointSupport {
            public EndpointSupport(int cellIndex, Double3 supportPosition) {
                CellIndex = cellIndex;
                SupportPosition = supportPosition;
            }

            public int CellIndex { get; }
            public Double3 SupportPosition { get; }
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

        private sealed class TraceContext {
            private bool _hasOuterContour;
            private CellCollection.ContourLoop _outerContour;
            private List<BoundaryContourPoint> _innerContour;
            private List<ContourRun> _innerContourRuns;

            public TraceContext(HashSet<int> traceSet, List<int> orderedBoundary, int rings) {
                TraceSet = traceSet ?? new HashSet<int>();
                OrderedBoundary = orderedBoundary ?? new List<int>();
                Rings = rings;
                BoundaryPositionByCell = new Dictionary<int, int>(OrderedBoundary.Count);
                for (int index = 0; index < OrderedBoundary.Count; index++) {
                    BoundaryPositionByCell[OrderedBoundary[index]] = index;
                }
            }

            public HashSet<int> TraceSet { get; }
            public List<int> OrderedBoundary { get; }
            public int Rings { get; }
            public Dictionary<int, int> BoundaryPositionByCell { get; }
            public CellCollection.ContourLoop OuterContour => _outerContour;
            public List<BoundaryContourPoint> InnerContour => _innerContour;
            public List<ContourRun> InnerContourRuns => _innerContourRuns;

            public void EnsureOuterContour(Dual dual) {
                if (_hasOuterContour) {
                    return;
                }

                CellCollection contourCollection = new(dual, TraceSet) { Boundary = OrderedBoundary };
                _outerContour = contourCollection.TraceContourCorridor().OuterLoop;
                _hasOuterContour = true;
            }

            public void EnsureInnerContour(Dual dual) {
                if (_innerContour != null) {
                    return;
                }

                _innerContour = BuildInnerBoundaryContour(OrderedBoundary, TraceSet, dual);
                _innerContourRuns = BuildContourRuns(_innerContour);
            }
        }
    }
}
