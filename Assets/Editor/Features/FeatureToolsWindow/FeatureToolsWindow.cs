using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Editor window for managing geological features and timeline.
    /// Provides tools for creating, editing, and visualizing features.
    /// 
    /// This is the main entry point. Implementation is split across partial classes:
    /// - FeatureToolsWindow.Selection.cs - Selection info display
    /// - FeatureToolsWindow.Timeline.cs - Timeline controls
    /// - FeatureToolsWindow.GeometryFeatures.cs - Feature inspector and editing
    /// - FeatureToolsWindow.FeatureList.cs - Feature list, hierarchy, creation
    /// - FeatureToolsWindow.Helpers.cs - Shared helper methods
    /// - FeatureToolsWindow.Tectonics.cs - Tectonics generation tools
    /// </summary>
    public partial class FeatureToolsWindow : EditorWindow {
        #region Core State
        
        private Vector2 _scrollPos;
        private InteractionManager _interactionManager;
        private InteractionController _interactionController;
        private PlanetSettings _planetSettings;
        private Feature _selectedFeature;
        
        // Foldout states
        private bool _timelineFoldout = true;
        private bool _selectedFeatureFoldout = true;
        private bool _featuresByTypeFoldout = true;
        private bool _selectionInfoFoldout = true;
        private bool _hierarchyFoldout = true;
        private bool _createFeatureFoldout = true;
        
        #endregion

        [MenuItem("Tools/Features/Feature Tools")]
        public static void ShowWindow() {
            var window = GetWindow<FeatureToolsWindow>("Feature Tools");
            window.minSize = new Vector2(350, 500);
            window.Show();
        }

        void OnEnable() {
            // Load initial timeline value
            if (Timeline.Instance != null) _timelineValue = Timeline.Instance.CurrentTime;

            AutoFindInteractionTargets();
            SubscribeInteractionEvents();
            _currentSelection = GetCurrentSelectionSpec();
        }

        void OnDisable() {
            UnsubscribeInteractionEvents();
        }

        void OnGUI() {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawHeader();

            DrawSelectionInfoSection();
            DrawTimelineSection();
            DrawSelectedFeatureSection();
            DrawFeaturesByTypeSection();

            EditorGUILayout.EndScrollView();
        }

        /// <summary>
        /// Draws the header section.
        /// </summary>
        void DrawHeader() {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Feature Tools", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox("Manage geological features and timeline. Features are dynamically created/destroyed based on the current time.", MessageType.Info);
            EditorGUILayout.Space(10);
        }
    }
}
