using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.Core;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Projection;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.Runtime.Selection;
using Basanos.Runtime.Topology;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.VirtualTexturing;
using Random = Basanos.Runtime.Random;

namespace Basanos.ICS.Editor.Overlay {
    /// <summary>
    /// Draws selection state overlays in the Scene View.
    /// Handles click detection, brush hover visualization, and selection contour rendering.
    /// </summary>
    [InitializeOnLoad]
    public static class SelectionOverlayDrawer {
        private static bool _enabled = false;
        private static CellPolygon _probePolygon = null;

        // Brush settings
        private static bool _showBrush = false;
        private static int _brushRadius = 5;
        private static Vertex? _brushHoverVertex = null;
        private static CellPolygon _brushPolygon = null;
        
        // Drawing-specific state (orientation is for triangular mode only)
        private static byte? _probedOrientation;
        
        /// <summary>
        /// Event fired when a valid sphere position is clicked with Shift held.
        /// </summary>
        public static event Action<Double3> OnSphereClicked;

        /// <summary>
        /// Event fired when a valid plane position is clicked with Shift held.
        /// </summary>
        public static event Action<Double3> OnPlaneClicked;
        
        static SelectionOverlayDrawer() {
            SceneView.duringSceneGui -= OnSceneGUI;
            SceneView.duringSceneGui += OnSceneGUI;
        }

        /// <summary>
        /// Enables or disables the overlay drawing.
        /// </summary>
        public static void SetEnabled(bool enabled) {
            _enabled = enabled;
            if (!enabled) {
                _brushPolygon?.Dispose();
                _brushPolygon = null;
                
                _probePolygon?.Dispose();
                _probePolygon = null;
            }
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Sets the triangle orientation for display (only used in triangular mode).
        /// Other probe data comes from SelectionState.
        /// </summary>
        public static void SetProbeOrientation(byte? orientation) {
            _probedOrientation = orientation;
            
            try {
                SubdividedIcosahedron.EnsureResolution(SelectionState.Resolution);
            } catch (System.Exception e) {
                Debug.LogWarning($"Selection: Failed to ensure resolution: {e.Message}");
            }
            
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Sets the brush preview settings.
        /// </summary>
        public static void SetBrushSettings(bool show, int radius) {
            _showBrush = show;
            _brushRadius = radius;
            
            if (!show) {
                _brushHoverVertex = null;
                _brushPolygon?.Dispose();
                _brushPolygon = null;
            } else {
                if (_brushPolygon == null) _brushPolygon = new CellPolygon(new Color(0f, 0f, 0f, 0.85f), 10f);
            }
            
            SceneView.RepaintAll();
        }

        private static void OnSceneGUI(SceneView sceneView) {
            HandleMouseClick();
            if (_showBrush) HandleBrushHover();

            if (!_enabled) return;
            
            // Get probe data from SelectionState
            var selection = SelectionState.GetCurrentSelection();
            if (selection == null) return;
            
            var probedVertex = selection.Value.Vertex;
            var resolution = SelectionState.Resolution;
            var radius = SelectionState.Radius;
            var projectionType = SelectionState.ProjectionType;
            var entityType = SelectionState.EntityType;
            var centralMeridianOffset = SelectionState.CentralMeridianOffset;
            
            var mesh = SubdividedIcosahedron.EnsureResolution(resolution);

            if (entityType == EntityType.Vertex && projectionType == ProjectionType.Orthographic3D) {
                DrawerHelper.DrawFace(radius, probedVertex.Face);
                DrawerHelper.DrawVertex(radius, probedVertex, new() {
                    Style = new () {
                        Color = Color.black,
                        Size = 11,
                        FontStyle = FontStyle.Bold
                    }
                });
                DrawerHelper.DrawVertexNeighbourhood(radius, probedVertex);
            } else if (entityType == EntityType.Triangle) {
                DrawerHelper.DrawFace(radius, probedVertex.Face);
                DrawerHelper.DrawTriangle(radius, probedVertex, _probedOrientation ?? 0);
                DrawerHelper.DrawTriangleNeighbourhood(radius, probedVertex, _probedOrientation ?? 0);
            } else if (entityType == EntityType.Hexagon && projectionType == ProjectionType.Orthographic3D) {
                var dual = DualSubdividedIcosahedronBuilder.GetOrBuild(probedVertex.Resolution);
                var cell = dual.GetCellByCoordinates(probedVertex.Face, probedVertex.i, probedVertex.j);
                
                // DrawerHelper.DrawHexagon(radius, probedVertex, null);
                
                var barygon = BarycentricPolygon.FromCell(cell, probedVertex.Resolution);

                // Draw growth area if selection has growth options
                var growthOptions = selection.Value.GrowthOptions;
                if (!growthOptions.HasValue) {
                    if (_probePolygon == null) _probePolygon = new CellPolygon(new Color(0f, 0f, 0f, 0.95f), 40f);
                    _probePolygon.Draw(dual, barygon.Cells, barygon.Boundary, radius, projectionType, centralMeridianOffset, 1f);
                } else {
                    if (_probePolygon == null) _probePolygon = new CellPolygon(new Color(0f, 0f, 0f, 0.95f), 40f);
                    
                    // Grow brush area from center
                    barygon.Cells = BarycentricPolygon.GrowSet(dual, barygon.Cells, growthOptions.Value.radius, new(growthOptions.Value.randomness, 1));
                    barygon.Boundary = BarycentricPolygon.TraceBoundary(dual, barygon.Cells, true);
                    
                    // Draw contour using CellPolygon utility
                    _probePolygon.Draw(dual, barygon.Cells, barygon.Boundary, radius, projectionType, centralMeridianOffset, 1f);
                }
 
                var cartesianPoints = barygon.ToCartesian();
                
                // // 1. Normalize carterian points to triangle centroids
                // var triangles = SubdividedIcosahedron.GetCentroidsForPoints(cartesianPoints, resolution);
                // var centroidPolygon = triangles.ConvertAll(triangle => triangle.centroid);
                // triangles.Clear();
                //
                // // 2. Calculate centre of polygon as a starting point
                // var centre = Double3.zero;
                // double maxDistFromCenter = 0;
                // foreach (var p in cartesianPoints) centre += p;
                // centre = (centre / cartesianPoints.Count).normalized;
                // foreach (var p in cartesianPoints) {
                //     double dist = Double3.Distance(centre, p);
                //     if (dist > maxDistFromCenter) maxDistFromCenter = dist;
                // }
                //
                // // 3. Find closest vertex to centre
                // Handles.color = Color.black;
                // Handles.DrawSolidDisc(centre.ToVector3() * radius, centre.normalized.ToVector3(), (float)(radius * 0.006));
                // // var centerTriangle = SubdividedIcosahedron.DirectionToTriangle(centre, resolution);
                // // var triangleVertices = centerTriangle.GetVertices();
                //
                // var face = Icosahedron.PickFace(centre);
                // DrawerHelper.DrawFace(radius, face.ID, null);
                //
                // var bary = face.ToBarycentric(centre);
                // int frequency = 1 << resolution;
                // var triangle = Triangle.FromBarycentric(face.ID, bary, frequency);
                // var A = SubdividedIcosahedron.GetCentroid(triangle, 1f);
                // Handles.color = Color.red;
                // Handles.DrawSolidDisc(A.ToVector3() * radius, A.normalized.ToVector3(), (float)(radius * 0.004));
                
                var debugBarygon = BarycentricPolygon.FromCartesian(cartesianPoints, resolution);
                
                foreach (var cellIndex in debugBarygon.Cells) {
                    var foundCell = dual.Cells[cellIndex];
                    var cellPosition = foundCell.Centre * radius;
                    
                    Handles.color = debugBarygon.Boundary.Contains(cellIndex) ?  Color.black : Color.white;
                    Handles.DrawSolidDisc(cellPosition.ToVector3(), cellPosition.normalized.ToVector3(), (float)(radius * 0.004));
                    
                    // DrawerHelper.DrawLabel(cellPosition.ToVector3(), $"\nC({foundCell.Vertex.Face},{foundCell.Vertex.i},{foundCell.Vertex.j})", new() {
                    //     Color = new Color(0.1f, 0.6f, 0.1f),
                    //     Size = 7,
                    // });
                }
            } else if (entityType == EntityType.Hexagon && projectionType == ProjectionType.Mollweide) {
                DrawerHelper.DrawHexagonMollweide(radius, centralMeridianOffset, probedVertex);
            }
        }
        
        /// <summary>
        /// Handles mouse clicks in the scene view to detect and log cell information.
        /// Hold Shift and click to set the probe at the clicked position.
        /// </summary>
        private static void HandleMouseClick() {
            Event e = Event.current;
            
            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && e.shift) {
                // Don't handle clicks if selection is disabled
                if (!SelectionState.IsEnabled) return;
                
                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                var radius = SelectionState.Radius;

                if (SelectionState.ProjectionType == ProjectionType.Mollweide) {
                    if (Double3.RayPlaneIntersection(ray, Double3.zero, Double3.forward, out Double3 planeHitPoint)) {
                        // Check if hit point is within reasonable Mollweide bounds
                        const float maxX = 2.828f * 1.1f; // Mollweide x-limit with tolerance
                        const float maxY = 1.414f * 1.1f; // Mollweide y-limit with tolerance

                        if (Math.Abs(planeHitPoint.x) <= maxX * radius && Math.Abs(planeHitPoint.y) <= maxY * radius) {
                            OnPlaneClicked?.Invoke(planeHitPoint);
                            e.Use();
                        }
                    }
                }
                else {
                    // Then try sphere intersection
                    if (Double3.RaySphereIntersection(ray, Double3.zero, radius, out Double3 hitPoint)) {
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
            
            var resolution = SelectionState.Resolution;
            var radius = SelectionState.Radius;

            // Check intersection based on mode
            if (SelectionState.ProjectionType == ProjectionType.Mollweide) {
                // Mollweide plane intersection
                if (Double3.RayPlaneIntersection(ray, Double3.zero, Double3.forward, out Double3 planeHitPoint)) {
                    hoveredVertex = MollweideProjection.FromPlanePosition(DualSubdividedIcosahedronBuilder.GetOrBuild(resolution), planeHitPoint, radius);
                }
            } else {
                // Sphere intersection
                if (Double3.RaySphereIntersection(ray, Double3.zero, radius, out Double3 hitPoint)) {
                    ICSCoordinateConverter.WorldPositionToLatLon(hitPoint, radius, out double lat, out double lon);
                    if (!ICSCoordinateConverter.TryLatLonToVertex(lat, lon, resolution, out Vertex vertex, out string error)) throw new Exception(error);

                    hoveredVertex = vertex;
                }
            }

            // Update hover state
            if (hoveredVertex.HasValue) {
                _brushHoverVertex = hoveredVertex;
                SceneView.RepaintAll();
            } else if (_brushHoverVertex.HasValue) {
                _brushHoverVertex = null;
                _brushPolygon?.Hide();
                SceneView.RepaintAll();
            }

            // Draw brush preview
            if (e.type == EventType.Repaint && _brushHoverVertex.HasValue) {
                DrawBrushPreview(_brushHoverVertex.Value);
            } else if (e.type == EventType.Repaint) {
                _brushPolygon?.Hide();
            }
        }

        /// <summary>
        /// Draws the brush preview at the hovered vertex.
        /// </summary>
        private static void DrawBrushPreview(Vertex centerVertex) {
            try {
                if (_brushPolygon == null) return;
                
                var resolution = SelectionState.Resolution;
                var radius = SelectionState.Radius;
                var centralMeridianOffset = SelectionState.CentralMeridianOffset;
                
                var dual = DualSubdividedIcosahedronBuilder.GetOrBuild(resolution);
                var centerCell = dual.GetCellByVertex(centerVertex);
                
                // Grow brush area from center
                var brushCells = BarycentricPolygon.GrowSet(dual, new HashSet<int> { centerCell.Index }, _brushRadius, new (0, 0));
                var boundary = BarycentricPolygon.TraceBoundary(dual, brushCells);
                
                // Draw contour using CellPolygon utility
                _brushPolygon.Draw(dual, brushCells, boundary, radius, SelectionState.ProjectionType, centralMeridianOffset, 1f);
            } catch (System.Exception ex) {
                Debug.LogWarning($"[SelectionOverlayDrawer] Failed to draw brush: {ex.Message}");
                _brushPolygon?.Hide();
            }
        }
    }
}

