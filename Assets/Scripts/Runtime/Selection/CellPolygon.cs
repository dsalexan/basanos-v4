using System;
using System.Collections.Generic;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Projection;
using Basanos.Runtime.Topology;
using UnityEngine;

namespace Basanos.Runtime.Selection {
    /// <summary>
    /// Utility for extracting and ordering 3D orthographic vertices from boundary/frontier cells to draw contours.
    /// Can be used as static methods for vertex generation or as an instance to manage mesh rendering.
    /// Works in both Editor and Runtime.
    /// </summary>
    public class CellPolygon : IDisposable {
        // Instance fields for mesh management
        private GameObject lineObject;
        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private Mesh mesh;
        private readonly Color color;
        private readonly float lineWidth;
        private readonly HideFlags hideFlags;
        
        /// <summary>
        /// Creates a new CellPolygon instance that manages its own mesh renderer.
        /// </summary>
        /// <param name="color">Line color.</param>
        /// <param name="lineWidth">Line width.</param>
        /// <param name="hideFlags">Hide flags for the GameObject.</param>
        public CellPolygon(Color color, float lineWidth = 1f, HideFlags hideFlags = HideFlags.HideAndDontSave) {
            this.color = color;
            this.lineWidth = lineWidth;
            this.hideFlags = hideFlags;
            EnsureMeshRenderer();
        }

        /// <summary>
        /// Draws cell contours using the managed mesh renderer.
        /// </summary>
        /// <param name="dual">Dual mesh resolution containing cell data.</param>
        /// <param name="set">Set of cell indices in the selection.</param>
        /// <param name="boundary">List of boundary cell indices.</param>
        /// <param name="radius">Sphere radius for scaling vertices.</param>
        /// <param name="projectionType">Projection type for vertex positioning.</param>
        /// <param name="centralMeridianOffset">Central meridian offset for Mollweide projection.</param>
        /// <param name="offset">Line offset: -1.0 = fully outward, 0.0 = centered, 1.0 = fully inward.</param>
        public void Draw(DualSubdividedIcosahedronResolution dual, HashSet<int> set, List<int> boundary, float radius, ProjectionType projectionType, double centralMeridianOffset = 0d, float offset = 0f) {
            if (meshRenderer == null) EnsureMeshRenderer();

            var contour = BarycentricPolygon.TraceContour(dual, boundary, set, true);
            
            if (contour.Count == 0) {
                meshRenderer.enabled = false;
                return;
            }
            
            // Generate mesh geometry with shared vertices at joints
            int segmentCount = contour.Count;
            var vertices = new Vector3[segmentCount * 2]; // 2 vertices per point (left and right side)
            var triangles = new int[segmentCount * 6];
            var colors = new Color[segmentCount * 2];
            
            
            var width = lineWidth / radius;
            // First pass: Calculate all vertex positions
            for (int i = 0; i < segmentCount; i++) {
                int j = (i + 1) % segmentCount;
                
                var CA = contour[i];
                var CB = contour[j];
                
                // Apply offset: positive = inward (away from B), negative = outward (towards B)
                var A = CA.Position + CA.Vector * (offset * width);
                var B = CB.Position + CB.Vector * (offset * width);
                
                int vertexBase = i * 2;
                
                // Apply projection based on mode
                if (projectionType == ProjectionType.Mollweide) {
                    Vector2 a0 = MollweideProjection.Project(CA.Position);
                    Vector2 a1 = MollweideProjection.Project(A);
                    
                    vertices[vertexBase + 0] = new Vector3(a0.x * radius, a0.y * radius, 0.125f);
                    vertices[vertexBase + 1] = new Vector3(a1.x * radius, a1.y * radius, 0.125f);
                } else {
                    vertices[vertexBase + 0] = CA.Position.ToVector3() * (radius + 0.125f / radius);
                    vertices[vertexBase + 1] = A.ToVector3() * (radius + 0.125f / radius);
                }
                
                colors[vertexBase + 0] = color;
                colors[vertexBase + 1] = color;
            }
            
            // Third pass: Create triangles connecting the vertices
            for (int i = 0; i < segmentCount; i++) {
                int next = (i + 1) % segmentCount;
                
                int v0 = i * 2;      // Left side of current point
                int v1 = i * 2 + 1;  // Right side of current point
                int v2 = next * 2 + 1; // Right side of next point
                int v3 = next * 2;   // Left side of next point
                
                int triangleBase = i * 6;
                triangles[triangleBase + 0] = v0;
                triangles[triangleBase + 1] = v1;
                triangles[triangleBase + 2] = v2;
                triangles[triangleBase + 3] = v0;
                triangles[triangleBase + 4] = v2;
                triangles[triangleBase + 5] = v3;
            }
            
            // Update mesh
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.colors = colors;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            
            meshRenderer.enabled = true;
        }
        
        /// <summary>
        /// Hides the mesh renderer without destroying it.
        /// </summary>
        public void Hide() {
            if (meshRenderer != null) meshRenderer.enabled = false;
        }
        
        /// <summary>
        /// Ensures the mesh renderer exists and is configured.
        /// </summary>
        private void EnsureMeshRenderer() {
            if (lineObject == null) {
                lineObject = new GameObject("CellPolygonMeshRenderer");
                lineObject.hideFlags = hideFlags;
                
                meshFilter = lineObject.AddComponent<MeshFilter>();
                meshRenderer = lineObject.AddComponent<MeshRenderer>();
                
                mesh = new Mesh();
                mesh.name = "CellPolygonMesh";
                meshFilter.mesh = mesh;
                
                // Configure MeshRenderer
                var material = new Material(Shader.Find("Hidden/Internal-Colored"));
                meshRenderer.material = material;
                meshRenderer.enabled = false;
            }
        }
        
        /// <summary>
        /// Destroys a Unity object using the appropriate method for the current context.
        /// </summary>
        private static void SafeDestroy(UnityEngine.Object obj) {
            if (obj == null) return;
            
#if UNITY_EDITOR
            if (!Application.isPlaying) {
                GameObject.DestroyImmediate(obj);
                return;
            }
#endif
            GameObject.Destroy(obj);
        }
        
        /// <summary>
        /// Disposes the managed mesh renderer and GameObject.
        /// </summary>
        public void Dispose() {
            if (mesh != null) {
                SafeDestroy(mesh);
                mesh = null;
            }
            if (lineObject != null) {
                SafeDestroy(lineObject);
                lineObject = null;
                meshFilter = null;
                meshRenderer = null;
            }
        }
    }
}

