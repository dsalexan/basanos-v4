using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Projection;
using UnityEngine;

namespace Basanos.Runtime.Visualization.Projection {
    /// <summary>
    /// Orthographic 3D sphere projection adapter.
    /// </summary>
    public sealed class OrthographicProjectionAdapter : IProjectionAdapter {
        public OrthographicProjectionAdapter(VisualizationContext context) {
            Context = context;
        }

        public VisualizationContext Context { get; }

        public SphereProjectionType ProjectionType => SphereProjectionType.Orthographic3D;

        public Vector3 ProjectDirectionToWorld(Double3 direction, VisualizationLayer layer = VisualizationLayer.Surface) {
            return ToVector3(direction.normalized) * VisualizationLayering.GetSphereRadius(Context, layer);
        }

        public Vector2 ProjectDirectionToMap(Double3 direction) {
            Vector3 world = ProjectDirectionToWorld(direction, VisualizationLayer.Surface);
            return new Vector2(world.x, world.y);
        }

        public bool TryUnprojectWorldPoint(Vector3 worldPoint, out Double3 direction) {
            if (worldPoint.sqrMagnitude <= float.Epsilon) {
                direction = Double3.zero;
                return false;
            }

            direction = new Double3(worldPoint.x, worldPoint.y, worldPoint.z).normalized;
            return true;
        }

        public bool TryRaycastSurface(Ray ray, out VisualizationSurfaceHit hit) {
            if (!Double3.RaySphereIntersection(ray, Double3.zero, Context.SphereRadius, out Double3 hitPoint)) {
                hit = default;
                return false;
            }

            Double3 direction = hitPoint.normalized;
            Vector3 worldPoint = ToVector3(direction) * Context.SphereRadius;
            hit = new VisualizationSurfaceHit(
                direction,
                worldPoint,
                ProjectionType,
                false,
                Vector3.Distance(ray.origin, worldPoint),
                default,
                false);
            return true;
        }

        public ProjectedPolyline ProjectPolyline(IReadOnlyList<Double3> spherePoints, ProjectedShapeOptions options = default) {
            if (spherePoints == null || spherePoints.Count == 0) {
                return new ProjectedPolyline(Array.Empty<ProjectedPolyline.Piece>(), options.ClosedLoop, 0, ProjectionType);
            }

            List<Vector3> vertices = new(spherePoints.Count + (options.ClosedLoop && options.DuplicateLoopClosureVertex ? 1 : 0));
            for (int i = 0; i < spherePoints.Count; i++) {
                vertices.Add(ProjectDirectionToWorld(spherePoints[i], options.Layer));
            }

            if (options.ClosedLoop && options.DuplicateLoopClosureVertex && vertices.Count > 0) {
                vertices.Add(vertices[0]);
            }

            return new ProjectedPolyline(
                new[] { new ProjectedPolyline.Piece(vertices) },
                options.ClosedLoop,
                0,
                ProjectionType);
        }

        public ProjectedPolygonSet ProjectPolygon(Double3 centre, IReadOnlyList<Double3> boundary, ProjectedShapeOptions options = default) {
            if (boundary == null || boundary.Count == 0) {
                return new ProjectedPolygonSet(Array.Empty<ProjectedPolygonSet.Piece>(), 0, ProjectionType);
            }

            List<Vector3> vertices = new(boundary.Count + (options.DuplicateLoopClosureVertex ? 1 : 0));
            List<int> sourceIndices = new(boundary.Count + (options.DuplicateLoopClosureVertex ? 1 : 0));
            for (int i = 0; i < boundary.Count; i++) {
                vertices.Add(ProjectDirectionToWorld(boundary[i], options.Layer));
                sourceIndices.Add(i);
            }

            if (options.DuplicateLoopClosureVertex && vertices.Count > 0) {
                vertices.Add(vertices[0]);
                sourceIndices.Add(sourceIndices[0]);
            }

            return new ProjectedPolygonSet(new[] { new ProjectedPolygonSet.Piece(vertices, sourceIndices) }, 0, ProjectionType);
        }

        public Vector3 GetSurfaceNormalHint(Double3 direction) {
            return ToVector3(direction.normalized);
        }

        private static Vector3 ToVector3(Double3 direction) {
            return new Vector3((float)direction.x, (float)direction.y, (float)direction.z);
        }
    }
}
