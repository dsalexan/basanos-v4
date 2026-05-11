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
        // Note: Timeline state is now in State container (TimelineValue)

        #region Timeline Section

        /// <summary>
        /// Draws the timeline control section.
        /// </summary>
        void DrawTimelineSection() {
            var timelineFoldout = State.GetFoldout("timeline", true);
            timelineFoldout = EditorGUILayout.Foldout(timelineFoldout, "Timeline", true, EditorStyles.foldoutHeader);
            State.SetFoldout("timeline", timelineFoldout);
            if (!timelineFoldout) return;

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
                State.TimelineValue = EditorGUILayout.DoubleField("Current Time (Ma)", State.TimelineValue);
                if (EditorGUI.EndChangeCheck()) {
                    timeline.CurrentTime = State.TimelineValue;
                    SceneView.RepaintAll();
                }

                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField($"Active Features: {(featuresManager != null ? featuresManager.Features.Count(f => f.TemporalRange.IsActiveAtTime(State.TimelineValue)) : 0)}");
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }

        #endregion
    }
}
