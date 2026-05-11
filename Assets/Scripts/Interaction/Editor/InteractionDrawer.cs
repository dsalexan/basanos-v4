using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Interaction.Runtime.Rendering;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Interaction.Editor {
    /// <summary>
    /// Editor-only component that manages the selection renderer for brush preview.
    /// Scene-view drawing for all interaction modes is handled by DebugController.
    /// </summary>
    [InitializeOnLoad]
    public static class InteractionDrawer {
        #region State

        static InteractionManager _manager;
        static InteractionController _controller => _manager != null ? _manager.controller : null;
        
        // Selection renderer for brush preview
        static CellCollectionRenderer _selectionRenderer;

        #endregion

        #region Init

        static InteractionDrawer() {
            EditorApplication.update += EnsureController;
            EditorApplication.playModeStateChanged += _ => Reset();
            AssemblyReloadEvents.beforeAssemblyReload += Reset;
        }

        #endregion

        #region Wiring

        static void EnsureController() {
            if (_controller != null) return;

            _manager = Object.FindFirstObjectByType<InteractionManager>();
            if (_controller == null) return;

            // Mode events - hide renderer when not in region mode
            _controller.OnModeEntered += OnModeEntered;
            
            // Region selection events - for brush preview
            _controller.SelectedRegionChanged += OnSelectedRegionChanged;
            _controller.HoveredRegionChanged += OnHoveredRegionChanged;
        }

        static void Reset() {
            if (_controller != null) {
                _controller.OnModeEntered -= OnModeEntered;
                _controller.SelectedRegionChanged -= OnSelectedRegionChanged;
                _controller.HoveredRegionChanged -= OnHoveredRegionChanged;
            }

            DisposeSelectionRenderer();
            _manager = null;
        }

        #endregion

        #region Event Handlers

        static void OnModeEntered(InteractionController.InteractionMode mode) {
            bool showBrushPreview = mode == InteractionController.InteractionMode.RegionSelection
                                 || mode == InteractionController.InteractionMode.PaintBrush;

            if (!showBrushPreview) {
                // For FeatureSelection and PolygonPointCapture, hide all visual feedback
                DisposeSelectionRenderer();
                _manager?.HideBrushPreview();
            } else if (mode == InteractionController.InteractionMode.PaintBrush) {
                // In PaintBrush mode there is no persistent selection contour — hide it
                DisposeSelectionRenderer();
            }
        }

        static void OnSelectedRegionChanged(CellRegionSpec? spec, HashSet<int> cells, int anchorCell, Double3 anchorPosition) {
            // Only show selection contour in RegionSelection mode (not PaintBrush)
            if (_controller?.Mode != InteractionController.InteractionMode.RegionSelection) return;
            UpdateSelectionRenderer(spec, cells, Color.black, 20f);
        }

        static void OnHoveredRegionChanged(CellRegionSpec? spec, HashSet<int> cells) {
            // Brush preview works in both RegionSelection and PaintBrush modes
            bool validMode = _controller?.Mode == InteractionController.InteractionMode.RegionSelection
                          || _controller?.Mode == InteractionController.InteractionMode.PaintBrush;
            if (!validMode) return;
            
            if (_controller == null || !_controller.IsBrushEnabled || spec == null || cells == null || cells.Count == 0 || _manager == null || _manager.settings == null) {
                _manager?.HideBrushPreview();
                return;
            }

            _manager.ShowBrushPreview(spec.Value.Vertex, spec.Value);
        }

        #endregion

        #region Selection Renderer

        static void UpdateSelectionRenderer(CellRegionSpec? spec, HashSet<int> cells, Color color, float lineWidth) {
            if (spec == null || cells == null || cells.Count == 0 || _manager == null || _manager.settings == null) {
                DisposeSelectionRenderer();
                return;
            }

            EnsureSelectionRenderer(color, lineWidth);

            var dual = Builder.GetOrBuild(spec.Value.Vertex.Resolution);
            var collection = new CellCollection(dual, cells);
            collection.Boundary = collection.TraceBoundary(true);

            _selectionRenderer.Draw(collection);
        }

        static void EnsureSelectionRenderer(Color color, float lineWidth) {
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

        static void DisposeSelectionRenderer() {
            if (_selectionRenderer == null) return;
            
            _selectionRenderer.Hide();
            Object.DestroyImmediate(_selectionRenderer.gameObject);
            _selectionRenderer = null;
        }

        #endregion
    }
}
