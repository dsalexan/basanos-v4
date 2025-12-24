using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing preview management using specialized force renderers.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Preview Options

        /// <summary>
        /// Draws the preview options section.
        /// Preview visualization is handled automatically by the KinematicsVisualization system.
        /// </summary>
        void DrawPreviewOptions() {
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
            
            bool hasKinematicsManager = KinematicsVisualization.Instance != null;
            
            if (!hasKinematicsManager) {
                EditorGUILayout.HelpBox("Add KinematicsVisualization as a child of FeaturesManager to enable preview.", MessageType.Info);
                return;
            }
            
            bool isPreviewActive = KinematicsVisualization.Instance.IsPreviewActive;
            string previewStatus = isPreviewActive ? "Active" : "Inactive";
            EditorGUILayout.LabelField($"Preview Status: {previewStatus}");
            
            // Show force counts
            int rotationalCount = _selectedFeature?.ForceCount(KinematicDriverType.RotationalAxisVelocity) ?? 0;
            int pointCount = _selectedFeature?.ForceCount(KinematicDriverType.PointVelocity) ?? 0;
            int trenchCount = _selectedFeature?.ForceCount(KinematicDriverType.TrenchVelocity) ?? 0;
            
            if (pointCount > 0 || trenchCount > 0 || rotationalCount > 0) {
                EditorGUILayout.LabelField($"Visualizing: {pointCount} point, {trenchCount} trench, {rotationalCount} rotational");
            }
            
            // Velocity arrow mode dropdown
            EditorGUILayout.Space(5);
            EditorGUI.BeginChangeCheck();
            var currentMode = Basanos.Runtime.Features.Kinematics.Renderer.Drivers.KinematicDriverBuilder.VelocityVisualizationMode;
            var newMode = (Basanos.Runtime.Features.Kinematics.Renderer.VelocityVisualizationMode)EditorGUILayout.EnumPopup("Velocity Arrows", currentMode);
            if (EditorGUI.EndChangeCheck()) {
                Basanos.Runtime.Features.Kinematics.Renderer.Drivers.KinematicDriverBuilder.VelocityVisualizationMode = newMode;
                UpdatePreview();
            }

            EditorGUI.BeginChangeCheck();
            var fixedLength = Basanos.Runtime.Features.Kinematics.Renderer.Drivers.KinematicDriverBuilder.FixedVelocityLength;
            var newFixedLength = EditorGUILayout.Toggle("Fix Arrow Length (Cell Diameter)", fixedLength);
            if (EditorGUI.EndChangeCheck()) {
                Basanos.Runtime.Features.Kinematics.Renderer.Drivers.KinematicDriverBuilder.FixedVelocityLength = newFixedLength;
                UpdatePreview();
            }
            
            EditorGUILayout.HelpBox("Use visibility toggles (✓) next to each force to show/hide individual forces.", MessageType.None);
        }

        #endregion

        #region Preview Management

        /// <summary>
        /// Shows the preview for the currently selected feature.
        /// </summary>
        void ShowPreview() {
            var kinematicsManager = KinematicsVisualization.Instance;
            if (kinematicsManager == null || _selectedFeature == null) return;
            
            var planetSettings = PlanetSettings.GetInstance();
            float sphereRadius = planetSettings != null ? planetSettings.GetRadius() : 1f;
            
            kinematicsManager.ShowPreview(_selectedFeature, sphereRadius);
        }

        /// <summary>
        /// Hides the preview.
        /// </summary>
        void HidePreview() {
            var kinematicsManager = KinematicsVisualization.Instance;
            if (kinematicsManager != null) {
                kinematicsManager.HidePreview();
            }
        }

        /// <summary>
        /// Updates the preview for the selected feature.
        /// Always calls ShowPreview to ensure the preview is created/updated.
        /// </summary>
        void UpdatePreview() {
            if (_selectedFeature == null) {
                HidePreview();
                return;
            }
            
            // Always call ShowPreview - it handles both creation and update
            ShowPreview();
            SceneView.RepaintAll();
        }

        #endregion
    }
}
