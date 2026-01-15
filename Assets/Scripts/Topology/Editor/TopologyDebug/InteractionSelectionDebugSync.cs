using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Topology.Editor.TopologyDebug {
    /// <summary>
    /// Syncs Interaction selection to the debug overlay so Scene view redraws follow the current selection.
    /// </summary>
    [InitializeOnLoad]
    public static class InteractionSelectionDebugSync {
        #region State

        static InteractionManager _manager;
        static InteractionController _controller => _manager.controller;

        #endregion

        #region Init

        static InteractionSelectionDebugSync() {
            EditorApplication.update += EnsureState;
            EditorApplication.playModeStateChanged += _ => ResetState();
        }

        #endregion

        #region Wiring

        static void EnsureState() {
            if (_manager != null) return;

            _manager = Object.FindFirstObjectByType<InteractionManager>();
            if (_manager == null) return;

            _controller.SelectedRegionChanged += OnSelectedRegionChanged;
        }

        static void ResetState() {
            if (_manager == null) return;
            _controller.SelectedRegionChanged -= OnSelectedRegionChanged;
            _manager = null;
        }

        #endregion

        #region Handlers

        static void OnSelectedRegionChanged(CellRegionSpec? spec, HashSet<int> cells, int anchorCell, Double3 anchorPosition) {
            if (!spec.HasValue) return;
            UpdateDebugSettings(spec.Value);
        }

        #endregion

        #region Sync

        static void UpdateDebugSettings(CellRegionSpec spec) {
            var settings = DebugSettings.LoadOrCreate();
            if (settings == null || !settings.AutoSyncFromInteraction) return;
            bool dirty = false;

            // VERTEX
            var vertex = spec.Vertex;
            if (settings.FaceID != vertex.Face) { settings.FaceID = vertex.Face; dirty = true; }
            if (settings.I != vertex.i) { settings.I = vertex.i; dirty = true; }
            if (settings.J != vertex.j) { settings.J = vertex.j; dirty = true; }

            // REGION
            int seed = spec.Seed ?? -1;
            if (settings.Seed != seed) { settings.Seed = seed; dirty = true; }

            if (spec.Mode == CellRegionSpec.RegionMode.Growth && spec.GrowthOptions.HasValue) {
                var (radius, randomness) = spec.GrowthOptions.Value;
                if (settings.GrowthRadius != radius) { settings.GrowthRadius = radius; dirty = true; }
                float rnd = (float)randomness;
                if (!Mathf.Approximately(settings.GrowthRandomness, rnd)) { settings.GrowthRandomness = rnd; dirty = true; }
            }

            if (!dirty) return;

            EditorUtility.SetDirty(settings);
            DebugController.SetSettings(settings);
            SceneView.RepaintAll();
        }

        #endregion
    }
}
