using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;
using UnityEngine.Serialization;

namespace Basanos.Runtime.Features.Data {

    public enum AnchorContourMode {
        Centre,
        Inner,
        Outer
    }

    public enum EdgePolylinePointKind {
        Free,
        Anchored,
        Control
    }

    [Serializable]
    public class EdgePolylinePoint {
        public Double3 CellCentre = Double3.forward;
        [FormerlySerializedAs("IsAnchored")]
        [SerializeField, HideInInspector] private bool _legacyIsAnchored;
        public EdgePolylinePointKind Kind;
        public int AnchorCellIndex = -1;
        public bool UseLocalMargin;
        public double LocalMarginKm;

        public bool IsAnchored => Kind == EdgePolylinePointKind.Anchored;
        public bool IsControl => Kind == EdgePolylinePointKind.Control;
        public bool IsFree => Kind == EdgePolylinePointKind.Free;

        public EdgePolylinePoint() { }

        public EdgePolylinePoint(Double3 cellCentre, EdgePolylinePointKind kind, int anchorCellIndex = -1) {
            CellCentre = cellCentre.normalized;
            Kind = kind;
            AnchorCellIndex = kind == EdgePolylinePointKind.Anchored ? anchorCellIndex : -1;
            SyncLegacyState();
        }

        public EdgePolylinePoint(Double3 cellCentre, bool isAnchored = false, int anchorCellIndex = -1) {
            CellCentre = cellCentre.normalized;
            Kind = isAnchored ? EdgePolylinePointKind.Anchored : EdgePolylinePointKind.Free;
            AnchorCellIndex = isAnchored ? anchorCellIndex : -1;
            SyncLegacyState();
        }

        public void Normalize() {
            CellCentre = CellCentre.normalized;
            LocalMarginKm = Math.Max(0d, LocalMarginKm);

            if (!Enum.IsDefined(typeof(EdgePolylinePointKind), Kind)) {
                Kind = _legacyIsAnchored ? EdgePolylinePointKind.Anchored : EdgePolylinePointKind.Free;
            } else if (_legacyIsAnchored && Kind == EdgePolylinePointKind.Free && AnchorCellIndex >= 0) {
                Kind = EdgePolylinePointKind.Anchored;
            }

            if (!IsAnchored) {
                AnchorCellIndex = -1;
                UseLocalMargin = false;
                LocalMarginKm = 0d;
            }

            SyncLegacyState();
        }

        public void SetFree(Double3 snappedCellCentre) {
            CellCentre = snappedCellCentre.normalized;
            Kind = EdgePolylinePointKind.Free;
            AnchorCellIndex = -1;
            UseLocalMargin = false;
            LocalMarginKm = 0d;
            SyncLegacyState();
        }

        public void SetAnchored(Double3 snappedCellCentre, int anchorCellIndex) {
            CellCentre = snappedCellCentre.normalized;
            Kind = EdgePolylinePointKind.Anchored;
            AnchorCellIndex = anchorCellIndex;
            SyncLegacyState();
        }

        public void SetControl(Double3 snappedCellCentre) {
            CellCentre = snappedCellCentre.normalized;
            Kind = EdgePolylinePointKind.Control;
            AnchorCellIndex = -1;
            UseLocalMargin = false;
            LocalMarginKm = 0d;
            SyncLegacyState();
        }

        private void SyncLegacyState() {
            _legacyIsAnchored = Kind == EdgePolylinePointKind.Anchored;
        }
    }

    [Serializable]
    public abstract class EdgeFeatureData {
        /// <summary>
        /// Canonical authored polyline data. Every point stores a snapped cell centre
        /// and may additionally carry anchored-boundary metadata.
        /// </summary>
        public List<EdgePolylinePoint> PolylinePoints = new();

        /// <summary>Legacy authored points kept for migration only.</summary>
        [HideInInspector] public List<Double3> Points = new();

        /// <summary>If true, last point connects to first forming a closed loop.</summary>
        public bool Closed;

        /// <summary>Whether this edge feature's scene visualization is visible.</summary>
        public bool IsPreviewVisible = true;

        /// <summary>
        /// Shared anchor owner for any anchored points in the polyline.
        /// Empty means all authored points behave as free snapped cell centres.
        /// </summary>
        public string AnchorFeatureID;

        /// <summary>
        /// Global outward offset distance in km used by anchored points unless they
        /// opt into a local margin override.
        /// </summary>
        public double AnchorMarginKm;

        /// <summary>Legacy anchored boundary cells kept for migration only.</summary>
        [HideInInspector] public List<int> AnchorCellIndices = new();

        /// <summary>Legacy local-margin flags kept for migration only.</summary>
        [HideInInspector] public List<bool> AnchorPointUsesLocalMargin = new();

        /// <summary>Legacy local-margin values kept for migration only.</summary>
        [HideInInspector] public List<double> AnchorPointMarginKm = new();

        /// <summary>The mesh resolution at which legacy anchor indices were stored.</summary>
        [HideInInspector] public int AnchorResolution;

        /// <summary>Legacy shared contour mode kept for migration only.</summary>
        [HideInInspector] public AnchorContourMode AnchorContour = AnchorContourMode.Centre;

        public bool HasAnchoredPoints {
            get {
                IReadOnlyList<EdgePolylinePoint> points = GetPolylinePoints();
                for (int index = 0; index < points.Count; index++) {
                    if (points[index].IsAnchored) {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool HasControlPoints {
            get {
                IReadOnlyList<EdgePolylinePoint> points = GetPolylinePoints();
                for (int index = 0; index < points.Count; index++) {
                    if (points[index].IsControl) {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool IsAnchorMode => !string.IsNullOrEmpty(AnchorFeatureID) && HasAnchoredPoints;

        public int SegmentCount {
            get {
                int pointCount = GetPolylinePoints().Count;
                return Closed
                    ? pointCount
                    : Math.Max(0, pointCount - 1);
            }
        }

        public IReadOnlyList<EdgePolylinePoint> GetPolylinePoints() {
            EnsurePolylinePointData();
            return PolylinePoints;
        }

        public List<Double3> GetCorePointCentres() {
            EnsurePolylinePointData();
            List<Double3> points = new(PolylinePoints.Count);
            for (int index = 0; index < PolylinePoints.Count; index++) {
                points.Add(PolylinePoints[index].CellCentre.normalized);
            }

            return points;
        }

        public int GetAnchoredPointCount() {
            IReadOnlyList<EdgePolylinePoint> points = GetPolylinePoints();
            int anchoredCount = 0;
            for (int index = 0; index < points.Count; index++) {
                if (points[index].IsAnchored) {
                    anchoredCount++;
                }
            }

            return anchoredCount;
        }

        public int GetControlPointCount() {
            IReadOnlyList<EdgePolylinePoint> points = GetPolylinePoints();
            int controlCount = 0;
            for (int index = 0; index < points.Count; index++) {
                if (points[index].IsControl) {
                    controlCount++;
                }
            }

            return controlCount;
        }

        public List<int> GetInvalidControlPointIndices() {
            IReadOnlyList<EdgePolylinePoint> points = GetPolylinePoints();
            List<int> invalidIndices = new();
            if (points.Count == 0) {
                return invalidIndices;
            }

            if (Closed) {
                bool hasNonControlPoint = false;
                for (int index = 0; index < points.Count; index++) {
                    if (!points[index].IsControl) {
                        hasNonControlPoint = true;
                        break;
                    }
                }

                if (!hasNonControlPoint) {
                    for (int index = 0; index < points.Count; index++) {
                        invalidIndices.Add(index);
                    }
                }

                return invalidIndices;
            }

            for (int index = 0; index < points.Count && points[index].IsControl; index++) {
                invalidIndices.Add(index);
            }

            for (int index = points.Count - 1; index >= 0 && points[index].IsControl; index--) {
                if (!invalidIndices.Contains(index)) {
                    invalidIndices.Add(index);
                }
            }

            invalidIndices.Sort();
            return invalidIndices;
        }

        public bool IsControlPointPlacementValid(int pointIndex) {
            if (pointIndex < 0) {
                return false;
            }

            List<int> invalidIndices = GetInvalidControlPointIndices();
            return !invalidIndices.Contains(pointIndex);
        }

        public virtual AnchorContourMode GetContourMode() {
            return AnchorContourMode.Centre;
        }

        public virtual List<Double3> GetEffectiveCorePolylinePoints(
            int resolution,
            out bool usedResolvedGeometry) {
            usedResolvedGeometry = false;
            if (resolution > 0 && AnchorPolylineResolver.TryResolve(this, resolution, out AnchorPolylineResolution resolvedPolyline)) {
                usedResolvedGeometry = resolvedPolyline.UsedAnchorGeometry || HasControlPoints;
                return new List<Double3>(resolvedPolyline.MainPoints);
            }

            return GetCorePointCentres();
        }

        public void EnsurePolylinePointData() {
            PolylinePoints ??= new List<EdgePolylinePoint>();

            if (PolylinePoints.Count == 0) {
                if (!string.IsNullOrEmpty(AnchorFeatureID) &&
                    AnchorCellIndices != null &&
                    AnchorCellIndices.Count > 0) {
                    MigrateLegacyAnchoredPoints();
                } else if (Points != null && Points.Count > 0) {
                    MigrateLegacyFreePoints();
                }
            }

            NormalizePolylinePoints();
            SyncLegacyPointSnapshot();
        }

        public double GetEffectiveAnchorPointMarginKm(int pointIndex) {
            IReadOnlyList<EdgePolylinePoint> points = GetPolylinePoints();
            if (pointIndex < 0 || pointIndex >= points.Count) {
                return Math.Max(0d, AnchorMarginKm);
            }

            EdgePolylinePoint point = points[pointIndex];
            if (!point.IsAnchored) {
                return 0d;
            }

            return point.UseLocalMargin
                ? Math.Max(0d, point.LocalMarginKm)
                : Math.Max(0d, AnchorMarginKm);
        }

        public bool HasAnchorPointMarginOverrides() {
            IReadOnlyList<EdgePolylinePoint> points = GetPolylinePoints();
            for (int index = 0; index < points.Count; index++) {
                if (points[index].IsAnchored && points[index].UseLocalMargin) {
                    return true;
                }
            }

            return false;
        }

        public void ResnapFreePoint(int pointIndex, Double3 snappedCellCentre) {
            EnsurePolylinePointData();
            if (pointIndex < 0 || pointIndex >= PolylinePoints.Count) {
                return;
            }

            EdgePolylinePoint point = PolylinePoints[pointIndex];
            point.SetFree(snappedCellCentre);
            SyncLegacyPointSnapshot();
        }

        public void ResnapAnchoredPoint(int pointIndex, int anchorCellIndex, Double3 snappedCellCentre) {
            EnsurePolylinePointData();
            if (pointIndex < 0 || pointIndex >= PolylinePoints.Count) {
                return;
            }

            EdgePolylinePoint point = PolylinePoints[pointIndex];
            point.SetAnchored(snappedCellCentre, anchorCellIndex);
            SyncLegacyPointSnapshot();
        }

        public void ResnapControlPoint(int pointIndex, Double3 snappedCellCentre) {
            EnsurePolylinePointData();
            if (pointIndex < 0 || pointIndex >= PolylinePoints.Count) {
                return;
            }

            EdgePolylinePoint point = PolylinePoints[pointIndex];
            point.SetControl(snappedCellCentre);
            SyncLegacyPointSnapshot();
        }

        public void SetPointLocalMarginOverride(int pointIndex, bool useLocalMargin, double localMarginKm) {
            EnsurePolylinePointData();
            if (pointIndex < 0 || pointIndex >= PolylinePoints.Count) {
                return;
            }

            EdgePolylinePoint point = PolylinePoints[pointIndex];
            point.UseLocalMargin = point.IsAnchored && useLocalMargin;
            point.LocalMarginKm = Math.Max(0d, localMarginKm);
            SyncLegacyPointSnapshot();
        }

        private void MigrateLegacyFreePoints() {
            PolylinePoints.Clear();
            if (Points == null) {
                return;
            }

            for (int index = 0; index < Points.Count; index++) {
                PolylinePoints.Add(new EdgePolylinePoint(Points[index].normalized, EdgePolylinePointKind.Free));
            }
        }

        private void MigrateLegacyAnchoredPoints() {
            PolylinePoints.Clear();

            if (this is SubductionZoneData subductionData) {
                subductionData.ContourMode = AnchorContour;
            }

            EnsureAnchorPointMarginData();
            Dual anchorDual = AnchorResolution > 0 ? Builder.GetOrBuild(AnchorResolution) : null;
            for (int index = 0; index < AnchorCellIndices.Count; index++) {
                int anchorCellIndex = AnchorCellIndices[index];
                Double3 cellCentre = ResolveLegacyAnchorCellCentre(anchorDual, anchorCellIndex, index);
                PolylinePoints.Add(new EdgePolylinePoint(cellCentre, EdgePolylinePointKind.Anchored, anchorCellIndex) {
                    UseLocalMargin = index < AnchorPointUsesLocalMargin.Count && AnchorPointUsesLocalMargin[index],
                    LocalMarginKm = index < AnchorPointMarginKm.Count
                        ? Math.Max(0d, AnchorPointMarginKm[index])
                        : 0d
                });
            }
        }

        private Double3 ResolveLegacyAnchorCellCentre(Dual legacyDual, int anchorCellIndex, int fallbackPointIndex) {
            if (legacyDual != null &&
                anchorCellIndex >= 0 &&
                anchorCellIndex < legacyDual.Cells.Length) {
                return legacyDual.Cells[anchorCellIndex].Centre;
            }

            if (Points != null &&
                fallbackPointIndex >= 0 &&
                fallbackPointIndex < Points.Count) {
                return Points[fallbackPointIndex].normalized;
            }

            return Double3.forward;
        }

        private void NormalizePolylinePoints() {
            for (int index = 0; index < PolylinePoints.Count; index++) {
                EdgePolylinePoint point = PolylinePoints[index] ?? new EdgePolylinePoint();
                point.Normalize();
                PolylinePoints[index] = point;
            }
        }

        private void SyncLegacyPointSnapshot() {
            Points = new List<Double3>(PolylinePoints.Count);
            for (int index = 0; index < PolylinePoints.Count; index++) {
                Points.Add(PolylinePoints[index].CellCentre.normalized);
            }
        }

        public void EnsureAnchorPointMarginData() {
            AnchorCellIndices ??= new List<int>();
            AnchorPointUsesLocalMargin ??= new List<bool>();
            AnchorPointMarginKm ??= new List<double>();

            while (AnchorPointUsesLocalMargin.Count < AnchorCellIndices.Count) {
                AnchorPointUsesLocalMargin.Add(false);
            }

            while (AnchorPointMarginKm.Count < AnchorCellIndices.Count) {
                AnchorPointMarginKm.Add(0d);
            }

            if (AnchorPointUsesLocalMargin.Count > AnchorCellIndices.Count) {
                AnchorPointUsesLocalMargin.RemoveRange(
                    AnchorCellIndices.Count,
                    AnchorPointUsesLocalMargin.Count - AnchorCellIndices.Count);
            }

            if (AnchorPointMarginKm.Count > AnchorCellIndices.Count) {
                AnchorPointMarginKm.RemoveRange(
                    AnchorCellIndices.Count,
                    AnchorPointMarginKm.Count - AnchorCellIndices.Count);
            }
        }
    }

    [Serializable]
    public class RiftZoneData : EdgeFeatureData { }

    [Serializable]
    public class TransformFaultData : EdgeFeatureData { }

    [Serializable]
    public class SubductionZoneData : EdgeFeatureData {
        public AnchorContourMode ContourMode = AnchorContourMode.Centre;
        public bool UseStartAppendage;
        public Double3 StartAppendagePoint = Double3.forward;
        public bool UseEndAppendage;
        public Double3 EndAppendagePoint = Double3.forward;
        public bool IsLeftSideSubducting = true;
        public double ConvergenceRate = 5.0;
        public double RollbackRate;
        public double TrenchParallelRate;
        public double OverridingCompressionCoupling = 0.3;
        public double InfluenceWidth = 0.15;
        public double MaxInfluence = 0.5;

        public override AnchorContourMode GetContourMode() {
            return ContourMode;
        }

        public List<Double3> GetEffectivePoints(IReadOnlyList<Double3> corePoints = null) {
            if (corePoints == null) {
                int resolution = PlanetSettings.GetInstance()?.GetResolution() ?? 0;
                corePoints = resolution > 0
                    ? GetEffectiveCorePolylinePoints(resolution, out _)
                    : GetCorePointCentres();
            }

            List<Double3> result = new((corePoints?.Count ?? 0) + 2);
            if (UseStartAppendage) {
                result.Add(StartAppendagePoint.normalized);
            }

            if (corePoints != null) {
                result.AddRange(corePoints.Select(point => point.normalized));
            }

            if (UseEndAppendage) {
                result.Add(EndAppendagePoint.normalized);
            }

            return result;
        }

        public Double3 GetClosestPointOnTrench(Double3 position) {
            List<Double3> points = GetEffectivePoints();
            if (points.Count == 0) return Double3.forward;
            if (points.Count == 1) return points[0];
            Double3 pos = position.normalized;
            Double3 closest = points[0];
            double closestDistSq = double.MaxValue;
            int segCount = Closed ? points.Count : Math.Max(0, points.Count - 1);
            for (int i = 0; i < segCount; i++) {
                Double3 segStart = points[i];
                Double3 segEnd = points[(i + 1) % points.Count];
                Double3 c = GetClosestPointOnSegment(pos, segStart, segEnd);
                double distSq = (c - pos).sqrMagnitude;
                if (distSq < closestDistSq) {
                    closestDistSq = distSq;
                    closest = c;
                }
            }

            return closest;
        }

        static Double3 GetClosestPointOnSegment(Double3 pos, Double3 segStart, Double3 segEnd) {
            Double3 arcNormal = Double3.Cross(segStart, segEnd);
            if (arcNormal.sqrMagnitude < Double3.kEpsilon) return segStart;
            arcNormal = arcNormal.normalized;
            Double3 projected = pos - arcNormal * Double3.Dot(pos, arcNormal);
            if (projected.sqrMagnitude < Double3.kEpsilon) return segStart;
            projected = projected.normalized;
            Double3 startToEnd = Double3.Cross(arcNormal, segStart);
            double dotStart = Double3.Dot(projected, segStart);
            double dotTangent = Double3.Dot(projected, startToEnd);
            double angleToProjected = Math.Atan2(dotTangent, dotStart);
            double arcAngle = Math.Acos(Math.Clamp(Double3.Dot(segStart, segEnd), -1.0, 1.0));
            if (angleToProjected < 0) return segStart;
            if (angleToProjected > arcAngle) return segEnd;
            return projected;
        }

        public (Double3 point, Double3 tangent, Double3 normal) GetTrenchFrame(Double3 position) {
            List<Double3> points = GetEffectivePoints();
            if (points.Count < 2) return (Double3.forward, Double3.right, Double3.up);
            Double3 pos = position.normalized;
            Double3 closestPoint = Double3.forward;
            int closestSeg = 0;
            double closestDistSq = double.MaxValue;
            int segCount = Closed ? points.Count : Math.Max(0, points.Count - 1);
            for (int i = 0; i < segCount; i++) {
                Double3 segStart = points[i];
                Double3 segEnd = points[(i + 1) % points.Count];
                Double3 c = GetClosestPointOnSegment(pos, segStart, segEnd);
                double distSq = (c - pos).sqrMagnitude;
                if (distSq < closestDistSq) {
                    closestDistSq = distSq;
                    closestPoint = c;
                    closestSeg = i;
                }
            }

            Double3 segA = points[closestSeg];
            Double3 segB = points[(closestSeg + 1) % points.Count];
            Double3 toB = segB - closestPoint * Double3.Dot(segB, closestPoint);
            Double3 tangent = toB.sqrMagnitude > Double3.kEpsilon
                ? toB.normalized
                : Double3.Cross(closestPoint, Double3.up).normalized;
            Double3 normal = Double3.Cross(closestPoint, tangent).normalized;
            return (closestPoint, tangent, normal);
        }

        public bool IsSubductingSide(Double3 position) {
            var (point, _, normal) = GetTrenchFrame(position);
            Double3 pos = position.normalized;
            Double3 v = pos - point * Double3.Dot(pos, point);
            double sideSign = Double3.Dot(v, normal);
            bool isLeft = sideSign > 0;
            return IsLeftSideSubducting ? isLeft : !isLeft;
        }

        public double GetFalloffWeight(Double3 position) {
            Double3 closest = GetClosestPointOnTrench(position);
            double dot = Double3.Dot(position.normalized, closest);
            double dist = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
            if (dist > MaxInfluence) return 0.0;
            double sigma = InfluenceWidth + Double3.kEpsilon;
            return Math.Exp(-(dist * dist) / (sigma * sigma));
        }

        public Double3 GetVelocityAtPoint(Double3 position) {
            Double3 pos = position.normalized;
            double w = GetFalloffWeight(pos);
            if (w < Double3.kEpsilon) return Double3.zero;
            var (closestPoint, trenchTangent, _) = GetTrenchFrame(pos);
            bool isSubducting = IsSubductingSide(pos);
            Double3 toTrench = closestPoint - pos * Double3.Dot(closestPoint, pos);
            Double3 dirToTrench = toTrench.sqrMagnitude > Double3.kEpsilon
                ? toTrench.normalized : Double3.zero;
            double convMag = isSubducting
                ? ConvergenceRate
                : ConvergenceRate * Math.Clamp(OverridingCompressionCoupling, 0.0, 1.0);
            Double3 vConv = dirToTrench * convMag * w;
            Double3 vRollback = Double3.zero;
            if (!isSubducting && Math.Abs(RollbackRate) > Double3.kEpsilon) {
                vRollback = -dirToTrench * RollbackRate * w;
            }

            Double3 tangentAtPos = trenchTangent - pos * Double3.Dot(trenchTangent, pos);
            tangentAtPos = tangentAtPos.sqrMagnitude > Double3.kEpsilon
                ? tangentAtPos.normalized : Double3.zero;
            Double3 vShear = tangentAtPos * TrenchParallelRate * w;
            return vConv + vRollback + vShear;
        }
    }
}
