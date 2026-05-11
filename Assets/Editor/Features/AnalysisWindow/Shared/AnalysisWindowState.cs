using System;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;

using UnityEditor;

using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Shared SessionState-backed state for dedicated analysis windows.
    /// Concrete windows add their own persisted fields by overriding the additional hooks.
    /// </summary>
    [Serializable]
    public abstract class AnalysisWindowState {
        public Vector2 ScrollPosition;
        public string SelectedTargetFeatureId;
        public bool TargetSelectionFoldout = true;
        public bool RunStatusFoldout = true;
        public bool VisualizationFoldout = true;
        public bool ShowVisualization;

        protected abstract string SessionKeyPrefix { get; }

        public void SaveToSession() {
            SessionState.SetFloat(SessionKeyPrefix + "ScrollX", ScrollPosition.x);
            SessionState.SetFloat(SessionKeyPrefix + "ScrollY", ScrollPosition.y);
            SessionState.SetString(SessionKeyPrefix + "SelectedTargetFeatureId", SelectedTargetFeatureId ?? "");
            SessionState.SetBool(SessionKeyPrefix + "TargetSelectionFoldout", TargetSelectionFoldout);
            SessionState.SetBool(SessionKeyPrefix + "RunStatusFoldout", RunStatusFoldout);
            SessionState.SetBool(SessionKeyPrefix + "VisualizationFoldout", VisualizationFoldout);
            SessionState.SetBool(SessionKeyPrefix + "ShowVisualization", ShowVisualization);

            SaveAdditionalSessionState();
        }

        public void LoadFromSession() {
            ScrollPosition = new Vector2(
                SessionState.GetFloat(SessionKeyPrefix + "ScrollX", 0f),
                SessionState.GetFloat(SessionKeyPrefix + "ScrollY", 0f));

            SelectedTargetFeatureId = SessionState.GetString(SessionKeyPrefix + "SelectedTargetFeatureId", "");
            if (string.IsNullOrEmpty(SelectedTargetFeatureId)) {
                SelectedTargetFeatureId = null;
            }

            TargetSelectionFoldout = SessionState.GetBool(SessionKeyPrefix + "TargetSelectionFoldout", true);
            RunStatusFoldout = SessionState.GetBool(SessionKeyPrefix + "RunStatusFoldout", true);
            VisualizationFoldout = SessionState.GetBool(SessionKeyPrefix + "VisualizationFoldout", true);
            ShowVisualization = SessionState.GetBool(SessionKeyPrefix + "ShowVisualization", false);

            LoadAdditionalSessionState();
        }

        public virtual void SyncWithManager(FeaturesManager manager) {
            if (!string.IsNullOrEmpty(SelectedTargetFeatureId) &&
                manager?.FindFeatureById(SelectedTargetFeatureId) == null) {
                SelectedTargetFeatureId = null;
            }

            SyncAdditionalState(manager);
        }

        protected virtual void SaveAdditionalSessionState() {
        }

        protected virtual void LoadAdditionalSessionState() {
        }

        protected virtual void SyncAdditionalState(FeaturesManager manager) {
        }
    }
}
