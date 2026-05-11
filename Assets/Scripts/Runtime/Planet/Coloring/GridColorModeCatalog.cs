using System;
using System.Collections.Generic;

namespace Basanos.Runtime.Planet.Coloring {
    /// <summary>
    /// Shared catalog for authored shared-grid color modes and the legacy modes that are now internal-only.
    /// </summary>
    public static class GridColorModeCatalog {
        static readonly PlanetMeshSettings.CellColorMode[] UserFacingSelectableModes = {
            PlanetMeshSettings.CellColorMode.CellIndex,
            PlanetMeshSettings.CellColorMode.Stiffness,
            PlanetMeshSettings.CellColorMode.Thickness,
            PlanetMeshSettings.CellColorMode.Features,
            PlanetMeshSettings.CellColorMode.Basement,
            PlanetMeshSettings.CellColorMode.ContinentalKind,
            PlanetMeshSettings.CellColorMode.SedimentThickness,
            PlanetMeshSettings.CellColorMode.OceanicAge,
            PlanetMeshSettings.CellColorMode.TensileStrength,
            PlanetMeshSettings.CellColorMode.Cohesion,
            PlanetMeshSettings.CellColorMode.FrictionCoeff,
            PlanetMeshSettings.CellColorMode.CompressYield,
            PlanetMeshSettings.CellColorMode.Temperature,
            PlanetMeshSettings.CellColorMode.Hydration,
            PlanetMeshSettings.CellColorMode.Plate,
            PlanetMeshSettings.CellColorMode.CrustType,
            PlanetMeshSettings.CellColorMode.SupercontinentBreakup,
            PlanetMeshSettings.CellColorMode.NormalStiffness,
            PlanetMeshSettings.CellColorMode.TangentialStiffness,
            PlanetMeshSettings.CellColorMode.LithosphereThickness,
            PlanetMeshSettings.CellColorMode.RigidUpperMantleThickness,
            PlanetMeshSettings.CellColorMode.GeothermalGradient,
            PlanetMeshSettings.CellColorMode.PorePressureRatio,
            PlanetMeshSettings.CellColorMode.Debug
        };

        public const PlanetMeshSettings.CellColorMode DefaultFallbackMode =
            PlanetMeshSettings.CellColorMode.CellIndex;

        public static IReadOnlyList<PlanetMeshSettings.CellColorMode> SelectableModes => UserFacingSelectableModes;

        public static bool IsUserFacingSelectable(PlanetMeshSettings.CellColorMode mode) {
            return Array.IndexOf(UserFacingSelectableModes, mode) >= 0;
        }

        public static bool IsAnalysisVisualizationMode(PlanetMeshSettings.CellColorMode mode) {
            return mode == PlanetMeshSettings.CellColorMode.SupercontinentBreakup;
        }

        public static PlanetMeshSettings.CellColorMode ResolveRuntimeBaseMode(
            PlanetMeshSettings.CellColorMode requestedMode,
            out string warning,
            bool allowInternalOnly = false) {
            warning = null;

            if (IsUserFacingSelectable(requestedMode)) {
                return requestedMode;
            }

            if (IsAnalysisVisualizationMode(requestedMode)) {
                return requestedMode;
            }

            if (allowInternalOnly && requestedMode == PlanetMeshSettings.CellColorMode.Clustering) {
                return requestedMode;
            }

            warning = GetUnsupportedSelectionMessage(requestedMode);
            return DefaultFallbackMode;
        }

        public static string GetUnsupportedSelectionMessage(PlanetMeshSettings.CellColorMode mode) {
            return mode switch {
                PlanetMeshSettings.CellColorMode.DensityProxy =>
                    "Requested shared color mode 'DensityProxy' no longer has a canonical shared implementation. Live coloring now falls back to 'CellIndex', and the mode is hidden from authored dropdowns.",
                PlanetMeshSettings.CellColorMode.Clustering =>
                    "Requested shared color mode 'Clustering' is now internal-only for transient feature-local cluster emphasis. Live authored/shared coloring now falls back to 'CellIndex', and the mode is hidden from authored dropdowns.",
                _ =>
                    $"Requested shared color mode '{mode}' is not supported by the authored shared-grid surface. Live coloring now falls back to '{DefaultFallbackMode}'."
            };
        }
    }

    /// <summary>
    /// Shared transient ownership record for analysis-driven shared-grid recolor takeovers.
    /// Analyses that visualize via shared cell colouring keep their dedicated analysis mode active
    /// in the runtime refresh path while preserving the user's current authored base mode underneath.
    /// </summary>
    public static class AnalysisVisualizationColorModeState {
        private static string _activeAnalysisId;
        private static PlanetMeshSettings.CellColorMode _requestedColorMode = GridColorModeCatalog.DefaultFallbackMode;
        private static PlanetMeshSettings.CellColorMode _capturedBaseColorMode = GridColorModeCatalog.DefaultFallbackMode;

        public static bool IsActive => !string.IsNullOrWhiteSpace(_activeAnalysisId);

        public static string ActiveAnalysisId => _activeAnalysisId;

        public static PlanetMeshSettings.CellColorMode RequestedColorMode => _requestedColorMode;

        public static PlanetMeshSettings.CellColorMode CapturedBaseColorMode => _capturedBaseColorMode;

        public static bool TryGetRequestedColorMode(out PlanetMeshSettings.CellColorMode requestedColorMode) {
            if (IsActive) {
                requestedColorMode = _requestedColorMode;
                return true;
            }

            requestedColorMode = GridColorModeCatalog.DefaultFallbackMode;
            return false;
        }

        public static PlanetMeshSettings.CellColorMode ResolveBaseColorMode(
            PlanetMeshSettings.CellColorMode requestedMode) {
            if (!IsActive ||
                requestedMode != _requestedColorMode ||
                !GridColorModeCatalog.IsAnalysisVisualizationMode(requestedMode)) {
                return requestedMode;
            }

            return _capturedBaseColorMode == _requestedColorMode
                ? GridColorModeCatalog.DefaultFallbackMode
                : _capturedBaseColorMode;
        }

        public static void NoteAuthoredColorModeChanged(
            PlanetMeshSettings.CellColorMode authoredColorMode) {
            if (!IsActive ||
                GridColorModeCatalog.IsAnalysisVisualizationMode(authoredColorMode)) {
                return;
            }

            _capturedBaseColorMode = ResolveRestorableBaseColorMode(authoredColorMode);
        }

        public static bool Activate(
            string analysisId,
            PlanetMeshSettings.CellColorMode requestedColorMode,
            PlanetMeshSettings.CellColorMode authoredBaseColorMode) {
            if (string.IsNullOrWhiteSpace(analysisId)) {
                throw new ArgumentException("Analysis id must be provided.", nameof(analysisId));
            }

            if (!GridColorModeCatalog.IsAnalysisVisualizationMode(requestedColorMode)) {
                throw new ArgumentException(
                    $"Color mode '{requestedColorMode}' is not registered as an analysis visualization mode.",
                    nameof(requestedColorMode));
            }

            PlanetMeshSettings.CellColorMode resolvedBaseColorMode = ResolveRestorableBaseColorMode(authoredBaseColorMode);
            bool changed = !string.Equals(_activeAnalysisId, analysisId, StringComparison.Ordinal) ||
                           _requestedColorMode != requestedColorMode ||
                           _capturedBaseColorMode != resolvedBaseColorMode;

            _activeAnalysisId = analysisId;
            _requestedColorMode = requestedColorMode;
            _capturedBaseColorMode = resolvedBaseColorMode;
            return changed;
        }

        public static bool Clear(string analysisId) {
            if (!IsActive) {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(analysisId) &&
                !string.Equals(_activeAnalysisId, analysisId, StringComparison.Ordinal)) {
                return false;
            }

            _activeAnalysisId = null;
            _requestedColorMode = GridColorModeCatalog.DefaultFallbackMode;
            _capturedBaseColorMode = GridColorModeCatalog.DefaultFallbackMode;
            return true;
        }

        private static PlanetMeshSettings.CellColorMode ResolveRestorableBaseColorMode(
            PlanetMeshSettings.CellColorMode authoredBaseColorMode) {
            PlanetMeshSettings.CellColorMode unwrappedMode = ResolveBaseColorMode(authoredBaseColorMode);
            PlanetMeshSettings.CellColorMode runtimeMode = GridColorModeCatalog.ResolveRuntimeBaseMode(
                unwrappedMode,
                out _);
            return GridColorModeCatalog.IsAnalysisVisualizationMode(runtimeMode)
                ? GridColorModeCatalog.DefaultFallbackMode
                : runtimeMode;
        }
    }
}
