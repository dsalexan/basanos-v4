using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Runtime.Visualization.Projection {
    /// <summary>
    /// Mollweide equal-area projection adapter.
    /// </summary>
    public sealed class MollweideProjectionAdapter : IProjectionAdapter {
        private readonly double _centralMeridianOffsetRadians;
        private readonly double _equatorOffsetRadians;

        public MollweideProjectionAdapter(VisualizationContext context) {
            Context = context;
            _centralMeridianOffsetRadians = context.CentralMeridianOffsetRadians;
            _equatorOffsetRadians = context.EquatorOffsetRadians;
        }

        public VisualizationContext Context { get; }

        public SphereProjectionType ProjectionType => SphereProjectionType.Mollweide;

        public Vector3 ProjectDirectionToWorld(Double3 direction, VisualizationLayer layer = VisualizationLayer.Surface) {
            Vector2 projected = ProjectDirectionToMap(direction);
            return VisualizationLayering.ProjectMapPoint(Context, projected, layer);
        }

        public Vector2 ProjectDirectionToMap(Double3 direction) {
            Double3 rotated = RotateIntoProjectionFrame(direction);
            return Mollweide.Project(rotated);
        }

        public bool TryUnprojectWorldPoint(Vector3 worldPoint, out Double3 direction) {
            Double3? unprojected = Mollweide.UnprojectScaled(worldPoint.x, worldPoint.y, Context.SphereRadius);
            if (!unprojected.HasValue) {
                direction = Double3.zero;
                return false;
            }

            direction = RotateOutOfProjectionFrame(unprojected.Value);
            return true;
        }

        public bool TryRaycastSurface(Ray ray, out VisualizationSurfaceHit hit) {
            Double3 planeCenter = new Double3(0d, 0d, VisualizationLayering.GetMapDepth(Context, VisualizationLayer.Surface));
            if (!Double3.RayPlaneIntersection(ray, planeCenter, Double3.back, out Double3 planeHitPoint)) {
                hit = default;
                return false;
            }

            double normalizedX = planeHitPoint.x / (2.8284271247461903d * Context.SphereRadius);
            double normalizedY = planeHitPoint.y / (1.4142135623730951d * Context.SphereRadius);
            if ((normalizedX * normalizedX) + (normalizedY * normalizedY) > 1d) {
                hit = default;
                return false;
            }

            if (!TryUnprojectWorldPoint(new Vector3((float)planeHitPoint.x, (float)planeHitPoint.y, 0f), out Double3 direction)) {
                hit = default;
                return false;
            }

            Vector3 worldPoint = new((float)planeHitPoint.x, (float)planeHitPoint.y, (float)planeHitPoint.z);
            hit = new VisualizationSurfaceHit(
                direction,
                worldPoint,
                ProjectionType,
                true,
                Vector3.Distance(ray.origin, worldPoint),
                new Vector2(worldPoint.x, worldPoint.y),
                true);
            return true;
        }

        public ProjectedPolyline ProjectPolyline(IReadOnlyList<Double3> spherePoints, ProjectedShapeOptions options = default) {
            if (spherePoints == null || spherePoints.Count == 0) {
                return new ProjectedPolyline(Array.Empty<ProjectedPolyline.Piece>(), options.ClosedLoop, 0, ProjectionType);
            }

            List<Double3> rotatedPoints = new(spherePoints.Count);
            for (int i = 0; i < spherePoints.Count; i++) {
                rotatedPoints.Add(RotateIntoProjectionFrame(spherePoints[i]));
            }

            List<ProjectedPolyline.Piece> pieces = new();
            List<Double3> currentPiece = new() { rotatedPoints[0] };
            int seamInsertions = 0;
            int segmentCount = options.ClosedLoop ? rotatedPoints.Count : rotatedPoints.Count - 1;

            for (int i = 0; i < segmentCount; i++) {
                int nextIndex = (i + 1) % rotatedPoints.Count;
                Double3 current = rotatedPoints[i];
                Double3 next = rotatedPoints[nextIndex];

                List<double> cutParameters = GetProjectionCutParameters(current, next);
                for (int cutIndex = 0; cutIndex < cutParameters.Count; cutIndex++) {
                    Double3 cutPoint = Double3.Slerp(current, next, cutParameters[cutIndex]).normalized;
                    currentPiece.Add(cutPoint);
                    AddProjectedPiece(pieces, currentPiece, options.Layer);
                    currentPiece = new List<Double3> { cutPoint };
                    seamInsertions++;
                }

                bool nextPointIsCut = IsProjectionCutPoint(next);
                bool closesLoopAtStart = nextIndex == 0 && options.ClosedLoop;
                if (nextPointIsCut) {
                    if (!closesLoopAtStart) {
                        currentPiece.Add(next.normalized);
                        AddProjectedPiece(pieces, currentPiece, options.Layer);
                        currentPiece = new List<Double3> { next.normalized };
                    }

                    continue;
                }

                if (!closesLoopAtStart) {
                    currentPiece.Add(next);
                }
            }

            if (options.ClosedLoop && options.DuplicateLoopClosureVertex && currentPiece.Count > 0) {
                currentPiece.Add(currentPiece[0]);
            }

            AddProjectedPiece(pieces, currentPiece, options.Layer);

            return new ProjectedPolyline(pieces, options.ClosedLoop, seamInsertions, ProjectionType);
        }

        public ProjectedPolygonSet ProjectPolygon(Double3 centre, IReadOnlyList<Double3> boundary, ProjectedShapeOptions options = default) {
            if (boundary == null || boundary.Count == 0) {
                return new ProjectedPolygonSet(Array.Empty<ProjectedPolygonSet.Piece>(), 0, ProjectionType);
            }

            List<Double3> points = new(boundary.Count);
            for (int i = 0; i < boundary.Count; i++) {
                points.Add(RotateIntoProjectionFrame(boundary[i]));
            }

            List<ProjectedPolygonPieceData> projectedPolygons = ProjectPolygonWithSourceIndices(points);
            List<ProjectedPolygonSet.Piece> pieces = new(projectedPolygons.Count);
            int projectedVertexCount = 0;

            for (int i = 0; i < projectedPolygons.Count; i++) {
                List<Vector2> polygon = projectedPolygons[i].Polygon;
                List<Vector3> vertices = new(polygon.Count + (options.DuplicateLoopClosureVertex ? 1 : 0));
                List<int> sourceIndices = new(projectedPolygons[i].SourceIndices.Count + (options.DuplicateLoopClosureVertex ? 1 : 0));
                for (int j = 0; j < polygon.Count; j++) {
                    vertices.Add(VisualizationLayering.ProjectMapPoint(Context, polygon[j], options.Layer));
                    sourceIndices.Add(projectedPolygons[i].SourceIndices[j]);
                }

                if (options.DuplicateLoopClosureVertex && vertices.Count > 0) {
                    vertices.Add(vertices[0]);
                    sourceIndices.Add(sourceIndices[0]);
                }

                projectedVertexCount += polygon.Count;
                pieces.Add(new ProjectedPolygonSet.Piece(vertices, sourceIndices));
            }

            int seamInsertions = Math.Max(0, projectedVertexCount - boundary.Count);
            return new ProjectedPolygonSet(pieces, seamInsertions, ProjectionType);
        }

        public Vector3 GetSurfaceNormalHint(Double3 direction) {
            return Vector3.back;
        }

        private Double3 RotateIntoProjectionFrame(Double3 direction) {
            Double3 normalized = direction.normalized;
            if (Math.Abs(_centralMeridianOffsetRadians) >= 1e-12d) {
                normalized = Mollweide.RotateAroundYRadians(normalized, -_centralMeridianOffsetRadians);
            }

            return Math.Abs(_equatorOffsetRadians) < 1e-12d
                ? normalized
                : Mollweide.RotateAroundXRadians(normalized, -_equatorOffsetRadians);
        }

        private Double3 RotateOutOfProjectionFrame(Double3 direction) {
            Double3 normalized = direction.normalized;
            if (Math.Abs(_equatorOffsetRadians) >= 1e-12d) {
                normalized = Mollweide.RotateAroundXRadians(normalized, _equatorOffsetRadians);
            }

            return Math.Abs(_centralMeridianOffsetRadians) < 1e-12d
                ? normalized
                : Mollweide.RotateAroundYRadians(normalized, _centralMeridianOffsetRadians);
        }

        private void AddProjectedPiece(List<ProjectedPolyline.Piece> pieces, List<Double3> rotatedPiece, VisualizationLayer layer) {
            if (rotatedPiece == null || rotatedPiece.Count < 2) {
                return;
            }

            List<Vector3> worldVertices = new(rotatedPiece.Count);
            for (int i = 0; i < rotatedPiece.Count; i++) {
                Double3 previous = rotatedPiece[Math.Max(0, i - 1)];
                Double3 next = rotatedPiece[Math.Min(rotatedPiece.Count - 1, i + 1)];
                Vector2 projected = ProjectRotatedPoint(rotatedPiece[i], previous, next);
                worldVertices.Add(VisualizationLayering.ProjectMapPoint(Context, projected, layer));
            }

            pieces.Add(new ProjectedPolyline.Piece(worldVertices));
        }

        private readonly struct ProjectedPolygonPieceData {
            public ProjectedPolygonPieceData(List<Vector2> polygon, List<int> sourceIndices) {
                Polygon = polygon ?? new List<Vector2>();
                SourceIndices = sourceIndices ?? new List<int>();
            }

            public List<Vector2> Polygon { get; }
            public List<int> SourceIndices { get; }
        }

        private static List<ProjectedPolygonPieceData> ProjectPolygonWithSourceIndices(List<Double3> boundary) {
            List<ProjectedPolygonPieceData> pieces = new();
            if (boundary == null || boundary.Count == 0) {
                return pieces;
            }

            if (!HasProjectionCut(boundary)) {
                pieces.Add(new ProjectedPolygonPieceData(
                    Mollweide.ProjectSimplePolygon(boundary, 0d),
                    Enumerable.Range(0, boundary.Count).ToList()));
                return pieces;
            }

            Sphere.SplitShape(boundary, out List<Double3> seams, out List<List<Sphere.Segment>> shapes);
            for (int shapeIndex = 0; shapeIndex < shapes.Count; shapeIndex++) {
                List<Sphere.Segment> shape = shapes[shapeIndex];
                List<Double3> cartesian = shape
                    .Select(point => point.IsSeam ? seams[point.Index] : boundary[point.Index])
                    .ToList();

                List<Vector2> polygon = new(cartesian.Count);
                List<int> sourceIndices = new(shape.Count);
                for (int pointIndex = 0; pointIndex < cartesian.Count; pointIndex++) {
                    Double3 previous = cartesian[(pointIndex - 1 + cartesian.Count) % cartesian.Count];
                    Double3 next = cartesian[(pointIndex + 1) % cartesian.Count];
                    polygon.Add(ProjectRotatedPoint(cartesian[pointIndex], previous, next));
                    sourceIndices.Add(shape[pointIndex].IsSeam ? -1 : shape[pointIndex].Index);
                }

                pieces.Add(new ProjectedPolygonPieceData(polygon, sourceIndices));
            }

            return pieces;
        }

        private static bool HasProjectionCut(IReadOnlyList<Double3> boundary) {
            if (boundary == null || boundary.Count == 0) {
                return false;
            }

            for (int i = 0; i < boundary.Count; i++) {
                Double3 current = boundary[i];
                Double3 next = boundary[(i + 1) % boundary.Count];
                if (IsProjectionCutPoint(current) ||
                    Sphere.CrossesPole(current, next) ||
                    Sphere.SegmentCrossesAntimeridian(current, next)) {
                    return true;
                }
            }

            return false;
        }

        private static bool IsProjectionCutPoint(Double3 point) {
            return Sphere.IsOnAntimeridian(point) || Sphere.IsOnPole(point);
        }

        private static List<double> GetProjectionCutParameters(Double3 start, Double3 end) {
            List<double> parameters = new();
            TryAddProjectionCutParameter(parameters, start, end, tryPole: true);
            TryAddProjectionCutParameter(parameters, start, end, tryPole: false);
            parameters.Sort();
            return parameters;
        }

        private static void TryAddProjectionCutParameter(
            List<double> parameters,
            Double3 start,
            Double3 end,
            bool tryPole) {
            bool crosses = tryPole
                ? Sphere.CrossesPole(start, end)
                : Sphere.SegmentCrossesAntimeridian(start, end);
            if (!crosses) {
                return;
            }

            bool found = tryPole
                ? Sphere.TryMinorArcPoleIntersection(start, end, out Double3 cutPoint)
                : Sphere.TryMinorArcAntiMeridianIntersection(start, end, out cutPoint);
            if (!found) {
                return;
            }

            double totalAngle = Sphere.AngleBetween(start, end);
            if (totalAngle <= 1e-12d) {
                return;
            }

            double cutAngle = Sphere.AngleBetween(start, cutPoint);
            double t = cutAngle / totalAngle;
            if (t <= 1e-6d || t >= 1d - 1e-6d) {
                return;
            }

            for (int i = 0; i < parameters.Count; i++) {
                if (Math.Abs(parameters[i] - t) <= 1e-5d) {
                    return;
                }
            }

            parameters.Add(t);
        }

        private static Vector2 ProjectRotatedPoint(Double3 point, Double3 previous, Double3 next) {
            Double3 normalized = point.normalized;
            double latitude = Math.Asin(Math.Clamp(normalized.y, -1d, 1d));
            if (Sphere.IsOnPole(normalized)) {
                return Mollweide.Project(latitude, 0d);
            }

            double longitude = LongitudeRadians(normalized);
            if (Sphere.IsOnAntimeridian(normalized) || IsNearAntimeridian(longitude)) {
                longitude = ResolveLocalAntimeridianLongitude(previous, next);
            }

            return Mollweide.Project(latitude, longitude);
        }

        private static double ResolveLocalAntimeridianLongitude(Double3 previous, Double3 next) {
            int sign = TryResolveLongitudeSign(previous, out int previousSign)
                ? previousSign
                : TryResolveLongitudeSign(next, out int nextSign)
                    ? nextSign
                    : 1;

            return sign * (Math.PI - 1e-9d);
        }

        private static bool TryResolveLongitudeSign(Double3 point, out int sign) {
            Double3 normalized = point.normalized;
            if (Sphere.IsOnPole(normalized)) {
                sign = 0;
                return false;
            }

            double longitude = LongitudeRadians(normalized);
            if (IsNearAntimeridian(longitude)) {
                sign = normalized.x >= 0d ? 1 : -1;
                return Math.Abs(normalized.x) > 1e-9d;
            }

            sign = longitude >= 0d ? 1 : -1;
            return true;
        }

        private static double LongitudeRadians(Double3 point) {
            double longitude = Math.Atan2(point.z, point.x) + Math.PI * 0.5d;
            return NormalizeLongitudeRadians(longitude);
        }

        private static double NormalizeLongitudeRadians(double longitude) {
            double twoPi = Math.PI * 2d;
            longitude = longitude - Math.Floor((longitude + Math.PI) / twoPi) * twoPi;
            if (longitude < -Math.PI) {
                longitude += twoPi;
            }

            if (longitude >= Math.PI) {
                longitude -= twoPi;
            }

            return longitude;
        }

        private static bool IsNearAntimeridian(double longitude) {
            return Math.Abs(Math.Abs(longitude) - Math.PI) < 1e-8d;
        }
    }
}
