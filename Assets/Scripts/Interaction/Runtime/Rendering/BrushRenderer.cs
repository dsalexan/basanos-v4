using System;
using Basanos.Runtime;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Selection;
using Basanos.Topology.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Interaction.Runtime.Rendering {
    /// <summary>
    /// Renders a brush preview on the sphere surface.
    /// Supports both simple circle rendering and region contour rendering.
    /// </summary>
    public class BrushRenderer : MonoBehaviour {
        #region Fields

        [Header("References")]
        [Tooltip("Interaction settings for radius, resolution, and projection type.")]
        [SerializeField] public InteractionSettings interactionSettings;
        
        [Tooltip("Circle renderer for simple brush mode.")]
        [SerializeField] public LineRenderer circleRenderer;

        [Header("Brush Settings")]
        [SerializeField] public BrushMode brushMode = BrushMode.CircleOnSphere;
        
        [Header("Region Contour Settings")]
        public Color contourColor = new Color(0f, 0f, 0f, 0.85f);
        public float contourLineWidth = 2f;
        
        private SphericalPolygonOutline _regionRenderer;

        #endregion

        #region Enums

        public enum BrushMode {
            CircleOnSphere,
            RegionContour
        }

        #endregion

        #region Unity Lifecycle

        private void OnDestroy() {
            _regionRenderer?.Dispose();
            _regionRenderer = null;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Shows the brush at the specified vertex with the given region spec.
        /// </summary>
        public void Show(Vertex centerVertex, CellRegionSpec spec) {
            if (interactionSettings == null) return;
            gameObject.SetActive(true);

            var topology = Basanos.Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(interactionSettings.GetResolution());
            var cells = spec.BuildRegion(topology);
            var collection = new CellCollection(topology, cells);

            switch (brushMode) {
                case BrushMode.CircleOnSphere:
                    DrawCircle(centerVertex, collection);
                    _regionRenderer?.Hide();
                    break;

                case BrushMode.RegionContour:
                    _regionRenderer ??= new SphericalPolygonOutline(contourColor, contourLineWidth);
                    _regionRenderer.UpdateMesh(collection, interactionSettings.GetRadius(), interactionSettings.ProjectionType);
                    
                    if (circleRenderer != null) circleRenderer.enabled = false;
                    break;
            }
        }

        /// <summary>
        /// Hides the brush renderer.
        /// </summary>
        public void Hide() {
            gameObject.SetActive(false);
            if (circleRenderer != null) circleRenderer.enabled = false;
            _regionRenderer?.Hide();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Draws a circle on the sphere surface at the given vertex based on the region extent.
        /// </summary>
        private void DrawCircle(Vertex centerVertex, CellCollection collection) {
            EnsureCircleRenderer();
            if (circleRenderer == null) return;

            float sphereRadius = interactionSettings.GetRadius();
            var centerDir = collection.Primal.GetVertex(centerVertex).normalized;

            double maxAngle = 0d;
            foreach (int cellIndex in collection.Set) {
                var cell = collection.Dual.GetCell(cellIndex);
                if (cell == null) continue;
                double angle = Math.Acos(Math.Clamp(Double3.Dot(centerDir, cell.Centre.normalized), -1d, 1d));
                if (angle > maxAngle) maxAngle = angle;
            }

            // Fallback: approximate a reasonable brush size from growth radius if region is a single cell.
            if (maxAngle <= 0d) {
                int frequency = collection.Primal.Frequency;
                double cellSpacing = (1.051 / Math.Max(1, frequency)) * 0.75; // approximate edge length on unit sphere
                maxAngle = cellSpacing;
            }

            const int segments = 64;
            circleRenderer.positionCount = segments + 1;
            circleRenderer.enabled = true;

            // Build a tangent frame around the center direction.
            Double3 tangent = Double3.Cross(Double3.up, centerDir);
            if (tangent.sqrMagnitude < 1e-6) tangent = Double3.Cross(Double3.forward, centerDir);
            tangent = tangent.normalized;
            Double3 bitangent = Double3.Cross(centerDir, tangent).normalized;

            for (int i = 0; i <= segments; i++) {
                double t = (Math.PI * 2d * i) / segments;
                Double3 offsetDir = (tangent * Math.Cos(t) + bitangent * Math.Sin(t)) * Math.Sin(maxAngle) + centerDir * Math.Cos(maxAngle);
                Vector3 worldPos = (Vector3)(offsetDir.normalized * sphereRadius);
                circleRenderer.SetPosition(i, worldPos);
            }
        }

        /// <summary>
        /// Ensures a LineRenderer exists and is configured for circle rendering.
        /// </summary>
        private void EnsureCircleRenderer() {
            if (circleRenderer == null) {
                circleRenderer = gameObject.GetComponent<LineRenderer>();
                if (circleRenderer == null) circleRenderer = gameObject.AddComponent<LineRenderer>();
                circleRenderer.hideFlags = HideFlags.HideAndDontSave;
            }

            circleRenderer.loop = true;
            circleRenderer.useWorldSpace = true;
            circleRenderer.widthMultiplier = contourLineWidth;
            circleRenderer.startColor = contourColor;
            circleRenderer.endColor = contourColor;
            if (circleRenderer.sharedMaterial == null) {
                var material = new Material(Shader.Find("Sprites/Default"));
                material.hideFlags = HideFlags.HideAndDontSave;
                circleRenderer.sharedMaterial = material;
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// Editor-only cleanup helpers to remove hidden BrushRenderer leftovers on domain reload.
        /// </summary>
        private static class EditorCleanup {
            [InitializeOnLoadMethod]
            private static void Register() {
                EditorApplication.delayCall += CleanupHiddenBrushRenderers;
                AssemblyReloadEvents.beforeAssemblyReload += CleanupHiddenBrushRenderers;
                EditorApplication.quitting += CleanupHiddenBrushRenderers;
            }

            public static void CleanupHiddenBrushRenderers() {
                // FindObjectsOfTypeAll must be deferred out of constructors; delayCall ensures safe timing.
                var objects = Resources.FindObjectsOfTypeAll<GameObject>();
                foreach (var obj in objects) {
                    if (obj == null) continue;
                    if (obj.name != "BrushRenderer") continue;
                    if ((obj.hideFlags & HideFlags.HideAndDontSave) == 0) continue;
                    SafeDestroy(obj);
                }
            }

            private static void SafeDestroy(UnityEngine.Object obj) {
                if (obj == null) return;
                if (!Application.isPlaying) {
                    Object.DestroyImmediate(obj);
                    return;
                }
                Object.Destroy(obj);
            }
        }
#endif

        #endregion
    }
}

