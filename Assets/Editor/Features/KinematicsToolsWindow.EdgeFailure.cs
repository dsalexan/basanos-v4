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
using UnityEngine.UIElements;
using EdgeAnalysisRecord = Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure.EdgeAnalysisRecord;
using FailureMode = Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure.FailureMode;
using FailureModeColors = Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure.FailureModeColors;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing edge-first tectonic failure analysis UI for KinematicsToolsWindow.
    /// Uses EdgeFailureAnalysis for simplified edge failure detection.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Edge Failure Fields
        
        // Analysis state
        private EdgeFailureAnalysisResult _edgeFailureResult;
        private bool _hasEdgeFailureResult = false;
        private double _edgeFailureTimeScale = 1.0;
        private double _edgeFailureObliqueThreshold = 0.3;
        
        // Visualization state
        private bool _isVisualizingEdgeFailure = false;
        private bool _showResidualVelocities = false;
        private bool _showRigidVelocities = false;
        private bool _showEdgeNormalVelocities = false;
        private bool _showEdgeTangentVelocities = false;
        private bool _fixedVelocityArrowsLength = false;
        
        // Foldout states
        private bool _edgeFailureRigidFitFoldout = true;
        private bool _edgeFailureStatsFoldout = true;
        
        #endregion
        
        #region Edge Failure UI
        
        /// <summary>
        /// Draws the edge failure analysis UI section.
        /// </summary>
        void DrawEdgeFailureUI() {
            if (_selectedFeature == null)
                return;
            
            EditorGUILayout.LabelField("Edge Failure Analysis", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "This analysis fits a rigid rotation to the feature, then detects edge failures " +
                "based on residual (deformation) velocities and material properties.", 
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
            
            bool hasForces = _selectedFeature.HasForces();
            
            if (!hasForces)
                EditorGUILayout.HelpBox("Add at least one force (Point, Trench, or Rotational) to run edge failure analysis.", MessageType.Warning);
            
            EditorGUILayout.LabelField("Settings", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            _edgeFailureTimeScale = EditorGUILayout.Slider("Time Scale", (float)_edgeFailureTimeScale, 0.1f, 100f);
            EditorGUILayout.HelpBox("Multiplies the analysis time (base is 10 million years). Higher values make deformations more apparent.", MessageType.None);
            
            _edgeFailureObliqueThreshold = EditorGUILayout.Slider("Oblique Threshold", (float)_edgeFailureObliqueThreshold, 0f, 1f);
            EditorGUILayout.HelpBox("Threshold for classifying failure as oblique (transtension/transpression).", MessageType.None);
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.Space(5);
            
            EditorGUI.BeginDisabledGroup(!hasForces);
            
            if (GUILayout.Button("Run Edge Failure Analysis", GUILayout.Height(30)))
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
        /// Draws edge failure statistics.
        /// </summary>
        void DrawEdgeFailureStatistics() {
            if (_edgeFailureResult == null || !_edgeFailureResult.Success)
                return;
            
            _edgeFailureStatsFoldout = EditorGUILayout.Foldout(_edgeFailureStatsFoldout, "Edge Failure Summary", true);
            if (_edgeFailureStatsFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                int totalEdges = _edgeFailureResult.Edges?.Count ?? 0;
                int failedCount = _edgeFailureResult.FailedEdges?.Count ?? 0;
                
                EditorGUILayout.LabelField($"Total Internal Edges: {totalEdges}");
                
                GUI.color = failedCount > 0 ? Color.red : Color.white;
                EditorGUILayout.LabelField($"Failed Edges (ratio ≥ 1): {failedCount}");
                GUI.color = Color.white;
                
                // Compute statistics from edge records
                if (_edgeFailureResult.EdgeAnalysisRecords != null && _edgeFailureResult.EdgeAnalysisRecords.Count > 0) {
                    double maxRatio = 0;
                    double sumRatio = 0;
                    var modeCounts = new Dictionary<FailureMode, int>();
                    
                    foreach (var record in _edgeFailureResult.EdgeAnalysisRecords) {
                        if (record.MaximumRatio > maxRatio)
                            maxRatio = record.MaximumRatio;
                        sumRatio += record.MaximumRatio;
                        
                        if (!modeCounts.ContainsKey(record.DominantMode))
                            modeCounts[record.DominantMode] = 0;
                        modeCounts[record.DominantMode]++;
                    }
                    
                    double meanRatio = sumRatio / _edgeFailureResult.EdgeAnalysisRecords.Count;
                    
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
                
                if (failedCount > 0) {
                    EditorGUILayout.HelpBox(
                        $"WARNING: {failedCount} edges have failed!", 
                        MessageType.Warning);
                } else {
                    EditorGUILayout.HelpBox("Feature is stable - no edges have failed.", MessageType.Info);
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
            
            if (EditorGUI.EndChangeCheck()) {
                UpdateVelocityArrows();
            }
            
            EditorGUILayout.EndVertical();
        }
        
        #endregion
        
        #region Edge Failure Logic
        
        /// <summary>
        /// Runs the edge failure analysis on the selected feature.
        /// </summary>
        void RunEdgeFailureAnalysis() {
            if (_selectedFeature == null)
                return;
            
            var settings = new EdgeFailureAnalysisSettings {
                TimeScale = _edgeFailureTimeScale,
                ObliqueThreshold = _edgeFailureObliqueThreshold
            };
            
            // Clear old visualizations before running new analysis
            ClearVelocityArrows();
            
            var analysis = new EdgeFailureAnalysis();
            _edgeFailureResult = analysis.AnalyzeInternal(_selectedFeature, settings);
            _hasEdgeFailureResult = true;
            
            if (_edgeFailureResult.Success) {
                int failedCount = _edgeFailureResult.FailedEdges?.Count ?? 0;
                int totalEdges = _edgeFailureResult.Edges?.Count ?? 0;
                double rigidFitScore = _edgeFailureResult.RigidFit.RigidFitScore;
                    
                Debug.Log($"Edge failure analysis completed:\n" +
                         $"  Rigid fit score: {rigidFitScore:P1}\n" +
                         $"  Internal Edges: {totalEdges}, Failed: {failedCount}");
                
                ShowEdgeFailureVisualization();
                _showResidualVelocities = true;
                _showRigidVelocities = true;
                _showEdgeNormalVelocities = false;
                _showEdgeTangentVelocities = false;
                UpdateVelocityArrows();
            } else {
                Debug.LogError($"Edge failure analysis failed: {_edgeFailureResult.ErrorMessage}");
            }
            
            Repaint();
        }
        
        #endregion
        
        #region Edge Failure Visualization
        
        /// <summary>
        /// Shows the edge failure visualization.
        /// </summary>
        void ShowEdgeFailureVisualization() {
            if (!_hasEdgeFailureResult || _edgeFailureResult == null || !_edgeFailureResult.Success)
                return;
            
            var featureObject = GetSelectedFeatureObject();
            if (featureObject == null) return;
            
            _isVisualizingEdgeFailure = true;
            
            // Build the custom color map: (cellIndex, neighbourIndex, bandIndex) -> Color
            // EdgeFailure shows the dominant mode color in all 3 bands.
            var customColors = new Dictionary<(int, int, int), Color>();
            var meshCells = featureObject.GetCellCollection(PlanetSettings.GetInstance().GetResolution()).Set;
            
            double vizMaxRatio = 2.0;

            foreach (var record in _edgeFailureResult.EdgeAnalysisRecords) {
                // Get color from dominant mode
                Color baseColor = FailureModeColors.GetColor(record.DominantMode);
                
                // Intensity based on maxRatio
                float intensity = (float)Mathf.Clamp01((float)(record.MaximumRatio / vizMaxRatio));
                
                // Blend from dark grey to full color based on intensity
                Color edgeColor = Color.Lerp(Color.grey * 0.5f, baseColor, 0.2f + 0.8f * intensity);
                edgeColor = baseColor;
                
                // Fail-now highlighting
                if (record.WouldFailNow)
                    edgeColor = Color.Lerp(edgeColor, Color.white, 0.3f);
                
                // Apply to all 3 bands for both half-edges
                if (meshCells.Contains(record.Edge.ACell)) {
                    for (int b = 0; b < 3; b++)
                        customColors[(record.Edge.ACell, record.Edge.ANeighbourIndex, b)] = edgeColor;
                }
                if (meshCells.Contains(record.Edge.BCell)) {
                    for (int b = 0; b < 3; b++)
                        customColors[(record.Edge.BCell, record.Edge.BNeighbourIndex, b)] = edgeColor;
                }
            }
            
            featureObject.ApplyCustomEdgeColors(customColors);
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Hides the edge failure visualization.
        /// </summary>
        void HideEdgeFailureVisualization() {
            var featureObject = GetSelectedFeatureObject();
            if (featureObject != null) {
                featureObject.ClearVisualization();
            }
            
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
                _edgeFailureTimeScale,
                _selectedFeature,
                planetSettings.GetResolution(),
                planetSettings.GetRadius(),
                projection
            );
            
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Complatelly hides/clears velocity arrows.
        /// </summary>
        void ClearVelocityArrows() {
            var kinematicsViz = KinematicsVisualization.Instance;
            if (kinematicsViz == null) return;
            
            var builder = kinematicsViz.GetEdgeFailureBuilder();
            builder.Clear();
            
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
