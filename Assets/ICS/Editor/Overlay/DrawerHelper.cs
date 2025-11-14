using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Projection;
using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.Sphere;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using JetBrains.Annotations;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.VirtualTexturing;

namespace Basanos.ICS.Editor.Overlay {
    public static class DrawerHelper {
        public struct Style {
            public Color? Color;
            public int? Size;
            public FontStyle? FontStyle;
            public TextAnchor? Alignment;
        }
        
        private static readonly Color[] COLORS = new[] {
            Color.red,
            Color.green,
            Color.blue,
            Color.cyan,
            Color.magenta,
            Color.yellow,
        };

        public static void DrawLabel(Vector3 position, string text, Style? style = null) {
            Color color = style?.Color ?? Handles.color;
            int fontSize = style?.Size ?? 9;
            FontStyle fontStyle = style?.FontStyle ?? FontStyle.Normal;
            TextAnchor alignment = style?.Alignment ?? TextAnchor.MiddleCenter;
            
            Handles.Label(
                position,
                text,
                new GUIStyle(GUI.skin.label) {
                    normal = { textColor = color },
                    fontSize = fontSize,
                    fontStyle = fontStyle,
                    alignment = alignment
                }
            );
        }
        
        
        // ============================================================================================================
        // POLYGONS
        // ============================================================================================================

        public struct PolygonOptions {
            public float? Darkness;
            public bool? ShowVertices;
        }

        public static void DrawPolygon(float radius, List<Vector2> polygon, PolygonOptions? options = null) {
            float darkness = options?.Darkness ?? 0;
            bool showVertices = options?.ShowVertices ?? false;
            
            for (int i = 0; i < polygon.Count; i++) {
                var j = (i + 1) % polygon.Count;
            
                var A = polygon[i];
                var B = polygon[j];
            
                Handles.color = darkness > 0 ? Color.Lerp(COLORS[i], Color.black, 0.4f) : COLORS[i];
                Handles.DrawLine(A * radius, B * radius);
                
                if (showVertices) Handles.DrawSolidDisc(A * radius, Vector3.back, radius * 0.03f);
            }
        }
        
        // ============================================================================================================
        // VERTICES
        // ============================================================================================================

        public struct VertexOptions {
            public bool? ShowText;
            public bool? ShowVertex;
            public Style? Style;
            public float? Size;
            [CanBeNull] public string Text;
            [CanBeNull] public string AppendText;
            [CanBeNull] public Func<Vector3, Vector3> Transform;
        }
        
        /// <summary>
        /// Draw vertex label at vertex position
        /// </summary>
        public static void DrawVertexLabel(float radius, Vertex vertex, VertexOptions? options = null) {
            var position = (SubdividedIcosahedron.GetCartesianSafe(vertex) * radius).ToVector3();
            var transformedPosition = options?.Transform?.Invoke(position) ?? position;

            var mesh = SubdividedIcosahedronBuilder.GetOrBuild(vertex.Resolution);
            var vertexIndex = mesh.GetVertexIndex(vertex.Face, vertex.i, vertex.j);

            DrawLabel(
                transformedPosition, 
                $"V{vertexIndex}\nF{vertex.Face} ({vertex.i}, {vertex.j}){options?.Text ?? ""}"
            );
        }

        /// <summary>
        /// Draw vertex (both point marker and info label)
        /// </summary>
        public static void DrawVertex(float radius, Vertex vertex, VertexOptions? options = null) {
            bool showText = options?.ShowText ?? true;
            bool showVertex = options?.ShowVertex ?? false;
            float size = options?.Size ?? 1f;
            
            var mesh = SubdividedIcosahedronBuilder.GetOrBuild(vertex.Resolution);
            var vertexIndex = mesh.GetVertexIndex(vertex.Face, vertex.i, vertex.j);
            
            Vector3 position = (SubdividedIcosahedron.GetCartesianSafe(vertex) * radius).ToVector3();
            
            Handles.color = options?.Style?.Color ?? Color.black;
            if (showVertex) Handles.DrawSolidDisc(position, (position - Vector3.zero).normalized, radius * 0.01f * size);

            if (showText) {
                string baseText = options?.Text ?? $"V{vertexIndex}\nR{vertex.Resolution}:F{vertex.Face}\n({vertex.i},{vertex.j},{vertex.k})";
                string text = $"{baseText}{options?.AppendText ?? ""}";
                DrawLabel(position, text, new() {
                    Color = options?.Style?.Color ?? Color.black,
                    Size = options?.Style?.Size ?? 9,
                    FontStyle = options?.Style?.FontStyle ?? FontStyle.Normal,
                    Alignment = options?.Style?.Alignment ?? TextAnchor.MiddleCenter,
                });
            }
        }

        /// <summary>
        /// Draw all vertex neighbours
        /// </summary>
        public static void DrawVertexNeighbourhood(float radius, Vertex vertex, VertexOptions? options = null) {
            var offsets = SubdividedIcosahedron.GetNeighbourhoodOffsets(vertex);
            
            for (int index = 0; index < offsets.Count; index++) {
                var offset = offsets[index];
                var neighbour = vertex.Offset(offset);
                DrawVertexLabel(radius, neighbour, new VertexOptions {
                    Text = $"\n({offset.x}, {offset.y})",
                    Style = new() {
                        Color = COLORS[index]
                    }
                });
            }
        }
        
        // ============================================================================================================
        // EDGES
        // ============================================================================================================

        /// <summary>
        /// Draw edge from an anchor and two offsets
        /// </summary>
        public static void DrawOffsetEdge(float radius, Vertex anchor, int2 A, int2 B) {
            var aVertex = anchor.Offset(A);
            var bVertex = anchor.Offset(B);
            
            var aPosition = SubdividedIcosahedron.GetCartesianSafe(aVertex) * radius;
            var bPosition = SubdividedIcosahedron.GetCartesianSafe(bVertex) * radius;
            
            Handles.DrawLine(aPosition.ToVector3(), bPosition.ToVector3());
        }
        
        // ============================================================================================================
        // TRIANGLES
        // ============================================================================================================

        /// <summary>
        /// Draw triangle expressed by anchor vertex and orientation
        /// </summary>
        public static void DrawTriangle(float radius, Vertex anchor, byte orientation) {
            var offsets = Triangle.GetOffsets(orientation);
            
            for (int index = 0; index < offsets.Length; index++) {
                int nextIndex = (index + 1) % offsets.Length;
                
                var offset = offsets[index];
                var vertex = anchor.Offset(offset);
                
                Handles.color = COLORS[index];
                DrawVertexLabel(radius, vertex, new () {
                    Text = $"\n({offset.x}, {offset.y})\n#{index}",
                });

                DrawOffsetEdge(radius, anchor, offsets[index], offsets[nextIndex]);
            }
        }

        /// <summary>
        /// Draw all three neighbouring triangles to a anchor triangle (expressed by vertex/orientation)
        /// </summary>
        public static void DrawTriangleNeighbourhood(float radius, Vertex anchor, byte orientation, VertexOptions? options = null) {
            var triangle = new Triangle(anchor.Resolution, anchor.Face, anchor.i, anchor.j, orientation);
            
            var neighbourhoodOffsets = triangle.GetNeighbours();
            for (int i = 0; i < neighbourhoodOffsets.Count; i++) {
                Handles.color = COLORS[i];
                
                var neighbourOffset = neighbourhoodOffsets[i];
                
                // DrawVertex(radius, anchor.Offset(neighbourOffset.xy), new () {
                //     Text = $"\n({neighbourOffset.x}, {neighbourOffset.y}){neighbourOffset.z}"
                // });
                
                var triangleOffsets = Triangle.GetOffsets(neighbourOffset.z).ToList();
                var offsets = triangleOffsets.ConvertAll(offset => neighbourOffset.xy + offset);
                var vertices = offsets.ConvertAll(offset => anchor.Offset(offset));
                var triangleVertices = vertices.ConvertAll(SubdividedIcosahedron.GetCartesianSafe);
                var trianglePositions = triangleVertices.ConvertAll(vertex => (vertex * radius).ToVector3());
                
                Vector3 centre  = (trianglePositions[0] + trianglePositions[1] + trianglePositions[2]) / 3f;
                Vector3 transform(Vector3 position) => Vector3.Lerp(centre, position, 0.75f);
                
                for (int index = 0; index < triangleOffsets.Count; index++) {
                    var offset = triangleOffsets[index];
                    var vertex = vertices[index];
                    
                    var current = trianglePositions[index];
                    var next = trianglePositions[(index + 1) % triangleOffsets.Count];

                    DrawVertexLabel(radius, vertex, new () {
                        Text = $"\n({neighbourOffset.x}, {neighbourOffset.y}){neighbourOffset.z}\n({offset.x}, {offset.y})",
                        Transform = transform
                    });
                    
                    Handles.DrawLine(transform(current), transform(next));
                }
            }
        }
        
        // ============================================================================================================
        // HEXAGONS
        // ============================================================================================================

        public struct HexagonOptions {
            public bool? ShowVertices;
            public Color? Color;
        }
        
        public static void DrawHexagon(float radius, Vertex anchor, HexagonOptions? options = null) {
            bool showVertices = options?.ShowVertices ?? false;
            Color? color = options?.Color ?? null; 
            
            var anchorPosition = SubdividedIcosahedron.GetCartesianSafe(anchor);
            
            var neighbourhood = SubdividedIcosahedron.GetNeighbourhood(anchor);
            var positions = neighbourhood.ConvertAll(SubdividedIcosahedron.GetCartesianSafe);
            var centroids = positions.Select((position, index) => {
                var next = positions[(index + 1) % positions.Count];
                return ((position + next + anchorPosition) / 3d).normalized;
            }).ToList();

            var boundary = DualSubdividedIcosahedron.GetBoundary(anchor);
            
            for (int i = 0; i < boundary.Count; i++) {
                var nextI = (i + 1) % boundary.Count;
                
                Handles.color = color ?? COLORS[i];
                
                if (showVertices) Handles.DrawSolidDisc(boundary[i].ToVector3() * radius, Vector3.back, radius * 0.01f);
                Handles.DrawLine(boundary[i].ToVector3() * radius, boundary[nextI].ToVector3() * radius);
            }
        }
        
        // ============================================================================================================
        // FACES
        // ============================================================================================================
        
        /// <summary>
        /// Draws the boundary edges and vertices of a triangle.
        /// </summary>
        public static void DrawFace(float radius, int faceID, Color? inputColor = null) {
            Face face = Icosahedron.Faces[faceID];
            
            var centre = (face.Centre * radius).ToVector3();
            DrawLabel(centre, $"F{faceID}", new () {
                Color = inputColor ?? Color.black,
            });
            
            for (int i = 0; i < 3; i++) {
                var nextI = (i + 1) % 3;
                
                var current = (face[i] * radius).ToVector3();
                var next = (face[nextI] * radius).ToVector3();
                
                Handles.color = inputColor ?? Color.Lerp(COLORS[i], Color.black, 0.66f);
                
                Vector3 offsetVector = Vector3.LerpUnclamped(centre, current, 0.8f);
                Vector3 offsetNext = Vector3.LerpUnclamped(centre, next, 0.8f);
                Handles.DrawLine(offsetVector, offsetNext);
                
                // Offset label slightly outward from sphere surface
                var letter = (new string[] { "A\n(N, 0)", "B\n(0, N)", "C\n(0, 0)" })[i];
                Vector3 labelPosition = Vector3.LerpUnclamped(centre, current, 0.6f);
                DrawLabel(labelPosition, letter);
                
                // Offset edge label away from face center
                var axis = (new string[] { "(i + j) = N", "i = 0", "j = 0" })[i];
                Vector3 edgeMidpoint = Vector3.Lerp(current, next, 0.5f);
                Vector3 edgePosition = Vector3.LerpUnclamped(centre, edgeMidpoint, 0.8f);
                DrawLabel(edgePosition, $"F{face.N(i)}\nN{i}\n{axis}");
            }
        }
        
        // ============================================================================================================
        // 3D ORTHOGRAPHIC
        // ============================================================================================================

        public struct CircleOptions {
            public Color? Color;
            public int? Segments;
        }
        
        public static void DrawSemiCircle(float radius, Double3 posA, Double3 posB, CircleOptions? options = null) {
            int segments = options?.Segments ?? 64;
            Color color = options?.Color ?? Handles.color;
            
            Handles.color = color;
            for (int k = 0; k < segments; k++) {
                double t1 = (double)k / segments;
                double t2 = (double)(k + 1) / segments;
                
                var p1 = Double3.Slerp(posA, posB, t1);
                var p2 = Double3.Slerp(posA, posB, t2);
                
                Handles.DrawLine(p1.ToVector3() * radius, p2.ToVector3() * radius);
            }
        }
        
        // ============================================================================================================
        // MOLLWEIDE
        // ============================================================================================================

        public static void DrawHexagonMollweide(float radius, double centralMeridianOffset, Vertex anchor) {
            // Get central meridian offset from state (negative to shift center eastward)
            
            var originalCentre = SubdividedIcosahedron.GetCartesianSafe(anchor);
            var originalBoundary = DualSubdividedIcosahedron.GetBoundary(anchor);
            var centre = MollweideProjection.RotateAroundY(originalCentre, -centralMeridianOffset);
            var boundary = originalBoundary.ConvertAll(position => MollweideProjection.RotateAroundY(position, -centralMeridianOffset));
            
            bool crossesAntimeridian = MollweideProjection.AntimeridianCrossing.CrossesAntimeridian(boundary, out var crossingData);

            if (!crossesAntimeridian) {
                DrawPolygon(radius, MollweideProjection.ProjectSimplePolygon(boundary), new (){ ShowVertices = true });
                return;
            }
            
            var (left, right, seams) = MollweideProjection.AntimeridianCrossing.SplitPolygonAtAntimeridian(boundary, crossingData);

            foreach (var seam in seams) {
                Handles.color = Color.white;
                Handles.DrawSolidDisc(seam.ToVector3() * radius, Vector3.back, radius * 0.02f);
            }
            
            Double3 GetPosition(int index) => index == 0 ? centre : index < 0 ? seams[(index * -1) - 1] : boundary[index - 1];
            Vector2 Project(Double3 A, double quadrant) {
                bool isOnSeam = Sphere.IsOnAntimeridian(A, 1e-9);
                return isOnSeam ? MollweideProjection.Project(A, quadrant) : MollweideProjection.Project(A);
            }
            
            var lists = new[] { left, right };
            
            for (int l = 0; l < 2; l++) {
                // if (l != 0) continue;
                
                var list = lists[l];
                double quadrant = l == 1 ? Math.PI : -Math.PI;
                
                for (int index = 0; index < list.Count; index++) {
                    int previousI = list[(index + list.Count - 1) % list.Count];
                    int i = list[index];
                    int j = list[(index + 1) % list.Count];

                    var A = GetPosition(i);
                    var B = GetPosition(j);

                    var projectedA = Project(A, quadrant);
                    var projectedB = Project(B, quadrant);

                    Handles.color = i == 0 ? Color.black : i < 0 ? Color.white : COLORS[i-1];
                    Handles.DrawSolidDisc(projectedA * radius, Vector3.back, radius * 0.03f);

                    Handles.color = Color.Lerp(COLORS[index % list.Count], Color.black, 0.4f);
                    Handles.DrawLine(projectedA * radius, projectedB * radius);
                }
            }
            
            var mesh = SubdividedIcosahedronBuilder.GetOrBuild(anchor.Resolution);
            var vertexIndex = mesh.GetVertexIndex(anchor.Face, anchor.i, anchor.j);
            
            Vector3 position = (SubdividedIcosahedron.GetCartesianSafe(anchor) * radius).ToVector3();
            
            DrawLabel(position, $"V{vertexIndex}\nR{anchor.Resolution}:F{anchor.Face}\n({anchor.i},{anchor.j},{anchor.k})", new () { });
        }
    }
}
