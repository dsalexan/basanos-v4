using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Runtime;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Selection;
using Basanos.Utilities.Mathematics.Projection;
using UnityEditor;
using UnityEngine;

namespace Basanos.Interaction.Editor {
    /// <summary>
    /// Scene-view drawer that renders interaction selection and hover regions using SphericalPolygonOutline.
    /// Editor-only; auto-subscribes to the first InteractionController found.
    /// </summary>
    [InitializeOnLoad]
    public static class InteractionRegionDrawer {
        #region State

        static InteractionManager _manager;
        static InteractionController _controller => _manager != null ? _manager.controller : null;

        static SphericalPolygonOutline _selectionOutline;

        #endregion

        #region Init

        static InteractionRegionDrawer() {
            EditorApplication.update += EnsureController;
            EditorApplication.playModeStateChanged += _ => Reset();
            SceneView.duringSceneGui += _ => { }; // keep class alive
        }

        #endregion

        #region Wiring

        static void EnsureController() {
            if (_controller != null) return;

            _manager = Object.FindFirstObjectByType<InteractionManager>();
            if (_controller == null) return;

            _controller.SelectedRegionChanged += OnSelectedRegionChanged;
            _controller.HoveredRegionChanged += OnHoveredRegionChanged;
        }

        static void Reset() {
            if (_controller != null) {
                _controller.SelectedRegionChanged -= OnSelectedRegionChanged;
                _controller.HoveredRegionChanged -= OnHoveredRegionChanged;
            }

            DisposeOutline(ref _selectionOutline);

            _manager = null;
        }

        #endregion

        #region Event handlers

        static void OnSelectedRegionChanged(CellRegionSpec? spec, HashSet<int> cells) {
            UpdateOutline(ref _selectionOutline, 20f, spec, cells, Color.black);
        }

        static void OnHoveredRegionChanged(CellRegionSpec? spec, HashSet<int> cells) {
            if (_controller == null || !_controller.IsBrushEnabled || spec == null || cells == null || cells.Count == 0 || _manager == null || _manager.settings == null) {
                _manager?.HideBrushPreview();
                return;
            }

            _manager.ShowBrushPreview(spec.Value.Vertex, spec.Value);
        }

        #endregion

        #region Rendering

        static void UpdateOutline(ref SphericalPolygonOutline outline, float lineWidth, CellRegionSpec? spec, HashSet<int> cells, Color color) {
            if (spec == null || cells == null || cells.Count == 0 || _manager == null || _manager.settings == null) {
                DisposeOutline(ref outline);
                return;
            }

            outline ??= new SphericalPolygonOutline(color, lineWidth);

            float radius = _manager.settings.GetRadius();
            var dual = Basanos.Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(spec.Value.Vertex.Resolution);
            var collection = new CellCollection(dual, cells);
            collection.Boundary = collection.TraceBoundary(true);

            Vector3 center = _manager.sphereTransform != null ? _manager.sphereTransform.position : Vector3.zero;
            outline.UpdateMesh(collection, radius, _manager.settings.ProjectionType, _manager.settings.CentralMeridianOffset, -1f);
        }

        static void HideOutline(SphericalPolygonOutline outline) {
            outline?.Hide();
        }

        static void DisposeOutline(ref SphericalPolygonOutline outline) {
            if (outline == null) return;
            outline.Dispose();
            outline = null;
        }

        #endregion
    }
}

