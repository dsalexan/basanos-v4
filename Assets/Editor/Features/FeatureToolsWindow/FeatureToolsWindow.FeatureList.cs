using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing feature list display, hierarchy, and creation sections.
    /// </summary>
    public partial class FeatureToolsWindow {
        #region Feature List State
        
        private FeatureType _filterType = FeatureType.Craton;
        
        #endregion
        
        #region Features By Type Section
        
        /// <summary>
        /// Draws the features-by-type list section.
        /// </summary>
        void DrawFeaturesByTypeSection() {
            _featuresByTypeFoldout = EditorGUILayout.Foldout(_featuresByTypeFoldout, "Hierarchy", true, EditorStyles.foldoutHeader);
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
            
            // Option to show flat list or hierarchy
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Show Hierarchy", EditorStyles.miniButtonLeft)) {
                DrawHierarchicalFeatureList(featuresManager);
            }
            if (GUILayout.Button("Show Filtered", EditorStyles.miniButtonRight)) {
                DrawFilteredFeatureList(featuresManager);
            }
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(5);

            // Default: show hierarchical view
            DrawHierarchicalFeatureList(featuresManager);

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }
        
        /// <summary>
        /// Draws a flat list of features filtered by type.
        /// </summary>
        void DrawFilteredFeatureList(FeaturesManager featuresManager) {
            var filteredFeatures = featuresManager.GetFeaturesByType(_filterType);
            
            if (filteredFeatures.Count == 0) {
                EditorGUILayout.HelpBox($"No features of type {_filterType} found.", MessageType.Info);
            } else {
                EditorGUILayout.LabelField($"{_filterType} Features ({filteredFeatures.Count}):", EditorStyles.boldLabel);
                
                foreach (var feature in filteredFeatures) {
                    DrawFeatureListItem(feature, 0);
                }
            }
        }
        
        /// <summary>
        /// Draws all features in a hierarchical tree view.
        /// </summary>
        void DrawHierarchicalFeatureList(FeaturesManager featuresManager) {
            if (featuresManager.Features.Count == 0) {
                EditorGUILayout.HelpBox("No features created yet.", MessageType.Info);
                return;
            }
            
            EditorGUILayout.LabelField($"All Features ({CountAllFeatures(featuresManager)}):", EditorStyles.boldLabel);
            
            foreach (var rootFeature in featuresManager.Features) {
                DrawFeatureTreeItem(rootFeature, 0);
            }
        }
        
        /// <summary>
        /// Recursively draws a feature and its children with indentation.
        /// </summary>
        void DrawFeatureTreeItem(Feature feature, int depth) {
            DrawFeatureListItem(feature, depth);
            
            if (feature.Children != null && feature.Children.Count > 0) {
                foreach (var child in feature.Children) {
                    DrawFeatureTreeItem(child, depth + 1);
                }
            }
        }
        
        /// <summary>
        /// Draws a single feature item in the list.
        /// </summary>
        void DrawFeatureListItem(Feature feature, int depth) {
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            EditorGUILayout.BeginHorizontal();
            
            // Add indent based on depth
            if (depth > 0) {
                GUILayout.Space(depth * 16);
                GUILayout.Label(depth == 1 ? "├─" : "└─", GUILayout.Width(20));
            }
            
            bool isActive = feature.TemporalRange.IsActiveAtTime(_timelineValue);
            bool isSelected = SelectedFeature != null && SelectedFeature.ID == feature.ID;
            string statusIcon = isActive ? "●" : "○";
            string typePrefix = GetTypePrefix(feature.Type);
            string childIndicator = (feature.Children != null && feature.Children.Count > 0) ? $" [{feature.Children.Count}]" : "";
            
            var style = isSelected ? EditorStyles.boldLabel : EditorStyles.label;
            Color originalColor = GUI.backgroundColor;
            if (isSelected) GUI.backgroundColor = new Color(0.4f, 0.6f, 1f);
            
            if (GUILayout.Button($"{statusIcon} {typePrefix} {feature.ID.Substring(0, 8)}...{childIndicator}", 
                isSelected ? EditorStyles.toolbarButton : EditorStyles.miniButton, 
                GUILayout.Height(22))) {
                _interactionController?.SetSelectedFeature(feature);
                _selectedFeatureFoldout = true;
            }
            
            GUI.backgroundColor = originalColor;
            
            // Get siblings and position for up/down buttons
            var parent = featuresManager.GetParent(feature);
            var siblings = GetSiblingsList(feature, parent, featuresManager);
            int siblingIndex = siblings.IndexOf(feature);
            int siblingCount = siblings.Count;
            
            // Move Up button
            EditorGUI.BeginDisabledGroup(siblingIndex <= 0);
            if (GUILayout.Button("↑", EditorStyles.miniButtonLeft, GUILayout.Width(20), GUILayout.Height(22))) {
                // Defer to avoid modifying collection during iteration
                var capturedFeature = feature;
                var capturedParent = parent;
                int capturedNewPos = siblingIndex - 1;
                EditorApplication.delayCall += () => {
                    Undo.RecordObject(featuresManager, "Move Feature Up");
                    MoveFeatureToPosition(capturedFeature, capturedParent, capturedNewPos, featuresManager);
                    EditorUtility.SetDirty(featuresManager);
                };
            }
            EditorGUI.EndDisabledGroup();
            
            // Move Down button
            EditorGUI.BeginDisabledGroup(siblingIndex >= siblingCount - 1);
            if (GUILayout.Button("↓", EditorStyles.miniButtonMid, GUILayout.Width(20), GUILayout.Height(22))) {
                // Defer to avoid modifying collection during iteration
                var capturedFeature = feature;
                var capturedParent = parent;
                int capturedNewPos = siblingIndex + 1;
                EditorApplication.delayCall += () => {
                    Undo.RecordObject(featuresManager, "Move Feature Down");
                    MoveFeatureToPosition(capturedFeature, capturedParent, capturedNewPos, featuresManager);
                    EditorUtility.SetDirty(featuresManager);
                };
            }
            EditorGUI.EndDisabledGroup();
            
            // Add Child button
            if (GUILayout.Button("+", EditorStyles.miniButtonMid, GUILayout.Width(22), GUILayout.Height(22))) {
                ShowAddChildMenu(feature);
            }
            
            // Remove button
            if (GUILayout.Button("×", EditorStyles.miniButtonRight, GUILayout.Width(22), GUILayout.Height(22))) {
                RemoveFeatureWithConfirmation(feature);
            }
            
            EditorGUILayout.EndHorizontal();
        }
        
        /// <summary>
        /// Shows a context menu for adding a child feature of a specific type.
        /// </summary>
        void ShowAddChildMenu(Feature parent) {
            var menu = new GenericMenu();
            
            // Geometry types
            menu.AddItem(new GUIContent("Geometry/Craton"), false, () => AddChildFeatureOfType(parent, FeatureType.Craton));
            menu.AddItem(new GUIContent("Geometry/Continental Crust"), false, () => AddChildFeatureOfType(parent, FeatureType.ContinentalCrust));
            menu.AddItem(new GUIContent("Geometry/Oceanic Crust"), false, () => AddChildFeatureOfType(parent, FeatureType.OceanicCrust));
            
            // Container types
            menu.AddItem(new GUIContent("Container/Plate"), false, () => AddChildFeatureOfType(parent, FeatureType.Plate));
            
            // Driver types
            menu.AddItem(new GUIContent("Driver/Rotational Axis"), false, () => AddChildFeatureOfType(parent, FeatureType.RotationalAxisDriver));
            menu.AddItem(new GUIContent("Driver/Point Velocity"), false, () => AddChildFeatureOfType(parent, FeatureType.PointVelocityDriver));
            menu.AddItem(new GUIContent("Driver/Trench Velocity"), false, () => AddChildFeatureOfType(parent, FeatureType.TrenchVelocityDriver));
            
            menu.ShowAsContext();
        }
        
        /// <summary>
        /// Creates a new child feature and adds it to the parent.
        /// </summary>
        void AddChildFeatureOfType(Feature parent, FeatureType type) {
            var newFeature = FeatureOperations.CreateNewFeature(type, _timelineValue, _interactionController, _planetSettings);
            if (newFeature != null) {
                var featuresManager = FeaturesManager.Instance;
                if (featuresManager != null) {
                    Undo.RecordObject(featuresManager, "Add Child Feature");
                    featuresManager.SetParent(newFeature, parent);
                    EditorUtility.SetDirty(featuresManager);
                }
                _interactionController?.SetSelectedFeature(newFeature);
                _selectedFeatureFoldout = true;
                SceneView.RepaintAll();
            }
        }
        
        /// <summary>
        /// Removes a feature with confirmation dialog for non-empty features.
        /// </summary>
        void RemoveFeatureWithConfirmation(Feature feature) {
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            bool hasChildren = feature.Children != null && feature.Children.Count > 0;
            
            if (hasChildren) {
                bool confirm = EditorUtility.DisplayDialog(
                    "Remove Feature",
                    $"Feature '{feature.Type}' has {feature.Children.Count} child(ren). Are you sure you want to remove it and all its children?",
                    "Remove All",
                    "Cancel");
                
                if (!confirm) return;
            }
            
            Undo.RecordObject(featuresManager, "Remove Feature");
            
            // Clear selection if removing selected feature
            if (SelectedFeature != null && SelectedFeature.ID == feature.ID) {
                _interactionController?.ClearSelectedFeature();
            }
            
            featuresManager.RemoveFeature(feature);
            EditorUtility.SetDirty(featuresManager);
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Gets a short type prefix for feature display.
        /// </summary>
        string GetTypePrefix(FeatureType type) {
            return type switch {
                FeatureType.Craton => "[Cr]",
                FeatureType.ContinentalCrust => "[Co]",
                FeatureType.OceanicCrust => "[Oc]",
                FeatureType.Plate => "[Pl]",
                FeatureType.RotationalAxisDriver => "[⟳]",
                FeatureType.PointVelocityDriver => "[⊙]",
                FeatureType.TrenchVelocityDriver => "[⌇]",
                _ => "[?]"
            };
        }
        
        /// <summary>
        /// Counts all features including children.
        /// </summary>
        int CountAllFeatures(FeaturesManager featuresManager) {
            int count = 0;
            foreach (var root in featuresManager.Features) {
                count += CountFeatureAndDescendants(root);
            }
            return count;
        }
        
        int CountFeatureAndDescendants(Feature feature) {
            int count = 1;
            if (feature.Children != null) {
                foreach (var child in feature.Children) {
                    count += CountFeatureAndDescendants(child);
                }
            }
            return count;
        }
        
        #endregion
        
        #region Create Feature Section
        
        /// <summary>
        /// Draws the categorized feature creation section.
        /// </summary>
        void DrawCreateFeatureSection() {
            _createFeatureFoldout = EditorGUILayout.Foldout(_createFeatureFoldout, "Create Feature", true, EditorStyles.foldoutHeader);
            if (!_createFeatureFoldout) return;
            
            EditorGUI.indentLevel++;
            EditorGUILayout.Space(3);
            
            // Geometry Features
            EditorGUILayout.LabelField("Geometry", EditorStyles.miniBoldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Craton", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.Craton);
            if (GUILayout.Button("Continental", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.ContinentalCrust);
            if (GUILayout.Button("Oceanic", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.OceanicCrust);
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(3);
            
            // Container Features
            EditorGUILayout.LabelField("Container", EditorStyles.miniBoldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Plate", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.Plate);
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(3);
            
            // Driver Features
            EditorGUILayout.LabelField("Drivers", EditorStyles.miniBoldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Rotation", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.RotationalAxisDriver);
            if (GUILayout.Button("Point", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.PointVelocityDriver);
            if (GUILayout.Button("Trench", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.TrenchVelocityDriver);
            EditorGUILayout.EndHorizontal();
            
            EditorGUI.indentLevel--;
        }
        
        /// <summary>
        /// Creates a feature of a specific type.
        /// </summary>
        void CreateFeatureOfType(FeatureType type) {
            var newFeature = FeatureOperations.CreateNewFeature(type, _timelineValue, _interactionController, _planetSettings);
            if (newFeature != null) {
                _interactionController?.SetSelectedFeature(newFeature);
                _selectedFeatureFoldout = true;
                SceneView.RepaintAll();
            }
        }
        
        /// <summary>
        /// Creates a new feature with default values.
        /// </summary>
        void CreateNewFeature() {
            var newFeature = FeatureOperations.CreateNewFeature(_filterType, _timelineValue, _interactionController, _planetSettings);
            if (newFeature != null) {
                _interactionController?.SetSelectedFeature(newFeature);
                _selectedFeatureFoldout = true;
                SceneView.RepaintAll();
            }
        }
        
        #endregion
        
        #region Hierarchy Section
        
        /// <summary>
        /// Draws the hierarchy management section for a feature.
        /// </summary>
        void DrawHierarchySection(Feature feature) {
            _hierarchyFoldout = EditorGUILayout.Foldout(_hierarchyFoldout, "Hierarchy", true, EditorStyles.foldoutHeader);
            if (!_hierarchyFoldout) return;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            EditorGUI.indentLevel++;
            EditorGUILayout.Space(3);
            
            // Show current parent
            var currentParent = featuresManager.GetParent(feature);
            EditorGUILayout.LabelField("Parent:", currentParent != null ? $"{currentParent.Type} ({currentParent.ID.Substring(0, 8)}...)" : "(Root)");
            
            // Build list of potential parents (all features except this one and its descendants)
            var allFeatures = new List<Feature>();
            foreach (var root in featuresManager.Features) {
                CollectAllFeatures(root, allFeatures);
            }
            
            // Filter out self and descendants
            var descendants = feature.GetAllDescendants();
            var potentialParents = allFeatures.Where(f => f.ID != feature.ID && !descendants.Contains(f)).ToList();
            
            // Create dropdown options
            var options = new List<string> { "(None - Make Root)" };
            options.AddRange(potentialParents.Select(f => $"{f.Type}: {f.ID.Substring(0, 8)}..."));
            
            // Find current selection index
            int currentIndex = 0;
            if (currentParent != null) {
                var parentIdx = potentialParents.FindIndex(f => f.ID == currentParent.ID);
                if (parentIdx >= 0) currentIndex = parentIdx + 1; // +1 for "(None)" option
            }
            
            EditorGUI.BeginChangeCheck();
            int newIndex = EditorGUILayout.Popup("Set Parent", currentIndex, options.ToArray());
            if (EditorGUI.EndChangeCheck() && newIndex != currentIndex) {
                Undo.RecordObject(featuresManager, "Change Feature Parent");
                Feature newParent = newIndex == 0 ? null : potentialParents[newIndex - 1];
                featuresManager.SetParent(feature, newParent);
                EditorUtility.SetDirty(featuresManager);
                SceneView.RepaintAll();
            }
            
            // Quick buttons for parent
            EditorGUILayout.BeginHorizontal();
            
            // Move to Grandparent (unnest one level)
            var grandparent = currentParent != null ? featuresManager.GetParent(currentParent) : null;
            EditorGUI.BeginDisabledGroup(currentParent == null);
            if (GUILayout.Button("↑ To Grandparent")) {
                Undo.RecordObject(featuresManager, "Move Feature to Grandparent");
                featuresManager.SetParent(feature, grandparent); // grandparent can be null (makes it root)
                EditorUtility.SetDirty(featuresManager);
                SceneView.RepaintAll();
            }
            
            if (GUILayout.Button("Make Root")) {
                Undo.RecordObject(featuresManager, "Make Feature Root");
                featuresManager.SetParent(feature, null);
                EditorUtility.SetDirty(featuresManager);
                SceneView.RepaintAll();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(5);

            // New Child Feature Creation Section
            if (IsGeometryFeature(feature)) {
                EditorGUILayout.LabelField("Create Child Feature", EditorStyles.boldLabel);
                if (GUILayout.Button("Create Subduction Zone")) {
                    StartSubductionCapture(feature);
                }
                EditorGUILayout.Space(5);
            }
            
            EditorGUILayout.Space(5);

            
            // Sibling Order controls
            EditorGUILayout.LabelField("Order", EditorStyles.boldLabel);
            
            // Get siblings list and current position
            var siblings = GetSiblingsList(feature, currentParent, featuresManager);
            int siblingIndex = siblings.IndexOf(feature);
            int siblingCount = siblings.Count;
            
            EditorGUILayout.LabelField($"Position: {siblingIndex + 1} of {siblingCount}");
            
            EditorGUILayout.BeginHorizontal();
            
            // Move to First
            EditorGUI.BeginDisabledGroup(siblingIndex <= 0);
            if (GUILayout.Button("⇤", GUILayout.Width(30), GUILayout.Height(22))) {
                Undo.RecordObject(featuresManager, "Move Feature to First");
                MoveFeatureToPosition(feature, currentParent, 0, featuresManager);
                EditorUtility.SetDirty(featuresManager);
            }
            EditorGUI.EndDisabledGroup();
            
            // Move Up
            EditorGUI.BeginDisabledGroup(siblingIndex <= 0);
            if (GUILayout.Button("↑ Up", GUILayout.Height(22))) {
                Undo.RecordObject(featuresManager, "Move Feature Up");
                MoveFeatureToPosition(feature, currentParent, siblingIndex - 1, featuresManager);
                EditorUtility.SetDirty(featuresManager);
            }
            EditorGUI.EndDisabledGroup();
            
            // Move Down
            EditorGUI.BeginDisabledGroup(siblingIndex >= siblingCount - 1);
            if (GUILayout.Button("↓ Down", GUILayout.Height(22))) {
                Undo.RecordObject(featuresManager, "Move Feature Down");
                MoveFeatureToPosition(feature, currentParent, siblingIndex + 1, featuresManager);
                EditorUtility.SetDirty(featuresManager);
            }
            EditorGUI.EndDisabledGroup();
            
            // Move to Last
            EditorGUI.BeginDisabledGroup(siblingIndex >= siblingCount - 1);
            if (GUILayout.Button("⇥", GUILayout.Width(30), GUILayout.Height(22))) {
                Undo.RecordObject(featuresManager, "Move Feature to Last");
                MoveFeatureToPosition(feature, currentParent, siblingCount - 1, featuresManager);
                EditorUtility.SetDirty(featuresManager);
            }
            EditorGUI.EndDisabledGroup();
            
            EditorGUILayout.EndHorizontal();
            
            // Show children count
            if (feature.Children != null && feature.Children.Count > 0) {
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Children:", feature.Children.Count.ToString());
            }
            
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(5);
        }
        
        /// <summary>
        /// Gets the list of siblings for a feature (including itself).
        /// </summary>
        List<Feature> GetSiblingsList(Feature feature, Feature parent, FeaturesManager featuresManager) {
            if (parent != null) {
                return parent.Children ?? new List<Feature>();
            } else {
                return featuresManager.Features.ToList();
            }
        }
        
        /// <summary>
        /// Moves a feature to a specific position in its siblings list.
        /// </summary>
        void MoveFeatureToPosition(Feature feature, Feature parent, int newPosition, FeaturesManager featuresManager) {
            List<Feature> siblings;
            
            if (parent != null) {
                if (parent.Children == null) return;
                siblings = parent.Children;
            } else {
                // Root level - need to use FeaturesManager's list
                siblings = featuresManager.Features.ToList();
            }
            
            int currentIndex = siblings.IndexOf(feature);
            if (currentIndex < 0 || currentIndex == newPosition) return;
            
            // Clamp new position
            newPosition = Mathf.Clamp(newPosition, 0, siblings.Count - 1);
            
            if (parent != null) {
                // Moving within parent's children
                parent.Children.Remove(feature);
                parent.Children.Insert(newPosition, feature);
                featuresManager.UpdateFeatureLayerScales();
            } else {
                // Moving at root level - use FeaturesManager (which calls UpdateFeatureLayerScales internally)
                featuresManager.MoveFeatureInOrder(feature, newPosition);
            }
            
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Recursively collects all features from a root.
        /// </summary>
        void CollectAllFeatures(Feature feature, List<Feature> result) {
            result.Add(feature);
            if (feature.Children == null) return;
            foreach (var child in feature.Children) {
                CollectAllFeatures(child, result);
            }
        }
        
        #endregion
    }
}
