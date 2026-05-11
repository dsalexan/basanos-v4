using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using UnityEditor;
using UnityEngine;

namespace Basanos.Topology.Editor.TopologyDebug {
    /// <summary>
    /// Editor window for configuring debug drawing inputs.
    /// </summary>
    public class DebugWindow : EditorWindow {
        const string WINDOW_TITLE = "Debug";

        SerializedObject _serializedSettings;
        DebugSettings _settings;
        Vector2 _scrollPos;

        [MenuItem("Tools/Basanos/Debug")]
        public static void ShowWindow() {
            var window = GetWindow<DebugWindow>(WINDOW_TITLE);
            window.minSize = new Vector2(340f, 260f);
            window.Show();
        }

        void OnEnable() {
            LoadSettings();
            DebugController.SetSettings(_settings);
        }

        void OnDisable() => DebugController.ClearSettings(_settings);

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
        
        void DrawHeader() {
            EditorGUILayout.LabelField(WINDOW_TITLE, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Provide a vertex (face, i, j) to visualize. Draw options apply to Scene view in edit or play mode. Projection follows the shared visualization window; this debug tool no longer owns a local projection switch.",
                MessageType.Info);
            EditorGUILayout.Space();
        }

        void DrawSettingsSelector() {
            EditorGUILayout.LabelField("Settings Asset", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            var newSettings = (DebugSettings)EditorGUILayout.ObjectField("Asset", _settings, typeof(DebugSettings), false);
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
            
            var enabledProp = _serializedSettings.FindProperty("Enabled");
            var usePlanetProp = _serializedSettings.FindProperty("UsePlanetSettings");
            var autoSyncProp = _serializedSettings.FindProperty("AutoSyncFromInteraction");
            
            EditorGUILayout.PropertyField(enabledProp, new GUIContent("Enabled"));
            EditorGUILayout.PropertyField(usePlanetProp, new GUIContent("Use Planet Settings"));
            EditorGUILayout.PropertyField(autoSyncProp, new GUIContent("Auto Sync From Interaction"));
            
            EditorGUILayout.Space();
        }

        void DrawInputs() {
            // PLANET
            EditorGUILayout.LabelField("Planet", EditorStyles.boldLabel);
            DrawVisualizationReadout();
            var usePlanetProp = _serializedSettings.FindProperty("UsePlanetSettings");
            bool usePlanetSettings = usePlanetProp.boolValue;
            
            if (usePlanetSettings) DrawPlanetSettingsFields();
            else DrawManualResolutionFields();
            
            EditorGUILayout.Space();
            
            // VERTEX
            EditorGUILayout.LabelField("Vertex", EditorStyles.boldLabel);
            
            var autoSyncProp = _serializedSettings.FindProperty("AutoSyncFromInteraction");
            bool autoSync = autoSyncProp.boolValue;
            using (new EditorGUI.DisabledScope(autoSync)) {
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("FaceID"), new GUIContent("Face"));
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("I"), new GUIContent("i"));
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("J"), new GUIContent("j"));
            }
            
            EditorGUILayout.Space();
            
            // REGION
            EditorGUILayout.LabelField("Region", EditorStyles.boldLabel);
            
            using (new EditorGUI.DisabledScope(autoSync)) {
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("Seed"), new GUIContent("Seed (-1 = random)"));
                EditorGUILayout.IntSlider(_serializedSettings.FindProperty("_growthRadius"), 0, 100, new GUIContent("Growth Radius"));
                EditorGUILayout.Slider(_serializedSettings.FindProperty("_growthRandomness"), 0f, 1f, new GUIContent("Growth Randomness"));
            }
            
            EditorGUILayout.Space();
        }

        void DrawToggles() {
            EditorGUILayout.LabelField("Draw Options - Cells", EditorStyles.boldLabel);

            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawVertex"), new GUIContent("Vertex Label"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawFace"), new GUIContent("Face Outline"));
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawDualCell"), new GUIContent("Hexagonal Cell"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawCellVertices"), new GUIContent("Cell Vertices"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawNeighbourhood"), new GUIContent("Cell Neighbourhood"));
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawRegionBoundary"), new GUIContent("Region Boundary"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawRegionCellsContour"), new GUIContent("Region's Cells Contour"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawGrowthLabels"), new GUIContent("Region's Labels"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawGrowthNeighbours"), new GUIContent("Region's Neighbourhood"));
            
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Draw Options - Features", EditorStyles.boldLabel);
            
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawFeatureVertices"), new GUIContent("Feature Vertices"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawFeatureCells"), new GUIContent("Feature Cells"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawFeatureHighlight"), new GUIContent("Feature Highlight"));
            
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Draw Options - Polygon Capture", EditorStyles.boldLabel);
            
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawCapturePolygons"), new GUIContent("Target Polygons"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("DrawCapturedPoint"), new GUIContent("Captured Point"));

            EditorGUILayout.Space();
        }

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

        void DrawCreateSettingsButton() {
            EditorGUILayout.HelpBox("No DebugSettings asset found.", MessageType.Warning);
            if (GUILayout.Button("Create Settings Asset")) LoadSettings();
        }

        void DrawPlanetSettingsFields() {
            using (new EditorGUI.DisabledScope(true)) {
                EditorGUILayout.IntField(new GUIContent("Resolution (exp)"), _settings.Resolution);
                EditorGUILayout.FloatField(new GUIContent("Radius"), _settings.Radius);
                EditorGUILayout.EnumPopup(new GUIContent("Mesh Topology"), _settings.Topology);
            }
        }

        void DrawManualResolutionFields() {
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_resolution"), new GUIContent("Resolution (exp)"));
            EditorGUILayout.PropertyField(_serializedSettings.FindProperty("_radius"), new GUIContent("Radius"));
            EditorGUILayout.PropertyField(
                _serializedSettings.FindProperty("_topology"),
                new GUIContent("Mesh Topology", "Local spherical topology override for this debug tool. Active projection still comes from Tools > Planet > Visualization."));
        }

        void DrawVisualizationReadout() {
            try {
                VisualizationContext context = VisualizationService.GetCurrentContext();
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                    EditorGUILayout.LabelField("Shared Visualization", EditorStyles.boldLabel);
                    EditorGUILayout.LabelField("Projection", context.IsMollweide ? "Mollweide" : "Orthographic 3D");
                    if (context.IsMollweide) {
                        EditorGUILayout.LabelField("Central Meridian", $"{context.CentralMeridianOffsetDegrees:F1} deg");
                        EditorGUILayout.LabelField("Projection Equator", $"{context.EquatorOffsetDegrees:F1} deg");
                    }

                    EditorGUILayout.LabelField(
                        "Authority",
                        "Tools > Planet > Visualization");
                    EditorGUILayout.LabelField(
                        "Topology debug follows the shared projection for SceneView drawing and hit interpretation.",
                        EditorStyles.wordWrappedMiniLabel);

                    if (GUILayout.Button("Open Visualization")) {
                        EditorApplication.ExecuteMenuItem("Tools/Planet/Visualization");
                    }
                }
            } catch {
                EditorGUILayout.HelpBox(
                    "Visualization settings could not be resolved. Projection authority should live in Tools > Planet > Visualization.",
                    MessageType.Warning);
            }
        }
        
        #endregion

        #region Helpers
        
        void EnsureSettings() {
            if (_settings != null && _serializedSettings != null) return;
            LoadSettings();
        }

        void LoadSettings() => AssignSettings(DebugSettings.LoadOrCreate());

        void AssignSettings(DebugSettings newSettings) {
            _settings = newSettings;
            _serializedSettings = _settings != null ? new SerializedObject(_settings) : null;
            DebugController.SetSettings(_settings);
        }
        
        #endregion
    }
}
