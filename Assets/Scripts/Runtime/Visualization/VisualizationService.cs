using System;
using Basanos.Runtime.Visualization.Projection;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Visualization {
    /// <summary>
    /// Main entry point for shared projection-aware visualization services.
    /// </summary>
    public static class VisualizationService {
        private static VisualizationSettings _settings;
        private static bool _subscribedToSettings;
        private static bool _contextDirty = true;
        private static VisualizationContext _cachedContext;
        private static IProjectionAdapter _cachedProjectionAdapter;

        public static event Action<VisualizationContext> OnVisualizationContextChanged;

        public static VisualizationSettings GetSettings() {
            if (_settings == null) {
                _settings = VisualizationSettings.GetInstance();
                SubscribeToSettings(_settings);
            } else if (!_subscribedToSettings) {
                SubscribeToSettings(_settings);
            }

            return _settings;
        }

        public static VisualizationContext GetCurrentContext() {
            if (_contextDirty || _settings == null) {
                _cachedContext = GetSettings().ResolveContext();
                _contextDirty = false;
            }

            return _cachedContext;
        }

        public static IProjectionAdapter GetProjectionAdapter() {
            VisualizationContext context = GetCurrentContext();
            if (_cachedProjectionAdapter == null ||
                _cachedProjectionAdapter.Context.ProjectionType != context.ProjectionType ||
                Math.Abs(_cachedProjectionAdapter.Context.CentralMeridianOffsetDegrees - context.CentralMeridianOffsetDegrees) > 1e-9d ||
                Math.Abs(_cachedProjectionAdapter.Context.EquatorOffsetDegrees - context.EquatorOffsetDegrees) > 1e-9d ||
                Math.Abs(_cachedProjectionAdapter.Context.SphereRadius - context.SphereRadius) > float.Epsilon) {
                _cachedProjectionAdapter = CreateProjectionAdapter(context);
            }

            return _cachedProjectionAdapter;
        }

        public static IProjectionAdapter CreateProjectionAdapter(VisualizationContext context) {
            return context.IsMollweide
                ? new MollweideProjectionAdapter(context)
                : new OrthographicProjectionAdapter(context);
        }

        public static Vector3 ProjectDirectionToWorld(Double3 direction, VisualizationLayer layer = VisualizationLayer.Surface) {
            return ProjectDirectionToWorld(GetCurrentContext(), direction, layer);
        }

        public static Vector3 ProjectDirectionToWorld(
            VisualizationContext context,
            Double3 direction,
            VisualizationLayer layer = VisualizationLayer.Surface) {
            return CreateProjectionAdapter(context).ProjectDirectionToWorld(direction, layer);
        }

        public static Vector2 ProjectDirectionToMap(Double3 direction) {
            return ProjectDirectionToMap(GetCurrentContext(), direction);
        }

        public static Vector2 ProjectDirectionToMap(VisualizationContext context, Double3 direction) {
            return CreateProjectionAdapter(context).ProjectDirectionToMap(direction);
        }

        public static bool TryUnprojectWorldPoint(Vector3 worldPoint, out Double3 direction) {
            return GetProjectionAdapter().TryUnprojectWorldPoint(worldPoint, out direction);
        }

        public static bool TryRaycastSurface(Ray ray, out VisualizationSurfaceHit hit) {
            return GetProjectionAdapter().TryRaycastSurface(ray, out hit);
        }

        public static ProjectedPolyline ProjectPolyline(
            System.Collections.Generic.IReadOnlyList<Double3> spherePoints,
            ProjectedShapeOptions options = default) {
            return ProjectPolyline(GetCurrentContext(), spherePoints, options);
        }

        public static ProjectedPolyline ProjectPolyline(
            VisualizationContext context,
            System.Collections.Generic.IReadOnlyList<Double3> spherePoints,
            ProjectedShapeOptions options = default) {
            return CreateProjectionAdapter(context).ProjectPolyline(spherePoints, options);
        }

        public static ProjectedPolygonSet ProjectPolygon(
            Double3 centre,
            System.Collections.Generic.IReadOnlyList<Double3> boundary,
            ProjectedShapeOptions options = default) {
            return ProjectPolygon(GetCurrentContext(), centre, boundary, options);
        }

        public static ProjectedPolygonSet ProjectPolygon(
            VisualizationContext context,
            Double3 centre,
            System.Collections.Generic.IReadOnlyList<Double3> boundary,
            ProjectedShapeOptions options = default) {
            return CreateProjectionAdapter(context).ProjectPolygon(centre, boundary, options);
        }

        public static float GetLayerSphereRadius(VisualizationLayer layer) {
            return GetLayerSphereRadius(GetCurrentContext(), layer);
        }

        public static float GetLayerSphereRadius(VisualizationContext context, VisualizationLayer layer) {
            return VisualizationLayering.GetSphereRadius(context, layer);
        }

        public static float GetLayerMapDepth(VisualizationLayer layer) {
            return GetLayerMapDepth(GetCurrentContext(), layer);
        }

        public static float GetLayerMapDepth(VisualizationContext context, VisualizationLayer layer) {
            return VisualizationLayering.GetMapDepth(context, layer);
        }

        private static void SubscribeToSettings(VisualizationSettings settings) {
            if (_subscribedToSettings || settings == null) {
                return;
            }

            settings.OnVisualizationChanged += HandleVisualizationChanged;
            _subscribedToSettings = true;
        }

        private static void HandleVisualizationChanged(VisualizationContext context) {
            _cachedContext = context;
            _contextDirty = false;
            _cachedProjectionAdapter = null;
            OnVisualizationContextChanged?.Invoke(context);
        }
    }
}
