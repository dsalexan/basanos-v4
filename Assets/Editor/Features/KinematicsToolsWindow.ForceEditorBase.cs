using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    #region Force Editor Configuration Interface
    
    /// <summary>
    /// Configuration interface for generic force list editing.
    /// Each force type implements this to customize list behavior.
    /// </summary>
    public interface IForceEditorConfig<T> where T : BaseKinematicDriver {
        #region List Management
        
        /// <summary>Gets or initializes the force list from a feature.</summary>
        List<BaseKinematicDriver> GetOrCreateForceList(Feature feature);
        
        /// <summary>Creates a new default force with the given color index for palette selection.</summary>
        T CreateDefault(int colorIndex);
        
        /// <summary>Returns a new force with visibility changed.</summary>
        T WithVisibility(T force, bool visible);
        
        /// <summary>Returns a new force with color changed.</summary>
        T WithColor(T force, Color color);
        
        /// <summary>Gets whether the force is currently visible for preview.</summary>
        bool GetVisibility(T force);
        
        /// <summary>Gets the force's color.</summary>
        Color GetColor(T force);
        
        #endregion
        
        #region Display
        
        /// <summary>Display name for this force type (e.g., "Point Forces").</summary>
        string ForceTypeName { get; }
        
        /// <summary>Label for the add button (e.g., "+ Add Force").</summary>
        string AddButtonLabel { get; }
        
        /// <summary>Help text shown when no forces exist.</summary>
        string EmptyListHelpText { get; }
        
        /// <summary>Gets the display text for a force entry in the list.</summary>
        string GetEntryDisplayText(T force, int index);
        
        /// <summary>Default color palette for auto-assigning colors.</summary>
        Color[] DefaultColors { get; }
        
        #endregion
    }
    
    #endregion
    
    #region Force Editor State
    
    /// <summary>
    /// Holds mutable state for a force editor (selected index, scroll position, etc.)
    /// </summary>
    public class ForceEditorState {
        public int SelectedIndex;
        public Vector2 ScrollPosition;
        
        /// <summary>
        /// Clamps the selected index to valid range for the given count.
        /// </summary>
        public void ClampIndex(int count) {
            if (count == 0) {
                SelectedIndex = 0;
                return;
            }
            if (SelectedIndex >= count) {
                SelectedIndex = count - 1;
            }
            if (SelectedIndex < 0) {
                SelectedIndex = 0;
            }
        }
    }
    
    #endregion
    
    #region Force Editor Base Implementation
    
    /// <summary>
    /// Partial class containing shared force editor infrastructure.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Force List Drawing
        
        /// <summary>
        /// Draws a generic force list with all common UI elements.
        /// </summary>
        /// <typeparam name="T">The force struct type.</typeparam>
        /// <param name="config">Configuration for this force type.</param>
        /// <param name="state">Mutable state (selected index, scroll position).</param>
        /// <param name="onSelectionChanged">Called when selection changes.</param>
        /// <param name="onForceAdded">Called when a new force is added.</param>
        /// <param name="onListModified">Called when the list is modified (add/remove/visibility/color).</param>
        /// <returns>The currently selected force, or null if none.</returns>
        T DrawForceList<T>(
            IForceEditorConfig<T> config,
            ForceEditorState state,
            Action onSelectionChanged = null,
            Action onForceAdded = null,
            Action onListModified = null) where T : BaseKinematicDriver 
        {
            EditorGUILayout.LabelField(config.ForceTypeName, EditorStyles.boldLabel);
            
            var forceList = config.GetOrCreateForceList(_selectedFeature);
            
            // Add force button
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(config.AddButtonLabel, GUILayout.Height(25))) {
                Undo.RecordObject(FeaturesManager.Instance, $"Add {config.ForceTypeName}");
                int colorIndex = forceList.Count % config.DefaultColors.Length;
                forceList.Add(config.CreateDefault(colorIndex));
                state.SelectedIndex = forceList.Count - 1;
                EditorUtility.SetDirty(FeaturesManager.Instance);
                onForceAdded?.Invoke();
                onListModified?.Invoke();
            }
            EditorGUILayout.EndHorizontal();
            
            if (forceList.Count == 0) {
                EditorGUILayout.HelpBox(config.EmptyListHelpText, MessageType.Info);
                return null;
            }
            
            // Show All / Hide All buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Show All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, $"Show All {config.ForceTypeName}");
                for (int i = 0; i < forceList.Count; i++) {
                    forceList[i] = config.WithVisibility((T)forceList[i], true);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                onListModified?.Invoke();
            }
            if (GUILayout.Button("Hide All", GUILayout.Height(20))) {
                Undo.RecordObject(FeaturesManager.Instance, $"Hide All {config.ForceTypeName}");
                for (int i = 0; i < forceList.Count; i++) {
                    forceList[i] = config.WithVisibility((T)forceList[i], false);
                }
                EditorUtility.SetDirty(FeaturesManager.Instance);
                onListModified?.Invoke();
            }
            EditorGUILayout.EndHorizontal();
            
            // Clamp selected index
            state.ClampIndex(forceList.Count);
            
            EditorGUILayout.Space(5);
            
            // Scrollable list with dynamic height
            float entryHeight = 24f;
            float minHeight = 50f;
            float maxHeight = 400f;
            float dynamicHeight = Mathf.Clamp(forceList.Count * entryHeight, minHeight, maxHeight);
            state.ScrollPosition = EditorGUILayout.BeginScrollView(state.ScrollPosition, GUILayout.Height(dynamicHeight));
            
            for (int i = 0; i < forceList.Count; i++) {
                var force = (T)forceList[i];
                bool isSelected = i == state.SelectedIndex;
                
                EditorGUILayout.BeginHorizontal(isSelected ? EditorStyles.helpBox : EditorStyles.inspectorDefaultMargins);
                
                // Visibility toggle
                EditorGUI.BeginChangeCheck();
                bool isVisible = EditorGUILayout.Toggle(config.GetVisibility(force), GUILayout.Width(20));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, $"Toggle {config.ForceTypeName} Visibility");
                    forceList[i] = config.WithVisibility(force, isVisible);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    onListModified?.Invoke();
                }
                
                // Color field
                EditorGUI.BeginChangeCheck();
                Color newColor = EditorGUILayout.ColorField(GUIContent.none, config.GetColor(force), false, false, false, GUILayout.Width(40));
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, $"Change {config.ForceTypeName} Color");
                    forceList[i] = config.WithColor(force, newColor);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    onListModified?.Invoke();
                }
                
                // Selection indicator
                EditorGUILayout.LabelField(isSelected ? "►" : " ", GUILayout.Width(15));
                
                // Force info button
                string displayText = config.GetEntryDisplayText(force, i);
                if (GUILayout.Button(displayText, isSelected ? EditorStyles.boldLabel : EditorStyles.label)) {
                    state.SelectedIndex = i;
                    onSelectionChanged?.Invoke();
                }
                
                // Remove button
                if (GUILayout.Button("✕", GUILayout.Width(25))) {
                    Undo.RecordObject(FeaturesManager.Instance, $"Remove {config.ForceTypeName}");
                    forceList.RemoveAt(i);
                    state.ClampIndex(forceList.Count);
                    EditorUtility.SetDirty(FeaturesManager.Instance);
                    onListModified?.Invoke();
                    GUIUtility.ExitGUI();
                }
                
                EditorGUILayout.EndHorizontal();
            }
            
            EditorGUILayout.EndScrollView();
            
            // Return selected force
            if (state.SelectedIndex >= 0 && state.SelectedIndex < forceList.Count) {
                return (T)forceList[state.SelectedIndex];
            }
            return null;
        }
        
        #endregion
        
        #region Coordinate Input Helpers
        
        /// <summary>
        /// Draws geographic (latitude/longitude) input fields.
        /// </summary>
        /// <returns>True if values changed.</returns>
        bool DrawGeographicInput(ref double latitude, ref double longitude) {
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
        
        /// <summary>
        /// Draws cartesian (x, y, z) input fields.
        /// </summary>
        /// <returns>True if values changed.</returns>
        bool DrawCartesianInput(ref Double3 value) {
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
        
        /// <summary>
        /// Draws a combined position input with geographic/cartesian toggle.
        /// </summary>
        /// <param name="label">Section label.</param>
        /// <param name="position">The position value (will be normalized).</param>
        /// <param name="useGeographic">Toggle state for input mode.</param>
        /// <param name="cachedLat">Cached latitude for geographic mode.</param>
        /// <param name="cachedLon">Cached longitude for geographic mode.</param>
        /// <returns>True if the position changed.</returns>
        bool DrawPositionInput(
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
                        // Sync cached geographic values
                        var (lat, lon) = Sphere.ToGeographic(position);
                        cachedLat = lat;
                        cachedLon = lon;
                        return true;
                    }
                }
            }
            return false;
        }
        
        /// <summary>
        /// Syncs cached geographic values from a cartesian position.
        /// </summary>
        void SyncGeographicCache(Double3 position, ref double cachedLat, ref double cachedLon) {
            var (lat, lon) = Sphere.ToGeographic(position);
            cachedLat = lat;
            cachedLon = lon;
        }
        
        #endregion
        
        #region Velocity Input Helper
        
        /// <summary>
        /// Draws a velocity/magnitude input field.
        /// Velocity is stored in cm/y internally.
        /// </summary>
        /// <param name="label">Section label.</param>
        /// <param name="kinematicDriver">The force being edited.</param>
        /// <param name="helpText">Help text shown below the field.</param>
        /// <returns>True if the velocity was changed.</returns>
        bool DrawVelocityInputWithUnits(string label, BaseKinematicDriver kinematicDriver, string helpText) {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            
            bool changed = false;
            
            // Get the velocity from the specific driver type (always in cm/y)
            double internalVelocity = GetDriverVelocity(kinematicDriver);
            double displayVelocity = internalVelocity;
            
            // Convert to display units if needed
            if (_selectedVelocityUnit == VelocityUnit.DegPerMillionYears) {
                // 1 cm/y = (10^6 / R) * (180/PI) °/My
                displayVelocity = internalVelocity * Rotation.CmPerYToRadPerMy * Double3.Rad2Deg;
            }
            
            EditorGUILayout.BeginHorizontal();
            
            // Unit selection dropdown
            EditorGUI.BeginChangeCheck();
            _selectedVelocityUnit = (VelocityUnit)EditorGUILayout.Popup((int)_selectedVelocityUnit, _velocityUnitNames, GUILayout.Width(60));
            if (EditorGUI.EndChangeCheck()) {
                Repaint();
            }
            
            // Velocity input
            EditorGUI.BeginChangeCheck();
            double newDisplayVelocity = EditorGUILayout.DoubleField("Speed", displayVelocity);
            
            if (EditorGUI.EndChangeCheck()) {
                double newInternalVelocity = newDisplayVelocity;
                
                // Convert back to internal units (cm/y) if needed
                if (_selectedVelocityUnit == VelocityUnit.DegPerMillionYears) {
                    double conv = Rotation.CmPerYToRadPerMy * Double3.Rad2Deg;
                    if (Math.Abs(conv) > 1e-15) {
                        newInternalVelocity = newDisplayVelocity / conv;
                    }
                }
                
                SetDriverVelocity(kinematicDriver, newInternalVelocity);
                changed = true;
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.LabelField(helpText, EditorStyles.miniLabel);
            
            return changed;
        }

        
        /// <summary>
        /// Gets the velocity from a kinematic driver (handles different driver types).
        /// </summary>
        double GetDriverVelocity(BaseKinematicDriver driver) {
            return driver switch {
                PointVelocityDriver point => point.Velocity,
                TrenchVelocityDriver trench => trench.Velocity,
                RotationalAxisVelocityDriver rotational => rotational.Velocity,
                _ => 0.0
            };
        }
        
        /// <summary>
        /// Sets the velocity on a kinematic driver (handles different driver types).
        /// </summary>
        void SetDriverVelocity(BaseKinematicDriver driver, double velocity) {
            switch (driver) {
                case PointVelocityDriver point:
                    point.Velocity = velocity;
                    break;
                case TrenchVelocityDriver trench:
                    trench.Velocity = velocity;
                    break;
                case RotationalAxisVelocityDriver rotational:
                    rotational.Velocity = velocity;
                    break;
            }
        }
        
        /// <summary>
        /// Draws a velocity/magnitude input field (legacy method without units).
        /// </summary>
        /// <param name="label">Section label.</param>
        /// <param name="fieldLabel">Field label.</param>
        /// <param name="velocity">Current velocity value.</param>
        /// <param name="helpText">Help text shown below the field.</param>
        /// <returns>The new velocity value, or the original if unchanged.</returns>
        double DrawVelocityInput(string label, string fieldLabel, double velocity, string helpText) {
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
        
        #region Preset Buttons Helper
        
        /// <summary>
        /// Draws preset position buttons (poles, feature center, from selection).
        /// </summary>
        /// <param name="label">Section label.</param>
        /// <param name="onPresetSelected">Called with the selected position.</param>
        /// <param name="showFeatureCenter">Whether to show "Feature Center" button.</param>
        /// <param name="showFromSelection">Whether to show "From Selection" button.</param>
        void DrawPositionPresets(
            string label,
            Action<Double3> onPresetSelected,
            bool showFeatureCenter = true,
            bool showFromSelection = true) 
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            
            EditorGUILayout.BeginHorizontal();
            
            if (GUILayout.Button("North Pole", GUILayout.Height(25))) {
                onPresetSelected(Double3.up);
            }
            
            if (GUILayout.Button("Equator (0°)", GUILayout.Height(25))) {
                onPresetSelected(Double3.forward);
            }
            
            if (GUILayout.Button("South Pole", GUILayout.Height(25))) {
                onPresetSelected(-Double3.up);
            }
            
            EditorGUILayout.EndHorizontal();
            
            if (showFeatureCenter) {
                bool hasPolygon = _selectedFeature?.SphericalPolygons != null && 
                                  _selectedFeature.SphericalPolygons.Count > 0;
                EditorGUI.BeginDisabledGroup(!hasPolygon);
                if (GUILayout.Button("Feature Center (Local Rotation)", GUILayout.Height(25))) {
                    Double3? centroid = GetFeatureCentroid();
                    if (centroid.HasValue) {
                        onPresetSelected(centroid.Value);
                    }
                }
                EditorGUI.EndDisabledGroup();
                
                if (!hasPolygon) {
                    EditorGUILayout.LabelField("(Feature needs a valid polygon)", EditorStyles.miniLabel);
                }
            }
            
            if (showFromSelection) {
                EditorGUI.BeginDisabledGroup(!HasSelection);
                if (GUILayout.Button("From Selection (Centroid)", GUILayout.Height(25))) {
                    Double3? centroid = GetSelectionCentroid();
                    if (centroid.HasValue) {
                        onPresetSelected(centroid.Value);
                    }
                }
                EditorGUI.EndDisabledGroup();
                
                if (!HasSelection) {
                    EditorGUILayout.LabelField("(Use Interaction tools to select cells)", EditorStyles.miniLabel);
                }
            }
        }
        
        #endregion
        
        #region Centroid Calculation Helpers
        
        /// <summary>
        /// Gets the centroid of the selected feature's spherical polygon.
        /// </summary>
        /// <returns>Normalized centroid, or null if feature has no valid polygon.</returns>
        Double3? GetFeatureCentroid() {
            if (_selectedFeature?.SphericalPolygons == null || _selectedFeature.SphericalPolygons.Count == 0) {
                return null;
            }
            
            Double3 sum = Double3.zero;
            int count = 0;
            foreach (var polygon in _selectedFeature.SphericalPolygons) {
                foreach (var vertex in polygon) {
                    sum += vertex;
                    count++;
                }
            }
            
            if (count > 0 && sum.sqrMagnitude > Double3.kEpsilon) {
                return (sum / count).normalized;
            }
            return null;
        }
        
        /// <summary>
        /// Gets the centroid of the current cell selection.
        /// </summary>
        /// <returns>Normalized centroid, or null if no valid selection.</returns>
        Double3? GetSelectionCentroid() {
            if (!HasSelection) return null;
            UnityEngine.Debug.Assert(CurrentSelection != null, nameof(CurrentSelection) + " != null");
            
            var dual = Builder.GetOrBuild(CurrentSelection.Value.Vertex.Resolution);
            Double3 centroid = Double3.zero;
            int count = 0;
            
            foreach (var cellIndex in CurrentSelectionCells) {
                var cell = dual.GetCell(cellIndex);
                if (cell != null) {
                    centroid += cell.Centre;
                    count++;
                }
            }
            
            if (count > 0) {
                return (centroid / count).normalized;
            }
            return null;
        }
        
        #endregion
    }
    
    #endregion
}
