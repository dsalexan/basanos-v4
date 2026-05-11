using System;
using System.Collections.Generic;
using Basanos.Runtime.Visualization;
using Basanos.Runtime.Visualization.Projection;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Interaction.Runtime.Rendering {
    /// <summary>
    /// Renders small circles (geodesic circles at fixed angular radius) on a Mollweide-projected map.
    /// Handles antimeridian crossing by splitting the circle into multiple polyline segments.
    /// </summary>
    /// <remarks>
    /// Uses SphericalCircle.Generate() for point generation, AntimeridianPolylineSplitter.SplitLoop()
    /// for antimeridian handling, and Mollweide.ProjectPolylineScaled() for 2D projection.
    /// Manages multiple LineRenderer instances to handle split segments.
    /// </remarks>
    public class SmallCircleRenderer : ProjectedShapeRenderer {
        #region Fields

        [Header("Circle Settings")]
        [Tooltip("Number of sample points around the circle.")]
        [SerializeField] private int sampleCount = 128;

        // Pool of LineRenderers for rendering split segments
        private readonly List<LineRenderer> _lineRenderers = new List<LineRenderer>();
        private Material _lineMaterial;

        #endregion

#if UNITY_EDITOR
        #region Editor Cleanup

        /// <summary>
        /// Cleans up hidden SmallCircleRenderer leftovers on domain reload.
        /// </summary>
        static SmallCircleRenderer() {
            EditorApplication.delayCall += CleanupHiddenRenderers;
            AssemblyReloadEvents.beforeAssemblyReload += CleanupHiddenRenderers;
            EditorApplication.quitting += CleanupHiddenRenderers;
        }

        private static void CleanupHiddenRenderers() {
            var objects = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (var obj in objects) {
                if (obj == null) continue;
                if (!obj.name.StartsWith("SmallCircleSegment_")) continue;
                if ((obj.hideFlags & HideFlags.HideAndDontSave) == 0) continue;
                SafeDestroy(obj);
            }
        }

        #endregion
#endif

        #region Public Methods

        /// <summary>
        /// Draws a small circle centered at the given direction vector.
        /// </summary>
        /// <param name="centerDir">Center direction as a unit vector on the sphere.</param>
        /// <param name="angularRadius">Angular radius in radians.</param>
        public void Draw(Double3 centerDir, double angularRadius) {
            gameObject.SetActive(true);
            VisualizationContext context = GetVisualizationContext();

            // 1. Generate circle points
            var circlePoints = Sphere.GenerateSmallCircle(centerDir, angularRadius, sampleCount);
            ProjectedPolyline projected = VisualizationService.ProjectPolyline(
                circlePoints,
                new ProjectedShapeOptions(
                    VisualizationLayer.InteractionPreview,
                    closedLoop: true,
                    duplicateLoopClosureVertex: false));

            if (projected.Pieces.Count == 0) {
                Hide();
                return;
            }

            EnsureLineRendererCount(projected.Pieces.Count);
            bool useLoop = projected.IsClosedLoop && !projected.IsSplit;
            LineAlignment alignment = context.IsMollweide ? LineAlignment.TransformZ : LineAlignment.View;

            for (int i = 0; i < projected.Pieces.Count; i++) {
                ProjectedPolyline.Piece piece = projected.Pieces[i];
                LineRenderer lineRenderer = _lineRenderers[i];
                lineRenderer.enabled = true;
                lineRenderer.alignment = alignment;
                lineRenderer.loop = useLoop;
                lineRenderer.positionCount = piece.VertexCount;

                for (int j = 0; j < piece.VertexCount; j++) {
                    lineRenderer.SetPosition(j, piece.WorldVertices[j]);
                }
            }

            for (int i = projected.Pieces.Count; i < _lineRenderers.Count; i++)
                _lineRenderers[i].enabled = false;
        }

        /// <summary>
        /// Hides all circle segments.
        /// </summary>
        public override void Hide() {
            foreach (var lr in _lineRenderers)
                if (lr != null) lr.enabled = false;

            gameObject.SetActive(false);
        }

        #endregion

        #region Protected Overrides

        protected override void OnColorChanged() {
            foreach (var lr in _lineRenderers) {
                if (lr == null) continue;
                lr.startColor = color;
                lr.endColor = color;
            }
        }

        protected override void OnLineWidthChanged() {
            foreach (var lr in _lineRenderers)
                if (lr != null) lr.widthMultiplier = lineWidth;
        }

        protected override void Cleanup() {
            ClearLineRenderers();
            if (_lineMaterial != null) SafeDestroy(_lineMaterial);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Ensures we have at least the specified number of valid LineRenderer instances.
        /// </summary>
        private void EnsureLineRendererCount(int count) {
            EnsureMaterial();
            
            // Prune destroyed/null references (can happen after domain reload)
            _lineRenderers.RemoveAll(lr => lr == null);

            while (_lineRenderers.Count < count) {
                var go = new GameObject($"SmallCircleSegment_{_lineRenderers.Count}");
                go.hideFlags = HideFlags.HideAndDontSave;
                go.transform.SetParent(transform, false);

                var lr = go.AddComponent<LineRenderer>();
                ConfigureLineRenderer(lr);
                _lineRenderers.Add(lr);
            }
        }

        /// <summary>
        /// Configures a LineRenderer with the current settings.
        /// </summary>
        private void ConfigureLineRenderer(LineRenderer lr) {
            lr.loop = false;
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.TransformZ;
            lr.widthMultiplier = lineWidth;
            lr.startColor = color;
            lr.endColor = color;
            lr.sharedMaterial = _lineMaterial;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
        }

        /// <summary>
        /// Ensures the shared line material exists.
        /// </summary>
        private void EnsureMaterial() {
            if (_lineMaterial != null) return;

            _lineMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
            _lineMaterial.hideFlags = HideFlags.HideAndDontSave;
            _lineMaterial.SetInt("_ZWrite", 0);
            _lineMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            _lineMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            _lineMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _lineMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _lineMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Overlay;
        }

        /// <summary>
        /// Clears all LineRenderer instances.
        /// </summary>
        private void ClearLineRenderers() {
            foreach (var lr in _lineRenderers) {
                if (lr == null) continue;
                SafeDestroy(lr.gameObject);
            }
            _lineRenderers.Clear();
        }

        #endregion
    }
}
