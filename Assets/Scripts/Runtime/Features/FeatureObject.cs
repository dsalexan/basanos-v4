using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Kinematics.Analysis.StressAnalysis;
using Basanos.Topology.DualSubdividedIcosahedron;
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
        
        private Feature Feature;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private FeatureKinematics _kinematics;
        
        // Stress visualization
        private CellCollection _cellCollection;
        private Dictionary<int, int> _cellToVertexStart;
        private QuasiStaticAnalysis.AnalysisResult _stressResult;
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
                return Feature.GetTemporalState(Timeline.Instance.CurrentTime);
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
            if (Timeline.Instance != null) {
                UpdateKinematics(Timeline.Instance.CurrentTime);
            }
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
            
            GenerateMesh(resolution, sphereRadius);
            
            // Update material color
            if (_meshRenderer.sharedMaterial != null) {
                // Update both _BaseColor (URP) and color (fallback)
                if (_meshRenderer.sharedMaterial.HasProperty("_BaseColor")) _meshRenderer.sharedMaterial.SetColor("_BaseColor", Feature.VisualColor);
                else _meshRenderer.sharedMaterial.color = Feature.VisualColor;
            } else {
                // Recreate material if it doesn't exist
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
            var temporalState = Feature.GetTemporalState(currentTime);
            UpdateTemporalVisibility(temporalState);
            
            // Only update kinematics if feature is active
            if (temporalState == TemporalState.Active) {
                _kinematics.UpdateKinematics(currentTime);
            }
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
        /// Gets the feature's polygon rotated to the specified time.
        /// </summary>
        /// <param name="time">Time in millions of years ago (Ma).</param>
        /// <returns>List of rotated polygon vertices, or null if not available.</returns>
        public List<Double3> GetRotatedPolygon(double time) {
            return _kinematics?.GetRotatedPolygon(time);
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

        #endregion

        #region Stress Visualization

        /// <summary>
        /// Applies stress visualization colors to the mesh.
        /// </summary>
        /// <param name="stressResult">Analysis results with stress values.</param>
        /// <param name="stressType">Type of stress to visualize.</param>
        /// <param name="colorScheme">Color scheme to use.</param>
        /// <param name="useLogScale">Whether to use logarithmic scaling.</param>
        public void ApplyStressVisualization(
            QuasiStaticAnalysis.AnalysisResult stressResult,
            StressPostprocessor.StressType stressType = StressPostprocessor.StressType.MaxPrincipal,
            StressPostprocessor.ColorScheme colorScheme = StressPostprocessor.ColorScheme.BlueToRed,
            bool useLogScale = false) {
            
            if (stressResult == null || !stressResult.Success) return;
            if (_meshFilter == null || _meshFilter.mesh == null) return;
            if (_cellCollection == null) return;
            
            _stressResult = stressResult;
            
            // Get stress values (recompute if different type requested)
            var stresses = stressType == StressPostprocessor.StressType.MaxPrincipal
                ? stressResult.CellStress
                : StressPostprocessor.RecomputeStressScalars(stressResult, stressType);
            
            var (minStress, maxStress) = StressPostprocessor.GetStressRange(stresses);
            
            // Compute colors per cell
            var cellColors = StressPostprocessor.ComputeStressColors(
                stresses, minStress, maxStress, colorScheme, useLogScale);
            
            // Apply colors to mesh vertices
            ApplyCellColorsToMesh(cellColors);
            
            _isShowingStress = true;
        }

        /// <summary>
        /// Clears stress visualization and restores original colors.
        /// </summary>
        public void ClearStressVisualization() {
            if (_meshFilter == null || _meshFilter.mesh == null) return;
            
            // Restore solid color from feature
            var mesh = _meshFilter.mesh;
            var colors = new Color[mesh.vertexCount];
            Color baseColor = Feature?.VisualColor ?? Color.gray;
            
            for (int i = 0; i < colors.Length; i++) {
                colors[i] = baseColor;
            }
            
            mesh.colors = colors;
            _isShowingStress = false;
        }

        /// <summary>
        /// Applies displacement visualization to the mesh.
        /// </summary>
        public void ApplyDisplacementVisualization(
            QuasiStaticAnalysis.AnalysisResult stressResult,
            StressPostprocessor.ColorScheme colorScheme = StressPostprocessor.ColorScheme.BlueToRed) {
            
            if (stressResult == null || !stressResult.Success) return;
            if (_meshFilter == null || _meshFilter.mesh == null) return;
            if (_cellCollection == null) return;
            
            var displacementColors = StressPostprocessor.ComputeDisplacementColors(stressResult, colorScheme);
            ApplyCellColorsToMesh(displacementColors);
            
            _isShowingStress = true;
        }

        /// <summary>
        /// Applies per-cell colors to mesh vertices.
        /// </summary>
        private void ApplyCellColorsToMesh(Dictionary<int, Color> cellColors) {
            if (_meshFilter == null || _meshFilter.mesh == null) return;
            
            var mesh = _meshFilter.mesh;
            var colors = new Color[mesh.vertexCount];
            Color defaultColor = Feature?.VisualColor ?? Color.gray;
            
            // Initialize with default color
            for (int i = 0; i < colors.Length; i++) {
                colors[i] = defaultColor;
            }
            
            // Map cell colors to vertices using _cellToVertexStart
            if (_cellToVertexStart != null) {
                var dual = _cellCollection.Dual;
                
                foreach (var kvp in cellColors) {
                    int cellIndex = kvp.Key;
                    Color cellColor = kvp.Value;
                    
                    if (!_cellToVertexStart.TryGetValue(cellIndex, out int vertexStart)) continue;
                    
                    var cell = dual.GetCell(cellIndex);
                    if (cell == null || cell.Boundary == null) continue;
                    
                    // Color all vertices belonging to this cell
                    int numVerts = cell.Boundary.Count;
                    for (int i = 0; i < numVerts; i++) {
                        int vertIndex = vertexStart + i;
                        if (vertIndex < colors.Length) {
                            colors[vertIndex] = cellColor;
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

            foreach (var cellIndex in _cellCollection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;

                // Record starting vertex index for this cell
                _cellToVertexStart[cellIndex] = vertices.Count;
                
                var cellVertexIndices = new List<int>(cell.Boundary.Count);
                foreach (var boundaryPoint in cell.Boundary) {
                    var scaled = boundaryPoint * sphereRadius;
                    var vertex = scaled.ToVector3();
                    int index = vertices.Count;
                    vertices.Add(vertex);
                    normals.Add(vertex.normalized);
                    colors.Add(Feature.VisualColor);
                    cellVertexIndices.Add(index);
                }

                for (int i = 1; i < cellVertexIndices.Count - 1; i++) {
                    triangles.Add(cellVertexIndices[0]);
                    triangles.Add(cellVertexIndices[i + 1]);
                    triangles.Add(cellVertexIndices[i]);
                }
            }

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

            _meshFilter.mesh = mesh;
        }

        /// <summary>
        /// Sets up the material for this feature based on its visual color.
        /// </summary>
        void SetupMaterial() {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) {
                Debug.LogWarning("URP Lit shader not found, falling back to Standard shader");
                shader = Shader.Find("Standard");
            }
            
            var material = new Material(shader);
            material.name = $"FeatureMaterial_{Feature.ID}";
            
            // Set base color for URP
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Feature.VisualColor);
            else material.color = Feature.VisualColor;
            
            _meshRenderer.sharedMaterial = material;
        }
        #endregion
    }
}

