using System;
using System.Collections.Generic;

using UnityEngine;

namespace Basanos.Runtime.Planet.Coloring {
    public enum GridColorOverlayLayer : byte {
        None = 0,
        BaseSemanticColor = 10,
        FeatureLocalSemanticStyle = 25,
        SelectionOverlay = 130,
        AnalysisOverlay = 100,
        FeatureLocalOverlay = 150,
        DebugOverlay = 160
    }

    [Flags]
    public enum GridColorCellOverlayFlags : byte {
        None = 0,
        Hatched = 1 << 0
    }

    /// <summary>
    /// Canonical shared-planet color state addressed by topology rather than by mesh vertex ranges.
    /// </summary>
    public sealed class GridColorSurfaceState {
        static readonly GridColorOverlayLayer[] OverlayPriorityLowToHigh = {
            GridColorOverlayLayer.BaseSemanticColor,
            GridColorOverlayLayer.FeatureLocalSemanticStyle,
            GridColorOverlayLayer.AnalysisOverlay,
            GridColorOverlayLayer.SelectionOverlay,
            GridColorOverlayLayer.FeatureLocalOverlay,
            GridColorOverlayLayer.DebugOverlay
        };

        readonly Color[] _cellFillColors;
        readonly Color[] _directedEdgeBandColors;
        readonly GridColorOverlayLayer[] _cellFillLayers;
        readonly GridColorOverlayLayer[] _directedEdgeBandLayers;
        readonly GridColorCellOverlayFlags[] _cellOverlayFlags;
        readonly List<string> _diagnosticWarnings = new();

        public GridColorSurfaceState(
            int resolution,
            PlanetMeshSettings.CellColorMode requestedColorMode,
            PlanetMeshSettings.CellColorMode effectiveColorMode,
            int cellCount,
            int maxEdgeSlotsPerCell,
            int edgeBandCount) {
            Resolution = resolution;
            RequestedColorMode = requestedColorMode;
            EffectiveColorMode = effectiveColorMode;
            MaxEdgeSlotsPerCell = Math.Max(1, maxEdgeSlotsPerCell);
            EdgeBandCount = Math.Max(1, edgeBandCount);

            _cellFillColors = new Color[Math.Max(0, cellCount)];
            _directedEdgeBandColors = new Color[_cellFillColors.Length * MaxEdgeSlotsPerCell * EdgeBandCount];
            _cellFillLayers = new GridColorOverlayLayer[_cellFillColors.Length];
            _directedEdgeBandLayers = new GridColorOverlayLayer[_directedEdgeBandColors.Length];
            _cellOverlayFlags = new GridColorCellOverlayFlags[_cellFillColors.Length];
        }

        public int Resolution { get; }
        public PlanetMeshSettings.CellColorMode RequestedColorMode { get; }
        public PlanetMeshSettings.CellColorMode EffectiveColorMode { get; }
        public int CellCount => _cellFillColors.Length;
        public int MaxEdgeSlotsPerCell { get; }
        public int EdgeBandCount { get; }
        public bool AnalysisSurfaceEnabled { get; private set; }
        public float ActiveBorderBandThickness { get; private set; } = 1f;
        public static IReadOnlyList<GridColorOverlayLayer> ExplicitOverlayPriorityLowToHigh => OverlayPriorityLowToHigh;

        public Color[] CellFillColors => _cellFillColors;
        public GridColorOverlayLayer[] CellFillLayers => _cellFillLayers;
        public GridColorCellOverlayFlags[] CellOverlayFlags => _cellOverlayFlags;
        public Color[] DirectedEdgeBandColors => _directedEdgeBandColors;
        public GridColorOverlayLayer[] DirectedEdgeBandLayers => _directedEdgeBandLayers;
        public IReadOnlyList<string> DiagnosticWarnings => _diagnosticWarnings;

        public int GetDirectedEdgeBandIndex(int cellIndex, int edgeSlot, int bandIndex) {
            if (cellIndex < 0 || cellIndex >= CellCount) {
                return -1;
            }

            if (edgeSlot < 0 || edgeSlot >= MaxEdgeSlotsPerCell) {
                return -1;
            }

            if (bandIndex < 0 || bandIndex >= EdgeBandCount) {
                return -1;
            }

            return ((cellIndex * MaxEdgeSlotsPerCell) + edgeSlot) * EdgeBandCount + bandIndex;
        }

        public void ApplyCellFill(
            int cellIndex,
            Color color,
            GridColorOverlayLayer layer,
            GridColorCellOverlayFlags flags = GridColorCellOverlayFlags.None) {
            if (cellIndex < 0 || cellIndex >= CellCount) {
                return;
            }

            if (layer < _cellFillLayers[cellIndex]) {
                return;
            }

            _cellFillColors[cellIndex] = color;
            _cellFillLayers[cellIndex] = layer;
            _cellOverlayFlags[cellIndex] = flags;
        }

        public void AddCellOverlayFlags(int cellIndex, GridColorCellOverlayFlags flags) {
            if (cellIndex < 0 || cellIndex >= CellCount) {
                return;
            }

            _cellOverlayFlags[cellIndex] |= flags;
        }

        public void ApplyDirectedEdgeBand(
            int cellIndex,
            int edgeSlot,
            int bandIndex,
            Color color,
            GridColorOverlayLayer layer) {
            int directedEdgeBandIndex = GetDirectedEdgeBandIndex(cellIndex, edgeSlot, bandIndex);
            if (directedEdgeBandIndex < 0) {
                return;
            }

            if (layer < _directedEdgeBandLayers[directedEdgeBandIndex]) {
                return;
            }

            _directedEdgeBandColors[directedEdgeBandIndex] = color;
            _directedEdgeBandLayers[directedEdgeBandIndex] = layer;
        }

        public void EnableAnalysisSurface(float borderBandThickness) {
            AnalysisSurfaceEnabled = true;
            ActiveBorderBandThickness = Mathf.Clamp01(borderBandThickness);
        }

        public void AddDiagnosticWarning(string warning) {
            if (string.IsNullOrWhiteSpace(warning) || _diagnosticWarnings.Contains(warning)) {
                return;
            }

            _diagnosticWarnings.Add(warning);
        }

        public GridColorOverlayLayer GetCellFillLayer(int cellIndex) {
            if (cellIndex < 0 || cellIndex >= CellCount) {
                return GridColorOverlayLayer.None;
            }

            return _cellFillLayers[cellIndex];
        }

        public GridColorOverlayLayer GetDirectedEdgeBandLayer(int cellIndex, int edgeSlot, int bandIndex) {
            int directedEdgeBandIndex = GetDirectedEdgeBandIndex(cellIndex, edgeSlot, bandIndex);
            if (directedEdgeBandIndex < 0) {
                return GridColorOverlayLayer.None;
            }

            return _directedEdgeBandLayers[directedEdgeBandIndex];
        }

        public static string DescribeOverlayLayer(GridColorOverlayLayer layer) {
            return layer switch {
                GridColorOverlayLayer.BaseSemanticColor =>
                    "Base shared authored color from the requested planet color mode.",
                GridColorOverlayLayer.FeatureLocalSemanticStyle =>
                    "Feature-local authored styling such as perimeter or band presentation that stays part of the authored view.",
                GridColorOverlayLayer.SelectionOverlay =>
                    "Transient selection emphasis layered on top of authored color for interaction readout.",
                GridColorOverlayLayer.AnalysisOverlay =>
                    "Transient analysis takeover overlay that temporarily replaces the authored answer over its readout region.",
                GridColorOverlayLayer.FeatureLocalOverlay =>
                    "Transient feature-local overlay for cluster, custom edge, or similar focused emphasis.",
                GridColorOverlayLayer.DebugOverlay =>
                    "Transient debug emphasis with the highest overlay priority.",
                _ =>
                    "No overlay owner recorded."
            };
        }

        public string DescribeCellFillOwner(int cellIndex) {
            return DescribeOverlayLayer(GetCellFillLayer(cellIndex));
        }

        public string DescribeDirectedEdgeBandOwner(int cellIndex, int edgeSlot, int bandIndex) {
            return DescribeOverlayLayer(GetDirectedEdgeBandLayer(cellIndex, edgeSlot, bandIndex));
        }

        public GridColorOverlayLayer GetHighestActiveOverlayLayer() {
            for (int priorityIndex = OverlayPriorityLowToHigh.Length - 1; priorityIndex >= 0; priorityIndex--) {
                GridColorOverlayLayer candidate = OverlayPriorityLowToHigh[priorityIndex];
                if (candidate == GridColorOverlayLayer.BaseSemanticColor ||
                    candidate == GridColorOverlayLayer.FeatureLocalSemanticStyle) {
                    continue;
                }

                if (HasLayerUsage(candidate)) {
                    return candidate;
                }
            }

            return GridColorOverlayLayer.None;
        }

        public string DescribeActiveOverlayOwner() {
            GridColorOverlayLayer layer = GetHighestActiveOverlayLayer();
            return layer == GridColorOverlayLayer.None
                ? "No transient overlay owner is active on the cached shared planet surface."
                : DescribeOverlayLayer(layer);
        }

        bool HasLayerUsage(GridColorOverlayLayer layer) {
            if (layer == GridColorOverlayLayer.None) {
                return false;
            }

            for (int i = 0; i < _cellFillLayers.Length; i++) {
                if (_cellFillLayers[i] == layer) {
                    return true;
                }
            }

            for (int i = 0; i < _directedEdgeBandLayers.Length; i++) {
                if (_directedEdgeBandLayers[i] == layer) {
                    return true;
                }
            }

            return false;
        }

        public Color[] BuildLegacyAnalysisBorderColorArray(int bandIndex = 0) {
            int clampedBandIndex = Mathf.Clamp(bandIndex, 0, EdgeBandCount - 1);
            Color[] legacyBorderColors = new Color[CellCount * MaxEdgeSlotsPerCell];
            for (int cellIndex = 0; cellIndex < CellCount; cellIndex++) {
                for (int edgeSlot = 0; edgeSlot < MaxEdgeSlotsPerCell; edgeSlot++) {
                    int sourceIndex = GetDirectedEdgeBandIndex(cellIndex, edgeSlot, clampedBandIndex);
                    legacyBorderColors[(cellIndex * MaxEdgeSlotsPerCell) + edgeSlot] =
                        sourceIndex >= 0
                            ? _directedEdgeBandColors[sourceIndex]
                            : Color.clear;
                }
            }

            return legacyBorderColors;
        }

        public float[] BuildCellHatchFlags() {
            float[] hatchFlags = new float[CellCount];
            for (int cellIndex = 0; cellIndex < CellCount; cellIndex++) {
                hatchFlags[cellIndex] =
                    (_cellOverlayFlags[cellIndex] & GridColorCellOverlayFlags.Hatched) != 0
                        ? 1f
                        : 0f;
            }

            return hatchFlags;
        }
    }
}
