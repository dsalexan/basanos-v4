using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.Projection;
using Basanos.ICS.Runtime.Shared;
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
        // VERTICES
        // ============================================================================================================

        public struct VertexOptions {
            public Style? Style;
            [CanBeNull] public string Text;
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
            Vector3 position = (SubdividedIcosahedron.GetCartesianSafe(vertex) * radius).ToVector3();
            
            Handles.color = options?.Style?.Color ?? Color.black;
            Handles.DrawSolidDisc(position, (position - Vector3.zero).normalized, radius * 0.01f);
            
            DrawLabel(position, $"R{vertex.Resolution}:F{vertex.Face}\n({vertex.i},{vertex.j},{vertex.k})", new () {
                Color = options?.Style?.Color ?? Color.black,
                Size = options?.Style?.Size ?? 9,
                FontStyle = options?.Style?.FontStyle ?? FontStyle.Normal,
                Alignment = options?.Style?.Alignment ?? TextAnchor.MiddleCenter,
            });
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

        public static void DrawHexagon(float radius, Vertex anchor) {
            var anchorPosition = SubdividedIcosahedron.GetCartesianSafe(anchor);
            
            var neighbourhood = SubdividedIcosahedron.GetNeighbourhood(anchor);
            var positions = neighbourhood.ConvertAll(SubdividedIcosahedron.GetCartesianSafe);
            var centroids = positions.Select((position, index) => {
                var next = positions[(index + 1) % positions.Count];
                return ((position + next + anchorPosition) / 3d).normalized;
            }).ToList();
            
            for (int i = 0; i < neighbourhood.Count; i++) {
                var nextI = (i + 1) % neighbourhood.Count;
                
                Handles.color = COLORS[i];
                
                Handles.DrawLine(centroids[i].ToVector3() * radius, centroids[nextI].ToVector3() * radius);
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
        // MOLLWEIDE
        // ============================================================================================================

        public static void DrawHexagonMollweide(float radius, Vertex anchor) {
            var _anchorPosition = SubdividedIcosahedron.GetCartesianSafe(anchor);
            var anchorPosition = MollweideProjection.Project(_anchorPosition);
            
            var neighbourhood = SubdividedIcosahedron.GetNeighbourhood(anchor);
            var positions = neighbourhood.ConvertAll(SubdividedIcosahedron.GetCartesianSafe);
            var centroids = positions.Select((position, index) => {
                var next = positions[(index + 1) % positions.Count];
                return ((position + next + _anchorPosition) / 3d).normalized;
            }).ToList();
            var boundary = centroids.ConvertAll(MollweideProjection.Project);
            
            // Check if cell crosses antimeridian
            bool crossesAntimeridian = MollweideProjection.CrossesAntimeridian(boundary, out var crossingData);
            
            // _DrawHexagonMollweide(radius, boundary);
            // return;
            
            Handles.color = Color.black;
            Handles.DrawSolidDisc((Vector3)(anchorPosition * radius) - (Vector3.back * 0.05f), Vector3.forward, radius * 0.03f);
            DrawLabel(anchorPosition * radius, $"C");
            
            
            if (!crossesAntimeridian) _DrawHexagonMollweide(radius, boundary);
            else {
                _DrawHexagonMollweide(radius, boundary);
                _DrawSplitHexagonMollweide(radius, anchor, crossingData);
            }
        }

        private static void _DrawHexagonMollweide(float radius, List<Vector2> boundary) {
            var projectionCenter = new Vector2(0, 0);
            foreach(var projection in boundary) projectionCenter += projection;
            projectionCenter /= boundary.Count;
            Vector2 transform(Vector2 position) => Vector2.Lerp(projectionCenter, position, 0.85f);
            
            for (int i = 0; i < boundary.Count; i++) {
                var nextI = (i + 1) % boundary.Count;
                
                Handles.color = Color.Lerp(COLORS[i], Color.black, 0.4f);
                
                Handles.DrawSolidDisc((Vector3)(boundary[i] * radius) - (Vector3.back * 0.05f), Vector3.forward, radius * 0.03f);
                DrawLabel(boundary[i] * radius, $"#{i}");
                Handles.DrawLine(transform(boundary[i])  * radius, transform(boundary[nextI]) * radius);
            }
        }

        private static void _DrawSplitHexagonMollweide(float radius, Vertex anchor, MollweideProjection.AntimeridianCrossing crossingData) {
            var _anchorPosition = SubdividedIcosahedron.GetCartesianSafe(anchor);
            var anchorPosition = MollweideProjection.Project(_anchorPosition);
            
            var neighbourhood = SubdividedIcosahedron.GetNeighbourhood(anchor);
            var positions = neighbourhood.ConvertAll(SubdividedIcosahedron.GetCartesianSafe);
            var centroids = positions.Select((position, index) => {
                var next = positions[(index + 1) % positions.Count];
                return ((position + next + _anchorPosition) / 3d).normalized;
            }).ToList();
            var projections = centroids.ConvertAll(MollweideProjection.Project);
            
            //
            //
            //
            //
            
            const float edgeX = 2.828f;
            const float leftEdgeX = -edgeX;
            const float rightEdgeX = edgeX;
            
            var positive = new List<Vector2>();
            var negative = new List<Vector2>();
            
            // Separate vertices and add intersections (same logic as CreateSplitCellPolygons)
            for (int i = 0; i < centroids.Count; i++) {
                var centroid = centroids[i];
                
                Vector2 current = MollweideProjection.Project(centroid);
                bool isNegative = current.x < 0;
                
                if (isNegative) negative.Add(current);
                else positive.Add(current);
                
                //
                
                if (crossingData.CrossingEdges.Contains(i)) {
                    int next = (i + 1) % centroids.Count;
                    
                    // This edge crosses - calculate intersections
                    Vector2 negativeIntersection = MollweideProjection.InterpolateAndProject(centroids[i], centroids[next], leftEdgeX);
                    Vector2 positiveIntersection = MollweideProjection.InterpolateAndProject(centroids[i], centroids[next], rightEdgeX);
                
                    if (isNegative) {
                        negative.Add(negativeIntersection);
                        positive.Insert(0, positiveIntersection);
                    } else {
                        positive.Add(positiveIntersection);
                        negative.Insert(0, negativeIntersection);
                    }
                }

                break;
            }
            
            var boundary = positive.Concat(negative).ToList();
            for (int i = 0; i < boundary.Count; i++) {
                var nextI = (i + 1) % boundary.Count;
                
                Handles.color = COLORS[boundary[i].x < 0 ? 0 : 1];
                // Handles.color = COLORS[i];
                
                Handles.DrawSolidDisc(boundary[i] * radius, Vector3.forward, radius * 0.01f);
                Handles.DrawLine(boundary[i] * radius, boundary[nextI] * radius);
            }
        }
    }
}
