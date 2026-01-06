using Basanos.Topology.SubdividedIcosahedron;
using UnityEditor;
using UnityEngine;
namespace Basanos.Topology.Editor.TopologyDebug {
    
    /// <summary>
    /// Editor window for configuring topology debug drawing inputs.
    /// </summary>
    public class TopologyDebugWindow : EditorWindow {
        const string WINDOW_TITLE = "Topology Debug";

        SerializedObject _serializedSettings;
        TopologyDebugSettings _settings;
        Vector2 _scrollPos;

        [MenuItem("Tools/Basanos/Topology Debug")]
        public static void ShowWindow() {
            var window = GetWindow<TopologyDebugWindow>(WINDOW_TITLE);
            window.minSize = new Vector2(340f, 260f);
            window.Show();
        }

        /// <summary>
        /// Initializes window state and ensures settings asset is loaded.
        /// </summary>
        void OnEnable() {
            LoadSettings();
            DebugController.SetSettings(_settings);
        }

        /// <summary>
        /// Clears controller linkage when the window is closed.
        /// </summary>
        void OnDisable() => DebugController.ClearSettings(_settings);

        /// <summary>
        /// Draws the full window UI.
        /// </summary>
        void OnGUI() {
            EnsureSettings();
            if (_settings == null) {
                DrawCreateSettingsButton();
                return;
            }

            _serializedSettings.Update();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawHeader();
            DrawSettingsSelector();
            DrawSettings();
            DrawInputs();
            DrawToggles();
            DrawStatus();

            EditorGUILayout.EndScrollView();

            if (_serializedSettings.ApplyModifiedProperties()) {
                EditorUtility.SetDirty(_settings);
                DebugController.SetSettings(_settings);
                SceneView.RepaintAll();
            }
        }

        #region UI
        /// <summary>
        /// Draws window header text.
        /// </summary>
        void DrawHeader() {
            EditorGUILayout.LabelField(WINDOW_TITLE, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Provide a vertex (face, i, j) to visualize. Draw options apply to Scene view in edit or play mode.", MessageType.Info);
            
            EditorGUILayout.Space();
        }

        /// <summary>
        /// Draws the settings asset selector and creation buttons.
        /// </summary>
        void DrawSettingsSelector() {
            EditorGUILayout.LabelField("Settings Asset", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            var newSettings = (TopologyDebugSettings)EditorGUILayout.ObjectField("Asset", _settings, typeof(TopologyDebugSettings), false);
            if (EditorGUI.EndChangeCheck())
                AssignSettings(newSettings);

            using (new EditorGUILayout.HorizontalScope()) {
                if (GUILayout.Button("Load or Create Default")) LoadSettings();
                if (GUILayout.Button("Ping Asset") && _settings != null) EditorGUIUtility.PingObject(_settings);
            }

            EditorGUILayout.Space();
        }

        void DrawSettings() {
            EditorGUILayout.LabelField("Sources", EditorStyles.boldLabel);
            
            var enabledProp = _serializedSettings.FindProperty("_enabled");
            var usePlanetProp = _serializedSettings.FindProperty("_usePlanetSettings");
            var autoSyncProp = _serializedSettings.FindProperty("_autoSyncFromInteraction");
            
            EditorGUILayout.PropertyField(enabledProp, new GUIContent("Enabled"));
            EditorGUILayout.PropertyField(usePlanetProp, new GUIContent("Use Planet Settings"));
            EditorGUILayout.PropertyField(autoSyncProp, new GUIContent("Auto Sync From Interaction"));
            
            EditorGUILayout.Space();
        }

        /// <summary>
        /// Draws vertex address inputs and radius.
        /// </summary>
        void DrawInputs() {
            // PLANET
            EditorGUILayout.LabelField("Planet", EditorStyles.boldLabel);
            var usePlanetProp = _serializedSettings.FindProperty("_usePlanetSettings");
            bool usePlanetSettings = usePlanetProp.boolValue;
            
            if (usePlanetSettings) DrawPlanetSettingsFields();
            else DrawManualResolutionFields();
            
            EditorGUILayout.Space();
            
            // VERTEX
            EditorGUILayout.LabelField("Vertex", EditorStyles.boldLabel);
            
            var autoSyncProp = _serializedSettings.FindProperty("_autoSyncFromInteraction");
            bool autoSync = autoSyncProp.boolValue;
            using (new EditorGUI.DisabledScope(autoSync)) {
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_faceID"), new GUIContent("Face"));
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_i"), new GUIContent("i"));
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_j"), new GUIContent("j"));
            }
            
            EditorGUILayout.Space();
            
            // REGION
            EditorGUILayout.LabelField("Region", EditorStyles.boldLabel);
            
            using (new EditorGUI.DisabledScope(autoSync)) {
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_seed"), new GUIContent("Seed (-1 = random)"));
                EditorGUILayout.IntSlider(_serializedSettings.FindProperty("_growthRadius"), 0, 100, new GUIContent("Growth Radius"));
                EditorGUILayout.Slider(_serializedSettings.FindProperty("_growthRandomness"), 0f, 1f, new GUIContent("Growth Randomness"));
            }
            
            EditorGUILayout.Space();
        }

        /// <summary>
        /// Draws handle toggle options.
        /// </summary>
        void DrawToggles() {
            EditorGUILayout.LabelField("Draw Options", EditorStyles.boldLabel);

            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawVertex"), new GUIContent("Vertex Label"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawFace"), new GUIContent("Face Outline"));
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawDualCell"), new GUIContent("Hexagonal Cell"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawCellVertices"), new GUIContent("Cell Vertices"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawNeighbourhood"), new GUIContent("Cell Neighbourhood"));
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawRegionBoundary"), new GUIContent("Region Boundary"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawRegionCellsContour"), new GUIContent("Region's Cells Contour"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawGrowthLabels"), new GUIContent("Region's Labels"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawGrowthNeighbours"), new GUIContent("Region's Neighbourhood"));
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawFeatureVertices"), new GUIContent("Feature Vertices"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_drawFeatureCells"), new GUIContent("Feature Cells"));

            EditorGUILayout.Space();
        }

        /// <summary>
        /// Draws validation status and quick info about the target vertex.
        /// </summary>
        void DrawStatus() {
            if (!_settings.TryGetVertex(out Vertex vertex, out string error)) {
                EditorGUILayout.HelpBox(error, MessageType.Warning);
                return;
            }

            try {
                var primal = Builder.GetOrBuild(vertex.Resolution);
                int vertexIndex = primal.GetVertexIndex(vertex.Face, vertex.i, vertex.j);
                EditorGUILayout.HelpBox($"Face {vertex.Face}, i {vertex.i}, j {vertex.j}, index {vertexIndex}", MessageType.None);
            } catch {
                EditorGUILayout.HelpBox("Unable to resolve vertex index at this resolution.", MessageType.Info);
            }
        }

        /// <summary>
        /// Draws a create button when the asset is missing.
        /// </summary>
        void DrawCreateSettingsButton() {
            EditorGUILayout.HelpBox("No TopologyDebugSettings asset found.", MessageType.Warning);
            if (GUILayout.Button("Create Settings Asset")) LoadSettings();
        }

        /// <summary>
        /// Shows read-only values pulled from PlanetSettings.
        /// </summary>
        void DrawPlanetSettingsFields() {
            using (new EditorGUI.DisabledScope(true)) {
                EditorGUILayout.IntField(new GUIContent("Resolution (exp)"), _settings.Resolution);
                EditorGUILayout.FloatField(new GUIContent("Radius"), _settings.Radius);
                EditorGUILayout.EnumPopup(new GUIContent("Grid Mode"), _settings.GridMode);
            }
        }

        /// <summary>
        /// Shows editable resolution and radius stored in TopologyDebugSettings.
        /// </summary>
        void DrawManualResolutionFields() {
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_resolution"), new GUIContent("Resolution (exp)"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_radius"), new GUIContent("Radius"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_gridMode"), new GUIContent("Grid Mode"));
        }
        #endregion

        #region Helpers
        /// <summary>
        /// Ensures a settings asset is assigned and serialized.
        /// </summary>
        void EnsureSettings() {
            if (_settings != null && _serializedSettings != null) return;
            LoadSettings();
        }

        /// <summary>
        /// Loads or creates the default settings asset.
        /// </summary>
        void LoadSettings() => AssignSettings(TopologyDebugSettings.LoadOrCreate());

        /// <summary>
        /// Assigns the active settings asset and rebuilds the serialized object.
        /// </summary>
        void AssignSettings(TopologyDebugSettings newSettings) {
            _settings = newSettings;
            _serializedSettings = _settings != null ? new SerializedObject(_settings) : null;
            DebugController.SetSettings(_settings);
        }
        #endregion
    }
}

