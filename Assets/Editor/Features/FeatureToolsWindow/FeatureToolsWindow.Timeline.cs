using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing timeline control section.
    /// </summary>
    public partial class FeatureToolsWindow {
        #region Timeline State
        
        private double _timelineValue = 0.0;
        
        #endregion
        
        #region Timeline Section
        
        /// <summary>
        /// Draws the timeline control section.
        /// </summary>
        void DrawTimelineSection() {
            _timelineFoldout = EditorGUILayout.Foldout(_timelineFoldout, "Timeline", true, EditorStyles.foldoutHeader);
            if (!_timelineFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            // Check if managers exist in scene
            var timeline = Timeline.Instance;
            var featuresManager = FeaturesManager.Instance;

            if (timeline == null) {
                EditorGUILayout.HelpBox("Timeline not found in scene. Click 'Create Timeline' to add it.", MessageType.Warning);
                if (GUILayout.Button("Create Timeline")) {
                    var go = new GameObject("Timeline");
                    go.AddComponent<Timeline>();
                    Undo.RegisterCreatedObjectUndo(go, "Create Timeline");
                }
            } else {
                EditorGUI.BeginChangeCheck();
                _timelineValue = EditorGUILayout.DoubleField("Current Time (Ma)", _timelineValue);
                if (EditorGUI.EndChangeCheck()) {
                    timeline.CurrentTime = _timelineValue;
                    SceneView.RepaintAll();
                }

                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField($"Active Features: {(featuresManager != null ? featuresManager.Features.Count(f => f.TemporalRange.IsActiveAtTime(_timelineValue)) : 0)}");
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }
        
        #endregion
    }
}
