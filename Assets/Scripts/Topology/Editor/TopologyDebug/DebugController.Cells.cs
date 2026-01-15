using System;
using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using UnityEditor;
using UnityEngine;
using Builder = Basanos.Topology.Runtime.DualSubdividedIcosahedron.Builder;

namespace Basanos.Topology.Editor.TopologyDebug {
    /// <summary>
    /// DebugController partial: Cell and topology drawing.
    /// </summary>
    public static partial class DebugController {
        
        static void DrawAllCells(SceneView sceneView, DebugSettings settings, Vertex _vertex) {
            var radius = settings.Radius;
            var planetSettings = PlanetSettings.GetInstance();
            var gridMode = settings.GridMode;
            var centralMeridianOffset = planetSettings.GetCentralMeridianOffset();
            
            var dual = Builder.GetOrBuild(_vertex.Resolution);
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
            
            if (settings.DrawCellVertices) {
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

            if (settings.DrawRegionBoundary || settings.DrawGrowthNeighbours || settings.DrawRegionCellsContour) {
                int? seed = settings.Seed == -1 ? null : settings.Seed;
                var spec = CellRegionSpec.Growth(vertex, settings.GrowthRadius, settings.GrowthRandomness, seed);
                HashSet<int> region = spec.BuildRegion(dual);

                if (settings.DrawGrowthLabels) {
                    foreach (int cellIndex in region) {
                        if (vertexIndex == cellIndex) continue;

                        var neighbour = dual.Cells[cellIndex].Vertex;
                        HandlesHelper.DrawVertexLabel(radius, neighbour, new() {
                            Style = new() { Color = Color.black }
                        });
                    }
                }

                // Desired visual distance on the sphere surface (in Unity units)
                double desiredVisualDistance = radius * 0.01;
                double desiredArcLength = desiredVisualDistance / radius;
                
                if (settings.DrawRegionBoundary) {
                    var collection = new CellCollection(dual, region);
                    collection.Boundary = collection.TraceBoundary(true);
                    var contour = collection._TraceContour(true, -1);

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

                if (settings.DrawRegionCellsContour) {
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
                            var sb = Double3.SlerpUnclamped(cb, centre, tb);

                            Handles.DrawLine(sa.ToVector3() * radius, sb.ToVector3() * radius);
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
    }
}
