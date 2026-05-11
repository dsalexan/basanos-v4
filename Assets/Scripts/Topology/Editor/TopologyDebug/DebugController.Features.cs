using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Visualization;
using Basanos.Runtime.Visualization.Projection;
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
            VisualizationContext visualizationContext = ResolveVisualizationContext(settings);
            
            if (settings.DrawFeatureVertices) DrawFeatureVertices(radius, visualizationContext);
            if (settings.DrawFeatureCells) DrawFeatureCells(settings, visualizationContext);
            if (settings.DrawFeatureHighlight) DrawFeatureHighlight(radius, visualizationContext);
        }

        static void DrawFeatureVertices(float radius, VisualizationContext visualizationContext) {
            var polygons = GetEffectivePolygons(_selectedFeature);
            if (polygons == null || polygons.Count == 0) return;

            int polyIndex = 0;
            foreach (var polygon in polygons) {
                if (polygon == null) continue;

                var color = HandlesHelper.COLORS[polyIndex % HandlesHelper.COLORS.Length];
                
                int vertexIndex = 0;
                foreach (var vertex in polygon) {
                    Vector3 pos = visualizationContext.IsMollweide
                        ? VisualizationService.ProjectDirectionToWorld(visualizationContext, vertex, VisualizationLayer.Overlay)
                        : vertex.ToVector3() * radius;
                    
                    // Draw circle
                    Handles.color = color;
                    Handles.DrawSolidDisc(pos, visualizationContext.IsMollweide ? Vector3.back : pos.normalized, radius * 0.01f);
                    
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

        static void DrawFeatureCells(DebugSettings settings, VisualizationContext visualizationContext) {
            if (_selectedFeature == null || !_selectedFeature.HasGeometry) return;
            if (_selectedFeature.SphericalPolygons == null || _selectedFeature.SphericalPolygons.Count == 0) return;
            
            int resolution = settings.Resolution;
            float radius = settings.Radius;
            var dual = Builder.GetOrBuild(resolution);
            
            // Build cell collection from feature polygons (via cache)
            var cellCollection = FeatureDataCache.GetCellCollection(_selectedFeature, resolution);
            if (cellCollection == null || cellCollection.Set.Count == 0) return;
            
            // Draw solid disc at each cell's centre
            Handles.color = _selectedFeature.FillColor;
            foreach (int cellIndex in cellCollection.Set) {
                var centre = dual.Cells[cellIndex].Centre;
                Vector3 pos = visualizationContext.IsMollweide
                    ? VisualizationService.ProjectDirectionToWorld(visualizationContext, centre, VisualizationLayer.Overlay)
                    : centre.ToVector3() * radius;
                Handles.DrawSolidDisc(pos, visualizationContext.IsMollweide ? Vector3.back : pos.normalized, radius * 0.005f);
            }
        }

        static void DrawFeatureHighlight(float radius, VisualizationContext visualizationContext) {
            var contourLoops = GetEffectiveContourLoops(_selectedFeature, visualizationContext.Resolution);
            if (contourLoops == null || contourLoops.Count == 0) return;
            
            // Gold highlight color
            Handles.color = new Color(1f, 0.8f, 0f, 1f);
            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
            
            foreach (var contourLoop in contourLoops) {
                if (contourLoop == null || contourLoop.Count < 2) continue;
                DrawContourLoop(contourLoop, radius, 4f, visualizationContext);
            }
        }

        static void DrawContourLoop(List<Double3> contourLoop, float radius, float thickness, VisualizationContext visualizationContext) {
            if (visualizationContext.IsMollweide) {
                ProjectedPolyline projected = VisualizationService.ProjectPolyline(
                    visualizationContext,
                    contourLoop,
                    new ProjectedShapeOptions(
                        VisualizationLayer.Overlay,
                        closedLoop: true,
                        duplicateLoopClosureVertex: false));

                foreach (ProjectedPolyline.Piece piece in projected.Pieces) {
                    DrawProjectedPiece(piece.WorldVertices, closeLoop: !projected.IsSplit, thickness);
                }

                return;
            }

            for (int i = 0; i < contourLoop.Count; i++) {
                int next = (i + 1) % contourLoop.Count;
                Handles.DrawLine((Vector3)(contourLoop[i] * radius), (Vector3)(contourLoop[next] * radius), thickness);
            }
        }

        static void DrawProjectedPiece(IReadOnlyList<Vector3> vertices, bool closeLoop, float thickness) {
            if (vertices == null || vertices.Count < 2) return;

            int segmentCount = closeLoop ? vertices.Count : vertices.Count - 1;
            for (int i = 0; i < segmentCount; i++) {
                int next = closeLoop ? (i + 1) % vertices.Count : i + 1;
                Handles.DrawLine(vertices[i], vertices[next], thickness);
            }
        }

        static List<List<Double3>> GetEffectiveContourLoops(Feature feature, int resolution) {
            if (feature == null) return null;

            var collection = FeatureDataCache.GetCellCollectionForFeatureOrDescendants(feature, resolution);
            if (collection == null || collection.Set == null || collection.Set.Count == 0) return null;

            var corridors = collection.TraceContourCorridors();
            if (corridors == null || corridors.Count == 0) return null;

            var loops = new List<List<Double3>>(corridors.Count);
            foreach (var corridor in corridors) {
                if (corridor.OuterLoop.Count < 2) continue;

                var loop = new List<Double3>(corridor.OuterLoop.Count);
                foreach (var sample in corridor.OuterLoop.Samples) {
                    loop.Add(sample.Position);
                }

                if (loop.Count >= 2) {
                    loops.Add(loop);
                }
            }

            return loops.Count > 0 ? loops : null;
        }

        /// <summary>
        /// Returns the polygons to visualize for a feature.
        /// For geometry features: the feature's own SphericalPolygons.
        /// For container features: the union of all geometry descendants' SphericalPolygons.
        /// </summary>
        static List<List<Double3>> GetEffectivePolygons(Feature feature) {
            if (feature == null) return null;

            if (feature.HasGeometry) {
                return feature.SphericalPolygons;
            }

            if (feature.IsContainer) {
                var result = new List<List<Double3>>();
                foreach (var descendant in feature.GetAllDescendants()) {
                    if (descendant.HasGeometry && descendant.SphericalPolygons != null) {
                        result.AddRange(descendant.SphericalPolygons);
                    }
                }
                return result.Count > 0 ? result : null;
            }

            return null;
        }
    }
}
