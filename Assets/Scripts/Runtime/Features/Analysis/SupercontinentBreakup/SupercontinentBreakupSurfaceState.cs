using System;
using System.Collections.Generic;

using Basanos.Runtime.Planet;
using Basanos.Runtime.Planet.Coloring;

using UnityEngine;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    /// <summary>
    /// Shared transient overlay state for Supercontinent Breakup.
    /// When enabled, it paints composition delta diagnostic fills on the shared authored
    /// Supercontinent Breakup colour mode surface.
    /// </summary>
    public static class SupercontinentBreakupSurfaceState {
        public static readonly Color CompositionDeltaFillColor = new(1.0f, 0.62f, 0.08f, 1.0f);

        private static AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> _activeRun;
        private static SupercontinentBreakupVisualizationOptions _activeOptions;
        private static Color[] _cachedFillColors;
        private static readonly HashSet<int> _touchedCellIndices = new();
        private static int _activeResolution = -1;
        private static bool _isActive;

        public static bool IsActive => _isActive && _activeResolution >= 0;

        public static int ActiveResolution => _activeResolution;

        public static bool Activate(
            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> run,
            SupercontinentBreakupVisualizationOptions options) {
            if (run?.Result == null || !run.Result.Success || run.Context.Resolution <= 0) {
                bool hadActiveOverlay = IsActive;
                Clear();
                return hadActiveOverlay;
            }

            _activeRun = run;
            _activeOptions = options ?? new SupercontinentBreakupVisualizationOptions();
            _activeResolution = run.Context.Resolution;
            _isActive = true;

            RebuildSurface();
            return true;
        }

        public static void Clear() {
            _activeRun = null;
            _activeOptions = null;
            _cachedFillColors = null;
            _touchedCellIndices.Clear();
            _activeResolution = -1;
            _isActive = false;
        }

        public static void ApplyOverlay(GridColorSurfaceState surfaceState) {
            if (surfaceState == null ||
                !IsActive ||
                surfaceState.Resolution != _activeResolution ||
                _cachedFillColors == null) {
                return;
            }

            if (surfaceState.RequestedColorMode != PlanetMeshSettings.CellColorMode.SupercontinentBreakup) {
                return;
            }

            if (_touchedCellIndices.Count == 0) {
                return;
            }

            surfaceState.EnableAnalysisSurface(1f);
            foreach (int cellIndex in _touchedCellIndices) {
                if (cellIndex < 0 || cellIndex >= _cachedFillColors.Length) {
                    continue;
                }

                surfaceState.ApplyCellFill(
                    cellIndex,
                    _cachedFillColors[cellIndex],
                    GridColorOverlayLayer.AnalysisOverlay);
            }

        }

        private static void RebuildSurface() {
            _touchedCellIndices.Clear();
            if (_activeRun?.Result == null || _activeResolution <= 0) {
                _cachedFillColors = null;
                return;
            }

            int cellCount = Basanos.Topology.Runtime.DualSubdividedIcosahedron.Dual.NumberOfCells(_activeResolution);
            if (_cachedFillColors == null || _cachedFillColors.Length != cellCount) {
                _cachedFillColors = new Color[cellCount];
            } else {
                Array.Clear(_cachedFillColors, 0, _cachedFillColors.Length);
            }

            if (_activeOptions?.ShowCompositionDeltaFills == true) {
                RebuildCompositionDeltaSurface(_activeRun.Result);
            }
        }

        private static void RebuildCompositionDeltaSurface(SupercontinentBreakupAnalysisResult result) {
            if (result?.CompositionDeltaDiagnostic?.Available != true ||
                result.CompositionDeltaDiagnostic.FilledCellIndices == null ||
                _cachedFillColors == null) {
                return;
            }

            IReadOnlyList<int> filledCellIndices = result.CompositionDeltaDiagnostic.FilledCellIndices;
            for (int index = 0; index < filledCellIndices.Count; index++) {
                int cellIndex = filledCellIndices[index];
                if (cellIndex < 0 || cellIndex >= _cachedFillColors.Length) {
                    continue;
                }

                _cachedFillColors[cellIndex] = CompositionDeltaFillColor;
                _touchedCellIndices.Add(cellIndex);
            }
        }

    }
}
