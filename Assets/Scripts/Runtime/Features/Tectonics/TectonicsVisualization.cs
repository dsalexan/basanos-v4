using System.Collections.Generic;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using UnityEngine;

namespace Basanos.Runtime.Features.Tectonics {
    /// <summary>
    /// Adapter for visualizing TectonicsState data on the planet mesh.
    /// Provides coloring functions for cells and boundaries.
    /// </summary>
    public static class TectonicsVisualization {
        
        #region Color Palettes
        
        private static readonly Color[] PlateColors = {
            new Color(0.90f, 0.30f, 0.30f),
            new Color(0.30f, 0.70f, 0.90f),
            new Color(0.30f, 0.85f, 0.40f),
            new Color(0.95f, 0.75f, 0.20f),
            new Color(0.70f, 0.35f, 0.85f),
            new Color(0.95f, 0.55f, 0.20f),
            new Color(0.40f, 0.85f, 0.85f),
            new Color(0.95f, 0.45f, 0.70f),
            new Color(0.55f, 0.55f, 0.35f),
            new Color(0.70f, 0.55f, 0.40f),
            new Color(0.50f, 0.75f, 0.50f),
            new Color(0.75f, 0.60f, 0.85f),
            new Color(0.40f, 0.50f, 0.70f),
            new Color(0.85f, 0.65f, 0.65f),
            new Color(0.60f, 0.75f, 0.35f),
            new Color(0.45f, 0.45f, 0.65f)
        };
        
        /// <summary>Color for craton basement.</summary>
        public static readonly Color CratonColor = new Color(0.85f, 0.75f, 0.55f);
        
        /// <summary>Color for continental basement (non-craton).</summary>
        public static readonly Color ContinentalColor = new Color(0.65f, 0.80f, 0.55f);
        
        /// <summary>Color for oceanic basement.</summary>
        public static readonly Color OceanicColor = new Color(0.25f, 0.45f, 0.70f);
        
        public static readonly Dictionary<BoundaryType, Color> BoundaryTypeColors = new() {
            { BoundaryType.Subduction, new Color(0.90f, 0.20f, 0.20f) },
            { BoundaryType.Collision, new Color(0.85f, 0.65f, 0.10f) },
            { BoundaryType.Ridge, new Color(0.20f, 0.70f, 0.90f) },
            { BoundaryType.Transform, new Color(0.60f, 0.60f, 0.60f) }
        };
        
        #endregion
        
        #region Cell Coloring
        
        public static Color GetPlateColor(int plateIndex) {
            if (plateIndex < 0) return Color.black;
            return PlateColors[plateIndex % PlateColors.Length];
        }
        
        /// <summary>
        /// Gets the color for a cell based on its crustal basement and continental kind.
        /// </summary>
        public static Color GetCrustTypeColor(CrustalBasementType basement, ContinentalKind kind) {
            if (basement == CrustalBasementType.Oceanic) return OceanicColor;
            return kind == ContinentalKind.Craton ? CratonColor : ContinentalColor;
        }
        
        /// <summary>
        /// Gets the color for a MaterialData based on its crustal properties.
        /// </summary>
        public static Color GetCrustTypeColor(MaterialData data) {
            return GetCrustTypeColor(data.CrustalBasement, data.ContinentalKind);
        }
        
        public static Color GetOceanAgeColor(float oceanAge, float maxAge = 100f) {
            if (oceanAge < 0) return Color.gray;
            float t = Mathf.Clamp01(oceanAge / maxAge);
            return Color.Lerp(new Color(0.6f, 0.85f, 1.0f), new Color(0.1f, 0.2f, 0.5f), t);
        }
        
        public static Color GetThicknessColor(float thickness, float maxThickness = 50f) {
            float t = Mathf.Clamp01(thickness / maxThickness);
            return Color.Lerp(new Color(0.2f, 0.5f, 0.9f), new Color(0.9f, 0.3f, 0.2f), t);
        }
        
        #endregion
        
        #region Boundary Visualization
        
        public static Color GetBoundaryColor(BoundaryType type) {
            return BoundaryTypeColors.TryGetValue(type, out var color) ? color : Color.white;
        }
        
        public static List<(Vector3 start, Vector3 end, Color color)> GetBoundaryLines(
            Dual dual, TectonicsState state, float radius = 1.0f) {
            
            var lines = new List<(Vector3, Vector3, Color)>();
            var processedEdges = new HashSet<(int, int)>();
            
            foreach (var boundary in state.Boundaries) {
                var edgeKey = boundary.FromCell < boundary.ToCell 
                    ? (boundary.FromCell, boundary.ToCell)
                    : (boundary.ToCell, boundary.FromCell);
                
                if (!processedEdges.Add(edgeKey)) continue;
                
                Vector3 start = (Vector3)dual.Cells[boundary.FromCell].Centre * radius;
                Vector3 end = (Vector3)dual.Cells[boundary.ToCell].Centre * radius;
                Color color = GetBoundaryColor(boundary.Type);
                
                lines.Add((start, end, color));
            }
            
            return lines;
        }
        
        public static List<(Vector3 position, Vector3 direction, Color color)> GetSubductionIndicators(
            Dual dual, TectonicsState state, float radius = 1.0f) {
            
            var indicators = new List<(Vector3, Vector3, Color)>();
            var processedEdges = new HashSet<(int, int)>();
            
            foreach (var boundary in state.Boundaries) {
                if (boundary.Type != BoundaryType.Subduction) continue;
                
                var edgeKey = boundary.FromCell < boundary.ToCell 
                    ? (boundary.FromCell, boundary.ToCell)
                    : (boundary.ToCell, boundary.FromCell);
                
                if (!processedEdges.Add(edgeKey)) continue;
                
                Vector3 fromPos = (Vector3)dual.Cells[boundary.FromCell].Centre * radius;
                Vector3 toPos = (Vector3)dual.Cells[boundary.ToCell].Centre * radius;
                Vector3 midpoint = (fromPos + toPos) * 0.5f;
                
                Vector3 direction = boundary.FromSubducts 
                    ? (toPos - fromPos).normalized 
                    : (fromPos - toPos).normalized;
                
                indicators.Add((midpoint, direction, BoundaryTypeColors[BoundaryType.Subduction]));
            }
            
            return indicators;
        }
        
        #endregion
        
        #region Cell Color Arrays
        
        /// <summary>
        /// Builds a plate color array from TectonicsState using plate Feature colors.
        /// </summary>
        public static Color[] BuildPlateColorArray(TectonicsState state) {
            var colors = new Color[state.CellCount];
            for (int i = 0; i < state.CellCount; i++) {
                var plateFeatureId = state.GetCellPlateId(i);
                var plate = state.GetPlateFeature(plateFeatureId);
                colors[i] = plate?.VisualColor ?? Color.black;
            }
            return colors;
        }
        
        /// <summary>
        /// Builds a crust type color array from PlanetDataStore.
        /// </summary>
        public static Color[] BuildCrustTypeColorArray(PlanetDataStore dataStore) {
            var colors = new Color[dataStore.CellCount];
            var allData = dataStore.GetAllData();
            foreach (var kvp in allData) {
                colors[kvp.Key] = GetCrustTypeColor(kvp.Value);
            }
            return colors;
        }
        
        /// <summary>
        /// Builds an ocean age color array from PlanetDataStore.
        /// </summary>
        public static Color[] BuildOceanAgeColorArray(PlanetDataStore dataStore, float maxAge = 100f) {
            var colors = new Color[dataStore.CellCount];
            var allData = dataStore.GetAllData();
            foreach (var kvp in allData) {
                if (kvp.Value.IsOceanic) {
                    colors[kvp.Key] = GetOceanAgeColor(kvp.Value.OceanAge, maxAge);
                } else {
                    colors[kvp.Key] = GetCrustTypeColor(kvp.Value);
                }
            }
            return colors;
        }
        
        /// <summary>
        /// Builds a crust type color array from a cell data dictionary (for preview without store).
        /// </summary>
        public static Color[] BuildCrustTypeColorArray(Dictionary<int, MaterialData> cellData) {
            if (cellData.Count == 0) return new Color[0];
            
            int maxIndex = 0;
            foreach (var key in cellData.Keys) {
                if (key > maxIndex) maxIndex = key;
            }
            
            var colors = new Color[maxIndex + 1];
            foreach (var kvp in cellData) {
                colors[kvp.Key] = GetCrustTypeColor(kvp.Value);
            }
            return colors;
        }
        
        /// <summary>
        /// Builds an ocean age color array from a cell data dictionary (for preview without store).
        /// </summary>
        public static Color[] BuildOceanAgeColorArray(Dictionary<int, MaterialData> cellData, float maxAge = 100f) {
            if (cellData.Count == 0) return new Color[0];
            
            int maxIndex = 0;
            foreach (var key in cellData.Keys) {
                if (key > maxIndex) maxIndex = key;
            }
            
            var colors = new Color[maxIndex + 1];
            foreach (var kvp in cellData) {
                if (kvp.Value.IsOceanic) {
                    colors[kvp.Key] = GetOceanAgeColor(kvp.Value.OceanAge, maxAge);
                } else {
                    colors[kvp.Key] = GetCrustTypeColor(kvp.Value);
                }
            }
            return colors;
        }
        
        #endregion
    }
}
