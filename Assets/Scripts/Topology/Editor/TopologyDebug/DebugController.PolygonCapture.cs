using System.Collections.Generic;
using Basanos.Runtime.Visualization;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Topology.Editor.TopologyDebug {
    /// <summary>
    /// DebugController partial: Polygon point capture mode drawing.
    /// </summary>
    public static partial class DebugController {

        static void DrawPolygonCaptureOverlay(DebugSettings settings) {
            float radius = settings.Radius;
            
            // Draw target polygons
            if (settings.DrawCapturePolygons && _captureTargetPolygons != null) {
                // Cyan color for target polygons
                Handles.color = new Color(0f, 1f, 1f, 0.8f);
                Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
                VisualizationContext visualizationContext = ResolveVisualizationContext(settings);
                
                foreach (var polygon in _captureTargetPolygons) {
                    if (polygon == null || polygon.Count < 2) continue;
                    DrawCapturePolygonEdges(polygon, radius, 3f, visualizationContext);
                }
            }
            
            // Draw captured point marker
            if (settings.DrawCapturedPoint && _lastCapturedPoint.HasValue) {
                DrawCapturedPointMarker(_lastCapturedPoint.Value, settings);
            }
        }

        static void DrawCapturePolygonEdges(List<Double3> polygon, float radius, float thickness, VisualizationContext visualizationContext) {
            for (int i = 0; i < polygon.Count; i++) {
                int next = (i + 1) % polygon.Count;
                Vector3 p0 = visualizationContext.IsMollweide
                    ? VisualizationService.ProjectDirectionToWorld(visualizationContext, polygon[i], VisualizationLayer.Overlay)
                    : (Vector3)(polygon[i] * radius);
                Vector3 p1 = visualizationContext.IsMollweide
                    ? VisualizationService.ProjectDirectionToWorld(visualizationContext, polygon[next], VisualizationLayer.Overlay)
                    : (Vector3)(polygon[next] * radius);
                Handles.DrawLine(p0, p1, thickness);
            }
        }

        static void DrawCapturedPointMarker(Double3 point, DebugSettings settings) {
            float radius = settings.Radius;
            Vector3 worldPos;
            Vector3 normal;
            VisualizationContext visualizationContext = ResolveVisualizationContext(settings);
            
            if (visualizationContext.IsMollweide) {
                worldPos = VisualizationService.ProjectDirectionToWorld(visualizationContext, point, VisualizationLayer.Overlay);
                normal = Vector3.back;
            } else {
                worldPos = (Vector3)(point * (radius + Rendering.Layering.DebugOverlay));
                normal = point.ToVector3().normalized;
            }

            float markerSize = radius * 0.0075f;

            // Draw disc at point
            Handles.color = new Color(1f, 0.4f, 0f, 0.8f); // Orange
            Handles.DrawSolidDisc(worldPos, normal, markerSize);
        }
    }
}
