using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Features.Kinematics.Analysis.StressAnalysis;
using Basanos.Topology.DualSubdividedIcosahedron;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    #region KinematicsToolsWindow.StressAnalysis
    
    /// <summary>
    /// Partial class containing stress analysis UI for KinematicsToolsWindow.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Stress Analysis Fields
        
        // Analysis state
        private QuasiStaticAnalysis.AnalysisResult _stressResult;
        private bool _hasStressResult = false;
        
        // Visualization settings
        private StressPostprocessor.StressType _stressType = StressPostprocessor.StressType.MaxPrincipal;
        private StressPostprocessor.ColorScheme _colorScheme = StressPostprocessor.ColorScheme.BlueToRed;
        private bool _useLogScale = false;
        private bool _showCratonsAsRigid = true;
        
        // Material settings
        private float _defaultStiffness = 1.0f;
        private float _globalScale = 1.0f;
        
        // Nested craton selection
        private List<Feature> _availableCratons = new();
        private HashSet<string> _selectedCratonIds = new();
        private Vector2 _cratonListScrollPos;
        
        // Visualization state
        private bool _isVisualizingStress = false;
        private PlanetRenderer _planetRenderer;
        
        #endregion
        
        #region Stress Analysis UI
        
        /// <summary>
        /// Draws the stress analysis UI section.
        /// </summary>
        void DrawStressAnalysisUI() {
            // Guard against null feature (can happen during code reload)
            if (_selectedFeature == null) return;
            
            EditorGUILayout.LabelField("Stress Analysis", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
            
            // Material settings
            DrawMaterialSettings();
            EditorGUILayout.Space(10);
            
            // Nested craton selection
            DrawNestedCratonSelection();
            EditorGUILayout.Space(10);
            
            // Analysis controls
            DrawAnalysisControls();
            EditorGUILayout.Space(10);
            
            // Results display - also check _stressResult is valid (can be null after code reload)
            if (_hasStressResult && _stressResult != null) {
                DrawStressResults();
                EditorGUILayout.Space(10);
                DrawVisualizationControls();
            }
        }
        
        /// <summary>
        /// Draws material settings for stress analysis.
        /// </summary>
        void DrawMaterialSettings() {
            EditorGUILayout.LabelField("Material Settings", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // Feature type info
            EditorGUILayout.LabelField($"Feature Type: {_selectedFeature.Type}");
            
            float typeDefault = (float)PlanetCellData.GetDefaultStiffness(_selectedFeature.Type);
            EditorGUILayout.LabelField($"Type Default Stiffness: {typeDefault:F1}");
            
            EditorGUILayout.HelpBox("Cell stiffness values come from the global PlanetDataStore.", MessageType.Info);
            
            EditorGUILayout.Space(3);
            
            // Global scale
            _globalScale = EditorGUILayout.FloatField("Global Scale", _globalScale);
            EditorGUILayout.HelpBox("Global scale multiplies all spring stiffness values.", MessageType.None);
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws nested craton selection for rigid block constraints.
        /// </summary>
        void DrawNestedCratonSelection() {
            EditorGUILayout.LabelField("Nested Cratons (Rigid Blocks)", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // Find available craton features
            UpdateAvailableCratons();
            
            if (_availableCratons.Count == 0) {
                EditorGUILayout.HelpBox("No other craton features available to nest.", MessageType.Info);
            } else {
                EditorGUILayout.HelpBox("Select cratons to treat as rigid blocks (no internal deformation).", MessageType.None);
                
                _cratonListScrollPos = EditorGUILayout.BeginScrollView(_cratonListScrollPos, GUILayout.MaxHeight(100));
                
                foreach (var craton in _availableCratons) {
                    bool isSelected = _selectedCratonIds.Contains(craton.ID);
                    bool newSelected = EditorGUILayout.ToggleLeft(
                        $"{craton.Type}: {craton.ID.Substring(0, 8)}...", isSelected);
                    
                    if (newSelected != isSelected) {
                        if (newSelected) {
                            _selectedCratonIds.Add(craton.ID);
                            if (!_selectedFeature.NestedCratonIDs.Contains(craton.ID)) {
                                _selectedFeature.NestedCratonIDs.Add(craton.ID);
                            }
                        } else {
                            _selectedCratonIds.Remove(craton.ID);
                            _selectedFeature.NestedCratonIDs.Remove(craton.ID);
                        }
                        EditorUtility.SetDirty(FeaturesManager.Instance);
                    }
                }
                
                EditorGUILayout.EndScrollView();
            }
            
            EditorGUILayout.LabelField($"Selected: {_selectedCratonIds.Count} craton(s)");
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws analysis controls (Analyze button, etc.).
        /// </summary>
        void DrawAnalysisControls() {
            // Guard against null feature (can happen during code reload)
            if (_selectedFeature == null) return;
            
            EditorGUILayout.LabelField("Analysis", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // Check prerequisites
            bool hasForces = _selectedFeature.HasPointForces || _selectedFeature.HasTrenchForces || _selectedFeature.HasRotationalForces;
            
            if (!hasForces) {
                EditorGUILayout.HelpBox("Add at least one force (Point, Trench, or Rotational) to run stress analysis.", MessageType.Warning);
            }
            
            EditorGUI.BeginDisabledGroup(!hasForces);
            
            if (GUILayout.Button("Run Stress Analysis", GUILayout.Height(30))) {
                RunStressAnalysis();
            }
            
            EditorGUI.EndDisabledGroup();
            
            // Check both _hasStressResult and _stressResult (can be null after code reload)
            if (_hasStressResult && _stressResult != null) {
                EditorGUILayout.Space(5);
                
                if (_stressResult.Success) {
                    EditorGUILayout.LabelField("✓ Analysis completed successfully", EditorStyles.boldLabel);
                } else {
                    EditorGUILayout.LabelField("✗ Analysis failed", EditorStyles.boldLabel);
                    EditorGUILayout.HelpBox(_stressResult.ErrorMessage, MessageType.Error);
                }
            }
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws stress result statistics.
        /// </summary>
        void DrawStressResults() {
            if (_stressResult == null || !_stressResult.Success) return;
            
            EditorGUILayout.LabelField("Results", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // DOF info
            var dofMapper = new DOFMapper(); // Recreate to get counts (or cache from analysis)
            EditorGUILayout.LabelField($"Cells analyzed: {_stressResult.CellStress.Count}");
            EditorGUILayout.LabelField($"Craton blocks: {_stressResult.CratonRotations.Count}");
            
            EditorGUILayout.Space(3);
            
            // Stress statistics
            EditorGUILayout.LabelField($"Max Stress: {_stressResult.MaxStress:E3}");
            EditorGUILayout.LabelField($"Min Stress: {_stressResult.MinStress:E3}");
            EditorGUILayout.LabelField($"Max Displacement: {_stressResult.MaxDisplacement:E3}");
            
            EditorGUILayout.Space(3);
            
            // Compute additional statistics
            var (mean, stdDev, median) = StressPostprocessor.ComputeStatistics(_stressResult.CellStress);
            EditorGUILayout.LabelField($"Mean Stress: {mean:E3}");
            EditorGUILayout.LabelField($"Std Dev: {stdDev:E3}");
            EditorGUILayout.LabelField($"Median: {median:E3}");
            
            EditorGUILayout.EndVertical();
        }
        
        /// <summary>
        /// Draws visualization controls for stress results.
        /// </summary>
        void DrawVisualizationControls() {
            if (_stressResult == null || !_stressResult.Success) return;
            
            EditorGUILayout.LabelField("Visualization", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            
            // Stress type selection
            EditorGUI.BeginChangeCheck();
            _stressType = (StressPostprocessor.StressType)EditorGUILayout.EnumPopup("Stress Type", _stressType);
            if (EditorGUI.EndChangeCheck() && _isVisualizingStress) {
                UpdateStressVisualization();
            }
            
            // Color scheme selection
            EditorGUI.BeginChangeCheck();
            _colorScheme = (StressPostprocessor.ColorScheme)EditorGUILayout.EnumPopup("Color Scheme", _colorScheme);
            if (EditorGUI.EndChangeCheck() && _isVisualizingStress) {
                UpdateStressVisualization();
            }
            
            // Log scale toggle
            EditorGUI.BeginChangeCheck();
            _useLogScale = EditorGUILayout.Toggle("Use Log Scale", _useLogScale);
            if (EditorGUI.EndChangeCheck() && _isVisualizingStress) {
                UpdateStressVisualization();
            }
            
            // Show cratons as rigid
            EditorGUI.BeginChangeCheck();
            _showCratonsAsRigid = EditorGUILayout.Toggle("Highlight Cratons", _showCratonsAsRigid);
            if (EditorGUI.EndChangeCheck() && _isVisualizingStress) {
                UpdateStressVisualization();
            }
            
            EditorGUILayout.Space(5);
            
            // Visualization buttons
            EditorGUILayout.BeginHorizontal();
            
            if (_isVisualizingStress) {
                if (GUILayout.Button("Hide Stress", GUILayout.Height(25))) {
                    HideStressVisualization();
                }
            } else {
                if (GUILayout.Button("Show Stress", GUILayout.Height(25))) {
                    ShowStressVisualization();
                }
            }
            
            if (GUILayout.Button("Show Displacement", GUILayout.Height(25))) {
                ShowDisplacementVisualization();
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.EndVertical();
        }
        
        #endregion
        
        #region Stress Analysis Logic
        
        /// <summary>
        /// Runs the stress analysis on the selected feature.
        /// </summary>
        void RunStressAnalysis() {
            if (_selectedFeature == null) return;
            
            var planetSettings = PlanetSettings.GetInstance();
            int resolution = planetSettings.GetResolution();
            
            // Create cell collection for the feature
            var cellCollection = CellCollection.FromPolygon(resolution, _selectedFeature.SphericalPolygon);
            if (cellCollection == null || cellCollection.Set.Count == 0) {
                _stressResult = new QuasiStaticAnalysis.AnalysisResult {
                    Success = false,
                    ErrorMessage = "Failed to create cell collection from feature polygon."
                };
                _hasStressResult = true;
                return;
            }
            
            // Build nested craton cell sets
            Dictionary<string, HashSet<int>> nestedCratonCells = null;
            if (_selectedCratonIds.Count > 0) {
                nestedCratonCells = new Dictionary<string, HashSet<int>>();
                var featuresManager = FeaturesManager.Instance;
                
                foreach (string cratonId in _selectedCratonIds) {
                    var craton = featuresManager.GetFeature(cratonId);
                    if (craton == null) continue;
                    
                    var cratonCollection = CellCollection.FromPolygon(resolution, craton.SphericalPolygon);
                    if (cratonCollection != null && cratonCollection.Set.Count > 0) {
                        nestedCratonCells[cratonId] = cratonCollection.Set;
                    }
                }
            }
            
            // Run analysis
            var analysis = new QuasiStaticAnalysis();
            _stressResult = analysis.Analyze(_selectedFeature, cellCollection, nestedCratonCells, _globalScale);
            _hasStressResult = true;
            
            if (_stressResult.Success) {
                Debug.Log($"Stress analysis completed: {_stressResult.CellStress.Count} cells, " +
                         $"max stress = {_stressResult.MaxStress:E3}");
            } else {
                Debug.LogError($"Stress analysis failed: {_stressResult.ErrorMessage}");
            }
            
            Repaint();
        }
        
        /// <summary>
        /// Updates the list of available craton features.
        /// </summary>
        void UpdateAvailableCratons() {
            _availableCratons.Clear();
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            foreach (var feature in featuresManager.Features) {
                // Include cratons that are different from the selected feature
                if (feature.ID != _selectedFeature.ID && feature.Type == FeatureType.Craton) {
                    _availableCratons.Add(feature);
                }
            }
            
            // Sync selected IDs with feature's nested craton list
            _selectedCratonIds.Clear();
            if (_selectedFeature.HasNestedCratons) {
                foreach (string id in _selectedFeature.NestedCratonIDs) {
                    _selectedCratonIds.Add(id);
                }
            }
        }
        
        #endregion
        
        #region Stress Visualization
        
        /// <summary>
        /// Shows the stress visualization on the planet.
        /// </summary>
        void ShowStressVisualization() {
            if (!_hasStressResult || _stressResult == null || !_stressResult.Success) return;
            
            FindPlanetRenderer();
            if (_planetRenderer == null) return;
            
            UpdateStressVisualization();
            _isVisualizingStress = true;
        }
        
        /// <summary>
        /// Updates the stress visualization with current settings.
        /// Applies colors to both the planet mesh and the feature mesh.
        /// </summary>
        void UpdateStressVisualization() {
            if (!_hasStressResult || _stressResult == null || !_stressResult.Success) return;
            if (_planetRenderer == null) return;
            
            // Recompute stress scalars if needed
            var stresses = _stressType == StressPostprocessor.StressType.MaxPrincipal
                ? _stressResult.CellStress
                : StressPostprocessor.RecomputeStressScalars(_stressResult, _stressType);
            
            var (minStress, maxStress) = StressPostprocessor.GetStressRange(stresses);
            
            // Compute colors
            var stressColors = StressPostprocessor.ComputeStressColors(
                stresses, minStress, maxStress, _colorScheme, _useLogScale);
            
            // Get craton cells if highlighting
            HashSet<int> cratonCells = null;
            if (_showCratonsAsRigid && _stressResult.CratonRotations.Count > 0) {
                cratonCells = new HashSet<int>();
                foreach (var kvp in new DOFMapper().CellToCraton) {
                    cratonCells.Add(kvp.Key);
                }
            }
            
            // Create full color array
            var planetSettings = PlanetSettings.GetInstance();
            var dual = Builder.GetOrBuild(planetSettings.GetResolution());
            
            Color[] colors;
            if (cratonCells != null && cratonCells.Count > 0) {
                colors = StressPostprocessor.CreateCellColorArrayWithCratons(
                    dual.Cells.Length, stressColors, cratonCells,
                    new Color(0.2f, 0.2f, 0.2f, 0.5f), // Default color
                    new Color(0.5f, 0.5f, 0.5f, 1f));   // Craton color
            } else {
                colors = StressPostprocessor.CreateCellColorArray(
                    dual.Cells.Length, stressColors,
                    new Color(0.2f, 0.2f, 0.2f, 0.5f)); // Default color
            }
            
            _planetRenderer.UpdateCellColors(colors);
            
            // Also apply colors to the feature mesh
            ApplyCellColorsToSelectedFeatureMesh(stressColors);
            
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Shows displacement visualization.
        /// Applies colors to both the planet mesh and the feature mesh.
        /// </summary>
        void ShowDisplacementVisualization() {
            if (!_hasStressResult || _stressResult == null || !_stressResult.Success) return;
            
            FindPlanetRenderer();
            if (_planetRenderer == null) return;
            
            var displacementColors = StressPostprocessor.ComputeDisplacementColors(_stressResult, _colorScheme);
            
            var planetSettings = PlanetSettings.GetInstance();
            var dual = Builder.GetOrBuild(planetSettings.GetResolution());
            
            var colors = StressPostprocessor.CreateCellColorArray(
                dual.Cells.Length, displacementColors,
                new Color(0.2f, 0.2f, 0.2f, 0.5f));
            
            _planetRenderer.UpdateCellColors(colors);
            
            // Also apply colors to the feature mesh
            ApplyCellColorsToSelectedFeatureMesh(displacementColors);
            
            _isVisualizingStress = true;
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Hides the stress visualization and restores original colors.
        /// </summary>
        void HideStressVisualization() {
            if (_planetRenderer == null) return;
            
            // Reset to default colors on planet mesh
            var planetSettings = PlanetSettings.GetInstance();
            var colors = _planetRenderer.ComputeCellsColors(planetSettings.GetResolution(), null);
            _planetRenderer.UpdateCellColors(colors);
            
            // Also restore the feature mesh colors
            RestoreSelectedFeatureMeshColors();
            
            _isVisualizingStress = false;
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Finds the planet renderer in the scene.
        /// </summary>
        void FindPlanetRenderer() {
            if (_planetRenderer == null) {
                _planetRenderer = Object.FindFirstObjectByType<PlanetRenderer>();
            }
        }
        
        #endregion
    }
    
    #endregion
}
