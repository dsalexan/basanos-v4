using System.Linq;
using Basanos.Runtime.Features;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Editor window for managing geological features and timeline.
    /// Provides tools for creating, editing, and visualizing features.
    /// </summary>
    public class FeatureToolsWindow : EditorWindow {
        private Vector2 _scrollPos;
        private double _timelineValue = 0.0;
        private FeatureType _filterType = FeatureType.Craton;
        private Feature _selectedFeature;
        private bool _timelineFoldout = true;
        private bool _selectedFeatureFoldout = true;
        private bool _featuresByTypeFoldout = true;

        [MenuItem("Tools/Features/Feature Tools")]
        public static void ShowWindow() {
            var window = GetWindow<FeatureToolsWindow>("Feature Tools");
            window.minSize = new Vector2(350, 500);
            window.Show();
        }

        void OnEnable() {
            // Load initial timeline value
            if (Timeline.Instance != null) _timelineValue = Timeline.Instance.CurrentTime;
        }

        void OnGUI() {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawHeader();
            DrawTimelineSection();
            DrawSelectedFeatureSection();
            DrawFeaturesByTypeSection();

            EditorGUILayout.EndScrollView();
        }

        /// <summary>
        /// Draws the header section.
        /// </summary>
        void DrawHeader() {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Feature Tools", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox("Manage geological features and timeline. Features are dynamically created/destroyed based on the current time.", MessageType.Info);
            EditorGUILayout.Space(10);
        }

        /// <summary>
        /// Draws the timeline control section.
        /// </summary>
        void DrawTimelineSection() {
            _timelineFoldout = EditorGUILayout.Foldout(_timelineFoldout, "Timeline", true, EditorStyles.foldoutHeader);
            if (!_timelineFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            // Check if managers exist in scene
            var timeline = Timeline.Instance;
            var featuresManager = FeaturesManager.Instance;

            if (timeline == null) {
                EditorGUILayout.HelpBox("Timeline not found in scene. Click 'Create Timeline' to add it.", MessageType.Warning);
                if (GUILayout.Button("Create Timeline")) {
                    var go = new GameObject("Timeline");
                    go.AddComponent<Timeline>();
                    Undo.RegisterCreatedObjectUndo(go, "Create Timeline");
                }
            } else {
                EditorGUI.BeginChangeCheck();
                _timelineValue = EditorGUILayout.DoubleField("Current Time (Ma)", _timelineValue);
                if (EditorGUI.EndChangeCheck()) {
                    timeline.CurrentTime = _timelineValue;
                    SceneView.RepaintAll();
                }

                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField($"Active Features: {(featuresManager != null ? featuresManager.Features.Count(f => f.IsActiveAtTime(_timelineValue)) : 0)}");
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// Draws the selected feature inspector section.
        /// </summary>
        void DrawSelectedFeatureSection() {
            _selectedFeatureFoldout = EditorGUILayout.Foldout(_selectedFeatureFoldout, "Selected Feature", true, EditorStyles.foldoutHeader);
            if (!_selectedFeatureFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                EditorGUILayout.HelpBox("FeaturesManager not found in scene.", MessageType.Warning);
                if (GUILayout.Button("Create FeaturesManager")) {
                    var go = new GameObject("FeaturesManager");
                    go.AddComponent<FeaturesManager>();
                    Undo.RegisterCreatedObjectUndo(go, "Create FeaturesManager");
                }
                EditorGUI.indentLevel--;
                return;
            }

            if (_selectedFeature == null) {
                EditorGUILayout.HelpBox("No feature selected. Select a feature from the list below or create a new one.", MessageType.Info);
                
                if (GUILayout.Button("Create New Feature", GUILayout.Height(30))) CreateNewFeature();
            } else {
                DrawFeatureInspector(_selectedFeature);
                
                EditorGUILayout.Space(5);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Apply Changes")) {
                    featuresManager.UpdateFeatureVisualization(_selectedFeature.ID);
                    SceneView.RepaintAll();
                }
                if (GUILayout.Button("Delete Feature")) {
                    if (EditorUtility.DisplayDialog("Delete Feature", $"Are you sure you want to delete feature {_selectedFeature.ID}?", "Delete", "Cancel")) {
                        featuresManager.RemoveFeature(_selectedFeature);
                        _selectedFeature = null;
                        SceneView.RepaintAll();
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// Draws the inspector for a specific feature.
        /// </summary>
        void DrawFeatureInspector(Feature feature) {
            EditorGUILayout.LabelField("ID:", feature.ID);
            
            EditorGUI.BeginChangeCheck();
            feature.Type = (FeatureType)EditorGUILayout.EnumPopup("Type", feature.Type);
            feature.StartTimestamp = EditorGUILayout.DoubleField("Start Time (Ma)", feature.StartTimestamp);
            feature.EndTimestamp = EditorGUILayout.DoubleField("End Time (Ma)", feature.EndTimestamp);
            feature.VisualColor = EditorGUILayout.ColorField("Visual Color", feature.VisualColor);
            
            if (EditorGUI.EndChangeCheck()) {
                EditorUtility.SetDirty(FeaturesManager.Instance);
            }

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField($"Polygon Vertices: {feature.Polygon?.VertexCount ?? 0}");
            
            bool isActive = feature.IsActiveAtTime(_timelineValue);
            EditorGUILayout.LabelField("Status:", isActive ? "Active" : "Inactive");
        }

        /// <summary>
        /// Draws the features-by-type list section.
        /// </summary>
        void DrawFeaturesByTypeSection() {
            _featuresByTypeFoldout = EditorGUILayout.Foldout(_featuresByTypeFoldout, "Features by Type", true, EditorStyles.foldoutHeader);
            if (!_featuresByTypeFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                EditorGUILayout.HelpBox("FeaturesManager not found in scene.", MessageType.Warning);
                EditorGUI.indentLevel--;
                return;
            }

            _filterType = (FeatureType)EditorGUILayout.EnumPopup("Filter Type", _filterType);
            
            EditorGUILayout.Space(5);
            
            var filteredFeatures = featuresManager.GetFeaturesByType(_filterType);
            
            if (filteredFeatures.Count == 0) {
                EditorGUILayout.HelpBox($"No features of type {_filterType} found.", MessageType.Info);
            } else {
                EditorGUILayout.LabelField($"{_filterType} Features ({filteredFeatures.Count}):", EditorStyles.boldLabel);
                
                foreach (var feature in filteredFeatures) {
                    EditorGUILayout.BeginHorizontal();
                    
                    bool isActive = feature.IsActiveAtTime(_timelineValue);
                    string statusIcon = isActive ? "✓" : "○";
                    
                    if (GUILayout.Button($"{statusIcon} {feature.ID.Substring(0, 8)}... [{feature.StartTimestamp:F1}-{feature.EndTimestamp:F1}Ma]", GUILayout.Height(25))) {
                        _selectedFeature = feature;
                        _selectedFeatureFoldout = true;
                    }
                    
                    EditorGUILayout.EndHorizontal();
                }
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// Creates a new feature with default values.
        /// </summary>
        void CreateNewFeature() {
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;

            var newFeature = new Feature {
                Type = _filterType,
                StartTimestamp = _timelineValue,
                EndTimestamp = _timelineValue + 100.0,
                VisualColor = GetDefaultColorForType(_filterType)
            };

            // Create a simple test polygon (triangle)
            var polygon = new SpherePolygon();
            polygon.AddVertex(new Basanos.ICS.Runtime.Base.Double3(1, 0, 0));
            polygon.AddVertex(new Basanos.ICS.Runtime.Base.Double3(0.866, 0.5, 0));
            polygon.AddVertex(new Basanos.ICS.Runtime.Base.Double3(0.866, -0.5, 0));
            newFeature.Polygon = polygon;

            featuresManager.AddFeature(newFeature);
            _selectedFeature = newFeature;
            _selectedFeatureFoldout = true;

            Undo.RecordObject(featuresManager, "Create Feature");
            EditorUtility.SetDirty(featuresManager);
            SceneView.RepaintAll();

            Debug.Log($"Created new {_filterType} feature with ID: {newFeature.ID}");
        }

        /// <summary>
        /// Gets the default color for a feature type.
        /// </summary>
        Color GetDefaultColorForType(FeatureType type) {
            return type switch {
                FeatureType.Craton => new Color(0.8f, 0.6f, 0.4f),
                FeatureType.ContinentalCrust => new Color(0.4f, 0.7f, 0.4f),
                FeatureType.OceanicCrust => new Color(0.3f, 0.5f, 0.8f),
                _ => Color.gray
            };
        }
    }
}

