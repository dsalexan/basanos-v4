using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Visualization;
using Basanos.Runtime.Visualization.Projection;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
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
            if (collection == null) {
                Hide();
                return;
            }

            gameObject.SetActive(true);

            var contourCorridors = collection.TraceContourCorridors();
            if (contourCorridors == null || contourCorridors.Count == 0) {
                Hide();
                return;
            }

            VisualizationContext context = GetVisualizationContext();
            float baseRadius = GetBaseSphereRadius();
            float surfaceRadius = GetLayerSphereRadius();
            float mapDepth = GetLayerMapDepth();
            float width = lineWidth / Mathf.Max(baseRadius, 0.0001f);

            int resolution = collection.Dual.Resolution;

            _centroids.Clear();

            if (context.IsMollweide) {
                var projectedPieces = new List<(ProjectedPolyline.Piece Piece, bool CloseLoop)>();
                foreach (var corridor in contourCorridors) {
                    if (corridor.OuterLoop.Count < 2) continue;

                    var positions = corridor.OuterLoop.Samples.Select(sample => sample.Position).ToList();
                    ProjectedPolyline projected = VisualizationService.ProjectPolyline(
                        positions,
                        new ProjectedShapeOptions(
                            VisualizationLayer.InteractionPreview,
                            closedLoop: true,
                            duplicateLoopClosureVertex: false));

                    foreach (ProjectedPolyline.Piece piece in projected.Pieces) {
                        if (piece.VertexCount >= 2) {
                            projectedPieces.Add((piece, !projected.IsSplit));
                        }
                    }
                }

                if (projectedPieces.Count == 0) {
                    Hide();
                    return;
                }

                EnsureMeshRendererCount(projectedPieces.Count);

                for (int shapeIdx = 0; shapeIdx < projectedPieces.Count; shapeIdx++) {
                    ProjectedPolyline.Piece piece = projectedPieces[shapeIdx].Piece;
                    bool closeLoop = projectedPieces[shapeIdx].CloseLoop;
                    var meshRenderer = _meshRenderers[shapeIdx];
                    var mesh = _meshes[shapeIdx];

                    int vertexCount = piece.VertexCount;
                    int segmentCount = closeLoop ? vertexCount : vertexCount - 1;
                    if (segmentCount <= 0) {
                        meshRenderer.enabled = false;
                        continue;
                    }

                    var vertices = new Vector3[vertexCount * 2];
                    var triangles = new int[segmentCount * 6];
                    var colors = new Color[vertexCount * 2];

                    Vector2[] projectedVertices = new Vector2[vertexCount];
                    for (int i = 0; i < vertexCount; i++) {
                        projectedVertices[i] = new Vector2(
                            piece.WorldVertices[i].x / Mathf.Max(baseRadius, 0.0001f),
                            piece.WorldVertices[i].y / Mathf.Max(baseRadius, 0.0001f));
                    }

                    Vector2[] vectors = ComputeMapStrokeVectors(projectedVertices, closeLoop);
                    float strokeDenominator = 25f * Mathf.Max(1f, Mathf.Log(Mathf.Max(2, resolution), 2f));
                    for (int i = 0; i < vertexCount; i++) {
                        int vertexBase = i * 2;
                        Vector2 projectedVertex = projectedVertices[i];
                        Vector2 projectedOffset = projectedVertex + (vectors[i] / strokeDenominator);

                        vertices[vertexBase + 0] = piece.WorldVertices[i];
                        vertices[vertexBase + 1] = new Vector3(projectedOffset.x * baseRadius, projectedOffset.y * baseRadius, mapDepth);

                        colors[vertexBase + 0] = color;
                        colors[vertexBase + 1] = color;
                    }

                    for (int i = 0; i < segmentCount; i++) {
                        int next = closeLoop ? (i + 1) % vertexCount : i + 1;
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

                for (int i = projectedPieces.Count; i < _meshRenderers.Count; i++)
                    _meshRenderers[i].enabled = false;
            } else {
                var contourLoops = contourCorridors
                    .Where(corridor => corridor.OuterLoop.Count >= 2)
                    .Select(corridor => corridor.OuterLoop)
                    .ToList();

                if (contourLoops.Count == 0) {
                    Hide();
                    return;
                }

                EnsureMeshRendererCount(contourLoops.Count);

                for (int shapeIdx = 0; shapeIdx < contourLoops.Count; shapeIdx++) {
                    var contour = contourLoops[shapeIdx];
                    var meshRenderer = _meshRenderers[shapeIdx];
                    var mesh = _meshes[shapeIdx];

                    // Calculate centroid
                    var centroid = Double3.zero;
                    foreach (var c in contour.Samples) centroid += c.Position;
                    if (contour.Count > 0) centroid = (centroid / contour.Count).normalized;
                    _centroids.Add(centroid);

                    int segmentCount = contour.Count;
                    var vertices = new Vector3[segmentCount * 2];
                    var triangles = new int[segmentCount * 6];
                    var colors = new Color[segmentCount * 2];

                    // First pass: Calculate vertex positions
                    for (int i = 0; i < segmentCount; i++) {
                        var CA = contour.Samples[i];
                        var A = CA.Position + CA.Vector * (contourOffset * width * (2d * Mathf.Log(resolution, 2)));

                        int vertexBase = i * 2;
                        vertices[vertexBase + 0] = CA.Position.ToVector3() * surfaceRadius;
                        vertices[vertexBase + 1] = A.ToVector3() * surfaceRadius;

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
                }

                // Disable unused mesh renderers
                for (int i = contourLoops.Count; i < _meshRenderers.Count; i++)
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

        private static Vector2[] ComputeMapStrokeVectors(Vector2[] points, bool closedLoop) {
            if (points == null || points.Length == 0) {
                return Array.Empty<Vector2>();
            }

            if (closedLoop && points.Length >= 3) {
                return Mollweide.ComputeOutwardStrokeVectors(points);
            }

            if (points.Length == 1) {
                return new[] { Vector2.up };
            }

            Vector2[] normals = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++) {
                Vector2 normal = Vector2.zero;

                if (i > 0) {
                    normal += Perpendicular(points[i] - points[i - 1]);
                }

                if (i < points.Length - 1) {
                    normal += Perpendicular(points[i + 1] - points[i]);
                }

                normals[i] = normal.sqrMagnitude <= float.Epsilon
                    ? Vector2.up
                    : normal.normalized;
            }

            return normals;
        }

        private static Vector2 Perpendicular(Vector2 direction) {
            if (direction.sqrMagnitude <= float.Epsilon) {
                return Vector2.zero;
            }

            Vector2 normalized = direction.normalized;
            return new Vector2(-normalized.y, normalized.x);
        }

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
