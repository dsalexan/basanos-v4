using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Projection;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.Runtime.Topology;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Editor.Overlay {
    [InitializeOnLoad]
    public class OverlayDrawer {
        private static bool enabled = false;
        public static int Resolution = 3;
        public static float Radius = 1000f;
        public static double CentralMeridianOffset = 0d;

        public static ICSProbeData.MeshModeEnum MeshMode = ICSProbeData.MeshModeEnum.Triangular;
        public static Vertex? ProbedVertex;
        public static byte? ProbedOrientation;
        public static (int radius, double randomness)? ProbedGrowth;
        private static CellPolygon probePolygon = null;

        // Brush settings
        private static bool showBrush = false;
        private static int brushRadius = 5;
        private static Vertex? brushHoverVertex = null;
        private static CellPolygon brushPolygon = null;
        
        /// <summary>
        /// Event fired when a valid sphere position is clicked with Shift held.
        /// </summary>
        public static event Action<Double3> OnSphereClicked;

        /// <summary>
        /// Event fired when a valid plane position is clicked with Shift held.
        /// </summary>
        public static event Action<Double3> OnPlaneClicked;
        
        static OverlayDrawer() {
            SceneView.duringSceneGui -= OnSceneGUI;
            SceneView.duringSceneGui += OnSceneGUI;
        }

        /// <summary>
        /// Enables or disables the overlay drawing.
        /// </summary>
        public static void SetEnabled(bool enabled) {
            OverlayDrawer.enabled = enabled;
            if (!enabled) {
                brushPolygon?.Dispose();
                brushPolygon = null;
                
                probePolygon?.Dispose();
                probePolygon = null;
            }
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Sets the vertex (dual cell) to probe and display.
        /// </summary>
        public static void SetProbe(int resolution, float radius, double centralMeridianOffset, ICSProbeData.MeshModeEnum mode, Vertex vertex, byte? orientation = null, (int radius, double randomness)? growth = null) {
            Resolution = resolution;
            Radius = radius;
            CentralMeridianOffset = centralMeridianOffset;
            MeshMode = mode;
            ProbedVertex = vertex;
            ProbedOrientation = orientation;
            ProbedGrowth = growth;
            
            try {
                SubdividedIcosahedron.EnsureResolution(Resolution);
            } catch (System.Exception e) {
                Debug.LogWarning($"ICS: Failed to get vertex neighbors: {e.Message}");
            }
            
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Sets the brush preview settings.
        /// </summary>
        public static void SetBrushSettings(bool show, int radius, int resolution, float sphereRadius, double centralMeridianOffset, ICSProbeData.MeshModeEnum mode) {
            showBrush = show;
            brushRadius = radius;
            Resolution = resolution;
            Radius = sphereRadius;
            CentralMeridianOffset = centralMeridianOffset;
            MeshMode = mode;
            
            if (!show) {
                brushHoverVertex = null;
                brushPolygon?.Dispose();
                brushPolygon = null;
            } else {
                if (brushPolygon == null) brushPolygon = new CellPolygon(new Color(0f, 0f, 0f, 0.85f), 10f);
            }
            
            SceneView.RepaintAll();
        }

        private static void OnSceneGUI(SceneView sceneView) {
            HandleMouseClick();
            if (showBrush) HandleBrushHover();

            if (!enabled) return;
            if (!ProbedVertex.HasValue) return;
            
            var probedVertex = ProbedVertex.Value;
            var mesh = SubdividedIcosahedron.EnsureResolution(Resolution);

            // try {
                if (MeshMode == ICSProbeData.MeshModeEnum.Vertex) {
                    DrawerHelper.DrawFace(Radius, probedVertex.Face);
                    DrawerHelper.DrawVertex(Radius, probedVertex, new() {
                        Style = new () {
                            Color = Color.black,
                            Size = 11,
                            FontStyle = FontStyle.Bold
                        }
                    });
                    DrawerHelper.DrawVertexNeighbourhood(Radius, probedVertex);
                } else if (MeshMode == ICSProbeData.MeshModeEnum.Triangular) {
                    DrawerHelper.DrawFace(Radius, probedVertex.Face);
                    DrawerHelper.DrawTriangle(Radius, probedVertex, ProbedOrientation ?? 0);
                    DrawerHelper.DrawTriangleNeighbourhood(Radius, probedVertex, ProbedOrientation ?? 0);
                } else if (MeshMode == ICSProbeData.MeshModeEnum.Hexagonal) {
                    // DrawerHelper.DrawVertex(Radius, probedVertex);
                    // DrawerHelper.DrawHexagon(Radius, probedVertex, true);
                    
                    var dual = DualSubdividedIcosahedronBuilder.GetOrBuild(probedVertex.Resolution);
                    var cell = dual.GetCellByCoordinates(probedVertex.Face, probedVertex.i, probedVertex.j);
                    
                    // DrawerHelper.DrawVertex(Radius, cell.Vertex);
                    // DrawerHelper.DrawHexagon(Radius, cell.Vertex, true);

                    var COLORS = (new[] {
                        Color.red,
                        Color.green,
                        Color.blue,
                        Color.cyan,
                        Color.magenta,
                        Color.yellow,
                    });
                    var radius = Radius;

                    var neighbourhood = DualSubdividedIcosahedron.GetNeighbourhood(cell.Vertex);
                    for (int i = 0; i < neighbourhood.Count; i++) {
                        break;
                        var vertex = neighbourhood[i];
                        var vertexIndex = dual.GetCellByVertex(vertex).Index;
                        DrawerHelper.DrawVertex(Radius, vertex, new() {
                            Style = new DrawerHelper.Style() { Color = Color.black },
                            ShowVertex = true,
                            Size = 0.1f,
                            Text = $"V{vertexIndex}"
                        });
                    }

                    // Grow cell set from starting cell using BFS to target depth
                    if (ProbedGrowth.HasValue) {
                        if (probePolygon == null) probePolygon = new CellPolygon(new Color(0f, 0f, 0f, 0.95f), 40f);
                        
                        // Grow brush area from center
                        var cellSet = BarycentricPolygon.GrowSet(dual, new() { cell.Index }, ProbedGrowth.Value.radius, new(ProbedGrowth.Value.randomness, 1));
                        var boundary = BarycentricPolygon.TraceBoundary(dual, cellSet, true);
                        
                        for (int i = 0; i < boundary.Count; i++) {
                            break;
                            var j = (i + 1) % boundary.Count;
                            
                            var A = dual.Cells[boundary[i]].Centre;
                            var B = dual.Cells[boundary[j]].Centre;
                    
                            Handles.color = COLORS[i % COLORS.Length];
                    
                            Handles.DrawSolidDisc(A.ToVector3() * radius, Vector3.back, radius * 0.0025f);
                            // Handles.DrawLine(A.ToVector3() * radius, B.ToVector3() * radius);
                            
                            DrawerHelper.DrawLabel(A.ToVector3() * radius, $"\n\nV{boundary[i]}", new() {
                                Color = Color.black
                            });
                        }
                
                        // Draw contour using CellPolygon utility
                        var projectionMode = MeshMode == ICSProbeData.MeshModeEnum.Mollweide 
                            ? CellPolygon.ProjectionMode.Mollweide 
                            : CellPolygon.ProjectionMode.Orthographic3D;
                        
                        probePolygon.Draw(dual, cellSet, boundary, Radius, projectionMode, CentralMeridianOffset, 1f);
                        

                        var outerContour = BarycentricPolygon.TraceContour(dual, boundary, cellSet, true);
                        for (int i = 0; i < outerContour.Count; i++) {
                            break;
                            int j = (i + 1) % outerContour.Count;
                        
                            var A = outerContour[i];
                            var B = outerContour[j];
                            
                            Handles.color = COLORS[i % COLORS.Length];
                            Handles.DrawLine(A.Position.ToVector3() * radius, B.Position.ToVector3() * radius);

                            var boundaryCell = dual.Cells[A.Cell];
                            Handles.color = Color.black;
                            // Handles.DrawSolidDisc(boundaryCell.Centre.ToVector3() * radius, Vector3.back, radius * 0.0025f);
                            
                            // Calculate offset directions using B cell as outward anchor
                            Handles.color = COLORS[i % COLORS.Length];
                            Handles.DrawSolidDisc(A.Position.ToVector3() * radius, Vector3.back, radius * 0.0025f);

                            var offset = -1;
                            Handles.color = Color.white;
                            // Handles.DrawSolidDisc(A.Vector.ToVector3() * radius, Vector3.back, radius * 0.0025f);
                            var V1 = A.Position + A.Vector * offset;
                            // Handles.DrawLine(A.Position.ToVector3() * radius, V1.ToVector3() * radius);
                            
                            var VA = A.Position + A.Vector * (offset * 0.5);
                            var VB = B.Position + B.Vector * (offset * 0.5);
                            // Handles.DrawLine(VA.ToVector3() * radius, VB.ToVector3() * radius);

                            // if (i == 1) break;
                        }

                        // var contourSet = new HashSet<int>(outerContour.Select(x => x.Cell));
                        // var contourNeighbourhood = new HashSet<int>();
                        // foreach (var entry in outerContour) {
                        //     var neighbours = dual.Neighbourhood[entry.Cell];
                        //     foreach (var neighbour in neighbours) {
                        //         if (contourSet.Contains(neighbour)) continue;
                        //         contourNeighbourhood.Add(neighbour);
                        //     }
                        // }
                        // foreach (var neighbour in contourNeighbourhood) {
                        //     var A = dual.GetCell(neighbour);
                        //     
                        //     Handles.color = Color.black;
                        //     DrawerHelper.DrawLabel(A.Centre.ToVector3() * radius, $"V{neighbour}", new() {
                        //         Color = Color.black
                        //     });
                        // }
                    }

                    // DrawerHelper.DrawHexagonMollweide(Radius, CentralMeridianOffset, probedVertex);
                } else if (MeshMode == ICSProbeData.MeshModeEnum.Mollweide) {
                    // DrawerHelper.DrawHexagon(Radius, probedVertex, true);
                    DrawerHelper.DrawHexagonMollweide(Radius, CentralMeridianOffset, probedVertex);
                }
            // } catch (System.Exception e) {
            //     Debug.LogWarning($"[Overlay] {e.Message}");
            // }
        }
        
        /// <summary>
        /// Handles mouse clicks in the scene view to detect and log cell information.
        /// Hold Shift and click to set the probe at the clicked position.
        /// </summary>
        private static void HandleMouseClick() {
            Event e = Event.current;
            
            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && e.shift) {
                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);

                if (MeshMode == ICSProbeData.MeshModeEnum.Mollweide) {
                    if (Double3.RayPlaneIntersection(ray, Double3.zero, Double3.forward, out Double3 planeHitPoint)) {
                        // Check if hit point is within reasonable Mollweide bounds
                        const float maxX = 2.828f * 1.1f; // Mollweide x-limit with tolerance
                        const float maxY = 1.414f * 1.1f; // Mollweide y-limit with tolerance

                        if (Math.Abs(planeHitPoint.x) <= maxX * Radius && Math.Abs(planeHitPoint.y) <= maxY * Radius) {
                            OnPlaneClicked?.Invoke(planeHitPoint);
                            e.Use();
                        }
                    }
                }
                else {
                    // Then try sphere intersection
                    if (Double3.RaySphereIntersection(ray, Double3.zero, Radius, out Double3 hitPoint)) {
                        OnSphereClicked?.Invoke(hitPoint);
                        e.Use();
                    }
                }

            }
        }

        /// <summary>
        /// Handles brush hover detection and visualization.
        /// </summary>
        private static void HandleBrushHover() {
            Event e = Event.current;
            
            if (e.type != EventType.MouseMove && e.type != EventType.Repaint) return;
            
            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            Vertex? hoveredVertex = null;

            // Check intersection based on mode
            if (MeshMode == ICSProbeData.MeshModeEnum.Mollweide) {
                // Mollweide plane intersection
                if (Double3.RayPlaneIntersection(ray, Double3.zero, Double3.forward, out Double3 planeHitPoint)) {
                    hoveredVertex = MollweideProjection.FromPlanePosition(DualSubdividedIcosahedronBuilder.GetOrBuild(Resolution), planeHitPoint, Radius);
                }
            } else {
                // Sphere intersection
                if (Double3.RaySphereIntersection(ray, Double3.zero, Radius, out Double3 hitPoint)) {
                    ICSCoordinateConverter.WorldPositionToLatLon(hitPoint, Radius, out double lat, out double lon);
                    if (!ICSCoordinateConverter.TryLatLonToVertex(lat, lon, Resolution, out Vertex vertex, out string error)) throw new Exception(error);

                    hoveredVertex = vertex;
                }
            }

            // Update hover state
            if (hoveredVertex.HasValue) {
                brushHoverVertex = hoveredVertex;
                SceneView.RepaintAll();
            } else if (brushHoverVertex.HasValue) {
                brushHoverVertex = null;
                brushPolygon?.Hide();
                SceneView.RepaintAll();
            }

            // Draw brush preview
            if (e.type == EventType.Repaint && brushHoverVertex.HasValue) {
                DrawBrushPreview(brushHoverVertex.Value);
            } else if (e.type == EventType.Repaint) {
                brushPolygon?.Hide();
            }
        }

        /// <summary>
        /// Draws the brush preview at the hovered vertex.
        /// </summary>
        private static void DrawBrushPreview(Vertex centerVertex) {
            try {
                if (brushPolygon == null) return;
                
                var dual = DualSubdividedIcosahedronBuilder.GetOrBuild(Resolution);
                var centerCell = dual.GetCellByVertex(centerVertex);
                
                // Grow brush area from center
                var brushCells = BarycentricPolygon.GrowSet(dual, new HashSet<int> { centerCell.Index }, brushRadius, new (0, 0));
                var boundary = BarycentricPolygon.TraceBoundary(dual, brushCells);
                
                // Draw contour using CellPolygon utility
                var projectionMode = MeshMode == ICSProbeData.MeshModeEnum.Mollweide 
                    ? CellPolygon.ProjectionMode.Mollweide 
                    : CellPolygon.ProjectionMode.Orthographic3D;
                
                brushPolygon.Draw(dual, brushCells, boundary, Radius, projectionMode, CentralMeridianOffset, 1f);
            } catch (System.Exception ex) {
                Debug.LogWarning($"[OverlayDrawer] Failed to draw brush: {ex.Message}");
                brushPolygon?.Hide();
            }
        }

    }
}
