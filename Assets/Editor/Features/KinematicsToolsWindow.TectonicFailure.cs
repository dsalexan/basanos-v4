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
    /// Partial class containing edge-first tectonic failure analysis UI for KinematicsToolsWindow.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Tectonic Failure Fields
        
        // Analysis state
        private TectonicFailureResult _failureResult;
        private TectonicVisualizationData _vizData;
        private bool _hasFailureResult = false;
        
        // Split state
        private FeatureSplitter.SplitResult _splitResult;
        private bool _hasSplitResult = false;
        
        // Analysis settings
        private float _velocityScale = 1.0f;
        private float _hotspotThreshold = 0.7f;
        private float _hotspotPercentile = 0.1f;
        private float _cn = 1.0f;
        private float _ct = 1.0f;
        private float _vizMaxRatio = 2.0f;
        
        // Visualization settings
        private TectonicVisualizationSettings _vizSettings = new();
        private bool _isVisualizingFailure = false;
        
        // Edge selection
        private int _selectedEdgeIndex = -1;
        private Vector2 _edgeListScrollPos;
        
        // Foldout states
        private bool _rigidFitFoldout = true;
        private bool _residualStatsFoldout = true;
        private bool _edgeStatsFoldout = true;
        private bool _edgeListFoldout = true;
        private bool _vizSettingsFoldout = true;
        
        #endregion
        
        #region Tectonic Failure UI
        
        /// <summary>
        /// Draws the tectonic failure analysis UI section.
        /// </summary>
        void DrawTectonicFailureUI() {
            if (_selectedFeature == null)
                return;
            
            EditorGUILayout.LabelField("Edge-First Failure Analysis", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "This analysis fits a rigid rotation to the feature, then uses residual (deformation) velocities for edge-based failure detection. " +
                "All failure metrics are per-edge, not per-cell.", 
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
                DrawEdgeListView();
                EditorGUILayout.Space(10);
                DrawVisualizationSettings();
                EditorGUILayout.Space(10);
                DrawSplitControls();
            }
        }
        
        /// <summary>
        /// Draws analysis settings.
        /// </summary>
        void DrawFailureAnalysisSettings() {
            if (_selectedFeature == null)
                return;
            
            EditorGUILayout.LabelField("Analysis Settings", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            EditorGUILayout.LabelField($"Feature Type: {_selectedFeature.Type}");
            
            // Velocity scale
            _velocityScale = EditorGUILayout.Slider("Velocity Scale", _velocityScale, 0.1f, 100f);
            
            EditorGUILayout.Space(3);
            
            // Traction coefficients
            EditorGUILayout.LabelField("Traction Coefficients", EditorStyles.miniLabel);
            _cn = EditorGUILayout.Slider("cn (Normal)", _cn, 0.1f, 10f);
            _ct = EditorGUILayout.Slider("ct (Tangential)", _ct, 0.1f, 10f);
            _vizMaxRatio = EditorGUILayout.Slider("Viz Max Ratio", _vizMaxRatio, 0.5f, 5f);
            
            EditorGUILayout.Space(3);
            
            // Hotspot settings
            EditorGUILayout.LabelField("Hotspot Detection", EditorStyles.miniLabel);
            _hotspotThreshold = EditorGUILayout.Slider("Hotspot Threshold", _hotspotThreshold, 0.3f, 0.99f);
            _hotspotPercentile = EditorGUILayout.Slider("Hotspot Percentile", _hotspotPercentile, 0.05f, 0.5f);
            EditorGUILayout.HelpBox($"Edges in top {_hotspotPercentile * 100:F0}% with ratio >= {_hotspotThreshold:F2} are marked as hotspots.", MessageType.None);
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws analysis controls.
        /// </summary>
        void DrawFailureAnalysisControls() {
            if (_selectedFeature == null)
                return;
            
            EditorGUILayout.LabelField("Analysis", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            bool hasForces = _selectedFeature.HasPointForces || _selectedFeature.HasTrenchForces || _selectedFeature.HasRotationalForces;
            
            if (!hasForces)
                EditorGUILayout.HelpBox("Add at least one force (Point, Trench, or Rotational) to run failure analysis.", MessageType.Warning);
            
            EditorGUI.BeginDisabledGroup(!hasForces);
            
            if (GUILayout.Button("Run Failure Analysis", GUILayout.Height(30)))
                RunFailureAnalysis();
            
            EditorGUI.EndDisabledGroup();
            
            if (_hasFailureResult && _failureResult != null) {
                EditorGUILayout.Space(5);
                
                if (_failureResult.Success)
                    EditorGUILayout.LabelField("✓ Analysis completed successfully", EditorStyles.boldLabel);
                else {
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
            if (_failureResult == null || !_failureResult.Success)
                return;
            
            _rigidFitFoldout = EditorGUILayout.Foldout(_rigidFitFoldout, "Rigid Motion Fit", true);
            if (_rigidFitFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                var omega = _failureResult.OmegaFit;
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
            if (_failureResult == null || !_failureResult.Success)
                return;
            
            _residualStatsFoldout = EditorGUILayout.Foldout(_residualStatsFoldout, "Residual Velocities", true);
            if (_residualStatsFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                EditorGUILayout.LabelField($"Mean Residual: {_failureResult.MeanResidual:F6}");
                EditorGUILayout.LabelField($"Max Residual: {_failureResult.MaxResidual:F6}");
                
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
            if (_failureResult == null || !_failureResult.Success)
                return;
            
            _edgeStatsFoldout = EditorGUILayout.Foldout(_edgeStatsFoldout, "Edge Failure Summary", true);
            if (_edgeStatsFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                EditorGUILayout.LabelField($"Total Internal Edges: {_failureResult.TotalEdges}");
                
                GUI.color = Color.red;
                EditorGUILayout.LabelField($"Failed Edges (ratio ≥ 1): {_failureResult.FailedEdgeCount}");
                GUI.color = new Color(1f, 0.6f, 0f);
                EditorGUILayout.LabelField($"Hotspot Edges: {_failureResult.HotspotEdgeCount}");
                GUI.color = Color.white;
                EditorGUILayout.LabelField($"Splitting Edges: {_failureResult.SplittingEdgeCount}");
                
                EditorGUILayout.Space(3);
                EditorGUILayout.LabelField($"Max Failure Ratio: {_failureResult.MaxFailureRatio:F3}");
                EditorGUILayout.LabelField($"Mean Failure Ratio: {_failureResult.MeanFailureRatio:F3}");
                
                EditorGUILayout.Space(5);
                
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
                
                EditorGUILayout.LabelField("Failure Ratio Distribution", EditorStyles.miniLabel);
                DrawHistogram(_failureResult.FailureRatioHistogram, "0", "2.0");
                
                EditorGUILayout.Space(3);
                
                if (_failureResult.FailedEdgeCount > 0) {
                    EditorGUILayout.HelpBox(
                        $"WARNING: {_failureResult.FailedEdgeCount} edges have failed! " +
                        $"{_failureResult.SplittingEdgeCount} may cause feature splitting.", 
                        MessageType.Warning);
                } else if (_failureResult.HotspotEdgeCount > 0) {
                    EditorGUILayout.HelpBox(
                        $"{_failureResult.HotspotEdgeCount} edges are approaching failure (hotspots).", 
                        MessageType.Info);
                } else {
                    EditorGUILayout.HelpBox("Feature is stable - no edges approaching failure.", MessageType.Info);
                }
                
                EditorGUILayout.EndVertical();
            }
        }
        
        /// <summary>
        /// Draws the scrollable edge list view.
        /// </summary>
        void DrawEdgeListView() {
            if (_failureResult == null || !_failureResult.Success)
                return;
            
            _edgeListFoldout = EditorGUILayout.Foldout(_edgeListFoldout, $"Edge List ({_failureResult.TotalEdges} edges)", true);
            if (_edgeListFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                // Header row
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Edge", GUILayout.Width(80));
                EditorGUILayout.LabelField("Mode", GUILayout.Width(80));
                EditorGUILayout.LabelField("Ratio", GUILayout.Width(60));
                EditorGUILayout.LabelField("Status", GUILayout.Width(60));
                EditorGUILayout.EndHorizontal();
                
                // Scrollable list (show top 20 by default)
                int maxVisible = 20;
                _edgeListScrollPos = EditorGUILayout.BeginScrollView(_edgeListScrollPos, GUILayout.Height(200));
                
                for (int i = 0; i < System.Math.Min(_failureResult.EdgeList.Count, maxVisible); i++) {
                    var edge = _failureResult.EdgeList[i];
                    bool isSelected = (i == _selectedEdgeIndex);
                    
                    EditorGUILayout.BeginHorizontal(isSelected ? EditorStyles.selectionRect : EditorStyles.helpBox);
                    
                    // Edge identifier - click to select and highlight
                    if (GUILayout.Button($"{edge.Key.ACell}-{edge.Key.BCell}", EditorStyles.miniButton, GUILayout.Width(75))) {
                        _selectedEdgeIndex = i;
                        if (_isVisualizingFailure)
                            HighlightSelectedEdge(i);
                    }
                    
                    // Mode with color
                    GUI.color = GetModeColor(edge.DominantMode);
                    EditorGUILayout.LabelField(edge.DominantMode.ToString(), GUILayout.Width(80));
                    GUI.color = Color.white;
                    
                    // Ratio
                    EditorGUILayout.LabelField($"{edge.MaxRatio:F3}", GUILayout.Width(60));
                    
                    // Status
                    string status = edge.WouldFailNow ? "FAIL" : (edge.IsHotspot ? "HOT" : "-");
                    GUI.color = edge.WouldFailNow ? Color.red : (edge.IsHotspot ? new Color(1f, 0.6f, 0f) : Color.white);
                    EditorGUILayout.LabelField(status, GUILayout.Width(60));
                    GUI.color = Color.white;
                    
                    EditorGUILayout.EndHorizontal();
                }
                
                if (_failureResult.EdgeList.Count > maxVisible)
                    EditorGUILayout.LabelField($"... and {_failureResult.EdgeList.Count - maxVisible} more edges");
                
                EditorGUILayout.EndScrollView();
                
                // Selected edge details
                if (_selectedEdgeIndex >= 0 && _selectedEdgeIndex < _failureResult.EdgeList.Count) {
                    EditorGUILayout.Space(5);
                    DrawSelectedEdgeDetails(_failureResult.EdgeList[_selectedEdgeIndex]);
                }
                
                EditorGUILayout.EndVertical();
            }
        }
        
        /// <summary>
        /// Draws details for the selected edge.
        /// </summary>
        void DrawSelectedEdgeDetails(EdgeAnalysisRecord edge) {
            EditorGUILayout.LabelField("Selected Edge Details", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            EditorGUILayout.LabelField($"Cells: {edge.Key.ACell} ↔ {edge.Key.BCell}");
            EditorGUILayout.LabelField($"Arc Length: {edge.ArcLength:F6}");
            
            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField("Residual Kinematics:", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"  dv_n: {edge.DvNormal:F6} ({(edge.DvNormal > 0 ? "opening" : "closing")})");
            EditorGUILayout.LabelField($"  dv_t: {edge.DvTangent:F6} (shear)");
            EditorGUILayout.LabelField($"  ε_n: {edge.StrainRateN:F6}");
            EditorGUILayout.LabelField($"  ε_t: {edge.StrainRateT:F6}");
            
            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField("Failure Ratios:", EditorStyles.miniLabel);
            GUI.color = FailureModeColors.Rift;
            EditorGUILayout.LabelField($"  Rift: {edge.RiftRatio:F3} (weight: {edge.WeightRift:P0})");
            GUI.color = FailureModeColors.Thrust;
            EditorGUILayout.LabelField($"  Thrust: {edge.ThrustRatio:F3} (weight: {edge.WeightThrust:P0})");
            GUI.color = FailureModeColors.Transform;
            EditorGUILayout.LabelField($"  Shear: {edge.ShearRatio:F3} (weight: {edge.WeightShear:P0})");
            GUI.color = Color.white;
            
            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField($"Max Ratio: {edge.MaxRatio:F3}");
            EditorGUILayout.LabelField($"Dominant Mode: {edge.DominantMode}");
            EditorGUILayout.LabelField($"Would Fail Now: {edge.WouldFailNow}");
            EditorGUILayout.LabelField($"Is Hotspot: {edge.IsHotspot}");
            EditorGUILayout.LabelField($"Causes Split: {edge.CausesSplit}");
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws visualization settings and controls.
        /// </summary>
        void DrawVisualizationSettings() {
            if (_failureResult == null || !_failureResult.Success)
                return;
            
            _vizSettingsFoldout = EditorGUILayout.Foldout(_vizSettingsFoldout, "Visualization", true);
            if (_vizSettingsFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                
                EditorGUI.BeginChangeCheck();
                
                // Edge display info (mesh-based visualization)
                EditorGUILayout.LabelField("Mesh Edge Bands", EditorStyles.miniLabel);
                EditorGUILayout.HelpBox("Edge bands are rendered in the mesh (3-color bands per edge, sorted by failure contribution).", MessageType.None);
                _vizSettings.ShowEdgeIntensity = EditorGUILayout.Toggle("Use Intensity Scaling", _vizSettings.ShowEdgeIntensity);
                
                EditorGUILayout.Space(3);
                
                // Directional cues
                EditorGUILayout.LabelField("Directional Cues", EditorStyles.miniLabel);
                _vizSettings.ShowShearArrows = EditorGUILayout.Toggle("Show Shear Arrows", _vizSettings.ShowShearArrows);
                _vizSettings.ShowNormalTicks = EditorGUILayout.Toggle("Show Open/Close Ticks", _vizSettings.ShowNormalTicks);
                
                EditorGUILayout.Space(3);
                
                // Velocity arrows
                EditorGUILayout.LabelField("Velocity Arrows", EditorStyles.miniLabel);
                _vizSettings.ShowRawVelocity = EditorGUILayout.Toggle("Show Raw Velocity", _vizSettings.ShowRawVelocity);
                _vizSettings.ShowRigidVelocity = EditorGUILayout.Toggle("Show Rigid Velocity", _vizSettings.ShowRigidVelocity);
                _vizSettings.ShowResidualVelocity = EditorGUILayout.Toggle("Show Residual Velocity", _vizSettings.ShowResidualVelocity);
                
                EditorGUILayout.Space(3);
                
                // Filters
                EditorGUILayout.LabelField("Filters", EditorStyles.miniLabel);
                _vizSettings.ShowFailNowOnly = EditorGUILayout.Toggle("Show Failed Only", _vizSettings.ShowFailNowOnly);
                _vizSettings.ShowHotspotsOnly = EditorGUILayout.Toggle("Show Hotspots Only", _vizSettings.ShowHotspotsOnly);
                _vizSettings.MinIntensityThreshold = EditorGUILayout.Slider("Min Intensity", _vizSettings.MinIntensityThreshold, 0f, 1f);
                
                EditorGUILayout.Space(3);
                
                // Appearance
                EditorGUILayout.LabelField("Appearance", EditorStyles.miniLabel);
                _vizSettings.EdgeThickness = EditorGUILayout.Slider("Edge Thickness", _vizSettings.EdgeThickness, 1f, 10f);
                _vizSettings.MaxEdgeThickness = EditorGUILayout.Slider("Max Edge Thickness", _vizSettings.MaxEdgeThickness, 2f, 20f);
                _vizSettings.BandSpacing = EditorGUILayout.Slider("Band Spacing", _vizSettings.BandSpacing, 0.001f, 0.01f);
                _vizSettings.VelocityArrowScale = EditorGUILayout.Slider("Velocity Scale", _vizSettings.VelocityArrowScale, 10f, 500f);
                
                if (EditorGUI.EndChangeCheck() && _isVisualizingFailure)
                    UpdateFailureVisualization();
                
                EditorGUILayout.Space(5);
                
                // Visualization buttons
                EditorGUILayout.BeginHorizontal();
                
                if (_isVisualizingFailure) {
                    if (GUILayout.Button("Hide Visualization", GUILayout.Height(25)))
                        HideFailureVisualization();
                } else {
                    if (GUILayout.Button("Show Visualization", GUILayout.Height(25)))
                        ShowFailureVisualization();
                }
                
                EditorGUILayout.EndHorizontal();
                
                EditorGUILayout.Space(5);
                
                // Export buttons
                EditorGUILayout.LabelField("Export Results", EditorStyles.miniLabel);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Export CSV", GUILayout.Height(20)))
                    ExportEdgeRecordsCSV();
                if (GUILayout.Button("Export JSON", GUILayout.Height(20)))
                    ExportEdgeRecordsJSON();
                EditorGUILayout.EndHorizontal();
                
                EditorGUILayout.EndVertical();
            }
        }
        
        /// <summary>
        /// Draws a simple histogram visualization.
        /// </summary>
        void DrawHistogram(int[] histogram, string minLabel, string maxLabel) {
            if (histogram == null || histogram.Length == 0)
                return;
            
            int maxCount = histogram.Max();
            if (maxCount == 0)
                maxCount = 1;
            
            Rect rect = EditorGUILayout.GetControlRect(GUILayout.Height(40));
            float barWidth = rect.width / histogram.Length;
            
            for (int i = 0; i < histogram.Length; i++) {
                float height = (histogram[i] / (float)maxCount) * rect.height;
                Rect barRect = new Rect(rect.x + i * barWidth, rect.y + rect.height - height, barWidth - 1, height);
                EditorGUI.DrawRect(barRect, new Color(0.3f, 0.6f, 0.9f));
            }
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(minLabel, GUILayout.Width(50));
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField(maxLabel, GUILayout.Width(50));
            EditorGUILayout.EndHorizontal();
        }
        
        /// <summary>
        /// Draws split controls.
        /// </summary>
        void DrawSplitControls() {
            if (_failureResult == null || !_failureResult.Success)
                return;
            
            EditorGUILayout.LabelField("Feature Splitting", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            bool canSplit = _failureResult.SplittingEdgeCount > 0;
            
            EditorGUI.BeginDisabledGroup(!canSplit);
            
            if (GUILayout.Button("Preview Split", GUILayout.Height(25)))
                PreviewSplit();
            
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
                    if (GUILayout.Button("Apply Split (Creates New Features)", GUILayout.Height(30)))
                        ApplySplitToFeature();
                    GUI.backgroundColor = Color.white;
                } else {
                    EditorGUILayout.HelpBox("Feature remains as single component.", MessageType.Info);
                }
            }
            
            EditorGUI.EndDisabledGroup();
            
            if (!canSplit)
                EditorGUILayout.HelpBox("No splitting edges - feature cannot be split.", MessageType.Info);
            
            EditorGUILayout.EndVertical();
        }
        
        #endregion
        
        #region Tectonic Failure Analysis Logic
        
        /// <summary>
        /// Runs the edge-first tectonic failure analysis on the selected feature.
        /// </summary>
        void RunFailureAnalysis() {
            if (_selectedFeature == null)
                return;
            
            var planetSettings = PlanetSettings.GetInstance();
            int resolution = planetSettings.GetResolution();
            
            var cellCollection = CellCollection.FromPolygon(resolution, _selectedFeature.SphericalPolygon);
            if (cellCollection == null || cellCollection.Set.Count == 0) {
                _failureResult = new TectonicFailureResult {
                    Success = false,
                    ErrorMessage = "Failed to create cell collection from feature polygon."
                };
                _hasFailureResult = true;
                return;
            }
            
            var settings = new TectonicFailureSettings {
                VelocityScale = _velocityScale,
                HotspotThreshold = _hotspotThreshold,
                HotspotPercentile = _hotspotPercentile,
                Cn = _cn,
                Ct = _ct,
                VizMaxRatio = _vizMaxRatio
            };
            
            var analysis = new TectonicFailureAnalysis();
            _failureResult = analysis.Analyze(_selectedFeature, cellCollection, settings);
            _hasFailureResult = true;
            _hasSplitResult = false;
            _selectedEdgeIndex = -1;
            
            if (_failureResult.Success) {
                // Create visualization data
                _vizData = TectonicVisualizationData.FromResult(_failureResult, _vizSettings);
                
                Debug.Log($"Edge-first failure analysis completed:\n" +
                         $"  Rigid fit score: {_failureResult.RigidFitScore:P1}\n" +
                         $"  Residual RMS: {_failureResult.RigidFitRMS:F6}\n" +
                         $"  Internal Edges: {_failureResult.TotalEdges}, Failed: {_failureResult.FailedEdgeCount}, Hotspots: {_failureResult.HotspotEdgeCount}\n" +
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
            if (!_hasFailureResult || _failureResult == null || !_failureResult.Success)
                return;
            
            var planetSettings = PlanetSettings.GetInstance();
            int resolution = planetSettings.GetResolution();
            
            var cellCollection = CellCollection.FromPolygon(resolution, _selectedFeature.SphericalPolygon);
            if (cellCollection == null)
                return;
            
            // Convert EdgeAnalysisRecord list to CanonicalEdgeKey list for splitter
            var failedEdgeKeys = new List<CanonicalEdgeKey>();
            foreach (var edge in _failureResult.FailedEdges)
                failedEdgeKeys.Add(edge.Key);
            
            _splitResult = FeatureSplitter.PrepareSplitFromEdgeKeys(_selectedFeature, cellCollection, failedEdgeKeys);
            _hasSplitResult = true;
            
            if (_splitResult.Success)
                Debug.Log($"Split preview: {_splitResult.ComponentCount} component(s)");
            
            Repaint();
        }
        
        /// <summary>
        /// Applies the split to create new features.
        /// </summary>
        void ApplySplitToFeature() {
            if (!_hasSplitResult || !_splitResult.Success || _splitResult.ComponentCount <= 1)
                return;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null)
                return;
            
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
        /// Shows the failure visualization on the planet using the mesh edge bands.
        /// </summary>
        void ShowFailureVisualization() {
            if (!_hasFailureResult || _failureResult == null || !_failureResult.Success)
                return;
            
            if (_selectedFeature == null)
                return;
            
            _isVisualizingFailure = true;
            
            // Apply tectonic failure visualization to the feature mesh edge bands
            var featureObject = GetSelectedFeatureObject();
            if (featureObject != null)
                featureObject.ApplyTectonicFailureVisualization(_failureResult, useIntensityGradient: true);
            
            // Regenerate viz data for velocity arrows and directional cues
            _vizData = TectonicVisualizationData.FromResult(_failureResult, _vizSettings);
            
            // Subscribe to scene GUI for velocity arrows and directional cues only
            SceneView.duringSceneGui -= OnSceneGUIDrawOverlays;
            SceneView.duringSceneGui += OnSceneGUIDrawOverlays;
            
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Updates the failure visualization with current settings.
        /// </summary>
        void UpdateFailureVisualization() {
            if (!_hasFailureResult || _failureResult == null || !_failureResult.Success)
                return;
            
            if (_selectedFeature == null)
                return;
            
            // Re-apply mesh visualization (in case settings changed)
            var featureObject = GetSelectedFeatureObject();
            if (featureObject != null)
                featureObject.ApplyTectonicFailureVisualization(_failureResult, useIntensityGradient: true);
            
            // Regenerate viz data for overlays
            _vizData = TectonicVisualizationData.FromResult(_failureResult, _vizSettings);
            
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Draws velocity arrows and directional cues as overlays in the Scene view.
        /// Edge band visualization is handled by the mesh itself via ApplyTectonicFailureVisualization.
        /// </summary>
        void OnSceneGUIDrawOverlays(SceneView sceneView) {
            if (!_isVisualizingFailure || _vizData == null)
                return;
            
            
            // DEBUGGING: For now, let's not run this
            return;
            
            var planetSettings = PlanetSettings.GetInstance();
            float radius = (float)planetSettings.GetRadius();
            
            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
            
            // Draw directional cues for edges (shear arrows and normal ticks)
            if (_vizSettings.ShowShearArrows || _vizSettings.ShowNormalTicks) {
                foreach (var edge in _vizData.Edges) {
                    if (!_vizSettings.ShouldRenderEdge(edge))
                        continue;
                    
                    // Draw shear direction arrows
                    if (_vizSettings.ShowShearArrows && System.Math.Abs(edge.DvTangent) > 1e-8) {
                        Vector3 mid = (Vector3)(edge.Midpoint * radius);
                        Vector3 shearDir = (Vector3)(edge.Tangent * System.Math.Sign(edge.DvTangent));
                        float arrowLen = _vizSettings.CueArrowScale * radius;
                        
                        Handles.color = FailureModeColors.Transform;
                        Handles.DrawLine(mid, mid + shearDir * arrowLen);
                    }
                    
                    // Draw normal ticks for opening/closing
                    if (_vizSettings.ShowNormalTicks && System.Math.Abs(edge.DvNormal) > 1e-8) {
                        Vector3 mid = (Vector3)(edge.Midpoint * radius);
                        Vector3 normalDir = (Vector3)(edge.Normal * System.Math.Sign(edge.DvNormal));
                        float tickLen = _vizSettings.CueArrowScale * radius * 0.5f;
                        
                        Handles.color = edge.DvNormal > 0 ? FailureModeColors.Rift : FailureModeColors.Thrust;
                        Handles.DrawLine(mid - normalDir * tickLen, mid + normalDir * tickLen);
                    }
                }
            }
            
            // Draw velocity arrows
            if (_vizSettings.ShowRawVelocity || _vizSettings.ShowRigidVelocity || _vizSettings.ShowResidualVelocity) {
                foreach (var kvp in _vizData.CellDebugData) {
                    int cellIndex = kvp.Key;
                    var debug = kvp.Value;
                    
                    if (!_vizData.CellPositions.TryGetValue(cellIndex, out var pos))
                        continue;
                    
                    Vector3 cellPos = (Vector3)(pos.normalized * radius);
                    float scale = _vizSettings.VelocityArrowScale;
                    
                    if (_vizSettings.ShowRawVelocity && debug.RawVelocity.sqrMagnitude > 1e-12) {
                        Vector3 arrow = (Vector3)(debug.RawVelocity * scale);
                        Handles.color = _vizSettings.RawVelocityColor;
                        Handles.DrawLine(cellPos, cellPos + arrow);
                    }
                    
                    if (_vizSettings.ShowRigidVelocity && debug.RigidVelocity.sqrMagnitude > 1e-12) {
                        Vector3 arrow = (Vector3)(debug.RigidVelocity * scale);
                        Handles.color = _vizSettings.RigidVelocityColor;
                        Handles.DrawLine(cellPos, cellPos + arrow);
                    }
                    
                    if (_vizSettings.ShowResidualVelocity && debug.ResidualVelocity.sqrMagnitude > 1e-12) {
                        Vector3 arrow = (Vector3)(debug.ResidualVelocity * scale);
                        Handles.color = _vizSettings.ResidualVelocityColor;
                        Handles.DrawLine(cellPos, cellPos + arrow);
                    }
                }
            }
        }
        
        /// <summary>
        /// Hides the failure visualization and restores original edge colors.
        /// </summary>
        void HideFailureVisualization() {
            SceneView.duringSceneGui -= OnSceneGUIDrawOverlays;
            
            // Clear the mesh edge visualization
            var featureObject = GetSelectedFeatureObject();
            if (featureObject != null)
                featureObject.ClearTectonicFailureVisualization();
            
            _isVisualizingFailure = false;
            _vizData = null;
            
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Gets the FeatureObject corresponding to the selected Feature.
        /// </summary>
        FeatureObject GetSelectedFeatureObject() {
            if (_selectedFeature == null)
                return null;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null)
                return null;
            
            return featuresManager.GetComponentsInChildren<FeatureObject>()
                .FirstOrDefault(fo => fo.FeatureID == _selectedFeature.ID);
        }
        
        /// <summary>
        /// Gets color for a failure mode.
        /// </summary>
        Color GetModeColor(FailureMode mode) => FailureModeColors.GetColor(mode);
        
        /// <summary>
        /// Gets display string for a failure mode.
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
        
        #endregion
        
        #region Export Functionality
        
        /// <summary>
        /// Exports edge records to a CSV file.
        /// </summary>
        void ExportEdgeRecordsCSV() {
            if (!_hasFailureResult || _failureResult == null || !_failureResult.Success) {
                Debug.LogWarning("No failure analysis result to export.");
                return;
            }
            
            string path = EditorUtility.SaveFilePanel("Export Edge Records as CSV", "", 
                $"edges_{_selectedFeature.ID.Substring(0, 8)}.csv", "csv");
            
            if (string.IsNullOrEmpty(path))
                return;
            
            try {
                using (var writer = new System.IO.StreamWriter(path)) {
                    // Write header
                    writer.WriteLine("cellA,cellB,neighbourIndexA,neighbourIndexB,dv_n,dv_t,strainRate_n,strainRate_t,riftRatio,thrustRatio,shearRatio,maxRatio,dominantMode,wouldFailNow,isHotspot,weightRift,weightThrust,weightShear");
                    
                    // Write edge records
                    foreach (var edge in _failureResult.EdgeList) {
                        writer.WriteLine($"{edge.Key.ACell},{edge.Key.BCell},{edge.Key.ANeighbourIndex},{edge.Key.BNeighbourIndex}," +
                            $"{edge.DvNormal:F8},{edge.DvTangent:F8},{edge.StrainRateN:F8},{edge.StrainRateT:F8}," +
                            $"{edge.RiftRatio:F6},{edge.ThrustRatio:F6},{edge.ShearRatio:F6},{edge.MaxRatio:F6}," +
                            $"{edge.DominantMode},{edge.WouldFailNow},{edge.IsHotspot}," +
                            $"{edge.WeightRift:F4},{edge.WeightThrust:F4},{edge.WeightShear:F4}");
                    }
                }
                
                Debug.Log($"Exported {_failureResult.EdgeList.Count} edge records to: {path}");
                EditorUtility.RevealInFinder(path);
            }
            catch (System.Exception ex) {
                Debug.LogError($"Failed to export CSV: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Exports edge records to a JSON file.
        /// </summary>
        void ExportEdgeRecordsJSON() {
            if (!_hasFailureResult || _failureResult == null || !_failureResult.Success) {
                Debug.LogWarning("No failure analysis result to export.");
                return;
            }
            
            string path = EditorUtility.SaveFilePanel("Export Edge Records as JSON", "", 
                $"edges_{_selectedFeature.ID.Substring(0, 8)}.json", "json");
            
            if (string.IsNullOrEmpty(path))
                return;
            
            try {
                var exportData = new {
                    featureID = _selectedFeature.ID,
                    analysisSettings = new {
                        velocityScale = _failureResult.VelocityScale,
                        cn = _failureResult.Cn,
                        ct = _failureResult.Ct,
                        hotspotThreshold = _failureResult.HotspotThreshold,
                        vizMaxRatio = _failureResult.VizMaxRatio
                    },
                    rigidFit = new {
                        omegaFit = new { x = _failureResult.OmegaFit.x, y = _failureResult.OmegaFit.y, z = _failureResult.OmegaFit.z },
                        rigidFitScore = _failureResult.RigidFitScore,
                        rigidFitRMS = _failureResult.RigidFitRMS,
                        meanSpeed = _failureResult.MeanSpeed
                    },
                    summary = new {
                        totalEdges = _failureResult.TotalEdges,
                        failedEdges = _failureResult.FailedEdgeCount,
                        hotspotEdges = _failureResult.HotspotEdgeCount,
                        splittingEdges = _failureResult.SplittingEdgeCount,
                        maxFailureRatio = _failureResult.MaxFailureRatio,
                        meanFailureRatio = _failureResult.MeanFailureRatio
                    },
                    edges = _failureResult.EdgeList.Select(edge => new {
                        cellA = edge.Key.ACell,
                        cellB = edge.Key.BCell,
                        neighbourIndexA = edge.Key.ANeighbourIndex,
                        neighbourIndexB = edge.Key.BNeighbourIndex,
                        dv_n = edge.DvNormal,
                        dv_t = edge.DvTangent,
                        strainRate_n = edge.StrainRateN,
                        strainRate_t = edge.StrainRateT,
                        riftRatio = edge.RiftRatio,
                        thrustRatio = edge.ThrustRatio,
                        shearRatio = edge.ShearRatio,
                        maxRatio = edge.MaxRatio,
                        dominantMode = edge.DominantMode.ToString(),
                        wouldFailNow = edge.WouldFailNow,
                        isHotspot = edge.IsHotspot,
                        weightRift = edge.WeightRift,
                        weightThrust = edge.WeightThrust,
                        weightShear = edge.WeightShear
                    }).ToList()
                };
                
                string json = JsonUtility.ToJson(exportData, true);
                
                // JsonUtility doesn't handle anonymous types well, so use simple serialization
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine($"  \"featureID\": \"{_selectedFeature.ID}\",");
                sb.AppendLine("  \"analysisSettings\": {");
                sb.AppendLine($"    \"velocityScale\": {_failureResult.VelocityScale},");
                sb.AppendLine($"    \"cn\": {_failureResult.Cn},");
                sb.AppendLine($"    \"ct\": {_failureResult.Ct},");
                sb.AppendLine($"    \"hotspotThreshold\": {_failureResult.HotspotThreshold},");
                sb.AppendLine($"    \"vizMaxRatio\": {_failureResult.VizMaxRatio}");
                sb.AppendLine("  },");
                sb.AppendLine("  \"rigidFit\": {");
                sb.AppendLine($"    \"omegaFit\": {{ \"x\": {_failureResult.OmegaFit.x}, \"y\": {_failureResult.OmegaFit.y}, \"z\": {_failureResult.OmegaFit.z} }},");
                sb.AppendLine($"    \"rigidFitScore\": {_failureResult.RigidFitScore},");
                sb.AppendLine($"    \"rigidFitRMS\": {_failureResult.RigidFitRMS},");
                sb.AppendLine($"    \"meanSpeed\": {_failureResult.MeanSpeed}");
                sb.AppendLine("  },");
                sb.AppendLine("  \"summary\": {");
                sb.AppendLine($"    \"totalEdges\": {_failureResult.TotalEdges},");
                sb.AppendLine($"    \"failedEdges\": {_failureResult.FailedEdgeCount},");
                sb.AppendLine($"    \"hotspotEdges\": {_failureResult.HotspotEdgeCount},");
                sb.AppendLine($"    \"splittingEdges\": {_failureResult.SplittingEdgeCount},");
                sb.AppendLine($"    \"maxFailureRatio\": {_failureResult.MaxFailureRatio},");
                sb.AppendLine($"    \"meanFailureRatio\": {_failureResult.MeanFailureRatio}");
                sb.AppendLine("  },");
                sb.AppendLine("  \"edges\": [");
                
                for (int i = 0; i < _failureResult.EdgeList.Count; i++) {
                    var edge = _failureResult.EdgeList[i];
                    sb.AppendLine("    {");
                    sb.AppendLine($"      \"cellA\": {edge.Key.ACell}, \"cellB\": {edge.Key.BCell},");
                    sb.AppendLine($"      \"neighbourIndexA\": {edge.Key.ANeighbourIndex}, \"neighbourIndexB\": {edge.Key.BNeighbourIndex},");
                    sb.AppendLine($"      \"dv_n\": {edge.DvNormal}, \"dv_t\": {edge.DvTangent},");
                    sb.AppendLine($"      \"strainRate_n\": {edge.StrainRateN}, \"strainRate_t\": {edge.StrainRateT},");
                    sb.AppendLine($"      \"riftRatio\": {edge.RiftRatio}, \"thrustRatio\": {edge.ThrustRatio}, \"shearRatio\": {edge.ShearRatio},");
                    sb.AppendLine($"      \"maxRatio\": {edge.MaxRatio}, \"dominantMode\": \"{edge.DominantMode}\",");
                    sb.AppendLine($"      \"wouldFailNow\": {edge.WouldFailNow.ToString().ToLower()}, \"isHotspot\": {edge.IsHotspot.ToString().ToLower()},");
                    sb.AppendLine($"      \"weightRift\": {edge.WeightRift}, \"weightThrust\": {edge.WeightThrust}, \"weightShear\": {edge.WeightShear}");
                    sb.Append("    }");
                    if (i < _failureResult.EdgeList.Count - 1)
                        sb.AppendLine(",");
                    else
                        sb.AppendLine();
                }
                
                sb.AppendLine("  ]");
                sb.AppendLine("}");
                
                System.IO.File.WriteAllText(path, sb.ToString());
                
                Debug.Log($"Exported {_failureResult.EdgeList.Count} edge records to: {path}");
                EditorUtility.RevealInFinder(path);
            }
            catch (System.Exception ex) {
                Debug.LogError($"Failed to export JSON: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Highlights the selected edge in the scene by temporarily boosting its colors.
        /// </summary>
        void HighlightSelectedEdge(int edgeIndex) {
            if (!_hasFailureResult || _failureResult == null || !_failureResult.Success)
                return;
            if (edgeIndex < 0 || edgeIndex >= _failureResult.EdgeList.Count)
                return;
            
            var featureObject = GetSelectedFeatureObject();
            if (featureObject == null)
                return;
            
            var selectedEdge = _failureResult.EdgeList[edgeIndex];
            var key = selectedEdge.Key;
            
            // Highlight by setting the edge colors to bright yellow for both directions
            Color highlightColor = Color.yellow;
            
            for (int band = 0; band < 3; band++) {
                featureObject.SetCustomEdgeColor(key.ACell, key.ANeighbourIndex, band, highlightColor);
                featureObject.SetCustomEdgeColor(key.BCell, key.BNeighbourIndex, band, highlightColor);
            }
            
            // Trigger mesh regeneration to show highlight
            var planetSettings = PlanetSettings.GetInstance();
            featureObject.UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
            
            SceneView.RepaintAll();
        }
        
        #endregion
    }
}
