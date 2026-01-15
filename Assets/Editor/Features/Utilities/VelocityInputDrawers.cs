using System;
using Basanos.Runtime.Features.Data;
using Basanos.Utilities.Spherical;
using UnityEditor;

namespace Basanos.Editor.Features.Utilities {
    /// <summary>
    /// Utility methods for drawing velocity input controls.
    /// </summary>
    public static class VelocityInputDrawers {
        /// <summary>
        /// Draws a velocity input field for DriverData with unit selection.
        /// </summary>
        public static bool DrawVelocityInputWithUnits(
            string label, 
            DriverData driverData, 
            string helpText,
            ref Rotation.AngularVelocityUnit selectedUnit) 
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            
            bool changed = false;
            
            double internalVelocity = driverData.GetVelocity();
            double displayVelocity = internalVelocity;
            
            if (selectedUnit == Rotation.AngularVelocityUnit.DegreesPerMillionYears) {
                displayVelocity = internalVelocity * Rotation.CmPerYToRadPerMy * Basanos.Utilities.Mathematics.Double3.Rad2Deg;
            }
            
            EditorGUILayout.BeginHorizontal();
            
            EditorGUI.BeginChangeCheck();
            selectedUnit = (Rotation.AngularVelocityUnit)EditorGUILayout.Popup((int)selectedUnit, Rotation.AngularVelocityUnitNames, UnityEngine.GUILayout.Width(60));
            bool unitChanged = EditorGUI.EndChangeCheck();
            
            EditorGUI.BeginChangeCheck();
            double newDisplayVelocity = EditorGUILayout.DoubleField("Speed", displayVelocity);
            
            if (EditorGUI.EndChangeCheck()) {
                double newInternalVelocity = newDisplayVelocity;
                
                if (selectedUnit == Rotation.AngularVelocityUnit.DegreesPerMillionYears) {
                    double conv = Rotation.CmPerYToRadPerMy * Basanos.Utilities.Mathematics.Double3.Rad2Deg;
                    if (Math.Abs(conv) > 1e-15) newInternalVelocity = newDisplayVelocity / conv;
                }
                
                SetDriverVelocity(driverData, newInternalVelocity);
                changed = true;
            }
            
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.LabelField(helpText, EditorStyles.miniLabel);
            
            return changed || unitChanged;
        }

        /// <summary>
        /// Sets velocity on a driver data object.
        /// </summary>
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
                case SubductionZoneDriverData subduction:
                    subduction.ConvergenceRate = velocity;
                    break;
            }
        }
        
        /// <summary>
        /// Draws a simple velocity input field (no unit conversion).
        /// </summary>
        public static double DrawVelocityInput(string label, string fieldLabel, double velocity, string helpText) {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            
            EditorGUI.BeginChangeCheck();
            
            EditorGUILayout.BeginHorizontal();
            double newVelocity = EditorGUILayout.DoubleField(fieldLabel, velocity);
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.LabelField(helpText, EditorStyles.miniLabel);
            
            if (EditorGUI.EndChangeCheck()) return newVelocity;
            return velocity;
        }
    }
}
