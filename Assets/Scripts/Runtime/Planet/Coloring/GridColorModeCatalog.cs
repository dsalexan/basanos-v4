using System;
using System.Collections.Generic;

namespace Basanos.Runtime.Planet.Coloring {
    /// <summary>
    /// Shared catalog for authored shared-grid base color modes and the legacy modes that are now
    /// internal-only. Analysis overlays are runtime providers layered onto <see cref="GridColorSurfaceState"/>;
    /// they are deliberately not selectable, hidden, or compatibility color modes in this catalog.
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

        public static PlanetMeshSettings.CellColorMode ResolveRuntimeBaseMode(
            PlanetMeshSettings.CellColorMode requestedMode,
            out string warning,
            bool allowInternalOnly = false) {
            warning = null;

            if (IsUserFacingSelectable(requestedMode)) {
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
}
