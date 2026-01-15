using System.Collections.Generic;
using Basanos.Runtime.Features.Tectonics;
using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;
using Random = UnityEngine.Random;
using Basanos.Runtime.Features.Data;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Dedicated window for tectonics generation tools.
    /// Moved from FeatureToolsWindow.
    /// </summary>
    public class TectonicsToolsWindow : EditorWindow {
        
        #region Tectonics State
        
        private bool _tectonicsFoldout = true;
        private TectonicsGenConfig _tectonicsConfig;
        private TectonicsState _currentTectonicsState;
        private Dictionary<int, MaterialData> _currentTectonicsCellData;
        private bool _showTectonicsVisualization;
        private Vector2 _scrollPos;
        
        private enum TectonicsColorMode {
            Plates,
            CrustalType,
            OceanAge
        }
        private TectonicsColorMode _tectonicsColorMode = TectonicsColorMode.Plates;
        
        #endregion

        [MenuItem("Tools/Features/Tectonics Generator")]
        public static void ShowWindow() {
            var window = GetWindow<TectonicsToolsWindow>("Tectonics Gen");
            window.minSize = new Vector2(300, 400);
            window.Show();
        }

        void OnGUI() {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            
            // We can treat the foldout as a header or keep it as a foldout. 
            // Since it's a dedicated window, we'll keep the method but maybe default the foldout to open.
            DrawTectonicsSection();
            
            EditorGUILayout.EndScrollView();
        }
        
        #region Tectonics UI
        
        /// <summary>
        /// Draws the tectonics generation section.
        /// </summary>
        void DrawTectonicsSection() {
            // Optional: Remove foldout if it's the only thing, but keeping logic similar to original for now.
            _tectonicsFoldout = EditorGUILayout.Foldout(_tectonicsFoldout, "Tectonics Generation", true);
            if (!_tectonicsFoldout) return;
            
            EditorGUI.indentLevel++;
            
            // Config field
            _tectonicsConfig = (TectonicsGenConfig)EditorGUILayout.ObjectField(
                "Config", _tectonicsConfig, typeof(TectonicsGenConfig), false);
            
            if (_tectonicsConfig == null) {
                EditorGUILayout.HelpBox("Assign a TectonicsGenConfig to generate tectonics.", MessageType.Info);
                
                if (GUILayout.Button("Create New Config")) {
                    CreateNewTectonicsConfig();
                }
            } else {
                DrawConfigPreview();
                DrawGenerationControls();
            }
            
            if (_currentTectonicsState != null) {
                EditorGUILayout.Space(5);
                DrawTectonicsStateInfo();
                DrawVisualizationControls();
            }
            
            EditorGUI.indentLevel--;
        }
        
        /// <summary>
        /// Shows a preview of key config parameters.
        /// </summary>
        void DrawConfigPreview() {
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Config Preview", EditorStyles.boldLabel);
            
            EditorGUI.indentLevel++;
            using (new EditorGUI.DisabledScope(true)) {
                EditorGUILayout.IntField("Seed", _tectonicsConfig.Seed);
                EditorGUILayout.IntField("Cratons", _tectonicsConfig.CratonCount);
                EditorGUILayout.IntField("Plates", _tectonicsConfig.PlateCount);
                EditorGUILayout.FloatField("Land Fraction", _tectonicsConfig.TargetLandFraction);
            }
            EditorGUI.indentLevel--;
        }
        
        /// <summary>
        /// Draws generation controls.
        /// </summary>
        void DrawGenerationControls() {
            EditorGUILayout.Space(5);
            
            EditorGUILayout.BeginHorizontal();
            
            if (GUILayout.Button("Generate Tectonics", GUILayout.Height(25))) {
                GenerateTectonics();
            }
            
            if (GUILayout.Button("Randomize Seed", GUILayout.Width(100))) {
                Undo.RecordObject(_tectonicsConfig, "Randomize Seed");
                _tectonicsConfig.Seed = Random.Range(0, int.MaxValue);
                EditorUtility.SetDirty(_tectonicsConfig);
            }
            
            EditorGUILayout.EndHorizontal();
        }
        
        /// <summary>
        /// Displays statistics about the current tectonics state.
        /// </summary>
        void DrawTectonicsStateInfo() {
            EditorGUILayout.LabelField("Current State", EditorStyles.boldLabel);
            
            EditorGUI.indentLevel++;
            using (new EditorGUI.DisabledScope(true)) {
                EditorGUILayout.IntField("Seed", _currentTectonicsState.Seed);
                EditorGUILayout.IntField("Total Cells", _currentTectonicsState.CellCount);
                EditorGUILayout.IntField("Plates", _currentTectonicsState.Plates.Count);
                EditorGUILayout.Space(2);
                EditorGUILayout.IntField("Craton Cells", _currentTectonicsState.CratonCellCount);
                EditorGUILayout.IntField("Continental Cells", _currentTectonicsState.ContinentalCellCount);
                EditorGUILayout.IntField("Oceanic Cells", _currentTectonicsState.OceanicCellCount);
                EditorGUILayout.Space(2);
                EditorGUILayout.IntField("Ridge Boundaries", _currentTectonicsState.RidgeCount);
                EditorGUILayout.IntField("Subduction Boundaries", _currentTectonicsState.SubductionCount);
                EditorGUILayout.IntField("Collision Boundaries", _currentTectonicsState.CollisionCount);
                EditorGUILayout.IntField("Transform Boundaries", _currentTectonicsState.TransformCount);
            }
            EditorGUI.indentLevel--;
        }
        
        /// <summary>
        /// Draws visualization mode controls.
        /// </summary>
        void DrawVisualizationControls() {
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Visualization", EditorStyles.boldLabel);
            
            EditorGUI.indentLevel++;
            
            _showTectonicsVisualization = EditorGUILayout.Toggle("Show Visualization", _showTectonicsVisualization);
            
            if (_showTectonicsVisualization) {
                _tectonicsColorMode = (TectonicsColorMode)EditorGUILayout.EnumPopup("Color Mode", _tectonicsColorMode);
                
                if (GUILayout.Button("Apply Colors to Mesh")) {
                    ApplyTectonicsColors();
                }
            }
            
            EditorGUI.indentLevel--;
        }
        
        #endregion
        
        #region Generation
        
        /// <summary>
        /// Generates tectonics using current config.
        /// </summary>
        void GenerateTectonics() {
            if (_tectonicsConfig == null) {
                Debug.LogError("TectonicsGenConfig is not assigned.");
                return;
            }
            
            // Get or build the dual grid
            var dual = Builder.GetOrBuild(_tectonicsConfig.Resolution);
            if (dual == null) {
                Debug.LogError($"Failed to build dual grid at resolution {_tectonicsConfig.Resolution}");
                return;
            }
            
            // Generate using the overload that returns cell data (for preview without persisting)
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            (_currentTectonicsState, _currentTectonicsCellData) = TectonicsGenerator.Generate(dual, _tectonicsConfig);
            stopwatch.Stop();
            
            Debug.Log($"Tectonics generated in {stopwatch.ElapsedMilliseconds}ms: " +
                      $"{_currentTectonicsState.Plates.Count} plates, " +
                      $"{_currentTectonicsState.ContinentalCellCount} continental cells, " +
                      $"{_currentTectonicsState.OceanicCellCount} oceanic cells");
            
            // Auto-apply visualization
            if (_showTectonicsVisualization) {
                ApplyTectonicsColors();
            }
            
            Repaint();
        }
        
        /// <summary>
        /// Creates a new TectonicsGenConfig asset.
        /// </summary>
        void CreateNewTectonicsConfig() {
            var path = EditorUtility.SaveFilePanelInProject(
                "Create Tectonics Config",
                "TectonicsGenConfig",
                "asset",
                "Choose where to save the tectonics configuration.");
            
            if (string.IsNullOrEmpty(path)) return;
            
            var config = ScriptableObject.CreateInstance<TectonicsGenConfig>();
            AssetDatabase.CreateAsset(config, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            
            _tectonicsConfig = config;
            EditorGUIUtility.PingObject(config);
        }
        
        /// <summary>
        /// Applies tectonics colors to the mesh visualization.
        /// </summary>
        void ApplyTectonicsColors() {
            if (_currentTectonicsState == null) {
                Debug.LogWarning("No tectonics state to visualize.");
                return;
            }
            
            Color[] colors = _tectonicsColorMode switch {
                TectonicsColorMode.Plates => TectonicsVisualization.BuildPlateColorArray(_currentTectonicsState),
                TectonicsColorMode.CrustalType => TectonicsVisualization.BuildCrustTypeColorArray(_currentTectonicsCellData),
                TectonicsColorMode.OceanAge => TectonicsVisualization.BuildOceanAgeColorArray(_currentTectonicsCellData),
                _ => TectonicsVisualization.BuildPlateColorArray(_currentTectonicsState)
            };
            
            // Apply colors to FeaturesManager if available
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager != null) {
                // Store colors for visualization - the actual application depends on your mesh system
                Debug.Log($"Generated {colors.Length} cell colors for {_tectonicsColorMode} mode.");
                
                // TODO: Integrate with existing mesh coloring system
                // This could involve:
                // - Setting custom cell colors on PlanetMeshSettings
                // - Creating temporary FeatureObjects for visualization
                // - Using the overlay visualization system
            }
        }
        
        #endregion
    }
}
