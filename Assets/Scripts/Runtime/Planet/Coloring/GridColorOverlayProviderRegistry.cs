using System;
using System.Collections.Generic;

using UnityEngine;

namespace Basanos.Runtime.Planet.Coloring {
    /// <summary>
    /// Explicit lifecycle reason passed back to an analysis overlay provider when the shared planet
    /// surface no longer owns that provider as the single active transient overlay.
    /// </summary>
    public enum GridColorOverlayClearReason : byte {
        Explicit = 0,
        VisualizationCleared = 1,
        ResolutionChanged = 2,
        ProviderReplaced = 3
    }

    /// <summary>
    /// Provider-owned legend entry for an analysis overlay row appended to the shared planet surface legend.
    /// The registry keeps the row generic; the provider owns the scientific label, units, and explanation.
    /// </summary>
    public readonly struct GridColorOverlayLegendRow {
        public GridColorOverlayLegendRow(Color color, string label, string description = null) {
            if (string.IsNullOrWhiteSpace(label)) {
                throw new ArgumentException("Legend row label must be provided.", nameof(label));
            }

            Color = color;
            Label = label;
            Description = description;
        }

        public Color Color { get; }

        public string Label { get; }

        public string Description { get; }

        public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    }

    /// <summary>
    /// Generic runtime contract for one analysis-owned overlay that can paint transient cell fills,
    /// cell overlay flags, directed border bands, diagnostics, and legend rows onto the shared planet surface.
    /// </summary>
    public interface IGridColorOverlayProvider {
        string OverlayId { get; }

        string DisplayName { get; }

        bool IsActive { get; }

        bool TryGetActiveResolution(out int resolution);

        IReadOnlyList<GridColorOverlayLegendRow> GetLegendRows();

        void ApplyOverlay(GridColorSurfaceState surfaceState);

        void Clear(GridColorOverlayClearReason reason);
    }

    /// <summary>
    /// Main-thread runtime registry for the single active analysis overlay applied to the shared planet surface.
    /// Analysis providers own their scientific state, caches, resolution meaning, and clear behavior; this registry
    /// only stores the current visualization owner and never requests shared color refreshes on its own.
    /// </summary>
    public static class GridColorOverlayProviderRegistry {
        static readonly IReadOnlyList<GridColorOverlayLegendRow> EmptyLegendRows =
            Array.Empty<GridColorOverlayLegendRow>();

        static IGridColorOverlayProvider _activeProvider;

        public static bool HasActiveProvider => TryGetActiveProvider(out _);

        public static string ActiveOverlayId =>
            TryGetActiveProvider(out IGridColorOverlayProvider provider) ? provider.OverlayId : null;

        public static string ActiveDisplayName =>
            TryGetActiveProvider(out IGridColorOverlayProvider provider) ? provider.DisplayName : null;

        /// <summary>
        /// Sets the single active provider. Replacing a different overlay id clears the old provider so
        /// topology-addressed cell fill and border band caches stay owned by exactly one analysis overlay.
        /// Re-registering the same overlay id only swaps the provider reference, which lets an analysis adapter
        /// refresh its bridge object without discarding the analysis-owned scientific state behind it.
        /// </summary>
        public static bool SetActiveProvider(IGridColorOverlayProvider provider) {
            if (provider == null) {
                return ClearActiveProvider(GridColorOverlayClearReason.Explicit);
            }

            if (string.IsNullOrWhiteSpace(provider.OverlayId)) {
                throw new ArgumentException("Overlay provider id must be provided.", nameof(provider));
            }

            IGridColorOverlayProvider previousProvider = _activeProvider;
            if (previousProvider == null) {
                _activeProvider = provider;
                return true;
            }

            if (string.Equals(previousProvider.OverlayId, provider.OverlayId, StringComparison.Ordinal)) {
                if (ReferenceEquals(previousProvider, provider)) {
                    return false;
                }

                _activeProvider = provider;
                return true;
            }

            previousProvider.Clear(GridColorOverlayClearReason.ProviderReplaced);
            _activeProvider = provider;
            return true;
        }

        public static bool ClearActiveProvider(
            GridColorOverlayClearReason reason = GridColorOverlayClearReason.Explicit) {
            IGridColorOverlayProvider provider = _activeProvider;
            if (provider == null) {
                return false;
            }

            _activeProvider = null;
            provider.Clear(reason);
            return true;
        }

        /// <summary>
        /// Clears the active provider only when the caller still owns the registered overlay id.
        /// Visualization builders use this id-scoped path when hiding their own analysis overlay so
        /// a stale close/clear event cannot remove another analysis that has since claimed the surface.
        /// </summary>
        public static bool ClearActiveProvider(
            string overlayId,
            GridColorOverlayClearReason reason = GridColorOverlayClearReason.Explicit) {
            IGridColorOverlayProvider provider = _activeProvider;
            if (string.IsNullOrWhiteSpace(overlayId) ||
                provider == null ||
                !string.Equals(provider.OverlayId, overlayId, StringComparison.Ordinal)) {
                return false;
            }

            _activeProvider = null;
            provider.Clear(reason);
            return true;
        }

        public static bool TryGetActiveProvider(out IGridColorOverlayProvider provider) {
            provider = _activeProvider;
            if (provider == null) {
                return false;
            }

            if (provider.IsActive) {
                return true;
            }

            // An inactive provider has already dropped or hidden its analysis-owned state. Prune the
            // registry reference without calling Clear again so stale metadata, active resolution, or
            // legend rows cannot leak back into the shared planet surface UI.
            _activeProvider = null;
            provider = null;
            return false;
        }

        public static bool TryGetActiveMetadata(out string overlayId, out string displayName) {
            if (TryGetActiveProvider(out IGridColorOverlayProvider provider)) {
                overlayId = provider.OverlayId;
                displayName = provider.DisplayName;
                return true;
            }

            overlayId = null;
            displayName = null;
            return false;
        }

        public static bool TryGetActiveResolution(out int resolution) {
            resolution = -1;
            return TryGetActiveProvider(out IGridColorOverlayProvider provider) &&
                   provider.TryGetActiveResolution(out resolution) &&
                   resolution >= 0;
        }

        public static IReadOnlyList<GridColorOverlayLegendRow> GetActiveLegendRows() {
            if (!TryGetActiveProvider(out IGridColorOverlayProvider provider)) {
                return EmptyLegendRows;
            }

            return provider.GetLegendRows() ?? EmptyLegendRows;
        }

        /// <summary>
        /// Lets the active provider paint analysis overlay state after authored base cell fills have been
        /// computed. The provider remains responsible for checking resolution compatibility before it writes
        /// cell fills, cell overlay flags, directed border bands, or diagnostics into the surface state.
        /// </summary>
        public static bool ApplyActiveOverlay(GridColorSurfaceState surfaceState) {
            if (surfaceState == null ||
                !TryGetActiveProvider(out IGridColorOverlayProvider provider)) {
                return false;
            }

            provider.ApplyOverlay(surfaceState);
            return true;
        }
    }
}
