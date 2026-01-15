using UnityEditor;
using UnityEngine;
using System.IO;
using System.Collections.Generic;
using Basanos.Runtime.Planet;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Features.Tectonics;
using Basanos.Runtime.Planet.Generation;
using Basanos.Utilities.Mathematics;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Planet;
using Unity.Mathematics;

namespace Basanos.Editor {
    /// <summary>
    /// Editor window for planet settings, timeline, and mesh generation.
    /// Consolidates planet configuration, geological timeline, and visualization controls.
    /// </summary>
    public class PlanetSettingsWindow : EditorWindow {
        #region Fields
        public const string PLANET_SETTINGS_PATH = "Assets/Settings/PlanetSettings.asset";
        public const string MESH_SETTINGS_PATH = "Assets/Settings/PlanetMeshSettings.asset";
        public const string PLANET_DATA_PATH = "Assets/Settings/PlanetData.asset";
        public const string MESH_PATH = "Assets/Generated/Planet/Icosphere.asset";
        public const string MATERIAL_PATH = "Assets/Generated/Planet/DefaultPlanet.mat";

        PlanetSettings _planetSettings;
        PlanetMeshSettings _meshSettings;
        SerializedObject _serializedMeshSettings;
        SerializedObject _serializedPlanetSettings;
        bool _planetPropertiesFoldout = true;
        bool _meshGenerationFoldout = true;
        Mesh _generatedMesh;
        Vector2 _scrollPos;

        // Planet Data fields
        PlanetDataStore _currentDataStore;
        bool _planetDataFoldout = true;
        int _templateResolution = 3;
        float _oceanicRatio = 0.7f;
        string _csvFilePath = "";
        
        // Supercontinent Generation Config
        bool _supercontinentConfigFoldout = false;
        SupercontinentConfig _supercontinentConfig = SupercontinentConfig.Default;
        bool _useFixedSeed = false;
        int _fixedSeed = 0;
        #endregion

        #region Menu
        [MenuItem("Tools/Planet/Planet Settings")]
        static void OpenWindow() {
            var window = GetWindow<PlanetSettingsWindow>("Planet Settings");
            window.minSize = new Vector2(350, 500);
            window.Show();
        }
        #endregion

        #region Unity
        void OnEnable() {
            LoadOrCreateSettings();
            LoadOrCreateDataStore();
            if (_generatedMesh == null) _generatedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);
        }

        void OnGUI() {
            if (_planetSettings == null || _meshSettings == null) {
                LoadOrCreateSettings();
                if (_planetSettings == null || _meshSettings == null) {
                    EditorGUILayout.HelpBox("Failed to load settings. Settings assets may have been deleted.", MessageType.Error);
                    if (GUILayout.Button("Recreate Settings Assets")) LoadOrCreateSettings();
                    return;
                }
            }

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Planet Settings", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            DrawPlanetPropertiesSection();
            DrawMeshGenerationSection();
            DrawPlanetDataSection();

            EditorGUILayout.EndScrollView();
        }
        #endregion

        #region GUI
        /// <summary>
        /// Draws the planet properties section (radius and timeline).
        /// </summary>
        void DrawPlanetPropertiesSection() {
            _planetPropertiesFoldout = EditorGUILayout.Foldout(_planetPropertiesFoldout, "Planet Properties", true, EditorStyles.foldoutHeader);
            if (!_planetPropertiesFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            _serializedPlanetSettings.Update();

            // Planet Radius
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_serializedPlanetSettings.FindProperty("Radius"), new GUIContent("Planet Radius"));
            if (EditorGUI.EndChangeCheck()) {
                _serializedPlanetSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(_planetSettings);
                AssetDatabase.SaveAssets();
                if (_meshSettings.AutoRegenerateMesh) RegenerateMesh();
            }

            EditorGUILayout.Space(5);

            // Timeline
            var timeline = Timeline.Instance;
            if (timeline == null) {
                EditorGUILayout.HelpBox("Timeline not found in scene. Features system requires Timeline.", MessageType.Info);
                if (GUILayout.Button("Create Timeline")) {
                    var go = new GameObject("Timeline");
                    go.AddComponent<Timeline>();
                    Undo.RegisterCreatedObjectUndo(go, "Create Timeline");
                }
            } else {
                EditorGUI.BeginChangeCheck();
                double newTime = EditorGUILayout.DoubleField("Timeline (Ma)", timeline.CurrentTime);
                if (EditorGUI.EndChangeCheck()) {
                    timeline.CurrentTime = newTime;
                    SceneView.RepaintAll();
                }
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// Draws the mesh generation section.
        /// </summary>
        void DrawMeshGenerationSection() {
            _meshGenerationFoldout = EditorGUILayout.Foldout(_meshGenerationFoldout, "Mesh Generation", true, EditorStyles.foldoutHeader);
            if (!_meshGenerationFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            _serializedMeshSettings.Update();
            _serializedPlanetSettings.Update();

            bool settingsChanged = false;

            var gridModeProp = _serializedPlanetSettings.FindProperty("GridMode");
            var resolutionProp = _serializedPlanetSettings.FindProperty("Resolution");
            var planetMaterialProp = _serializedPlanetSettings.FindProperty("PlanetMaterial");
            var centralMeridianProp = _serializedPlanetSettings.FindProperty("CentralMeridianOffset");
            var displayProp = _serializedPlanetSettings.FindProperty("Display");
            var colorModeProp = _serializedPlanetSettings.FindProperty("ColorMode");

            // Visualization Mode
            EditorGUI.BeginChangeCheck();
            var previousGridMode = (PlanetMeshSettings.GridMode)gridModeProp.enumValueIndex;
            EditorGUILayout.PropertyField(gridModeProp, new GUIContent("Visualization Mode"));
            bool gridModeChanged = EditorGUI.EndChangeCheck();
            if (gridModeChanged) settingsChanged = true;

            // Resolution
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(resolutionProp);
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Material
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(planetMaterialProp);
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Central Meridian Offset (only for Mollweide)
            if (gridModeProp.enumValueIndex == (int)PlanetMeshSettings.GridMode.Mollweide) {
                EditorGUILayout.HelpBox("Mollweide mode creates a 2D flat map projection.", MessageType.Info);
                
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(centralMeridianProp, new GUIContent("Central Meridian Offset"));
                if (EditorGUI.EndChangeCheck()) settingsChanged = true;
            }

            // Display Mode
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(displayProp);
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Cell Color Mode
            EditorGUI.BeginChangeCheck();
            var previousColorMode = (PlanetMeshSettings.CellColorMode)colorModeProp.enumValueIndex;
            EditorGUILayout.PropertyField(colorModeProp, new GUIContent("Cell Color Mode"));
            bool colorModeChanged = EditorGUI.EndChangeCheck();
            if (colorModeChanged) settingsChanged = true;

            // Color Legend
            DrawColorLegend((PlanetMeshSettings.CellColorMode)colorModeProp.enumValueIndex);

            EditorGUILayout.Space(5);

            // Auto-Regenerate Mesh
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_serializedMeshSettings.FindProperty("AutoRegenerateMesh"), new GUIContent("Auto-Regenerate Mesh"));
            if (EditorGUI.EndChangeCheck()) {
                _serializedMeshSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(_meshSettings);
                AssetDatabase.SaveAssets();
            }

            // Apply changes and auto-regenerate if enabled
            if (settingsChanged) {
                _serializedPlanetSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(_planetSettings);
                SyncMeshSettingsFromPlanet();
                AssetDatabase.SaveAssets();
                
                if (_meshSettings.AutoRegenerateMesh) RegenerateMesh();
                
                // Notify listeners of projection change
                if (gridModeChanged) {
                    var newGridMode = (PlanetMeshSettings.GridMode)gridModeProp.enumValueIndex;
                    PlanetSettings.NotifyProjectionChanged(newGridMode);
                }
                
                // Notify listeners of color mode change
                if (colorModeChanged) {
                    var newColorMode = (PlanetMeshSettings.CellColorMode)colorModeProp.enumValueIndex;
                    Debug.Log($"PlanetSettingsWindow: Color mode changed to {newColorMode}, updating FeatureObjects...");
                    PlanetSettings.NotifyColorModeChanged(newColorMode);
                    
                    // In edit mode, directly update all FeatureObjects that use planet settings
                    UpdateFeatureObjectsColorMode();
                }
            }

            EditorGUILayout.Space(5);

            // Manual Generate & Place button (only when auto-regenerate is off)
            if (!_meshSettings.AutoRegenerateMesh) {
                if (GUILayout.Button("Generate & Place Mesh", GUILayout.Height(30))) RegenerateMesh();
            }

            if (GUILayout.Button("Redraw Mesh (reapply colors)", GUILayout.Height(24))) RedrawMesh();

            EditorGUILayout.Space(5);

            // Info section
            if (_generatedMesh != null) {
                EditorGUILayout.HelpBox($"Generated mesh: {_generatedMesh.vertexCount} vertices, {_generatedMesh.triangles.Length / 3} triangles", MessageType.Info);
            }

            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// Draws the planet data management section.
        /// </summary>
        void DrawPlanetDataSection() {
            _planetDataFoldout = EditorGUILayout.Foldout(_planetDataFoldout, "Planet Data", true, EditorStyles.foldoutHeader);
            if (!_planetDataFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            // Data Store Asset Field
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            _currentDataStore = (PlanetDataStore)EditorGUILayout.ObjectField(
                "Data Store", _currentDataStore, typeof(PlanetDataStore), false);
            if (EditorGUI.EndChangeCheck() && _currentDataStore != null) {
                ReloadDataToProvider();
            }

            if (GUILayout.Button("Create New", GUILayout.Width(80))) {
                CreateNewDataStore();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            // Data Information Panel
            if (_currentDataStore != null) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("Data Store Info", EditorStyles.boldLabel);
                EditorGUI.indentLevel++;
                EditorGUILayout.LabelField("Resolution:", _currentDataStore.DataResolution.ToString());
                EditorGUILayout.LabelField("Cell Count:", _currentDataStore.CellCount.ToString());
                EditorGUILayout.LabelField("Has Data:", _currentDataStore.HasData ? "Yes" : "No");
                if (!string.IsNullOrEmpty(_csvFilePath)) {
                    EditorGUILayout.LabelField("Last CSV:", Path.GetFileName(_csvFilePath));
                    EditorGUILayout.LabelField("", _csvFilePath, EditorStyles.miniLabel);
                }
                EditorGUI.indentLevel--;
                EditorGUILayout.EndVertical();
            } else {
                EditorGUILayout.HelpBox("No data store loaded. Create a new one or assign an existing asset.", MessageType.Info);
            }

            EditorGUILayout.Space(10);

            // CSV Operations
            EditorGUILayout.LabelField("CSV Operations", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Load from CSV", GUILayout.Height(24))) {
                LoadDataFromCSV();
            }
            EditorGUI.BeginDisabledGroup(_currentDataStore == null || !_currentDataStore.HasData);
            if (GUILayout.Button("Save to CSV", GUILayout.Height(24))) {
                SaveDataToCSV();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            // Template Export
            EditorGUILayout.LabelField("Export Template", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Resolution:", GUILayout.Width(70));
            _templateResolution = EditorGUILayout.IntSlider(_templateResolution, 0, 10);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Export Blank Template", GUILayout.Height(24))) {
                ExportDataTemplate();
            }
            if (GUILayout.Button("Export Randomized", GUILayout.Height(24))) {
                ExportRandomizedTemplate();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Oceanic Ratio:", GUILayout.Width(90));
            _oceanicRatio = EditorGUILayout.Slider(_oceanicRatio, 0f, 1f);
            EditorGUILayout.EndHorizontal();
            
            // Supercontinent Generation Config Section
            DrawSupercontinentConfigSection();

            EditorGUILayout.Space(10);

            // Runtime Controls
            EditorGUILayout.LabelField("Runtime Controls", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(_currentDataStore == null);
            if (GUILayout.Button("Reload to Provider", GUILayout.Height(24))) {
                ReloadDataToProvider();
            }
            if (GUILayout.Button("Clear Data", GUILayout.Height(24))) {
                ClearData();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(_currentDataStore == null);
            if (GUILayout.Button("Reset Data", GUILayout.Height(24))) {
                ResetPlanetData();
            }
            if (GUILayout.Button("Randomize", GUILayout.Height(24))) {
                RandomizePlanetData();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button("Validate CSV File...", GUILayout.Height(24))) {
                ValidateCSVFile();
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// Draws a color legend for the current cell color mode.
        /// </summary>
        void DrawColorLegend(PlanetMeshSettings.CellColorMode colorMode) {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Color Legend", EditorStyles.miniLabel);

            switch (colorMode) {
                case PlanetMeshSettings.CellColorMode.CrustType:
                    DrawLegendEntry(new Color(0.2f, 0.4f, 0.8f), "Oceanic");
                    DrawLegendEntry(new Color(0.6f, 0.5f, 0.3f), "Continental");
                    DrawLegendEntry(new Color(0.8f, 0.2f, 0.2f), "Craton");
                    break;

                case PlanetMeshSettings.CellColorMode.Basement:
                    DrawLegendEntry(new Color(0.2f, 0.4f, 0.8f), "Oceanic");
                    DrawLegendEntry(new Color(0.6f, 0.4f, 0.2f), "Continental");
                    break;

                case PlanetMeshSettings.CellColorMode.ContinentalKind:
                    DrawLegendEntry(new Color(0.2f, 0.4f, 0.8f), "Oceanic");
                    DrawLegendEntry(new Color(0.6f, 0.5f, 0.3f), "Generic");
                    DrawLegendEntry(new Color(0.8f, 0.2f, 0.2f), "Craton");
                    DrawLegendEntry(new Color(0.9f, 0.6f, 0.2f), "Orogen");
                    break;

                case PlanetMeshSettings.CellColorMode.Thickness:
                case PlanetMeshSettings.CellColorMode.LithosphereThickness:
                case PlanetMeshSettings.CellColorMode.RigidUpperMantleThickness:
                    DrawGradientLegend(new Color(0.95f, 0.85f, 0.2f), new Color(0.6f, 0.2f, 0.8f), "Thin", "Thick");
                    break;

                case PlanetMeshSettings.CellColorMode.TensileStrength:
                    DrawGradientLegend(new Color(0.3f, 0.8f, 0.3f), new Color(0.9f, 0.2f, 0.2f), "Weak", "Strong");
                    break;

                case PlanetMeshSettings.CellColorMode.Cohesion:
                    DrawGradientLegend(new Color(0.2f, 0.8f, 0.8f), new Color(0.8f, 0.2f, 0.8f), "Weak", "Strong");
                    break;

                case PlanetMeshSettings.CellColorMode.OceanicAge:
                    DrawGradientLegend(new Color(0.9f, 0.2f, 0.1f), new Color(0.1f, 0.3f, 0.8f), "Young (hot)", "Old (cold)");
                    break;

                case PlanetMeshSettings.CellColorMode.SedimentThickness:
                    DrawGradientLegend(new Color(0.9f, 0.85f, 0.7f), new Color(0.4f, 0.3f, 0.15f), "None", "Thick");
                    break;

                case PlanetMeshSettings.CellColorMode.CompressYield:
                    DrawGradientLegend(new Color(0.6f, 0.8f, 1.0f), new Color(0.1f, 0.2f, 0.6f), "Weak", "Strong");
                    break;

                case PlanetMeshSettings.CellColorMode.FrictionCoeff:
                    DrawGradientLegend(new Color(0.95f, 0.9f, 0.3f), new Color(0.5f, 0.3f, 0.1f), "Low", "High");
                    break;

                case PlanetMeshSettings.CellColorMode.Stiffness:
                case PlanetMeshSettings.CellColorMode.NormalStiffness:
                case PlanetMeshSettings.CellColorMode.TangentialStiffness:
                    DrawGradientLegend(Color.blue, Color.red, "Low", "High");
                    break;

                case PlanetMeshSettings.CellColorMode.Features:
                    DrawLegendEntry(new Color(0.85f, 0.85f, 0.85f), "No Feature");
                    EditorGUILayout.LabelField("  + Feature colors", EditorStyles.miniLabel);
                    break;

                case PlanetMeshSettings.CellColorMode.CellIndex:
                    EditorGUILayout.LabelField("  Rainbow by cell index", EditorStyles.miniLabel);
                    break;

                case PlanetMeshSettings.CellColorMode.Plate:
                    EditorGUILayout.LabelField("  Colors from plate features", EditorStyles.miniLabel);
                    break;

                default:
                    EditorGUILayout.LabelField("  (mode-specific coloring)", EditorStyles.miniLabel);
                    break;
            }

            EditorGUILayout.EndVertical();
        }

        /// <summary>
        /// Draws a single color legend entry with a color swatch and label.
        /// </summary>
        void DrawLegendEntry(Color color, string label) {
            EditorGUILayout.BeginHorizontal(GUILayout.Height(16));
            GUILayout.Space(4);
            
            // Get rect that matches line height
            Rect lineRect = GUILayoutUtility.GetRect(16, 14, GUILayout.Width(16), GUILayout.Height(14));
            // Center the color swatch vertically
            Rect colorRect = new Rect(lineRect.x, lineRect.y + 1, 14, 12);
            
            EditorGUI.DrawRect(colorRect, color);
            // Border
            EditorGUI.DrawRect(new Rect(colorRect.x, colorRect.y, colorRect.width, 1), Color.black);
            EditorGUI.DrawRect(new Rect(colorRect.x, colorRect.yMax - 1, colorRect.width, 1), Color.black);
            EditorGUI.DrawRect(new Rect(colorRect.x, colorRect.y, 1, colorRect.height), Color.black);
            EditorGUI.DrawRect(new Rect(colorRect.xMax - 1, colorRect.y, 1, colorRect.height), Color.black);
            
            GUILayout.Space(6);
            GUILayout.Label(label, EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>
        /// Draws a gradient legend with min/max labels.
        /// </summary>
        void DrawGradientLegend(Color minColor, Color maxColor, string minLabel, string maxLabel) {
            EditorGUILayout.BeginHorizontal(GUILayout.Height(16));
            GUILayout.Space(4);

            // Get rect that matches line height
            Rect lineRect = GUILayoutUtility.GetRect(80, 14, GUILayout.Width(80), GUILayout.Height(14));
            Rect gradientRect = new Rect(lineRect.x, lineRect.y + 1, 80, 12);
            
            // Draw gradient bar
            for (int i = 0; i < (int)gradientRect.width; i++) {
                float t = i / gradientRect.width;
                Color c = Color.Lerp(minColor, maxColor, t);
                EditorGUI.DrawRect(new Rect(gradientRect.x + i, gradientRect.y, 1, gradientRect.height), c);
            }
            // Border
            EditorGUI.DrawRect(new Rect(gradientRect.x, gradientRect.y, gradientRect.width, 1), Color.black);
            EditorGUI.DrawRect(new Rect(gradientRect.x, gradientRect.yMax - 1, gradientRect.width, 1), Color.black);
            EditorGUI.DrawRect(new Rect(gradientRect.x, gradientRect.y, 1, gradientRect.height), Color.black);
            EditorGUI.DrawRect(new Rect(gradientRect.xMax - 1, gradientRect.y, 1, gradientRect.height), Color.black);

            GUILayout.Space(6);
            GUILayout.Label($"{minLabel} → {maxLabel}", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }
        #endregion

        #region Settings
        /// <summary>
        /// Loads existing settings or creates new assets if none exist.
        /// </summary>
        void LoadOrCreateSettings() {
            // Load or create PlanetSettings
            _planetSettings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(PLANET_SETTINGS_PATH);
            if (_planetSettings == null) {
                _planetSettings = CreateInstance<PlanetSettings>();
                EnsureDirectoryExists(PLANET_SETTINGS_PATH);
                AssetDatabase.CreateAsset(_planetSettings, PLANET_SETTINGS_PATH);
                AssetDatabase.SaveAssets();
                Debug.Log($"Created new PlanetSettings at {PLANET_SETTINGS_PATH}");
            }
            _serializedPlanetSettings = new SerializedObject(_planetSettings);

            // Load or create PlanetMeshSettings
            _meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(MESH_SETTINGS_PATH);
            if (_meshSettings == null) {
                _meshSettings = CreateInstance<PlanetMeshSettings>();
                _meshSettings.PlanetSettings = _planetSettings;
                EnsureDirectoryExists(MESH_SETTINGS_PATH);
                AssetDatabase.CreateAsset(_meshSettings, MESH_SETTINGS_PATH);
                AssetDatabase.SaveAssets();
                Debug.Log($"Created new PlanetMeshSettings at {MESH_SETTINGS_PATH}");
            }

            // Keep linkage and mirror core values for systems still reading PlanetMeshSettings.
            if (_meshSettings.PlanetSettings != _planetSettings) {
                _meshSettings.PlanetSettings = _planetSettings;
                EditorUtility.SetDirty(_meshSettings);
            }
            SyncMeshSettingsFromPlanet();

            _serializedMeshSettings = new SerializedObject(_meshSettings);
        }
        #endregion

        #region Mesh Generation
        /// <summary>
        /// Regenerates the mesh and places it in the scene.
        /// Combines GenerateIcosphere and PlacePlanetInScene functionality.
        /// </summary>
        void RegenerateMesh() {
            if (_meshSettings == null || _planetSettings == null) {
                Debug.LogError("Mesh or planet settings not loaded.");
                return;
            }

            SyncMeshSettingsFromPlanet();

            float radius = _planetSettings.GetRadius();
            int resolution = _planetSettings.GetResolution();
            var mode = _planetSettings.GetGridMode();
            float centralMeridianOffset = _planetSettings.GetCentralMeridianOffset();

            // Generate mesh based on grid mode
            int[] cellIndices = null;
            
            if (mode == PlanetMeshSettings.GridMode.Triangular)
                _generatedMesh = TriangularMeshBuilder.BuildTriangularMesh(radius, resolution);
            else if (mode == PlanetMeshSettings.GridMode.Hexagonal)
                _generatedMesh = HexagonalMeshBuilder.BuildHexagonalMesh(radius, resolution, out cellIndices);
            else if (mode == PlanetMeshSettings.GridMode.Mollweide)
                _generatedMesh = MollweideProjectionMeshBuilder.BuildMollweideProjectionMesh(radius, resolution, centralMeridianOffset, out cellIndices);

            if (_generatedMesh == null) {
                Debug.LogError("Failed to generate mesh.");
                return;
            }

            // Save mesh
            EnsureDirectoryExists(MESH_PATH);
            var existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);
            if (existingMesh != null) {
                existingMesh.Clear();
                EditorUtility.CopySerialized(_generatedMesh, existingMesh);
                DestroyImmediate(_generatedMesh);
                _generatedMesh = existingMesh;
            } else {
                AssetDatabase.CreateAsset(_generatedMesh, MESH_PATH);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string gridType = mode switch {
                PlanetMeshSettings.GridMode.Triangular => "triangular",
                PlanetMeshSettings.GridMode.Hexagonal => "hexagonal",
                PlanetMeshSettings.GridMode.Mollweide => "Mollweide projection",
                _ => "unknown"
            };
            Debug.Log($"Generated {gridType} mesh: {_generatedMesh.vertexCount} vertices, {_generatedMesh.triangles.Length / 3} triangles");

            // Place in scene
            PlacePlanetInScene(cellIndices);
            
            Repaint();
        }

        /// <summary>
        /// Rebuilds buffers and reapplies colors without forcing asset regeneration.
        /// </summary>
        void RedrawMesh() {
            if (_meshSettings == null || _planetSettings == null) {
                Debug.LogWarning("Mesh or planet settings not loaded.");
                return;
            }

            SyncMeshSettingsFromPlanet();

            _generatedMesh = BuildMesh(_planetSettings, _meshSettings, _generatedMesh, out int[] cellIndices);
            if (_generatedMesh != null) PlacePlanetInScene(cellIndices);
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Creates or updates the Planet GameObject in the current scene.
        /// </summary>
        void PlacePlanetInScene(int[] cellIndices) {
            if (_generatedMesh == null) _generatedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);

            ApplyMeshToScene(_generatedMesh, _planetSettings, _meshSettings, cellIndices);
        }

        /// <summary>
        /// Gets or creates the default URP/Lit material.
        /// </summary>
        public static Material GetOrCreateDefaultMaterial() {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
            if (mat != null) return mat;

            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.name = "DefaultPlanet";
            EnsureDirectoryExists(MATERIAL_PATH);
            AssetDatabase.CreateAsset(mat, MATERIAL_PATH);
            AssetDatabase.SaveAssets();
            Debug.Log($"Created default material at {MATERIAL_PATH}");
            return mat;
        }
        #endregion

        #region Helpers
        /// <summary>
        /// Mirrors PlanetSettings values into PlanetMeshSettings for legacy consumers.
        /// </summary>
        void SyncMeshSettingsFromPlanet() {
            if (_meshSettings == null || _planetSettings == null) return;

            _meshSettings.PlanetSettings = _planetSettings;
            _meshSettings.Mode = _planetSettings.GridMode;
            _meshSettings.Resolution = _planetSettings.Resolution;
            _meshSettings.CentralMeridianOffset = _planetSettings.CentralMeridianOffset;
            _meshSettings.PlanetMaterial = _planetSettings.PlanetMaterial;
            _meshSettings.Display = _planetSettings.Display;
            _meshSettings.ColorMode = _planetSettings.ColorMode;

            EditorUtility.SetDirty(_meshSettings);
        }
        
        /// <summary>
        /// Updates all FeatureObjects that use planet settings when color mode changes.
        /// This is needed because MonoBehaviour events don't fire in edit mode.
        /// </summary>
        void UpdateFeatureObjectsColorMode() {
            if (_planetSettings == null) return;
            
            var featureObjects = Object.FindObjectsByType<FeatureObject>(FindObjectsSortMode.None);
            int updatedCount = 0;
            
            foreach (var featureObject in featureObjects) {
                // Check if this feature uses planet settings via serialized property
                var serializedFeature = new SerializedObject(featureObject);
                var usePlanetSettingsProp = serializedFeature.FindProperty("_usePlanetSettings");
                
                if (usePlanetSettingsProp != null && usePlanetSettingsProp.boolValue) {
                    featureObject.UpdateVisualization(_planetSettings.Resolution, _planetSettings.Radius);
                    updatedCount++;
                }
            }
            
            if (updatedCount > 0) {
                Debug.Log($"PlanetSettingsWindow: Updated {updatedCount} FeatureObject(s) with new color mode.");
                SceneView.RepaintAll();
            }
        }

        /// <summary>
        /// Ensures the directory for the given asset path exists.
        /// </summary>
        static void EnsureDirectoryExists(string assetPath) {
            var directory = Path.GetDirectoryName(assetPath);
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
        }

        /// <summary>
        /// Builds a mesh for the given settings without touching assets on disk.
        /// </summary>
        public static Mesh BuildMesh(PlanetSettings planetSettings, PlanetMeshSettings meshSettings, Mesh fallbackMesh, out int[] cellIndices) {
            cellIndices = null;

            float radius = planetSettings.GetRadius();
            int resolution = planetSettings.GetResolution();
            var mode = planetSettings.GetGridMode();
            float centralMeridianOffset = planetSettings.GetCentralMeridianOffset();

            Mesh mesh = fallbackMesh != null ? fallbackMesh : AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);

            if (mode == PlanetMeshSettings.GridMode.Triangular)
                mesh = TriangularMeshBuilder.BuildTriangularMesh(radius, resolution);
            else if (mode == PlanetMeshSettings.GridMode.Hexagonal)
                mesh = HexagonalMeshBuilder.BuildHexagonalMesh(radius, resolution, out cellIndices);
            else if (mode == PlanetMeshSettings.GridMode.Mollweide)
                mesh = MollweideProjectionMeshBuilder.BuildMollweideProjectionMesh(radius, resolution, centralMeridianOffset, out cellIndices);

            return mesh;
        }

        /// <summary>
        /// Applies the mesh and reuploads colors to the scene's Planet renderer.
        /// </summary>
        public static void ApplyMeshToScene(Mesh mesh, PlanetSettings planetSettings, PlanetMeshSettings meshSettings, int[] cellIndices) {
            if (mesh == null || planetSettings == null || meshSettings == null) {
                Debug.LogWarning("Redraw failed: mesh or settings unavailable.");
                return;
            }

            var planetGO = GameObject.Find("Planet");
            if (planetGO == null) {
                planetGO = new GameObject("Planet");
                Undo.RegisterCreatedObjectUndo(planetGO, "Create Planet");
            }

            var renderer = planetGO.GetComponent<PlanetRenderer>();
            if (renderer == null) {
                renderer = planetGO.AddComponent<PlanetRenderer>();
                Undo.RegisterCreatedObjectUndo(renderer, "Add PlanetRenderer");
            }

            Material material = planetSettings.PlanetMaterial;
            if (material == null) material = GetOrCreateDefaultMaterial();

            renderer.ApplyMesh(mesh, material, cellIndices);

            // Get selected region from InteractionController if available
            HashSet<int> selectedRegion = null;
            var interactionController = Object.FindFirstObjectByType<InteractionController>();
            if (interactionController != null && interactionController.SelectedRegionCells.Count > 0) {
                selectedRegion = interactionController.SelectedRegionCells;
            }

            Color[] cellColors = renderer.ComputeCellsColors(meshSettings.Resolution, meshSettings.ColorMode, selectedRegion);
            renderer.UpdateCellColors(cellColors);

            Selection.activeGameObject = planetGO;

            Debug.Log($"Placed Planet in scene with mesh '{mesh.name}'.");
        }
        #endregion

        #region Planet Data
        /// <summary>
        /// Creates a new PlanetDataStore asset at the default path.
        /// </summary>
        void CreateNewDataStore() {
            string savePath = EditorUtility.SaveFilePanelInProject(
                "Create Planet Data Store",
                "PlanetData",
                "asset",
                "Choose a location for the new Planet Data Store",
                "Assets/Settings");

            if (string.IsNullOrEmpty(savePath)) return;

            _currentDataStore = CreateInstance<PlanetDataStore>();
            int resolution = _planetSettings != null ? _planetSettings.GetResolution() : 3;
            _currentDataStore.Initialize(resolution);

            EnsureDirectoryExists(savePath);
            AssetDatabase.CreateAsset(_currentDataStore, savePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            ReloadDataToProvider();
            Debug.Log($"Created new PlanetDataStore at {savePath} with resolution {resolution}");
        }

        /// <summary>
        /// Opens a file dialog and loads planet data from a CSV file.
        /// </summary>
        void LoadDataFromCSV() {
            string path = EditorUtility.OpenFilePanel(
                "Load Planet Data CSV",
                Application.dataPath,
                "csv");

            if (string.IsNullOrEmpty(path)) return;

            // Create or reuse data store
            if (_currentDataStore == null) {
                _currentDataStore = CreateInstance<PlanetDataStore>();
                EnsureDirectoryExists(PLANET_DATA_PATH);
                AssetDatabase.CreateAsset(_currentDataStore, PLANET_DATA_PATH);
            }

            var loadedStore = PlanetDataIO.LoadFromCSV(path, _currentDataStore);
            if (loadedStore != null) {
                _csvFilePath = path;
                EditorUtility.SetDirty(_currentDataStore);
                AssetDatabase.SaveAssets();
                ReloadDataToProvider();
                Debug.Log($"Loaded planet data from {path}");
            } else {
                EditorUtility.DisplayDialog("Load Failed", 
                    $"Failed to load planet data from:\n{path}\n\nCheck the console for details.", 
                    "OK");
            }
        }

        /// <summary>
        /// Opens a save dialog and exports planet data to a CSV file.
        /// </summary>
        void SaveDataToCSV() {
            if (_currentDataStore == null || !_currentDataStore.HasData) {
                EditorUtility.DisplayDialog("No Data", "No planet data to save.", "OK");
                return;
            }

            string defaultName = !string.IsNullOrEmpty(_csvFilePath) 
                ? Path.GetFileName(_csvFilePath) 
                : "PlanetData.csv";
            string defaultDir = !string.IsNullOrEmpty(_csvFilePath) 
                ? Path.GetDirectoryName(_csvFilePath) 
                : Application.dataPath;

            string path = EditorUtility.SaveFilePanel(
                "Save Planet Data CSV",
                defaultDir,
                defaultName,
                "csv");

            if (string.IsNullOrEmpty(path)) return;

            if (PlanetDataIO.SaveToCSV(_currentDataStore, path)) {
                _csvFilePath = path;
                Debug.Log($"Saved planet data to {path}");
            } else {
                EditorUtility.DisplayDialog("Save Failed", 
                    $"Failed to save planet data to:\n{path}\n\nCheck the console for details.", 
                    "OK");
            }
        }

        /// <summary>
        /// Exports a blank CSV template with default values at the specified resolution.
        /// </summary>
        void ExportDataTemplate() {
            string path = EditorUtility.SaveFilePanel(
                "Export Blank Template",
                Application.dataPath,
                $"PlanetTemplate_R{_templateResolution}.csv",
                "csv");

            if (string.IsNullOrEmpty(path)) return;

            if (PlanetDataIO.ExportTemplate(_templateResolution, path)) {
                EditorUtility.DisplayDialog("Template Exported", 
                    $"Blank template exported to:\n{path}", 
                    "OK");
            } else {
                EditorUtility.DisplayDialog("Export Failed", 
                    $"Failed to export template.\n\nCheck the console for details.", 
                    "OK");
            }
        }

        /// <summary>
        /// Exports a randomized CSV template for testing purposes.
        /// </summary>
        void ExportRandomizedTemplate() {
            string path = EditorUtility.SaveFilePanel(
                "Export Randomized Template",
                Application.dataPath,
                $"PlanetRandom_R{_templateResolution}.csv",
                "csv");

            if (string.IsNullOrEmpty(path)) return;

            if (PlanetDataIO.ExportRandomizedTemplate(_templateResolution, path, _oceanicRatio)) {
                EditorUtility.DisplayDialog("Template Exported", 
                    $"Randomized template (oceanic ratio: {_oceanicRatio:P0}) exported to:\n{path}", 
                    "OK");
            } else {
                EditorUtility.DisplayDialog("Export Failed", 
                    $"Failed to export template.\n\nCheck the console for details.", 
                    "OK");
            }
        }

        /// <summary>
        /// Reloads the current data store to the PlanetDataProvider singleton.
        /// </summary>
        void ReloadDataToProvider() {
            if (_currentDataStore == null) {
                Debug.LogWarning("No data store to reload.");
                return;
            }

            PlanetDataProvider.Instance.SetGlobalStore(_currentDataStore);
            Debug.Log($"Reloaded PlanetDataProvider with store (resolution: {_currentDataStore.DataResolution}, cells: {_currentDataStore.CellCount})");
        }

        /// <summary>
        /// Clears all data from the current data store after confirmation.
        /// </summary>
        void ClearData() {
            if (_currentDataStore == null) return;

            bool confirmed = EditorUtility.DisplayDialog(
                "Clear Data",
                $"Are you sure you want to clear all {_currentDataStore.CellCount} cells from the data store?\n\nThis cannot be undone.",
                "Clear",
                "Cancel");

            if (!confirmed) return;

            Undo.RecordObject(_currentDataStore, "Clear Planet Data");
            _currentDataStore.Clear();
            _csvFilePath = "";
            EditorUtility.SetDirty(_currentDataStore);
            AssetDatabase.SaveAssets();
            Debug.Log("Planet data cleared.");
        }

        /// <summary>
        /// Opens a file dialog and validates a CSV file without loading it.
        /// </summary>
        void ValidateCSVFile() {
            string path = EditorUtility.OpenFilePanel(
                "Validate Planet Data CSV",
                Application.dataPath,
                "csv");

            if (string.IsNullOrEmpty(path)) return;

            if (PlanetDataIO.ValidateCSV(path, out string errorMessage)) {
                EditorUtility.DisplayDialog("Validation Passed", 
                    $"CSV file is valid:\n{Path.GetFileName(path)}", 
                    "OK");
            } else {
                EditorUtility.DisplayDialog("Validation Failed", 
                    $"CSV file is invalid:\n{Path.GetFileName(path)}\n\nError: {errorMessage}", 
                    "OK");
            }
        }

        /// <summary>
        /// Loads the default data store if it exists.
        /// </summary>
        void LoadOrCreateDataStore() {
            if (_currentDataStore == null) {
                _currentDataStore = AssetDatabase.LoadAssetAtPath<PlanetDataStore>(PLANET_DATA_PATH);
            }

            if (_currentDataStore != null) {
                ReloadDataToProvider();
            }
        }

        /// <summary>
        /// Resets all planet data to default oceanic values.
        /// </summary>
        void ResetPlanetData() {
            if (_currentDataStore == null) return;

            bool confirmed = EditorUtility.DisplayDialog(
                "Reset Planet Data",
                $"Are you sure you want to reset all {_currentDataStore.CellCount} cells to default oceanic values?\n\nThis cannot be undone.",
                "Reset",
                "Cancel");

            if (!confirmed) return;

            Undo.RecordObject(_currentDataStore, "Reset Planet Data");

            int resolution = _currentDataStore.DataResolution;
            var dual = Builder.GetOrBuild(resolution);
            int cellCount = dual.Cells.Length;
            var defaultData = MaterialData.CreateDefault(CrustalBasementType.Oceanic);

            for (int i = 0; i < cellCount; i++)
                _currentDataStore.SetData(i, defaultData);

            EditorUtility.SetDirty(_currentDataStore);
            AssetDatabase.SaveAssets();
            ReloadDataToProvider();
            RedrawMesh();
            Debug.Log($"Reset {cellCount} cells to default oceanic values.");
        }

        /// <summary>
        /// Generates a supercontinent world using scientific data from TectonicReference.
        /// Clusters cratons near a random aggregation center with proper craton count and coverage.
        /// </summary>
        void RandomizePlanetData() {
            if (_currentDataStore == null) return;

            Undo.RecordObject(_currentDataStore, "Randomize Planet Data");

            int resolution = _currentDataStore.DataResolution;
            var dual = Builder.GetOrBuild(resolution);
            int seed = _useFixedSeed ? _fixedSeed : UnityEngine.Random.Range(int.MinValue, int.MaxValue);

            // Apply oceanic ratio to config
            var config = _supercontinentConfig;
            config.LandSurface = 1f - _oceanicRatio;
            config.Seed = (uint)seed;
            
            SupercontinentGenerator.Generate(dual, _currentDataStore, config);

            EditorUtility.SetDirty(_currentDataStore);
            AssetDatabase.SaveAssets();
            ReloadDataToProvider();
            RedrawMesh();
        }
        
        /// <summary>
        /// Draws the supercontinent generation configuration section.
        /// </summary>
        void DrawSupercontinentConfigSection() {
            _supercontinentConfigFoldout = EditorGUILayout.Foldout(_supercontinentConfigFoldout, "Supercontinent Config", true, EditorStyles.foldoutHeader);
            if (!_supercontinentConfigFoldout) return;
            
            EditorGUI.indentLevel++;
            EditorGUILayout.Space(3);
            
            // Seed control: checkbox, input, and random button on the same line
            EditorGUILayout.BeginHorizontal();
            _useFixedSeed = GUILayout.Toggle(_useFixedSeed, "Seed:", GUILayout.ExpandWidth(false));
            EditorGUI.BeginDisabledGroup(!_useFixedSeed);
            _fixedSeed = EditorGUILayout.IntField(_fixedSeed);
            if (GUILayout.Button("Random", GUILayout.Width(60))) {
                _fixedSeed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            
            _supercontinentConfig.ForceCenteredSupercontinent = EditorGUILayout.Toggle(
                new GUIContent("Force Centered", "Force cap center to north pole for reproducible results"),
                _supercontinentConfig.ForceCenteredSupercontinent);
            
            EditorGUILayout.Space(5);
            
            // Voronoi Parameters
            EditorGUILayout.LabelField("Voronoi Regions", EditorStyles.boldLabel);
            _supercontinentConfig.RegionSeedCount = EditorGUILayout.IntSlider(
                new GUIContent("Region Count", "Number of Voronoi regions. More = finer macro-shape. Range: 48-160"),
                _supercontinentConfig.RegionSeedCount, 5, 200);
            _supercontinentConfig.VoronoiWarpStrength = EditorGUILayout.Slider(
                new GUIContent("Warp Strength", "Domain warp for organic borders. Higher = more jagged. Range: 0.01-0.08"),
                _supercontinentConfig.VoronoiWarpStrength, 0f, 0.1f);
            _supercontinentConfig.VoronoiWarpFreq = EditorGUILayout.Slider(
                new GUIContent("Warp Frequency", "Warp noise frequency. Higher = smaller features. Range: 1-5"),
                _supercontinentConfig.VoronoiWarpFreq, 1f, 5f);
            
            EditorGUILayout.Space(5);
            
            // CA Smoothing
            EditorGUILayout.LabelField("CA Smoothing", EditorStyles.boldLabel);
            _supercontinentConfig.UseCellularAutomataSmoothing = EditorGUILayout.Toggle(
                new GUIContent("Use CA Smoothing", "Enable cellular automata smoothing for coastlines"),
                _supercontinentConfig.UseCellularAutomataSmoothing);
            EditorGUI.BeginDisabledGroup(!_supercontinentConfig.UseCellularAutomataSmoothing);
            _supercontinentConfig.CAIterations = EditorGUILayout.IntSlider(
                new GUIContent("Iterations", "Smoothing passes. More = smoother coastlines. Range: 3-8"),
                _supercontinentConfig.CAIterations, 0, 10);
            EditorGUI.EndDisabledGroup();
            
            EditorGUILayout.Space(5);
            
            // DLA Accretion
            EditorGUILayout.LabelField("DLA Accretion", EditorStyles.boldLabel);
            _supercontinentConfig.UseDiffusionLimitedAggregation = EditorGUILayout.Toggle(
                new GUIContent("Use DLA Accretion", "Enable diffusion-limited aggregation for coastline roughening"),
                _supercontinentConfig.UseDiffusionLimitedAggregation);
            EditorGUI.BeginDisabledGroup(!_supercontinentConfig.UseDiffusionLimitedAggregation);
            _supercontinentConfig.DLAWalkers = EditorGUILayout.IntSlider(
                new GUIContent("Walkers", "Random walkers for coastline roughening. More = rougher coast. Range: 1000-8000"),
                _supercontinentConfig.DLAWalkers, 0, 10000);
            _supercontinentConfig.DLAMaxSteps = EditorGUILayout.IntSlider(
                new GUIContent("Max Steps", "Maximum steps per walker. Range: 40-120"),
                _supercontinentConfig.DLAMaxSteps, 20, 200);
            _supercontinentConfig.DLABandRadius = EditorGUILayout.IntSlider(
                new GUIContent("Band Radius", "Ocean band width for DLA (cell hops). Range: 4-10"),
                _supercontinentConfig.DLABandRadius, 2, 15);
            _supercontinentConfig.DLAStickProbability = EditorGUILayout.Slider(
                new GUIContent("Stick Probability", "Chance to accrete on contact. Higher = more peninsulas. Range: 0.08-0.30"),
                _supercontinentConfig.DLAStickProbability, 0f, 0.5f);
            EditorGUI.EndDisabledGroup();
            
            EditorGUILayout.Space(5);
            
            // Fractal Coast
            EditorGUILayout.LabelField("Fractal Coast", EditorStyles.boldLabel);
            _supercontinentConfig.UseFractalCoast = EditorGUILayout.Toggle(
                new GUIContent("Use Fractal Coast", "Enable noise-based erosion for natural fractal coastlines"),
                _supercontinentConfig.UseFractalCoast);
            EditorGUI.BeginDisabledGroup(!_supercontinentConfig.UseFractalCoast);
            _supercontinentConfig.FractalCoastFreq = EditorGUILayout.Slider(
                new GUIContent("Frequency", "Noise frequency. Higher = smaller features. Range: 2-8"),
                _supercontinentConfig.FractalCoastFreq, 1f, 10f);
            _supercontinentConfig.FractalCoastThreshold = EditorGUILayout.Slider(
                new GUIContent("Threshold", "Erosion threshold. Higher = less erosion. Range: 0.1-0.5"),
                _supercontinentConfig.FractalCoastThreshold, 0.05f, 0.5f);
            EditorGUI.EndDisabledGroup();
            
            EditorGUILayout.Space(5);
            
            // Quota Correction
            EditorGUILayout.LabelField("Quota Correction", EditorStyles.boldLabel);
            
            // Calculate approximate cell area for tooltip
            int res = (int)_planetSettings.Resolution;
            int cellCount = 10 * (int)Mathf.Pow(4, res) + 2;
            const double EarthSurfaceAreaKm2 = 510.1e6;
            double approxCellArea = EarthSurfaceAreaKm2 / cellCount;
            
            _supercontinentConfig.MinimumInnerSeaArea = EditorGUILayout.Slider(
                new GUIContent("Minimum Inner Sea (km²)", $"Minimum size for inland seas. ~{approxCellArea:F0} km² per cell at current resolution."),
                _supercontinentConfig.MinimumInnerSeaArea, 0f, 1000000f);
            
            _supercontinentConfig.AdjustToQuota = EditorGUILayout.Toggle(
                new GUIContent("Adjust to Quota", "Final adjustment to match target land percentage exactly"),
                _supercontinentConfig.AdjustToQuota);
            
            EditorGUILayout.Space(5);
            
            // Craton Generation
            EditorGUILayout.LabelField("Craton Generation", EditorStyles.boldLabel);
            _supercontinentConfig.GenerateCratons = EditorGUILayout.Toggle(
                new GUIContent("Generate Cratons", "Place cratonic cores within the supercontinent"),
                _supercontinentConfig.GenerateCratons);
            EditorGUI.BeginDisabledGroup(!_supercontinentConfig.GenerateCratons);
            _supercontinentConfig.CratonCount = EditorGUILayout.IntSlider(
                new GUIContent("Craton Count", "Number of craton seeds to place. Range: 1-30"),
                _supercontinentConfig.CratonCount, 1, Mathf.CeilToInt(Tectonics.MajorCratonCount.Max * 1.5f));
            _supercontinentConfig.CratonCoverageTarget = EditorGUILayout.Slider(
                new GUIContent("Coverage Target", "Target fraction of land covered by cratons (~60% on Earth). Range: 0.1-0.9"),
                _supercontinentConfig.CratonCoverageTarget, 0.1f, 0.9f);
            _supercontinentConfig.CratonCoastMarginKm = EditorGUILayout.Slider(
                new GUIContent("Coast Margin (km)", "Minimum distance from coast for craton seeds. Range: 0-500"),
                _supercontinentConfig.CratonCoastMarginKm, 0f, 500f);
            _supercontinentConfig.CratonSeedJitter = EditorGUILayout.Slider(
                new GUIContent("Seed Jitter", "Irregularity in seed placement. 0 = uniform, 1 = random. Range: 0-1"),
                _supercontinentConfig.CratonSeedJitter, 0f, 1f);
            _supercontinentConfig.CratonSizeVariance = EditorGUILayout.Slider(
                new GUIContent("Size Variance", "Disparity in craton sizes. 0 = equal, 1 = high variance. Range: 0-1"),
                _supercontinentConfig.CratonSizeVariance, 0f, 1f);
            _supercontinentConfig.CratonSmoothIterations = EditorGUILayout.IntSlider(
                new GUIContent("Smooth Iterations", "Smoothing passes to fill holes and smooth edges. Range: 0-5"),
                _supercontinentConfig.CratonSmoothIterations, 0, 5);
            EditorGUI.EndDisabledGroup();
            
            // Reset to Defaults button
            if (GUILayout.Button("Reset to Defaults")) {
                _supercontinentConfig = SupercontinentConfig.Default;
            }
            
            EditorGUI.indentLevel--;
        }
        #endregion
    }

    #region Reload Hooks
    [InitializeOnLoad]
    static class PlanetMeshAutoRedraw {
        static PlanetMeshAutoRedraw() => EditorApplication.delayCall += Redraw;

        /// <summary>
        /// Schedules a redraw on the next editor update (and one frame later) to run after saves complete.
        /// </summary>
        public static void RedrawDeferred() => EditorApplication.delayCall += () => EditorApplication.delayCall += Redraw;

        public static void Redraw() {
            Debug.Log("Reloading assets...");

            var planetSettings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(PlanetSettingsWindow.PLANET_SETTINGS_PATH);
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(PlanetSettingsWindow.MESH_SETTINGS_PATH);
            if (planetSettings == null || meshSettings == null) return;

            int[] cellIndices;
            var mesh = PlanetSettingsWindow.BuildMesh(planetSettings, meshSettings, AssetDatabase.LoadAssetAtPath<Mesh>(PlanetSettingsWindow.MESH_PATH), out cellIndices);
            if (mesh == null) return;

            PlanetSettingsWindow.ApplyMeshToScene(mesh, planetSettings, meshSettings, cellIndices);
            SceneView.RepaintAll();
        }
    }

    class PlanetMeshAutoRedrawSaveHook : AssetModificationProcessor {
        static string[] OnWillSaveAssets(string[] paths) {
            Debug.Log("[OnWillSaveAssets]");

            PlanetMeshAutoRedraw.RedrawDeferred();
            return paths;
        }
    }

    /// <summary>
    /// Listens to selection and timeline changes and updates cell colors accordingly.
    /// </summary>
    [InitializeOnLoad]
    static class SelectionColorUpdater {
        static InteractionController _controller;
        static PlanetRenderer _renderer;
        static bool _timelineSubscribed;
        static bool _featuresSubscribed;

        static SelectionColorUpdater() {
            EditorApplication.delayCall += Initialize;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        static void OnPlayModeStateChanged(PlayModeStateChange state) {
            if (state == PlayModeStateChange.EnteredEditMode || state == PlayModeStateChange.EnteredPlayMode) {
                _timelineSubscribed = false;
                _featuresSubscribed = false;
                EditorApplication.delayCall += Initialize;
            }
        }

        static void Initialize() {
            // Unsubscribe from old controller if any
            if (_controller != null) {
                _controller.SelectedRegionChanged -= OnSelectionChanged;
            }

            // Find the InteractionController
            _controller = Object.FindFirstObjectByType<InteractionController>();
            if (_controller != null) {
                _controller.SelectedRegionChanged += OnSelectionChanged;
            }

            // Subscribe to timeline changes for feature color updates
            if (!_timelineSubscribed && Timeline.Instance != null) {
                Timeline.Instance.OnTimeChanged += OnTimelineChanged;
                _timelineSubscribed = true;
            }
            
            // Subscribe to feature removal events
            if (!_featuresSubscribed && FeaturesManager.Instance != null) {
                FeaturesManager.Instance.OnFeatureRemoved += OnFeatureRemoved;
                _featuresSubscribed = true;
            }
        }

        static void OnSelectionChanged(CellRegionSpec? spec, HashSet<int> cells, int anchorCell, Double3 anchorPosition) {
            UpdateCellColors(cells);
        }

        static void OnTimelineChanged(double newTime) {
            // Invalidate feature color cache when timeline changes
            CellColor.InvalidateFeatureColorCache();
            
            // Update colors with current selection
            HashSet<int> selectedCells = null;
            if (_controller != null && _controller.SelectedRegionCells.Count > 0) {
                selectedCells = _controller.SelectedRegionCells;
            }
            UpdateCellColors(selectedCells);
        }
        
        static void OnFeatureRemoved(string featureID) {
            // Invalidate feature color cache when a feature is removed
            CellColor.InvalidateFeatureColorCache();
            
            // Update colors with current selection
            HashSet<int> selectedCells = null;
            if (_controller != null && _controller.SelectedRegionCells.Count > 0) {
                selectedCells = _controller.SelectedRegionCells;
            }
            UpdateCellColors(selectedCells);
        }

        static void UpdateCellColors(HashSet<int> selectedCells) {
            // Find the PlanetRenderer
            _renderer = Object.FindFirstObjectByType<PlanetRenderer>();
            if (_renderer == null) return;

            // Get settings
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(PlanetSettingsWindow.MESH_SETTINGS_PATH);
            if (meshSettings == null) return;

            // Compute and apply colors
            Color[] cellColors = _renderer.ComputeCellsColors(meshSettings.Resolution, meshSettings.ColorMode, selectedCells);
            _renderer.UpdateCellColors(cellColors);

            SceneView.RepaintAll();
        }
    }
    #endregion
}

