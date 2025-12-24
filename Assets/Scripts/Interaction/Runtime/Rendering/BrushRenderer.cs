using System;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Interaction.Runtime.Rendering {
    /// <summary>
    /// Renders a brush preview on the sphere surface.
    /// Supports both simple circle rendering (with antimeridian handling) and region contour rendering.
    /// </summary>
    /// <remarks>
    /// This is a composite renderer that delegates to SmallCircleRenderer or CellCollectionRenderer
    /// based on the configured brush mode.
    /// </remarks>
    public class BrushRenderer : MonoBehaviour {
        #region Fields

        [Header("References")]
        [Tooltip("Interaction settings for radius, resolution, and projection type.")]
        [SerializeField] public InteractionSettings interactionSettings;

        [Header("Brush Settings")]
        [SerializeField] public BrushMode brushMode = BrushMode.Circle;

        [Header("Appearance")]
        [SerializeField] public Color color = new Color(0f, 0f, 0f, 0.85f);
        [SerializeField] public float lineWidth = 2f;

        private SmallCircleRenderer _circleRenderer;
        private CellCollectionRenderer _contourRenderer;

        #endregion

        #region Enums

        public enum BrushMode {
            Circle,
            Contour
        }

        #endregion

        #region Unity Lifecycle

        private void OnDestroy() {
            if (_circleRenderer != null) SafeDestroy(_circleRenderer.gameObject);
            if (_contourRenderer != null) SafeDestroy(_contourRenderer.gameObject);
            _circleRenderer = null;
            _contourRenderer = null;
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
                case BrushMode.Circle:
                    EnsureCircleRenderer();
                    _contourRenderer?.Hide();

                    var centerDir = collection.Primal.GetVertex(centerVertex).normalized;
                    // var cell = collection.Dual.Cells[71]; 
                    // centerDir = cell.Centre.normalized;
                    
                    double maxAngle = ComputeMaxAngle(centerDir, collection);
                    // maxAngle = ComputeMaxAngle(centerDir, new CellCollection(topology, cell.Index));
                    // maxAngle = 30 * Double3.Deg2Rad;
                    
                    _circleRenderer.Draw(centerDir, maxAngle);
                    break;

                case BrushMode.Contour:
                    EnsureContourRenderer();
                    _circleRenderer?.Hide();

                    _contourRenderer.Draw(collection);
                    break;
            }
        }

        /// <summary>
        /// Hides the brush renderer.
        /// </summary>
        public void Hide() {
            gameObject.SetActive(false);
            _circleRenderer?.Hide();
            _contourRenderer?.Hide();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Computes the maximum angular extent of the region around the center direction.
        /// </summary>
        private static double ComputeMaxAngle(Double3 centerDir, CellCollection collection) {
            double maxAngle = 0d;
            foreach (int cellIndex in collection.Set) {
                var cell = collection.Dual.GetCell(cellIndex);
                if (cell == null) continue;
                double angle = Math.Acos(Math.Clamp(Double3.Dot(centerDir, cell.Centre.normalized), -1d, 1d));
                if (angle > maxAngle) maxAngle = angle;
            }

            if (maxAngle > 0d) return maxAngle;

            int frequency = collection.Primal.Frequency;
            double cellSpacing = (1.051 / Math.Max(1, frequency)) * 0.75;
            return cellSpacing;
        }

        /// <summary>
        /// Ensures the SmallCircleRenderer exists and is configured.
        /// </summary>
        private void EnsureCircleRenderer() {
            if (_circleRenderer != null) return;

            var go = new GameObject("BrushCircle");
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(transform, false);

            _circleRenderer = go.AddComponent<SmallCircleRenderer>();
            _circleRenderer.Settings = interactionSettings;
            _circleRenderer.Color = color;
            _circleRenderer.LineWidth = lineWidth;
        }

        /// <summary>
        /// Ensures the CellCollectionRenderer exists and is configured.
        /// </summary>
        private void EnsureContourRenderer() {
            if (_contourRenderer != null) return;

            var go = new GameObject("BrushContour");
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(transform, false);

            _contourRenderer = go.AddComponent<CellCollectionRenderer>();
            _contourRenderer.Settings = interactionSettings;
            _contourRenderer.Color = color;
            _contourRenderer.LineWidth = lineWidth;
        }

        /// <summary>
        /// Safely destroys a Unity object.
        /// </summary>
        private static void SafeDestroy(UnityEngine.Object obj) {
            if (obj == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying) {
                DestroyImmediate(obj);
                return;
            }
#endif
            Destroy(obj);
        }

        #endregion

#if UNITY_EDITOR
        #region Editor Cleanup

        /// <summary>
        /// Editor-only cleanup helpers to remove hidden BrushRenderer leftovers on domain reload.
        /// </summary>
        [InitializeOnLoad]
        private static class EditorCleanup {
            static EditorCleanup() {
                EditorApplication.delayCall += CleanupHiddenBrushRenderers;
                AssemblyReloadEvents.beforeAssemblyReload += CleanupHiddenBrushRenderers;
                EditorApplication.quitting += CleanupHiddenBrushRenderers;
            }

            public static void CleanupHiddenBrushRenderers() {
                var objects = Resources.FindObjectsOfTypeAll<GameObject>();
                foreach (var obj in objects) {
                    if (obj == null) continue;
                    if (obj.name != "BrushRenderer" && obj.name != "BrushCircle" && obj.name != "BrushContour") continue;
                    if ((obj.hideFlags & HideFlags.HideAndDontSave) == 0) continue;
                    SafeDestroy(obj);
                }
            }
        }

        #endregion
#endif
    }
}
