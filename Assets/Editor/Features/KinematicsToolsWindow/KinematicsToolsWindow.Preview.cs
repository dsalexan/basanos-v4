using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing preview management using specialized driver renderers.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Preview Options

        /// <summary>
        /// Draws the preview options section.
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
            
            // Show driver counts
            int rotationalCount = _selectedFeature?.Children?.FindAll(c => c.Type == FeatureType.RotationalAxisDriver).Count ?? 0;
            int pointCount = _selectedFeature?.Children?.FindAll(c => c.Type == FeatureType.PointVelocityDriver).Count ?? 0;
            int trenchCount = _selectedFeature?.Children?.FindAll(c => c.Type == FeatureType.TrenchVelocityDriver).Count ?? 0;
            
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
            
            EditorGUILayout.HelpBox("Use visibility toggles (✓) next to each driver to show/hide individual drivers.", MessageType.None);
        }

        #endregion

        #region Preview Management

        void ShowPreview() {
            var kinematicsManager = KinematicsVisualization.Instance;
            if (kinematicsManager == null || _selectedFeature == null) return;
            
            var planetSettings = PlanetSettings.GetInstance();
            float sphereRadius = planetSettings != null ? planetSettings.GetRadius() : 1f;
            
            kinematicsManager.ShowPreview(_selectedFeature, sphereRadius);
        }

        void HidePreview() {
            var kinematicsManager = KinematicsVisualization.Instance;
            if (kinematicsManager != null) {
                kinematicsManager.HidePreview();
            }
        }

        void UpdatePreview() {
            if (_selectedFeature == null) {
                HidePreview();
                return;
            }
            
            ShowPreview();
            SceneView.RepaintAll();
        }

        #endregion
    }
}
