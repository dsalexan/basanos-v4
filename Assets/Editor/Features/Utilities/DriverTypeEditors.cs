using System;
using Basanos.Runtime.Features.Data;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features.Utilities {
    /// <summary>
    /// Utility methods for drawing driver-specific editing controls.
    /// </summary>
    public static class DriverTypeEditors {
        /// <summary>
        /// Draws the editing controls for a driver feature.
        /// Dispatches to the appropriate editor based on the driver type.
        /// </summary>
        /// <returns>True if any value was modified.</returns>
        public static bool DrawDriverEditor(
            Feature driverFeature,
            ref DriverEditorUIState uiState,
            Action onModified = null)
        {
            if (driverFeature?.DriverData == null) return false;
            
            bool modified = false;
            
            switch (driverFeature.DriverData) {
                case PointDriverData pointData:
                    modified = DrawPointDriverEditor(pointData, ref uiState, onModified);
                    break;
                case TrenchDriverData trenchData:
                    modified = DrawTrenchDriverEditor(trenchData, ref uiState, onModified);
                    break;
                case RotationalAxisDriverData rotationalData:
                    modified = DrawRotationalDriverEditor(rotationalData, ref uiState, onModified);
                    break;
                case SubductionZoneDriverData subductionData:
                    modified = DrawSubductionZoneDriverEditor(subductionData, ref uiState, onModified);
                    break;
            }
            
            return modified;
        }
        
        /// <summary>
        /// Draws the editing controls for a Point driver.
        /// </summary>
        public static bool DrawPointDriverEditor(
            PointDriverData data,
            ref DriverEditorUIState uiState,
            Action onModified = null)
        {
            bool modified = false;
            
            // Anchor Point Input
            Double3 anchor = data.AnchorPoint;
            if (CoordinateInputDrawers.DrawPositionInput("Anchor Point", ref anchor, ref uiState.UseGeographicInput, ref uiState.CachedLatitude, ref uiState.CachedLongitude)) {
                data.AnchorPoint = anchor.normalized;
                modified = true;
            }
            
            EditorGUILayout.Space(5);
            
            // Anchor Presets - capture state in local variable for lambda
            var state = uiState;
            CoordinateInputDrawers.DrawPositionPresets("Anchor Presets", pos => {
                data.AnchorPoint = pos.normalized;
                state.SyncFromPosition(data.AnchorPoint);
                onModified?.Invoke();
            });
            
            EditorGUILayout.Space(5);
            
            // Velocity Input
            if (VelocityInputDrawers.DrawVelocityInputWithUnits("Velocity", data, "(Positive = toward anchor, Negative = away)", ref uiState.VelocityUnit)) {
                modified = true;
            }
            
            EditorGUILayout.Space(5);
            
            // Propagation Direction
            if (PropagationDirectionDrawers.DrawPropagationDirection(data)) {
                modified = true;
            }
            
            if (modified) onModified?.Invoke();
            return modified;
        }
        
        /// <summary>
        /// Draws the editing controls for a Trench driver.
        /// </summary>
        public static bool DrawTrenchDriverEditor(
            TrenchDriverData data,
            ref DriverEditorUIState uiState,
            Action onModified = null)
        {
            bool modified = false;
            
            // Trench points info
            EditorGUILayout.LabelField("Trench Line", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Points: {data.Points.Count}");
            EditorGUILayout.LabelField($"Arc Length: {data.TotalArcLengthRadians * Double3.Rad2Deg:F2}°");
            
            EditorGUILayout.Space(5);
            
            // Velocity Input
            if (VelocityInputDrawers.DrawVelocityInputWithUnits("Velocity", data, "(Positive = toward trench, Negative = away)", ref uiState.VelocityUnit)) {
                modified = true;
            }
            
            EditorGUILayout.Space(5);
            
            // Propagation Direction
            if (PropagationDirectionDrawers.DrawPropagationDirection(data)) {
                modified = true;
            }
            
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox("Use Kinematics Tools window for detailed trench point editing.", UnityEditor.MessageType.Info);
            
            if (modified) onModified?.Invoke();
            return modified;
        }
        
        /// <summary>
        /// Draws the editing controls for a Rotational Axis driver.
        /// </summary>
        public static bool DrawRotationalDriverEditor(
            RotationalAxisDriverData data,
            ref DriverEditorUIState uiState,
            Action onModified = null)
        {
            bool modified = false;
            
            // Axis Input
            Double3 axis = data.Axis;
            if (CoordinateInputDrawers.DrawPositionInput("Rotation Axis (Euler Pole)", ref axis, ref uiState.UseGeographicInput, ref uiState.CachedLatitude, ref uiState.CachedLongitude)) {
                data.Axis = axis.normalized;
                modified = true;
            }
            
            EditorGUILayout.Space(5);
            
            // Axis Presets - capture state in local variable for lambda
            var state = uiState;
            CoordinateInputDrawers.DrawPositionPresets("Axis Presets", pos => {
                data.Axis = pos.normalized;
                state.SyncFromPosition(data.Axis);
                onModified?.Invoke();
            });
            
            EditorGUILayout.Space(5);
            
            // Velocity Input
            if (VelocityInputDrawers.DrawVelocityInputWithUnits("Angular Velocity", data, "(Positive = counter-clockwise, Negative = clockwise)", ref uiState.VelocityUnit)) {
                modified = true;
            }
            
            EditorGUILayout.Space(5);
            
            // Propagation Direction
            if (PropagationDirectionDrawers.DrawPropagationDirection(data)) {
                modified = true;
            }
            
            if (modified) onModified?.Invoke();
            return modified;
        }
        
        /// <summary>
        /// Draws the editing controls for a Subduction Zone driver.
        /// </summary>
        public static bool DrawSubductionZoneDriverEditor(
            SubductionZoneDriverData data,
            ref DriverEditorUIState uiState,
            Action onModified = null)
        {
            bool modified = false;
            
            // Trench geometry info
            EditorGUILayout.LabelField("Trench Geometry", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Points: {data.TrenchPoints.Count}");
            
            EditorGUI.BeginChangeCheck();
            bool closed = EditorGUILayout.Toggle("Closed Loop", data.Closed);
            if (EditorGUI.EndChangeCheck()) {
                data.Closed = closed;
                modified = true;
            }
            
            EditorGUILayout.Space(5);
            
            // Polarity
            EditorGUILayout.LabelField("Fallback Polarity", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            bool isLeftSide = EditorGUILayout.Toggle(
                new GUIContent(
                    "Fallback Downgoing Side",
                    "Used when trench-side geology is unavailable or ambiguous. Enabled means the left side of trench direction is treated as downgoing."),
                data.IsLeftSideSubducting);
            if (EditorGUI.EndChangeCheck()) {
                data.IsLeftSideSubducting = isLeftSide;
                modified = true;
            }
            EditorGUILayout.HelpBox(
                isLeftSide
                    ? "Fallback polarity: left of trench direction is treated as downgoing and right is treated as overriding."
                    : "Fallback polarity: right of trench direction is treated as downgoing and left is treated as overriding.",
                UnityEditor.MessageType.None);
            EditorGUILayout.HelpBox(
                "These values author a trench-centered tangential surface-velocity field in cm/yr. They do not define a solved force law, and downstream arrows visualize the resulting motion after these terms and falloff are evaluated.",
                UnityEditor.MessageType.None);
            
            EditorGUILayout.Space(5);
            
            // Convergence parameters
            EditorGUILayout.LabelField("Convergence", EditorStyles.boldLabel);
            
            EditorGUI.BeginChangeCheck();
            double convRate = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Downgoing Convergence Toward Trench (cm/yr)",
                    "Trench-normal surface velocity prescribed on the downgoing side. This contributes to the resulting tangential motion field; it is not a literal force value."),
                data.ConvergenceRate);
            if (EditorGUI.EndChangeCheck()) {
                data.ConvergenceRate = convRate;
                modified = true;
            }
            
            EditorGUI.BeginChangeCheck();
            float coupling = EditorGUILayout.Slider(
                new GUIContent(
                    "Overriding Compression Coupling",
                    "Fraction of downgoing trench-normal convergence reused as overriding-side trenchward velocity before rollback and trench-parallel shear are applied."),
                (float)data.OverridingCompressionCoupling,
                0f,
                1f);
            if (EditorGUI.EndChangeCheck()) {
                data.OverridingCompressionCoupling = coupling;
                modified = true;
            }
            EditorGUILayout.HelpBox(
                $"Downgoing-side motion uses 100% of the convergence rate. Overriding-side trenchward surface velocity uses {coupling * 100:F0}% of that convergence before rollback and shear are added.",
                UnityEditor.MessageType.None);
            
            EditorGUILayout.Space(5);
            
            // Rollback / back-arc
            EditorGUILayout.LabelField("Rollback / Back-Arc", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            double rollback = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Overriding Rollback / Back-Arc Extension (cm/yr)",
                    "Positive values move the overriding side away from the trench, adding overriding-side rollback or back-arc extension to the resulting surface-motion field."),
                data.RollbackRate);
            if (EditorGUI.EndChangeCheck()) {
                data.RollbackRate = rollback;
                modified = true;
            }
            EditorGUILayout.HelpBox("Positive values add overriding-side motion away from the trench.", UnityEditor.MessageType.None);
            
            EditorGUILayout.Space(5);
            
            // Oblique shear
            EditorGUILayout.LabelField("Oblique Shear", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            double shear = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Trench-Parallel Shear (cm/yr)",
                    "Tangential surface velocity applied parallel to the trench on both sides."),
                data.TrenchParallelRate);
            if (EditorGUI.EndChangeCheck()) {
                data.TrenchParallelRate = shear;
                modified = true;
            }
            
            EditorGUILayout.Space(5);
            
            // Influence / falloff
            EditorGUILayout.LabelField("Influence Zone", EditorStyles.boldLabel);
            
            EditorGUI.BeginChangeCheck();
            double width = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Influence Width (rad)",
                    "Gaussian width of the trench-centered direct applied-motion envelope. Smaller values keep the prescribed motion field closer to the trench."),
                data.InfluenceWidth);
            if (EditorGUI.EndChangeCheck()) {
                data.InfluenceWidth = System.Math.Max(0.01, width);
                modified = true;
            }
            EditorGUILayout.LabelField($"≈ {data.InfluenceWidth * 57.2958:F1}°", EditorStyles.miniLabel);
            
            EditorGUI.BeginChangeCheck();
            double maxInf = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Max Influence (rad)",
                    "Hard angular cutoff beyond which the trench contributes no direct applied motion."),
                data.MaxInfluence);
            if (EditorGUI.EndChangeCheck()) {
                data.MaxInfluence = System.Math.Max(data.InfluenceWidth, maxInf);
                modified = true;
            }
            EditorGUILayout.LabelField($"≈ {data.MaxInfluence * 57.2958:F1}°", EditorStyles.miniLabel);
            
            EditorGUILayout.Space(5);
            
            // Propagation Direction
            if (PropagationDirectionDrawers.DrawPropagationDirection(data)) {
                modified = true;
            }
            
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox("Use Kinematics Tools window for detailed trench point editing.", UnityEditor.MessageType.Info);
            
            if (modified) onModified?.Invoke();
            return modified;
        }
    }
}
