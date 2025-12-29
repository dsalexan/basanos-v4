using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure;
using Basanos.Runtime.Features.Kinematics.Renderer;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;
using FailureMode = Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure.FailureMode;
using FailureModeColors = Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure.FailureModeColors;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing half-edge tectonic failure analysis UI for KinematicsToolsWindow.
    /// Uses EdgeFailureAnalysis for directed half-edge failure detection.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Edge Failure Fields
        
        // Analysis state
        private EdgeFailureAnalysisResult _edgeFailureResult;
        private bool _hasEdgeFailureResult = false;
        private double _edgeFailureTimeScale = 1.0;
        private double _edgeFailureObliqueThreshold = 0.3;
        private double _edgeFailureClusteringThreshold = 0.3;
        private double _edgeFailureMagnitudeRatioThreshold = 0.5;
        
        // Visualization state (persisted via EditorPrefs)
        private bool _isVisualizingEdgeFailure = false;
        
        private bool _showResidualVelocities {
            get => EditorPrefs.GetBool("KinematicsTools.EdgeFailure.ShowResidualVelocities", true);
            set => EditorPrefs.SetBool("KinematicsTools.EdgeFailure.ShowResidualVelocities", value);
        }
        
        private bool _showRigidVelocities {
            get => EditorPrefs.GetBool("KinematicsTools.EdgeFailure.ShowRigidVelocities", true);
            set => EditorPrefs.SetBool("KinematicsTools.EdgeFailure.ShowRigidVelocities", value);
        }
        
        private bool _showEdgeNormalVelocities {
            get => EditorPrefs.GetBool("KinematicsTools.EdgeFailure.ShowEdgeNormalVelocities", false);
            set => EditorPrefs.SetBool("KinematicsTools.EdgeFailure.ShowEdgeNormalVelocities", value);
        }
        
        private bool _showEdgeTangentVelocities {
            get => EditorPrefs.GetBool("KinematicsTools.EdgeFailure.ShowEdgeTangentVelocities", false);
            set => EditorPrefs.SetBool("KinematicsTools.EdgeFailure.ShowEdgeTangentVelocities", value);
        }
        
        private bool _fixedVelocityArrowsLength {
            get => EditorPrefs.GetBool("KinematicsTools.EdgeFailure.FixedVelocityArrowsLength", false);
            set => EditorPrefs.SetBool("KinematicsTools.EdgeFailure.FixedVelocityArrowsLength", value);
        }
        
        private bool _fixedRigidVelocityLength {
            get => EditorPrefs.GetBool("KinematicsTools.EdgeFailure.FixedRigidVelocityLength", false);
            set => EditorPrefs.SetBool("KinematicsTools.EdgeFailure.FixedRigidVelocityLength", value);
        }
        
        private bool _showClusterVisualization {
            get => EditorPrefs.GetBool("KinematicsTools.EdgeFailure.ShowClusterVisualization", false);
            set => EditorPrefs.SetBool("KinematicsTools.EdgeFailure.ShowClusterVisualization", value);
        }
        
        private float _vizFailureThreshold {
            get => EditorPrefs.GetFloat("KinematicsTools.EdgeFailure.VizFailureThreshold", 0f);
            set => EditorPrefs.SetFloat("KinematicsTools.EdgeFailure.VizFailureThreshold", value);
        }
        
        // Foldout states
        private bool _edgeFailureRigidFitFoldout = true;
        private bool _edgeFailureStatsFoldout = true;
        private bool _edgeFailureClusteringFoldout = true;
        
        // Cluster color palette - distinct saturated colors for visualization
        private static readonly Color[] ClusterColors = {
            new Color(1.00f, 0.20f, 0.20f), // Red
            new Color(0.20f, 0.60f, 1.00f), // Blue
            new Color(0.20f, 0.90f, 0.20f), // Green
            new Color(1.00f, 0.70f, 0.00f), // Orange
            new Color(0.80f, 0.20f, 1.00f), // Purple
            new Color(1.00f, 0.95f, 0.10f), // Yellow
            new Color(0.00f, 0.95f, 0.95f), // Cyan
            new Color(1.00f, 0.40f, 0.70f), // Pink
            new Color(0.70f, 0.45f, 0.20f), // Brown
            new Color(0.40f, 0.85f, 0.45f), // Lime
            new Color(0.60f, 0.50f, 1.00f), // Periwinkle
            new Color(1.00f, 0.50f, 0.35f), // Coral
        };
        
        #endregion
        
        #region Edge Failure UI
        
        /// <summary>
        /// Draws the edge failure analysis UI section.
        /// </summary>
        void DrawEdgeFailureUI() {
            if (_selectedFeature == null)
                return;
            
            EditorGUILayout.LabelField("Half-Edge Failure Analysis", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "This analysis fits a rigid rotation to the feature, then detects half-edge failures " +
                "based on residual (deformation) velocities and from-cell material properties.", 
                MessageType.Info);
            EditorGUILayout.Space(5);
            
            // Analysis controls
            DrawEdgeFailureAnalysisControls();
            EditorGUILayout.Space(10);
            
            // Results display
            if (_hasEdgeFailureResult && _edgeFailureResult != null && _edgeFailureResult.Success) {
                DrawEdgeFailureRigidFitResults();
                EditorGUILayout.Space(10);
                DrawEdgeFailureStatistics();
                EditorGUILayout.Space(10);
                DrawEdgeFailureClusteringResults();
                EditorGUILayout.Space(10);
                DrawEdgeFailureVisualizationControls();
            }
        }
        
        /// <summary>
        /// Draws analysis controls.
        /// </summary>
        void DrawEdgeFailureAnalysisControls() {
            if (_selectedFeature == null)
                return;
            
            EditorGUILayout.LabelField("Analysis", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            bool hasForces = _selectedFeature.HasDriverChildren;
            
            if (!hasForces)
                EditorGUILayout.HelpBox("Add at least one force (Point, Trench, or Rotational) to run edge failure analysis.", MessageType.Warning);
            
            EditorGUILayout.LabelField("Settings", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            _edgeFailureTimeScale = EditorGUILayout.Slider("Time Scale", (float)_edgeFailureTimeScale, 0.1f, 100f);
            EditorGUILayout.HelpBox("Multiplies the analysis time (base is 10 million years). Higher values make deformations more apparent.", MessageType.None);
            
            _edgeFailureObliqueThreshold = EditorGUILayout.Slider("Oblique Threshold", (float)_edgeFailureObliqueThreshold, 0f, 1f);
            EditorGUILayout.HelpBox("Threshold for classifying failure as oblique (transtension/transpression).", MessageType.None);
            
            EditorGUILayout.Space(3);
            _edgeFailureClusteringThreshold = EditorGUILayout.Slider("Clustering Threshold", (float)_edgeFailureClusteringThreshold, 0f, 1f);
            EditorGUILayout.HelpBox("Adjacent cells with residual velocity difference below (threshold × mean) are merged into the same cluster.", MessageType.None);
            
            _edgeFailureMagnitudeRatioThreshold = EditorGUILayout.Slider("Magnitude Ratio Threshold", (float)_edgeFailureMagnitudeRatioThreshold, 0f, 2f);
            EditorGUILayout.HelpBox("Max allowed difference in residual/rigid velocity ratio between neighbors. Lower = more sensitive to cells 'breaking away'.", MessageType.None);
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.Space(5);
            
            EditorGUI.BeginDisabledGroup(!hasForces);
            
            if (GUILayout.Button("Run Half-Edge Failure Analysis", GUILayout.Height(30)))
                RunEdgeFailureAnalysis();
            
            EditorGUI.EndDisabledGroup();
            
            if (_hasEdgeFailureResult && _edgeFailureResult != null) {
                EditorGUILayout.Space(5);
                
                if (_edgeFailureResult.Success)
                    EditorGUILayout.LabelField("✓ Analysis completed successfully", EditorStyles.boldLabel);
                else {
                    EditorGUILayout.LabelField("✗ Analysis failed", EditorStyles.boldLabel);
                    EditorGUILayout.HelpBox(_edgeFailureResult.ErrorMessage, MessageType.Error);
                }
            }
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws rigid motion fit results.
        /// </summary>
        void DrawEdgeFailureRigidFitResults() {
            if (_edgeFailureResult == null || !_edgeFailureResult.Success)
                return;
            
            _edgeFailureRigidFitFoldout = EditorGUILayout.Foldout(_edgeFailureRigidFitFoldout, "Rigid Motion Fit", true);
            if (_edgeFailureRigidFitFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                var fit = _edgeFailureResult.RigidFit;
                var omega = fit.OmegaFit;
                double omegaMag = omega.magnitude;
                
                EditorGUILayout.LabelField("Fitted Angular Velocity (ω)", EditorStyles.boldLabel);
                
                if (omegaMag > Double3.kEpsilon) {
                    Double3 axis = omega.normalized;
                    var (lat, lon) = Sphere.ToGeographic(axis);
                    string latDir = lat >= 0 ? "N" : "S";
                    string lonDir = lon >= 0 ? "E" : "W";
                    
                    EditorGUILayout.LabelField($"  Euler Pole: {System.Math.Abs(lat):F1}°{latDir}, {System.Math.Abs(lon):F1}°{lonDir}");
                    EditorGUILayout.LabelField($"  Angular Rate: {omegaMag * Double3.Rad2Deg:F4} °/My");
                } else {
                    EditorGUILayout.LabelField("  (No significant rotation detected)");
                }
                
                EditorGUILayout.Space(5);
                
                EditorGUILayout.LabelField("Fit Quality", EditorStyles.boldLabel);
                
                float score = (float)fit.RigidFitScore;
                EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(GUILayout.Height(20)), score, $"Rigid Fit Score: {score:P1}");
                
                string qualityLabel;
                MessageType qualityType;
                if (score >= 0.9) {
                    qualityLabel = "Excellent - Feature moves almost entirely as a rigid body";
                    qualityType = MessageType.Info;
                } else if (score >= 0.7) {
                    qualityLabel = "Good - Feature is mostly rigid with some internal deformation";
                    qualityType = MessageType.Info;
                } else if (score >= 0.5) {
                    qualityLabel = "Moderate - Significant internal deformation present";
                    qualityType = MessageType.Warning;
                } else {
                    qualityLabel = "Low - Feature has substantial internal deformation";
                    qualityType = MessageType.Warning;
                }
                EditorGUILayout.HelpBox(qualityLabel, qualityType);
                
                EditorGUILayout.Space(3);
                EditorGUILayout.LabelField($"Mean Speed: {fit.MeanSpeed:F6}");
                EditorGUILayout.LabelField($"Residual RMS: {fit.ResidualRMS:F6}");
                EditorGUILayout.LabelField($"Cells: {fit.CellCount}");
                
                EditorGUILayout.EndVertical();
            }
        }
        
        /// <summary>
        /// Draws half-edge failure statistics.
        /// </summary>
        void DrawEdgeFailureStatistics() {
            if (_edgeFailureResult == null || !_edgeFailureResult.Success)
                return;
            
            _edgeFailureStatsFoldout = EditorGUILayout.Foldout(_edgeFailureStatsFoldout, "Half-Edge Failure Summary", true);
            if (_edgeFailureStatsFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                int totalHalfEdges = _edgeFailureResult.HalfEdgeRecords?.Count ?? 0;
                int failedCount = _edgeFailureResult.FailedHalfEdges?.Count ?? 0;
                
                EditorGUILayout.LabelField($"Total Internal Half-Edges: {totalHalfEdges}");
                
                GUI.color = failedCount > 0 ? Color.red : Color.white;
                EditorGUILayout.LabelField($"Failed Half-Edges (ratio ≥ 1): {failedCount}");
                GUI.color = Color.white;
                
                // Compute statistics from half-edge records
                if (_edgeFailureResult.HalfEdgeRecords != null && _edgeFailureResult.HalfEdgeRecords.Count > 0) {
                    double maxRatio = 0;
                    double sumRatio = 0;
                    var modeCounts = new Dictionary<FailureMode, int>();
                    
                    foreach (var record in _edgeFailureResult.HalfEdgeRecords) {
                        if (record.MaximumRatio > maxRatio)
                            maxRatio = record.MaximumRatio;
                        sumRatio += record.MaximumRatio;
                        
                        if (!modeCounts.ContainsKey(record.DominantMode))
                            modeCounts[record.DominantMode] = 0;
                        modeCounts[record.DominantMode]++;
                    }
                    
                    double meanRatio = sumRatio / _edgeFailureResult.HalfEdgeRecords.Count;
                    
                    EditorGUILayout.Space(3);
                    EditorGUILayout.LabelField($"Max Failure Ratio: {maxRatio:F3}");
                    EditorGUILayout.LabelField($"Mean Failure Ratio: {meanRatio:F3}");
                    
                    EditorGUILayout.Space(5);
                    EditorGUILayout.LabelField("By Failure Mode:", EditorStyles.miniLabel);
                    foreach (var kvp in modeCounts) {
                        if (kvp.Value > 0) {
                            string modeStr = GetEdgeFailureModeDisplayString(kvp.Key);
                            Color modeColor = GetEdgeFailureModeColor(kvp.Key);
                            GUI.color = modeColor;
                            EditorGUILayout.LabelField($"  {modeStr}: {kvp.Value}");
                            GUI.color = Color.white;
                        }
                    }
                }
                
                EditorGUILayout.Space(3);
                
                if (failedCount > 0)
                    EditorGUILayout.HelpBox($"WARNING: {failedCount} half-edges have failed!", MessageType.Warning);
                else
                    EditorGUILayout.HelpBox("Feature is stable - no half-edges have failed.", MessageType.Info);
                
                EditorGUILayout.EndVertical();
            }
        }
        
        /// <summary>
        /// Draws clustering results and statistics.
        /// </summary>
        void DrawEdgeFailureClusteringResults() {
            if (_edgeFailureResult?.Clustering == null || !_edgeFailureResult.Clustering.Success)
                return;
            
            var clustering = _edgeFailureResult.Clustering;
            
            _edgeFailureClusteringFoldout = EditorGUILayout.Foldout(_edgeFailureClusteringFoldout, "Cell Clustering", true);
            if (_edgeFailureClusteringFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                EditorGUILayout.LabelField($"Total Clusters: {clustering.ClusterCount}");
                EditorGUILayout.Space(5);
                
                // Show cluster details (sorted by size, largest first)
                int maxClustersToShow = Mathf.Min(clustering.ClusterCount, 8);
                for (int i = 0; i < maxClustersToShow; i++) {
                    var cluster = clustering.Clusters[i];
                    Color clusterColor = ClusterColors[i % ClusterColors.Length];
                    
                    EditorGUILayout.BeginHorizontal();
                    
                    // Color swatch
                    var swatchRect = GUILayoutUtility.GetRect(16, 16, GUILayout.Width(16));
                    EditorGUI.DrawRect(swatchRect, clusterColor);
                    
                    // Cluster info
                    double meanMag = cluster.MeanResidualVelocity.magnitude;
                    string label = i == 0 
                        ? $"Cluster {i} (largest): {cluster.CellCount} cells, mean residual: {meanMag:E2}"
                        : $"Cluster {i}: {cluster.CellCount} cells, mean residual: {meanMag:E2}";
                    EditorGUILayout.LabelField(label);
                    
                    EditorGUILayout.EndHorizontal();
                }
                
                if (clustering.ClusterCount > maxClustersToShow) {
                    EditorGUILayout.LabelField($"  ... and {clustering.ClusterCount - maxClustersToShow} more clusters", EditorStyles.miniLabel);
                }
                
                EditorGUILayout.Space(3);
                
                // Cluster visualization toggle
                EditorGUI.BeginChangeCheck();
                _showClusterVisualization = EditorGUILayout.Toggle("Show Cluster Visualization", _showClusterVisualization);
                if (EditorGUI.EndChangeCheck()) {
                    if (_showClusterVisualization)
                        ApplyClusterVisualization();
                    else
                        ClearClusterVisualization();
                }
                
                EditorGUILayout.EndVertical();
            }
        }
        
        
        /// <summary>
        /// Draws visualization controls.
        /// </summary>
        void DrawEdgeFailureVisualizationControls() {
            EditorGUILayout.LabelField("Visualization", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            EditorGUILayout.BeginHorizontal();
            
            if (_isVisualizingEdgeFailure) {
                if (GUILayout.Button("Hide Visualization", GUILayout.Height(25)))
                    HideEdgeFailureVisualization();
            } else {
                if (GUILayout.Button("Show Visualization", GUILayout.Height(25)))
                    ShowEdgeFailureVisualization();
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(5);
            
            // Velocity arrows checkboxes
            EditorGUI.BeginChangeCheck();
            _showResidualVelocities = EditorGUILayout.Toggle("Show Residual Velocities (Red)", _showResidualVelocities);
            _showRigidVelocities = EditorGUILayout.Toggle("Show Rigid Velocities (Black)", _showRigidVelocities);
            EditorGUILayout.Space(3);
            _showEdgeNormalVelocities = EditorGUILayout.Toggle("Show Edge Normal Velocities (Blue)", _showEdgeNormalVelocities);
            _showEdgeTangentVelocities = EditorGUILayout.Toggle("Show Edge Tangent Velocities (Blue)", _showEdgeTangentVelocities);
            EditorGUILayout.Space(3);
            _fixedVelocityArrowsLength = EditorGUILayout.Toggle("Fix Length to Cell Diameter", _fixedVelocityArrowsLength);
            _fixedRigidVelocityLength = EditorGUILayout.Toggle("Fix Rigid to Cell, Scale Others", _fixedRigidVelocityLength);
            
            if (EditorGUI.EndChangeCheck())
                UpdateVelocityArrows();
            
            EditorGUILayout.Space(5);
            
            // Visualization threshold slider
            EditorGUI.BeginChangeCheck();
            _vizFailureThreshold = EditorGUILayout.Slider("Failure Threshold", _vizFailureThreshold, 0f, 2f);
            EditorGUILayout.HelpBox("Edges with ratio below this threshold use default colors.", MessageType.None);
            if (EditorGUI.EndChangeCheck() && _isVisualizingEdgeFailure)
                ShowEdgeFailureVisualization();
            
            EditorGUILayout.EndVertical();
        }
        
        #endregion
        
        #region Edge Failure Logic
        
        /// <summary>
        /// Runs the half-edge failure analysis on the selected feature.
        /// </summary>
        void RunEdgeFailureAnalysis() {
            if (_selectedFeature == null)
                return;
            
            var settings = new EdgeFailureAnalysisSettings {
                TimeScale = _edgeFailureTimeScale,
                ObliqueThreshold = _edgeFailureObliqueThreshold,
                ClusteringThreshold = _edgeFailureClusteringThreshold,
                MagnitudeRatioThreshold = _edgeFailureMagnitudeRatioThreshold
            };
            
            // Clear old visualizations before running new analysis
            ClearVelocityArrows();
            
            var analysis = new EdgeFailureAnalysis();
            _edgeFailureResult = analysis.AnalyzeInternal(_selectedFeature, settings);
            _hasEdgeFailureResult = true;
            
            if (_edgeFailureResult.Success) {
                int failedCount = _edgeFailureResult.FailedHalfEdges?.Count ?? 0;
                int totalHalfEdges = _edgeFailureResult.HalfEdgeRecords?.Count ?? 0;
                double rigidFitScore = _edgeFailureResult.RigidFit.RigidFitScore;
                    
                Debug.Log($"Half-edge failure analysis completed:\n" +
                         $"  Rigid fit score: {rigidFitScore:P1}\n" +
                         $"  Internal Half-Edges: {totalHalfEdges}, Failed: {failedCount}");
                
                ShowEdgeFailureVisualization();
                UpdateVelocityArrows();
                
                // Update cluster visualization if enabled
                if (_showClusterVisualization && _edgeFailureResult.Clustering != null)
                    ApplyClusterVisualization();
            } else {
                Debug.LogError($"Half-edge failure analysis failed: {_edgeFailureResult.ErrorMessage}");
            }
            
            Repaint();
        }
        
        #endregion
        
        #region Edge Failure Visualization
        
        /// <summary>
        /// Shows the half-edge failure visualization.
        /// </summary>
        void ShowEdgeFailureVisualization() {
            if (!_hasEdgeFailureResult || _edgeFailureResult == null || !_edgeFailureResult.Success)
                return;
            
            var featureObject = GetSelectedFeatureObject();
            if (featureObject == null) return;
            
            _isVisualizingEdgeFailure = true;
            
            // Build the custom color map: (cellIndex, neighbourIndex, bandIndex) -> Color
            // Each half-edge is colored independently based on its analysis.
            var edgeColors = new Dictionary<(int, int, int), EdgeColorSpec>();
            int resolution = PlanetSettings.GetInstance().GetResolution();
            var meshCells = featureObject.GetCellCollection(resolution).Set;
            
            double vizMaxRatio = 2.0;

            foreach (var record in _edgeFailureResult.HalfEdgeRecords) {
                // Skip edges below visualization threshold
                if (record.MaximumRatio < _vizFailureThreshold)
                    continue;
                
                // Get color from dominant mode
                Color baseColor = FailureModeColors.GetColor(record.DominantMode);
                
                // Intensity based on maxRatio
                float intensity = (float)Mathf.Clamp01((float)(record.MaximumRatio / vizMaxRatio));
                // intensity = 1.0f;
                
                // Reduce saturation for low intensity: blend towards grayscale version of the color
                float luminance = 0.299f * baseColor.r + 0.587f * baseColor.g + 0.114f * baseColor.b;
                Color desaturated = new Color(luminance, luminance, luminance, 1f);
                Color edgeColor = Color.Lerp(desaturated, baseColor, 0.2f + 0.8f * intensity);
                
                // // Fail-now highlighting
                // if (record.WouldFailNow) edgeColor = Color.Lerp(edgeColor, Color.white, 0.3f);
                
                // Apply custom color only to the first/outermost band (band 0)
                // Bands 1-2 will fall back to cell-derived color in GetEdgeColor
                if (meshCells.Contains(record.From.Cell)) {
                    edgeColors[(record.From.Cell, record.From.NeighbourIndex, 0)] = EdgeColorSpec.FromColor(edgeColor);
                    edgeColors[(record.From.Cell, record.From.NeighbourIndex, 1)] = EdgeColorSpec.FromColor(edgeColor);
                    edgeColors[(record.From.Cell, record.From.NeighbourIndex, 2)] = EdgeColorSpec.FromColor(edgeColor);
                    if (resolution > 4) {
                        edgeColors[(record.From.Cell, record.From.NeighbourIndex, 3)] = EdgeColorSpec.FromColor(edgeColor);
                    }
                }
            }
            
            featureObject.ApplyCustomEdgeColors(edgeColors);
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Hides the edge failure visualization.
        /// </summary>
        void HideEdgeFailureVisualization() {
            var featureObject = GetSelectedFeatureObject();
            if (featureObject != null)
                featureObject.ClearVisualization();
            
            _isVisualizingEdgeFailure = false;
            ClearVelocityArrows(); // Also hide arrows
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Updates velocity arrows (residual and rigid) from the rigid fit analysis.
        /// </summary>
        void UpdateVelocityArrows() {
            if (!_hasEdgeFailureResult || _edgeFailureResult == null || !_edgeFailureResult.Success)
                return;
            
            var featureObject = GetSelectedFeatureObject();
            if (featureObject == null) return;
            
            // Get or create edge failure builder from kinematics visualization
            var kinematicsViz = KinematicsVisualization.Instance;
            if (kinematicsViz == null) return;
            
            var builder = kinematicsViz.GetEdgeFailureBuilder();
            var planetSettings = PlanetSettings.GetInstance();
            var gridMode = planetSettings.GetGridMode();
            var projection = gridMode == PlanetMeshSettings.GridMode.Mollweide 
                ? SphereProjectionType.Mollweide 
                : SphereProjectionType.Orthographic3D;
            
            builder.Render(
                _edgeFailureResult,
                _showResidualVelocities,
                _showRigidVelocities,
                _showEdgeNormalVelocities,
                _showEdgeTangentVelocities,
                _fixedVelocityArrowsLength,
                _fixedRigidVelocityLength,
                _edgeFailureTimeScale,
                _selectedFeature,
                planetSettings.GetResolution(),
                planetSettings.GetRadius(),
                projection
            );
            
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Completely hides/clears velocity arrows.
        /// </summary>
        void ClearVelocityArrows() {
            var kinematicsViz = KinematicsVisualization.Instance;
            if (kinematicsViz == null) return;
            
            var builder = kinematicsViz.GetEdgeFailureBuilder();
            builder.Clear();
            
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Applies cluster visualization by coloring cells based on their cluster assignment.
        /// </summary>
        void ApplyClusterVisualization() {
            if (!_hasEdgeFailureResult || _edgeFailureResult?.Clustering == null)
                return;
            
            var featureObject = GetSelectedFeatureObject();
            if (featureObject == null) return;
            
            var clustering = _edgeFailureResult.Clustering;
            var cellColors = new Dictionary<int, Color>();
            
            // Assign colors to cells based on their cluster
            foreach (var kvp in clustering.CellToClusterIndex) {
                int cellIndex = kvp.Key;
                int clusterIndex = kvp.Value;
                Color clusterColor = ClusterColors[clusterIndex % ClusterColors.Length];
                cellColors[cellIndex] = clusterColor;
            }
            
            // Use the new method that sets color mode to Clustering
            featureObject.ApplyClusterVisualization(cellColors);
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Clears cluster visualization and restores default cell colors.
        /// </summary>
        void ClearClusterVisualization() {
            var featureObject = GetSelectedFeatureObject();
            if (featureObject == null) return;
            
            featureObject.ClearClusterVisualization();
            SceneView.RepaintAll();
        }
        
        
        /// <summary>
        /// Gets color for a failure mode.
        /// </summary>
        Color GetEdgeFailureModeColor(FailureMode mode) {
            return FailureModeColors.GetColor(mode);
        }
        
        /// <summary>
        /// Gets display string for a failure mode.
        /// </summary>
        string GetEdgeFailureModeDisplayString(FailureMode mode) {
            return mode switch {
                FailureMode.None => "None",
                FailureMode.Rift => "Rift (tensile)",
                FailureMode.Thrust => "Thrust (compressive)",
                FailureMode.Transform => "Transform (shear)",
                FailureMode.Transtension => "Transtension (rift+shear)",
                FailureMode.Transpression => "Transpression (thrust+shear)",
                _ => mode.ToString()
            };
        }
        
        #endregion
    }
}
