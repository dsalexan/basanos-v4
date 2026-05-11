using UnityEngine;

namespace Basanos.Runtime.Visualization {
    /// <summary>
    /// Central owner of shared 2D and 3D visualization depth rules.
    /// </summary>
    public static class VisualizationLayering {
        public static int GetLayerOrder(VisualizationLayer layer) => layer switch {
            VisualizationLayer.Surface => 0,
            VisualizationLayer.Feature => 1,
            VisualizationLayer.Edge => 2,
            VisualizationLayer.Overlay => 3,
            VisualizationLayer.Analysis => 4,
            VisualizationLayer.InteractionPreview => 5,
            _ => 0
        };

        public static float GetSphereScaleMultiplier(VisualizationContext context, VisualizationLayer layer) {
            int order = GetLayerOrder(layer);
            return 1f + (context.SphereLayerScaleStep * order);
        }

        public static float GetSphereRadius(VisualizationContext context, VisualizationLayer layer) {
            return context.SphereRadius * GetSphereScaleMultiplier(context, layer);
        }

        public static float GetMapDepth(VisualizationContext context, VisualizationLayer layer) {
            return -context.MapLayerDepthStep * GetLayerOrder(layer);
        }

        public static Vector3 ProjectMapPoint(VisualizationContext context, Vector2 normalizedMapPoint, VisualizationLayer layer) {
            return new Vector3(
                normalizedMapPoint.x * context.SphereRadius,
                normalizedMapPoint.y * context.SphereRadius,
                GetMapDepth(context, layer));
        }
    }
}
