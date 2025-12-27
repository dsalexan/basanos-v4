using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Icosahedron;
using Basanos.Topology.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Spherical;
using JetBrains.Annotations;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Topology.Editor {
    
    public static class HandlesHelper {
        public struct Style {
            public Color? Color;
            public int? Size;
            public FontStyle? FontStyle;
            public TextAnchor? Alignment;
        }
        
        public static readonly Color[] COLORS = new[] {
            Color.red,
            Color.green,
            Color.blue,
            Color.cyan,
            Color.magenta,
            Color.yellow,
        };

        #region Labels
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
        #endregion
        
        #region Polygons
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
                
                if (showVertices) Handles.DrawSolidDisc(A * radius, Vector3.back, radius * 0.0125f);
            }
        }
        #endregion
        
        #region Vertices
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
            var primal = SubdividedIcosahedron.Builder.GetOrBuild(vertex.Resolution);
            var position = (primal.GetCartesian(vertex) * radius).ToVector3();
            var transformedPosition = options?.Transform?.Invoke(position) ?? position;

            var vertexIndex = primal.GetVertexIndex(vertex.Face, vertex.i, vertex.j);

            DrawLabel(
                transformedPosition, 
                $"V{vertexIndex}\nF{vertex.Face} ({vertex.i}, {vertex.j}){options?.Text ?? ""}",
                options?.Style
            );
        }

        /// <summary>
        /// Draw vertex (both point marker and info label)
        /// </summary>
        public static void DrawVertex(float radius, Vertex vertex, VertexOptions? options = null) {
            bool showText = options?.ShowText ?? true;
            bool showVertex = options?.ShowVertex ?? false;
            float size = options?.Size ?? 1f;
            
            var primal = SubdividedIcosahedron.Builder.GetOrBuild(vertex.Resolution);
            var vertexIndex = primal.GetVertexIndex(vertex.Face, vertex.i, vertex.j);
            
            Vector3 position = (primal.GetCartesian(vertex) * radius).ToVector3();
            
            Handles.color = options?.Style?.Color ?? Handles.color;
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
            var primal = SubdividedIcosahedron.Builder.GetOrBuild(vertex.Resolution);
            var offsets = primal.GetNeighbourhoodOffsets(vertex);
            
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
        #endregion
        
        #region Edges
        /// <summary>
        /// Draw edge from an anchor and two offsets
        /// </summary>
        public static void DrawOffsetEdge(float radius, Vertex anchor, int2 A, int2 B) {
            var primal = SubdividedIcosahedron.Builder.GetOrBuild(anchor.Resolution);
            
            var aVertex = anchor.Offset(A);
            var bVertex = anchor.Offset(B);
            
            var aPosition = primal.GetCartesian(aVertex) * radius;
            var bPosition = primal.GetCartesian(bVertex) * radius;
            
            Handles.DrawLine(aPosition.ToVector3(), bPosition.ToVector3());
        }
        #endregion
        
        #region Triangles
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
            var primal = SubdividedIcosahedron.Builder.GetOrBuild(anchor.Resolution);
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
                var triangleVertices = vertices.ConvertAll(v => primal.GetCartesian(v));
                var trianglePositions = triangleVertices.ConvertAll(v => (v * radius).ToVector3());
                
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
        #endregion
        
        #region Hexagons
        public struct HexagonOptions {
            public bool? ShowVertices;
            public Color? Color;
        }
        
        public static void DrawHexagon(float radius, Vertex anchor, HexagonOptions? options = null) {
            bool showVertices = options?.ShowVertices ?? false;
            Color? color = options?.Color ?? null;
            
            var dual = DualSubdividedIcosahedron.Builder.GetOrBuild(anchor.Resolution);
            var primal = dual.Primal;
            
            // var neighbourhood = dual.GetNeighbourhood(anchor);
            // var positions = neighbourhood.ConvertAll(v => primal.GetCartesian(v));
            // var centroids = positions.Select((position, index) => {
            //     var next = positions[(index + 1) % positions.Count];
            //     return ((position + next + anchorPosition) / 3d).normalized;
            // }).ToList();

            var cell = dual.GetCellByVertex(anchor);
            var boundary = dual.Cells[cell.Index].Boundary;
            
            for (int i = 0; i < boundary.Count; i++) {
                var nextI = (i + 1) % boundary.Count;
                
                Handles.color = color ?? COLORS[i];
                
                if (showVertices) Handles.DrawSolidDisc(boundary[i].ToVector3() * radius, Vector3.back, radius * 0.0125f);
                Handles.DrawLine(boundary[i].ToVector3() * radius, boundary[nextI].ToVector3() * radius);
            }
        }
        #endregion
        
        #region Faces
        /// <summary>
        /// Draws the boundary edges and vertices of a triangle.
        /// </summary>
        public static void DrawFace(float radius, int faceID, Color? inputColor = null) {
            Face face = Icosahedron.Icosahedron.Faces[faceID];
            
            var centre = (face.Centre * radius).ToVector3();
            DrawLabel(centre, $"F{faceID}", new () {
                Color = inputColor ?? Color.black,
            });
            
            for (int i = 0; i < 3; i++) {
                var nextI = (i + 1) % 3;
                
                var current = (face[i] * radius).ToVector3();
                var next = (face[nextI] * radius).ToVector3();
                
                Handles.color = inputColor ?? Color.Lerp(COLORS[i], Color.black, 0.66f);
                
                Vector3 offsetVector = Vector3.LerpUnclamped(centre, current, 1f);
                Vector3 offsetNext = Vector3.LerpUnclamped(centre, next, 1f);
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
        #endregion
        
        #region Mollweide
        
        public static void DrawHexagonMollweide(float radius, double centralMeridianOffsetDegrees, Vertex anchor) {
            // Get central meridian offset from state (negative to shift center eastward)
            var dual = DualSubdividedIcosahedron.Builder.GetOrBuild(anchor.Resolution);
            var primal = dual.Primal;
            
            // var centre = primal.GetCartesian(anchor);
            // var boundary = dual.GetBoundary(anchor);
            var cell = dual.GetCellByVertex(anchor);
            var centre = dual.Cells[cell.Index].Centre;
            var boundary = dual.Cells[cell.Index].Boundary;
            
            // 1. Offset central medirian
            var offsetCentre = centralMeridianOffsetDegrees == 0 ? centre : Mollweide.RotateAroundY(centre, -centralMeridianOffsetDegrees);
            var offsetBoundary = centralMeridianOffsetDegrees == 0 ? boundary : boundary.ConvertAll(position => Mollweide.RotateAroundY(position, -centralMeridianOffsetDegrees));

            // 2. Check if it crosses the antimeridian
            var isLoop = Sphere.SplitShape(offsetBoundary, out var seams, out var shapes);

            // (draw seam AT ORTHOGRAPHIC just to make sure it is creating the seams in the correct place)
            for (int i = 0; i < seams.Count; i++) {
                var seam = seams[i];
                Handles.color = Color.Lerp(COLORS[i % COLORS.Length], Color.white, 0.75f);
                Handles.DrawSolidDisc(seam.ToVector3() * radius, Vector3.back, radius * 0.005f);
            }
            
            for (int s = 0; s < shapes.Count; s++) {
                var shape = shapes[s];

                var cartesian = shape.Select(point => point.IsSeam ? seams[point.Index] : offsetBoundary[point.Index]);
                var geographic = Geographic.ProjectPolyline(cartesian);
                    
                // Project geographic coordinates
                for (int index = 0; index < geographic.Count; index++) {
                    var entry = shape[index];
                    
                    var A = geographic[index];
                    var B = geographic[(index + 1) % geographic.Count];

                    var projectedA = Mollweide.Project(A.latitude, A.longitude);
                    var projectedB = Mollweide.Project(B.latitude, B.longitude);

                    // Handles.color = i == 0 ? Color.black : i < 0 ? Color.white : COLOkRS[i-1];
                    Handles.color = entry.IsSeam ? Color.Lerp(COLORS[entry.Index % COLORS.Length], Color.white, 0.75f) : COLORS[entry.Index % COLORS.Length];
                    Handles.DrawSolidDisc(projectedA * radius, Vector3.back, radius * 0.0125f);

                    // Handles.color = Color.Lerp(COLORS[index % list.Count], Color.black, 0.4f);
                    Handles.color = COLORS[index % COLORS.Length];
                    Handles.DrawLine(projectedA * radius, projectedB * radius);
                }
            }
            
            var vertexIndex = primal.GetVertexIndex(anchor.Face, anchor.i, anchor.j);
            Vector3 position = (primal.GetCartesian(anchor) * radius).ToVector3();
            DrawLabel(position, $"V{vertexIndex}\nR{anchor.Resolution}:F{anchor.Face}\n({anchor.i},{anchor.j},{anchor.k})", new () { });
        }
        
        #endregion
    }
}
