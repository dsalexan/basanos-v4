using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Kinematics.Analysis.TectonicFailure;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing residual-based tectonic failure analysis UI for KinematicsToolsWindow.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Tectonic Failure Fields
        
        // Analysis state
        private TectonicFailureResult _failureResult;
        private bool _hasFailureResult = false;
        
        // Split state
        private FeatureSplitter.SplitResult _splitResult;
        private bool _hasSplitResult = false;
        
        // Analysis settings
        private float _velocityScale = 1.0f;
        private float _hotspotThreshold = 0.7f;
        private float _hotspotPercentile = 0.1f;
        
        // Visualization settings
        private enum FailureVisualizationMode { 
            None, 
            FailureRatio, 
            FailureMode, 
            Divergence, 
            Compression, 
            Shear,
            ResidualMagnitude,
            RigidFitQuality
        }
        private FailureVisualizationMode _failureVisMode = FailureVisualizationMode.None;
        private bool _showFailedEdgesOnly = false;
        private bool _showHotspots = true;
        private bool _showEdgeLines = false;
        
        // Visualization state
        private bool _isVisualizingFailure = false;
        
        // Foldout states
        private bool _rigidFitFoldout = true;
        private bool _residualStatsFoldout = true;
        private bool _edgeStatsFoldout = true;
        
        #endregion
        
        #region Tectonic Failure UI
        
        /// <summary>
        /// Draws the tectonic failure analysis UI section.
        /// </summary>
        void DrawTectonicFailureUI() {
            if (_selectedFeature == null) return;
            
            EditorGUILayout.LabelField("Residual-Based Failure Analysis", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "This analysis fits a rigid rotation to the feature, then uses residual (deformation) velocities for failure detection. " +
                "This eliminates false positives from rigid plate rotation.", 
                MessageType.Info);
            EditorGUILayout.Space(5);
            
            // Analysis settings
            DrawFailureAnalysisSettings();
            EditorGUILayout.Space(10);
            
            // Analysis controls
            DrawFailureAnalysisControls();
            EditorGUILayout.Space(10);
            
            // Results display
            if (_hasFailureResult && _failureResult != null && _failureResult.Success) {
                DrawRigidFitResults();
                EditorGUILayout.Space(10);
                DrawResidualStatistics();
                EditorGUILayout.Space(10);
                DrawEdgeFailureResults();
                EditorGUILayout.Space(10);
                DrawFailureVisualizationControls();
                EditorGUILayout.Space(10);
                DrawSplitControls();
            }
        }
        
        /// <summary>
        /// Draws analysis settings.
        /// </summary>
        void DrawFailureAnalysisSettings() {
            if (_selectedFeature == null) return;
            
            EditorGUILayout.LabelField("Analysis Settings", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // Feature info
            EditorGUILayout.LabelField($"Feature Type: {_selectedFeature.Type}");
            
            // Velocity scale
            _velocityScale = EditorGUILayout.Slider("Velocity Scale", _velocityScale, 0.1f, 100f);
            EditorGUILayout.HelpBox("Scales all computed velocities. Higher values increase failure likelihood.", MessageType.None);
            
            EditorGUILayout.Space(3);
            
            // Hotspot settings
            EditorGUILayout.LabelField("Hotspot Detection", EditorStyles.miniLabel);
            _hotspotThreshold = EditorGUILayout.Slider("Hotspot Threshold", _hotspotThreshold, 0.3f, 0.99f);
            _hotspotPercentile = EditorGUILayout.Slider("Hotspot Percentile", _hotspotPercentile, 0.05f, 0.5f);
            EditorGUILayout.HelpBox($"Edges in top {_hotspotPercentile * 100:F0}% with ratio >= {_hotspotThreshold:F2} are marked as future hotspots.", MessageType.None);
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws analysis controls.
        /// </summary>
        void DrawFailureAnalysisControls() {
            if (_selectedFeature == null) return;
            
            EditorGUILayout.LabelField("Analysis", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // Check prerequisites
            bool hasForces = _selectedFeature.HasPointForces || _selectedFeature.HasTrenchForces || _selectedFeature.HasRotationalForces;
            
            if (!hasForces) {
                EditorGUILayout.HelpBox("Add at least one force (Point, Trench, or Rotational) to run failure analysis.", MessageType.Warning);
            }
            
            EditorGUI.BeginDisabledGroup(!hasForces);
            
            if (GUILayout.Button("Run Failure Analysis", GUILayout.Height(30))) {
                RunFailureAnalysis();
            }
            
            EditorGUI.EndDisabledGroup();
            
            if (_hasFailureResult && _failureResult != null) {
                EditorGUILayout.Space(5);
                
                if (_failureResult.Success) {
                    EditorGUILayout.LabelField("✓ Analysis completed successfully", EditorStyles.boldLabel);
                } else {
                    EditorGUILayout.LabelField("✗ Analysis failed", EditorStyles.boldLabel);
                    EditorGUILayout.HelpBox(_failureResult.ErrorMessage, MessageType.Error);
                }
            }
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws rigid motion fit results.
        /// </summary>
        void DrawRigidFitResults() {
            if (_failureResult == null || !_failureResult.Success) return;
            
            _rigidFitFoldout = EditorGUILayout.Foldout(_rigidFitFoldout, "Rigid Motion Fit", true);
            if (_rigidFitFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                // Angular velocity (Euler pole)
                var omega = _failureResult.OmegaFit;
                double omegaMag = omega.magnitude;
                
                EditorGUILayout.LabelField("Fitted Angular Velocity (ω)", EditorStyles.boldLabel);
                
                if (omegaMag > Double3.kEpsilon) {
                    // Display as Euler pole
                    Double3 axis = omega.normalized;
                    var (lat, lon) = Sphere.ToGeographic(axis);
                    string latDir = lat >= 0 ? "N" : "S";
                    string lonDir = lon >= 0 ? "E" : "W";
                    
                    EditorGUILayout.LabelField($"  Euler Pole: {System.Math.Abs(lat):F1}°{latDir}, {System.Math.Abs(lon):F1}°{lonDir}");
                    EditorGUILayout.LabelField($"  Angular Rate: {omegaMag * Double3.Rad2Deg:F4} °/My");
                    EditorGUILayout.LabelField($"  Cartesian: ({omega.x:F6}, {omega.y:F6}, {omega.z:F6})");
                } else {
                    EditorGUILayout.LabelField("  (No significant rotation detected)");
                }
                
                EditorGUILayout.Space(5);
                
                // Fit quality
                EditorGUILayout.LabelField("Fit Quality", EditorStyles.boldLabel);
                
                // Score bar
                float score = (float)_failureResult.RigidFitScore;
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
                EditorGUILayout.LabelField($"Mean Speed: {_failureResult.MeanSpeed:F6}");
                EditorGUILayout.LabelField($"Residual RMS: {_failureResult.RigidFitRMS:F6}");
                EditorGUILayout.LabelField($"Cells: {_failureResult.CellCount}");
                
                EditorGUILayout.EndVertical();
            }
        }
        
        /// <summary>
        /// Draws residual velocity statistics.
        /// </summary>
        void DrawResidualStatistics() {
            if (_failureResult == null || !_failureResult.Success) return;
            
            _residualStatsFoldout = EditorGUILayout.Foldout(_residualStatsFoldout, "Residual Velocities", true);
            if (_residualStatsFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                EditorGUILayout.LabelField($"Mean Residual: {_failureResult.MeanResidual:F6}");
                EditorGUILayout.LabelField($"Max Residual: {_failureResult.MaxResidual:F6}");
                
                // Residual histogram
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Residual Magnitude Distribution", EditorStyles.miniLabel);
                DrawHistogram(_failureResult.ResidualHistogram, "0", $"{_failureResult.MaxResidual:F3}");
                
                EditorGUILayout.EndVertical();
            }
        }
        
        /// <summary>
        /// Draws edge failure result statistics.
        /// </summary>
        void DrawEdgeFailureResults() {
            if (_failureResult == null || !_failureResult.Success) return;
            
            _edgeStatsFoldout = EditorGUILayout.Foldout(_edgeStatsFoldout, "Edge Failure Results", true);
            if (_edgeStatsFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                // Summary counts
                EditorGUILayout.LabelField($"Total Edges: {_failureResult.TotalEdges}");
                
                // Color-coded counts
                GUI.color = Color.red;
                EditorGUILayout.LabelField($"Failed Edges (ratio ≥ 1): {_failureResult.FailedEdgeCount}");
                GUI.color = new Color(1f, 0.6f, 0f); // Orange
                EditorGUILayout.LabelField($"Hotspot Edges: {_failureResult.HotspotEdgeCount}");
                GUI.color = Color.white;
                EditorGUILayout.LabelField($"Splitting Edges: {_failureResult.SplittingEdgeCount}");
                
                EditorGUILayout.Space(3);
                EditorGUILayout.LabelField($"Max Failure Ratio: {_failureResult.MaxFailureRatio:F3}");
                EditorGUILayout.LabelField($"Mean Failure Ratio: {_failureResult.MeanFailureRatio:F3}");
                
                EditorGUILayout.Space(5);
                
                // Breakdown by mode
                EditorGUILayout.LabelField("By Failure Mode:", EditorStyles.miniLabel);
                foreach (var kvp in _failureResult.FailureModeCounts) {
                    if (kvp.Value > 0) {
                        string modeStr = GetModeDisplayString(kvp.Key);
                        Color modeColor = GetModeColor(kvp.Key);
                        GUI.color = modeColor;
                        EditorGUILayout.LabelField($"  {modeStr}: {kvp.Value}");
                        GUI.color = Color.white;
                    }
                }
                
                EditorGUILayout.Space(5);
                
                // Failure ratio histogram
                EditorGUILayout.LabelField("Failure Ratio Distribution", EditorStyles.miniLabel);
                DrawHistogram(_failureResult.FailureRatioHistogram, "0", "2.0");
                
                EditorGUILayout.Space(3);
                
                // Interpretation
                if (_failureResult.FailedEdgeCount > 0) {
                    EditorGUILayout.HelpBox(
                        $"WARNING: {_failureResult.FailedEdgeCount} edges have failed! " +
                        $"{_failureResult.SplittingEdgeCount} may cause feature splitting (rift/transform).", 
                        MessageType.Warning);
                } else if (_failureResult.HotspotEdgeCount > 0) {
                    EditorGUILayout.HelpBox(
                        $"{_failureResult.HotspotEdgeCount} edges are approaching failure (hotspots). " +
                        "These are likely locations for future rifting or faulting.", 
                        MessageType.Info);
                } else {
                    EditorGUILayout.HelpBox("Feature is stable - no edges approaching failure.", MessageType.Info);
                }
                
                EditorGUILayout.EndVertical();
            }
        }
        
        /// <summary>
        /// Draws a simple histogram visualization.
        /// </summary>
        void DrawHistogram(int[] histogram, string minLabel, string maxLabel) {
            if (histogram == null || histogram.Length == 0) return;
            
            int maxCount = histogram.Max();
            if (maxCount == 0) maxCount = 1;
            
            Rect rect = EditorGUILayout.GetControlRect(GUILayout.Height(40));
            float barWidth = rect.width / histogram.Length;
            
            // Draw bars
            for (int i = 0; i < histogram.Length; i++) {
                float height = (histogram[i] / (float)maxCount) * rect.height;
                Rect barRect = new Rect(rect.x + i * barWidth, rect.y + rect.height - height, barWidth - 1, height);
                EditorGUI.DrawRect(barRect, new Color(0.3f, 0.6f, 0.9f));
            }
            
            // Draw labels
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(minLabel, GUILayout.Width(50));
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField(maxLabel, GUILayout.Width(50));
            EditorGUILayout.EndHorizontal();
        }
        
        /// <summary>
        /// Draws visualization controls.
        /// </summary>
        void DrawFailureVisualizationControls() {
            if (_failureResult == null || !_failureResult.Success) return;
            
            EditorGUILayout.LabelField("Visualization", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // Visualization mode
            EditorGUI.BeginChangeCheck();
            _failureVisMode = (FailureVisualizationMode)EditorGUILayout.EnumPopup("Color Mode", _failureVisMode);
            if (EditorGUI.EndChangeCheck() && _isVisualizingFailure) {
                UpdateFailureVisualization();
            }
            
            // Show mode-specific help
            DrawVisualizationModeHelp();
            
            // Options
            EditorGUI.BeginChangeCheck();
            _showFailedEdgesOnly = EditorGUILayout.Toggle("Highlight Failed Only", _showFailedEdgesOnly);
            _showHotspots = EditorGUILayout.Toggle("Show Hotspots", _showHotspots);
            if (EditorGUI.EndChangeCheck() && _isVisualizingFailure) {
                UpdateFailureVisualization();
            }
            
            EditorGUILayout.Space(5);
            
            // Visualization buttons
            EditorGUILayout.BeginHorizontal();
            
            if (_isVisualizingFailure) {
                if (GUILayout.Button("Hide Visualization", GUILayout.Height(25))) {
                    HideFailureVisualization();
                }
            } else {
                if (GUILayout.Button("Show Visualization", GUILayout.Height(25))) {
                    ShowFailureVisualization();
                }
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws help text for the current visualization mode.
        /// </summary>
        void DrawVisualizationModeHelp() {
            string help = _failureVisMode switch {
                FailureVisualizationMode.FailureRatio => "Blue (low) → Red (high ratio). Magenta = failed.",
                FailureVisualizationMode.FailureMode => 
                    "Rift = Red (tensile opening)\n" +
                    "Thrust = Blue (compressive closing)\n" +
                    "Transform = Green (pure strike-slip shear)\n" +
                    "Transtension = Orange (oblique divergence: rift + shear)\n" +
                    "Transpression = Purple (oblique convergence: thrust + shear)",
                FailureVisualizationMode.Divergence => "Grey (none) → Red (opening/rifting)",
                FailureVisualizationMode.Compression => "Grey (none) → Blue (closing/thrusting)",
                FailureVisualizationMode.Shear => "Grey (none) → Green (strike-slip)",
                FailureVisualizationMode.ResidualMagnitude => "Grey (low) → Yellow (high residual velocity)",
                FailureVisualizationMode.RigidFitQuality => "Green (matches rigid fit) → Red (deviates from rigid)",
                _ => ""
            };
            
            if (!string.IsNullOrEmpty(help)) {
                EditorGUILayout.HelpBox(help, MessageType.None);
            }
        }
        
        /// <summary>
        /// Draws split controls.
        /// </summary>
        void DrawSplitControls() {
            if (_failureResult == null || !_failureResult.Success) return;
            
            EditorGUILayout.LabelField("Feature Splitting", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            bool canSplit = _failureResult.SplittingEdgeCount > 0;
            
            EditorGUI.BeginDisabledGroup(!canSplit);
            
            if (GUILayout.Button("Preview Split", GUILayout.Height(25))) {
                PreviewSplit();
            }
            
            if (_hasSplitResult && _splitResult.Success) {
                EditorGUILayout.Space(3);
                
                if (_splitResult.ComponentCount > 1) {
                    EditorGUILayout.LabelField($"Will split into {_splitResult.ComponentCount} components:");
                    for (int i = 0; i < _splitResult.Components.Count; i++) {
                        string label = i == 0 ? "(Original)" : $"(New #{i})";
                        EditorGUILayout.LabelField($"  Component {i + 1} {label}: {_splitResult.Components[i].Count} cells");
                    }
                    
                    EditorGUILayout.Space(5);
                    
                    GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
                    if (GUILayout.Button("Apply Split (Creates New Features)", GUILayout.Height(30))) {
                        ApplySplitToFeature();
                    }
                    GUI.backgroundColor = Color.white;
                } else {
                    EditorGUILayout.HelpBox("Feature remains as single component.", MessageType.Info);
                }
            }
            
            EditorGUI.EndDisabledGroup();
            
            if (!canSplit) {
                EditorGUILayout.HelpBox("No splitting edges - feature cannot be split.", MessageType.Info);
            }
            
            EditorGUILayout.EndVertical();
        }
        
        #endregion
        
        #region Tectonic Failure Analysis Logic
        
        /// <summary>
        /// Runs the residual-based tectonic failure analysis on the selected feature.
        /// </summary>
        void RunFailureAnalysis() {
            if (_selectedFeature == null) return;
            
            var planetSettings = PlanetSettings.GetInstance();
            int resolution = planetSettings.GetResolution();
            
            // Create cell collection for the feature
            var cellCollection = CellCollection.FromPolygon(resolution, _selectedFeature.SphericalPolygon);
            if (cellCollection == null || cellCollection.Set.Count == 0) {
                _failureResult = new TectonicFailureResult {
                    Success = false,
                    ErrorMessage = "Failed to create cell collection from feature polygon."
                };
                _hasFailureResult = true;
                return;
            }
            
            // Create settings
            var settings = new TectonicFailureSettings {
                VelocityScale = _velocityScale,
                HotspotThreshold = _hotspotThreshold,
                HotspotPercentile = _hotspotPercentile
            };
            
            // Run analysis
            var analysis = new TectonicFailureAnalysis();
            _failureResult = analysis.Analyze(_selectedFeature, cellCollection, settings);
            _hasFailureResult = true;
            _hasSplitResult = false;
            
            if (_failureResult.Success) {
                Debug.Log($"Residual-based failure analysis completed:\n" +
                         $"  Rigid fit score: {_failureResult.RigidFitScore:P1}\n" +
                         $"  Residual RMS: {_failureResult.RigidFitRMS:F6}\n" +
                         $"  Edges: {_failureResult.TotalEdges}, Failed: {_failureResult.FailedEdgeCount}, Hotspots: {_failureResult.HotspotEdgeCount}\n" +
                         $"  Max ratio: {_failureResult.MaxFailureRatio:F3}");
                
                ShowFailureVisualization();
            } else {
                Debug.LogError($"Tectonic failure analysis failed: {_failureResult.ErrorMessage}");
            }
            
            Repaint();
        }
        
        /// <summary>
        /// Previews the feature split without applying it.
        /// </summary>
        void PreviewSplit() {
            if (!_hasFailureResult || _failureResult == null || !_failureResult.Success) return;
            
            var planetSettings = PlanetSettings.GetInstance();
            int resolution = planetSettings.GetResolution();
            
            var cellCollection = CellCollection.FromPolygon(resolution, _selectedFeature.SphericalPolygon);
            if (cellCollection == null) return;
            
            _splitResult = FeatureSplitter.PrepareSplit(_selectedFeature, cellCollection, _failureResult.FailedEdges);
            _hasSplitResult = true;
            
            if (_splitResult.Success) {
                Debug.Log($"Split preview: {_splitResult.ComponentCount} component(s)");
            }
            
            Repaint();
        }
        
        /// <summary>
        /// Applies the split to create new features.
        /// </summary>
        void ApplySplitToFeature() {
            if (!_hasSplitResult || !_splitResult.Success || _splitResult.ComponentCount <= 1) return;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            Undo.RecordObject(featuresManager, "Split Feature");
            
            var newIds = FeatureSplitter.ApplySplit(_selectedFeature, _splitResult, featuresManager);
            
            EditorUtility.SetDirty(featuresManager);
            
            Debug.Log($"Feature split completed: created {newIds.Count} new feature(s)");
            
            _hasFailureResult = false;
            _hasSplitResult = false;
            HideFailureVisualization();
            
            Repaint();
        }
        
        #endregion
        
        #region Tectonic Failure Visualization
        
        /// <summary>
        /// Shows the failure visualization on the planet.
        /// </summary>
        void ShowFailureVisualization() {
            if (!_hasFailureResult || _failureResult == null || !_failureResult.Success) return;
            
            FindPlanetRenderer();
            if (_planetRenderer == null) return;
            
            UpdateFailureVisualization();
            _isVisualizingFailure = true;
        }
        
        /// <summary>
        /// Updates the failure visualization with current settings.
        /// </summary>
        void UpdateFailureVisualization() {
            if (!_hasFailureResult || _failureResult == null || !_failureResult.Success) return;
            if (_planetRenderer == null) return;
            
            var planetSettings = PlanetSettings.GetInstance();
            var dual = Builder.GetOrBuild(planetSettings.GetResolution());
            
            // Compute colors based on mode
            var cellColors = ComputeFailureCellColors();
            
            // Create full color array
            var colors = new Color[dual.Cells.Length];
            Color defaultColor = new Color(0.2f, 0.2f, 0.2f, 0.5f);
            
            for (int i = 0; i < colors.Length; i++) {
                colors[i] = defaultColor;
            }
            
            foreach (var kvp in cellColors) {
                if (kvp.Key >= 0 && kvp.Key < colors.Length) {
                    colors[kvp.Key] = kvp.Value;
                }
            }
            
            _planetRenderer.UpdateCellColors(colors);
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Computes cell colors based on current visualization mode.
        /// </summary>
        Dictionary<int, Color> ComputeFailureCellColors() {
            var colors = new Dictionary<int, Color>();
            
            if (_failureVisMode == FailureVisualizationMode.None) {
                foreach (int cellIndex in _failureResult.CellVelocities.Keys) {
                    colors[cellIndex] = _selectedFeature.VisualColor;
                }
                return colors;
            }
            
            // Get value range for normalization
            double maxValue = 0.001;
            foreach (var kvp in _failureResult.CellResults) {
                var cell = kvp.Value;
                switch (_failureVisMode) {
                    case FailureVisualizationMode.FailureRatio:
                        maxValue = System.Math.Max(maxValue, cell.MaxFailureRatio);
                        break;
                    case FailureVisualizationMode.Divergence:
                        maxValue = System.Math.Max(maxValue, cell.DivergenceProxy);
                        break;
                    case FailureVisualizationMode.Compression:
                        maxValue = System.Math.Max(maxValue, cell.CompressionProxy);
                        break;
                    case FailureVisualizationMode.Shear:
                        maxValue = System.Math.Max(maxValue, cell.ShearProxy);
                        break;
                    case FailureVisualizationMode.ResidualMagnitude:
                        maxValue = System.Math.Max(maxValue, cell.ResidualMagnitude);
                        break;
                }
            }
            
            // For rigid fit quality, use mean speed as reference
            if (_failureVisMode == FailureVisualizationMode.RigidFitQuality) {
                maxValue = System.Math.Max(0.001, _failureResult.MeanSpeed);
            }
            
            // Compute colors
            foreach (var kvp in _failureResult.CellResults) {
                int cellIndex = kvp.Key;
                var cell = kvp.Value;
                
                bool hasFailed = cell.HasFailingEdge;
                bool isHotspot = cell.HasHotspotEdge;
                
                // If "Highlight Failed Only" is enabled, skip non-failed/non-hotspot cells
                if (_showFailedEdgesOnly && !hasFailed && !(_showHotspots && isHotspot)) {
                    colors[cellIndex] = Color.Lerp(_selectedFeature.VisualColor, Color.gray, 0.7f);
                    continue;
                }
                
                Color color = ComputeCellColor(cell, maxValue, hasFailed, isHotspot);
                colors[cellIndex] = color;
            }
            
            return colors;
        }
        
        /// <summary>
        /// Computes color for a single cell based on visualization mode.
        /// </summary>
        Color ComputeCellColor(CellResidualResult cell, double maxValue, bool hasFailed, bool isHotspot) {
            Color color;
            
            switch (_failureVisMode) {
                case FailureVisualizationMode.FailureRatio:
                    float ratioT = (float)(cell.MaxFailureRatio / System.Math.Max(maxValue, 2.0));
                    color = Color.Lerp(Color.blue, Color.red, ratioT);
                    if (hasFailed) color = Color.magenta;
                    else if (isHotspot && _showHotspots) color = new Color(1f, 0.5f, 0f); // Orange
                    break;
                    
                case FailureVisualizationMode.FailureMode:
                    float modeIntensity = Mathf.Sqrt(Mathf.Clamp01((float)cell.MaxFailureRatio));
                    Color modeColor = GetModeColor(cell.DominantMode);
                    color = Color.Lerp(Color.gray, modeColor, modeIntensity);
                    if (hasFailed) {
                        color = modeColor * 1.2f;
                        color.a = 1f;
                    }
                    break;
                    
                case FailureVisualizationMode.Divergence:
                    float divT = (float)(cell.DivergenceProxy / maxValue);
                    color = Color.Lerp(Color.gray, Color.red, divT);
                    break;
                    
                case FailureVisualizationMode.Compression:
                    float compT = (float)(cell.CompressionProxy / maxValue);
                    color = Color.Lerp(Color.gray, Color.blue, compT);
                    break;
                    
                case FailureVisualizationMode.Shear:
                    float shearT = (float)(cell.ShearProxy / maxValue);
                    color = Color.Lerp(Color.gray, Color.green, shearT);
                    break;
                    
                case FailureVisualizationMode.ResidualMagnitude:
                    float resT = (float)(cell.ResidualMagnitude / maxValue);
                    color = Color.Lerp(Color.gray, Color.yellow, resT);
                    break;
                    
                case FailureVisualizationMode.RigidFitQuality:
                    // Low residual = green (matches rigid), high = red (deviates)
                    float devT = (float)(cell.ResidualMagnitude / maxValue);
                    color = Color.Lerp(Color.green, Color.red, devT);
                    break;
                    
                default:
                    color = _selectedFeature.VisualColor;
                    break;
            }
            
            return color;
        }
        
        /// <summary>
        /// Gets color for a failure mode.
        /// </summary>
        Color GetModeColor(FailureMode mode) {
            return mode switch {
                FailureMode.None => Color.gray,
                FailureMode.Rift => Color.red,
                FailureMode.Thrust => Color.blue,
                FailureMode.Transform => Color.green,
                FailureMode.Transtension => new Color(1f, 0.5f, 0f), // Orange
                FailureMode.Transpression => new Color(0.6f, 0.2f, 0.8f), // Purple
                _ => Color.white
            };
        }
        
        /// <summary>
        /// Gets display string with brief explanation for a failure mode.
        /// </summary>
        string GetModeDisplayString(FailureMode mode) {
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
        
        /// <summary>
        /// Hides the failure visualization.
        /// </summary>
        void HideFailureVisualization() {
            if (_planetRenderer == null) return;
            
            var planetSettings = PlanetSettings.GetInstance();
            var colors = _planetRenderer.ComputeCellsColors(planetSettings.GetResolution(), null);
            _planetRenderer.UpdateCellColors(colors);
            
            _isVisualizingFailure = false;
            SceneView.RepaintAll();
        }
        
        #endregion
    }
}
