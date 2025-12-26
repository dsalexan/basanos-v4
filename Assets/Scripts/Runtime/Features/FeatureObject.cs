using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Timeline;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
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
        private bool _usePlanetSettings = true;
        
        [Tooltip("Method for determining cell colors when not using planet settings.")]
        [SerializeField]
        private PlanetMeshSettings.CellColorMode _colorMode = PlanetMeshSettings.CellColorMode.Features;
        
        [Header("Edge Coloring")]
        [Tooltip("Method for determining edge colors between cells.")]
        [SerializeField]
        private PlanetMeshSettings.EdgeColorMode _edgeColorMode = PlanetMeshSettings.EdgeColorMode.FlatColor;
        
        [Tooltip("Inset distance for cell edge borders (in radians on unit sphere).")]
        [SerializeField]
        [Range(0.001f, 0.05f)]
        private float _edgeInsetDistance = 0.01f;
        
        // Custom edge colors for EdgeColorMode.Custom
        // Key: (cellIndex, neighbourIndex, innerEdgeIndex) where innerEdgeIndex is 0, 1, or 2
        private Dictionary<(int cellIndex, int neighbourIndex, int innerEdgeIndex), Color> _customEdgeColors;
        
        private Feature Feature;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private FeatureKinematics _kinematics;
        
        // Stress visualization
        private CellCollection _cellCollection;
        private Dictionary<int, int> _cellToVertexStart;      // Maps cell index to outer vertex start
        private Dictionary<int, int> _cellToInnerVertexStart; // Maps cell index to inner vertex start
        private bool _isShowingStress;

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
            // Subscribe to color mode changes from PlanetSettings
            PlanetSettings.OnColorModeChanged += HandleColorModeChanged;
            Debug.Log($"FeatureObject {gameObject.name}: Subscribed to OnColorModeChanged, _usePlanetSettings={_usePlanetSettings}");
        }
        
        void OnDisable() {
            // Unsubscribe from color mode changes
            PlanetSettings.OnColorModeChanged -= HandleColorModeChanged;
        }
        
        /// <summary>
        /// Handles color mode change events from PlanetSettings.
        /// Updates visualization if this feature uses planet settings.
        /// </summary>
        void HandleColorModeChanged(PlanetMeshSettings.CellColorMode newMode) {
            Debug.Log($"FeatureObject {gameObject.name}: HandleColorModeChanged called with mode={newMode}, _usePlanetSettings={_usePlanetSettings}");
            if (!_usePlanetSettings) return;
            
            // Regenerate mesh with new color mode
            try {
                var planetSettings = PlanetSettings.GetInstance();
                Debug.Log($"FeatureObject {gameObject.name}: Calling UpdateVisualization with resolution={planetSettings.GetResolution()}, radius={planetSettings.GetRadius()}");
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
            if (_cellCollection == null && Feature?.SphericalPolygon != null) {
                _cellCollection = CellCollection.FromPolygon(resolution, Feature.SphericalPolygon);
            }
            return _cellCollection;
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
            _customEdgeColors ??= new Dictionary<(int, int, int), Color>();
            _customEdgeColors[(cellIndex, neighbourIndex, innerEdgeIndex)] = color;
        }
        
        /// <summary>
        /// Clears all custom edge colors.
        /// </summary>
        public void ClearCustomEdgeColors() {
            _customEdgeColors?.Clear();
        }
        
        /// <summary>
        /// Gets the custom edge colors dictionary.
        /// Returns null if no custom colors have been set.
        /// </summary>
        public Dictionary<(int cellIndex, int neighbourIndex, int innerEdgeIndex), Color> GetCustomEdgeColors() {
            return _customEdgeColors;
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
        /// <param name="customColors">Dictionary mapping (cellIndex, neighbourIndex, innerEdgeIndex) to colors.</param>
        public void ApplyCustomEdgeColors(Dictionary<(int, int, int), Color> customColors) {
            _customEdgeColors = customColors == null ? new Dictionary<(int, int, int), Color>() : new Dictionary<(int, int, int), Color>(customColors);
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

        #endregion

        #region Internals
        /// <summary>
        /// Generates a mesh from the feature's base polygon.
        /// Creates separate vertices per triangle for flat shading control.
        /// Edge triangles use alpha=0 (shader uses _EdgeColor), inner triangles use alpha=1 (vertex color).
        /// Tracks cell-to-vertex mapping for stress visualization.
        /// </summary>
        void GenerateMesh(int resolution, float sphereRadius) {
            if (Feature?.SphericalPolygon == null || Feature.SphericalPolygon.Count < 3) {
                Debug.LogWarning($"Feature {Feature?.ID} has invalid polygon (need at least 3 vertices).");
                return;
            }

            // Create BarycentricPolygon from base polygon
            _cellCollection = CellCollection.FromPolygon(resolution, Feature.SphericalPolygon);
            if (_cellCollection == null) {
                Debug.LogError($"Failed to create cell collection from polygon for feature {Feature.ID}");
                return;
            }

            var dual = _cellCollection.Dual;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            
            // Track cell to vertex mapping for stress visualization
            _cellToVertexStart = new Dictionary<int, int>();
            _cellToInnerVertexStart = new Dictionary<int, int>();

            foreach (var cellIndex in _cellCollection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;

                var centre = cell.Centre;
                int boundaryCount = cell.Boundary.Count;
                
                // Get the cell color based on current color mode
                Color cellColor = GetCellColor(cellIndex, resolution, dual);
                Color cellColorWithAlpha = new Color(cellColor.r, cellColor.g, cellColor.b, 1f);
                
                // Pre-compute boundary positions for 4 rings: outer, ring1, ring2, inner
                // This divides _edgeInsetDistance into 3 equal parts for 3 inner edges
                const int InnerEdgeCount = 3;
                var outerPositions = new List<Vector3>(boundaryCount);
                var ring1Positions = new List<Vector3>(boundaryCount);
                var ring2Positions = new List<Vector3>(boundaryCount);
                var innerPositions = new List<Vector3>(boundaryCount);
                
                for (int i = 0; i < boundaryCount; i++) {
                    var boundaryPoint = cell.Boundary[i];
                    
                    // Outer position (on the boundary)
                    outerPositions.Add((boundaryPoint * sphereRadius).ToVector3());
                    
                    // Calculate arc distance for t interpolation
                    double arcDistance = Math.Acos(Math.Clamp(Double3.Dot(boundaryPoint, centre), -1.0, 1.0));
                    double tFull = Math.Clamp(_edgeInsetDistance / arcDistance, 0, 1);
                    
                    // Ring 1: 1/3 of the way to inner
                    double t1 = tFull / 3.0;
                    var ring1Point = Double3.SlerpUnclamped(boundaryPoint, centre, t1);
                    ring1Positions.Add((ring1Point * sphereRadius).ToVector3());
                    
                    // Ring 2: 2/3 of the way to inner
                    double t2 = (tFull * 2.0) / 3.0;
                    var ring2Point = Double3.SlerpUnclamped(boundaryPoint, centre, t2);
                    ring2Positions.Add((ring2Point * sphereRadius).ToVector3());
                    
                    // Inner position (fully inset)
                    var insetPoint = Double3.SlerpUnclamped(boundaryPoint, centre, tFull);
                    innerPositions.Add((insetPoint * sphereRadius).ToVector3());
                }
                
                // Record starting vertex index for edge triangles
                _cellToVertexStart[cellIndex] = vertices.Count;
                
                // Build 3 inner edge quads per cell edge - each triangle gets its own vertices
                // Edge i corresponds to neighbour at index i in the cell's neighbourhood
                for (int i = 0; i < boundaryCount; i++) {
                    int nextI = (i + 1) % boundaryCount;
                    int neighbourIndex = i; // Edge i shares with neighbour at Neighbourhood[cellIndex][i]
                    
                    // Get ring positions for this edge
                    var ringPositions = new List<Vector3>[] {
                        new List<Vector3> { outerPositions[i], outerPositions[nextI] },     // Ring 0: outer
                        new List<Vector3> { ring1Positions[i], ring1Positions[nextI] },     // Ring 1
                        new List<Vector3> { ring2Positions[i], ring2Positions[nextI] },     // Ring 2
                        new List<Vector3> { innerPositions[i], innerPositions[nextI] }      // Ring 3: inner
                    };
                    
                    // Generate 3 quads (6 triangles) for this edge - one for each inner edge index
                    for (int innerEdgeIndex = 0; innerEdgeIndex < InnerEdgeCount; innerEdgeIndex++) {
                        var outerRingA = ringPositions[innerEdgeIndex][0];
                        var outerRingB = ringPositions[innerEdgeIndex][1];
                        var innerRingA = ringPositions[innerEdgeIndex + 1][0];
                        var innerRingB = ringPositions[innerEdgeIndex + 1][1];
                        
                        // Get edge color based on current edge color mode and inner edge index
                        Color edgeColor = GetEdgeColor(cellIndex, neighbourIndex, innerEdgeIndex, cellColor);
                        
                        // Triangle 1: outerA, innerA, outerB
                        int triStart = vertices.Count;
                        vertices.Add(outerRingA);
                        vertices.Add(innerRingA);
                        vertices.Add(outerRingB);
                        normals.Add(outerRingA.normalized);
                        normals.Add(innerRingA.normalized);
                        normals.Add(outerRingB.normalized);
                        colors.Add(edgeColor);
                        colors.Add(edgeColor);
                        colors.Add(edgeColor);
                        triangles.Add(triStart);
                        triangles.Add(triStart + 1);
                        triangles.Add(triStart + 2);
                        
                        // Triangle 2: outerB, innerA, innerB
                        triStart = vertices.Count;
                        vertices.Add(outerRingB);
                        vertices.Add(innerRingA);
                        vertices.Add(innerRingB);
                        normals.Add(outerRingB.normalized);
                        normals.Add(innerRingA.normalized);
                        normals.Add(innerRingB.normalized);
                        colors.Add(edgeColor);
                        colors.Add(edgeColor);
                        colors.Add(edgeColor);
                        triangles.Add(triStart);
                        triangles.Add(triStart + 1);
                        triangles.Add(triStart + 2);
                    }
                }
                
                // Record starting vertex index for inner triangles (for stress visualization)
                _cellToInnerVertexStart[cellIndex] = vertices.Count;
                
                // Build inner hexagon triangles (fan triangulation) - each triangle gets its own vertices
                for (int i = 1; i < boundaryCount - 1; i++) {
                    var v0 = innerPositions[0];
                    var v1 = innerPositions[i + 1];
                    var v2 = innerPositions[i];
                    
                    int triStart = vertices.Count;
                    vertices.Add(v0);
                    vertices.Add(v1);
                    vertices.Add(v2);
                    normals.Add(v0.normalized);
                    normals.Add(v1.normalized);
                    normals.Add(v2.normalized);
                    colors.Add(cellColorWithAlpha);
                    colors.Add(cellColorWithAlpha);
                    colors.Add(cellColorWithAlpha);
                    triangles.Add(triStart);
                    triangles.Add(triStart + 1);
                    triangles.Add(triStart + 2);
                }
            }
            
            // Build external border around the entire feature
            BuildExternalBorder(sphereRadius, vertices, normals, colors, triangles);

            if (triangles.Count == 0) {
                Debug.LogWarning($"Feature {Feature.ID} generated an empty mesh.");
                return;
            }

            var mesh = new Mesh();
            mesh.name = $"FeatureMesh_{Feature.ID}";
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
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
                var outerA = (a.Centroid * sphereRadius).ToVector3();
                var outerB = (b.Centroid * sphereRadius).ToVector3();
                
                // Compute inset positions (slerp towards offset)
                double arcDistanceA = Math.Acos(Math.Clamp(Double3.Dot(a.Centroid, a.Offset), -1.0, 1.0));
                double ta = Math.Clamp(_edgeInsetDistance / arcDistanceA, 0, 1);
                var insetA = Double3.SlerpUnclamped(a.Centroid, a.Offset, ta);
                var innerA = (insetA * sphereRadius).ToVector3();
                
                double arcDistanceB = Math.Acos(Math.Clamp(Double3.Dot(b.Centroid, b.Offset), -1.0, 1.0));
                double tb = Math.Clamp(_edgeInsetDistance / arcDistanceB, 0, 1);
                var insetB = Double3.SlerpUnclamped(b.Centroid, b.Offset, tb);
                var innerB = (insetB * sphereRadius).ToVector3();
                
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
            
            return CellColor.Compute(dual, cellIndex, new CellColor.ComputeOptions {
                ColorMode = colorMode,
                Resolution = resolution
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
        Color GetEdgeColor(int cellIndex, int neighbourIndex, int innerEdgeIndex, Color cellColor) {
            switch (_edgeColorMode) {
                case PlanetMeshSettings.EdgeColorMode.FlatColor:
                    return new Color(0, 0, 0, 0); // Alpha=0: shader uses _EdgeColor
                    
                case PlanetMeshSettings.EdgeColorMode.SameAsCell:
                    return new Color(cellColor.r, cellColor.g, cellColor.b, 1f);
                    
                case PlanetMeshSettings.EdgeColorMode.DarkerShade:
                    return new Color(cellColor.r * 0.6f, cellColor.g * 0.6f, cellColor.b * 0.6f, 1f);
                    
                case PlanetMeshSettings.EdgeColorMode.NeighbourIndex:
                    return GetNeighbourIndexColor(neighbourIndex, innerEdgeIndex);
                    
                case PlanetMeshSettings.EdgeColorMode.Custom:
                    if (_customEdgeColors != null && 
                        _customEdgeColors.TryGetValue((cellIndex, neighbourIndex, innerEdgeIndex), out var customColor)) {
                        return new Color(customColor.r, customColor.g, customColor.b, 1f);
                    }
                    return new Color(0, 0, 0, 0); // Fallback to material edge color
                    
                case PlanetMeshSettings.EdgeColorMode.TectonicFailure:
                    // TectonicFailure mode uses custom edge colors populated by ApplyTectonicFailureVisualization
                    if (_customEdgeColors != null && 
                        _customEdgeColors.TryGetValue((cellIndex, neighbourIndex, innerEdgeIndex), out var tectonicColor)) {
                        return new Color(tectonicColor.r, tectonicColor.g, tectonicColor.b, 1f);
                    }
                    return new Color(0.4f, 0.4f, 0.4f, 1f); // Grey fallback for edges without tectonic data
                    
                default:
                    return new Color(0, 0, 0, 0);
            }
        }
        
        /// <summary>
        /// Gets a rainbow color based on neighbour index, with shade variation by inner edge index.
        /// innerEdgeIndex 0 = lighter (outer), 1 = regular, 2 = darker (closest to cell center).
        /// </summary>
        Color GetNeighbourIndexColor(int neighbourIndex, int innerEdgeIndex) {
            var c = NeighbourColors[neighbourIndex % NeighbourColors.Length];
            
            switch (innerEdgeIndex) {
                case 0: // Lighter - lerp towards white
                    return new Color(
                        Mathf.Lerp(c.r, 1f, 0.4f),
                        Mathf.Lerp(c.g, 1f, 0.4f),
                        Mathf.Lerp(c.b, 1f, 0.4f),
                        1f);
                case 1: // Regular - base color
                    return new Color(c.r, c.g, c.b, 1f);
                case 2: // Darker - multiply down
                default:
                    return new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, 1f);
            }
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

