using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Visualization;
using Basanos.Runtime.Visualization.Projection;
using Basanos.Runtime.Planet.Coloring;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Unity;
using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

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
        [Tooltip("How the feature mesh is generated. Cells draws the cell grid, shared internal edge bands, and the feature perimeter ribbon. RawPolygons keeps the same canonical fill and perimeter ribbon but omits the internal cell-edge bands.")]
        [SerializeField]
        private PlanetMeshSettings.FeatureMeshMode _meshMode = PlanetMeshSettings.FeatureMeshMode.Cells;
        
        [Header("Edge Coloring")]
        [Tooltip("Method for determining edge colors between cells.")]
        [SerializeField]
        private PlanetMeshSettings.EdgeColorMode _edgeColorMode = PlanetMeshSettings.EdgeColorMode.SameAsCell;
        
        [Tooltip("Display/readability width of the feature perimeter ribbon relative to current cell size.")]
        [FormerlySerializedAs("_edgeInsetPercentage")]
        [SerializeField]
        [Range(0.01f, 0.5f)]
        private float _perimeterRibbonWidthFraction = 0.2f;
        
        // Transient local overlays are explicit and must not rewrite the durable
        // authoring state stored on Feature.
        private Dictionary<(int, int, int), EdgeColorSpec> _transientEdgeColorSpecs = new();
        private PlanetMeshSettings.EdgeColorMode? _transientEdgeColorModeOverride;
        
        private Feature Feature;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private FeatureKinematics _kinematics;
        
        // Stress visualization
        private CellCollection _cellCollection;
        private Dictionary<int, int> _cellToVertexStart;      // Maps cell index to outer vertex start
        private Dictionary<int, int> _cellToInnerVertexStart; // Maps cell index to inner vertex start
        private bool _isShowingStress;
        
        private Dictionary<int, Color> _transientCellFillColors;
        private PlanetMeshSettings.CellColorMode? _transientCellColorModeOverride;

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
            // FeatureObjects self-refresh only for planet color-mode changes. Broad
            // visualization-context refreshes are owned by FeaturesManager so both
            // edit mode and play mode rebuild borders through the same path.
            PlanetSettings.OnColorModeChanged += HandleColorModeChanged;
        }
        
        void OnDisable() {
            // Unsubscribe from local color-mode changes.
            PlanetSettings.OnColorModeChanged -= HandleColorModeChanged;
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
            _perimeterRibbonWidthFraction = feature.PerimeterRibbonWidthFraction;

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
            _perimeterRibbonWidthFraction = Feature.PerimeterRibbonWidthFraction;
            
            // Regenerate mesh with current color mode settings
            GenerateMesh(resolution, sphereRadius);
            
            // Ensure material exists for vertex color display
            if (_meshRenderer.sharedMaterial == null) {
                SetupMaterial();
            }
            UpdateMaterialColors();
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
            _transientEdgeColorSpecs[(cellIndex, neighbourIndex, innerEdgeIndex)] = EdgeColorSpec.FromColor(color);
        }
        
        /// <summary>
        /// Clears all custom edge colors.
        /// </summary>
        public void ClearCustomEdgeColors() {
            _transientEdgeColorSpecs.Clear();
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
        //         Color cellColor = ResolveCellFillColor(surfaceState, cellIndex);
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
            _transientEdgeColorSpecs = edgeColorSpecs == null
                ? new Dictionary<(int, int, int), EdgeColorSpec>()
                : new Dictionary<(int, int, int), EdgeColorSpec>(edgeColorSpecs);
            _transientEdgeColorModeOverride = PlanetMeshSettings.EdgeColorMode.TectonicFailure;
            RefreshCurrentVisualization();
        }
        
        /// <summary>
        /// Clears tectonic failure visualization and restores default edge colors.
        /// </summary>
        public void ClearVisualization() {
            ClearCustomEdgeColors();
            _transientEdgeColorModeOverride = null;
            RefreshCurrentVisualization();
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
            _transientCellFillColors = cellColors != null
                ? new Dictionary<int, Color>(cellColors)
                : new Dictionary<int, Color>();
            _transientCellColorModeOverride = PlanetMeshSettings.CellColorMode.Clustering;
            RefreshCurrentVisualization();
        }
        
        /// <summary>
        /// Clears cluster visualization and restores default color mode.
        /// Only updates vertex colors without regenerating mesh geometry.
        /// </summary>
        public void ClearClusterVisualization() {
            _transientCellFillColors = null;
            _transientCellColorModeOverride = null;
            RefreshCurrentVisualization();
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
            GridColorSurfaceState surfaceState = BuildFeatureSurfaceState(dual, resolution);
            if (surfaceState == null) {
                return;
            }

            int edgeBandCount = Mathf.Max(1, surfaceState.EdgeBandCount);
            
            foreach (var cellIndex in _cellCollection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;
                
                int boundaryCount = cell.Boundary.Count;
                Color cellColor = ResolveCellFillColor(surfaceState, cellIndex);
                
                // Update edge triangle colors
                if (_cellToVertexStart != null && _cellToVertexStart.TryGetValue(cellIndex, out int edgeStart)) {
                    int vertexIndex = edgeStart;
                    
                    for (int i = 0; i < boundaryCount; i++) {
                        int edgeSlot = (i + 1) % boundaryCount;
                        
                        for (int bandIndex = 0; bandIndex < edgeBandCount; bandIndex++) {
                            Color edgeColor = ResolveDirectedEdgeBandColor(surfaceState, cellIndex, edgeSlot, bandIndex, cellColor);
                            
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
            UpdateMaterialColors();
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
            // Create CellCollection from all feature polygons (via cache)
            _cellCollection = FeatureDataCache.GetCellCollection(Feature, resolution);
            if (_cellCollection == null) {
                Debug.LogError($"Failed to create cell collection from polygon for feature {Feature.ID}");
                return;
            }

            List<CellCollection.ContourCorridor> contourCorridors = FeatureDataCache.GetContourCorridors(Feature, resolution);
            _cellCollection.Boundary = FeatureDataCache.GetPrimaryBoundaryLoop(Feature, resolution);

            var dual = _cellCollection.Dual;
            GridColorSurfaceState surfaceState = BuildFeatureSurfaceState(dual, resolution);
            if (surfaceState == null) {
                return;
            }

            if (_meshMode == PlanetMeshSettings.FeatureMeshMode.RawPolygons) {
                GenerateMeshFromRawPolygons(sphereRadius, surfaceState, contourCorridors);
                return;
            }

            var spec = new MeshSpec();
            VisualizationContext visualizationContext = VisualizationService.GetCurrentContext();
            bool isMollweide = visualizationContext.IsMollweide;
            
            // Track cell to vertex mapping for stress visualization
            _cellToVertexStart = new Dictionary<int, int>();
            _cellToInnerVertexStart = new Dictionary<int, int>();

            foreach (var cellIndex in _cellCollection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;

                var centre = cell.Centre;
                int boundaryCount = cell.Boundary.Count;
                Color cellColor = ResolveCellFillColor(surfaceState, cellIndex);

                if (isMollweide) {
                    GenerateMollweideCellMesh(cellIndex, centre, cell.Boundary, sphereRadius, cellColor, surfaceState, spec);
                    continue;
                }
                
                int edgeBandCount = Mathf.Max(1, surfaceState.EdgeBandCount);
                float internalBandWidthFraction = ResolveInternalEdgeBandWidthFraction(edgeBandCount);
                double totalInternalBandInsetFraction = internalBandWidthFraction * edgeBandCount;
                var rings = new List<Vector3>[edgeBandCount + 1];
                for (int ringIndex = 0; ringIndex <= edgeBandCount; ringIndex++) {
                    rings[ringIndex] = new List<Vector3>(boundaryCount);
                }

                for (int i = 0; i < boundaryCount; i++) {
                    var boundaryPoint = cell.Boundary[i];
                    double tFullInset = Math.Clamp(totalInternalBandInsetFraction, 0d, 1d);
                    
                    for (int ringIndex = 0; ringIndex <= edgeBandCount; ringIndex++) {
                        Double3 ringPoint = boundaryPoint;
                        if (ringIndex > 0) {
                            ringPoint = Double3.SlerpUnclamped(
                                boundaryPoint,
                                centre,
                                tFullInset * (ringIndex / (double)edgeBandCount));
                        }
                        
                        rings[ringIndex].Add(ProjectVertex(ringPoint, sphereRadius));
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
                    
                    for (int bandIndex = 0; bandIndex < edgeBandCount; bandIndex++) {
                        var outerRingA = ringPositions[bandIndex][0];
                        var outerRingB = ringPositions[bandIndex][1];
                        var innerRingA = ringPositions[bandIndex + 1][0];
                        var innerRingB = ringPositions[bandIndex + 1][1];
                        
                        Color edgeColor = ResolveDirectedEdgeBandColor(surfaceState, cellIndex, neighbourIndex, bandIndex, cellColor);
                        
                        spec.AddTriangle(outerRingA, innerRingA, outerRingB, edgeColor);
                        spec.AddTriangle(outerRingB, innerRingA, innerRingB, edgeColor);
                    }
                }
                
                // Record starting vertex index for inner triangles (for stress visualization)
                _cellToInnerVertexStart[cellIndex] = spec.Vertices.Count;
                
                // Build inner hexagon triangles (fan triangulation) - each triangle gets its own vertices
                if (Feature.UseFillColor) {
                    for (int i = 1; i < boundaryCount - 1; i++) {
                        var v0 = rings[edgeBandCount][0];
                        var v1 = rings[edgeBandCount][i + 1];
                        var v2 = rings[edgeBandCount][i];

                        spec.AddTriangle(v0, v1, v2, cellColor);
                    }
                }
            }
            
            // Build external border around the entire feature
            BuildExternalBorder(contourCorridors, sphereRadius, spec.Vertices, spec.Normals, spec.Colors, spec.Triangles);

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
        void BuildExternalBorder(
            IReadOnlyList<CellCollection.ContourCorridor> contourCorridors,
            float sphereRadius,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color> colors,
            List<int> triangles) {
            if (!Feature.UseBorderColor) return;
            if (contourCorridors == null || contourCorridors.Count == 0) return;

            List<FeatureBorderContourBuilder.FeatureBorderBandLoop> borderBands =
                FeatureBorderContourBuilder.BuildBorderBands(contourCorridors, Feature.BorderContourMode, _perimeterRibbonWidthFraction);
            if (borderBands.Count == 0) return;

            if (VisualizationService.GetCurrentContext().IsMollweide) {
                BuildExternalBorderMollweide(borderBands, vertices, normals, colors, triangles);
                return;
            }

            Color borderColor = new Color(0, 0, 0, 0.5f);

            for (int bandIndex = 0; bandIndex < borderBands.Count; bandIndex++) {
                IReadOnlyList<Double3> outerPoints = borderBands[bandIndex].OuterLoop.Points;
                IReadOnlyList<Double3> innerPoints = borderBands[bandIndex].InnerLoop.Points;
                int boundaryCount = Math.Min(outerPoints.Count, innerPoints.Count);
                if (boundaryCount < 3) continue;

                for (int i = 0; i < boundaryCount; i++) {
                    int nextI = (i + 1) % boundaryCount;
                    Vector3 outerA = ProjectVertex(outerPoints[i], sphereRadius);
                    Vector3 outerB = ProjectVertex(outerPoints[nextI], sphereRadius);
                    Vector3 innerA = ProjectVertex(innerPoints[i], sphereRadius);
                    Vector3 innerB = ProjectVertex(innerPoints[nextI], sphereRadius);

                    AddSphericalBorderTriangle(outerA, outerB, innerA, borderColor, vertices, normals, colors, triangles);
                    AddSphericalBorderTriangle(outerB, innerB, innerA, borderColor, vertices, normals, colors, triangles);
                }
            }
        }

        void GenerateMollweideCellMesh(
            int cellIndex,
            Double3 centre,
            List<Double3> boundary,
            float sphereRadius,
            Color cellColor,
            GridColorSurfaceState surfaceState,
            MeshSpec spec) {
            if (boundary == null || boundary.Count < 3) return;

            int edgeBandCount = Mathf.Max(1, surfaceState.EdgeBandCount);
            float internalBandWidthFraction = ResolveInternalEdgeBandWidthFraction(edgeBandCount);
            VisualizationContext visualizationContext = VisualizationService.GetCurrentContext();
            ProjectedPolygonSet projectedCell = VisualizationService.ProjectPolygon(
                visualizationContext,
                centre,
                boundary,
                new ProjectedShapeOptions(VisualizationLayer.Feature));

            bool recordedEdgeStart = false;
            bool recordedInnerStart = false;

            for (int pieceIndex = 0; pieceIndex < projectedCell.Pieces.Count; pieceIndex++) {
                CanonicalProjectedPiece outerPiece = GetCanonicalMollweidePiece(projectedCell.Pieces[pieceIndex]);
                if (outerPiece.Boundary.Count < 3) continue;

                if (!recordedEdgeStart) {
                    _cellToVertexStart[cellIndex] = spec.Vertices.Count;
                    recordedEdgeStart = true;
                }

                Vector3 pieceCenter = CalculateCentroid2D(outerPiece.Boundary);
                var projectedBoundaries = new List<Vector3>[edgeBandCount + 1];
                for (int ringIndex = 0; ringIndex <= edgeBandCount; ringIndex++) {
                    float insetT = Mathf.Clamp01(internalBandWidthFraction * ringIndex);
                    projectedBoundaries[ringIndex] = BuildProjectedInsetBoundary(outerPiece.Boundary, pieceCenter, insetT);
                }

                int boundaryCount = outerPiece.Boundary.Count;
                if (boundaryCount < 3) continue;

                float fillFacingSign = GetFillFacingTriangleAreaSign(outerPiece.Boundary);
                for (int i = 0; i < boundaryCount; i++) {
                    int nextI = (i + 1) % boundaryCount;
                    int edgeSlot = ResolveProjectedCellEdgeSlot(outerPiece.SourceIndices, i, boundary.Count);

                    for (int bandIndex = 0; bandIndex < edgeBandCount; bandIndex++) {
                        IReadOnlyList<Vector3> outerBoundary = projectedBoundaries[bandIndex];
                        IReadOnlyList<Vector3> innerBoundary = projectedBoundaries[bandIndex + 1];
                        Color edgeColor = ResolveDirectedEdgeBandColor(surfaceState, cellIndex, edgeSlot, bandIndex, cellColor);

                        AddFlatTriangleWorld(outerBoundary[i], innerBoundary[i], outerBoundary[nextI], edgeColor,
                            fillFacingSign,
                            spec.Vertices, spec.Normals, spec.Colors, spec.Triangles);
                        AddFlatTriangleWorld(outerBoundary[nextI], innerBoundary[i], innerBoundary[nextI], edgeColor,
                            fillFacingSign,
                            spec.Vertices, spec.Normals, spec.Colors, spec.Triangles);
                    }
                }

                if (!recordedInnerStart) {
                    _cellToInnerVertexStart[cellIndex] = spec.Vertices.Count;
                    recordedInnerStart = true;
                }

                if (!Feature.UseFillColor) continue;

                IReadOnlyList<Vector3> fillBoundary = projectedBoundaries[edgeBandCount];
                Vector3 innerCenter = CalculateCentroid2D(fillBoundary);
                for (int i = 0; i < boundaryCount; i++) {
                    int nextI = (i + 1) % boundaryCount;
                    AddFlatTriangleWorld(innerCenter, fillBoundary[nextI], fillBoundary[i], cellColor,
                        fillFacingSign,
                        spec.Vertices, spec.Normals, spec.Colors, spec.Triangles);
                }
            }
        }

        void BuildExternalBorderMollweide(
            IReadOnlyList<FeatureBorderContourBuilder.FeatureBorderBandLoop> borderBands,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color> colors,
            List<int> triangles) {
            Color borderColor = new Color(0, 0, 0, 0.5f);
            VisualizationContext visualizationContext = VisualizationService.GetCurrentContext();

            for (int bandIndex = 0; bandIndex < borderBands.Count; bandIndex++) {
                IReadOnlyList<Double3> outerSpherePoints = borderBands[bandIndex].OuterLoop.Points;
                IReadOnlyList<Double3> innerSpherePoints = borderBands[bandIndex].InnerLoop.Points;
                if (outerSpherePoints.Count < 3 || innerSpherePoints.Count < 3) continue;

                int boundaryCount = Math.Min(outerSpherePoints.Count, innerSpherePoints.Count);
                for (int i = 0; i < boundaryCount; i++) {
                    int nextI = (i + 1) % boundaryCount;
                    AddMollweideBorderSegment(
                        visualizationContext,
                        outerSpherePoints[i],
                        outerSpherePoints[nextI],
                        innerSpherePoints[i],
                        innerSpherePoints[nextI],
                        borderColor,
                        vertices,
                        normals,
                        colors,
                        triangles);
                }
            }
        }

        static void AddMollweideBorderSegment(
            VisualizationContext visualizationContext,
            Double3 outerStart,
            Double3 outerEnd,
            Double3 innerStart,
            Double3 innerEnd,
            Color borderColor,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color> colors,
            List<int> triangles) {
            List<double> parameters = BuildSharedProjectionCutParameters(
                visualizationContext,
                outerStart,
                outerEnd,
                innerStart,
                innerEnd);
            if (parameters.Count < 2) {
                return;
            }

            for (int parameterIndex = 0; parameterIndex < parameters.Count - 1; parameterIndex++) {
                double fromT = parameters[parameterIndex];
                double toT = parameters[parameterIndex + 1];
                if (toT - fromT <= 1e-6d) {
                    continue;
                }

                Double3 outerA = Double3.Slerp(outerStart, outerEnd, fromT).normalized;
                Double3 outerB = Double3.Slerp(outerStart, outerEnd, toT).normalized;
                Double3 innerA = Double3.Slerp(innerStart, innerEnd, fromT).normalized;
                Double3 innerB = Double3.Slerp(innerStart, innerEnd, toT).normalized;

                if (!TryProjectMollweideSideSegment(visualizationContext, outerA, outerB, out Vector3 projectedOuterA, out Vector3 projectedOuterB) ||
                    !TryProjectMollweideSideSegment(visualizationContext, innerA, innerB, out Vector3 projectedInnerA, out Vector3 projectedInnerB)) {
                    continue;
                }

                AddFlatTriangleWorldDoubleSided(
                    projectedOuterA,
                    projectedInnerA,
                    projectedOuterB,
                    borderColor,
                    vertices,
                    normals,
                    colors,
                    triangles);
                AddFlatTriangleWorldDoubleSided(
                    projectedOuterB,
                    projectedInnerA,
                    projectedInnerB,
                    borderColor,
                    vertices,
                    normals,
                    colors,
                    triangles);
            }
        }

        static List<double> BuildSharedProjectionCutParameters(
            VisualizationContext visualizationContext,
            Double3 outerStart,
            Double3 outerEnd,
            Double3 innerStart,
            Double3 innerEnd) {
            List<double> parameters = new() { 0d, 1d };
            AppendProjectionCutParameters(parameters, visualizationContext, outerStart, outerEnd);
            AppendProjectionCutParameters(parameters, visualizationContext, innerStart, innerEnd);
            parameters.Sort();

            List<double> unique = new(parameters.Count);
            for (int index = 0; index < parameters.Count; index++) {
                double parameter = parameters[index];
                if (unique.Count == 0 || Math.Abs(unique[^1] - parameter) > 1e-5d) {
                    unique.Add(parameter);
                }
            }

            return unique;
        }

        static void AppendProjectionCutParameters(
            List<double> parameters,
            VisualizationContext visualizationContext,
            Double3 segmentStart,
            Double3 segmentEnd) {
            Double3 rotatedStart = RotateIntoMollweideFrame(segmentStart, visualizationContext);
            Double3 rotatedEnd = RotateIntoMollweideFrame(segmentEnd, visualizationContext);
            TryAddProjectionCutParameter(parameters, rotatedStart, rotatedEnd, tryPole: true);
            TryAddProjectionCutParameter(parameters, rotatedStart, rotatedEnd, tryPole: false);
        }

        static void TryAddProjectionCutParameter(
            List<double> parameters,
            Double3 rotatedStart,
            Double3 rotatedEnd,
            bool tryPole) {
            bool crosses = tryPole
                ? Sphere.CrossesPole(rotatedStart, rotatedEnd)
                : Sphere.SegmentCrossesAntimeridian(rotatedStart, rotatedEnd);
            if (!crosses) {
                return;
            }

            bool found = tryPole
                ? Sphere.TryMinorArcPoleIntersection(rotatedStart, rotatedEnd, out Double3 cutPoint)
                : Sphere.TryMinorArcAntiMeridianIntersection(rotatedStart, rotatedEnd, out cutPoint);
            if (!found) {
                return;
            }

            double totalAngle = Sphere.AngleBetween(rotatedStart, rotatedEnd);
            if (totalAngle <= 1e-12d) {
                return;
            }

            double t = Sphere.AngleBetween(rotatedStart, cutPoint) / totalAngle;
            if (t <= 1e-6d || t >= 1d - 1e-6d) {
                return;
            }

            for (int i = 0; i < parameters.Count; i++) {
                if (Math.Abs(parameters[i] - t) <= 1e-5d) {
                    return;
                }
            }

            parameters.Add(t);
        }

        static bool TryProjectMollweideSideSegment(
            VisualizationContext visualizationContext,
            Double3 start,
            Double3 end,
            out Vector3 projectedStart,
            out Vector3 projectedEnd) {
            Double3 rotatedStart = RotateIntoMollweideFrame(start, visualizationContext);
            Double3 rotatedEnd = RotateIntoMollweideFrame(end, visualizationContext);
            Double3 rotatedMidpoint = Double3.Slerp(rotatedStart, rotatedEnd, 0.5d).normalized;
            Vector2 mapStart = ProjectRotatedMollweidePoint(rotatedStart, rotatedMidpoint, rotatedEnd);
            Vector2 mapEnd = ProjectRotatedMollweidePoint(rotatedEnd, rotatedStart, rotatedMidpoint);
            projectedStart = VisualizationLayering.ProjectMapPoint(visualizationContext, mapStart, VisualizationLayer.Feature);
            projectedEnd = VisualizationLayering.ProjectMapPoint(visualizationContext, mapEnd, VisualizationLayer.Feature);
            return true;
        }

        static Vector2 ProjectRotatedMollweidePoint(Double3 point, Double3 previous, Double3 next) {
            Double3 normalized = point.normalized;
            double latitude = Math.Asin(Math.Clamp(normalized.y, -1d, 1d));
            if (Sphere.IsOnPole(normalized)) {
                return Mollweide.Project(latitude, 0d);
            }

            double longitude = LongitudeRadians(normalized);
            if (Sphere.IsOnAntimeridian(normalized) || IsNearAntimeridian(longitude)) {
                longitude = ResolveLocalAntimeridianLongitude(previous, next);
            }

            return Mollweide.Project(latitude, longitude);
        }

        static double ResolveLocalAntimeridianLongitude(Double3 previous, Double3 next) {
            int sign = TryResolveLongitudeSign(previous, out int previousSign)
                ? previousSign
                : TryResolveLongitudeSign(next, out int nextSign)
                    ? nextSign
                    : 1;

            return sign * (Math.PI - 1e-9d);
        }

        static bool TryResolveLongitudeSign(Double3 point, out int sign) {
            Double3 normalized = point.normalized;
            if (Sphere.IsOnPole(normalized)) {
                sign = 0;
                return false;
            }

            double longitude = LongitudeRadians(normalized);
            if (IsNearAntimeridian(longitude)) {
                sign = normalized.x >= 0d ? 1 : -1;
                return Math.Abs(normalized.x) > 1e-9d;
            }

            sign = longitude >= 0d ? 1 : -1;
            return true;
        }

        static double LongitudeRadians(Double3 point) {
            double longitude = Math.Atan2(point.z, point.x) + Math.PI * 0.5d;
            return NormalizeLongitudeRadians(longitude);
        }

        static double NormalizeLongitudeRadians(double longitude) {
            double twoPi = Math.PI * 2d;
            longitude = longitude - Math.Floor((longitude + Math.PI) / twoPi) * twoPi;
            if (longitude < -Math.PI) {
                longitude += twoPi;
            }

            if (longitude >= Math.PI) {
                longitude -= twoPi;
            }

            return longitude;
        }

        static bool IsNearAntimeridian(double longitude) {
            return Math.Abs(Math.Abs(longitude) - Math.PI) < 1e-8d;
        }

        static Double3 RotateIntoMollweideFrame(Double3 direction, VisualizationContext visualizationContext) {
            Double3 normalized = direction.normalized;
            if (Math.Abs(visualizationContext.CentralMeridianOffsetRadians) >= 1e-12d) {
                normalized = Mollweide.RotateAroundYRadians(normalized, -visualizationContext.CentralMeridianOffsetRadians);
            }

            return Math.Abs(visualizationContext.EquatorOffsetRadians) < 1e-12d
                ? normalized
                : Mollweide.RotateAroundXRadians(normalized, -visualizationContext.EquatorOffsetRadians);
        }

        static Vector3 CalculateCentroid2D(IReadOnlyList<Vector3> boundary) {
            if (boundary == null || boundary.Count == 0) return Vector3.zero;

            Vector3 sum = Vector3.zero;
            for (int i = 0; i < boundary.Count; i++) {
                sum += boundary[i];
            }

            return sum / boundary.Count;
        }

        static List<Vector3> BuildProjectedInsetBoundary(
            IReadOnlyList<Vector3> boundary,
            Vector3 center,
            float insetT) {
            List<Vector3> insetBoundary = new(boundary?.Count ?? 0);
            if (boundary == null) return insetBoundary;

            for (int i = 0; i < boundary.Count; i++) {
                insetBoundary.Add(Vector3.Lerp(boundary[i], center, insetT));
            }

            return insetBoundary;
        }

        static int ResolveProjectedCellEdgeSlot(
            IReadOnlyList<int> sourceIndices,
            int segmentStartIndex,
            int sourceBoundaryCount) {
            if (sourceBoundaryCount <= 0 || sourceIndices == null || sourceIndices.Count == 0) {
                return 0;
            }

            int currentSource = GetProjectedSourceIndex(sourceIndices, segmentStartIndex);
            int nextSource = GetProjectedSourceIndex(sourceIndices, segmentStartIndex + 1);
            if (nextSource >= 0) {
                return nextSource % sourceBoundaryCount;
            }

            if (currentSource >= 0) {
                return (currentSource + 1) % sourceBoundaryCount;
            }

            return 0;
        }

        static int GetProjectedSourceIndex(IReadOnlyList<int> sourceIndices, int index) {
            if (sourceIndices == null || sourceIndices.Count == 0) {
                return -1;
            }

            int wrappedIndex = index % sourceIndices.Count;
            if (wrappedIndex < 0) {
                wrappedIndex += sourceIndices.Count;
            }

            return sourceIndices[wrappedIndex];
        }

        readonly struct CanonicalProjectedPiece {
            public CanonicalProjectedPiece(List<Vector3> boundary, List<int> sourceIndices) {
                Boundary = boundary ?? new List<Vector3>();
                SourceIndices = sourceIndices ?? new List<int>();
            }

            public List<Vector3> Boundary { get; }
            public List<int> SourceIndices { get; }
        }

        static CanonicalProjectedPiece GetCanonicalMollweidePiece(
            ProjectedPolygonSet.Piece piece,
            IReadOnlyList<int> sourceIndexRemap = null) {
            List<Vector3> boundary = piece.WorldVertices?.ToList() ?? new List<Vector3>();
            List<int> sourceIndices = CopyProjectedPieceSourceIndices(piece, boundary.Count, sourceIndexRemap);

            if (boundary.Count >= 3 && CalculateSignedArea2D(boundary) < 0f) {
                boundary.Reverse();
                sourceIndices.Reverse();
            }

            return new CanonicalProjectedPiece(boundary, sourceIndices);
        }

        static float CalculateSignedArea2D(IReadOnlyList<Vector3> boundary) {
            if (boundary == null || boundary.Count < 3) return 0f;

            double area = 0d;
            for (int i = 0; i < boundary.Count; i++) {
                Vector3 current = boundary[i];
                Vector3 next = boundary[(i + 1) % boundary.Count];
                area += ((double)current.x * next.y) - ((double)next.x * current.y);
            }

            return (float)(0.5d * area);
        }

        static float GetFillFacingTriangleAreaSign(IReadOnlyList<Vector3> boundary) {
            float boundaryArea = CalculateSignedArea2D(boundary);
            if (Mathf.Approximately(boundaryArea, 0f)) return 0f;

            return boundaryArea > 0f ? -1f : 1f;
        }

        static float CalculateSignedTriangleArea2D(Vector3 a, Vector3 b, Vector3 c) {
            return 0.5f * (((b.x - a.x) * (c.y - a.y)) - ((c.x - a.x) * (b.y - a.y)));
        }

        static List<int> CopyProjectedPieceSourceIndices(
            ProjectedPolygonSet.Piece piece,
            int vertexCount,
            IReadOnlyList<int> sourceIndexRemap = null) {
            List<int> sourceIndices = piece.SourceIndices == null || piece.SourceIndices.Count != vertexCount
                ? Enumerable.Range(0, vertexCount).ToList()
                : piece.SourceIndices.ToList();

            if (sourceIndexRemap == null || sourceIndexRemap.Count == 0) {
                return sourceIndices;
            }

            for (int index = 0; index < sourceIndices.Count; index++) {
                int sourceIndex = sourceIndices[index];
                if (sourceIndex < 0) {
                    continue;
                }

                if (sourceIndex >= sourceIndexRemap.Count) {
                    sourceIndices[index] = -1;
                    continue;
                }

                sourceIndices[index] = sourceIndexRemap[sourceIndex];
            }

            return sourceIndices;
        }

        static string BuildSourceIndexSignature(IReadOnlyList<int> sourceIndices, bool ignoreSeamMarkers = false) {
            if (sourceIndices == null || sourceIndices.Count == 0) {
                return string.Empty;
            }

            return ignoreSeamMarkers
                ? string.Join(",", sourceIndices.Where(index => index >= 0))
                : string.Join(",", sourceIndices);
        }

        static int CountSharedSourceIndices(IReadOnlyList<int> first, IReadOnlyList<int> second) {
            if (first == null || second == null || first.Count == 0 || second.Count == 0) {
                return 0;
            }

            HashSet<int> shared = new(first.Where(index => index >= 0));
            shared.IntersectWith(second.Where(index => index >= 0));
            return shared.Count;
        }

        static bool HasSeamSourceMarker(IReadOnlyList<int> sourceIndices) {
            return sourceIndices != null && sourceIndices.Any(index => index < 0);
        }

        static List<Vector3> ResampleProjectedBoundary(IReadOnlyList<Vector3> boundary, int targetCount) {
            List<Vector3> result = new();
            if (boundary == null || boundary.Count == 0 || targetCount <= 0) {
                return result;
            }

            if (boundary.Count == targetCount) {
                return boundary.ToList();
            }

            if (boundary.Count == 1) {
                for (int sampleIndex = 0; sampleIndex < targetCount; sampleIndex++) {
                    result.Add(boundary[0]);
                }

                return result;
            }

            float[] cumulativeLengths = new float[boundary.Count + 1];
            for (int index = 0; index < boundary.Count; index++) {
                Vector3 a = boundary[index];
                Vector3 b = boundary[(index + 1) % boundary.Count];
                cumulativeLengths[index + 1] = cumulativeLengths[index] + Vector3.Distance(a, b);
            }

            float totalLength = cumulativeLengths[^1];
            if (totalLength <= Mathf.Epsilon) {
                for (int sampleIndex = 0; sampleIndex < targetCount; sampleIndex++) {
                    result.Add(boundary[0]);
                }

                return result;
            }

            for (int sampleIndex = 0; sampleIndex < targetCount; sampleIndex++) {
                float targetDistance = totalLength * sampleIndex / targetCount;
                int segmentIndex = 0;
                while (segmentIndex < boundary.Count - 1 && cumulativeLengths[segmentIndex + 1] < targetDistance) {
                    segmentIndex++;
                }

                Vector3 segmentStart = boundary[segmentIndex];
                Vector3 segmentEnd = boundary[(segmentIndex + 1) % boundary.Count];
                float segmentStartDistance = cumulativeLengths[segmentIndex];
                float segmentLength = cumulativeLengths[segmentIndex + 1] - segmentStartDistance;
                float t = segmentLength <= Mathf.Epsilon ? 0f : (targetDistance - segmentStartDistance) / segmentLength;
                result.Add(Vector3.Lerp(segmentStart, segmentEnd, t));
            }

            return result;
        }

        List<Vector3> ResolveMatchingProjectedBoundary(
            IReadOnlyList<ProjectedPolygonSet.Piece> candidatePieces,
            CanonicalProjectedPiece referencePiece,
            Vector3 pieceCenter,
            float fallbackLerpT,
            IReadOnlyList<int> candidateSourceIndexRemap = null) {
            if (candidatePieces != null) {
                string referenceSignature = BuildSourceIndexSignature(referencePiece.SourceIndices);
                string referenceDenseSignature = BuildSourceIndexSignature(referencePiece.SourceIndices, ignoreSeamMarkers: true);
                bool referenceHasSeamMarker = HasSeamSourceMarker(referencePiece.SourceIndices);
                CanonicalProjectedPiece? bestDenseMatch = null;
                CanonicalProjectedPiece? bestOverlapMatch = null;
                int bestOverlapCount = 0;

                for (int pieceIndex = 0; pieceIndex < candidatePieces.Count; pieceIndex++) {
                    CanonicalProjectedPiece candidatePiece = GetCanonicalMollweidePiece(
                        candidatePieces[pieceIndex],
                        candidateSourceIndexRemap);
                    if (candidatePiece.Boundary.Count < 2) {
                        continue;
                    }

                    if (BuildSourceIndexSignature(candidatePiece.SourceIndices) == referenceSignature) {
                        return candidatePiece.Boundary.Count == referencePiece.Boundary.Count
                            ? candidatePiece.Boundary
                            : ResampleProjectedBoundary(candidatePiece.Boundary, referencePiece.Boundary.Count);
                    }

                    if (BuildSourceIndexSignature(candidatePiece.SourceIndices, ignoreSeamMarkers: true) == referenceDenseSignature) {
                        bestDenseMatch = candidatePiece;
                        continue;
                    }

                    int sharedSourceCount = CountSharedSourceIndices(referencePiece.SourceIndices, candidatePiece.SourceIndices);
                    if (sharedSourceCount > bestOverlapCount) {
                        bestOverlapCount = sharedSourceCount;
                        bestOverlapMatch = candidatePiece;
                    }
                }

                if (bestDenseMatch.HasValue) {
                    return ResampleProjectedBoundary(bestDenseMatch.Value.Boundary, referencePiece.Boundary.Count);
                }

                if (!referenceHasSeamMarker && bestOverlapMatch.HasValue && bestOverlapCount >= 2) {
                    return ResampleProjectedBoundary(bestOverlapMatch.Value.Boundary, referencePiece.Boundary.Count);
                }
            }

            return referencePiece.Boundary.Select(point => Vector3.Lerp(point, pieceCenter, fallbackLerpT)).ToList();
        }

        static Double3 AverageNormalized(IReadOnlyList<Double3> points) {
            if (points == null || points.Count == 0) return Double3.forward;

            Double3 sum = Double3.zero;
            for (int i = 0; i < points.Count; i++) {
                sum += points[i];
            }

            return sum.sqrMagnitude > Double3.kEpsilon ? sum.normalized : points[0].normalized;
        }

        static void AddFlatTriangleWorld(
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Color color,
            float desiredAreaSign,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color> colors,
            List<int> triangles) {
            if (!Mathf.Approximately(desiredAreaSign, 0f)) {
                float actualAreaSign = CalculateSignedTriangleArea2D(a, b, c);
                if (!Mathf.Approximately(actualAreaSign, 0f) && Mathf.Sign(actualAreaSign) != Mathf.Sign(desiredAreaSign)) {
                    (b, c) = (c, b);
                }
            }

            int triStart = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            normals.Add(Vector3.back);
            normals.Add(Vector3.back);
            normals.Add(Vector3.back);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            triangles.Add(triStart);
            triangles.Add(triStart + 1);
            triangles.Add(triStart + 2);
        }

        static void AddFlatTriangleWorldDoubleSided(
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Color color,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color> colors,
            List<int> triangles) {
            AddFlatTriangleWorld(
                a,
                b,
                c,
                color,
                -1f,
                vertices,
                normals,
                colors,
                triangles);
            AddFlatTriangleWorld(
                a,
                c,
                b,
                color,
                1f,
                vertices,
                normals,
                colors,
                triangles);
        }

        static void AddSphericalBorderTriangle(
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Color color,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Color> colors,
            List<int> triangles) {
            int triStart = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            normals.Add(a.normalized);
            normals.Add(b.normalized);
            normals.Add(c.normalized);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            triangles.Add(triStart);
            triangles.Add(triStart + 1);
            triangles.Add(triStart + 2);
        }
        
        /// <summary>
        /// Generates a mesh using Primal triangulation for interior, with boundary stitching.
        /// This is more efficient than adaptive subdivision as it reuses existing topology.
        /// </summary>
        void GenerateMeshFromRawPolygons(
            float sphereRadius,
            GridColorSurfaceState surfaceState,
            IReadOnlyList<CellCollection.ContourCorridor> contourCorridors) {
            var spec = new MeshSpec();

            _cellToVertexStart = null;
            _cellToInnerVertexStart = null;

            if (_cellCollection != null) {
                foreach (int cellIndex in _cellCollection.Set) {
                    Cell cell = _cellCollection.Dual.GetCell(cellIndex);
                    if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) {
                        continue;
                    }

                    Color cellColor = ResolveCellFillColor(surfaceState, cellIndex);
                    Vector3 center = ProjectVertex(cell.Centre, sphereRadius);
                    for (int vertexIndex = 0; vertexIndex < cell.Boundary.Count; vertexIndex++) {
                        int nextVertexIndex = (vertexIndex + 1) % cell.Boundary.Count;
                        Vector3 boundaryA = ProjectVertex(cell.Boundary[vertexIndex], sphereRadius);
                        Vector3 boundaryB = ProjectVertex(cell.Boundary[nextVertexIndex], sphereRadius);
                        spec.AddTriangle(center, boundaryB, boundaryA, cellColor);
                    }
                }
            }

            BuildExternalBorder(contourCorridors, sphereRadius, spec.Vertices, spec.Normals, spec.Colors, spec.Triangles);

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
        
        PlanetMeshSettings.CellColorMode ResolveRequestedCellColorMode(bool includeTransientOverride) {
            if (includeTransientOverride && _transientCellColorModeOverride.HasValue) {
                return _transientCellColorModeOverride.Value;
            }

            return _usePlanetSettings
                ? PlanetSettings.GetInstance().GetColorMode()
                : _colorMode;
        }

        PlanetMeshSettings.EdgeColorMode ResolveRequestedEdgeColorMode(bool includeTransientOverride) {
            if (includeTransientOverride && _transientEdgeColorModeOverride.HasValue) {
                return _transientEdgeColorModeOverride.Value;
            }

            return _edgeColorMode;
        }

        static float ResolveInternalEdgeBandWidthFraction(int edgeBandCount) {
            try {
                VisualizationContext context = VisualizationService.GetCurrentContext();
                return PlanetMeshSurfaceMetadata.ResolveBorderBandWidthFraction(
                    edgeBandCount,
                    context.SharedGridEdgeBandWidthFraction);
            } catch {
                return PlanetMeshSurfaceMetadata.ResolveBorderBandWidthFraction(
                    edgeBandCount,
                    VisualizationSettings.DefaultSharedGridEdgeBandWidthFraction);
            }
        }

        GridColorSurfaceState BuildFeatureSurfaceState(Dual dual, int resolution) {
            if (dual?.Cells == null || _cellCollection?.Set == null) {
                return null;
            }

            PlanetMeshSettings.CellColorMode requestedColorMode = ResolveRequestedCellColorMode(includeTransientOverride: false);
            PlanetMeshSettings.CellColorMode resolvedRequestedColorMode =
                GridColorModeCatalog.ResolveRuntimeBaseMode(requestedColorMode, out string requestedModeWarning);
            // Feature-local surfaces use the same authored-base-plus-runtime-provider contract as the
            // shared planet surface. Analysis overlays are applied after this base color is resolved,
            // not by unwrapping or preserving an analysis-specific CellColorMode.
            PlanetMeshSettings.CellColorMode effectiveColorMode = resolvedRequestedColorMode;
            GridColorSurfaceState surfaceState = new(
                resolution,
                requestedColorMode,
                effectiveColorMode,
                dual.Cells.Length,
                PlanetMeshSurfaceMetadata.MaxEdgeSlotsPerCell,
                GridColorResolver.ResolveSharedEdgeBandCount());
            if (!string.IsNullOrWhiteSpace(requestedModeWarning)) {
                surfaceState.AddDiagnosticWarning(requestedModeWarning);
            }

            ApplyCellFillSurface(surfaceState, dual, resolution, effectiveColorMode, GridColorOverlayLayer.BaseSemanticColor, null);
            ApplyEdgeBandSurface(
                surfaceState,
                dual,
                ResolveRequestedEdgeColorMode(includeTransientOverride: false),
                GridColorOverlayLayer.BaseSemanticColor,
                null);

            GridColorResolver.ApplyAnalysisSurface(surfaceState);

            if (_transientCellColorModeOverride.HasValue || (_transientCellFillColors?.Count ?? 0) > 0) {
                PlanetMeshSettings.CellColorMode transientRequestedColorMode = GridColorModeCatalog.ResolveRuntimeBaseMode(
                    ResolveRequestedCellColorMode(includeTransientOverride: true),
                    out string transientModeWarning,
                    allowInternalOnly: true);
                if (!string.IsNullOrWhiteSpace(transientModeWarning)) {
                    surfaceState.AddDiagnosticWarning(transientModeWarning);
                }
                ApplyCellFillSurface(
                    surfaceState,
                    dual,
                    resolution,
                    transientRequestedColorMode,
                    GridColorOverlayLayer.FeatureLocalOverlay,
                    _transientCellFillColors);
            }

            if (_transientEdgeColorModeOverride.HasValue || (_transientEdgeColorSpecs?.Count ?? 0) > 0) {
                ApplyEdgeBandSurface(
                    surfaceState,
                    dual,
                    ResolveRequestedEdgeColorMode(includeTransientOverride: true),
                    GridColorOverlayLayer.FeatureLocalOverlay,
                    _transientEdgeColorSpecs);
            }

            return surfaceState;
        }

        void ApplyCellFillSurface(
            GridColorSurfaceState surfaceState,
            Dual dual,
            int resolution,
            PlanetMeshSettings.CellColorMode colorMode,
            GridColorOverlayLayer layer,
            IReadOnlyDictionary<int, Color> transientFillColors) {
            if (surfaceState == null || dual?.Cells == null || _cellCollection?.Set == null) {
                return;
            }

            foreach (int cellIndex in _cellCollection.Set) {
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                Color color = colorMode == PlanetMeshSettings.CellColorMode.Clustering &&
                              transientFillColors != null &&
                              transientFillColors.TryGetValue(cellIndex, out Color transientClusterColor)
                    ? transientClusterColor
                    : colorMode == PlanetMeshSettings.CellColorMode.Clustering
                        ? Color.grey
                        : CellColor.Compute(dual, cellIndex, new CellColor.ComputeOptions {
                            ColorMode = colorMode,
                            Resolution = resolution
                        });

                surfaceState.ApplyCellFill(cellIndex, color, layer);
            }
        }

        void ApplyEdgeBandSurface(
            GridColorSurfaceState surfaceState,
            Dual dual,
            PlanetMeshSettings.EdgeColorMode edgeColorMode,
            GridColorOverlayLayer layer,
            IReadOnlyDictionary<(int, int, int), EdgeColorSpec> edgeColorSpecs) {
            if (surfaceState == null || dual?.Neighbourhood == null || _cellCollection?.Set == null) {
                return;
            }

            foreach (int cellIndex in _cellCollection.Set) {
                if (cellIndex < 0 || cellIndex >= dual.Neighbourhood.Length || dual.Neighbourhood[cellIndex] == null) {
                    continue;
                }

                Color cellColor = ResolveCellFillColor(surfaceState, cellIndex);
                int edgeSlotCount = Math.Min(dual.Neighbourhood[cellIndex].Length, surfaceState.MaxEdgeSlotsPerCell);
                for (int edgeSlot = 0; edgeSlot < edgeSlotCount; edgeSlot++) {
                    for (int bandIndex = 0; bandIndex < surfaceState.EdgeBandCount; bandIndex++) {
                        EdgeColorSpec spec = BuildEdgeColorSpec(
                            edgeColorMode,
                            cellIndex,
                            edgeSlot,
                            bandIndex,
                            surfaceState.EdgeBandCount,
                            cellColor,
                            edgeColorSpecs);
                        Color edgeColor = spec.Type == EdgeColorType.DefaultToCellColor
                            ? cellColor
                            : spec.Color;
                        surfaceState.ApplyDirectedEdgeBand(cellIndex, edgeSlot, bandIndex, edgeColor, layer);
                    }
                }
            }
        }

        EdgeColorSpec BuildEdgeColorSpec(
            PlanetMeshSettings.EdgeColorMode edgeColorMode,
            int cellIndex,
            int edgeSlot,
            int bandIndex,
            int edgeBandCount,
            Color cellColor,
            IReadOnlyDictionary<(int, int, int), EdgeColorSpec> edgeColorSpecs) {
            switch (edgeColorMode) {
                case PlanetMeshSettings.EdgeColorMode.FlatColor:
                    return EdgeColorSpec.FromComponents(0f, 0f, 0f, 0f);
                case PlanetMeshSettings.EdgeColorMode.SameAsCell:
                    return EdgeColorSpec.DefaultToCellColorSpec;
                case PlanetMeshSettings.EdgeColorMode.DarkerShade:
                    return EdgeColorSpec.FromComponents(cellColor.r * 0.6f, cellColor.g * 0.6f, cellColor.b * 0.6f, 1f);
                case PlanetMeshSettings.EdgeColorMode.NeighbourIndex:
                    return EdgeColorSpec.FromColor(GetNeighbourIndexColor(edgeBandCount, edgeSlot, bandIndex));
                case PlanetMeshSettings.EdgeColorMode.Custom:
                case PlanetMeshSettings.EdgeColorMode.TectonicFailure:
                    if (edgeColorSpecs != null && edgeColorSpecs.TryGetValue((cellIndex, edgeSlot, bandIndex), out EdgeColorSpec customSpec)) {
                        return customSpec;
                    }

                    return EdgeColorSpec.DefaultToCellColorSpec;
                default:
                    return EdgeColorSpec.DefaultToCellColorSpec;
            }
        }

        Color ResolveCellFillColor(GridColorSurfaceState surfaceState, int cellIndex) {
            if (surfaceState == null ||
                cellIndex < 0 ||
                cellIndex >= surfaceState.CellFillColors.Length) {
                return Color.grey;
            }

            return surfaceState.CellFillColors[cellIndex];
        }

        Color ResolveDirectedEdgeBandColor(
            GridColorSurfaceState surfaceState,
            int cellIndex,
            int edgeSlot,
            int bandIndex,
            Color fallbackCellColor) {
            if (surfaceState == null) {
                return fallbackCellColor;
            }

            int directedEdgeBandIndex = surfaceState.GetDirectedEdgeBandIndex(cellIndex, edgeSlot, bandIndex);
            if (directedEdgeBandIndex < 0 ||
                directedEdgeBandIndex >= surfaceState.DirectedEdgeBandColors.Length) {
                return fallbackCellColor;
            }

            return surfaceState.DirectedEdgeBandColors[directedEdgeBandIndex];
        }
        
        /// <summary>
        /// Rainbow colors for NeighbourIndex edge color mode.
        /// </summary>
        static readonly Color[] NeighbourColors = {
            Color.red, Color.green, Color.blue, 
            Color.cyan, Color.magenta, Color.yellow
        };
        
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
        /// Projects a spherical point through the shared visualization subsystem.
        /// </summary>
        /// <param name="spherePoint">Normalized point on unit sphere.</param>
        /// <returns>Projected vertex position.</returns>
        Vector3 ProjectVertex(Double3 spherePoint, float radius) {
            return VisualizationService.ProjectDirectionToWorld(spherePoint, VisualizationLayer.Feature);
        }

        void RefreshCurrentVisualization() {
            try {
                PlanetSettings planetSettings = PlanetSettings.GetInstance();
                UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
            } catch (Exception e) {
                Debug.LogWarning($"FeatureObject: Failed to refresh visualization: {e.Message}");
            }
        }

        /// <summary>
        /// Updates the material's _BorderColor from the current Feature data.
        /// Call after SetupMaterial() and after any color field change.
        /// </summary>
        void UpdateMaterialColors() {
            if (_meshRenderer == null || _meshRenderer.sharedMaterial == null) return;
            if (Feature == null) return;

            var mat = _meshRenderer.sharedMaterial;

            if (Feature.UseBorderColor)
                mat.SetColor("_BorderColor", Feature.BorderColor);
            else
                mat.SetColor("_BorderColor", Color.clear); // invisible border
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
            UpdateMaterialColors();
        }
        #endregion
    }
}

namespace Basanos.Runtime.Features {
    /// <summary>
    /// Canonical feature-border contour builder shared by feature border rendering.
    /// Produces spherical border bands from the same ordered boundary and contour
    /// extraction model used by hex-grid contour workflows.
    /// </summary>
    public static class FeatureBorderContourBuilder {
        public readonly struct FeatureContourLoop {
            public FeatureContourLoop(int loopId, IReadOnlyList<Double3> points, IReadOnlyList<int> sourceIndices) {
                LoopId = loopId;
                Points = points ?? Array.Empty<Double3>();
                SourceIndices = sourceIndices ?? Array.Empty<int>();
            }

            public int LoopId { get; }
            public IReadOnlyList<Double3> Points { get; }
            public IReadOnlyList<int> SourceIndices { get; }
            public int Count => Points.Count;
        }

        public readonly struct FeatureBorderBandLoop {
            public FeatureBorderBandLoop(FeatureContourLoop outerLoop, FeatureContourLoop innerLoop) {
                OuterLoop = outerLoop;
                InnerLoop = innerLoop;
            }

            public FeatureContourLoop OuterLoop { get; }
            public FeatureContourLoop InnerLoop { get; }
            public int LoopId => OuterLoop.LoopId;
            public int Count => Math.Min(OuterLoop.Count, InnerLoop.Count);
        }

        public static List<FeatureBorderBandLoop> BuildBorderBands(
            IReadOnlyList<CellCollection.ContourCorridor> corridors,
            FeatureBorderContourMode mode,
            float edgeInsetPercentage) {
            List<FeatureBorderBandLoop> loops = new();
            if (corridors == null || corridors.Count == 0) {
                return loops;
            }

            float clampedInsetT = Mathf.Clamp01(edgeInsetPercentage);

            for (int loopIndex = 0; loopIndex < corridors.Count; loopIndex++) {
                CellCollection.ContourCorridor corridor = corridors[loopIndex];
                if (corridor.BoundaryCells == null || corridor.BoundaryCells.Count < 2) {
                    continue;
                }

                if (corridor.OuterLoop.Count < 2 || corridor.InnerLoop.Count < 2) {
                    continue;
                }

                int sampleCount = Math.Min(corridor.OuterLoop.Count, corridor.InnerLoop.Count);
                if (sampleCount < 2) {
                    continue;
                }

                List<Double3> outerPoints = new(sampleCount);
                List<Double3> innerPoints = new(sampleCount);
                List<int> sourceIndices = new(sampleCount);
                for (int index = 0; index < sampleCount; index++) {
                    Double3 outerPoint = corridor.OuterLoop.Samples[index].Position.normalized;
                    Double3 innerPoint = corridor.InnerLoop.Samples[index].Position.normalized;
                    if (outerPoints.Count > 0 &&
                        (outerPoints[^1] - outerPoint).sqrMagnitude <= 1e-12 &&
                        (innerPoints[^1] - innerPoint).sqrMagnitude <= 1e-12) {
                        continue;
                    }

                    outerPoints.Add(outerPoint);
                    innerPoints.Add(innerPoint);
                    sourceIndices.Add(corridor.OuterLoop.SourceIndices[index]);
                }

                if (outerPoints.Count < 2 || innerPoints.Count < 2) {
                    continue;
                }

                List<Double3> renderedOuterPoints = BuildInsetLoop(innerPoints, outerPoints, clampedInsetT);
                List<Double3> centrePoints = BuildCentreLoop(renderedOuterPoints, innerPoints);
                (List<Double3> outerBand, List<Double3> innerBand) = mode switch {
                    FeatureBorderContourMode.Outer => (renderedOuterPoints, centrePoints),
                    FeatureBorderContourMode.Centre => (renderedOuterPoints, innerPoints),
                    _ => (centrePoints, innerPoints)
                };

                loops.Add(new FeatureBorderBandLoop(
                    new FeatureContourLoop(corridor.LoopId, outerBand, sourceIndices),
                    new FeatureContourLoop(corridor.LoopId, innerBand, sourceIndices)));
            }

            return loops;
        }

        static List<Double3> BuildCentreLoop(IReadOnlyList<Double3> outerPoints, IReadOnlyList<Double3> innerPoints) {
            int count = Math.Min(outerPoints.Count, innerPoints.Count);
            List<Double3> centrePoints = new(count);
            for (int index = 0; index < count; index++) {
                centrePoints.Add(Double3.Slerp(outerPoints[index], innerPoints[index], 0.5d).normalized);
            }

            return centrePoints;
        }

        static List<Double3> BuildInsetLoop(
            IReadOnlyList<Double3> innerPoints,
            IReadOnlyList<Double3> outerTargets,
            float t) {
            int count = Math.Min(innerPoints.Count, outerTargets.Count);
            List<Double3> insetPoints = new(count);
            for (int index = 0; index < count; index++) {
                insetPoints.Add(Double3.SlerpUnclamped(innerPoints[index], outerTargets[index], t).normalized);
            }

            return insetPoints;
        }

        static List<Double3> CopyContourPoints(
            IReadOnlyList<CellCollection.ContourSample> samples,
            int sampleCount) {
            List<Double3> points = new(sampleCount);
            if (samples == null || sampleCount <= 0) {
                return points;
            }

            int limit = Math.Min(sampleCount, samples.Count);
            for (int index = 0; index < limit; index++) {
                AppendUniquePoint(points, samples[index].Position);
            }

            return points;
        }

        static void AppendUniquePoint(ICollection<Double3> target, Double3 point) {
            if (target is List<Double3> list &&
                list.Count > 0 &&
                (list[^1] - point).sqrMagnitude <= 1e-12) {
                return;
            }

            target.Add(point.normalized);
        }
    }
}
