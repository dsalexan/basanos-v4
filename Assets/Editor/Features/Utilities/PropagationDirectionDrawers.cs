using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features.Utilities {
    
    /// <summary>
    /// Utility methods for drawing propagation direction controls.
    /// </summary>
    public static class PropagationDirectionDrawers {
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
        
        /// <summary>
        /// Gets help text describing the current propagation direction.
        /// </summary>
        public static string GetPropagationHelpText(ForcePropagationDirection dir) {
            if (dir == ForcePropagationDirection.None) return "Driver affects no features";
            if (dir == ForcePropagationDirection.All) return "Driver affects all features in hierarchy";
            
            var parts = new List<string>();
            if (dir.HasFlag(ForcePropagationDirection.Upwards)) parts.Add("ancestors");
            if (dir.HasFlag(ForcePropagationDirection.Downwards)) parts.Add("descendants");
            if (dir.HasFlag(ForcePropagationDirection.Sideways)) parts.Add("siblings");

            return "Driver affects: " + string.Join(", ", parts);
        }
    }
}
