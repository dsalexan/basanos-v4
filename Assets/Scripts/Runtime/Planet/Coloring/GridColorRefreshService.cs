using System.Collections.Generic;
using System.Linq;

using UnityEngine;
using UnityObject = UnityEngine.Object;

namespace Basanos.Runtime.Planet.Coloring {
    /// <summary>
    /// Runtime-authoritative owner for shared planet recolor invalidation, rebuild, and upload.
    /// </summary>
    public static class GridColorRefreshService {
        static bool _isInitialized;
        static GridColorSurfaceState _activeSurfaceState;
        static GridColorRefreshReason _lastRefreshReason = GridColorRefreshReason.ManualRecoveryRebuild;
        static readonly HashSet<string> _stickyCompatibilityWarnings = new();
        static readonly List<string> _transientWarnings = new();
        static bool _lastRefreshSucceeded;
        static string _lastRefreshStatus = "No shared planet color refresh has run yet.";

        public static GridColorSurfaceState ActiveSurfaceState => _activeSurfaceState;
        public static GridColorRefreshReason LastRefreshReason => _lastRefreshReason;
        public static bool LastRefreshSucceeded => _lastRefreshSucceeded;
        public static string LastRefreshStatus => _lastRefreshStatus;
        public static IReadOnlyList<string> DiagnosticWarnings =>
            _stickyCompatibilityWarnings.Concat(_transientWarnings).ToArray();

        public static void EnsureInitialized() {
            if (_isInitialized) {
                return;
            }

            PlanetSettings.OnColorModeChanged += HandleColorModeChanged;
            PlanetSettings.OnResolutionChanged += HandleResolutionChanged;
            _isInitialized = true;
        }

        public static bool RequestRefresh(GridColorRefreshReason reason) {
            EnsureInitialized();
            _lastRefreshReason = reason;
            _transientWarnings.Clear();

            InvalidateDerivedState(reason);
            _activeSurfaceState = null;

            PlanetRenderer renderer = UnityObject.FindFirstObjectByType<PlanetRenderer>();
            if (renderer == null) {
                RecordRefreshFailure("No active PlanetRenderer was found for the requested shared planet color refresh.");
                return false;
            }

            if (!TryResolveRefreshInputs(out int resolution, out PlanetMeshSettings.CellColorMode requestedColorMode)) {
                RecordRefreshFailure("Shared planet color refresh could not resolve a valid resolution and color mode input.");
                return false;
            }

            HashSet<int> selectedRegionCells = TryGetSelectedRegionCells();
            GridColorSurfaceState rebuiltState = GridColorResolver.BuildSurfaceState(
                resolution,
                requestedColorMode,
                selectedRegionCells);
            if (rebuiltState == null) {
                RecordRefreshFailure("Shared planet color refresh could not build a topology-addressed surface state for the requested resolution.");
                return false;
            }

            _activeSurfaceState = rebuiltState;
            foreach (string warning in rebuiltState.DiagnosticWarnings) {
                AddTransientWarning(warning);
            }
            renderer.ApplySurfaceState(rebuiltState);
            _lastRefreshSucceeded = true;
            _lastRefreshStatus = "Shared planet color refresh succeeded and updated the active renderer.";

#if UNITY_EDITOR
            UnityEditor.SceneView.RepaintAll();
#endif
            return true;
        }

        static void HandleColorModeChanged(PlanetMeshSettings.CellColorMode newMode) {
            // Authored color-mode changes always remain base-surface changes. Active analysis paint is
            // reapplied by the registered runtime overlay provider during the refresh instead of by
            // swapping in a fake analysis color mode.
            RequestRefresh(GridColorRefreshReason.ColorModeChanged);
        }

        static void HandleResolutionChanged(int _) {
            // Runtime overlay providers own topology-addressed analysis caches such as cell fills and
            // directed border bands. Authored resolution changes invalidate those addresses, so clear
            // the active provider through the registry before resolving refresh inputs or rebuilding.
            GridColorOverlayProviderRegistry.ClearActiveProvider(GridColorOverlayClearReason.ResolutionChanged);
            RequestRefresh(GridColorRefreshReason.ResolutionChanged);
        }

        static void InvalidateDerivedState(GridColorRefreshReason reason) {
            switch (reason) {
                case GridColorRefreshReason.FeatureAuthoringChanged:
                case GridColorRefreshReason.TimelineChanged:
                case GridColorRefreshReason.ResolutionChanged:
                case GridColorRefreshReason.ManualRecoveryRebuild:
                    CellColor.InvalidateFeatureColorCache();
                    CellColor.InvalidatePlateColorCache();
                    break;
            }
        }

        static bool TryResolveRefreshInputs(
            out int resolution,
            out PlanetMeshSettings.CellColorMode requestedColorMode) {
            resolution = -1;
            requestedColorMode = GridColorModeCatalog.DefaultFallbackMode;

            try {
                PlanetSettings settings = PlanetSettings.GetInstance();
                if (settings != null) {
                    resolution = settings.GetResolution();
                    requestedColorMode = settings.GetColorMode();
                }
            } catch {
            }

            // Active analysis overlays may be built against the run resolution that produced their
            // topology-addressed paint. The provider owns that resolution contract, keeping shared
            // refresh infrastructure independent of analysis-specific color modes or surface state.
            if (GridColorOverlayProviderRegistry.TryGetActiveResolution(out int overlayResolution)) {
                resolution = overlayResolution;
            }

            return resolution >= 0;
        }

        static HashSet<int> TryGetSelectedRegionCells() {
            foreach (MonoBehaviour behaviour in UnityObject.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) {
                if (behaviour == null || behaviour.GetType().FullName != "Basanos.Interaction.Runtime.InteractionController") {
                    continue;
                }

                var property = behaviour.GetType().GetProperty("SelectedRegionCells");
                if (property?.GetValue(behaviour) is HashSet<int> selectedRegionCells && selectedRegionCells.Count > 0) {
                    return selectedRegionCells;
                }
            }

            return null;
        }

        public static void ReportCompatibilityShimUsage(string warning) {
            if (string.IsNullOrWhiteSpace(warning)) {
                return;
            }

            _stickyCompatibilityWarnings.Add(warning);
        }

        static void RecordRefreshFailure(string warning) {
            _lastRefreshSucceeded = false;
            _lastRefreshStatus = warning;
            AddTransientWarning(warning);
        }

        static void AddTransientWarning(string warning) {
            if (string.IsNullOrWhiteSpace(warning) || _transientWarnings.Contains(warning)) {
                return;
            }

            _transientWarnings.Add(warning);
        }
    }
}
