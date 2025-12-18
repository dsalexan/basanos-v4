using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Kinematics.Renderer.Forces;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Features.Kinematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    #region Preview Partial
    
    /// <summary>
    /// Partial class containing preview management using specialized force renderers.
    /// </summary>
    public partial class KinematicsToolsWindow {
        #region Preview Options

        /// <summary>
        /// Draws the preview options (composite toggle, motion arc mode dropdown, and fixed length toggle).
        /// Uses the new specialized renderers instead of the deprecated KinematicsPreviewRenderer.
        /// </summary>
        void DrawPreviewOptions() {
            bool hasKinematicsManager = KinematicsManager.Instance != null;
            
            EditorGUI.BeginDisabledGroup(!hasKinematicsManager);
            
            var pointRenderer = KinematicsManager.Instance?.PointTractionRenderer;
            if (pointRenderer != null) {
                EditorGUILayout.LabelField("Point Force Preview", EditorStyles.boldLabel);
                
                // Composite force toggle
                EditorGUI.BeginChangeCheck();
                pointRenderer.ShowCompositeRotation = EditorGUILayout.Toggle("Show Composite", pointRenderer.ShowCompositeRotation);
                if (EditorGUI.EndChangeCheck()) {
                    UpdatePreview();
                }
                
                // Disable motion mode when composite is active (forces Cell mode)
                EditorGUI.BeginDisabledGroup(pointRenderer.ShowCompositeRotation);
                
                // Motion arc mode dropdown
                EditorGUI.BeginChangeCheck();
                pointRenderer.MotionMode = (MotionArcMode)EditorGUILayout.EnumPopup("Motion Arc Mode", pointRenderer.MotionMode);
                if (EditorGUI.EndChangeCheck()) {
                    UpdatePreview();
                }
                
                EditorGUI.EndDisabledGroup();
                
                // Fixed arc length toggle (available in all modes including composite)
                EditorGUI.BeginChangeCheck();
                pointRenderer.UseFixedArcLength = EditorGUILayout.Toggle("Fixed Arc Length", pointRenderer.UseFixedArcLength);
                if (EditorGUI.EndChangeCheck()) {
                    UpdatePreview();
                }
            }
            
            var trenchRenderer = KinematicsManager.Instance?.TrenchTractionRenderer;
            if (trenchRenderer != null) {
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Trench Force Preview", EditorStyles.boldLabel);
                
                // Show trench preview status
                bool hasPolygon = _selectedFeature?.SphericalPolygon != null && _selectedFeature.SphericalPolygon.Count >= 3;
                int trenchCount = _selectedFeature?.TrenchForces?.Count ?? 0;
                
                if (trenchCount > 0) {
                    // Motion arc mode dropdown
                    EditorGUI.BeginChangeCheck();
                    trenchRenderer.MotionMode = (MotionArcMode)EditorGUILayout.EnumPopup("Motion Arc Mode", trenchRenderer.MotionMode);
                    if (EditorGUI.EndChangeCheck()) {
                        UpdatePreview();
                    }
                    
                    // Fixed arc length toggle
                    EditorGUI.BeginChangeCheck();
                    trenchRenderer.UseFixedArcLength = EditorGUILayout.Toggle("Fixed Arc Length", trenchRenderer.UseFixedArcLength);
                    if (EditorGUI.EndChangeCheck()) {
                        UpdatePreview();
                    }
                    
                    if (!hasPolygon) {
                        EditorGUILayout.HelpBox("Motion arcs require a feature polygon (3+ vertices).", MessageType.Info);
                    }
                } else {
                    EditorGUILayout.LabelField("No trench forces defined.");
                }
            }
            
            var rotationalRenderer = KinematicsManager.Instance?.RotationalAxisRenderer;
            if (rotationalRenderer != null) {
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Rotational Axis Preview", EditorStyles.boldLabel);
                
                // Motion arc mode dropdown for rotational
                EditorGUI.BeginChangeCheck();
                rotationalRenderer.MotionMode = (MotionArcMode)EditorGUILayout.EnumPopup("Motion Arc Mode", rotationalRenderer.MotionMode);
                if (EditorGUI.EndChangeCheck()) {
                    UpdatePreview();
                }
                
                // Fixed arc length toggle
                EditorGUI.BeginChangeCheck();
                rotationalRenderer.UseFixedArcLength = EditorGUILayout.Toggle("Fixed Arc Length", rotationalRenderer.UseFixedArcLength);
                if (EditorGUI.EndChangeCheck()) {
                    UpdatePreview();
                }
            }
            
            EditorGUI.EndDisabledGroup();
            
            if (!hasKinematicsManager) {
                EditorGUILayout.HelpBox("Add KinematicsManager as a child of FeaturesManager to enable preview.", MessageType.Info);
            }
            
            EditorGUILayout.HelpBox("Use visibility toggles (✓) next to each force to show/hide individual forces.", MessageType.None);
        }

        #endregion

        #region Preview Management

        /// <summary>
        /// Shows the preview for the currently selected feature.
        /// </summary>
        void ShowPreview() {
            var kinematicsManager = KinematicsManager.Instance;
            if (kinematicsManager == null || _selectedFeature == null) return;
            
            var planetSettings = PlanetSettings.GetInstance();
            float sphereRadius = planetSettings != null ? planetSettings.GetRadius() : 1f;
            
            kinematicsManager.ShowPreview(_selectedFeature, sphereRadius);
        }

        /// <summary>
        /// Hides the preview.
        /// </summary>
        void HidePreview() {
            var kinematicsManager = KinematicsManager.Instance;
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
    
    #endregion
}
