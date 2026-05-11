using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Projection;
using UnityEngine;

namespace Basanos.Runtime.Visualization.Projection {
    /// <summary>
    /// Projection-specific implementation seam for the visualization subsystem.
    /// </summary>
    public interface IProjectionAdapter {
        VisualizationContext Context { get; }

        SphereProjectionType ProjectionType { get; }

        Vector3 ProjectDirectionToWorld(Double3 direction, VisualizationLayer layer = VisualizationLayer.Surface);

        Vector2 ProjectDirectionToMap(Double3 direction);

        bool TryUnprojectWorldPoint(Vector3 worldPoint, out Double3 direction);

        bool TryRaycastSurface(Ray ray, out VisualizationSurfaceHit hit);

        ProjectedPolyline ProjectPolyline(IReadOnlyList<Double3> spherePoints, ProjectedShapeOptions options = default);

        ProjectedPolygonSet ProjectPolygon(Double3 centre, IReadOnlyList<Double3> boundary, ProjectedShapeOptions options = default);

        Vector3 GetSurfaceNormalHint(Double3 direction);
    }
}
