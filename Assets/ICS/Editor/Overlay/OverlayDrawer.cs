using System;
using System.Collections.Generic;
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

        // Brush settings
        private static bool showBrush = false;
        private static int brushRadius = 5;
        private static Vertex? brushHoverVertex = null;
        private static GameObject brushLineObject = null;
        private static LineRenderer brushLineRenderer = null;
        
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
                CleanupBrushLineRenderer();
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
                CleanupBrushLineRenderer();
            } else {
                EnsureBrushLineRenderer();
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

            try {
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
                    
                    DrawerHelper.DrawVertex(Radius, cell.Vertex);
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
                    var boundary = cell.Boundary;
                    for (int i = 0; i < boundary.Count; i++) {
                        var nextI = (i + 1) % boundary.Count;
                
                        Handles.color = COLORS[i];
                
                        Handles.DrawSolidDisc(boundary[i].ToVector3() * radius, Vector3.back, radius * 0.0075f);
                        Handles.DrawLine(boundary[i].ToVector3() * radius, boundary[nextI].ToVector3() * radius);
                    }

                    var neighbourhood = DualSubdividedIcosahedron.GetNeighbourhood(cell.Vertex);
                    for (int i = 0; i < neighbourhood.Count; i++) {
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
                        var cellSet = BarycentricPolygon.GrowSet(dual, new() { cell.Index }, ProbedGrowth.Value.radius, new(ProbedGrowth.Value.randomness, 1));
                        var setBoundary = BarycentricPolygon.TraceBoundary(dual, cellSet);
                        
                        // Sort boundary cells by polar angle to form coherent polygon
                        // SortBoundaryByPolarAngle(setBoundary, dual);
                        
                        // Draw the outer boundary
                        for (int i = 0; i < setBoundary.Count; i++) {
                            int next = (i + 1) % setBoundary.Count;
                            
                            var A = dual.Cells[setBoundary[i]].Centre;
                            var B = dual.Cells[setBoundary[next]].Centre;

                            Handles.color = COLORS[(i % COLORS.Length)];
                            // Handles.DrawSolidDisc(A.ToVector3() * radius, Vector3.back, radius * 0.0075f);
                            // Handles.DrawLine(A.ToVector3() * radius, B.ToVector3() * radius);
                            // DrawerHelper.DrawHexagon(radius, dual.Cells[setBoundary[i]].Vertex, new () {
                            //     Color = Handles.color,
                            //     ShowVertices = false
                            // });
                        }
                        
                        // 1. Extract frontier edges from cell set boundary
                        var edges = new List<(int a, int b, int c, int d)>(); // ABD -> BCD
                        foreach (var D in setBoundary) {
                            var neighbours = dual.Neighbourhood[D];

                            for (int a = 0; a < neighbours.Length; a++) {
                                int b = (a + 1) % neighbours.Length;
                                int c = (b + 1) % neighbours.Length;

                                int A = neighbours[a];
                                int B = neighbours[b];
                                int C = neighbours[c];

                                // ABD -> BCD
                                var v1 = (a: A, b: B);
                                var v2 = (a: B, b: C);

                                // find neighbouring vertex across edge ABD->BCD
                                // ... wouldnt this just be "B"?
                                
                                // if neighbor is outside region => this edge is a boundary edge
                                if (!cellSet.Contains(B)) edges.Add((A, B, C, D));
                            }
                        }

                        for (int index = 0; index < edges.Count; index++) {
                            var edge = edges[index];
                            
                            var A = dual.Cells[edge.a].Centre;
                            var B = dual.Cells[edge.b].Centre;
                            var C = dual.Cells[edge.c].Centre;
                            
                            var D = dual.Cells[edge.d].Centre;

                            // ABD -> BCD
                            var v1 = ((A + B + D) / 3d).normalized;
                            var v2 = ((B + C + D) / 3d).normalized;
                            //
                            // Handles.color = Color.black;
                            // Handles.DrawSolidDisc(D.ToVector3() * radius, Vector3.back, radius * 0.0075f);
                            
                            
                            // Handles.color = Color.Lerp(COLORS[0], Color.black, 0.6f);
                            // Handles.DrawSolidDisc(A.ToVector3() * radius, Vector3.back, radius * 0.0075f);
                            // Handles.color = Color.Lerp(COLORS[1], Color.black, 0.6f);
                            // Handles.DrawSolidDisc(B.ToVector3() * radius, Vector3.back, radius * 0.0075f);
                            // Handles.color = Color.Lerp(COLORS[2], Color.black, 0.6f);
                            // Handles.DrawSolidDisc(C.ToVector3() * radius, Vector3.back, radius * 0.0075f);
                            //
                            // Handles.color = COLORS[0];
                            // Handles.DrawSolidDisc(v1.ToVector3() * radius, Vector3.back, radius * 0.0075f);
                            // Handles.color = COLORS[1];
                            // Handles.DrawSolidDisc(v2.ToVector3() * radius, Vector3.back, radius * 0.0075f);
                            
                            Handles.color = COLORS[index % COLORS.Length];
                            Handles.DrawLine(v1.ToVector3() * radius, v2.ToVector3() * radius);
                            // Handles.DrawSolidDisc(B.ToVector3() * radius, Vector3.back, radius * 0.0075f);
                        }
                    }

                    // DrawerHelper.DrawHexagonMollweide(Radius, CentralMeridianOffset, probedVertex);
                } else if (MeshMode == ICSProbeData.MeshModeEnum.Mollweide) {
                    // DrawerHelper.DrawHexagon(Radius, probedVertex, true);
                    DrawerHelper.DrawHexagonMollweide(Radius, CentralMeridianOffset, probedVertex);
                }
            } catch (System.Exception e) {
                Debug.LogWarning($"[Overlay] {e.Message}");
            }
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
                if (brushLineRenderer != null) brushLineRenderer.enabled = false;
                SceneView.RepaintAll();
            }

            // Draw brush preview
            if (e.type == EventType.Repaint && brushHoverVertex.HasValue) {
                DrawBrushPreview(brushHoverVertex.Value);
            } else if (e.type == EventType.Repaint && brushLineRenderer != null) {
                brushLineRenderer.enabled = false;
            }
        }

        /// <summary>
        /// Draws the brush preview at the hovered vertex.
        /// </summary>
        private static void DrawBrushPreview(Vertex centerVertex) {
            try {
                var dual = DualSubdividedIcosahedronBuilder.GetOrBuild(Resolution);
                var centerCell = dual.GetCellByVertex(centerVertex);
                
                // Grow brush area from center
                var brushCells = BarycentricPolygon.GrowSet(dual, new HashSet<int> { centerCell.Index }, brushRadius, new (0, 0));
                var boundary = BarycentricPolygon.TraceBoundary(dual, brushCells);
                SortBoundaryByPolarAngle(boundary, dual);
                
                // Collect all hexagon boundary vertices
                var allVertices = new List<Vector3>();

                for (int j = 0; j < boundary.Count; j++) {
                    int cellIndex = boundary[j];
                    
                    var currentCell = dual.Cells[boundary[j]].Centre;
                    var nextCell = dual.Cells[boundary[(j + 1) % boundary.Count]].Centre;
                    
                    
                    // Apply projection based on mode
                    if (MeshMode == ICSProbeData.MeshModeEnum.Mollweide) {
                        Vector2 p1 = MollweideProjection.Project(currentCell);
                        Vector2 p2 = MollweideProjection.Project(nextCell);
                        allVertices.Add(new Vector3(p1.x * Radius, p1.y * Radius, 0f));
                        allVertices.Add(new Vector3(p2.x * Radius, p2.y * Radius, 0f));
                    } else {
                        allVertices.Add(currentCell.ToVector3() * Radius);
                        allVertices.Add(nextCell.ToVector3() * Radius);
                    }
                    
                    // var cell = dual.Cells[cellIndex];
                    // int vertexCount = cell.Boundary.Count;
                    //
                    // // Add each edge of the hexagon
                    // for (int i = 0; i < vertexCount; i++) {
                    //     Double3 v1 = cell.Boundary[i];
                    //     Double3 v2 = cell.Boundary[(i + 1) % vertexCount];
                    //     
                    //     // Apply projection based on mode
                    //     if (MeshMode == ICSProbeData.MeshModeEnum.Mollweide) {
                    //         Vector2 p1 = MollweideProjection.Project(v1);
                    //         Vector2 p2 = MollweideProjection.Project(v2);
                    //         allVertices.Add(new Vector3(p1.x * Radius, p1.y * Radius, 0f));
                    //         allVertices.Add(new Vector3(p2.x * Radius, p2.y * Radius, 0f));
                    //     } else {
                    //         allVertices.Add(v1.ToVector3() * Radius);
                    //         allVertices.Add(v2.ToVector3() * Radius);
                    //     }
                    // }
                }

                // Update LineRenderer
                if (brushLineRenderer != null && allVertices.Count > 0) {
                    brushLineRenderer.positionCount = allVertices.Count;
                    brushLineRenderer.SetPositions(allVertices.ToArray());
                    brushLineRenderer.enabled = true;
                }
            } catch (System.Exception ex) {
                Debug.LogWarning($"[OverlayDrawer] Failed to draw brush: {ex.Message}");
                if (brushLineRenderer != null) brushLineRenderer.enabled = false;
            }
        }

        /// <summary>
        /// Ensures the brush LineRenderer exists and is configured.
        /// </summary>
        private static void EnsureBrushLineRenderer() {
            if (brushLineObject == null) {
                brushLineObject = new GameObject("BrushLineRenderer");
                brushLineObject.hideFlags = HideFlags.HideAndDontSave;
                brushLineRenderer = brushLineObject.AddComponent<LineRenderer>();
                
                // Configure LineRenderer for thicker lines
                brushLineRenderer.startWidth = 1f;
                brushLineRenderer.endWidth = 1f;
                brushLineRenderer.material = new Material(Shader.Find("Hidden/Internal-Colored"));
                brushLineRenderer.startColor = new Color(0f, 1f, 0f, 0.8f);
                brushLineRenderer.endColor = new Color(0f, 1f, 0f, 0.8f);
                brushLineRenderer.useWorldSpace = true;
                brushLineRenderer.enabled = false;
            }
        }

        /// <summary>
        /// Cleans up the brush LineRenderer.
        /// </summary>
        private static void CleanupBrushLineRenderer() {
            if (brushLineObject != null) {
                GameObject.DestroyImmediate(brushLineObject);
                brushLineObject = null;
                brushLineRenderer = null;
            }
        }

        /// <summary>
        /// Sorts boundary cell indices by polar angle around their centroid.
        /// Creates a coherent polygon ordering for drawing.
        /// </summary>
        private static void SortBoundaryByPolarAngle(List<int> boundary, DualSubdividedIcosahedronResolution dual) {
            if (boundary.Count <= 2) return;

            // Calculate centroid of all boundary cells
            Double3 centroid = Double3.zero;
            foreach (int cellIndex in boundary) {
                centroid += dual.Cells[cellIndex].Centre;
            }
            centroid /= boundary.Count;
            centroid = centroid.normalized;

            // Create a local coordinate system on the tangent plane at centroid
            // Use "up" as north pole direction, unless centroid is near poles
            Double3 north = Double3.up;
            if (Math.Abs(Double3.Dot(centroid, north)) > 0.95) {
                north = Double3.forward; // Switch to forward if near poles
            }

            // Create orthonormal basis on tangent plane
            Double3 tangentX = Double3.Cross(north, centroid).normalized;
            Double3 tangentY = Double3.Cross(centroid, tangentX).normalized;

            // Sort by angle from center using polar coordinates
            boundary.Sort((a, b) => {
                Double3 posA = dual.Cells[a].Centre.normalized;
                Double3 posB = dual.Cells[b].Centre.normalized;

                // Project onto tangent plane
                Double3 relA = posA - centroid;
                Double3 relB = posB - centroid;

                double xA = Double3.Dot(relA, tangentX);
                double yA = Double3.Dot(relA, tangentY);
                double angleA = Math.Atan2(yA, xA);

                double xB = Double3.Dot(relB, tangentX);
                double yB = Double3.Dot(relB, tangentY);
                double angleB = Math.Atan2(yB, xB);

                return angleA.CompareTo(angleB);
            });
        }
    }
}
