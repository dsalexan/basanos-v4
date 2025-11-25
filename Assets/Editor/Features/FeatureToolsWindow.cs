using System.Linq;
using Basanos.Runtime;
using Basanos.Runtime.Features;
using Basanos.Runtime.Selection;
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
        private bool _selectionInfoFoldout = true;
        
        // Cached selection info from SelectionState
        private CellCollection? _currentSelection;
        
        // Growth parameters
        private float _growthRandomness = 0.0f;
        private int _growthRadius = 5;

        [MenuItem("Tools/Features/Feature Tools")]
        public static void ShowWindow() {
            var window = GetWindow<FeatureToolsWindow>("Feature Tools");
            window.minSize = new Vector2(350, 500);
            window.Show();
        }

        void OnEnable() {
            // Load initial timeline value
            if (Timeline.Instance != null) _timelineValue = Timeline.Instance.CurrentTime;
            
            // Subscribe to selection events
            SelectionState.OnSelectionChanged += HandleSelectionChanged;
            SelectionState.OnEnabledChanged += HandleSelectionEnabledChanged;
            
            // Initialize current selection
            _currentSelection = SelectionState.GetCurrentSelection();
        }

        void OnDisable() {
            // Unsubscribe from selection events
            SelectionState.OnSelectionChanged -= HandleSelectionChanged;
            SelectionState.OnEnabledChanged -= HandleSelectionEnabledChanged;
        }

        /// <summary>
        /// Handles selection changes from SelectionState.
        /// </summary>
        void HandleSelectionChanged(CellCollection? selection) {
            _currentSelection = selection;
            Repaint();
        }

        /// <summary>
        /// Handles enabled state changes from SelectionState.
        /// </summary>
        void HandleSelectionEnabledChanged(bool enabled) {
            _currentSelection = SelectionState.GetCurrentSelection();
            Repaint();
        }

        void OnGUI() {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawHeader();
            DrawSelectionInfoSection();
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
        /// Draws the selection info section.
        /// </summary>
        void DrawSelectionInfoSection() {
            _selectionInfoFoldout = EditorGUILayout.Foldout(_selectionInfoFoldout, "Selection", true, EditorStyles.foldoutHeader);
            if (!_selectionInfoFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            if (!SelectionState.IsEnabled) {
                EditorGUILayout.HelpBox("Selection is disabled. Enable it in ICS Tools window to use selection features.", MessageType.Warning);
            } else if (_currentSelection == null) {
                EditorGUILayout.HelpBox("No cell selection available. Select a cell in ICS Tools window to use it here.", MessageType.Info);
            } else {
                EditorGUILayout.LabelField("Selection Type:", _currentSelection.Value.Type.ToString());
                EditorGUILayout.LabelField("Vertex:", $"R{_currentSelection.Value.Vertex.Resolution}:F{_currentSelection.Value.Vertex.Face} ({_currentSelection.Value.Vertex.i}, {_currentSelection.Value.Vertex.j})");
                
                if (_currentSelection.Value.Type == CellCollection.CollectionType.Growth && _currentSelection.Value.GrowthOptions.HasValue) {
                    var growth = _currentSelection.Value.GrowthOptions.Value;
                    EditorGUILayout.LabelField("Growth Radius:", growth.radius.ToString());
                    EditorGUILayout.LabelField("Randomness:", growth.randomness.ToString("F2"));
                }
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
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
                
                // Growth controls
                _growthRandomness = EditorGUILayout.Slider(new GUIContent("Growth Randomness", "0 = perfect circle, 1 = random walk up to radius"), _growthRandomness, 0f, 1f);
                
                EditorGUILayout.BeginHorizontal();
                _growthRadius = EditorGUILayout.IntField("Growth Radius (cells)", _growthRadius);
                if (GUILayout.Button("Grow Feature", GUILayout.Width(120))) GrowFeatureFromProbe();
                EditorGUILayout.EndHorizontal();
                
                EditorGUILayout.Space(5);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Apply Changes")) {
                    Undo.RecordObject(featuresManager, "Apply Feature Changes");
                    featuresManager.UpdateFeatureVisualization(_selectedFeature.ID);
                    EditorUtility.SetDirty(featuresManager);
                    SceneView.RepaintAll();
                    Debug.Log($"Applied changes to feature {_selectedFeature.ID}");
                }
                if (GUILayout.Button("Delete Feature")) {
                    if (EditorUtility.DisplayDialog("Delete Feature", $"Are you sure you want to delete feature {_selectedFeature.ID}?", "Delete", "Cancel")) {
                        Undo.RecordObject(featuresManager, "Delete Feature");
                        featuresManager.RemoveFeature(_selectedFeature);
                        _selectedFeature = null;
                        EditorUtility.SetDirty(featuresManager);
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
            EditorGUILayout.LabelField($"Polygon Vertices: {feature.SphericalPolygon?.Count ?? 0}");
            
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
            var newFeature = FeatureOperations.CreateNewFeature(_filterType, _timelineValue);
            if (newFeature != null) {
                _selectedFeature = newFeature;
                _selectedFeatureFoldout = true;
                SceneView.RepaintAll();
            }
        }

        /// <summary>
        /// Grows the selected feature from the current selection.
        /// Uses hexagonal cell expansion with the selected cell collection.
        /// </summary>
        void GrowFeatureFromProbe() {
            var selection = SelectionState.GetCurrentSelection();
            if (selection == null) {
                EditorUtility.DisplayDialog("No Selection", "No cell selection available. Select a cell in ICS Tools window first.", "OK");
                return;
            }

            if (FeatureOperations.GrowFeatureFromProbe(_selectedFeature, selection.Value, _growthRadius, _growthRandomness)) SceneView.RepaintAll();
        }
    }
}
