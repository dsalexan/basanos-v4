using System.Collections.Generic;

using Basanos.Runtime.Planet.Coloring;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    /// <summary>
    /// Generic shared-surface adapter for Supercontinent Breakup. The registry only sees this provider
    /// contract; the analysis-owned <see cref="SupercontinentBreakupSurfaceState"/> remains responsible
    /// for scientific options, topology-addressed cell fills, directed border bands, and cache cleanup.
    /// </summary>
    public sealed class SupercontinentBreakupGridColorOverlayProvider : IGridColorOverlayProvider {
        public static readonly SupercontinentBreakupGridColorOverlayProvider Instance = new();

        private SupercontinentBreakupGridColorOverlayProvider() {
        }

        public string OverlayId => SupercontinentBreakupAnalysis.Id;

        public string DisplayName => SupercontinentBreakupAnalysis.Descriptor.DisplayName;

        public bool IsActive => SupercontinentBreakupSurfaceState.HasVisibleOverlayContent;

        public bool TryGetActiveResolution(out int resolution) {
            resolution = SupercontinentBreakupSurfaceState.ActiveResolution;
            return SupercontinentBreakupSurfaceState.HasVisibleOverlayContent && resolution >= 0;
        }

        public IReadOnlyList<GridColorOverlayLegendRow> GetLegendRows() {
            return SupercontinentBreakupSurfaceState.GetLegendRows();
        }

        public void ApplyOverlay(GridColorSurfaceState surfaceState) {
            SupercontinentBreakupSurfaceState.ApplyOverlay(surfaceState);
        }

        public void Clear(GridColorOverlayClearReason reason) {
            _ = reason;
            SupercontinentBreakupSurfaceState.Clear();
        }
    }
}
