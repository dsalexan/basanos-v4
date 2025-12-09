using System;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics.Projection;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Topology.Selection {
    /// <summary>
    /// Utility for extracting and ordering 3D orthographic vertices from boundary/frontier cells to draw contours.
    /// Can be used as static methods for vertex generation or as an instance to manage mesh rendering.
    /// Works in both Editor and Runtime.
    /// </summary>
    public class SphericalPolygonOutline : IDisposable {
        #region Fields
        // Instance fields for mesh management
        private GameObject lineObject;
        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private Mesh mesh;
        private readonly Color color;
        private readonly float lineWidth;
        #endregion

#if UNITY_EDITOR
        #region Editor Cleanup
        /// <summary>
        /// Cleans up hidden CellPolygonMeshRenderer leftovers when the domain reloads or the editor quits.
        /// </summary>
        static SphericalPolygonOutline() {
            EditorCleanup.CleanupHiddenRenderers();
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += EditorCleanup.CleanupHiddenRenderers;
            UnityEditor.EditorApplication.quitting += EditorCleanup.CleanupHiddenRenderers;
        }
        #endregion
#endif
        
        #region Constructor
        /// <summary>
        /// Creates a new CellPolygon instance that manages its own mesh renderer.
        /// </summary>
        /// <param name="color">Line color.</param>
        /// <param name="lineWidth">Line width.</param>
        /// <param name="hideFlags">Hide flags for the GameObject.</param>
        public SphericalPolygonOutline(Color color, float lineWidth = 1f) {
            this.color = color;
            this.lineWidth = lineWidth;
            EnsureMeshRenderer();
        }
        #endregion

        #region Public Methods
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
        public void UpdateMesh(CellCollection collection, float radius, SphereProjectionType projectionType, double centralMeridianOffset = 0d, float offset = 0f) {
            if (meshRenderer == null) EnsureMeshRenderer();

            var contour = collection.TraceContour(true);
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
                if (projectionType == SphereProjectionType.Mollweide) {
                    Vector2 a0 = Mollweide.Project(CA.Position.normalized);
                    Vector2 a1 = Mollweide.Project(A.normalized);
                    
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
        #endregion
        
        #region Private Methods
#if UNITY_EDITOR
        #region Editor Helpers
        /// <summary>
        /// Editor-only cleanup helpers to remove hidden renderers left from prior domains.
        /// </summary>
        private static class EditorCleanup {
            public static void CleanupHiddenRenderers() {
                var objects = Resources.FindObjectsOfTypeAll<GameObject>();
                foreach (var obj in objects) {
                    if (obj == null) continue;
                    if (obj.name != "CellPolygonMeshRenderer") continue;
                    if ((obj.hideFlags & HideFlags.HideAndDontSave) == 0) continue;
                    SafeDestroy(obj);
                }
            }
        }
        #endregion
#endif

        /// <summary>
        /// Ensures the mesh renderer exists and is configured.
        /// </summary>
        private void EnsureMeshRenderer() {
            if (lineObject == null) {
                lineObject = new GameObject("CellPolygonMeshRenderer");
                lineObject.hideFlags = HideFlags.HideAndDontSave;
                
                meshFilter = lineObject.AddComponent<MeshFilter>();
                meshRenderer = lineObject.AddComponent<MeshRenderer>();
                
                mesh = new Mesh();
                mesh.name = "CellPolygonMesh";
                meshFilter.mesh = mesh;
                
                // Configure MeshRenderer
                var material = new Material(Shader.Find("Hidden/Internal-Colored"));
                // Configure for transparent overlay always drawn in Scene/Game view
                material.hideFlags = HideFlags.HideAndDontSave;
                material.SetInt("_ZWrite", 0);
                material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
                material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Overlay;

                meshRenderer.sharedMaterial = material;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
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
        #endregion
        
        #region IDisposable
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
        #endregion
    }
}

