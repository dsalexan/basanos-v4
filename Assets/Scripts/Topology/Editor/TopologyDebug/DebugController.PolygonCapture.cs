using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Topology.Editor.TopologyDebug {
    using Basanos.Runtime.Planet;
    using Basanos.Utilities.Mathematics.Projection;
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
                
                foreach (var polygon in _captureTargetPolygons) {
                    if (polygon == null || polygon.Count < 2) continue;
                    DrawCapturePolygonEdges(polygon, radius, 3f);
                }
            }
            
            // Draw captured point marker
            if (settings.DrawCapturedPoint && _lastCapturedPoint.HasValue) {
                DrawCapturedPointMarker(_lastCapturedPoint.Value, settings);
            }
        }

        static void DrawCapturePolygonEdges(List<Double3> polygon, float radius, float thickness) {
            for (int i = 0; i < polygon.Count; i++) {
                int next = (i + 1) % polygon.Count;
                Vector3 p0 = (Vector3)(polygon[i] * radius);
                Vector3 p1 = (Vector3)(polygon[next] * radius);
                Handles.DrawLine(p0, p1, thickness);
            }
        }

        static void DrawCapturedPointMarker(Double3 point, DebugSettings settings) {
            float radius = settings.Radius;
            Vector3 worldPos;
            Vector3 normal;
            
            if (settings.GridMode == PlanetMeshSettings.GridMode.Mollweide) {
                // Projection mode
                float offset = settings.UsePlanetSettings ? PlanetSettings.GetInstance().GetCentralMeridianOffset() : 0f;
                var projected = Mollweide.Project(point, new ProjectionOptions { CentralMeridianOffset = offset * Double3.Deg2Rad });
                worldPos = new Vector3(projected.x * radius, projected.y * radius, 0f);

                normal = Vector3.back;
            } else {
                // Spherical mode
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
