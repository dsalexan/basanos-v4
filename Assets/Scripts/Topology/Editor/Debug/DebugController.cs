using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Topology.Editor.Debug {
    #region Topology Debug Controller
    /// <summary>
    /// Draws topology debug visuals in the Scene view for both edit and play mode.
    /// </summary>
    [InitializeOnLoad]
    public static class DebugController {
        static TopologyDebugSettings _settings;
        static bool _subscribed;
        static string _lastError;

        static DebugController() => Subscribe();

        #region Lifecycle
        /// <summary>
        /// Sets the active settings asset used for drawing.
        /// </summary>
        public static void SetSettings(TopologyDebugSettings settings) {
            _settings = settings;
            _lastError = null;
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Clears the active settings asset if it matches the provided instance.
        /// </summary>
        public static void ClearSettings(TopologyDebugSettings settings) {
            if (_settings != settings) return;
            _settings = null;
            _lastError = null;
        }
        #endregion

        #region Scene Hooks
        /// <summary>
        /// Ensures SceneView callbacks are registered.
        /// </summary>
        static void Subscribe() {
            if (_subscribed) return;
            SceneView.duringSceneGui += HandleSceneGUI;
            EditorApplication.playModeStateChanged += _ => SceneView.RepaintAll();
            _subscribed = true;
        }

        /// <summary>
        /// Handles Scene view rendering and dispatches handle drawing.
        /// </summary>
        static void HandleSceneGUI(SceneView sceneView) {
            var settings = GetSettings();
            if (settings == null || !settings.Enabled) return;
            if (Event.current.type != EventType.Repaint) return;

            if (!settings.TryGetVertex(out Vertex vertex, out string error)) {
                DrawSceneError(error);
                _lastError = error;
                return;
            }

            _lastError = null;
            DrawAll(sceneView, settings, vertex);
        }
        #endregion

        #region Drawing
        /// <summary>
        /// Draws all requested overlays.
        /// </summary>
        static void DrawAll(SceneView sceneView, TopologyDebugSettings settings, Vertex vertex) {
            var radius = settings.Radius;
            var planetSettings = PlanetSettings.GetInstance();
            var gridMode = settings.GridMode;
            var centralMeridianOffset = planetSettings.GetCentralMeridianOffset();
            
            var dual = DualSubdividedIcosahedron.Builder.GetOrBuild(vertex.Resolution);
            var primal = dual.Primal;
            
            var vertexIndex = dual.GetCellByVertex(vertex).Index;

            if (gridMode == PlanetMeshSettings.GridMode.Mollweide) {
                var position = dual.Cells[vertexIndex].Centre;

                var projectedPosition = Mollweide.Project(position, new() {
                    CentralMeridianOffset = centralMeridianOffset * Double3.Deg2Rad
                });

                if (!settings.DrawVertex) {
                    Handles.color = Color.black;
                    Handles.DrawSolidDisc(projectedPosition * radius, Vector3.back, radius * 0.01f * 1f);
                } else {
                    HandlesHelper.DrawLabel(projectedPosition * radius, $"V{vertexIndex}\nR{vertex.Resolution}:F{vertex.Face}\n({vertex.i},{vertex.j},{vertex.k})", new() { });
                }
            } else {
                HandlesHelper.DrawVertex(radius, vertex, new HandlesHelper.VertexOptions {
                    ShowText = settings.DrawVertex,
                    ShowVertex = !settings.DrawVertex,
                    Style = new HandlesHelper.Style { Color = Color.black, FontStyle = FontStyle.Bold }
                });
            }

            if (settings.DrawFace) HandlesHelper.DrawFace(radius, vertex.Face, Color.Lerp(Color.gray, Color.black, 0.4f));
            if (settings.DrawDualCell) {
                if (gridMode == PlanetMeshSettings.GridMode.Mollweide)
                    HandlesHelper.DrawHexagonMollweide(radius, centralMeridianOffset, vertex);
                else
                    HandlesHelper.DrawHexagon(radius, vertex, new HandlesHelper.HexagonOptions { ShowVertices = true });
            }
            if (settings._drawCellVertices) {
                var anchorPosition = primal.GetCartesian(vertex);

                var cell = dual.GetCellByVertex(vertex);
                var boundary = dual.Cells[cell.Index].Boundary;
                
                for (int i = 0; i < boundary.Count; i++) {
                    var centriod = boundary[i];
                    var position = Double3.LerpUnclamped(anchorPosition, centriod, 1.5);
                    
                    HandlesHelper.DrawLabel(
                        position.ToVector3() * radius, 
                        $"#{i}",
                        new HandlesHelper.Style() {
                            Size = 13,
                            Color = HandlesHelper.COLORS[i % HandlesHelper.COLORS.Length]
                        }
                    );
                }
            }

            if (settings.DrawNeighbourhood)
                HandlesHelper.DrawVertexNeighbourhood(radius, vertex);

            if (settings.DrawRegionBoundary || settings.DrawGrowthNeighbours) {
                int? seed = settings.Seed == -1 ? null : settings.Seed;
                var spec = CellRegionSpec.Growth(vertex, settings.GrowthRadius, settings.GrowthRandomness, seed);
                HashSet<int> region = spec.BuildRegion(dual);

                if (settings._drawGrowthLabels) {
                    foreach (int cellIndex in region) {
                        if (vertexIndex == cellIndex) continue;

                        // DrawCellBoundary(dual, cellIndex, radius, Color.cyan);
                        var neighbour = dual.Cells[cellIndex].Vertex;
                        HandlesHelper.DrawVertexLabel(radius, neighbour, new() {
                            Style = new() { Color = Color.black }
                        });
                    }
                }

                if (settings.DrawRegionBoundary) {
                    var collection = new CellCollection(dual, region);
                    collection.Boundary = collection.TraceBoundary(true);
                    var contour = collection.TraceContour(true);
                    
                    if (contour.Count > 1) {
                        Handles.color = Color.black;
                        for (int i = 0; i < contour.Count; i++) {
                            var a = contour[i].Position.ToVector3() * radius;
                            var b = contour[(i + 1) % contour.Count].Position.ToVector3() * radius;
                            Handles.DrawLine(a, b);
                        }
                    }
                }

                if (settings.DrawGrowthNeighbours) {
                    var neighbours = new HashSet<int>();
                    foreach (int cellIndex in region) {
                        var cellNeighbours = dual.Neighbourhood[cellIndex];
                        if (cellNeighbours == null) continue;
                        foreach (int n in cellNeighbours) neighbours.Add(n);
                    }
                    neighbours.ExceptWith(region);

                    foreach (int cellIndex in neighbours) {
                        // DrawCellBoundary(dual, cellIndex, radius, Color.yellow);
                        
                        var neighbour = dual.Cells[cellIndex].Vertex;
                        HandlesHelper.DrawVertexLabel(radius, neighbour, new () {
                            Style = new() { Color = Color.blue }
                        });
                    }
                }
            }
        }

        static void DrawCellBoundary(Dual dual, int cellIndex, float radius, Color color) {
            var cell = dual.GetCell(cellIndex);
            if (cell == null || cell.Boundary == null || cell.Boundary.Count == 0) return;

            Handles.color = color;
            for (int i = 0; i < cell.Boundary.Count; i++) {
                var a = cell.Boundary[i].ToVector3() * radius;
                var b = cell.Boundary[(i + 1) % cell.Boundary.Count].ToVector3() * radius;
                Handles.DrawLine(a, b);
            }
        }

        /// <summary>
        /// Draws an on-screen help box in the Scene view when input is invalid.
        /// </summary>
        static void DrawSceneError(string message) {
            if (string.IsNullOrEmpty(message)) return;

            Handles.BeginGUI();
            var rect = new Rect(12f, 12f, 380f, 42f);
            EditorGUI.HelpBox(rect, message, MessageType.Warning);
            Handles.EndGUI();
        }
        #endregion

        #region Helpers
        /// <summary>
        /// Gets the active settings, loading or creating a default asset if needed.
        /// </summary>
        static TopologyDebugSettings GetSettings() {
            if (_settings != null) return _settings;
            _settings = TopologyDebugSettings.LoadOrCreate();
            return _settings;
        }
        #endregion
    }
    #endregion
}
