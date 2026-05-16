using System;
using System.Collections.Generic;

using Basanos.Runtime.Planet.Coloring;

using UnityEngine;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    /// <summary>
    /// Shared transient overlay state for Supercontinent Breakup.
    /// When enabled, it paints runtime-owned composition delta fills, cluster identity/context overlays,
    /// and a separate deformation-potential layer over the authored shared planet surface through the
    /// generic overlay-provider seam. Cluster fills, internal cluster boundary border bands, labels, and
    /// direction arrows stay categorical cluster context only; deformation-potential border bands/cell
    /// fill encode interface potential score and class only. The editor window only requests this state;
    /// the provider lifecycle owns application and cleanup so edit mode and play mode resolve the same
    /// surface without turning analysis paint into an authored cell color mode.
    /// </summary>
    public static class SupercontinentBreakupSurfaceState {
        static readonly IReadOnlyList<GridColorOverlayLegendRow> EmptyLegendRows =
            Array.Empty<GridColorOverlayLegendRow>();

        public static readonly Color CompositionDeltaFillColor = new(1.0f, 0.62f, 0.08f, 1.0f);
        public static readonly Color InternalClusterBoundaryBorderBandColor = new(0.05f, 0.05f, 0.05f, 1.0f);
        public static readonly Color OpeningPotentialColor = new(0.10f, 0.64f, 1.0f, 1.0f);
        public static readonly Color ClosingPotentialColor = new(0.95f, 0.28f, 0.18f, 1.0f);
        public static readonly Color ShearingPotentialColor = new(0.96f, 0.78f, 0.18f, 1.0f);
        public static readonly Color MixedPotentialColor = new(0.82f, 0.35f, 0.92f, 1.0f);

        /// <summary>
        /// Legacy color aliases retained for editor and cached-call compatibility. The visible product
        /// layer is deformation potential, not the retired deformation-candidate workflow.
        /// </summary>
        public static Color OpeningCandidateColor => OpeningPotentialColor;
        public static Color ClosingCandidateColor => ClosingPotentialColor;
        public static Color ShearCandidateColor => ShearingPotentialColor;
        public static Color MixedCandidateColor => MixedPotentialColor;

        private static AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> _activeRun;
        private static SupercontinentBreakupVisualizationOptions _activeOptions;
        private static Color[] _cachedFillColors;
        private static List<DirectedBorderBandPaint> _cachedInternalClusterBoundaryBorderBands;
        private static List<DirectedBorderBandPaint> _cachedDeformationCandidateBorderBands;
        private static readonly HashSet<int> _touchedCellIndices = new();
        private static readonly HashSet<int> _hatchedCellIndices = new();
        private static bool _hasCompositionDeltaFills;
        private static bool _hasClusterFills;
        private static bool _hasAdjacentCellDeformationPotentialFills;
        private static int _activeResolution = -1;
        private static bool _isActive;

        public static bool IsActive => _isActive && _activeResolution >= 0;

        public static int ActiveResolution => _activeResolution;

        public static bool HasVisibleOverlayContent => IsActive && HasAnyCachedOverlayContent();

        /// <summary>
        /// Replaces the active surface cache for a successful run. Skipped, unavailable, hidden, failed,
        /// cleared, closed-window, and resolution-change paths all route through <see cref="Clear"/> so
        /// cluster fills and directed border band paint cannot remain after their owning run is gone.
        /// </summary>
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

        /// <summary>
        /// Drops every topology-addressed cache owned by this analysis: cell fills, touched-cell indices,
        /// directed border bands, active options, and active resolution. These addresses are valid only
        /// for the run resolution that built them, so provider replacement, explicit visualization clear,
        /// and authored resolution changes must all route here through the provider lifecycle.
        /// </summary>
        public static void Clear() {
            _activeRun = null;
            _activeOptions = null;
            _cachedFillColors = null;
            _cachedInternalClusterBoundaryBorderBands = null;
            _cachedDeformationCandidateBorderBands = null;
            _touchedCellIndices.Clear();
            _hatchedCellIndices.Clear();
            _hasCompositionDeltaFills = false;
            _hasClusterFills = false;
            _hasAdjacentCellDeformationPotentialFills = false;
            _activeResolution = -1;
            _isActive = false;
        }

        public static IReadOnlyList<GridColorOverlayLegendRow> GetLegendRows() {
            if (!HasVisibleOverlayContent) {
                return EmptyLegendRows;
            }

            List<GridColorOverlayLegendRow> rows = new();
            if (_hasClusterFills) {
                rows.Add(new GridColorOverlayLegendRow(
                    ResolveClusterFillColor(0),
                    "Cluster fill",
                    "Stable categorical cell fill for co-moving cluster identity; it does not encode speed, area, or deformation intensity."));
            }

            if (_hasCompositionDeltaFills) {
                rows.Add(new GridColorOverlayLegendRow(
                    CompositionDeltaFillColor,
                    "Composition delta fill",
                    "Cells where the active transmitted-motion field differs from the Level 1 topology-only baseline."));
            }

            if (_hasAdjacentCellDeformationPotentialFills ||
                HasCachedDeformationPotentialBorderBands()) {
                AddDeformationPotentialLegendRows(rows);
            }

            if (HasCachedInternalClusterBoundaryBorderBands()) {
                rows.Add(new GridColorOverlayLegendRow(
                    InternalClusterBoundaryBorderBandColor,
                    "Internal cluster boundary border band",
                    "Interface context between different final co-moving clusters; this is not deformation evidence by itself."));
            }

            return rows.Count > 0 ? rows : EmptyLegendRows;
        }

        public static void ApplyOverlay(GridColorSurfaceState surfaceState) {
            if (surfaceState == null ||
                !HasVisibleOverlayContent ||
                surfaceState.Resolution != _activeResolution ||
                _cachedFillColors == null) {
                return;
            }

            bool hasCellFills = _touchedCellIndices.Count > 0;
            bool hasBorderBands = HasCachedInternalClusterBoundaryBorderBands();
            bool hasDeformationCandidateBorderBands = HasCachedDeformationPotentialBorderBands();
            if (!hasCellFills && !hasBorderBands && !hasDeformationCandidateBorderBands) {
                return;
            }

            surfaceState.EnableAnalysisSurface(1f);
            if (hasCellFills) {
                foreach (int cellIndex in _touchedCellIndices) {
                    if (cellIndex < 0 || cellIndex >= _cachedFillColors.Length) {
                        continue;
                    }

                    surfaceState.ApplyCellFill(
                        cellIndex,
                        _cachedFillColors[cellIndex],
                        GridColorOverlayLayer.AnalysisOverlay,
                        _hatchedCellIndices.Contains(cellIndex)
                            ? GridColorCellOverlayFlags.Hatched
                            : GridColorCellOverlayFlags.None);
                }
            }

            if (hasBorderBands) {
                // Directed border bands are written to the shared surface contract rather than to
                // analysis-owned meshes. PlanetRenderer and FeatureObject then apply the established
                // sphere/Mollweide layering, including the projected map's viewer-facing negative-Z rule.
                for (int paintIndex = 0; paintIndex < _cachedInternalClusterBoundaryBorderBands.Count; paintIndex++) {
                    DirectedBorderBandPaint paint = _cachedInternalClusterBoundaryBorderBands[paintIndex];
                    if (paint.CellIndex < 0 || paint.EdgeSlot < 0) {
                        continue;
                    }

                    for (int bandIndex = 0; bandIndex < surfaceState.EdgeBandCount; bandIndex++) {
                        surfaceState.ApplyDirectedEdgeBand(
                            paint.CellIndex,
                            paint.EdgeSlot,
                            bandIndex,
                            paint.Color,
                            GridColorOverlayLayer.AnalysisOverlay);
                    }
                }
            }

            if (hasDeformationCandidateBorderBands) {
                // Deformation potential is the primary interface interpretation surface, so it claims
                // every available border-band lane when visible. Internal cluster boundary bands remain
                // separate cluster context, but they should not reserve lanes that make potential harder
                // to read.
                for (int paintIndex = 0; paintIndex < _cachedDeformationCandidateBorderBands.Count; paintIndex++) {
                    DirectedBorderBandPaint paint = _cachedDeformationCandidateBorderBands[paintIndex];
                    if (paint.CellIndex < 0 || paint.EdgeSlot < 0) {
                        continue;
                    }

                    int bandCount = Math.Max(1, surfaceState.EdgeBandCount);
                    for (int bandIndex = 0; bandIndex < bandCount; bandIndex++) {
                        surfaceState.ApplyDirectedEdgeBand(
                            paint.CellIndex,
                            paint.EdgeSlot,
                            bandIndex,
                            paint.Color,
                            GridColorOverlayLayer.AnalysisOverlay);
                    }
                }
            }
        }

        private static void RebuildSurface() {
            _touchedCellIndices.Clear();
            _hatchedCellIndices.Clear();
            _cachedInternalClusterBoundaryBorderBands = null;
            _cachedDeformationCandidateBorderBands = null;
            _hasCompositionDeltaFills = false;
            _hasClusterFills = false;
            _hasAdjacentCellDeformationPotentialFills = false;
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

            // Cluster identity owns the shared cell fill when both cluster fills and composition delta
            // fills are enabled. The optional deformation-potential cell fill below is a deliberate
            // inspection overlay and therefore runs after cluster identity so potential-adjacent cells
            // can temporarily switch to the deformation readout.
            if (_activeOptions?.ShowClusterFills == true) {
                RebuildClusterFillSurface(_activeRun.Result);
            }

            if (_activeOptions?.ShowAdjacentCellDeformationPotentialFills == true) {
                RebuildAdjacentCellDeformationCandidateSurface(_activeRun.Result, _activeOptions);
            }

            if (_activeOptions?.ShowInternalClusterBoundaryBorderBands == true) {
                RebuildInternalClusterBoundaryBorderBands(_activeRun.Result);
            }

            if (_activeOptions?.ShowDeformationPotentialBorderBands == true) {
                RebuildDeformationCandidateBorderBands(_activeRun.Result);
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
                _hasCompositionDeltaFills = true;
            }
        }

        private static void RebuildAdjacentCellDeformationCandidateSurface(
            SupercontinentBreakupAnalysisResult result,
            SupercontinentBreakupVisualizationOptions options) {
            if (result?.PerInterfaceReadouts == null ||
                _cachedFillColors == null ||
                options == null ||
                !options.HasAnyEnabledDeformationPotentialClass) {
                return;
            }

            double[] bestScoreByCell = new double[_cachedFillColors.Length];
            SupercontinentBreakupInterfaceDeformationTendency[] bestTendencyByCell =
                new SupercontinentBreakupInterfaceDeformationTendency[_cachedFillColors.Length];

            for (int index = 0; index < result.PerInterfaceReadouts.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = result.PerInterfaceReadouts[index];
                if (!options.MatchesVisibleDeformationPotential(readout, out double score, out var tendency)) {
                    continue;
                }

                UpdateAdjacentCandidateCell(
                    readout.FirstCellIndex,
                    score,
                    tendency,
                    bestScoreByCell,
                    bestTendencyByCell);
                UpdateAdjacentCandidateCell(
                    readout.SecondCellIndex,
                    score,
                    tendency,
                    bestScoreByCell,
                    bestTendencyByCell);
            }

            for (int cellIndex = 0; cellIndex < bestScoreByCell.Length; cellIndex++) {
                double score = bestScoreByCell[cellIndex];
                if (score <= 0d ||
                    bestTendencyByCell[cellIndex] == SupercontinentBreakupInterfaceDeformationTendency.Weak) {
                    continue;
                }

                _cachedFillColors[cellIndex] = ResolveCandidateColor(bestTendencyByCell[cellIndex], score);
                _touchedCellIndices.Add(cellIndex);
                _hatchedCellIndices.Add(cellIndex);
                _hasAdjacentCellDeformationPotentialFills = true;
            }
        }

        private static void RebuildClusterFillSurface(SupercontinentBreakupAnalysisResult result) {
            SupercontinentBreakupClusterResult clusterResult = result?.ClusterResult;
            if (!HasAvailableClusterMemberships(clusterResult) || _cachedFillColors == null) {
                return;
            }

            IReadOnlyList<SupercontinentBreakupClusterMembership> memberships = clusterResult.Memberships;
            for (int membershipIndex = 0; membershipIndex < memberships.Count; membershipIndex++) {
                SupercontinentBreakupClusterMembership membership = memberships[membershipIndex];
                if (membership?.CellIndices == null || membership.CellIndices.Count == 0) {
                    continue;
                }

                Color clusterFillColor = ResolveClusterFillColor(membership.ClusterId);
                for (int cellIndexIndex = 0; cellIndexIndex < membership.CellIndices.Count; cellIndexIndex++) {
                    int cellIndex = membership.CellIndices[cellIndexIndex];
                    if (cellIndex < 0 || cellIndex >= _cachedFillColors.Length) {
                        continue;
                    }

                    _cachedFillColors[cellIndex] = clusterFillColor;
                    _touchedCellIndices.Add(cellIndex);
                    _hasClusterFills = true;
                }
            }
        }

        private static void RebuildInternalClusterBoundaryBorderBands(SupercontinentBreakupAnalysisResult result) {
            SupercontinentBreakupClusterResult clusterResult = result?.ClusterResult;
            if (!HasAvailableClusterMemberships(clusterResult) ||
                clusterResult.InternalClusterBoundaries == null ||
                clusterResult.InternalClusterBoundaries.Count == 0 ||
                result.PerInterfaceReadouts == null) {
                return;
            }

            Dictionary<int, SupercontinentBreakupPerInterfaceReadout> readoutByInterfaceId =
                BuildInterfaceReadoutLookup(result.PerInterfaceReadouts);
            List<DirectedBorderBandPaint> borderBands = new();
            IReadOnlyList<SupercontinentBreakupInternalClusterBoundaryDiagnostic> boundaries =
                clusterResult.InternalClusterBoundaries;
            for (int index = 0; index < boundaries.Count; index++) {
                SupercontinentBreakupInternalClusterBoundaryDiagnostic boundary = boundaries[index];
                if (boundary == null ||
                    !readoutByInterfaceId.TryGetValue(
                        boundary.InterfaceId,
                        out SupercontinentBreakupPerInterfaceReadout readout) ||
                    readout == null) {
                    continue;
                }

                AddDirectedBorderBandPaint(
                    borderBands,
                    readout.FirstCellIndex,
                    readout.FirstEdgeSlot,
                    InternalClusterBoundaryBorderBandColor);
                AddDirectedBorderBandPaint(
                    borderBands,
                    readout.SecondCellIndex,
                    readout.SecondEdgeSlot,
                    InternalClusterBoundaryBorderBandColor);
            }

            _cachedInternalClusterBoundaryBorderBands = borderBands.Count > 0 ? borderBands : null;
        }

        private static void RebuildDeformationCandidateBorderBands(SupercontinentBreakupAnalysisResult result) {
            if (result?.PerInterfaceReadouts == null ||
                result.PerInterfaceReadouts.Count == 0 ||
                _activeOptions == null ||
                !_activeOptions.HasAnyEnabledDeformationPotentialClass) {
                return;
            }

            List<DirectedBorderBandPaint> borderBands = new();
            for (int index = 0; index < result.PerInterfaceReadouts.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = result.PerInterfaceReadouts[index];
                if (!_activeOptions.MatchesVisibleDeformationPotential(
                        readout,
                        out double score,
                        out var tendency)) {
                    continue;
                }

                Color color = ResolveCandidateColor(tendency, score);
                AddDirectedBorderBandPaint(
                    borderBands,
                    readout.FirstCellIndex,
                    readout.FirstEdgeSlot,
                    color);
                AddDirectedBorderBandPaint(
                    borderBands,
                    readout.SecondCellIndex,
                    readout.SecondEdgeSlot,
                    color);
            }

            _cachedDeformationCandidateBorderBands = borderBands.Count > 0 ? borderBands : null;
        }

        private static Dictionary<int, SupercontinentBreakupPerInterfaceReadout> BuildInterfaceReadoutLookup(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> readouts) {
            Dictionary<int, SupercontinentBreakupPerInterfaceReadout> lookup = new();
            if (readouts == null) {
                return lookup;
            }

            for (int index = 0; index < readouts.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = readouts[index];
                if (readout == null || readout.InterfaceId < 0) {
                    continue;
                }

                lookup[readout.InterfaceId] = readout;
            }

            return lookup;
        }

        private static void AddDirectedBorderBandPaint(
            List<DirectedBorderBandPaint> borderBands,
            int cellIndex,
            int edgeSlot,
            Color color) {
            if (borderBands == null || cellIndex < 0 || edgeSlot < 0) {
                return;
            }

            borderBands.Add(new DirectedBorderBandPaint(cellIndex, edgeSlot, color));
        }

        private static void UpdateAdjacentCandidateCell(
            int cellIndex,
            double candidateScore,
            SupercontinentBreakupInterfaceDeformationTendency tendency,
            double[] bestScoreByCell,
            SupercontinentBreakupInterfaceDeformationTendency[] bestTendencyByCell) {
            if (bestScoreByCell == null ||
                bestTendencyByCell == null ||
                cellIndex < 0 ||
                cellIndex >= bestScoreByCell.Length ||
                candidateScore <= bestScoreByCell[cellIndex]) {
                return;
            }

            bestScoreByCell[cellIndex] = Math.Clamp(candidateScore, 0d, 1d);
            bestTendencyByCell[cellIndex] = tendency;
        }

        private static bool HasAvailableClusterMemberships(SupercontinentBreakupClusterResult clusterResult) {
            if (clusterResult?.Memberships == null || clusterResult.Memberships.Count == 0) {
                return false;
            }

            return clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.Derived ||
                   clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField;
        }

        private static bool HasAnyCachedOverlayContent() {
            return _touchedCellIndices.Count > 0 ||
                   HasCachedInternalClusterBoundaryBorderBands() ||
                   HasCachedDeformationPotentialBorderBands();
        }

        private static bool HasCachedInternalClusterBoundaryBorderBands() {
            return _cachedInternalClusterBoundaryBorderBands != null &&
                   _cachedInternalClusterBoundaryBorderBands.Count > 0;
        }

        private static bool HasCachedDeformationPotentialBorderBands() {
            return _cachedDeformationCandidateBorderBands != null &&
                   _cachedDeformationCandidateBorderBands.Count > 0;
        }

        private static void AddDeformationPotentialLegendRows(List<GridColorOverlayLegendRow> rows) {
            if (rows == null || _activeOptions == null) {
                return;
            }

            bool hasBorderBands = HasCachedDeformationPotentialBorderBands();
            bool hasAdjacentCellFills = _hasAdjacentCellDeformationPotentialFills;
            string description = BuildDeformationPotentialLegendDescription(
                hasBorderBands,
                hasAdjacentCellFills);
            if (_activeOptions.ShowOpeningPotential) {
                rows.Add(new GridColorOverlayLegendRow(
                    OpeningPotentialColor,
                    BuildDeformationPotentialLegendLabel(
                        "Opening",
                        hasBorderBands,
                        hasAdjacentCellFills),
                    description));
            }

            if (_activeOptions.ShowClosingPotential) {
                rows.Add(new GridColorOverlayLegendRow(
                    ClosingPotentialColor,
                    BuildDeformationPotentialLegendLabel(
                        "Closing",
                        hasBorderBands,
                        hasAdjacentCellFills),
                    description));
            }

            if (_activeOptions.ShowShearingPotential) {
                rows.Add(new GridColorOverlayLegendRow(
                    ShearingPotentialColor,
                    BuildDeformationPotentialLegendLabel(
                        "Shearing",
                        hasBorderBands,
                        hasAdjacentCellFills),
                    description));
            }

            if (_activeOptions.ShowMixedPotential) {
                rows.Add(new GridColorOverlayLegendRow(
                    MixedPotentialColor,
                    BuildDeformationPotentialLegendLabel(
                        "Mixed",
                        hasBorderBands,
                        hasAdjacentCellFills),
                    description));
            }
        }

        private static string BuildDeformationPotentialLegendLabel(
            string tendencyLabel,
            bool hasBorderBands,
            bool hasAdjacentCellFills) {
            if (hasBorderBands && hasAdjacentCellFills) {
                return $"{tendencyLabel} deformation-potential border band / adjacent fill";
            }

            return hasBorderBands
                ? $"{tendencyLabel} deformation-potential border band"
                : $"{tendencyLabel} deformation-potential adjacent fill";
        }

        private static string BuildDeformationPotentialLegendDescription(
            bool hasBorderBands,
            bool hasAdjacentCellFills) {
            if (hasBorderBands && hasAdjacentCellFills) {
                return "Deformation-potential shared-surface channel on neighboring-cell interfaces; border bands mark interface class and hatched cell fills mark adjacent cells.";
            }

            return hasBorderBands
                ? "Deformation-potential shared-surface channel on neighboring-cell interfaces; border bands mark interface class."
                : "Deformation-potential shared-surface channel on neighboring-cell interfaces; hatched fills mark adjacent cells next to visible potential interfaces.";
        }

        public static Color ResolveClusterFillColor(int clusterId) {
            // Stable categorical colors identify cluster membership only. The hue step avoids adjacent
            // cluster ids collapsing into a one-note ramp and deliberately avoids encoding speed or area.
            const float goldenHueStep = 0.61803398875f;
            int stableIndex = clusterId >= 0 ? clusterId : 0;
            float hue = Mathf.Repeat(0.08f + (stableIndex * goldenHueStep), 1f);
            float saturation = stableIndex % 3 == 0 ? 0.72f : stableIndex % 3 == 1 ? 0.60f : 0.84f;
            float value = stableIndex % 2 == 0 ? 0.90f : 0.78f;
            Color color = Color.HSVToRGB(hue, saturation, value);
            color.a = 1f;
            return color;
        }

        public static Color ResolveCandidateColor(
            SupercontinentBreakupInterfaceDeformationTendency tendency,
            double score) {
            Color target = tendency switch {
                SupercontinentBreakupInterfaceDeformationTendency.Opening => OpeningPotentialColor,
                SupercontinentBreakupInterfaceDeformationTendency.Closing => ClosingPotentialColor,
                SupercontinentBreakupInterfaceDeformationTendency.Shearing => ShearingPotentialColor,
                SupercontinentBreakupInterfaceDeformationTendency.Mixed => MixedPotentialColor,
                _ => new Color(0.32f, 0.32f, 0.32f, 1f)
            };
            float intensity = Mathf.Clamp01((float)score);
            Color low = new(0.18f, 0.18f, 0.18f, 1f);
            Color color = Color.Lerp(low, target, Mathf.Lerp(0.35f, 1f, intensity));
            color.a = Mathf.Lerp(0.45f, 0.95f, intensity);
            return color;
        }

        private readonly struct DirectedBorderBandPaint {
            public DirectedBorderBandPaint(int cellIndex, int edgeSlot, Color color) {
                CellIndex = cellIndex;
                EdgeSlot = edgeSlot;
                Color = color;
            }

            public int CellIndex { get; }
            public int EdgeSlot { get; }
            public Color Color { get; }
        }

    }
}
