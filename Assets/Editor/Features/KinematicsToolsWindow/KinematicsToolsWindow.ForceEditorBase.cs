using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    #region Driver Editor Base Implementation
    
    /// <summary>
    /// Partial class containing shared driver editor infrastructure.
    /// Uses DriverEditorUtils for shared functionality.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Driver List Drawing
        
        /// <summary>
        /// Draws a generic driver feature list with all common UI elements.
        /// Wraps DriverEditorUtils.DrawDriverList for KinematicsToolsWindow context.
        /// </summary>
        Feature DrawDriverList<T>(
            IDriverEditorConfig<T> config,
            DriverEditorState state,
            Action onSelectionChanged = null,
            Action onDriverAdded = null,
            Action onListModified = null) where T : DriverData 
        {
            return DriverEditorUtils.DrawDriverList(
                _selectedFeature,
                config,
                state,
                onSelectionChanged,
                onDriverAdded,
                onListModified
            );
        }
        
        #endregion
        
        #region Coordinate Input Helpers
        
        bool DrawGeographicInput(ref double latitude, ref double longitude) {
            return DriverEditorUtils.DrawGeographicInput(ref latitude, ref longitude);
        }
        
        bool DrawCartesianInput(ref Double3 value) {
            return DriverEditorUtils.DrawCartesianInput(ref value);
        }
        
        bool DrawPositionInput(
            string label,
            ref Double3 position,
            ref bool useGeographic,
            ref double cachedLat,
            ref double cachedLon) 
        {
            return DriverEditorUtils.DrawPositionInput(label, ref position, ref useGeographic, ref cachedLat, ref cachedLon);
        }
        
        void SyncGeographicCache(Double3 position, ref double cachedLat, ref double cachedLon) {
            DriverEditorUtils.SyncGeographicCache(position, ref cachedLat, ref cachedLon);
        }
        
        #endregion
        
        #region Velocity Input Helper
        
        /// <summary>
        /// Draws a velocity input field for DriverData.
        /// </summary>
        bool DrawVelocityInputWithUnits(string label, DriverData driverData, string helpText) {
            var unit = (DriverEditorUtils.VelocityUnit)_selectedVelocityUnit;
            bool result = DriverEditorUtils.DrawVelocityInputWithUnits(label, driverData, helpText, ref unit);
            _selectedVelocityUnit = (VelocityUnit)unit;
            return result;
        }

        void SetDriverVelocity(DriverData data, double velocity) {
            DriverEditorUtils.SetDriverVelocity(data, velocity);
        }
        
        double DrawVelocityInput(string label, string fieldLabel, double velocity, string helpText) {
            return DriverEditorUtils.DrawVelocityInput(label, fieldLabel, velocity, helpText);
        }
        
        #endregion
        
        #region Propagation Direction Input
        
        /// <summary>
        /// Draws propagation direction flags as a multi-select.
        /// </summary>
        bool DrawPropagationDirection(DriverData driverData) {
            return DriverEditorUtils.DrawPropagationDirection(driverData);
        }
        
        string GetPropagationHelpText(ForcePropagationDirection dir) {
            return DriverEditorUtils.GetPropagationHelpText(dir);
        }
        
        #endregion
        
        #region Preset Buttons Helper
        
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

