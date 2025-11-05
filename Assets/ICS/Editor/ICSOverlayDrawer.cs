using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Draws ICS cell boundaries and highlights in the SceneView.
    /// </summary>
    [InitializeOnLoad]
    public static class ICSOverlayDrawer {
        private static bool s_enabled = false;
        private static int s_resolution = 3;
        private static float s_radius = 1000f;
        private static bool s_hasTriangle = false;
        
        private static Vertex? s_probedVertex;
        private static List<Vertex> s_vertexNeighbors = new List<Vertex>();
        
        private static Triangle? s_probedTriangle;
        private static List<Triangle> s_triangleNeighbors = new List<Triangle>();

        static ICSOverlayDrawer() {
            SceneView.duringSceneGui -= OnSceneGUI;
            SceneView.duringSceneGui += OnSceneGUI;
        }

        /// <summary>
        /// Enables or disables the overlay drawing.
        /// </summary>
        public static void SetEnabled(bool enabled) {
            s_enabled = enabled;
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Resets the probe data.
        /// </summary>
        public static void Reset() {
            s_vertexNeighbors.Clear();
            s_triangleNeighbors.Clear();
        }

        /// <summary>
        /// Sets the vertex (dual cell) to probe and display.
        /// </summary>
        public static void SetProbeVertex(int resolution, float radius, Vertex vertex) {
            Reset();
            
            s_resolution = resolution;
            s_radius = radius;
            s_hasTriangle = false;
            s_probedVertex = vertex;
            
            try {
                SubdividedIcosahedron.EnsureResolution(s_resolution);
                s_vertexNeighbors = DualSubdividedIcosahedron.GetNeighbourhood(vertex);
            } catch (System.Exception e) {
                Debug.LogWarning($"ICS: Failed to get vertex neighbors: {e.Message}");
                s_vertexNeighbors.Clear();
            }
            
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Sets the triangle (primal cell) to probe and display.
        /// </summary>
        public static void SetProbeTriangle(int resolution, float radius, Triangle triangle) {
            Reset();
            
            s_resolution = resolution;
            s_radius = radius;
            s_hasTriangle = true;
            s_probedTriangle = triangle;
            
            try {
                SubdividedIcosahedron.EnsureResolution(s_resolution);
                // s_triangleNeighbors = SubdividedIcosahedron.GetNeighbourhood(triangle);
            } catch (System.Exception e) {
                Debug.LogWarning($"ICS: Failed to get triangle neighbors: {e.Message}");
                s_triangleNeighbors.Clear();
            }
            
            SceneView.RepaintAll();
        }

        private static void OnSceneGUI(SceneView sceneView) {
            HandleMouseClick();
            
            if (!s_enabled) return;
            if (!s_hasTriangle && !s_probedVertex.HasValue) return;

            try {
                var mesh = SubdividedIcosahedron.EnsureResolution(s_resolution);
                
                // Draw vertex labels for reference
                for (int i = 0; i < mesh.Vertices.Length; i++) {
                    continue;
                    var faces = mesh.GetVertexFaces(i);
                    if (!faces.Exists(face => (new[] { 0, 1, 4, 5, 6, 16 }).Contains(face))) continue;
                    
                    Double3 vertex = mesh.Vertices[i];
                    Vector3 position = (vertex * s_radius).ToVector3();
                    
                    GUIStyle vertexStyle = new GUIStyle(GUI.skin.label) {
                        normal = { textColor = Color.cyan },
                        fontSize = 9,
                        alignment = TextAnchor.MiddleCenter
                    };

                    Handles.Label(position, $"V{i}\n{string.Join("\n", faces.ConvertAll(CoordString))}", vertexStyle);
                    continue;

                    string CoordString(int face) {
                        var coords = mesh.GetVertexCoordinates(face, i);
                        return $"F{face} ({coords.i}, {coords.j})";
                    }
                }

                Face[] debugFaces = new Face[] {
                    // Icosahedron.Faces[4], 
                    // Icosahedron.Faces[9], 
                    // Icosahedron.Faces[15],
                    //
                    // Icosahedron.Faces[5], 
                    // Icosahedron.Faces[16], 
                    // Icosahedron.Faces[6],
                    // //
                    // Icosahedron.Faces[1],
                    // Icosahedron.Faces[3],
                    // Icosahedron.Faces[2]
                    //
                };
                for (int i = 0; i < debugFaces.Length; i++) {
                    var face = debugFaces[i];
                    DrawFace(face.ID, s_radius, VertexColors[i % 5]);
                }

                Vertex[] debugVertices = new Vertex[] {
                    // new Vertex(0, new int2(0, 0), 2),
                    // new Vertex(0, new int2(1, 0), 2),
                    // new Vertex(0, new int2(0, 1), 2),
                    // new Vertex(0, new int2(2, 0), 2),
                    // new Vertex(0, new int2(1, 1), 2),
                    // new Vertex(0, new int2(0, 2), 2),
                };
                foreach (var vertex in debugVertices) {
                    DrawVertex(vertex, s_radius, Color.magenta);
                }
                // DrawVertexNeighbourhood(new Vertex(6, new int2(0, 1), 2), s_radius);

                // Draw face labels for reference
                int T = mesh.Triangles.Length / 3;
                for (int i = 0; i < T; i++) {
                    break;
                    if (!(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 21, 22, 23, 24, 25, 26, 64 }).Contains(i)) continue;
                    
                    int[] vertexIndices = new[] { mesh.Triangles[i * 3], mesh.Triangles[i * 3 + 1], mesh.Triangles[i * 3 + 2] };
                    var vertices = vertexIndices.ToList().ConvertAll(vertexIndex => mesh.Vertices[vertexIndex]);
                    Double3 centre = (vertices[0] + vertices[1] + vertices[2]) / 3.0;
                    // Face face = mesh.Triangles[i];
                    
                    GUIStyle style = new GUIStyle(GUI.skin.label) {
                        normal = { textColor = Color.black },
                        fontSize = 10,
                        alignment = TextAnchor.MiddleCenter
                    };
                    
                    Handles.Label((centre * s_radius).ToVector3(), $"t{i}\n({string.Join(", ", vertexIndices)})", style);
                }

                if (s_hasTriangle && s_probedTriangle.HasValue) {
                    // DrawTriangleCenter(s_probedTriangle.Value, s_radius, Color.cyan, 0.02f);
                    DrawVertexNeighbourhood(s_probedTriangle.Value.Vertex(), s_radius);
                    DrawFace(s_probedTriangle.Value.Face, s_radius, null);
                    DrawTriangleBoundary(s_probedTriangle.Value, s_radius, 0.01f);
                    // DrawTriangleNeighbourhood(s_probedTriangle.Value, s_radius, Color.magenta, 0.02f);
                } else if (s_probedVertex.HasValue) {
                    DrawVertexCenter(s_probedVertex.Value, s_radius, Color.black, 0.01f);
                    DrawVertexBoundary(s_probedVertex.Value, s_radius, Color.yellow, 0.01f);
                }
            } catch (System.Exception e) {
                 Debug.LogWarning($"ICS Overlay: {e.Message}");
            }
        }
        
        /// <summary>
        /// Handles mouse clicks in the scene view to detect and log cell information.
        /// </summary>
        private static void HandleMouseClick() {
            Event e = Event.current;
            
            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt) {
                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                
                if (RaySphereIntersection(ray, Vector3.zero, s_radius, out Vector3 hitPoint)) {
                    Double3 direction = new Double3(hitPoint.x, hitPoint.y, hitPoint.z).normalized;
                    Triangle triangle = SubdividedIcosahedron.DirectionToTriangle(direction, s_resolution);
                    Vertex[] vertices = triangle.GetVertices();
                    Double3[] worldVerts = SubdividedIcosahedron.GetVertices(triangle, s_radius);
                    
                    Debug.Log($"  R{triangle.Resolution}:F{triangle.Face} ({triangle.i}, {triangle.j}){triangle.r}\n" +
                              $"  [{vertices[0].i}, {vertices[0].j}] ({worldVerts[0].x:0.00}, {worldVerts[0].y:0.00}, {worldVerts[0].z:0.00})  →  " +
                              $"[{vertices[1].i}, {vertices[1].j}] ({worldVerts[1].x:0.00}, {worldVerts[1].y:0.00}, {worldVerts[1].z:0.00})  →  " +
                              $"[{vertices[2].i}, {vertices[2].j}] ({worldVerts[2].x:0.00}, {worldVerts[2].y:0.00}, {worldVerts[2].z:0.00})\n"
                    );
                    
                    e.Use();
                }
            }
        }
        
        /// <summary>
        /// Calculates the intersection point between a ray and a sphere.
        /// </summary>
        private static bool RaySphereIntersection(Ray ray, Vector3 sphereCenter, float radius, out Vector3 hitPoint) {
            hitPoint = Vector3.zero;
            
            Vector3 oc = ray.origin - sphereCenter;
            float a = Vector3.Dot(ray.direction, ray.direction);
            float b = 2.0f * Vector3.Dot(oc, ray.direction);
            float c = Vector3.Dot(oc, oc) - radius * radius;
            float discriminant = b * b - 4 * a * c;
            
            if (discriminant < 0) return false;
            
            float t = (-b - Mathf.Sqrt(discriminant)) / (2.0f * a);
            if (t < 0) t = (-b + Mathf.Sqrt(discriminant)) / (2.0f * a);
            if (t < 0) return false;
            
            hitPoint = ray.origin + ray.direction * t;
            return true;
        }
        
        // ==========================================================================================================
        // DRAWING HELPERS
        // ==========================================================================================================

        private static void DrawAtPosition(Vector3 position, Color color, string text = "") {
        }
        
        private static void DrawVertex(Vertex vertex, float radius, Color color, string text = "", Func<Vector3, Vector3> transform = null) {
            var mesh = SubdividedIcosahedron.EnsureResolution(s_resolution);
            
            var vertexIndex = mesh.GetVertexIndex(vertex.Face, vertex.i, vertex.j);
            var junoPosition = (mesh.Vertices[vertexIndex] * s_radius).ToVector3();
            var position = transform?.Invoke(junoPosition) ?? junoPosition;
            
            Handles.Label(
                position,
                $"V{vertexIndex}\nF{vertex.Face} ({vertex.i}, {vertex.j}){text}",
                new GUIStyle(GUI.skin.label) {
                    normal = { textColor = color },
                    fontSize = 9,
                    alignment = TextAnchor.MiddleCenter
                }
            );
        }

        private static void DrawVertexNeighbourhood(Vertex vertex, float radius) {
            DrawVertex(vertex, radius, Color.black);
            
            int2[] offsets = new int2[] {
                new int2(1, 0),
                new int2(0, 1),
                //   
                new int2(1, -1), // dk = 2
                new int2(-1, 1), // dk = 2
                //
                new int2(-1, 0),
                new int2(0, -1),
                    
            };
            for (int index = 0; index < offsets.Length; index++) {
                var offset = offsets[index];
                var vA = vertex.Offset(offset);
                DrawVertex(vA, radius, VertexColors[index], $"\n({offset.x}, {offset.y})");
            }
        }

        private static void DrawTriangle(Vertex anchor, List<int2> offsets, float radius, Color color, float size) {
            var mesh = SubdividedIcosahedron.EnsureResolution(s_resolution);
            
            var vertices = offsets.ConvertAll(offset => anchor.Offset(offset));
            var indices = vertices.ConvertAll(vertex => mesh.GetVertexIndex(vertex.Face, vertex.i, vertex.j));
            var vectors = indices.ConvertAll(index => (mesh.Vertices[index] * radius).ToVector3());
            
            Vector3 centre = (vectors[0] + vectors[1] + vectors[2]) / 3f;
            Vector3 transform(Vector3 position) => Vector3.Lerp(centre, position, 0.75f);
            
            for (int index = 0; index < offsets.Count(); index++) {
                var current = vectors[index];
                var next = vectors[(index + 1) % offsets.Count()];

                Handles.color = color;
                Handles.DrawLine(transform(current), transform(next));
            }
        }
        
        /// <summary>
        /// Draws the center point of a triangle.
        /// </summary>
        private static void DrawTriangleCenter(Triangle triangle, float radius, Color color, float size) {
            Vector3 center = SubdividedIcosahedron.GetCentroid(triangle, radius).ToVector3();
            float discSize = radius * size;
            
            Handles.color = color;
            Handles.DrawSolidDisc(center, (center - Vector3.zero).normalized, discSize);
            
            GUIStyle style = new GUIStyle(GUI.skin.label) {
                normal = { textColor = Color.white },
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            
            Handles.Label(center, $"R{triangle.Resolution}:F{triangle.Face}\n({triangle.i},{triangle.j}){triangle.r}", style);
        }
        
        /// <summary>
        /// Draws the boundary edges and vertices of a triangle.
        /// </summary>
        private static void DrawFace(int faceID, float radius, Color? inputColor) {
            Face face = Icosahedron.Faces[faceID];
            
            // Calculate face center for offsetting edge labels
            Vector3 faceCenter = (face.A.ToVector3() + face.B.ToVector3() + face.C.ToVector3()) / 3f * radius;
            
            GUIStyle centreStyle = new GUIStyle(GUI.skin.label) {
                normal = { textColor = inputColor ?? Color.black },
                fontSize = 9,
                alignment = TextAnchor.MiddleCenter
            };
            
            Handles.Label(faceCenter, $"F{faceID}", centreStyle);
            
            for (int i = 0; i < 3; i++) {
                int iv = face.IV(i);
                Vector3 vector = Icosahedron.Vertices[iv].ToVector3() * radius;
                int iv_next = face.IV((i + 1) % 3);
                Vector3 next = Icosahedron.Vertices[iv_next].ToVector3() * radius;
                
                var color = inputColor ?? Color.Lerp(VertexColors[i], Color.black, 0.66f);
                
                Handles.color = color;
                // Handles.DrawSolidDisc(vector, vector.normalized, discSize);   
                Vector3 offsetVector = Vector3.LerpUnclamped(faceCenter, vector, 0.8f);
                Vector3 offsetNext = Vector3.LerpUnclamped(faceCenter, next, 0.8f);
                Handles.DrawLine(offsetVector, offsetNext);
                    
                GUIStyle vertexStyle = new GUIStyle(GUI.skin.label) {
                    normal = { textColor = color },
                    fontSize = 9,
                    alignment = TextAnchor.MiddleCenter
                };
                
                // Offset label slightly outward from sphere surface
                var letter = (new string[] { "A\n(N, 0)", "B\n(0, N)", "C\n(0, 0)" })[i];
                Vector3 labelPosition = Vector3.LerpUnclamped(faceCenter, vector, 0.6f);
                Handles.Label(labelPosition, $"{letter}", vertexStyle);
                
                // Offset edge label away from face center
                var axis = (new string[] { "(i + j) = N", "i = 0", "j = 0" })[i];
                Vector3 edgeMidpoint = Vector3.Lerp(vector, next, 0.5f);
                Vector3 edgePosition = Vector3.LerpUnclamped(faceCenter, edgeMidpoint, 0.8f);
                Handles.Label(edgePosition, $"F{face.N(i)}\nN{i}\n{axis}", vertexStyle);
            }
        }
        
        /// <summary>
        /// Draws the boundary edges and vertices of a triangle.
        /// </summary>
        private static void DrawTriangleBoundary(Triangle triangle, float radius, float size) {
            var mesh = SubdividedIcosahedron.EnsureResolution(s_resolution);
            
            var offsets = Triangle.GetOffsets(triangle.r);
            var anchor = triangle.Vertex();
            
            for (int index = 0; index < offsets.Length; index++) {
                // break;
                var offset = offsets[index];
                var vertex = anchor.Offset(offset);
                DrawVertex(vertex, radius, Color.black, $"\n({offset.x}, {offset.y})\n#{index}");
                
                var vertexIndex = mesh.GetVertexIndex(vertex.Face, vertex.i, vertex.j);
                Vector3 current = (mesh.Vertices[vertexIndex] * s_radius).ToVector3();
             
                var nextOffset = offsets[(index + 1) % 3];
                var nextVertex = anchor.Offset(nextOffset);
                var nextVertexIndex = mesh.GetVertexIndex(nextVertex.Face, nextVertex.i, nextVertex.j);
                Vector3 next = (mesh.Vertices[nextVertexIndex] * s_radius).ToVector3();
                
                Handles.color = VertexColors[index];
                Handles.DrawLine(current, next);
            }

            var neighbourhood = triangle.GetNeighbours();
            for (int i = 0; i < neighbourhood.Count; i++) {
                // if (i != 1) continue;
                
                Color color = VertexColors[i];
                
                var neighbourOffset = neighbourhood[i];
                // var neighbourAnchor = anchor.Offset(neighbourOffset.xy);
                // var neighbourAnchor = new Vertex(6, new int2(0, 1), 2);
                
                DrawVertex(anchor.Offset(neighbourOffset.xy), radius, VertexColors[(i + 3) % 6], $"\n({neighbourOffset.x}, {neighbourOffset.y}){neighbourOffset.z}");
                
                var triangleOffsets = Triangle.GetOffsets(neighbourOffset.z);
                var triangleVertices = triangleOffsets.ToList().ConvertAll(offset => {
                    var vertex = anchor.Offset(neighbourOffset.xy + offset);
                    var vertexIndex = mesh.GetVertexIndex(vertex.Face, vertex.i, vertex.j);
                    return (mesh.Vertices[vertexIndex] * s_radius).ToVector3();
                });

                Vector3 centre = (triangleVertices[0] + triangleVertices[1] + triangleVertices[2]) / 3f;
                Vector3 transform(Vector3 position) => Vector3.Lerp(centre, position, 0.75f);
                // Vector3 transform(Vector3 position) => position;
                
                for (int index = 0; index < triangleOffsets.Length; index++) {
                    var offset = triangleOffsets[index];
                    var vertex = anchor.Offset(neighbourOffset.xy + offset);
                    
                    var current = triangleVertices[index];
                    var next = triangleVertices[(index + 1) % triangleOffsets.Length];

                    Handles.color = color;
                    DrawVertex(vertex, radius, color, $"\n({neighbourOffset.x}, {neighbourOffset.y}){neighbourOffset.z}\n({offset.x}, {offset.y})", transform);
                    
                    Handles.DrawLine(transform(current), transform(next));
                }
                
                // break;
            }
        }

        /// <summary>
        /// Draws the neighboring triangles.
        /// </summary>
        private static void DrawTriangleNeighbourhood(Triangle triangle, float radius, Color color, float size) {
            List<Triangle> neighbours = SubdividedIcosahedron.GetNeighbourhood(triangle);
            float discSize = radius * size;
            
            Handles.color = color;
            for (int i = 0; i < neighbours.Count; i++) {
                var neighbour = neighbours[i];
                Vector3 center = SubdividedIcosahedron.GetCentroid(neighbour, radius).ToVector3();
                
                Handles.color = VertexColors[i];
                Handles.DrawSolidDisc(center, center.normalized, discSize);
            }
        }
        
        /// <summary>
        /// Draws the center point of a vertex (dual cell).
        /// </summary>
        private static void DrawVertexCenter(Vertex vertex, float radius, Color color, float size) {
            Vector3 center = (SubdividedIcosahedron.GetCartesianSafe(vertex) * radius).ToVector3();
            float discSize = radius * size;
            
            Handles.color = color;
            Handles.DrawSolidDisc(center, (center - Vector3.zero).normalized, discSize);
            
            GUIStyle style = new GUIStyle(GUI.skin.label) {
                normal = { textColor = Color.white },
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            
            int F = vertex.Frequency;
            int K = F - vertex.i - vertex.j;
            Handles.Label(center, $"R{vertex.Resolution}:F{vertex.Face}\n({vertex.i},{vertex.j},{K})", style);
        }

        /// <summary>
        /// Draws the boundary of a vertex (dual cell) by drawing the surrounding triangles.
        /// </summary>
        private static void DrawVertexBoundary(Vertex anchor, float radius, Color color, float size) {
            var mesh = SubdividedIcosahedron.EnsureResolution(s_resolution);
            float discSize = radius * size;
            
            // Vertex at (i,j) is the corner of these quads and their triangles:
            var surroundingOffsets = new List<int3> {
                new int3(0, 0, 0),
                new int3(0, -1, 1),
                new int3(0, -1, 0),
                new int3(-1, -1, 1),
                new int3(-1, 0, 0),
                new int3(-1, 0, 1),
            };
            
            // Corner vertex has exactly two coordinates at 0
            bool isCorner = ((anchor.i == 0 ? 1 : 0) + (anchor.j == 0 ? 1 : 0) + (anchor.k == 0 ? 1 : 0)) == 2;
            if (isCorner) {
                // Determine which offset to remove based on which coordinates are 0
                int indexToRemove = -1;
                            
                if (anchor.i == 0 && anchor.j == 0) {
                    // Can't go in -i and -j direction simultaneously
                    // Find offset with di < 0 and dj < 0
                    for (int idx = 0; idx < surroundingOffsets.Count; idx++) {
                        var offset = surroundingOffsets[idx];
                        if (offset.x < 0 && offset.y < 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                } else if (anchor.i == 0 && anchor.k == 0) {
                    // k = N - i - j, so if i=0 and k=0, then j=N
                    // Can't go in -i direction when j would exceed N
                    // Invalid offset: di < 0 and dj > 0 (moving away from valid region)
                    for (int idx = 0; idx < surroundingOffsets.Count; idx++) {
                        var offset = surroundingOffsets[idx];
                        if (offset.x < 0 && offset.y >= 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                } else if (anchor.j == 0 && anchor.k == 0) {
                    // k = N - i - j, so if j=0 and k=0, then i=N
                    // Can't go in -j direction when i would exceed N
                    // Invalid offset: dj < 0 and di > 0
                    for (int idx = 0; idx < surroundingOffsets.Count; idx++) {
                        var offset = surroundingOffsets[idx];
                        if (offset.y < 0 && offset.x >= 0) {
                            indexToRemove = idx;
                            break;
                        }
                    }
                }
                
                if (indexToRemove >= 0) surroundingOffsets.RemoveAt(indexToRemove);
            }
            
            var triangleOffsets = surroundingOffsets.ConvertAll(anchorOffset => Triangle.GetOffsets(anchorOffset.z).ToList().ConvertAll(offset => anchorOffset.xy + offset));
            var vertices = triangleOffsets.ConvertAll(offsets => offsets.ConvertAll(offset => anchor.Offset(offset)));
            var indices = vertices.ConvertAll(offsetVertices => offsetVertices.ConvertAll(vertex => mesh.GetVertexIndex(vertex.Face, vertex.i, vertex.j)));
            var vectors = indices.ConvertAll(offsetIndices => offsetIndices.ConvertAll(index => (mesh.Vertices[index] * radius).ToVector3()));
            var centroids = vectors.ConvertAll(offsetVectors => (offsetVectors[0] + offsetVectors[1] + offsetVectors[2]) / 3f);

            for (int i = 0; i < surroundingOffsets.Count; i++) {
                Handles.color = VertexColors[i];
                
                var anchorOffset = surroundingOffsets[i];
                
                // 1. Draw Triangle
                // var triangleOffsets = Triangle.GetOffsets(anchorOffset.z).ToList();
                // var offsets = triangleOffsets.ConvertAll(offset => anchorOffset.xy + offset);
                var offsets = triangleOffsets[i];
                
                // DrawTriangle(anchor, offsets, radius, VertexColors[i], size);
    
                // 2. Draw centroid
                // var vertices = offsets.ConvertAll(offset => anchor.Offset(offset));
                // var indices = vertices.ConvertAll(vertex => mesh.GetVertexIndex(vertex.Face, vertex.i, vertex.j));
                // var vectors = indices.ConvertAll(index => (mesh.Vertices[index] * radius).ToVector3());
                // var centroid = (vectors[0] + vectors[1] + vectors[2]) / 3f;
                
                // Handles.Label(
                //     centroid,
                //     $"t{i}\n({anchorOffset.x}, {anchorOffset.y}){anchorOffset.z}",
                //     new GUIStyle(GUI.skin.label) {
                //         normal = { textColor = Handles.color },
                //         fontSize = 9,
                //         alignment = TextAnchor.MiddleCenter
                //     }
                // );
                
                // 3. Draw edge
                var current = centroids[i];
                var next = centroids[(i + 1) % surroundingOffsets.Count];
                
                Handles.DrawLine(current, next);
            }

            // List<Double3> boundary = DualSubdividedIcosahedron.GetBoundary(vertex);
            // float discSize = radius * size;
            //
            // Handles.color = color;
            // for (int i = 0; i < boundary.Count; i++) {
            //     Vector3 v0 = (boundary[i] * radius).ToVector3();
            //     Vector3 v1 = (boundary[(i + 1) % boundary.Count] * radius).ToVector3();
            //     
            //     Handles.color = VertexColors[i % VertexColors.Length];
            //     Handles.DrawSolidDisc(v0, v0.normalized, discSize);
            //     Handles.DrawLine(v0, v1);
            // }
        }

        private static readonly Color[] VertexColors = new[] {
            Color.red,
            Color.green,
            Color.blue,
            Color.cyan,
            Color.magenta,
            Color.yellow,
        };
    }
}

