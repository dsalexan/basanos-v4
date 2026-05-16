using UnityEditor;
using UnityEngine;
using System.IO;
using System.Collections.Generic;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Planet.Coloring;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Features.Tectonics;
using Basanos.Runtime.Planet.Generation;
using Basanos.Runtime.Visualization;
using Basanos.Utilities.Mathematics;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Planet;
using Basanos.Utilities.Projection;
using Unity.Mathematics;

namespace Basanos.Editor {
    /// <summary>
    /// Editor window for planet settings, timeline, and mesh generation.
    /// Consolidates planet configuration, geological timeline, and planet mesh controls.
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
        int _pendingResolution = -1;
        bool _resolutionDraftDirty;

        // Planet Data fields
        PlanetDataStore _currentDataStore;
        bool _planetDataFoldout = true;
        int _templateResolution = 3;
        float _oceanicRatio = 0.7f;
        string _csvFilePath = "";
        
        // Supercontinent Generation Config
        bool _supercontinentConfigFoldout = false;
        SupercontinentGeneratorV2Config _supercontinentV2Config = SupercontinentGeneratorV2Config.Default;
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
            SyncResolutionDraftFromSettings(force: true);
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
            SyncResolutionDraftFromSettings(force: false);

            bool settingsChanged = false;

            var topologyProp = _serializedPlanetSettings.FindProperty("Topology");
            var resolutionProp = _serializedPlanetSettings.FindProperty("Resolution");
            var planetMaterialProp = _serializedPlanetSettings.FindProperty("PlanetMaterial");
            var displayProp = _serializedPlanetSettings.FindProperty("Display");
            var colorModeProp = _serializedPlanetSettings.FindProperty("ColorMode");

            EditorGUILayout.HelpBox(
                "Mesh topology controls the spherical cell layout. Projection, central meridian, and projection equator are shared visualization state and now live in Tools > Planet > Visualization.",
                MessageType.Info);
            VisualizationReadoutGUI.DrawProjectionBanner(
                "Planet Settings keeps physical planet properties, mesh topology, materials, and color/readout controls. Use the Visualization window for Orthographic 3D versus Mollweide, central meridian, and projection-equator changes.");

            EditorGUILayout.Space(5);

            // Mesh Topology
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(
                topologyProp,
                new GUIContent("Mesh Topology", "Spherical mesh layout used when the planet is shown on the globe. This is not the projection switch."));
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Resolution
            DrawResolutionApplyControls(resolutionProp);

            // Material
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(planetMaterialProp);
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Display Mode
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(displayProp);
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Cell Color Mode
            EditorGUI.BeginChangeCheck();
            PlanetMeshSettings.CellColorMode authoredColorMode = (PlanetMeshSettings.CellColorMode)colorModeProp.enumValueIndex;
            PlanetMeshSettings.CellColorMode selectedColorMode = GridColorModeEditorGUI.DrawSelectablePopup(
                new GUIContent(
                    "Cell Color Mode",
                    "Shared authored cell-color mode for the planet surface. Placeholder legacy modes are hidden because they no longer have a canonical shared implementation."),
                authoredColorMode);
            bool colorModeChanged = EditorGUI.EndChangeCheck();
            if (colorModeChanged) {
                colorModeProp.enumValueIndex = (int)selectedColorMode;
            }
            if (colorModeChanged) settingsChanged = true;

            // Color Legend
            PlanetMeshSettings.CellColorMode legendColorMode = GridColorModeCatalog.ResolveRuntimeBaseMode(
                colorModeChanged ? selectedColorMode : authoredColorMode,
                out _);
            DrawColorLegend(legendColorMode);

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

        void DrawResolutionApplyControls(SerializedProperty resolutionProp) {
            int currentResolution = Mathf.Clamp(resolutionProp.intValue, 0, 15);
            if (_pendingResolution < 0) {
                _pendingResolution = currentResolution;
                _resolutionDraftDirty = false;
            }
            if (_pendingResolution == currentResolution) {
                _resolutionDraftDirty = false;
            }

            EditorGUI.BeginChangeCheck();
            int newDraft = EditorGUILayout.IntSlider(
                new GUIContent(
                    "Resolution Draft",
                    "Mesh resolution to apply on demand. Editing this draft does not rebuild topology, invalidate feature caches, or regenerate the planet mesh until Apply Resolution is clicked."),
                _pendingResolution,
                0,
                15);
            if (EditorGUI.EndChangeCheck()) {
                _pendingResolution = newDraft;
                _resolutionDraftDirty = _pendingResolution != currentResolution;
            }

            long currentCellCount = EstimateDualCellCount(currentResolution);
            long pendingCellCount = EstimateDualCellCount(_pendingResolution);
            EditorGUILayout.LabelField(
                new GUIContent("Applied Resolution", "The resolution currently persisted in Planet Settings and used by planet rendering, feature cache lookups, and interaction hit-testing."),
                new GUIContent($"R{currentResolution} (~{FormatCellCount(currentCellCount)} cells)"));

            if (_pendingResolution != currentResolution) {
                EditorGUILayout.HelpBox(
                    $"Pending R{_pendingResolution} estimates {FormatCellCount(pendingCellCount)} cells. Click Apply Resolution to persist it and trigger resolution-change refreshes.",
                    _pendingResolution >= 11 ? MessageType.Warning : MessageType.Info);
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(_pendingResolution == currentResolution);
            if (GUILayout.Button(
                    new GUIContent(
                        "Apply Resolution",
                        "Persist the resolution draft, notify resolution-dependent systems, and regenerate the planet mesh when Auto-Regenerate Mesh is enabled."),
                    GUILayout.Height(24))) {
                ApplyPendingResolution(resolutionProp, currentResolution);
            }
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(_pendingResolution == currentResolution);
            if (GUILayout.Button(
                    new GUIContent(
                        "Revert Draft",
                        "Discard the unapplied resolution draft and return it to the currently applied planet resolution."),
                    GUILayout.Height(24))) {
                _pendingResolution = currentResolution;
                _resolutionDraftDirty = false;
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        void ApplyPendingResolution(SerializedProperty resolutionProp, int currentResolution) {
            int newResolution = Mathf.Clamp(_pendingResolution, 0, 15);
            if (newResolution == currentResolution) {
                _resolutionDraftDirty = false;
                return;
            }

            long cellCount = EstimateDualCellCount(newResolution);
            if (newResolution >= 11 && !EditorUtility.DisplayDialog(
                    "Apply High Resolution?",
                    $"Resolution R{newResolution} estimates {FormatCellCount(cellCount)} dual cells.\n\nThis may take a long time or make the project difficult to open on this machine. Apply it anyway?",
                    "Apply",
                    "Cancel")) {
                return;
            }

            Undo.RecordObject(_planetSettings, "Apply Planet Resolution");
            resolutionProp.intValue = newResolution;
            _serializedPlanetSettings.ApplyModifiedProperties();
            EditorUtility.SetDirty(_planetSettings);
            SyncMeshSettingsFromPlanet();
            AssetDatabase.SaveAssets();

            PlanetSettings.NotifyResolutionChanged(newResolution);
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.ResolutionChanged);

            if (_meshSettings.AutoRegenerateMesh) {
                RegenerateMesh();
            }

            _pendingResolution = newResolution;
            _resolutionDraftDirty = false;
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
        /// Draws the authored base color legend, then appends any active analysis overlay legend rows.
        /// Overlay providers own the scientific legend copy and colors; Planet Settings only renders
        /// the generic row contract so analysis-specific terminology stays with the analysis.
        /// </summary>
        void DrawColorLegend(PlanetMeshSettings.CellColorMode colorMode) {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Authored Base Color Legend", EditorStyles.miniLabel);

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

            DrawActiveAnalysisOverlayLegend();
            EditorGUILayout.EndVertical();
        }

        /// <summary>
        /// Renders provider-owned analysis legend metadata without importing analysis namespaces.
        /// The active provider decides which rows are relevant for the current cached surface state;
        /// this editor window only explains that those rows are transient overlay paint layered above
        /// the authored base color mode.
        /// </summary>
        void DrawActiveAnalysisOverlayLegend() {
            IReadOnlyList<GridColorOverlayLegendRow> rows = GridColorOverlayProviderRegistry.GetActiveLegendRows();
            if (rows == null || rows.Count == 0) {
                return;
            }

            GridColorOverlayProviderRegistry.TryGetActiveMetadata(out _, out string displayName);
            if (string.IsNullOrWhiteSpace(displayName)) {
                displayName = "Active analysis overlay";
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField($"Active Analysis Overlay: {displayName}", EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(
                "Transient analysis overlay rows are layered above the authored base cell colors. They explain the active overlay and do not change the selected Cell Color Mode.",
                EditorStyles.wordWrappedMiniLabel);

            for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++) {
                DrawLegendEntry(rows[rowIndex].Color, rows[rowIndex].Label, rows[rowIndex].Description);
            }
        }

        /// <summary>
        /// Draws a single color legend entry with a color swatch, label, and optional provider-owned
        /// description for analysis overlay rows.
        /// </summary>
        void DrawLegendEntry(Color color, string label, string description = null) {
            EditorGUILayout.BeginHorizontal();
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
            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField(label, EditorStyles.wordWrappedMiniLabel);
            if (!string.IsNullOrWhiteSpace(description)) {
                EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);
            }
            EditorGUILayout.EndVertical();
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
            _generatedMesh = BuildMesh(_planetSettings, _meshSettings, _generatedMesh, out int[] cellIndices);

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

            VisualizationContext context = ResolveVisualizationContext(_planetSettings);
            string meshDescription = context.IsMollweide
                ? "Mollweide projection mesh (dual hex/pent topology)"
                : _planetSettings.GetTopologyMode() == PlanetMeshSettings.TopologyMode.Triangular
                    ? "triangular sphere mesh"
                    : "hexagonal sphere mesh";
            Debug.Log($"Generated {meshDescription}: {_generatedMesh.vertexCount} vertices, {_generatedMesh.triangles.Length / 3} triangles");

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
        void SyncResolutionDraftFromSettings(bool force) {
            if (_planetSettings == null) return;
            int appliedResolution = _planetSettings.GetResolution();
            if (force || !_resolutionDraftDirty || _pendingResolution < 0) {
                _pendingResolution = appliedResolution;
                _resolutionDraftDirty = false;
            }
        }

        static long EstimateDualCellCount(int resolution) {
            int safeResolution = Mathf.Clamp(resolution, 0, 15);
            return 10L * (1L << (2 * safeResolution)) + 2L;
        }

        static string FormatCellCount(long cellCount) {
            return cellCount.ToString("N0");
        }

        /// <summary>
        /// Mirrors only the remaining mesh-generation fields into PlanetMeshSettings for compatibility consumers.
        /// </summary>
        void SyncMeshSettingsFromPlanet() {
            if (_meshSettings == null || _planetSettings == null) return;

            _meshSettings.PlanetSettings = _planetSettings;
            _meshSettings.Topology = _planetSettings.GetTopologyMode();
            _meshSettings.PlanetMaterial = _planetSettings.PlanetMaterial;
            _meshSettings.Display = _planetSettings.Display;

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

            Mesh mesh = fallbackMesh != null ? fallbackMesh : AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);
            VisualizationContext context = ResolveVisualizationContext(planetSettings);
            PlanetMeshSettings.TopologyMode topology = planetSettings.GetTopologyMode();

            if (context.IsMollweide) {
                mesh = MollweideProjectionMeshBuilder.BuildMollweideProjectionMesh(
                    context.SphereRadius,
                    context.Resolution,
                    (float)context.CentralMeridianOffsetDegrees,
                    (float)context.EquatorOffsetDegrees,
                    context.SharedGridEdgeBandCount,
                    context.SharedGridEdgeBandWidthFraction,
                    out cellIndices);
            } else if (topology == PlanetMeshSettings.TopologyMode.Triangular) {
                mesh = TriangularMeshBuilder.BuildTriangularMesh(context.SphereRadius, context.Resolution);
            } else {
                mesh = HexagonalMeshBuilder.BuildHexagonalMesh(
                    context.SphereRadius,
                    context.Resolution,
                    context.SharedGridEdgeBandCount,
                    context.SharedGridEdgeBandWidthFraction,
                    out cellIndices);
            }

            return mesh;
        }

        static VisualizationContext ResolveVisualizationContext(PlanetSettings planetSettings) {
            try {
                return VisualizationService.GetCurrentContext();
            } catch {
                return new VisualizationContext(
                    planetSettings,
                    planetSettings != null ? planetSettings.GetRadius() : 100f,
                    planetSettings != null ? planetSettings.GetResolution() : 0,
                planetSettings != null ? planetSettings.GetDisplayMode() : PlanetMeshSettings.DisplayMode.MeshOnly,
                SphereProjectionType.Orthographic3D,
                0d,
                0d,
                0.002f,
                0.00125f,
                VisualizationSettings.DefaultSharedGridEdgeBandCount,
                VisualizationSettings.DefaultSharedGridEdgeBandWidthFraction);
        }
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
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.ManualRecoveryRebuild);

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
            var config = _supercontinentV2Config;
            config.ContinentalCoverage = 1f - _oceanicRatio;
            config.Seed = (uint)seed;
            
            SupercontinentGeneratorV2Generator.Generate(dual, _currentDataStore, config);

            EditorUtility.SetDirty(_currentDataStore);
            AssetDatabase.SaveAssets();
            ReloadDataToProvider();
            RedrawMesh();
        }
        
        /// <summary>
        /// Draws the SupercontinentGeneratorV2 configuration section with full tooltips.
        /// </summary>
        void DrawSupercontinentConfigSection() {
            _supercontinentConfigFoldout = EditorGUILayout.Foldout(
                _supercontinentConfigFoldout, "Supercontinent Config (V2)", true, EditorStyles.foldoutHeader);
            if (!_supercontinentConfigFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(3);

            // ── Seed ─────────────────────────────────────────────────────────────────
            EditorGUILayout.BeginHorizontal();
            _useFixedSeed = GUILayout.Toggle(_useFixedSeed,
                new GUIContent("Seed:", "When enabled, the generator always uses the specified seed value.\n" +
                                        "Same seed → identical planet. Disable for a different result each run."),
                GUILayout.ExpandWidth(false));
            EditorGUI.BeginDisabledGroup(!_useFixedSeed);
            _fixedSeed = EditorGUILayout.IntField(_fixedSeed);
            if (GUILayout.Button("Random", GUILayout.Width(60)))
                _fixedSeed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            // ── Stage 1 — Continental Coverage & Shape ────────────────────────────────
            EditorGUILayout.LabelField("Continental Coverage & Shape (Stage 1)", EditorStyles.boldLabel);

            _supercontinentV2Config.ContinentalCoverage = EditorGUILayout.Slider(
                new GUIContent(
                    "Continental Coverage",
                    "Target fraction of the planet surface covered by continental crust.\n" +
                    "0.30 ≈ Earth-like (~30% exposed land, excluding oceanic shelves).\n" +
                    "The generator will accrete or erode coastal cells after the main pipeline\n" +
                    "to match this value precisely (when Adjust to Quota is enabled).\n" +
                    "Range: 0.10 – 0.70."),
                _supercontinentV2Config.ContinentalCoverage, 0.10f, 0.70f);

            _supercontinentV2Config.SupercontinentCount = EditorGUILayout.IntSlider(
                new GUIContent(
                    "Supercontinent Count",
                    "Number of independent continent seed cells.\n" +
                    "1 = single Pangea-like supercontinent (default).\n" +
                    "2–5 = multiple distinct landmasses, each growing from its own seed.\n" +
                    "When > 1, the 'keep largest component' cleanup is disabled so all\n" +
                    "blobs are preserved. Range: 1 – 5."),
                _supercontinentV2Config.SupercontinentCount, 1, 5);

            _supercontinentV2Config.ShapeNoiseFrequency = EditorGUILayout.Slider(
                new GUIContent(
                    "Shape Noise Frequency",
                    "Frequency of the low-frequency noise used in the land-likelihood field.\n" +
                    "Lower values (0.5) produce broad, sweeping lobes — continent looks round.\n" +
                    "Higher values (3.0) produce smaller-scale indentations and peninsulas.\n" +
                    "Interacts strongly with Shape Noise Weight.\n" +
                    "Range: 0.5 – 3.0."),
                _supercontinentV2Config.ShapeNoiseFrequency, 0.5f, 3.0f);

            _supercontinentV2Config.ShapeNoiseWeight = EditorGUILayout.Slider(
                new GUIContent(
                    "Shape Noise Weight",
                    "Balance between circular distance gradient and coherent noise in\n" +
                    "the land-likelihood field.\n" +
                    "0.0 = perfectly circular blob centred on the seed (most compact).\n" +
                    "0.8 = shape determined almost entirely by noise (most organic, risk of\n" +
                    "disconnected fragments at extreme values; CA cleanup mitigates this).\n" +
                    "Range: 0.0 – 0.8."),
                _supercontinentV2Config.ShapeNoiseWeight, 0.0f, 0.8f);

            EditorGUILayout.Space(5);

            // ── Stage 2a — CA Smoothing ───────────────────────────────────────────────
            EditorGUILayout.LabelField("CA Smoothing (Stage 2a)", EditorStyles.boldLabel);

            _supercontinentV2Config.UseCellularAutomataSmoothing = EditorGUILayout.Toggle(
                new GUIContent(
                    "Use CA Smoothing",
                    "Enable cellular-automata majority-vote smoothing of the coastline.\n" +
                    "Removes single-cell spikes (land cells with only 1 land neighbour)\n" +
                    "and fills tight bays (ocean cells surrounded by ≥ 4 land neighbours).\n" +
                    "Disable for a more jagged, unsmoothed coastline."),
                _supercontinentV2Config.UseCellularAutomataSmoothing);

            EditorGUI.BeginDisabledGroup(!_supercontinentV2Config.UseCellularAutomataSmoothing);
            _supercontinentV2Config.CAIterations = EditorGUILayout.IntSlider(
                new GUIContent(
                    "CA Iterations",
                    "Number of CA smoothing passes.\n" +
                    "More passes = smoother, rounder coastlines.\n" +
                    "Fewer passes = retains more roughness from the frontier-expansion noise.\n" +
                    "Recommended: 3–8. Range: 1 – 10."),
                _supercontinentV2Config.CAIterations, 1, 10);
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space(5);

            // ── Stage 2b — Fractal Coast ──────────────────────────────────────────────
            EditorGUILayout.LabelField("Fractal Coast Detail (Stage 2b)", EditorStyles.boldLabel);

            _supercontinentV2Config.UseFractalCoast = EditorGUILayout.Toggle(
                new GUIContent(
                    "Use Fractal Coast",
                    "Enable noise-based fractal perturbation of the coastline.\n" +
                    "Coastal land cells with noise below the threshold are eroded.\n" +
                    "Coastal ocean cells with noise above (1 - threshold) are accreted.\n" +
                    "Creates fjords, bays, peninsulas, and natural-looking shorelines."),
                _supercontinentV2Config.UseFractalCoast);

            EditorGUI.BeginDisabledGroup(!_supercontinentV2Config.UseFractalCoast);

            _supercontinentV2Config.FractalCoastFrequency = EditorGUILayout.Slider(
                new GUIContent(
                    "Coast Noise Frequency",
                    "Frequency of the fractal noise applied to the coastline.\n" +
                    "Lower values (1–2): broad features — large bays and capes.\n" +
                    "Higher values (6–8): small features — inlets, islets, fine texture.\n" +
                    "Range: 1.0 – 8.0."),
                _supercontinentV2Config.FractalCoastFrequency, 1.0f, 8.0f);

            _supercontinentV2Config.FractalCoastThreshold = EditorGUILayout.Slider(
                new GUIContent(
                    "Coast Noise Threshold",
                    "Controls the depth of coastal erosion and accretion.\n" +
                    "Coastal land cells with noise < Threshold are eroded (turned to ocean).\n" +
                    "Coastal ocean cells with noise > (1 − Threshold) are accreted (turned to land).\n" +
                    "Higher threshold = more erosion/accretion = rougher coastline.\n" +
                    "Range: 0.05 – 0.50."),
                _supercontinentV2Config.FractalCoastThreshold, 0.05f, 0.50f);

            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space(5);

            // ── Stage 2c — Quota & Cleanup ────────────────────────────────────────────
            EditorGUILayout.LabelField("Quota & Cleanup (Stage 2c)", EditorStyles.boldLabel);

            // Show approximate cell area at current resolution for context
            {
                int res          = (int)_planetSettings.Resolution;
                int cellCount_   = 10 * (int)Mathf.Pow(4, res) + 2;
                double cellArea_ = Earth.SurfaceAreaKm2 / cellCount_;
                EditorGUILayout.HelpBox(
                    $"At resolution {res}: ~{cellArea_:F0} km² per cell  |  " +
                    $"{cellCount_:N0} total cells",
                    MessageType.None);
            }

            _supercontinentV2Config.MinimumInlandSeaAreaKm2 = EditorGUILayout.Slider(
                new GUIContent(
                    "Min Inland Sea Area (km²)",
                    "Minimum area threshold (km²) for an inland sea (lake) to be preserved.\n" +
                    "Any enclosed ocean body smaller than this area is filled with continental crust.\n" +
                    "The main world ocean is never affected.\n" +
                    "Set to 0 to keep all inland seas regardless of size.\n" +
                    "Range: 0 – 500 000 km²."),
                _supercontinentV2Config.MinimumInlandSeaAreaKm2, 0f, 500000f);

            _supercontinentV2Config.AdjustToQuota = EditorGUILayout.Toggle(
                new GUIContent(
                    "Adjust to Quota",
                    "After all coastline passes, erode or accrete coastal cells until the\n" +
                    "continental coverage fraction exactly matches Continental Coverage.\n" +
                    "Erosion removes spiky cells first (fewest land neighbours).\n" +
                    "Accretion fills tight bays first (most land neighbours).\n" +
                    "Disable if you want the raw output of the pipeline."),
                _supercontinentV2Config.AdjustToQuota);

            EditorGUILayout.Space(5);

            // ── Craton Generation ─────────────────────────────────────────────────────
            EditorGUILayout.LabelField("Craton Generation (Stages 4–6)", EditorStyles.boldLabel);

            _supercontinentV2Config.GenerateCratons = EditorGUILayout.Toggle(
                new GUIContent(
                    "Generate Cratons",
                    "Place cratonic cores within the supercontinent interior.\n" +
                    "Cratons are ancient, cold, stable segments of continental lithosphere.\n" +
                    "They differ from generic continental crust in:\n" +
                    "  • Thicker crust (30–45 km vs 35–40 km)\n" +
                    "  • Much deeper lithospheric root (150–250 km)\n" +
                    "  • Lower temperature, lower hydration, higher strength"),
                _supercontinentV2Config.GenerateCratons);

            EditorGUI.BeginDisabledGroup(!_supercontinentV2Config.GenerateCratons);

            _supercontinentV2Config.CratonCount = EditorGUILayout.IntSlider(
                new GUIContent(
                    "Craton Count",
                    "Number of craton seed points to place.\n" +
                    "Each seed grows into a craton patch via flood-fill.\n" +
                    "Earth reference: ~30–35 major cratons globally, but a single\n" +
                    "supercontinent may concentrate fewer (10–20 is typical).\n" +
                    "Range: 1 – 40."),
                _supercontinentV2Config.CratonCount, 1, 40);

            _supercontinentV2Config.CratonCoverageTarget = EditorGUILayout.Slider(
                new GUIContent(
                    "Craton Coverage Target",
                    "Target fraction of continental cells to be covered by craton crust.\n" +
                    "Earth reference: ~60% of continental lithosphere is Archean/Proterozoic\n" +
                    "(cratonic), but the proportion visible at the surface is lower.\n" +
                    "The generator grows craton patches until this fraction is reached.\n" +
                    "Range: 0.10 – 0.90."),
                _supercontinentV2Config.CratonCoverageTarget, 0.10f, 0.90f);

            _supercontinentV2Config.CratonCoastMarginKm = EditorGUILayout.Slider(
                new GUIContent(
                    "Coast Margin (km)",
                    "Minimum BFS distance from the coastline (in km) for a cell to be\n" +
                    "eligible as a craton seed or for craton growth.\n" +
                    "Ensures cratons occupy the stable interior of the continent, not edges.\n" +
                    "If this margin is too large for the continent (e.g., on narrow peninsulas),\n" +
                    "the generator automatically falls back to all land cells as candidates.\n" +
                    "Range: 0 – 500 km."),
                _supercontinentV2Config.CratonCoastMarginKm, 0f, 500f);

            _supercontinentV2Config.CratonMinSpacingKm = EditorGUILayout.Slider(
                new GUIContent(
                    "Min Craton Spacing (km)",
                    "Minimum centre-to-centre separation between craton seeds (in km).\n" +
                    "Controls craton density using a Poisson-disk-like algorithm:\n" +
                    "candidate seeds are rejected if they are closer than this distance\n" +
                    "to any already-placed seed.\n" +
                    "If Poisson-disk fails to place all Craton Count seeds, the generator\n" +
                    "supplements with farthest-point sampling.\n" +
                    "Set to 0 to disable spacing constraints (pure farthest-point only).\n" +
                    "Range: 0 – 2000 km."),
                _supercontinentV2Config.CratonMinSpacingKm, 0f, 2000f);

            _supercontinentV2Config.CratonSizeVariance = EditorGUILayout.Slider(
                new GUIContent(
                    "Craton Size Variance",
                    "Controls the disparity in craton patch sizes using exponential vigor.\n" +
                    "0.0 = all cratons grow at the same rate → uniform-sized patches.\n" +
                    "1.0 = extreme disparity → a few very large cratons dominate, many tiny ones.\n" +
                    "Formula: vigor = exp(variance × 6 × (random − 0.5))\n" +
                    "At variance = 1, the ratio of the largest to smallest craton can be ~400×.\n" +
                    "Range: 0.0 – 1.0."),
                _supercontinentV2Config.CratonSizeVariance, 0f, 1f);

            _supercontinentV2Config.CratonSmoothIterations = EditorGUILayout.IntSlider(
                new GUIContent(
                    "Craton Smooth Iterations",
                    "Number of CA majority-vote smoothing passes applied to craton boundaries\n" +
                    "after growth.\n" +
                    "Each pass: a non-craton land cell inside the coast margin adopts the\n" +
                    "ID of any surrounding craton that holds a majority of its neighbours.\n" +
                    "0 = no smoothing (raw growth boundaries preserved).\n" +
                    "2–3 = recommended; fills interior holes and removes jagged edges.\n" +
                    "Range: 0 – 5."),
                _supercontinentV2Config.CratonSmoothIterations, 0, 5);

            _supercontinentV2Config.CratonBoundaryGapKm = EditorGUILayout.Slider(
                new GUIContent(
                    "Craton Boundary Gap (km)",
                    "Width of the exclusion zone maintained around each isolated craton's\n" +
                    "boundary (see Craton Isolation Fraction below).\n" +
                    "Isolated cratons BFS-mark cells within this distance as their gap zone;\n" +
                    "no other craton may grow into that zone.\n" +
                    "0 km = gap zone expansion disabled (isolated cratons still avoid\n" +
                    "direct adjacency with any foreign craton — 1-cell minimum gap).\n" +
                    "Earth reference: suture zones and orogens separating cratons are\n" +
                    "typically 100–400 km wide.\n" +
                    "Range: 0 – 500 km. Default 150 km."),
                _supercontinentV2Config.CratonBoundaryGapKm, 0f, 500f);

            _supercontinentV2Config.CratonIsolationFraction = EditorGUILayout.Slider(
                new GUIContent(
                    "Craton Isolation Fraction",
                    "Fraction of craton seeds randomly designated as 'isolated.'\n" +
                    "Isolated cratons enforce the Craton Boundary Gap and will not\n" +
                    "grow adjacent to any foreign craton.\n" +
                    "Non-isolated cratons can touch any craton freely.\n" +
                    "0.0 = no isolation — all cratons may share borders (V2.0 behavior).\n" +
                    "0.5 = half isolated — a mix of touching and separated craton pairs.\n" +
                    "1.0 = all isolated — every craton maintains a gap from its neighbours.\n" +
                    "Note: the gap is most visually pronounced between two isolated cratons.\n" +
                    "An isolated craton next to a non-isolated one still maintains the gap\n" +
                    "from its own side; the non-isolated craton's exclusion zone is empty.\n" +
                    "Range: 0.0 – 1.0. Default 0.5."),
                _supercontinentV2Config.CratonIsolationFraction, 0f, 1f);

            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField("Craton Shrinkage (Stage 6b)", EditorStyles.boldLabel);

            _supercontinentV2Config.CratonShrinkKm = EditorGUILayout.Slider(
                new GUIContent(
                    "Shrink Depth (km)",
                    "Erosion depth applied to each craton's outer boundary after smoothing.\n" +
                    "Cells within this many km of the craton edge are eligible for erasure,\n" +
                    "reverting them to unclaimed continental land.\n" +
                    "0 km = disabled (no shrinkage — V2.1 behaviour).\n" +
                    "Craton seed cells are never eroded regardless of this setting.\n" +
                    "Earth reference: 100–200 km is a moderate visible margin.\n" +
                    "Range: 0 – 300 km. Default 0 km."),
                _supercontinentV2Config.CratonShrinkKm, 0f, 300f);

            _supercontinentV2Config.CratonShrinkRandomness = EditorGUILayout.Slider(
                new GUIContent(
                    "Shrink Randomness",
                    "Controls how much Simplex noise modulates the erosion boundary.\n" +
                    "0.0 = uniform peel: every cell within the shrink depth is eroded uniformly.\n" +
                    "1.0 = fully noise-driven: the eroded boundary is organic and irregular,\n" +
                    "      with lobes and tongues where the craton retreated unevenly.\n" +
                    "Intermediate values blend between uniform and noise-driven erosion.\n" +
                    "Range: 0.0 – 1.0. Default 0.4."),
                _supercontinentV2Config.CratonShrinkRandomness, 0f, 1f);

            EditorGUI.BeginDisabledGroup(_supercontinentV2Config.CratonShrinkRandomness <= 0f);
            _supercontinentV2Config.CratonShrinkNoiseFrequency = EditorGUILayout.Slider(
                new GUIContent(
                    "Shrink Noise Frequency",
                    "Spatial frequency of the noise pattern used when Shrink Randomness > 0.\n" +
                    "1.0–2.0: broad, sweeping boundary undulations.\n" +
                    "3.0–5.0: medium-scale lobes and notches (recommended).\n" +
                    "6.0–8.0: fine-grained, intricate boundary texturing.\n" +
                    "Greyed out when Shrink Randomness = 0 (uniform mode).\n" +
                    "Range: 1.0 – 8.0. Default 4.0."),
                _supercontinentV2Config.CratonShrinkNoiseFrequency, 1.0f, 8.0f);
            EditorGUI.EndDisabledGroup();

            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space(5);

            // ── Reset button ──────────────────────────────────────────────────────────
            if (GUILayout.Button(new GUIContent(
                    "Reset to Defaults",
                    "Restore all Supercontinent Config V2 parameters to their default values.\n" +
                    "This does not regenerate the planet — click 'Randomize' afterwards.")))
            {
                _supercontinentV2Config = SupercontinentGeneratorV2Config.Default;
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
        static bool _timelineSubscribed;

        static SelectionColorUpdater() {
            EditorApplication.delayCall += Initialize;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        static void OnPlayModeStateChanged(PlayModeStateChange state) {
            if (state == PlayModeStateChange.EnteredEditMode || state == PlayModeStateChange.EnteredPlayMode) {
                _timelineSubscribed = false;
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
        }

        static void OnSelectionChanged(CellRegionSpec? spec, HashSet<int> cells, int anchorCell, Double3 anchorPosition) {
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.SelectionChanged);
        }

        static void OnTimelineChanged(double newTime) {
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.TimelineChanged);
        }
    }
    #endregion
}
