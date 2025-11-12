using System;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Projection;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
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
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Sets the vertex (dual cell) to probe and display.
        /// </summary>
        public static void SetProbe(int resolution, float radius, double centralMeridianOffset, ICSProbeData.MeshModeEnum mode, Vertex vertex, byte? orientation = null) {
            Resolution = resolution;
            Radius = radius;
            CentralMeridianOffset = centralMeridianOffset;
            MeshMode = mode;
            ProbedVertex = vertex;
            ProbedOrientation = orientation;
            
            try {
                SubdividedIcosahedron.EnsureResolution(Resolution);
            } catch (System.Exception e) {
                Debug.LogWarning($"ICS: Failed to get vertex neighbors: {e.Message}");
            }
            
            SceneView.RepaintAll();
        }

        private static void OnSceneGUI(SceneView sceneView) {
            HandleMouseClick();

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
                    DrawerHelper.DrawVertex(Radius, probedVertex);
                    DrawerHelper.DrawHexagon(Radius, probedVertex, true);
                    
                    DrawerHelper.DrawHexagonMollweide(Radius, CentralMeridianOffset, probedVertex);
                } else if (MeshMode == ICSProbeData.MeshModeEnum.Mollweide) {
                    DrawerHelper.DrawHexagon(Radius, probedVertex, true);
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
    }
}
