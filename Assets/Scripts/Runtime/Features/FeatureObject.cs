using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Timeline;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Unity;
using UnityEditor;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// MonoBehaviour component for rendering a geological feature as a GameObject.
    /// Generates and displays a mesh from the feature's spherical polygon.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class FeatureObject : MonoBehaviour {
        #region Fields

        [SerializeField]
        private string _featureID;
        
        [Header("Cell Coloring")]
        [Tooltip("When enabled, uses the color mode from PlanetSettings instead of the local setting.")]
        [SerializeField]
        private bool _usePlanetSettings = false;
        
        [Tooltip("Method for determining cell colors when not using planet settings.")]
        [SerializeField]
        private PlanetMeshSettings.CellColorMode _colorMode = PlanetMeshSettings.CellColorMode.Features;
        
        [Header("Mesh Generation")]
        [Tooltip("How the feature mesh is generated. Cells = cell grids with edges. RawPolygons = simple polygon triangulation.")]
        [SerializeField]
        private PlanetMeshSettings.FeatureMeshMode _meshMode = PlanetMeshSettings.FeatureMeshMode.Cells;
        
        [Header("Edge Coloring")]
        [Tooltip("Method for determining edge colors between cells.")]
        [SerializeField]
        private PlanetMeshSettings.EdgeColorMode _edgeColorMode = PlanetMeshSettings.EdgeColorMode.SameAsCell;
        
        [Tooltip("Inset distance for cell edge borders as percentage of cell radius (0-1).")]
        [SerializeField]
        [Range(0.01f, 0.5f)]
        private float _edgeInsetPercentage = 0.2f;
        
        // Custom edge colors for EdgeColorMode.Custom
        // Key: (cellIndex, neighbourIndex, innerEdgeIndex) where innerEdgeIndex is 0, 1, or 2
        // private Dictionary<(int cellIndex, int neighbourIndex, int innerEdgeIndex), Color> _customEdgeColors;
        private Dictionary<(int, int, int), EdgeColorSpec> EdgeColorSpecs = new();
        
        private Feature Feature;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private FeatureKinematics _kinematics;
        
        // Stress visualization
        private CellCollection _cellCollection;
        private Dictionary<int, int> _cellToVertexStart;      // Maps cell index to outer vertex start
        private Dictionary<int, int> _cellToInnerVertexStart; // Maps cell index to inner vertex start
        private bool _isShowingStress;
        
        // Cluster visualization colors (used when ColorMode == Clustering)
        private Dictionary<int, Color> _clusterColors;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the ID of the feature this object represents.
        /// </summary>
        public string FeatureID => _featureID;

        /// <summary>
        /// Gets the kinematics component for this feature.
        /// </summary>
        public FeatureKinematics Kinematics => _kinematics;

        /// <summary>
        /// Gets the current temporal state of this feature based on the timeline.
        /// </summary>
        public TemporalState CurrentTemporalState {
            get {
                if (Feature == null || Timeline.Instance == null) return TemporalState.NonExistent;
                return Feature.TemporalRange.GetState(Timeline.Instance.CurrentTime);
            }
        }

        #endregion

        #region Unity Lifecycle

        void Awake() {
            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();
            _kinematics = GetComponent<FeatureKinematics>();
            if (_kinematics == null) _kinematics = gameObject.AddComponent<FeatureKinematics>();
        }
        
        void OnEnable() {
            // Subscribe to color mode and projection changes from PlanetSettings
            PlanetSettings.OnColorModeChanged += HandleColorModeChanged;
            PlanetSettings.OnProjectionChanged += HandleProjectionChanged;
        }
        
        void OnDisable() {
            // Unsubscribe from color mode and projection changes
            PlanetSettings.OnColorModeChanged -= HandleColorModeChanged;
            PlanetSettings.OnProjectionChanged -= HandleProjectionChanged;
        }
        
        /// <summary>
        /// Handles color mode change events from PlanetSettings.
        /// Updates visualization if this feature uses planet settings.
        /// </summary>
        void HandleColorModeChanged(PlanetMeshSettings.CellColorMode newMode) {
            if (!_usePlanetSettings) return;
            
            // Regenerate mesh with new color mode
            try {
                var planetSettings = PlanetSettings.GetInstance();
                UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
            } catch (System.Exception e) {
                Debug.LogWarning($"FeatureObject: Failed to update visualization on color mode change: {e.Message}");
            }
        }
        
        /// <summary>
        /// Handles projection mode change events from PlanetSettings.
        /// Regenerates mesh to apply new projection (e.g., spherical vs Mollweide).
        /// </summary>
        void HandleProjectionChanged(PlanetMeshSettings.GridMode newMode) {
            // Regenerate mesh with new projection mode
            try {
                var planetSettings = PlanetSettings.GetInstance();
                UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
            } catch (System.Exception e) {
                Debug.LogWarning($"FeatureObject: Failed to update visualization on projection change: {e.Message}");
            }
        }

        #endregion

        #region Public API

        /// <summary>
        /// Initializes this feature object with feature data and sphere radius.
        /// </summary>
        /// <param name="feature">The feature data to display.</param>
        public void Initialize(Feature feature, int resolution, float sphereRadius) {
            Feature = feature;
            _featureID = feature.ID;

            // Ensure components are available (Awake might not have been called yet)
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();
            if (_kinematics == null) {
                _kinematics = GetComponent<FeatureKinematics>();
                if (_kinematics == null) _kinematics = gameObject.AddComponent<FeatureKinematics>();
            }

            gameObject.name = $"Feature_{feature.Type}_{feature.ID.Substring(0, 8)}";
            
            // Initialize kinematics
            _kinematics.Initialize(feature);
            
            // Sync coloring settings from data
            _usePlanetSettings = feature.UsePlanetSettings;
            _colorMode = feature.CellColorMode;
            _edgeColorMode = feature.EdgeColorMode;
            _edgeInsetPercentage = feature.EdgeInsetPercentage;

            GenerateMesh(resolution, sphereRadius);
            SetupMaterial();
            
            // Apply initial kinematics if timeline exists
            if (Timeline.Instance != null) UpdateKinematics(Timeline.Instance.CurrentTime);
        }

        /// <summary>
        /// Updates the feature's visual representation.
        /// Call this after modifying the feature data.
        /// </summary>
        public void UpdateVisualization(int resolution, float sphereRadius) {
            // Ensure components are available
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();
            
            // Feature reference may be lost after Unity reload, verify it's set
            if (Feature == null) {
                Debug.LogWarning($"FeatureObject {gameObject.name} has no Feature reference. Cannot update visualization.");
                return;
            }
            
            // Feature reference may be lost after Unity reload, verify it's set
            if (Feature == null) {
                Debug.LogWarning($"FeatureObject {gameObject.name} has no Feature reference. Cannot update visualization.");
                return;
            }

            // Sync settings from Feature data if available
            // Note: In editor inspect, we might have unsaved changes in FeatureObject fields, 
            // but for data integrity we should fundamentally trust the Feature object.
            // However, FeatureObject is transient for visualization.
            // Let's assume UpdateVisualization is called after data changes.
            _usePlanetSettings = Feature.UsePlanetSettings;
            _colorMode = Feature.CellColorMode;
            _edgeColorMode = Feature.EdgeColorMode;
            _edgeInsetPercentage = Feature.EdgeInsetPercentage;
            
            // Regenerate mesh with current color mode settings
            GenerateMesh(resolution, sphereRadius);
            
            // Ensure material exists for vertex color display
            if (_meshRenderer.sharedMaterial == null) {
                SetupMaterial();
            }
        }

        /// <summary>
        /// Updates the kinematics (rotation) for this feature based on the given time.
        /// </summary>
        /// <param name="currentTime">Current time in millions of years ago (Ma).</param>
        public void UpdateKinematics(double currentTime) {
            if (_kinematics == null || Feature == null) return;
            
            // Update temporal state visibility
            var temporalState = Feature.TemporalRange.GetState(currentTime);
            UpdateTemporalVisibility(temporalState);
            
            // Only update kinematics if feature is active
            if (temporalState == TemporalState.Active) _kinematics.UpdateKinematics(currentTime);
        }

        /// <summary>
        /// Updates the visibility of the feature based on its temporal state.
        /// </summary>
        /// <param name="state">The temporal state to apply.</param>
        public void UpdateTemporalVisibility(TemporalState state) {
            if (_meshRenderer == null) return;
            
            bool isVisible = state == TemporalState.Active;
            _meshRenderer.enabled = isVisible;
        }

        /// <summary>
        /// Gets the cell collection for this feature (lazily created).
        /// </summary>
        public CellCollection GetCellCollection(int resolution) {
            if (_cellCollection == null && Feature?.SphericalPolygons != null && Feature.SphericalPolygons.Count > 0) {
                _cellCollection = FeatureDataCache.GetCellCollection(Feature, resolution);
            }
            return _cellCollection;
        }

        /// <summary>
        /// Updates the internal feature reference.
        /// Useful when the feature instance has been replaced (e.g. by Undo/Redo or reloading).
        /// </summary>
        public void UpdateFeatureReference(Feature feature) {
            Feature = feature;
            _featureID = feature?.ID;
        }

        /// <summary>
        /// Gets the underlying feature data.
        /// </summary>
        public Feature GetFeature() => Feature;

        /// <summary>
        /// Gets whether stress visualization is currently shown.
        /// </summary>
        public bool IsShowingStress => _isShowingStress;
        
        /// <summary>
        /// Sets a custom color for a specific inner edge (half-edge slot).
        /// Only used when EdgeColorMode is set to Custom.
        /// </summary>
        /// <param name="cellIndex">The index of the cell containing the edge.</param>
        /// <param name="neighbourIndex">The neighbour index (edge index within the cell).</param>
        /// <param name="innerEdgeIndex">The inner edge index (0, 1, or 2 - from outer to inner).</param>
        /// <param name="color">The color to apply to this inner edge.</param>
        public void SetCustomEdgeColor(int cellIndex, int neighbourIndex, int innerEdgeIndex, Color color) {
            EdgeColorSpecs.Add((cellIndex, neighbourIndex, innerEdgeIndex), EdgeColorSpec.FromColor(color));
        }
        
        /// <summary>
        /// Clears all custom edge colors.
        /// </summary>
        public void ClearCustomEdgeColors() {
            EdgeColorSpecs.Clear();
        }

        #endregion

        #region Stress Visualization

        // /// <summary>
        // /// Applies stress visualization colors to the mesh.
        // /// </summary>
        // /// <param name="stressResult">Analysis results with stress values.</param>
        // /// <param name="stressType">Type of stress to visualize.</param>
        // /// <param name="colorScheme">Color scheme to use.</param>
        // /// <param name="useLogScale">Whether to use logarithmic scaling.</param>
        // public void ApplyStressVisualization(
        //     QuasiStaticAnalysis.AnalysisResult stressResult,
        //     StressPostprocessor.StressType stressType = StressPostprocessor.StressType.MaxPrincipal,
        //     StressPostprocessor.ColorScheme colorScheme = StressPostprocessor.ColorScheme.BlueToRed,
        //     bool useLogScale = false) {
        //     
        //     if (stressResult == null || !stressResult.Success) return;
        //     if (_meshFilter == null || _meshFilter.sharedMesh == null) return;
        //     if (_cellCollection == null) return;
        //     
        //     _stressResult = stressResult;
        //     
        //     // Get stress values (recompute if different type requested)
        //     var stresses = stressType == StressPostprocessor.StressType.MaxPrincipal
        //         ? stressResult.CellStress
        //         : StressPostprocessor.RecomputeStressScalars(stressResult, stressType);
        //     
        //     var (minStress, maxStress) = StressPostprocessor.GetStressRange(stresses);
        //     
        //     // Compute colors per cell
        //     var cellColors = StressPostprocessor.ComputeStressColors(
        //         stresses, minStress, maxStress, colorScheme, useLogScale);
        //     
        //     // Apply colors to mesh vertices
        //     ApplyCellColorsToMesh(cellColors);
        //     
        //     _isShowingStress = true;
        // }
        //
        // /// <summary>
        // /// Clears stress visualization and restores original colors.
        // /// Edge triangle vertices are restored to alpha=0, inner triangle vertices to their cell colors.
        // /// </summary>
        // public void ClearStressVisualization() {
        //     if (_meshFilter == null || _meshFilter.sharedMesh == null) return;
        //     if (_cellCollection == null) return;
        //     
        //     var mesh = _meshFilter.sharedMesh;
        //     var colors = new Color[mesh.vertexCount];
        //     var dual = _cellCollection.Dual;
        //     Color edgeColor = new Color(0, 0, 0, 0); // Alpha=0 for edge
        //     
        //     // Restore colors for each cell
        //     foreach (var cellIndex in _cellCollection.Set) {
        //         var cell = dual.GetCell(cellIndex);
        //         if (cell == null || cell.Boundary == null) continue;
        //         
        //         int boundaryCount = cell.Boundary.Count;
        //         Color cellColor = GetCellColor(cellIndex, dual.Resolution, dual);
        //         Color cellColorWithAlpha = new Color(cellColor.r, cellColor.g, cellColor.b, 1f);
        //         
        //         // Restore edge triangle vertices (6 vertices per edge: 2 triangles × 3 vertices)
        //         if (_cellToVertexStart != null && _cellToVertexStart.TryGetValue(cellIndex, out int edgeStart)) {
        //             int edgeVertexCount = boundaryCount * 6; // 2 triangles per edge × 3 vertices
        //             for (int i = 0; i < edgeVertexCount; i++) {
        //                 int vertIndex = edgeStart + i;
        //                 if (vertIndex < colors.Length) {
        //                     colors[vertIndex] = edgeColor;
        //                 }
        //             }
        //         }
        //         
        //         // Restore inner triangle vertices ((boundaryCount - 2) triangles × 3 vertices)
        //         if (_cellToInnerVertexStart != null && _cellToInnerVertexStart.TryGetValue(cellIndex, out int innerStart)) {
        //             int innerTriangleCount = boundaryCount - 2;
        //             int innerVertexCount = innerTriangleCount * 3;
        //             for (int i = 0; i < innerVertexCount; i++) {
        //                 int vertIndex = innerStart + i;
        //                 if (vertIndex < colors.Length) {
        //                     colors[vertIndex] = cellColorWithAlpha;
        //                 }
        //             }
        //         }
        //     }
        //     
        //     mesh.colors = colors;
        //     _isShowingStress = false;
        // }
        //
        // /// <summary>
        // /// Applies displacement visualization to the mesh.
        // /// </summary>
        // public void ApplyDisplacementVisualization(
        //     QuasiStaticAnalysis.AnalysisResult stressResult,
        //     StressPostprocessor.ColorScheme colorScheme = StressPostprocessor.ColorScheme.BlueToRed) {
        //     
        //     if (stressResult == null || !stressResult.Success) return;
        //     if (_meshFilter == null || _meshFilter.sharedMesh == null) return;
        //     if (_cellCollection == null) return;
        //     
        //     var displacementColors = StressPostprocessor.ComputeDisplacementColors(stressResult, colorScheme);
        //     ApplyCellColorsToMesh(displacementColors);
        //     
        //     _isShowingStress = true;
        // }
        //
        // /// <summary>
        // /// Applies tectonic failure visualization to edge colors.
        // /// Uses FIXED band mapping: Band 0 = Rift, Band 1 = Thrust, Band 2 = Transform.
        // /// Each band's intensity is based on its contribution weight and overall maxRatio.
        // /// </summary>
        // /// <param name="failureResult">The tectonic failure analysis result.</param>
        // /// <param name="useIntensityGradient">Whether to use intensity gradients (darker = more stressed).</param>
        // public void ApplyTectonicFailureVisualization(TectonicFailureResult failureResult, bool useIntensityGradient = true) {
        //     if (failureResult == null || !failureResult.Success) return;
        //     if (_cellCollection == null) return;
        //     
        //     ClearCustomEdgeColors();
        //     _customEdgeColors = new Dictionary<(int, int, int), Color>();
        //     
        //     var dual = _cellCollection.Dual;
        //     double vizMaxRatio = Math.Max(failureResult.VizMaxRatio, 0.5);
        //     
        //     // Apply colors to edges using DirectedEdgeLookup for efficient access
        //     foreach (int cellIndex in _cellCollection.Set) {
        //         var cell = dual.GetCell(cellIndex);
        //         if (cell == null) continue;
        //         
        //         var neighbours = dual.Neighbourhood[cellIndex];
        //         if (neighbours == null) continue;
        //         
        //         for (int neighbourIdx = 0; neighbourIdx < neighbours.Length; neighbourIdx++) {
        //             int neighbourCellIndex = neighbours[neighbourIdx];
        //             if (!_cellCollection.Set.Contains(neighbourCellIndex)) continue;
        //             
        //             // Look up edge result using directed edge lookup
        //             if (!failureResult.TryGetDirectedEdgeRecord(cellIndex, neighbourIdx, out var edgeResult))
        //                 continue;
        //             
        //             // FIXED band mapping: Band 0 = Rift, Band 1 = Thrust, Band 2 = Transform
        //             // Each band gets its own color and intensity based on that mode's contribution
        //             for (int innerEdgeIdx = 0; innerEdgeIdx < 3; innerEdgeIdx++) {
        //                 Color baseColor;
        //                 float weight;
        //                 
        //                 switch (innerEdgeIdx) {
        //                     case 0: // Rift band
        //                         baseColor = FailureModeColors.Rift;
        //                         weight = (float)edgeResult.WeightRift;
        //                         break;
        //                     case 1: // Thrust band
        //                         baseColor = FailureModeColors.Thrust;
        //                         weight = (float)edgeResult.WeightThrust;
        //                         break;
        //                     case 2: // Transform band
        //                     default:
        //                         baseColor = FailureModeColors.Transform;
        //                         weight = (float)edgeResult.WeightShear;
        //                         break;
        //                 }
        //                 
        //                 Color edgeColor = baseColor;
        //                 
        //                 if (useIntensityGradient) {
        //                     // Intensity based on this band's weight and maxRatio
        //                     float intensity = (float)Math.Clamp(edgeResult.MaxRatio / vizMaxRatio, 0, 1);
        //                     float bandIntensity = intensity * weight;
        //                     
        //                     // Blend from grey (low intensity) to full color (high intensity)
        //                     edgeColor = Color.Lerp(Color.grey, baseColor, 0.2f + 0.8f * bandIntensity);
        //                     
        //                     // Fail-now highlighting: brighten with white tint
        //                     if (edgeResult.WouldFailNow)
        //                         edgeColor = Color.Lerp(edgeColor, Color.white, 0.35f);
        //                     // Hotspot styling: slight brightness boost
        //                     else if (edgeResult.IsHotspot)
        //                         edgeColor = Color.Lerp(edgeColor, Color.white, 0.15f);
        //                 }
        //                 
        //                 _customEdgeColors[(cellIndex, neighbourIdx, innerEdgeIdx)] = edgeColor;
        //             }
        //         }
        //     }
        //     
        //     // Set edge color mode to TectonicFailure and regenerate mesh
        //     _edgeColorMode = PlanetMeshSettings.EdgeColorMode.TectonicFailure;
        //     
        //     var planetSettings = PlanetSettings.GetInstance();
        //     UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
        // }

        /// <summary>
        /// Applies custom edge colors to the mesh.
        /// </summary>
        /// <param name="edgeColorSpecs">Dictionary mapping (cellIndex, neighbourIndex, innerEdgeIndex) to colors.</param>
        public void ApplyCustomEdgeColors(Dictionary<(int, int, int), EdgeColorSpec> edgeColorSpecs) {
            EdgeColorSpecs = edgeColorSpecs == null ? new Dictionary<(int, int, int), EdgeColorSpec>() : new Dictionary<(int, int, int), EdgeColorSpec>(edgeColorSpecs);
            _edgeColorMode = PlanetMeshSettings.EdgeColorMode.TectonicFailure;
            
            var planetSettings = PlanetSettings.GetInstance();
            UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
        }
        
        /// <summary>
        /// Clears tectonic failure visualization and restores default edge colors.
        /// </summary>
        public void ClearVisualization() {
            ClearCustomEdgeColors();
            _edgeColorMode = PlanetMeshSettings.EdgeColorMode.FlatColor;
            
            var planetSettings = PlanetSettings.GetInstance();
            UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
        }

        /// <summary>
        /// Applies per-cell colors to mesh vertices.
        /// Inner triangle vertices use alpha=1 (shader uses vertex RGB).
        /// Each inner triangle has 3 vertices that all get the same cell color.
        /// </summary>
        /// <param name="cellColors">Dictionary mapping cell indices to colors.</param>
        public void ApplyCellColorsToMesh(Dictionary<int, Color> cellColors) {
            if (_meshFilter == null || _meshFilter.sharedMesh == null) return;
            
            var mesh = _meshFilter.sharedMesh;
            var colors = mesh.colors;
            if (colors == null || colors.Length != mesh.vertexCount) {
                colors = new Color[mesh.vertexCount];
            }
            
            // Map cell colors to inner triangle vertices using _cellToInnerVertexStart
            if (_cellToInnerVertexStart != null && _cellCollection != null) {
                var dual = _cellCollection.Dual;
                
                foreach (var kvp in cellColors) {
                    int cellIndex = kvp.Key;
                    Color cellColor = kvp.Value;
                    Color cellColorWithAlpha = new Color(cellColor.r, cellColor.g, cellColor.b, 1f);
                    
                    if (!_cellToInnerVertexStart.TryGetValue(cellIndex, out int innerVertexStart)) continue;
                    
                    var cell = dual.GetCell(cellIndex);
                    if (cell == null || cell.Boundary == null) continue;
                    
                    // Color all inner triangle vertices ((boundaryCount - 2) triangles × 3 vertices)
                    int boundaryCount = cell.Boundary.Count;
                    int innerTriangleCount = boundaryCount - 2;
                    int innerVertexCount = innerTriangleCount * 3;
                    
                    for (int i = 0; i < innerVertexCount; i++) {
                        int vertIndex = innerVertexStart + i;
                        if (vertIndex < colors.Length) {
                            colors[vertIndex] = cellColorWithAlpha;
                        }
                    }
                }
            }
            
            mesh.colors = colors;
        }
        
        /// <summary>
        /// Applies cluster visualization by setting cell colors and switching to Clustering color mode.
        /// Only updates vertex colors without regenerating mesh geometry.
        /// </summary>
        /// <param name="cellColors">Dictionary mapping cell indices to cluster colors.</param>
        public void ApplyClusterVisualization(Dictionary<int, Color> cellColors) {
            _clusterColors = cellColors != null ? new Dictionary<int, Color>(cellColors) : new Dictionary<int, Color>();
            _colorMode = PlanetMeshSettings.CellColorMode.Clustering;
            _usePlanetSettings = false; // Use local color mode for clustering
            
            // Just update colors, don't regenerate geometry
            UpdateMeshColors();
        }
        
        /// <summary>
        /// Clears cluster visualization and restores default color mode.
        /// Only updates vertex colors without regenerating mesh geometry.
        /// </summary>
        public void ClearClusterVisualization() {
            _clusterColors = null;
            _usePlanetSettings = true; // Restore planet settings
            
            // Just update colors, don't regenerate geometry
            UpdateMeshColors();
        }
        
        /// <summary>
        /// Updates vertex colors on the existing mesh without regenerating geometry.
        /// Uses current color mode settings for both cell and edge colors.
        /// </summary>
        void UpdateMeshColors() {
            if (_meshFilter == null || _meshFilter.sharedMesh == null) return;
            if (_cellCollection == null) return;
            
            var mesh = _meshFilter.sharedMesh;
            var colors = mesh.colors;
            if (colors == null || colors.Length != mesh.vertexCount) {
                colors = new Color[mesh.vertexCount];
            }
            
            var dual = _cellCollection.Dual;
            int resolution = dual.Resolution;
            const int InnerEdgeCount = 5;
            
            foreach (var cellIndex in _cellCollection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;
                
                int boundaryCount = cell.Boundary.Count;
                Color cellColor = GetCellColor(cellIndex, resolution, dual);
                
                // Update edge triangle colors
                if (_cellToVertexStart != null && _cellToVertexStart.TryGetValue(cellIndex, out int edgeStart)) {
                    int vertexIndex = edgeStart;
                    
                    for (int i = 0; i < boundaryCount; i++) {
                        int nextI = (i + 1) % boundaryCount;
                        int neighbourIndex = nextI;
                        
                        for (int innerEdgeIndex = 0; innerEdgeIndex < InnerEdgeCount; innerEdgeIndex++) {
                            Color edgeColor = GetEdgeColor(cellIndex, neighbourIndex, innerEdgeIndex, InnerEdgeCount, cellColor);
                            
                            // 2 triangles × 3 vertices = 6 vertices per inner edge band
                            for (int v = 0; v < 6 && vertexIndex < colors.Length; v++, vertexIndex++) {
                                colors[vertexIndex] = edgeColor;
                            }
                        }
                    }
                }
                
                // Update inner triangle colors
                if (_cellToInnerVertexStart != null && _cellToInnerVertexStart.TryGetValue(cellIndex, out int innerStart)) {
                    int innerTriangleCount = boundaryCount - 2;
                    int innerVertexCount = innerTriangleCount * 3;
                    
                    for (int i = 0; i < innerVertexCount && (innerStart + i) < colors.Length; i++) {
                        colors[innerStart + i] = cellColor;
                    }
                }
            }
            
            mesh.colors = colors;
        }

        #endregion

        #region Internals
        /// <summary>
        /// Generates a mesh from the feature's base polygon.
        /// Creates separate vertices per triangle for flat shading control.
        /// Edge triangles use alpha=0 (shader uses _EdgeColor), inner triangles use alpha=1 (vertex color).
        /// Tracks cell-to-vertex mapping for stress visualization.
        /// </summary>
        void GenerateMesh(int resolution, float sphereRadius) {
            if (Feature?.SphericalPolygons == null || Feature.SphericalPolygons.Count == 0) {
                Debug.LogWarning($"Feature {Feature?.ID} has invalid polygon (need at least one polygon).");
                return;
            }
            
            // Check mesh mode - use raw polygon triangulation if requested
            if (_meshMode == PlanetMeshSettings.FeatureMeshMode.RawPolygons) {
                GenerateMeshFromRawPolygons(sphereRadius);
                return;
            }

            // Create CellCollection from all feature polygons (via cache)
            _cellCollection = FeatureDataCache.GetCellCollection(Feature, resolution);
            if (_cellCollection == null) {
                Debug.LogError($"Failed to create cell collection from polygon for feature {Feature.ID}");
                return;
            }

            var dual = _cellCollection.Dual;
            var spec = new MeshSpec();
            
            // Track cell to vertex mapping for stress visualization
            _cellToVertexStart = new Dictionary<int, int>();
            _cellToInnerVertexStart = new Dictionary<int, int>();

            foreach (var cellIndex in _cellCollection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;

                var centre = cell.Centre;
                int boundaryCount = cell.Boundary.Count;
                Color cellColor = GetCellColor(cellIndex, resolution, dual); // Get the cell color based on current color mode
                
                // Pre-compute boundary positions for E rings
                // This divides _edgeInsetDistance into E equal parts for E inner edges
                const int InnerEdgeCount = 1; // E
                var rings = new List<Vector3>[InnerEdgeCount + 1];
                for (int r = 0; r <= InnerEdgeCount; r++) rings[r] = new List<Vector3>(boundaryCount);

                for (int i = 0; i < boundaryCount; i++) {
                    var boundaryPoint = cell.Boundary[i];

                    // Calculate arc distance (cell radius) for t interpolation
                    double arcDistance = Math.Acos(Math.Clamp(Double3.Dot(boundaryPoint, centre), -1.0, 1.0));
                    // double tFullInset = Math.Clamp(_edgeInsetDistance / arcDistance, 0, 1);
                    double tFullInset = Math.Clamp(_edgeInsetPercentage, 0, 1);
                    
                    for (int r = 0; r <= InnerEdgeCount; r++) {
                        Double3 ringPoint = boundaryPoint; // (r == 0) -> ringPoint = boundaryPoint; // Outer (on the boundary)

                        // Ring X: X/E of the way to inner
                        if (r > 0) ringPoint = Double3.SlerpUnclamped(boundaryPoint, centre, tFullInset * (r / (double)InnerEdgeCount));
                        
                        rings[r].Add(ProjectVertex(ringPoint, sphereRadius));
                    }
                }
                
                // Record starting vertex index for edge triangles
                _cellToVertexStart[cellIndex] = spec.Vertices.Count;
                
                // Build 3 inner edge quads per cell edge - each triangle gets its own vertices
                // Edge i (from Boundary[i] to Boundary[i+1]) corresponds to neighbour at index i+1
                for (int i = 0; i < boundaryCount; i++) {
                    int nextI = (i + 1) % boundaryCount;
                    int neighbourIndex = nextI; // Edge i shares with neighbour at Neighbourhood[cellIndex][i+1]
                    
                    var ringPositions = rings.Select(ring => new List<Vector3> { ring[i], ring[nextI] }).ToList();
                    
                    // Generate 3 quads (6 triangles) for this edge - one for each inner edge index
                    for (int innerEdgeIndex = 0; innerEdgeIndex < InnerEdgeCount; innerEdgeIndex++) {
                        var outerRingA = ringPositions[innerEdgeIndex][0];
                        var outerRingB = ringPositions[innerEdgeIndex][1];
                        var innerRingA = ringPositions[innerEdgeIndex + 1][0];
                        var innerRingB = ringPositions[innerEdgeIndex + 1][1];
                        
                        // Get edge color based on current edge color mode and inner edge index
                        Color edgeColor = GetEdgeColor(cellIndex, neighbourIndex, innerEdgeIndex, InnerEdgeCount, cellColor);
                        // edgeColor = cellColor;
                        
                        spec.AddTriangle(outerRingA, innerRingA, outerRingB, edgeColor);
                        spec.AddTriangle(outerRingB, innerRingA, innerRingB, edgeColor);
                    }
                }
                
                // Record starting vertex index for inner triangles (for stress visualization)
                _cellToInnerVertexStart[cellIndex] = spec.Vertices.Count;
                
                // Build inner hexagon triangles (fan triangulation) - each triangle gets its own vertices
                for (int i = 1; i < boundaryCount - 1; i++) {
                    var v0 = rings[InnerEdgeCount][0];
                    var v1 = rings[InnerEdgeCount][i + 1];
                    var v2 = rings[InnerEdgeCount][i];

                    spec.AddTriangle(v0, v1, v2, cellColor);
                }
            }
            
            // Build external border around the entire feature
            BuildExternalBorder(sphereRadius, spec.Vertices, spec.Normals, spec.Colors, spec.Triangles);

            if (spec.Triangles.Count == 0) {
                Debug.LogWarning($"Feature {Feature.ID} generated an empty mesh.");
                return;
            }

            var mesh = spec.ToMesh($"FeatureMesh_{Feature.ID}");
            mesh.RecalculateBounds();

            _meshFilter.sharedMesh = mesh;
        }
        
        /// <summary>
        /// Builds the external border quads around the feature boundary.
        /// Uses alpha=0.5 for border vertices (shader uses _BorderColor).
        /// </summary>
        void BuildExternalBorder(float sphereRadius, List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles) {
            if (_cellCollection == null || _cellCollection.Set.Count == 0) return;
            
            // Trace the boundary and get contour
            _cellCollection.Boundary = _cellCollection.TraceBoundary(true);
            if (_cellCollection.Boundary == null || _cellCollection.Boundary.Count < 3) return;
            
            var contour = _cellCollection._TraceContour(true, 1);
            if (contour == null || contour.Count < 3) return;
            
            // Border color with alpha=0.5 (shader interprets as border)
            Color borderColor = new Color(0, 0, 0, 0.5f);
            
            // Build border quads for each contour edge
            for (int i = 0; i < contour.Count; i++) {
                var a = contour[i];
                var b = contour[(i + 1) % contour.Count];
                
                // Outer positions (on the boundary)
                var outerA = ProjectVertex(a.Centroid, sphereRadius);
                var outerB = ProjectVertex(b.Centroid, sphereRadius);
                
                // Compute inset positions (slerp towards offset)
                double arcDistanceA = Math.Acos(Math.Clamp(Double3.Dot(a.Centroid, a.Offset), -1.0, 1.0));
                // double ta = Math.Clamp(_edgeInsetDistance / arcDistanceA, 0, 1);
                double ta = Math.Clamp(_edgeInsetPercentage, 0, 1);
                var insetA = Double3.SlerpUnclamped(a.Centroid, a.Offset, ta);
                var innerA = ProjectVertex(insetA, sphereRadius);
                
                double arcDistanceB = Math.Acos(Math.Clamp(Double3.Dot(b.Centroid, b.Offset), -1.0, 1.0));
                // double tb = Math.Clamp(_edgeInsetDistance / arcDistanceB, 0, 1);
                double tb = Math.Clamp(_edgeInsetPercentage, 0, 1);
                var insetB = Double3.SlerpUnclamped(b.Centroid, b.Offset, tb);
                var innerB = ProjectVertex(insetB, sphereRadius);
                
                // Triangle 1: outerA, outerB, innerA (all border color)
                int triStart = vertices.Count;
                vertices.Add(outerA);
                vertices.Add(outerB);
                vertices.Add(innerA);
                normals.Add(outerA.normalized);
                normals.Add(outerB.normalized);
                normals.Add(innerA.normalized);
                colors.Add(borderColor);
                colors.Add(borderColor);
                colors.Add(borderColor);
                triangles.Add(triStart);
                triangles.Add(triStart + 1);
                triangles.Add(triStart + 2);
                
                // Triangle 2: outerB, innerB, innerA (all border color)
                triStart = vertices.Count;
                vertices.Add(outerB);
                vertices.Add(innerB);
                vertices.Add(innerA);
                normals.Add(outerB.normalized);
                normals.Add(innerB.normalized);
                normals.Add(innerA.normalized);
                colors.Add(borderColor);
                colors.Add(borderColor);
                colors.Add(borderColor);
                triangles.Add(triStart);
                triangles.Add(triStart + 1);
                triangles.Add(triStart + 2);
            }
        }
        
        /// <summary>
        /// Generates a mesh using Primal triangulation for interior, with boundary stitching.
        /// This is more efficient than adaptive subdivision as it reuses existing topology.
        /// </summary>
        void GenerateMeshFromRawPolygons(float sphereRadius) {
            var spec = new MeshSpec();
            Color featureColor = Feature.VisualColor;
            
            // Clear cell mappings since we're not using cells
            _cellCollection = null;
            _cellToVertexStart = null;
            _cellToInnerVertexStart = null;
            
            // Get resolution from planet settings
            int resolution = PlanetSettings.GetInstance().GetResolution();
            var dual = Builder.GetOrBuild(resolution);
            
            foreach (var polygon in Feature.SphericalPolygons) {
                if (polygon == null || polygon.Count < 3) continue;
                GenerateDualBasedMesh(polygon, dual, sphereRadius, featureColor, spec);
            }
            
            if (spec.Triangles.Count == 0) {
                Debug.LogWarning($"Feature {Feature.ID} generated an empty mesh from raw polygons.");
                return;
            }
            
            var mesh = spec.ToMesh($"FeatureMesh_{Feature.ID}_Raw");
            mesh.RecalculateBounds();
            
            _meshFilter.sharedMesh = mesh;
        }
        
        /// <summary>
        /// Generates mesh for a single polygon using Dual (hexagonal/pentagonal) cells.
        /// </summary>
        void GenerateDualBasedMesh(List<Double3> polygon, Dual dual, float sphereRadius, Color color, MeshSpec spec) {
            var primal = dual.Primal;
            
            // Phase 1: Find all cells whose center is inside the polygon
            var interiorCells = new HashSet<int>();
            var visited = new HashSet<int>();
            
            // Start from cells containing polygon vertices
            var seedCells = new Queue<int>();
            foreach (var vertex in polygon) {
                var cell = dual.GetClosestCell(vertex);
                if (cell != null) {
                    int cellIndex = primal.GetVertexIndex(cell.Vertex.Face, cell.Vertex.i, cell.Vertex.j);
                    if (!visited.Contains(cellIndex)) {
                        seedCells.Enqueue(cellIndex);
                        visited.Add(cellIndex);
                    }
                }
            }
            
            // Flood-fill to find all cells with centers inside polygon
            while (seedCells.Count > 0) {
                int cellIndex = seedCells.Dequeue();
                var cell = dual.Cells[cellIndex];
                if (cell == null) continue;
                
                // Check if cell center is inside polygon
                if (Double3.IsInsideSphericalPolygon(cell.Centre, polygon)) {
                    interiorCells.Add(cellIndex);
                    
                    // Add neighbors to queue
                    var neighbors = dual.Neighbourhood[cellIndex];
                    if (neighbors != null) {
                        foreach (var neighborIndex in neighbors) {
                            if (!visited.Contains(neighborIndex)) {
                                visited.Add(neighborIndex);
                                seedCells.Enqueue(neighborIndex);
                            }
                        }
                    }
                }
            }
            
            // Phase 2: Render each cell as a fan of triangles from center to boundary
            foreach (var cellIndex in interiorCells) {
                var cell = dual.Cells[cellIndex];
                if (cell == null) continue;
                
                // Get cell boundary vertices
                var boundary = dual.GetBoundary(cell.Vertex);
                if (boundary == null || boundary.Count < 3) continue;
                
                var center = ProjectVertex(cell.Centre, sphereRadius);
                
                // Fan triangulation from center
                for (int i = 0; i < boundary.Count; i++) {
                    int nextI = (i + 1) % boundary.Count;
                    var v1 = ProjectVertex(boundary[i], sphereRadius);
                    var v2 = ProjectVertex(boundary[nextI], sphereRadius);
                    
                    spec.AddTriangle(center, v2, v1, color);
                }
            }
        }
        
        /// <summary>
        /// Computes the color for a cell based on the current color mode settings.
        /// Uses planet settings if _usePlanetSettings is true, otherwise uses local _colorMode.
        /// </summary>
        /// <param name="cellIndex">The index of the cell.</param>
        /// <param name="resolution">The grid resolution.</param>
        /// <param name="dual">The dual mesh topology.</param>
        /// <returns>The computed color for the cell.</returns>
        Color GetCellColor(int cellIndex, int resolution, Dual dual) {
            var colorMode = _usePlanetSettings 
                ? PlanetSettings.GetInstance().GetColorMode() 
                : _colorMode;
            
            // Handle Clustering mode specially - use stored cluster colors
            if (colorMode == PlanetMeshSettings.CellColorMode.Clustering) {
                if (_clusterColors != null && _clusterColors.TryGetValue(cellIndex, out var clusterColor)) {
                    return clusterColor;
                }
                // Fallback to default grey if no cluster color assigned
                return Color.grey;
            }
            
            return CellColor.Compute(dual, cellIndex, new CellColor.ComputeOptions {
                ColorMode = colorMode,
                Resolution = resolution,
                PriorityFeature = Feature
            });
        }
        
        /// <summary>
        /// Rainbow colors for NeighbourIndex edge color mode.
        /// </summary>
        static readonly Color[] NeighbourColors = {
            Color.red, Color.green, Color.blue, 
            Color.cyan, Color.magenta, Color.yellow
        };
        
        /// <summary>
        /// Computes the color for an inner edge based on the current edge color mode.
        /// For non-Custom modes, all inner edges of the same cell edge share the same color.
        /// For Custom mode, each inner edge can have a distinct color.
        /// </summary>
        /// <param name="cellIndex">The index of the cell.</param>
        /// <param name="neighbourIndex">The index of the neighbour (edge index in the cell).</param>
        /// <param name="innerEdgeIndex">The inner edge index (0, 1, or 2 - from outer to inner).</param>
        /// <param name="cellColor">The color of the cell face.</param>
        /// <returns>The computed color for the inner edge with appropriate alpha.</returns>
        Color GetEdgeColor(int cellIndex, int neighbourIndex, int innerEdgeIndex, int InnerEdgeCount, Color cellColor) {
            EdgeColorSpec spec;
            switch (_edgeColorMode) {
                case PlanetMeshSettings.EdgeColorMode.FlatColor:
                    spec = EdgeColorSpec.FromComponents(0, 0, 0, 0); // Alpha=0: shader uses _EdgeColor
                    break;
                    
                case PlanetMeshSettings.EdgeColorMode.SameAsCell:
                    spec = EdgeColorSpec.DefaultToCellColorSpec;
                    break;
                    
                case PlanetMeshSettings.EdgeColorMode.DarkerShade:
                    spec = EdgeColorSpec.FromComponents(cellColor.r * 0.6f, cellColor.g * 0.6f, cellColor.b * 0.6f, 1f);
                    break;
                    
                case PlanetMeshSettings.EdgeColorMode.NeighbourIndex:
                    spec = EdgeColorSpec.FromColor(GetNeighbourIndexColor( InnerEdgeCount, neighbourIndex, innerEdgeIndex));
                    break;
                    
                case PlanetMeshSettings.EdgeColorMode.Custom:
                    if (!EdgeColorSpecs.TryGetValue((cellIndex, neighbourIndex, innerEdgeIndex), out spec)) {
                        spec = EdgeColorSpec.DefaultToCellColorSpec; // Fallback to material edge color
                    }
                    break;
                    
                case PlanetMeshSettings.EdgeColorMode.TectonicFailure:
                    // TectonicFailure mode uses custom edge colors populated by ApplyTectonicFailureVisualization
                    if (!EdgeColorSpecs.TryGetValue((cellIndex, neighbourIndex, innerEdgeIndex), out spec)) {
                        spec = EdgeColorSpec.DefaultToCellColorSpec; // Fallback to material edge color
                    }
                    
                    break;
                    
                default:
                    spec = EdgeColorSpec.DefaultToCellColorSpec;
                    break;
            }

            Color color = spec.Type switch {
                EdgeColorType.DefaultToCellColor => cellColor,
                _ => spec.Color
            };

            return color;
        }
        
        /// <summary>
        /// Gets a rainbow color based on neighbour index, with shade variation by inner edge index.
        /// Outer edges (index 0) are darker, inner edges (higher indices) are lighter.
        /// </summary>
        /// <param name="innerEdgeCount">Total number of inner edge bands.</param>
        /// <param name="neighbourIndex">The neighbour index for base color selection.</param>
        /// <param name="innerEdgeIndex">The inner edge band index (0 = outermost, innerEdgeCount-1 = innermost).</param>
        Color GetNeighbourIndexColor(int innerEdgeCount, int neighbourIndex, int innerEdgeIndex) {
            var baseColor = NeighbourColors[neighbourIndex % NeighbourColors.Length];
            
            // Normalize innerEdgeIndex to [0, 1] range where 0 = outer (darker), 1 = inner (lighter)
            float t = innerEdgeCount > 1 ? innerEdgeIndex / (float)(innerEdgeCount - 1) : 0.5f;
            
            // Interpolate from darker (50% brightness) at t=0 to lighter (lerp 40% towards white) at t=1
            // At t=0.5 we get approximately the base color
            float darkFactor = Mathf.Lerp(0.5f, 1f, t);      // 0.5 -> 1.0
            float lightFactor = Mathf.Lerp(0f, 0.4f, t);     // 0.0 -> 0.4
            
            // Apply dark factor first, then lerp towards white
            float r = Mathf.Lerp(baseColor.r * darkFactor, 1f, lightFactor);
            float g = Mathf.Lerp(baseColor.g * darkFactor, 1f, lightFactor);
            float b = Mathf.Lerp(baseColor.b * darkFactor, 1f, lightFactor);
            
            return new Color(r, g, b, 1f);
        }
        
        /// <summary>
        /// Projects a spherical point to the appropriate coordinate system based on current GridMode.
        /// For spherical modes (Triangular, Hexagonal): returns 3D position on sphere.
        /// For Mollweide mode: returns 2D projected position with Z=0.
        /// </summary>
        /// <param name="spherePoint">Normalized point on unit sphere.</param>
        /// <param name="radius">Scale factor (typically sphere radius).</param>
        /// <returns>Projected vertex position.</returns>
        Vector3 ProjectVertex(Double3 spherePoint, float radius) {
            var gridMode = PlanetSettings.GetInstance().GetGridMode();
            
            if (gridMode == PlanetMeshSettings.GridMode.Mollweide) {
                var centralMeridianOffsetDegrees = PlanetSettings.GetInstance().GetCentralMeridianOffset();
                var options = new ProjectionOptions {
                    CentralMeridianOffset = centralMeridianOffsetDegrees * Double3.Deg2Rad
                };
                var projected = Mollweide.Project(spherePoint, options);
                return new Vector3(projected.x * radius, projected.y * radius, 0f);
            }
            
            // Spherical projection (Triangular, Hexagonal)
            return (spherePoint * radius).ToVector3();
        }

        /// <summary>
        /// Sets up the material for this feature using the custom FeatureCell shader.
        /// The shader uses vertex colors for cells, _EdgeColor for inner edges, and _BorderColor for external border.
        /// </summary>
        void SetupMaterial() {
            var shader = Shader.Find("Basanos/FeatureCell");
            if (shader == null) {
                Debug.LogWarning("Basanos/FeatureCell shader not found, falling back to URP Unlit");
                shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Standard");
            }
            
            var material = new Material(shader);
            material.name = $"FeatureMaterial_{Feature.ID}";
            
            // Set default edge color to white
            if (material.HasProperty("_EdgeColor")) {
                material.SetColor("_EdgeColor", Color.white);
            }
            
            // Set default border color to red
            if (material.HasProperty("_BorderColor")) {
                material.SetColor("_BorderColor", Color.black);
            }
            
            _meshRenderer.sharedMaterial = material;
        }
        #endregion
    }
}

