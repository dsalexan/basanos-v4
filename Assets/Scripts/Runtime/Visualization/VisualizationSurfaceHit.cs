using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Projection;
using UnityEngine;

namespace Basanos.Runtime.Visualization {
    /// <summary>
    /// Projection-aware surface hit result returned by visualization raycasts.
    /// </summary>
    public readonly struct VisualizationSurfaceHit {
        public VisualizationSurfaceHit(
            Double3 sphericalDirection,
            Vector3 worldPoint,
            SphereProjectionType projectionType,
            bool hitProjectedPlane,
            float rayDistance,
            Vector2 projectedPlanePosition,
            bool hasProjectedPlanePosition) {
            SphericalDirection = sphericalDirection.normalized;
            WorldPoint = worldPoint;
            ProjectionType = projectionType;
            HitProjectedPlane = hitProjectedPlane;
            RayDistance = rayDistance;
            ProjectedPlanePosition = projectedPlanePosition;
            HasProjectedPlanePosition = hasProjectedPlanePosition;
        }

        public Double3 SphericalDirection { get; }

        public Vector3 WorldPoint { get; }

        public SphereProjectionType ProjectionType { get; }

        public bool HitProjectedPlane { get; }

        public bool HitSphere => !HitProjectedPlane;

        public float RayDistance { get; }

        public Vector2 ProjectedPlanePosition { get; }

        public bool HasProjectedPlanePosition { get; }
    }
}
