using System;
using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using UnityEditor;
using UnityEngine;

namespace Basanos.Topology.Editor.TopologyDebug {
    /// <summary>
    /// Draws topology debug visuals in the Scene view for both edit and play mode.
    /// </summary>
    [InitializeOnLoad]
    public static class DebugController {
        static TopologyDebugSettings _settings;
        static bool _subscribed;
        static string _lastError;
        static Feature _selectedFeature;
        static InteractionController _interactionController;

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
            EditorApplication.delayCall += SubscribeToInteraction;
            _subscribed = true;
        }
        
        static void SubscribeToInteraction() {
            if (_interactionController != null) return;
            _interactionController = UnityEngine.Object.FindFirstObjectByType<InteractionController>();
            if (_interactionController != null) {
                _interactionController.SelectedFeatureChanged += OnSelectedFeatureChanged;
                _selectedFeature = _interactionController.SelectedFeature;
            }
        }
        
        static void OnSelectedFeatureChanged(Feature feature) {
            _selectedFeature = feature;
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Handles Scene view rendering and dispatches handle drawing.
        /// </summary>
        static void HandleSceneGUI(SceneView sceneView) {
            var settings = GetSettings();
            if (settings == null || !settings.Enabled) return;
            if (Event.current.type != EventType.Repaint) return;

            if (settings.TryGetVertex(out Vertex vertex, out string error)) {
                _lastError = null;
                DrawAllCells(sceneView, settings, vertex);
            } else {
                 DrawSceneError(error);
                 _lastError = error;
            }

            DrawAllFeatures(sceneView, settings, vertex);
        }
        #endregion

        #region Cells
        
        /// <summary>
        /// Draws all requested overlays.
        /// </summary>
        static void DrawAllCells(SceneView sceneView, TopologyDebugSettings settings, Vertex _vertex) {
            var radius = settings.Radius;
            var planetSettings = PlanetSettings.GetInstance();
            var gridMode = settings.GridMode;
            var centralMeridianOffset = planetSettings.GetCentralMeridianOffset();
            
            var dual = DualSubdividedIcosahedron.Builder.GetOrBuild(_vertex.Resolution);
            var primal = dual.Primal;
            
            var vertexIndex = dual.GetCellByVertex(_vertex).Index;
            var vertex = dual.Cells[vertexIndex].Vertex;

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

            if (settings.DrawNeighbourhood) {
                HandlesHelper.DrawVertexNeighbourhood(radius, vertex);
            }

            if (settings.DrawRegionBoundary || settings.DrawGrowthNeighbours || settings._drawRegionCellsContour) {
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

                // Desired visual distance on the sphere surface (in Unity units)
                double desiredVisualDistance = radius * 0.01; // 1% of sphere radius
                double desiredArcLength = desiredVisualDistance / radius; // Convert to arc length in radians on the unit sphere
                
                if (settings.DrawRegionBoundary) {
                    var collection = new CellCollection(dual, region);
                    collection.Boundary = collection.TraceBoundary(true);
                    var contour = collection._TraceContour(true, -1);

                    // 3. Draw edges
                    for (int i = 0; i < contour.Count; i++) {
                        var a = contour[i];
                        var b = contour[(i + 1) % contour.Count];
                        
                        Handles.color = Color.black;
                        Handles.DrawLine(a.Centroid.ToVector3() * radius, b.Centroid.ToVector3() * radius);

                        double arcDistanceA = Math.Acos(Math.Clamp(Double3.Dot(a.Centroid, a.Offset), -1.0, 1.0));
                        double ta = desiredArcLength / arcDistanceA;
                        var sa = Double3.SlerpUnclamped(a.Centroid, a.Offset, Math.Clamp(ta, 0, 1));
                        
                        double arcDistanceB = Math.Acos(Math.Clamp(Double3.Dot(b.Centroid, b.Offset), -1.0, 1.0));
                        double tb = desiredArcLength / arcDistanceB;
                        var sb = Double3.SlerpUnclamped(b.Centroid, b.Offset, Math.Clamp(tb, 0, 1));
                        
                        Handles.color = Color.white;
                        Handles.DrawLine(sa.ToVector3() * radius, sb.ToVector3() * radius);
                    }
                }

                if (settings._drawRegionCellsContour) {
                    foreach (var cellIndex in region) {
                        var centre = dual.Cells[cellIndex].Centre;
                        
                        Handles.color = Color.black;
                        
                        var boundary = dual.Cells[cellIndex].Boundary;
                        for (int i = 0; i < boundary.Count; i++) {
                            var ca = boundary[i];
                            var cb = boundary[(i + 1) % boundary.Count];
                            
                            double arcDistanceA = Math.Acos(Math.Clamp(Double3.Dot(ca, centre), -1.0, 1.0));
                            double ta = Math.Clamp(desiredArcLength / arcDistanceA, 0, 1);
                            var sa = Double3.SlerpUnclamped(ca, centre, ta);
                        
                            double arcDistanceB = Math.Acos(Math.Clamp(Double3.Dot(cb, centre), -1.0, 1.0));
                            double tb = Math.Clamp(desiredArcLength / arcDistanceB, 0, 1);
                            var sb = Double3.SlerpUnclamped(cb, centre, tb);;

                            // Handles.DrawSolidDisc(sa.ToVector3() * radius, sa.ToVector3(), radius * 0.00125f);
                            Handles.DrawLine(sa.ToVector3() * radius, sb.ToVector3() * radius);
                        }

                        // Handles.DrawSolidDisc(centre.ToVector3() * radius, centre.ToVector3(), radius * 0.0025f);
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

        #endregion

        #region Features

        static void DrawAllFeatures(SceneView sceneView, TopologyDebugSettings settings, Vertex _vertex) {
            // Attempt to connect to InteractionController if not yet subscribed
            if (_interactionController == null) {
                SubscribeToInteraction();
            }
            
            if (_selectedFeature == null) return;
            
            if (settings.DrawFeatureVertices) DrawFeatureVertices(_selectedFeature, settings.Radius);
            if (settings._drawFeatureCells) DrawFeatureCells(_selectedFeature, settings.Radius);
        }

        static void DrawFeatureVertices(Feature selectedFeature, float radius) {
            // Access SphericalPolygons directly since Feature is now accessible
            var polygons = selectedFeature.SphericalPolygons;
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

        static void DrawFeatureCells(Feature selectedFeature, float radius) {
            if (selectedFeature == null || !selectedFeature.HasGeometry) return;
            if (selectedFeature.SphericalPolygons == null || selectedFeature.SphericalPolygons.Count == 0) return;
            
            // Get current resolution from settings
            var settings = GetSettings();
            if (settings == null) return;
            
            int resolution = settings.Resolution;
            var dual = DualSubdividedIcosahedron.Builder.GetOrBuild(resolution);
            
            // Build cell collection from feature polygons
            var cellCollection = selectedFeature.BuildCellCollection(resolution);
            if (cellCollection == null || cellCollection.Set.Count == 0) return;
            
            // Draw solid disc at each cell's centre
            Handles.color = selectedFeature.VisualColor;
            foreach (int cellIndex in cellCollection.Set) {
                var centre = dual.Cells[cellIndex].Centre;
                Vector3 pos = centre.ToVector3() * radius;
                Handles.DrawSolidDisc(pos, pos.normalized, radius * 0.005f);
            }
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
    }
}
