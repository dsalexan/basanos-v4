using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Topology.Editor.TopologyDebug {
    /// <summary>
    /// DebugController partial: Feature selection mode drawing.
    /// </summary>
    public static partial class DebugController {

        static void DrawAllFeatures(SceneView sceneView, DebugSettings settings) {
            if (_selectedFeature == null) return;
            
            float radius = settings.Radius;
            
            if (settings.DrawFeatureVertices) DrawFeatureVertices(radius);
            if (settings.DrawFeatureCells) DrawFeatureCells(settings);
            if (settings.DrawFeatureHighlight) DrawFeatureHighlight(radius);
        }

        static void DrawFeatureVertices(float radius) {
            var polygons = _selectedFeature.SphericalPolygons;
            if (polygons == null || polygons.Count == 0) return;

            int polyIndex = 0;
            foreach (var polygon in polygons) {
                if (polygon == null) continue;

                var color = HandlesHelper.COLORS[polyIndex % HandlesHelper.COLORS.Length];
                
                int vertexIndex = 0;
                foreach (var vertex in polygon) {
                    Vector3 pos = vertex.ToVector3() * radius;
                    
                    // Draw circle
                    Handles.color = color;
                    Handles.DrawSolidDisc(pos, pos.normalized, radius * 0.01f);
                    
                    // Draw label
                    HandlesHelper.DrawLabel(pos, $"#{vertexIndex}", new HandlesHelper.Style {
                        Color = color,
                        Size = 12
                    });
                    vertexIndex++;
                }
                polyIndex++;
            }
        }

        static void DrawFeatureCells(DebugSettings settings) {
            if (_selectedFeature == null || !_selectedFeature.HasGeometry) return;
            if (_selectedFeature.SphericalPolygons == null || _selectedFeature.SphericalPolygons.Count == 0) return;
            
            int resolution = settings.Resolution;
            float radius = settings.Radius;
            var dual = Builder.GetOrBuild(resolution);
            
            // Build cell collection from feature polygons (via cache)
            var cellCollection = FeatureDataCache.GetCellCollection(_selectedFeature, resolution);
            if (cellCollection == null || cellCollection.Set.Count == 0) return;
            
            // Draw solid disc at each cell's centre
            Handles.color = _selectedFeature.VisualColor;
            foreach (int cellIndex in cellCollection.Set) {
                var centre = dual.Cells[cellIndex].Centre;
                Vector3 pos = centre.ToVector3() * radius;
                Handles.DrawSolidDisc(pos, pos.normalized, radius * 0.005f);
            }
        }

        static void DrawFeatureHighlight(float radius) {
            var polygons = _selectedFeature.SphericalPolygons;
            if (polygons == null || polygons.Count == 0) return;
            
            // Gold highlight color
            Handles.color = new Color(1f, 0.8f, 0f, 1f);
            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
            
            foreach (var polygon in polygons) {
                if (polygon == null || polygon.Count < 2) continue;
                DrawPolygonEdges(polygon, radius, 4f);
            }
        }

        static void DrawPolygonEdges(List<Double3> polygon, float radius, float thickness) {
            for (int i = 0; i < polygon.Count; i++) {
                int next = (i + 1) % polygon.Count;
                Vector3 p0 = (Vector3)(polygon[i] * radius);
                Vector3 p1 = (Vector3)(polygon[next] * radius);
                Handles.DrawLine(p0, p1, thickness);
            }
        }
    }
}
