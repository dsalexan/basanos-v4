using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Interaction.Runtime.Rendering;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Interaction.Editor {
    /// <summary>
    /// Scene-view drawer that renders interaction selection and hover regions using CellCollectionRenderer.
    /// Editor-only; auto-subscribes to the first InteractionController found.
    /// </summary>
    [InitializeOnLoad]
    public static class InteractionRegionDrawer {
        #region State

        static InteractionManager _manager;
        static InteractionController _controller => _manager != null ? _manager.controller : null;
        static CellCollectionRenderer _selectionRenderer;

        #endregion

        #region Init

        static InteractionRegionDrawer() {
            EditorApplication.update += EnsureController;
            EditorApplication.playModeStateChanged += _ => Reset();
            AssemblyReloadEvents.beforeAssemblyReload += Reset;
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

            DisposeRenderer();
            _manager = null;
        }

        #endregion

        #region Event handlers

        static void OnSelectedRegionChanged(CellRegionSpec? spec, HashSet<int> cells, int anchorCell, Double3 anchorPosition) {
            UpdateRenderer(spec, cells, Color.black, 20f);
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

        static void UpdateRenderer(CellRegionSpec? spec, HashSet<int> cells, Color color, float lineWidth) {
            if (spec == null || cells == null || cells.Count == 0 || _manager == null || _manager.settings == null) {
                DisposeRenderer();
                return;
            }

            EnsureRenderer(color, lineWidth);

            var dual = Builder.GetOrBuild(spec.Value.Vertex.Resolution);
            var collection = new CellCollection(dual, cells);
            collection.Boundary = collection.TraceBoundary(true);

            _selectionRenderer.Draw(collection);
        }

        static void EnsureRenderer(Color color, float lineWidth) {
            if (_selectionRenderer != null) {
                _selectionRenderer.Color = color;
                _selectionRenderer.LineWidth = lineWidth;
                return;
            }

            var go = new GameObject("InteractionSelectionRenderer");
            go.hideFlags = HideFlags.HideAndDontSave;

            _selectionRenderer = go.AddComponent<CellCollectionRenderer>();
            _selectionRenderer.Settings = _manager?.settings;
            _selectionRenderer.Color = color;
            _selectionRenderer.LineWidth = lineWidth;
        }

        static void DisposeRenderer() {
            if (_selectionRenderer == null) return;
            
            _selectionRenderer.Hide();
            Object.DestroyImmediate(_selectionRenderer.gameObject);
            _selectionRenderer = null;
        }

        #endregion
    }
}
