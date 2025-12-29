using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    #region Driver Editor Configuration Interface
    
    /// <summary>
    /// Configuration interface for generic driver feature list editing.
    /// Each driver type implements this to customize list behavior.
    /// </summary>
    public interface IDriverEditorConfig<T> where T : DriverData {
        #region List Management
        
        /// <summary>Gets or creates the list of driver children from a parent feature.</summary>
        List<Feature> GetOrCreateDriverList(Feature parentFeature, FeatureType driverType);
        
        /// <summary>Creates a new default driver data with the given color index.</summary>
        T CreateDefaultDriverData(int colorIndex);
        
        /// <summary>The feature type for this driver.</summary>
        FeatureType DriverFeatureType { get; }
        
        /// <summary>Sets visibility on driver data.</summary>
        void SetVisibility(T data, bool visible);
        
        /// <summary>Sets color on driver data.</summary>
        void SetColor(T data, Color color);
        
        /// <summary>Gets visibility from driver data.</summary>
        bool GetVisibility(T data);
        
        /// <summary>Gets color from driver data.</summary>
        Color GetColor(T data);
        
        #endregion
        
        #region Display
        
        /// <summary>Display name for this driver type.</summary>
        string DriverTypeName { get; }
        
        /// <summary>Label for the add button.</summary>
        string AddButtonLabel { get; }
        
        /// <summary>Help text when no drivers exist.</summary>
        string EmptyListHelpText { get; }
        
        /// <summary>Gets display text for a driver in the list.</summary>
        string GetEntryDisplayText(T data, int index);
        
        /// <summary>Default color palette.</summary>
        Color[] DefaultColors { get; }
        
        #endregion
    }
    
    #endregion
    
    #region Driver Editor State
    
    /// <summary>
    /// Holds mutable state for a driver editor.
    /// </summary>
    public class DriverEditorState {
        public int SelectedIndex;
        public Vector2 ScrollPosition;
        
        public void ClampIndex(int count) {
            if (count == 0) {
                SelectedIndex = 0;
                return;
            }
            if (SelectedIndex >= count) SelectedIndex = count - 1;
            if (SelectedIndex < 0) SelectedIndex = 0;
        }
    }
    
    #endregion
    
    #region Driver Editor Utilities
    
    /// <summary>
    /// Shared utility methods for drawing driver editor UI controls.
    /// Used by both KinematicsToolsWindow and FeatureToolsWindow.
    /// </summary>
    public static class DriverEditorUtils {
        #region Velocity Units
        
        /// <summary>
        /// Units for velocity input.
        /// </summary>
        public enum VelocityUnit {
            CmPerYear,
            DegPerMillionYears
        }
        
        private static readonly string[] VelocityUnitNames = { "cm/y", "°/My" };
        
        #endregion
        
        #region Coordinate Input Helpers
        
        public static bool DrawGeographicInput(ref double latitude, ref double longitude) {
            EditorGUI.BeginChangeCheck();
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Latitude:", GUILayout.Width(60));
            latitude = EditorGUILayout.DoubleField(latitude, GUILayout.Width(80));
            EditorGUILayout.LabelField("°", GUILayout.Width(15));
            EditorGUILayout.LabelField("Longitude:", GUILayout.Width(70));
            longitude = EditorGUILayout.DoubleField(longitude, GUILayout.Width(80));
            EditorGUILayout.LabelField("°", GUILayout.Width(15));
            EditorGUILayout.EndHorizontal();
            
            bool changed = EditorGUI.EndChangeCheck();
            if (changed) {
                latitude = System.Math.Clamp(latitude, -90.0, 90.0);
                longitude = System.Math.Clamp(longitude, -180.0, 180.0);
            }
            return changed;
        }
        
        public static bool DrawCartesianInput(ref Double3 value) {
            EditorGUI.BeginChangeCheck();
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("X:", GUILayout.Width(20));
            double x = EditorGUILayout.DoubleField(value.x, GUILayout.Width(70));
            EditorGUILayout.LabelField("Y:", GUILayout.Width(20));
            double y = EditorGUILayout.DoubleField(value.y, GUILayout.Width(70));
            EditorGUILayout.LabelField("Z:", GUILayout.Width(20));
            double z = EditorGUILayout.DoubleField(value.z, GUILayout.Width(70));
            EditorGUILayout.EndHorizontal();
            
            if (EditorGUI.EndChangeCheck()) {
                value = new Double3(x, y, z);
                return true;
            }
            return false;
        }
        
        public static bool DrawPositionInput(
            string label,
            ref Double3 position,
            ref bool useGeographic,
            ref double cachedLat,
            ref double cachedLon) 
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            
            useGeographic = EditorGUILayout.Toggle("Use Geographic Input", useGeographic);
            
            if (useGeographic) {
                if (DrawGeographicInput(ref cachedLat, ref cachedLon)) {
                    position = Sphere.FromGeographic(cachedLat, cachedLon);
                    return true;
                }
            } else {
                Double3 temp = position;
                if (DrawCartesianInput(ref temp)) {
                    if (temp.sqrMagnitude > Double3.kEpsilon) {
                        position = temp.normalized;
                        var (lat, lon) = Sphere.ToGeographic(position);
                        cachedLat = lat;
                        cachedLon = lon;
                        return true;
                    }
                }
            }
            return false;
        }
        
        public static void SyncGeographicCache(Double3 position, ref double cachedLat, ref double cachedLon) {
            var (lat, lon) = Sphere.ToGeographic(position);
            cachedLat = lat;
            cachedLon = lon;
        }
        
        #endregion
        
        #region Velocity Input Helper
        
        /// <summary>
        /// Draws a velocity input field for DriverData.
        /// </summary>
        public static bool DrawVelocityInputWithUnits(
            string label, 
            DriverData driverData, 
            string helpText,
            ref VelocityUnit selectedUnit) 
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            
            bool changed = false;
            
            double internalVelocity = driverData.GetVelocity();
            double displayVelocity = internalVelocity;
            
            if (selectedUnit == VelocityUnit.DegPerMillionYears) {
                displayVelocity = internalVelocity * Rotation.CmPerYToRadPerMy * Double3.Rad2Deg;
            }
            
            EditorGUILayout.BeginHorizontal();
            
            EditorGUI.BeginChangeCheck();
            selectedUnit = (VelocityUnit)EditorGUILayout.Popup((int)selectedUnit, VelocityUnitNames, GUILayout.Width(60));
            bool unitChanged = EditorGUI.EndChangeCheck();
            
            EditorGUI.BeginChangeCheck();
            double newDisplayVelocity = EditorGUILayout.DoubleField("Speed", displayVelocity);
            
            if (EditorGUI.EndChangeCheck()) {
                double newInternalVelocity = newDisplayVelocity;
                
                if (selectedUnit == VelocityUnit.DegPerMillionYears) {
                    double conv = Rotation.CmPerYToRadPerMy * Double3.Rad2Deg;
                    if (Math.Abs(conv) > 1e-15) {
                        newInternalVelocity = newDisplayVelocity / conv;
                    }
                }
                
                SetDriverVelocity(driverData, newInternalVelocity);
                changed = true;
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.LabelField(helpText, EditorStyles.miniLabel);
            
            return changed || unitChanged;
        }

        public static void SetDriverVelocity(DriverData data, double velocity) {
            switch (data) {
                case PointDriverData point:
                    point.Velocity = velocity;
                    break;
                case TrenchDriverData trench:
                    trench.Velocity = velocity;
                    break;
                case RotationalAxisDriverData rotational:
                    rotational.Velocity = velocity;
                    break;
            }
        }
        
        public static double DrawVelocityInput(string label, string fieldLabel, double velocity, string helpText) {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            
            EditorGUI.BeginChangeCheck();
            
            EditorGUILayout.BeginHorizontal();
            double newVelocity = EditorGUILayout.DoubleField(fieldLabel, velocity);
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.LabelField(helpText, EditorStyles.miniLabel);
            
            if (EditorGUI.EndChangeCheck()) {
                return newVelocity;
            }
            return velocity;
        }
        
        #endregion
        
        #region Propagation Direction Input
        
        /// <summary>
        /// Draws propagation direction flags as a multi-select.
        /// </summary>
        public static bool DrawPropagationDirection(DriverData driverData) {
            EditorGUILayout.LabelField("Force Propagation", EditorStyles.boldLabel);
            
            bool changed = false;
            var current = driverData.PropagationDirection;
            
            EditorGUILayout.BeginHorizontal();
            
            EditorGUI.BeginChangeCheck();
            bool upwards = EditorGUILayout.ToggleLeft("Upwards", current.HasFlag(ForcePropagationDirection.Upwards), GUILayout.Width(80));
            bool downwards = EditorGUILayout.ToggleLeft("Downwards", current.HasFlag(ForcePropagationDirection.Downwards), GUILayout.Width(90));
            bool sideways = EditorGUILayout.ToggleLeft("Sideways", current.HasFlag(ForcePropagationDirection.Sideways), GUILayout.Width(80));
            
            if (EditorGUI.EndChangeCheck()) {
                var newDir = ForcePropagationDirection.None;
                if (upwards) newDir |= ForcePropagationDirection.Upwards;
                if (downwards) newDir |= ForcePropagationDirection.Downwards;
                if (sideways) newDir |= ForcePropagationDirection.Sideways;
                driverData.PropagationDirection = newDir;
                changed = true;
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.HelpBox(GetPropagationHelpText(current), MessageType.None);
            
            return changed;
        }
        
        public static string GetPropagationHelpText(ForcePropagationDirection dir) {
            if (dir == ForcePropagationDirection.None) return "Driver affects no features";
            if (dir == ForcePropagationDirection.All) return "Driver affects all features in hierarchy";
            
            var parts = new List<string>();
            if (dir.HasFlag(ForcePropagationDirection.Upwards)) parts.Add("ancestors");
            if (dir.HasFlag(ForcePropagationDirection.Downwards)) parts.Add("descendants");
            if (dir.HasFlag(ForcePropagationDirection.Sideways)) parts.Add("siblings");
            return "Driver affects: " + string.Join(", ", parts);
        }
        
        #endregion
        
        #region Driver List Drawing
        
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
        
        #endregion
    }
    
    #endregion
}
