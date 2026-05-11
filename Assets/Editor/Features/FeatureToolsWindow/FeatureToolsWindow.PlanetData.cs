using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing planet data import UI.
    /// </summary>
    public partial class FeatureToolsWindow {
        #region Planet Data State

        // Transient reference (not persisted)
        private PlanetDataStore _planetDataStore;

        // Note: TargetMeshMode is now in State container

        #endregion

        #region Planet Data Section

        /// <summary>
        /// Draws the planet data import section with buttons for creating features from data.
        /// </summary>
        void DrawPlanetDataSection() {
            var planetDataFoldout = State.GetFoldout("planetData", true);
            planetDataFoldout = EditorGUILayout.Foldout(planetDataFoldout, "Planet Data", true, EditorStyles.foldoutHeader);
            State.SetFoldout("planetData", planetDataFoldout);
            if (!planetDataFoldout) return;
            
            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);
            
            // Data store field
            EditorGUI.BeginChangeCheck();
            _planetDataStore = (PlanetDataStore)EditorGUILayout.ObjectField(
                "Data Store", 
                _planetDataStore, 
                typeof(PlanetDataStore), 
                false);
            if (EditorGUI.EndChangeCheck() && _planetDataStore != null) {
                EditorGUILayout.HelpBox($"Loaded data store with {_planetDataStore.CellCount} cells at resolution {_planetDataStore.DataResolution}.", MessageType.Info);
            }
            
            EditorGUILayout.Space(5);
            
            // Create features from data button
            EditorGUI.BeginDisabledGroup(_planetDataStore == null || !_planetDataStore.HasData);
            if (GUILayout.Button("Create Features from Planet Data", GUILayout.Height(28))) {
                CreateFeaturesFromPlanetData();
            }
            EditorGUI.EndDisabledGroup();
            
            if (_planetDataStore == null) {
                EditorGUILayout.HelpBox("Assign a PlanetDataStore to create features from planet data.", MessageType.Info);
            }
            
            EditorGUILayout.Space(5);
            
            // Remove all features button
            var featuresManager = FeaturesManager.Instance;
            int featureCount = featuresManager != null ? CountAllFeatures(featuresManager) : 0;
            
            EditorGUI.BeginDisabledGroup(featuresManager == null || featureCount == 0);
            GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
            if (GUILayout.Button($"Remove All Features ({featureCount})", GUILayout.Height(24))) {
                RemoveAllFeaturesWithConfirmation();
            }
            GUI.backgroundColor = Color.white;
            EditorGUI.EndDisabledGroup();
            
            EditorGUILayout.Space(10);
            
            // Mesh Mode Tools Section
            DrawMeshModeSection(featuresManager, featureCount);
            
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(5);
        }
        
        #endregion
        
        #region Mesh Mode Section
        
        /// <summary>
        /// Draws the mesh mode tools section for batch updating feature mesh modes.
        /// </summary>
        void DrawMeshModeSection(FeaturesManager featuresManager, int featureCount) {
            var meshModeFoldout = State.GetFoldout("meshMode", true);
            meshModeFoldout = EditorGUILayout.Foldout(meshModeFoldout, "Mesh Mode Tools", true, EditorStyles.foldoutHeader);
            State.SetFoldout("meshMode", meshModeFoldout);
            if (!meshModeFoldout) return;

            EditorGUILayout.Space(3);

            // Mesh mode dropdown
            State.TargetMeshMode = (PlanetMeshSettings.FeatureMeshMode)EditorGUILayout.EnumPopup(
                new GUIContent("Target Mode", "The mesh generation mode to apply to all features."),
                State.TargetMeshMode);
            
            EditorGUILayout.Space(3);
            
            // Update all features button
            EditorGUI.BeginDisabledGroup(featuresManager == null || featureCount == 0);
            if (GUILayout.Button($"Update All Features Mesh Mode ({featureCount})", GUILayout.Height(24))) {
                SetAllFeaturesMeshMode();
            }
            EditorGUI.EndDisabledGroup();
            
            EditorGUILayout.HelpBox(
                "Cells: Detailed cell grid with directed edge bands and the perimeter ribbon.\nRawPolygons: Simpler fill triangulation with the same perimeter ribbon, but without the internal cell-edge bands.", 
                MessageType.None);
        }
        
        /// <summary>
        /// Sets the mesh mode for all active feature objects.
        /// </summary>
        void SetAllFeaturesMeshMode() {
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            var planetSettings = PlanetSettings.GetInstance();
            int updatedCount = 0;
            
            // Iterate all active feature objects and update their mesh mode
            foreach (var featureObject in FindObjectsByType<FeatureObject>(FindObjectsSortMode.None)) {
                // Use SerializedObject to modify the private _meshMode field
                var serializedObj = new SerializedObject(featureObject);
                var meshModeProp = serializedObj.FindProperty("_meshMode");
                if (meshModeProp != null) {
                    meshModeProp.enumValueIndex = (int)State.TargetMeshMode;
                    serializedObj.ApplyModifiedProperties();
                    
                    // Regenerate visualization with new mesh mode
                    featureObject.UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
                    updatedCount++;
                }
            }
            
            SceneView.RepaintAll();
            Debug.Log($"Updated mesh mode to {State.TargetMeshMode} for {updatedCount} features.");
        }
        
        #endregion
        
        #region Feature Creation UI
        
        /// <summary>
        /// Creates features from planet data using the runtime converter and adds them to the manager.
        /// </summary>
        void CreateFeaturesFromPlanetData() {
            if (_planetDataStore == null || !_planetDataStore.HasData) {
                EditorUtility.DisplayDialog("Error", "No planet data store assigned or data is empty.", "OK");
                return;
            }
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                EditorUtility.DisplayDialog("Error", "FeaturesManager not found in scene.", "OK");
                return;
            }
            
            // Configure conversion options
            var options = new PlanetDataFeatureConverter.ConversionOptions {
                TimelineStart = State.TimelineValue,
                TimelineDuration = 1000
            };
            
            // Run the conversion
            var result = PlanetDataFeatureConverter.CreateFeaturesFromPlanetData(_planetDataStore, options);
            
            // Add features to manager
            Undo.RecordObject(featuresManager, "Create Features from Planet Data");
            
            foreach (var feature in result.CreatedFeatures) {
                featuresManager.AddFeature(feature);
            }
            
            EditorUtility.SetDirty(featuresManager);
            SceneView.RepaintAll();
            
            EditorUtility.DisplayDialog(
                "Features Created", 
                $"Created {result.TotalFeaturesCreated} features from planet data:\n" +
                $"• Craton features: {result.CratonFeaturesCreated} ({result.CratonCellCount} cells)\n" +
                $"• Continental features: {result.ContinentalFeaturesCreated} ({result.ContinentalCellCount} cells)\n" +
                $"• Oceanic cells: {result.OceanicCellCount} (not converted)",
                "OK");
        }
        
        #endregion
        
        #region Feature Removal UI
        
        /// <summary>
        /// Removes all features with confirmation dialog.
        /// </summary>
        void RemoveAllFeaturesWithConfirmation() {
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            int count = CountAllFeatures(featuresManager);
            if (count == 0) return;
            
            bool confirm = EditorUtility.DisplayDialog(
                "Remove All Features",
                $"Are you sure you want to remove all {count} features? This cannot be undone.",
                "Remove All",
                "Cancel");
            
            if (!confirm) return;
            
            Undo.RecordObject(featuresManager, "Remove All Features");
            
            _interactionController?.ClearSelectedFeature();
            featuresManager.ClearFeatures();
            
            EditorUtility.SetDirty(featuresManager);
            SceneView.RepaintAll();
        }
        
        #endregion
    }
}
