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
        // Note: Feature list state is now in State container (FilterType)

        private readonly List<Feature> _visibleFeaturesInOrder = new();

        #region Features By Type Section

        /// <summary>
        /// Draws the features-by-type list section.
        /// </summary>
        void DrawFeaturesByTypeSection() {
            _visibleFeaturesInOrder.Clear();

            var featuresByTypeFoldout = State.GetFoldout("featuresByType", true);
            featuresByTypeFoldout = EditorGUILayout.Foldout(featuresByTypeFoldout, "Hierarchy", true, EditorStyles.foldoutHeader);
            State.SetFoldout("featuresByType", featuresByTypeFoldout);
            if (!featuresByTypeFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                EditorGUILayout.HelpBox("FeaturesManager not found in scene.", MessageType.Warning);
                EditorGUI.indentLevel--;
                return;
            }

            State.FilterType = (FeatureType)EditorGUILayout.EnumPopup("Filter Type", State.FilterType);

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

            EditorGUILayout.Space(10);
            DrawCreateFeatureSection();

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// Draws a flat list of features filtered by type.
        /// </summary>
        void DrawFilteredFeatureList(FeaturesManager featuresManager) {
            var filteredFeatures = featuresManager.GetFeaturesByType(State.FilterType);

            if (filteredFeatures.Count == 0) {
                EditorGUILayout.HelpBox($"No features of type {State.FilterType} found.", MessageType.Info);
            } else {
                EditorGUILayout.LabelField($"{State.FilterType} Features ({filteredFeatures.Count}):", EditorStyles.boldLabel);
                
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
            _visibleFeaturesInOrder.Add(feature);

            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            EditorGUILayout.BeginHorizontal();
            
            // Add indent based on depth
            if (depth > 0) {
                GUILayout.Space(depth * 16);
                GUILayout.Label(depth == 1 ? "├─" : "└─", GUILayout.Width(20));
            }
            
            bool isActive = feature.TemporalRange.IsActiveAtTime(State.TimelineValue);
            bool isSelected = State.IsSelected(feature.ID);
            string statusIcon = isActive ? "●" : "○";
            string typePrefix = GetTypePrefix(feature.Type);
            string childIndicator = (feature.Children != null && feature.Children.Count > 0) ? $" [{feature.Children.Count}]" : "";
            
            var style = isSelected ? EditorStyles.boldLabel : EditorStyles.label;
            Color originalColor = GUI.backgroundColor;
            if (isSelected) GUI.backgroundColor = new Color(0.4f, 0.6f, 1f);
            
            string label = $"{statusIcon} {typePrefix} {feature.ID.Substring(0, 8)}...{childIndicator}";
            var buttonStyle = isSelected ? EditorStyles.toolbarButton : EditorStyles.miniButton;
            var buttonRect = GUILayoutUtility.GetRect(new GUIContent(label), buttonStyle, GUILayout.Height(22));

            if (GUI.Button(buttonRect, label, buttonStyle)) {
                var evt = Event.current;
                bool isCtrl = evt.control || evt.command; // command = macOS Cmd key
                bool isShift = evt.shift;
                bool isOnlySelectedFeature = State.IsSingleSelection && State.SelectedFeatureId == feature.ID;

                if (isCtrl) {
                    State.ToggleSelection(feature.ID);
                } else if (isShift && State.HasSelection) {
                    SelectRange(feature);
                } else if (isOnlySelectedFeature) {
                    State.ClearSelection();
                } else {
                    State.SetSingleSelection(feature.ID);
                }

                if (State.SelectedFeatureId != null) {
                    var primaryFeature = FeaturesManager.Instance.FindFeatureById(State.SelectedFeatureId);
                    _interactionController?.SetSelectedFeature(primaryFeature);
                } else {
                    _interactionController?.ClearSelectedFeature();
                }

                State.SetFoldout("i_selectedFeature", true);
                FeatureToolsWindowState.NotifySelectionChanged();
                Repaint();
            }
            
            GUI.backgroundColor = originalColor;
            
            // Get siblings and position for up/down buttons
            var parent = featuresManager.GetParent(feature);
            var siblings = GetSiblingsList(feature, parent, featuresManager);
            int siblingIndex = siblings.IndexOf(feature);
            int siblingCount = siblings.Count;
            
            // Read CTRL state at render time (valid during Repaint and MouseDown frames)
            bool isCtrlPressed = Event.current.control || Event.current.command;

            // Move Up button
            EditorGUI.BeginDisabledGroup(siblingIndex <= 0);
            if (GUILayout.Button(
                    new GUIContent(isCtrlPressed ? "⇈" : "↑", isCtrlPressed ? "Move to Top" : "Move Up"),
                    EditorStyles.miniButtonLeft, GUILayout.Width(20), GUILayout.Height(22))) {
                // Defer to avoid modifying collection during iteration
                bool wasCtrl = Event.current.control || Event.current.command;
                var capturedFeature = feature;
                var capturedParent = parent;
                int capturedNewPos = wasCtrl ? 0 : siblingIndex - 1;
                string undoLabel = wasCtrl ? "Move Feature to Top" : "Move Feature Up";
                EditorApplication.delayCall += () => {
                    Undo.RecordObject(featuresManager, undoLabel);
                    MoveFeatureToPosition(capturedFeature, capturedParent, capturedNewPos, featuresManager);
                    EditorUtility.SetDirty(featuresManager);
                };
            }
            EditorGUI.EndDisabledGroup();
            
            // Move Down button
            EditorGUI.BeginDisabledGroup(siblingIndex >= siblingCount - 1);
            if (GUILayout.Button(
                    new GUIContent(isCtrlPressed ? "⇊" : "↓", isCtrlPressed ? "Move to Bottom" : "Move Down"),
                    EditorStyles.miniButtonMid, GUILayout.Width(20), GUILayout.Height(22))) {
                // Defer to avoid modifying collection during iteration
                bool wasCtrl = Event.current.control || Event.current.command;
                var capturedFeature = feature;
                var capturedParent = parent;
                int capturedNewPos = wasCtrl ? siblingCount - 1 : siblingIndex + 1;
                string undoLabel = wasCtrl ? "Move Feature to Bottom" : "Move Feature Down";
                EditorApplication.delayCall += () => {
                    Undo.RecordObject(featuresManager, undoLabel);
                    MoveFeatureToPosition(capturedFeature, capturedParent, capturedNewPos, featuresManager);
                    EditorUtility.SetDirty(featuresManager);
                };
            }
            EditorGUI.EndDisabledGroup();
            
            // Add Child button
            if (GUILayout.Button(
                    new GUIContent("+", "Add a child feature"),
                    EditorStyles.miniButtonMid, GUILayout.Width(22), GUILayout.Height(22))) {
                ShowAddChildMenu(feature);
            }
            
            // Remove button
            if (GUILayout.Button(
                    new GUIContent("×", "Remove this feature (and all children)"),
                    EditorStyles.miniButtonRight, GUILayout.Width(22), GUILayout.Height(22))) {
                RemoveFeatureWithConfirmation(feature);
            }
            
            EditorGUILayout.EndHorizontal();

            // Select/Deselect children row (only when feature has children)
            if (feature.Children != null && feature.Children.Count > 0) {
                EditorGUILayout.BeginHorizontal();

                // Match indentation: skip past depth indent + tree connector
                if (depth > 0) {
                    GUILayout.Space(depth * 16 + 20);
                }

                if (GUILayout.Button(
                        new GUIContent("Sel. Children", "Add all direct children to the selection"),
                        EditorStyles.miniButtonLeft)) {
                    foreach (var child in feature.Children) {
                        if (!State.SelectedFeatureIds.Contains(child.ID)) {
                            State.SelectedFeatureIds.Add(child.ID);
                        }
                    }
                    FeatureToolsWindowState.NotifySelectionChanged();
                    Repaint();
                }

                if (GUILayout.Button(
                        new GUIContent("Desel. Children", "Remove all direct children from the selection"),
                        EditorStyles.miniButtonRight)) {
                    foreach (var child in feature.Children) {
                        State.SelectedFeatureIds.Remove(child.ID);
                    }
                    FeatureToolsWindowState.NotifySelectionChanged();
                    Repaint();
                }

                EditorGUILayout.EndHorizontal();
            }
        }

        void SelectRange(Feature clickedFeature) {
            // Use anchor (set on plain/ctrl click), not the last primary
            string anchorId = State.SelectionAnchorFeatureId;
            if (string.IsNullOrEmpty(anchorId)) {
                // No anchor yet — fall back to single selection
                State.SetSingleSelection(clickedFeature.ID);
                return;
            }

            int anchorIndex = _visibleFeaturesInOrder.FindIndex(f => f.ID == anchorId);
            int clickedIndex = _visibleFeaturesInOrder.IndexOf(clickedFeature);

            if (anchorIndex < 0 || clickedIndex < 0) return;

            int start = Mathf.Min(anchorIndex, clickedIndex);
            int end = Mathf.Max(anchorIndex, clickedIndex);

            State.SelectedFeatureIds.Clear();
            for (int i = start; i <= end; i++) {
                State.SelectedFeatureIds.Add(_visibleFeaturesInOrder[i].ID);
            }
            // Primary is the shift-clicked item; anchor DOES NOT CHANGE
            State.SelectedFeatureId = clickedFeature.ID;
            // Note: we do NOT update SelectionAnchorFeatureId here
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
            
            // Edge feature types
            menu.AddItem(new GUIContent("Edge Feature/Rift Zone"), false, () => AddChildFeatureOfType(parent, FeatureType.RiftZone));
            menu.AddItem(new GUIContent("Edge Feature/Subduction Zone"), false, () => AddChildFeatureOfType(parent, FeatureType.SubductionZone));
            menu.AddItem(new GUIContent("Edge Feature/Transform Fault"), false, () => AddChildFeatureOfType(parent, FeatureType.TransformFault));

            menu.ShowAsContext();
        }
        
        /// <summary>
        /// Creates a new child feature and adds it to the parent.
        /// </summary>
        void AddChildFeatureOfType(Feature parent, FeatureType type) {
            var newFeature = FeatureOperations.CreateNewFeature(type, State.TimelineValue, _interactionController, _planetSettings);
            if (newFeature != null) {
                var featuresManager = FeaturesManager.Instance;
                if (featuresManager != null) {
                    Undo.RecordObject(featuresManager, "Add Child Feature");
                    featuresManager.SetParent(newFeature, parent);
                    EditorUtility.SetDirty(featuresManager);
                }
                _interactionController?.SetSelectedFeature(newFeature);
                State.SetFoldout("i_selectedFeature", true);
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
            return FeatureWindowHelpers.GetTypePrefix(type);
        }
        
        /// <summary>
        /// Counts all features including children.
        /// </summary>
        int CountAllFeatures(FeaturesManager featuresManager) {
            return FeatureWindowHelpers.CountAllFeatures(featuresManager);
        }
        
        int CountFeatureAndDescendants(Feature feature) {
            return FeatureWindowHelpers.CountFeatureAndDescendants(feature);
        }
        
        #endregion
        
        #region Create Feature Section
        
        /// <summary>
        /// Draws the categorized feature creation section.
        /// </summary>
        void DrawCreateFeatureSection() {
            var createFeatureFoldout = State.GetFoldout("createFeature", true);
            createFeatureFoldout = EditorGUILayout.Foldout(createFeatureFoldout, "Create Feature", true, EditorStyles.foldoutHeader);
            State.SetFoldout("createFeature", createFeatureFoldout);
            if (!createFeatureFoldout) return;
            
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
            
            EditorGUILayout.Space(3);

            // Edge Features
            EditorGUILayout.LabelField("Edge Features", EditorStyles.miniBoldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Rift Zone", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.RiftZone);
            if (GUILayout.Button("Subduction", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.SubductionZone);
            if (GUILayout.Button("Transform", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.TransformFault);
            EditorGUILayout.EndHorizontal();

            EditorGUI.indentLevel--;
        }
        
        /// <summary>
        /// Creates a feature of a specific type.
        /// </summary>
        void CreateFeatureOfType(FeatureType type) {
            var newFeature = FeatureOperations.CreateNewFeature(type, State.TimelineValue, _interactionController, _planetSettings);
            if (newFeature != null) {
                _interactionController?.SetSelectedFeature(newFeature);
                State.SetFoldout("i_selectedFeature", true);
                SceneView.RepaintAll();
            }
        }
        
        /// <summary>
        /// Creates a new feature with default values.
        /// </summary>
        void CreateNewFeature() {
            var newFeature = FeatureOperations.CreateNewFeature(State.FilterType, State.TimelineValue, _interactionController, _planetSettings);
            if (newFeature != null) {
                _interactionController?.SetSelectedFeature(newFeature);
                State.SetFoldout("i_selectedFeature", true);
                SceneView.RepaintAll();
            }
        }
        
        #endregion
        
        #region Hierarchy Section
        
        
        /// <summary>
        /// Gets the list of siblings for a feature (including itself).
        /// </summary>
        List<Feature> GetSiblingsList(Feature feature, Feature parent, FeaturesManager featuresManager) {
            return FeatureWindowHelpers.GetSiblingsList(feature, parent, featuresManager);
        }
        
        /// <summary>
        /// Moves a feature to a specific position in its siblings list.
        /// </summary>
        void MoveFeatureToPosition(Feature feature, Feature parent, int newPosition, FeaturesManager featuresManager) {
            FeatureWindowHelpers.MoveFeatureToPosition(feature, parent, newPosition, featuresManager);
            SceneView.RepaintAll();
        }
        
        #endregion
    }
}
