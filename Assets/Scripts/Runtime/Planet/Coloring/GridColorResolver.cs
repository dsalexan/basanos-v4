using System.Collections.Generic;

using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;

using UnityEngine;

namespace Basanos.Runtime.Planet.Coloring {
    /// <summary>
    /// Builds the canonical shared-planet color surface from the current runtime state.
    /// </summary>
    public static class GridColorResolver {
        public static GridColorSurfaceState BuildSurfaceState(
            int resolution,
            PlanetMeshSettings.CellColorMode requestedColorMode,
            HashSet<int> selectedRegionCells = null) {
            Dual dual = Builder.GetOrBuild(resolution);
            if (dual?.Cells == null || dual.Cells.Length == 0) {
                return null;
            }

            PlanetMeshSettings.CellColorMode resolvedRequestedColorMode =
                GridColorModeCatalog.ResolveRuntimeBaseMode(requestedColorMode, out string modeWarning);
            PlanetMeshSettings.CellColorMode effectiveColorMode = resolvedRequestedColorMode;
            GridColorSurfaceState surfaceState = new(
                resolution,
                requestedColorMode,
                effectiveColorMode,
                dual.Cells.Length,
                PlanetMeshSurfaceMetadata.MaxEdgeSlotsPerCell,
                ResolveSharedEdgeBandCount());
            if (!string.IsNullOrWhiteSpace(modeWarning)) {
                surfaceState.AddDiagnosticWarning(modeWarning);
            }

            CellColor.BeginDiagnosticsCapture();
            for (int cellIndex = 0; cellIndex < dual.Cells.Length; cellIndex++) {
                Color fillColor = CellColor.Compute(dual, cellIndex, new CellColor.ComputeOptions {
                    ColorMode = effectiveColorMode,
                    Resolution = resolution
                });
                surfaceState.ApplyCellFill(cellIndex, fillColor, GridColorOverlayLayer.BaseSemanticColor);
            }

            foreach (string warning in CellColor.ConsumeDiagnosticsWarnings()) {
                surfaceState.AddDiagnosticWarning(warning);
            }

            // Shared surface ordering is intentional: authored base cell fills and their diagnostics
            // are complete first, the active analysis overlay provider may then claim transient paint,
            // and selection emphasis remains last so selected cells stay readable above analysis fills.
            ApplyAnalysisSurface(surfaceState);
            ApplySelectionOverlay(surfaceState, effectiveColorMode, selectedRegionCells);
            return surfaceState;
        }

        public static void ApplyAnalysisSurface(GridColorSurfaceState surfaceState) {
            if (surfaceState == null) {
                return;
            }

            GridColorOverlayProviderRegistry.ApplyActiveOverlay(surfaceState);
        }

        static void ApplySelectionOverlay(
            GridColorSurfaceState surfaceState,
            PlanetMeshSettings.CellColorMode baseColorMode,
            HashSet<int> selectedRegionCells) {
            if (surfaceState == null ||
                selectedRegionCells == null ||
                selectedRegionCells.Count == 0 ||
                baseColorMode != PlanetMeshSettings.CellColorMode.CellIndex) {
                return;
            }

            foreach (int cellIndex in selectedRegionCells) {
                surfaceState.ApplyCellFill(
                    cellIndex,
                    CellColor.GenerateBlueGradient(cellIndex),
                    GridColorOverlayLayer.SelectionOverlay);
            }
        }

        public static int ResolveSharedEdgeBandCount() {
            try {
                return Mathf.Max(1, VisualizationService.GetCurrentContext().SharedGridEdgeBandCount);
            } catch {
                return VisualizationSettings.DefaultSharedGridEdgeBandCount;
            }
        }
    }
}
