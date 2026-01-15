using System;
using System.Collections.Generic;
using Basanos.Editor.Features;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features.Utilities {
    /// <summary>
    /// Utility methods for drawing driver list management UI.
    /// </summary>
    public static class DriverListDrawer {
        /// <summary>
        /// Draws a generic driver feature list with all common UI elements.
        /// </summary>
        public static Feature DrawDriverList<T>(
            Feature parentFeature,
            IDriverEditorConfig<T> config,
            DriverEditorState state,
            Action onSelectionChanged = null,
            Action onDriverAdded = null,
            Action onListModified = null) where T : DriverData 
        {
            EditorGUILayout.LabelField(config.DriverTypeName, EditorStyles.boldLabel);
            
            var driverList = config.GetOrCreateDriverList(parentFeature, config.DriverFeatureType);
            
            // Add driver button
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(config.AddButtonLabel, GUILayout.Height(25))) {
                Undo.RecordObject(FeaturesManager.Instance, $"Add {config.DriverTypeName}");
                
                int colorIndex = driverList.Count % config.DefaultColors.Length;
                var driverData = config.CreateDefaultDriverData(colorIndex);
                
                var driverFeature = new Feature(
                    Guid.NewGuid().ToString(),
                    config.DriverFeatureType,
                    driverData,
                    parentFeature.TemporalRange
                );
                
                parentFeature.AddChild(driverFeature);
                state.SelectedIndex = driverList.Count; // Will be count after add
                
                FeaturesManager.Instance.NotifyFeatureModified(parentFeature.ID);
                EditorUtility.SetDirty(FeaturesManager.Instance);
                onDriverAdded?.Invoke();
                onListModified?.Invoke();
            }
            EditorGUILayout.EndHorizontal();
            
            // Refresh the list after potential add
            driverList = config.GetOrCreateDriverList(parentFeature, config.DriverFeatureType);
            
            if (driverList.Count == 0) {
                EditorGUILayout.HelpBox(config.EmptyListHelpText, MessageType.Info);
                return null;
            }
            
            // Show All / Hide All buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Show All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, $"Show All {config.DriverTypeName}");
                foreach (var driver in driverList) {
                    if (driver.DriverData is T data) config.SetVisibility(data, true);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                onListModified?.Invoke();
            }
            if (GUILayout.Button("Hide All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, $"Hide All {config.DriverTypeName}");
                foreach (var driver in driverList) {
                    if (driver.DriverData is T data) config.SetVisibility(data, false);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                onListModified?.Invoke();
            }
            EditorGUILayout.EndHorizontal();
            
            state.ClampIndex(driverList.Count);
            
            EditorGUILayout.Space(5);
            
            // Scrollable list
            float entryHeight = 24f;
            float minHeight = 50f;
            float maxHeight = 400f;
            float dynamicHeight = Mathf.Clamp(driverList.Count * entryHeight, minHeight, maxHeight);
            state.ScrollPosition = EditorGUILayout.BeginScrollView(state.ScrollPosition, GUILayout.Height(dynamicHeight));
            
            for (int i = 0; i < driverList.Count; i++) {
                var driverFeature = driverList[i];
                if (driverFeature.DriverData is not T data) continue;
                
                bool isSelected = i == state.SelectedIndex;
                
                EditorGUILayout.BeginHorizontal(isSelected ? EditorStyles.helpBox : EditorStyles.inspectorDefaultMargins);
                
                // Visibility toggle
                EditorGUI.BeginChangeCheck();
                bool isVisible = EditorGUILayout.Toggle(config.GetVisibility(data), GUILayout.Width(20));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, $"Toggle {config.DriverTypeName} Visibility");
                    config.SetVisibility(data, isVisible);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    onListModified?.Invoke();
                }
                
                // Color field
                EditorGUI.BeginChangeCheck();
                Color newColor = EditorGUILayout.ColorField(GUIContent.none, config.GetColor(data), false, false, false, GUILayout.Width(40));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, $"Change {config.DriverTypeName} Color");
                    config.SetColor(data, newColor);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    onListModified?.Invoke();
                }
                
                // Selection indicator
                EditorGUILayout.LabelField(isSelected ? "►" : " ", GUILayout.Width(15));
                
                // Entry button
                string displayText = config.GetEntryDisplayText(data, i);
                if (GUILayout.Button(displayText, isSelected ? EditorStyles.boldLabel : EditorStyles.label)) {
                    state.SelectedIndex = i;
                    onSelectionChanged?.Invoke();
                }
                
                // Remove button
                if (GUILayout.Button("✕", GUILayout.Width(25))) {
                    Undo.RecordObject(FeaturesManager.Instance, $"Remove {config.DriverTypeName}");
                    parentFeature.RemoveChild(driverFeature.ID);
                    state.ClampIndex(driverList.Count - 1);
                    FeaturesManager.Instance.NotifyFeatureModified(parentFeature.ID);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    onListModified?.Invoke();
                    GUIUtility.ExitGUI();
                }
                
                EditorGUILayout.EndHorizontal();
            }
            
            EditorGUILayout.EndScrollView();
            
            // Return selected driver feature
            driverList = config.GetOrCreateDriverList(parentFeature, config.DriverFeatureType);
            if (state.SelectedIndex >= 0 && state.SelectedIndex < driverList.Count) {
                return driverList[state.SelectedIndex];
            }
            return null;
        }
    }
}
