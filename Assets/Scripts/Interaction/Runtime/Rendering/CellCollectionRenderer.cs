using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Spherical;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Interaction.Runtime.Rendering {
    /// <summary>
    /// Renders the outline/contour of a CellCollection on a Mollweide-projected map or 3D sphere.
    /// Uses mesh-based rendering for thick lines with proper joins.
    /// </summary>
    /// <remarks>
    /// The contour is traced from the CellCollection's boundary cells and rendered as a thick line
    /// using a custom mesh. Supports both Mollweide 2D projection and 3D orthographic sphere view.
    /// </remarks>
    public class CellCollectionRenderer : ProjectedShapeRenderer {
        #region Fields

        [Header("Contour Settings")]
        [Tooltip("Line offset: -1.0 = fully outward, 0.0 = centered, 1.0 = fully inward.")]
        [SerializeField] private float contourOffset = -1f;

        // Mesh rendering resources (pooled for multiple shapes)
        private readonly List<GameObject> _meshObjects = new();
        private readonly List<MeshFilter> _meshFilters = new();
        private readonly List<MeshRenderer> _meshRenderers = new();
        private readonly List<Mesh> _meshes = new();
        private Material _material;

        // Centroids of rendered shapes (calculated during Draw)
        private readonly List<Double3> _centroids = new();

        #endregion

        #region Properties

        /// <summary>
        /// Gets the centroids of the last drawn shapes (in 3D cartesian coordinates on unit sphere).
        /// </summary>
        public IReadOnlyList<Double3> Centroids => _centroids;

        #endregion

#if UNITY_EDITOR
        #region Editor Cleanup

        /// <summary>
        /// Cleans up hidden CellCollectionRenderer leftovers on domain reload.
        /// </summary>
        static CellCollectionRenderer() {
            EditorApplication.delayCall += CleanupHiddenRenderers;
            AssemblyReloadEvents.beforeAssemblyReload += CleanupHiddenRenderers;
            EditorApplication.quitting += CleanupHiddenRenderers;
        }

        private static void CleanupHiddenRenderers() {
            var objects = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (var obj in objects) {
                if (obj == null) continue;
                if (!obj.name.StartsWith("CellCollectionMesh_")) continue;
                if ((obj.hideFlags & HideFlags.HideAndDontSave) == 0) continue;
                SafeDestroy(obj);
            }
        }

        #endregion
#endif

        #region Public Methods

        /// <summary>
        /// Draws the contour of the given cell collection.
        /// </summary>
        /// <param name="collection">The cell collection to render.</param>
        public void Draw(CellCollection collection) {
            if (settings == null) return;
            if (collection == null || true) {
                Hide();
                return;
            }
            

            gameObject.SetActive(true);

            var contour = collection.TraceContour(true);
            if (contour.Count == 0) {
                Hide();
                return;
            }

            float radius = GetRadius();
            var projectionType = GetProjectionType();
            var options = GetProjectionOptions();
            var width = lineWidth / radius;
            
            // Calculate standard cell spacing for vector normalization
            int resolution = collection.Dual.Resolution;
            int frequency = collection.Dual.Frequency;
            double cellSpacing = (1.051 / Math.Max(1, frequency)) * 0.75;

            _centroids.Clear();

            if (projectionType == SphereProjectionType.Mollweide) { 
                // Extract positions from contour
                var positions = contour.Select(c => c.Position).ToList();

                // Split shape at antimeridian and poles
                var isLoop = Sphere.SplitShape(positions, out var seams, out var shapes);

                EnsureMeshRendererCount(shapes.Count);

                for (int shapeIdx = 0; shapeIdx < shapes.Count; shapeIdx++) {
                    var shape = shapes[shapeIdx];
                    var meshRenderer = _meshRenderers[shapeIdx];
                    var mesh = _meshes[shapeIdx];

                    // Resolve shape points to cartesian coordinates
                    var shapePoints = shape.Select(seg => seg.IsSeam ? seams[seg.Index] : positions[seg.Index]).ToList();
                    
                    // // Calculate centroid for vector computation
                    // Double3 vectorCentroid;
                    // if (isLoop) {
                    //     // Average of all points
                    //     vectorCentroid = Double3.zero;
                    //     foreach (var pt in shapePoints) vectorCentroid += pt;
                    //     vectorCentroid = (vectorCentroid / shapePoints.Count).normalized;
                    // } else {
                    //     // Slerp midpoint between first and last positions
                    //     vectorCentroid = Double3.Slerp(shapePoints[0], shapePoints[^1], 0.5).normalized;
                    // }
                    //
                    // // Calculate vectors from centroid to each point, normalized to cell spacing
                    // var shapeVectors = new List<Double3>(shapePoints.Count);
                    // foreach (var pt in shapePoints) {
                    //     var dir = (pt - vectorCentroid).normalized;
                    //     shapeVectors.Add(dir * cellSpacing);
                    // }
                    //
                    // // Store centroid for external use
                    // _centroids.Add(vectorCentroid);

                    // Generate mesh for this shape
                    int segmentCount = shapePoints.Count;
                    var cartesianVertices = new Double3[segmentCount * 2];
                    var vertices = new Vector3[segmentCount * 2];
                    var triangles = new int[(isLoop ? segmentCount : segmentCount - 1) * 6];
                    var colors = new Color[segmentCount * 2];

                    // First pass: Calculate vertex positions
                    var geographic = Geographic.ProjectPolyline(shapePoints);
                    var projection = geographic.Select((latitudinal, index) => Mollweide.Project(latitudinal.latitude, latitudinal.longitude)).ToArray();
                    var vectors = Mollweide.ComputeOutwardStrokeVectors(projection);
                    for (int i = 0; i < segmentCount; i++) {
                        int vertexBase = i * 2;
                        
                        // var pos = shapePoints[i];
                        // var vec = shapeVectors[i];
                        // var offsetPos = pos + vec * (contourOffset * width);
                        //
                        // cartesianVertices[vertexBase + 0] = shapePoints[i];
                        // cartesianVertices[vertexBase + 1] = offsetPos;

                        var projected = projection[i];
                        var projectedOffset = projected + vectors[i] / (25f * Mathf.Log(resolution, 2)); 
                        
                        vertices[vertexBase + 0] = new Vector3((float)(projected.x * radius), (float)(projected.y * radius), zOffset);
                        vertices[vertexBase + 1] = new Vector3(projectedOffset.x * radius, projectedOffset.y * radius, zOffset);

                        colors[vertexBase + 0] = color;
                        colors[vertexBase + 1] = color;
                    }

                    // // Project to geographic coordinates for proper Mollweide projection
                    // var geographic = Geographic.ProjectPolyline(cartesianVertices);
                    // for (int i = 0; i < segmentCount; i++) {
                    //     int vertexBase = i * 2;
                    //     var geo = geographic[vertexBase + 0];
                    //     var geoOffset = geographic[vertexBase + 1];
                    //     
                    //     var projected = Mollweide.Project(geo.latitude, geo.longitude);
                    //     var projectedOffset = Mollweide.Project(geoOffset.latitude, geoOffset.longitude);
                    //     
                    //     vertices[vertexBase + 0] = new Vector3((float)(projected.x * radius), (float)(projected.y * radius), zOffset);
                    //     vertices[vertexBase + 1] = new Vector3(projectedOffset.x * radius, projectedOffset.y * radius, zOffset);
                    // }

                    // Second pass: Create triangles
                    int triangleCount = isLoop ? segmentCount : segmentCount - 1;
                    for (int i = 0; i < triangleCount; i++) {
                        int next = (i + 1) % segmentCount;

                        int v0 = i * 2;
                        int v1 = i * 2 + 1;
                        int v2 = next * 2 + 1;
                        int v3 = next * 2;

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

                // Disable unused mesh renderers
                for (int i = shapes.Count; i < _meshRenderers.Count; i++)
                    _meshRenderers[i].enabled = false;
            } else {
                // 3D sphere projection - no splitting needed, render as single mesh
                EnsureMeshRendererCount(1);

                var meshRenderer = _meshRenderers[0];
                var mesh = _meshes[0];

                // Calculate centroid
                var centroid = Double3.zero;
                foreach (var c in contour) centroid += c.Position;
                if (contour.Count > 0) centroid = (centroid / contour.Count).normalized;
                _centroids.Add(centroid);

                int segmentCount = contour.Count;
                var vertices = new Vector3[segmentCount * 2];
                var triangles = new int[segmentCount * 6];
                var colors = new Color[segmentCount * 2];

                // First pass: Calculate vertex positions
                for (int i = 0; i < segmentCount; i++) {
                    var CA = contour[i];
                    var A = CA.Position + CA.Vector * (contourOffset * width * (2d * Mathf.Log(resolution, 2)));

                    int vertexBase = i * 2;
                    vertices[vertexBase + 0] = CA.Position.ToVector3() * (radius + zOffset);
                    vertices[vertexBase + 1] = A.ToVector3() * (radius + zOffset);

                    colors[vertexBase + 0] = color;
                    colors[vertexBase + 1] = color;
                }

                // Second pass: Create triangles
                for (int i = 0; i < segmentCount; i++) {
                    int next = (i + 1) % segmentCount;

                    int v0 = i * 2;
                    int v1 = i * 2 + 1;
                    int v2 = next * 2 + 1;
                    int v3 = next * 2;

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

                // Disable unused mesh renderers
                for (int i = 1; i < _meshRenderers.Count; i++)
                    _meshRenderers[i].enabled = false;
            }
        }

        /// <summary>
        /// Hides all mesh renderers.
        /// </summary>
        public override void Hide() {
            foreach (var mr in _meshRenderers)
                if (mr != null) mr.enabled = false;

            _centroids.Clear();
            gameObject.SetActive(false);
        }

        #endregion

        #region Protected Overrides

        protected override void OnColorChanged() {
            // Colors are set per-vertex in Draw(), will apply on next draw
        }

        protected override void OnLineWidthChanged() {
            // Line width affects mesh generation, will apply on next draw
        }

        protected override void Cleanup() {
            ClearMeshRenderers();
            if (_material != null) {
                SafeDestroy(_material);
                _material = null;
            }
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Ensures the shared material exists.
        /// </summary>
        private void EnsureMaterial() {
            if (_material != null) return;

            _material = new Material(Shader.Find("Hidden/Internal-Colored"));
            _material.hideFlags = HideFlags.HideAndDontSave;
            _material.SetInt("_ZWrite", 0);
            _material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            _material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            _material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Overlay;
        }

        /// <summary>
        /// Ensures we have at least the specified number of valid mesh renderer instances.
        /// </summary>
        private void EnsureMeshRendererCount(int count) {
            EnsureMaterial();

            // Prune destroyed/null references (can happen after domain reload)
            for (int i = _meshObjects.Count - 1; i >= 0; i--) {
                if (_meshObjects[i] == null) {
                    _meshObjects.RemoveAt(i);
                    _meshFilters.RemoveAt(i);
                    _meshRenderers.RemoveAt(i);
                    _meshes.RemoveAt(i);
                }
            }

            while (_meshObjects.Count < count) {
                var go = new GameObject($"CellCollectionMesh_{_meshObjects.Count}");
                go.hideFlags = HideFlags.HideAndDontSave;
                go.transform.SetParent(transform, false);

                var meshFilter = go.AddComponent<MeshFilter>();
                var meshRenderer = go.AddComponent<MeshRenderer>();

                var mesh = new Mesh();
                mesh.name = $"CellCollectionMesh_{_meshObjects.Count}";
                meshFilter.mesh = mesh;

                meshRenderer.sharedMaterial = _material;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                meshRenderer.enabled = false;

                _meshObjects.Add(go);
                _meshFilters.Add(meshFilter);
                _meshRenderers.Add(meshRenderer);
                _meshes.Add(mesh);
            }
        }

        /// <summary>
        /// Clears all mesh renderer instances.
        /// </summary>
        private void ClearMeshRenderers() {
            for (int i = 0; i < _meshObjects.Count; i++) {
                if (_meshObjects[i] != null) SafeDestroy(_meshObjects[i]);
                if (_meshes[i] != null) SafeDestroy(_meshes[i]);
            }
            _meshObjects.Clear();
            _meshFilters.Clear();
            _meshRenderers.Clear();
            _meshes.Clear();
        }

        #endregion
    }
}

