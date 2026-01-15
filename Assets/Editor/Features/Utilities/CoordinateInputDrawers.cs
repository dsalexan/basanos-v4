using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features.Utilities {
    /// <summary>
    /// Utility methods for drawing coordinate input controls.
    /// </summary>
    public static class CoordinateInputDrawers {
        /// <summary>
        /// Draws geographic coordinate input fields (latitude/longitude).
        /// </summary>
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
        
        /// <summary>
        /// Draws cartesian coordinate input fields (X/Y/Z).
        /// </summary>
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
        
        /// <summary>
        /// Draws a position input with toggle between geographic and cartesian modes.
        /// </summary>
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
        
        /// <summary>
        /// Draws simple position preset buttons (poles and equator).
        /// </summary>
        public static void DrawPositionPresets(string label, System.Action<Double3> onPresetSelected) {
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
        }
    }
}
