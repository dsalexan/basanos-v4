using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing geometry feature inspector and editing controls.
    /// Handles Craton, ContinentalCrust, and OceanicCrust features.
    /// </summary>
    public partial class FeatureToolsWindow {
        #region Geometry Feature State
        
        // Growth parameters
        private float _growthRandomness = 0.0f;
        private int _boundaryRadius = 1;
        private int _selectionRadius = 1;
        
        // Cached feature stats
        private string _cachedFeatureId;
        private int _cachedCellCount;
        private double _cachedAreaKm2;
        private int _cachedPolygonCount;
        private bool _featureStatsDirty;
        
        // Auto-apply changes toggle
        private bool _applyChangesAutomatically = false;
        
        #endregion
        
        #region Selected Feature Section
        
        /// <summary>
        /// Draws the selected feature inspector section.
        /// </summary>
        void DrawSelectedFeatureSection() {
            if (SelectedFeature == null) return;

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

            if (SelectedFeature == null) {
                EditorGUILayout.HelpBox("No feature selected. Select a feature from the list below or create a new one.", MessageType.Info);
                
                DrawCreateFeatureSection();
            } else {
                DrawFeatureInspector(SelectedFeature);
                DrawHierarchySection(SelectedFeature);
                
                EditorGUILayout.Space(5);
                
                // Only show geometry operations for geometry features (not drivers)
                bool isGeometry = IsGeometryFeature(SelectedFeature);
                bool isDriver = IsDriverFeature(SelectedFeature);
                
                if (isDriver) {
                    // Show driver-specific controls when a driver feature is selected
                    EditorGUILayout.Space(10);
                    DrawSelectedDriverControls();
                } else if (isGeometry) {
                    // Growth controls
                    _growthRandomness = EditorGUILayout.Slider(new GUIContent("Growth Randomness", "0 = perfect circle, 1 = random walk up to radius"), _growthRandomness, 0f, 1f);
                    
                    EditorGUILayout.Space(10);
                    
                    // Boundary Operations
                    EditorGUILayout.LabelField("Boundary Operations", EditorStyles.boldLabel);
                    _boundaryRadius = EditorGUILayout.IntSlider("Radius", _boundaryRadius, 1, 25);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Shrink", GUILayout.ExpandWidth(true))) {
                        if (FeatureOperations.ShrinkFeatureRing(SelectedFeature, _boundaryRadius, _growthRandomness, _planetSettings)) {
                            _featureStatsDirty = true;
                            ApplyChangesIfAuto();
                            SceneView.RepaintAll();
                        }
                    }
                    if (GUILayout.Button("Grow", GUILayout.ExpandWidth(true))) {
                        if (FeatureOperations.GrowFeatureRing(SelectedFeature, _boundaryRadius, _growthRandomness, _planetSettings)) {
                            _featureStatsDirty = true;
                            ApplyChangesIfAuto();
                            SceneView.RepaintAll();
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                    
                    EditorGUILayout.Space(5);
                    
                    // Selection Operations
                    EditorGUILayout.LabelField("Selection Operations", EditorStyles.boldLabel);
                    bool hasSelection = _currentSelectionCells != null && _currentSelectionCells.Count > 0;
                    EditorGUI.BeginDisabledGroup(!hasSelection);
                    _selectionRadius = EditorGUILayout.IntSlider("Radius", _selectionRadius, 1, 25);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Shrink", GUILayout.ExpandWidth(true))) {
                        if (FeatureOperations.ShrinkFromSelection(SelectedFeature, _currentSelectionCells, _selectionRadius, _growthRandomness, _planetSettings)) {
                            _featureStatsDirty = true;
                            ApplyChangesIfAuto();
                            SceneView.RepaintAll();
                        }
                    }
                    if (GUILayout.Button("Grow", GUILayout.ExpandWidth(true))) {
                        if (FeatureOperations.GrowFromSelection(SelectedFeature, _currentSelectionCells, _selectionRadius, _growthRandomness, _planetSettings)) {
                            _featureStatsDirty = true;
                            ApplyChangesIfAuto();
                            SceneView.RepaintAll();
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                    EditorGUI.EndDisabledGroup();
                    if (!hasSelection) {
                        EditorGUILayout.LabelField("(Select cells using Interaction tools)", EditorStyles.miniLabel);
                    }
                    
                    EditorGUILayout.Space(5);
                    
                // Kinematic drivers section removed

                }
                
                EditorGUILayout.Space();

                _applyChangesAutomatically = EditorGUILayout.Toggle(
                    new GUIContent("Apply Changes Automatically", "When enabled, any change to the feature automatically applies changes."), 
                    _applyChangesAutomatically);
                
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Apply Changes")) {
                    ApplyChangesToFeature(SelectedFeature, "Apply Feature Changes");
                }
                if (GUILayout.Button("Delete Feature")) {
                    if (EditorUtility.DisplayDialog("Delete Feature", $"Are you sure you want to delete feature {SelectedFeature.ID}?", "Delete", "Cancel")) {
                        Undo.RecordObject(featuresManager, "Delete Feature");
                        featuresManager.RemoveFeature(SelectedFeature);
                        _interactionController?.ClearSelectedFeature();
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
        /// Checks if the feature is a geometry feature that has cells/polygons.
        /// </summary>
        bool IsGeometryFeature(Feature feature) {
            if (feature == null) return false;
            return feature.Type == FeatureType.Craton ||
                   feature.Type == FeatureType.ContinentalCrust ||
                   feature.Type == FeatureType.OceanicCrust ||
                   // feature.Type == FeatureType.Rift ||
                   // feature.Type == FeatureType.SubductionZone ||
                   // feature.Type == FeatureType.Island ||
                   // feature.Type == FeatureType.Container;
                   feature.Type.IsContainer();
        }
        
        #endregion

        #region Feature Inspector
        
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
                ApplyChangesIfAuto();
            }

            EditorGUILayout.Space(5);
            
            // Feature Info section - show dirty indicator if stats are stale
            string infoLabel = _featureStatsDirty ? "Feature Info (outdated)" : "Feature Info";
            EditorGUILayout.LabelField(infoLabel, EditorStyles.boldLabel);
            
            // Refresh cache if needed (different feature or first time)
            if (_cachedFeatureId != feature.ID) {
                RefreshFeatureStats(feature);
            }
            
            // Cells row with refresh button
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Cells:", _cachedCellCount.ToString("N0"));
            if (GUILayout.Button(_featureStatsDirty ? "↻*" : "↻", GUILayout.Width(30))) RefreshFeatureStats(feature);
            EditorGUILayout.EndHorizontal();
            
            // Area row with refresh button
            double earthPercent = _cachedAreaKm2 / 510.1e6 * 100;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Area:", $"{_cachedAreaKm2:N0} km² ({earthPercent:F2}% of Earth)");
            if (GUILayout.Button(_featureStatsDirty ? "↻*" : "↻", GUILayout.Width(30))) RefreshFeatureStats(feature);
            EditorGUILayout.EndHorizontal();
            
            // Polygons row with refresh button
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Polygons:", _cachedPolygonCount.ToString());
            if (GUILayout.Button(_featureStatsDirty ? "↻*" : "↻", GUILayout.Width(30))) RefreshFeatureStats(feature);
            EditorGUILayout.EndHorizontal();
            
            bool isActive = feature.TemporalRange.IsActiveAtTime(_timelineValue);
            EditorGUILayout.LabelField("Status:", isActive ? "Active" : "Inactive");
            
            // Draw FeatureObject-specific settings if available
            DrawFeatureObjectSettings(feature);
        }
        
        /// <summary>
        /// Refreshes cached feature statistics.
        /// </summary>
        void RefreshFeatureStats(Feature feature) {
            int resolution = _planetSettings?.GetResolution() ?? 4;
            _cachedFeatureId = feature.ID;
            _cachedCellCount = FeatureDataCache.GetCellCount(feature, resolution);
            _cachedAreaKm2 = FeatureDataCache.GetAreaKm2(feature, resolution);
            _cachedPolygonCount = feature.SphericalPolygons.Count;
            _featureStatsDirty = false;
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
            
            EditorGUI.BeginChangeCheck();
            
            feature.UsePlanetSettings = EditorGUILayout.Toggle(new GUIContent("Use Planet Settings", "When enabled, uses the color mode from PlanetSettings instead of the local setting."), feature.UsePlanetSettings);
            
            // Mesh Mode - currently still on FeatureObject as it's a transient view setting? 
            // Actually request said "UI and feature config/data", so maybe Mesh Mode should also be in Feature? 
            // The user explicitly mentioned "Cell Coloring part". 
            // MeshMode is about generation (Cells vs Raw). 
            // Let's keep MeshMode on FeatureObject for now as it wasn't explicitly requested to be moved, 
            // ONLY coloring was requested.
            // BUT, looking at FeatureObject.cs, we didn't add MeshMode to Feature.cs.
            // So we must continue to edit MeshMode on FeatureObject.
            
            var serializedObject = new SerializedObject(featureObject);
            serializedObject.Update();
            var meshModeProp = serializedObject.FindProperty("_meshMode");
            EditorGUILayout.PropertyField(meshModeProp, new GUIContent("Mesh Mode", "How the mesh is generated. Cells = cell grids with edges. RawPolygons = simple polygon triangulation."));
            serializedObject.ApplyModifiedProperties();

            // Only show color mode dropdown if not using planet settings
            using (new EditorGUI.DisabledGroupScope(feature.UsePlanetSettings)) {
                feature.CellColorMode = (PlanetMeshSettings.CellColorMode)EditorGUILayout.EnumPopup(new GUIContent("Cell Color Mode", "Method for determining cell colors when not using planet settings."), feature.CellColorMode);
            }
            
            feature.EdgeColorMode = (PlanetMeshSettings.EdgeColorMode)EditorGUILayout.EnumPopup(new GUIContent("Edge Color Mode", "Method for determining edge colors between cells."), feature.EdgeColorMode);
            feature.EdgeInsetPercentage = EditorGUILayout.Slider(new GUIContent("Edge Inset", "Inset distance for cell edge borders (in radians on unit sphere)."), feature.EdgeInsetPercentage, 0.01f, 0.5f);
            
            if (EditorGUI.EndChangeCheck()) {
                EditorUtility.SetDirty(FeaturesManager.Instance);
                
                // Regenerate mesh with new settings
                if (_planetSettings != null) {
                    featureObject.UpdateVisualization(_planetSettings.GetResolution(), _planetSettings.GetRadius());
                    SceneView.RepaintAll();
                }
            }
        }
        
        #endregion
        
        /// <summary>
        /// Applies changes to the feature, handling undo, dirty flags, and visualization updates.
        /// </summary>
        void ApplyChangesToFeature(Feature feature, string undoName) {
            if (feature == null) return;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            Undo.RecordObject(featuresManager, undoName);
            
            // Also record undo for the FeatureObject to capture visualization settings
            var featureObject = GetFeatureObject(feature.ID);
            if (featureObject != null) {
                Undo.RecordObject(featureObject, undoName);
                EditorUtility.SetDirty(featureObject);
            }
            
            // IMPORTANT: Invalidate the static feature color cache so new colors are picked up
            CellColor.InvalidateFeatureColorCache();
            CellColor.InvalidatePlateColorCache();
            
            featuresManager.UpdateFeatureVisualization(feature.ID);
            EditorUtility.SetDirty(featuresManager);
            SceneView.RepaintAll();
            
            // Only log if explicit (not auto) - handled by caller context if really needed, 
            // but for now let's keep it quiet for auto to avoid spam.
            if (undoName == "Apply Feature Changes") {
                 Debug.Log($"Applied changes to feature {feature.ID}");
            }
        }

        #region Apply Changes Helper
        
        /// <summary>
        /// Applies changes if auto-apply is enabled.
        /// </summary>
        void ApplyChangesIfAuto() {
            if (!_applyChangesAutomatically || SelectedFeature == null) return;
            ApplyChangesToFeature(SelectedFeature, "Auto Apply Feature Changes");
        }
        
        #endregion
    }
}
