using System.Collections.Generic;
using System.Linq;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Editor window for managing geological features and timeline.
    /// Provides tools for creating, editing, and visualizing features.
    /// </summary>
    public class FeatureToolsWindow : EditorWindow {
        private Vector2 _scrollPos;
        private InteractionManager _interactionManager;
        private InteractionController _interactionController;
        private PlanetSettings _planetSettings;
        private double _timelineValue = 0.0;
        private FeatureType _filterType = FeatureType.Craton;
        private Feature _selectedFeature;
        private bool _timelineFoldout = true;
        private bool _selectedFeatureFoldout = true;
        private bool _featuresByTypeFoldout = true;
        private bool _selectionInfoFoldout = true;
        
        // Cached selection info from interaction
        private CellRegionSpec? _currentSelection;
        private HashSet<int> _currentSelectionCells;
        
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

            AutoFindInteractionTargets();
            SubscribeInteractionEvents();
            _currentSelection = GetCurrentSelectionSpec();
        }

        void OnDisable() {
            UnsubscribeInteractionEvents();
        }

        /// <summary>
        /// Handles selection changes from InteractionController.
        /// </summary>
        void HandleSelectionChanged(CellRegionSpec? selection, HashSet<int> cells) {
            _currentSelection = selection;
            _currentSelectionCells = cells;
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

            if (_interactionController == null) {
                EditorGUILayout.HelpBox("InteractionController not found. Open Interaction window or assign one in the scene.", MessageType.Warning);
            } else if (!_interactionController.IsEnabled) {
                EditorGUILayout.HelpBox("Selection is disabled. Enable it via Interaction tools to use selection features.", MessageType.Warning);
            } else if (_currentSelection == null || _currentSelectionCells == null || _currentSelectionCells.Count == 0) {
                EditorGUILayout.HelpBox("No cell selection available. Use Interaction tools to pick a cell.", MessageType.Info);
            } else {
                EditorGUILayout.LabelField("Selection Type:", _currentSelection.Value.Mode.ToString());
                EditorGUILayout.LabelField("Vertex:", $"R{_currentSelection.Value.Vertex.Resolution}:F{_currentSelection.Value.Vertex.Face} ({_currentSelection.Value.Vertex.i}, {_currentSelection.Value.Vertex.j})");
                
                var dual = Basanos.Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(_currentSelection.Value.Vertex.Resolution);
                var cell = dual.GetCellByVertex(_currentSelection.Value.Vertex);
                
                EditorGUILayout.LabelField("Cell:", $"#{cell.Index}");
                EditorGUILayout.LabelField("Selected Cells:", _currentSelectionCells.Count.ToString());
                
                if (_currentSelection.Value.Mode == CellRegionSpec.RegionMode.Growth && _currentSelection.Value.GrowthOptions.HasValue) {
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
                EditorGUILayout.LabelField($"Active Features: {(featuresManager != null ? featuresManager.Features.Count(f => f.TemporalRange.IsActiveAtTime(_timelineValue)) : 0)}");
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
                
                EditorGUILayout.BeginHorizontal();
                // if (GUILayout.Button("Shrink", GUILayout.ExpandWidth(true))) ShrinkFeature(_selectedFeature);
                // if (GUILayout.Button("Grow", GUILayout.ExpandWidth(true))) GrowFeature(_selectedFeature);
                if (GUILayout.Button("Shrink", GUILayout.ExpandWidth(true))) if (FeatureOperations.ShrinkFeatureRing(_selectedFeature, _growthRandomness, _planetSettings)) SceneView.RepaintAll();
                if (GUILayout.Button("Grow", GUILayout.ExpandWidth(true))) if (FeatureOperations.GrowFeatureRing(_selectedFeature, _growthRandomness, _planetSettings)) SceneView.RepaintAll();
                EditorGUILayout.EndHorizontal();
                
                EditorGUILayout.Space(5);
                EditorGUILayout.Space();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Apply Changes")) {
                    Undo.RecordObject(featuresManager, "Apply Feature Changes");
                    
                    // Also record undo for the FeatureObject to capture visualization settings
                    var featureObject = GetFeatureObject(_selectedFeature.ID);
                    if (featureObject != null) {
                        Undo.RecordObject(featureObject, "Apply Feature Changes");
                        EditorUtility.SetDirty(featureObject);
                    }
                    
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
            feature.TemporalRange.StartTimestamp = EditorGUILayout.DoubleField("Start Time (Ma)", feature.TemporalRange.StartTimestamp);
            feature.TemporalRange.EndTimestamp = EditorGUILayout.DoubleField("End Time (Ma)", feature.TemporalRange.EndTimestamp);
            feature.VisualColor = EditorGUILayout.ColorField("Visual Color", feature.VisualColor);
            
            if (EditorGUI.EndChangeCheck()) {
                EditorUtility.SetDirty(FeaturesManager.Instance);
            }

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField($"Polygon Vertices: {feature.SphericalPolygon?.Count ?? 0}");
            
            bool isActive = feature.TemporalRange.IsActiveAtTime(_timelineValue);
            EditorGUILayout.LabelField("Status:", isActive ? "Active" : "Inactive");
            
            // Draw FeatureObject-specific settings if available
            DrawFeatureObjectSettings(feature);
        }
        
        /// <summary>
        /// Draws the FeatureObject visualization settings for a feature.
        /// </summary>
        void DrawFeatureObjectSettings(Feature feature) {
            var featureObject = GetFeatureObject(feature.ID);
            if (featureObject == null) {
                EditorGUILayout.HelpBox("FeatureObject not active. Feature may not be visible at current time.", MessageType.Info);
                return;
            }
            
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Visualization Settings", EditorStyles.boldLabel);
            
            var serializedObject = new SerializedObject(featureObject);
            serializedObject.Update();
            
            var usePlanetSettingsProp = serializedObject.FindProperty("_usePlanetSettings");
            var colorModeProp = serializedObject.FindProperty("_colorMode");
            var edgeColorModeProp = serializedObject.FindProperty("_edgeColorMode");
            var edgeInsetDistanceProp = serializedObject.FindProperty("_edgeInsetDistance");
            
            EditorGUI.BeginChangeCheck();
            
            EditorGUILayout.PropertyField(usePlanetSettingsProp, new GUIContent("Use Planet Settings", "When enabled, uses the color mode from PlanetSettings instead of the local setting."));
            
            // Only show color mode dropdown if not using planet settings
            using (new EditorGUI.DisabledGroupScope(usePlanetSettingsProp.boolValue)) {
                EditorGUILayout.PropertyField(colorModeProp, new GUIContent("Cell Color Mode", "Method for determining cell colors when not using planet settings."));
            }
            
            EditorGUILayout.PropertyField(edgeColorModeProp, new GUIContent("Edge Color Mode", "Method for determining edge colors between cells."));
            EditorGUILayout.PropertyField(edgeInsetDistanceProp, new GUIContent("Edge Inset", "Inset distance for cell edge borders (in radians on unit sphere)."));
            
            if (EditorGUI.EndChangeCheck()) {
                serializedObject.ApplyModifiedProperties();
                
                // Regenerate mesh with new settings
                if (_planetSettings != null) {
                    featureObject.UpdateVisualization(_planetSettings.GetResolution(), _planetSettings.GetRadius());
                    SceneView.RepaintAll();
                }
            }
        }
        
        /// <summary>
        /// Finds the FeatureObject for a given feature ID.
        /// </summary>
        FeatureObject GetFeatureObject(string featureID) {
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return null;
            
            var featureObjects = featuresManager.GetComponentsInChildren<FeatureObject>();
            foreach (var fo in featureObjects) {
                if (fo.FeatureID == featureID) return fo;
            }
            return null;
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
                    
                    bool isActive = feature.TemporalRange.IsActiveAtTime(_timelineValue);
                    string statusIcon = isActive ? "✓" : "○";
                    
                    if (GUILayout.Button($"{statusIcon} {feature.ID.Substring(0, 8)}... [{feature.TemporalRange.StartTimestamp:F1}-{feature.TemporalRange.EndTimestamp:F1}Ma]", GUILayout.Height(25))) {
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
            var newFeature = FeatureOperations.CreateNewFeature(_filterType, _timelineValue, _interactionController, _planetSettings);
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
            if (_selectedFeature == null) {
                EditorUtility.DisplayDialog("No Feature", "No feature selected to grow.", "OK");
                return;
            }

            if (_currentSelection == null || _currentSelectionCells == null || _currentSelectionCells.Count == 0) {
                EditorUtility.DisplayDialog("No Selection", "No cell selection available. Use Interaction tools to select a cell first.", "OK");
                return;
            }

            if (FeatureOperations.GrowFeatureFromProbe(_selectedFeature, _growthRadius, _growthRandomness, _planetSettings)) SceneView.RepaintAll();
        }

        #region Interaction Helpers
        void AutoFindInteractionTargets() {
            _planetSettings ??= TryGetPlanetSettings();
            _interactionManager ??= FindFirstObjectByType<InteractionManager>();
            _interactionController ??= _interactionManager != null ? _interactionManager.controller : FindFirstObjectByType<InteractionController>();
            _currentSelection = GetCurrentSelectionSpec();
            _currentSelectionCells = _interactionController != null ? _interactionController.SelectedRegionCells : null;
        }

        void SubscribeInteractionEvents() {
            if (_interactionController == null) return;
            _interactionController.SelectedRegionChanged += HandleSelectionChanged;
        }

        void UnsubscribeInteractionEvents() {
            if (_interactionController == null) return;
            _interactionController.SelectedRegionChanged -= HandleSelectionChanged;
        }

        CellRegionSpec? GetCurrentSelectionSpec() {
            if (_interactionController == null) return null;
            if (_interactionController.SelectedRegionCells != null && _interactionController.SelectedRegionCells.Count > 0)
                return _interactionController.SelectedRegionSpec;
            if (_interactionController.HoveredRegionCells != null && _interactionController.HoveredRegionCells.Count > 0)
                return _interactionController.HoveredRegionSpec;
            return null;
        }

        PlanetSettings TryGetPlanetSettings() {
            return PlanetSettings.GetInstance();
        }
        #endregion
    }
}
