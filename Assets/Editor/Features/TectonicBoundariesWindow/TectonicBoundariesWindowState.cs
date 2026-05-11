using System;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;

using UnityEditor;

using UnityEngine;
namespace Basanos.Editor.Features {
    /// <summary>
    ///     Centralized state container for TectonicBoundariesWindow.
    ///     Provides SessionState persistence for domain reload survival.
    /// </summary>
    [Serializable]
    public class TectonicBoundariesWindowState {
        private const string SESSION_KEY_PREFIX = "TectonicBoundariesWindow_";

        #region Edge Feature List State
        public string SelectedEdgeFeatureID;
        public Vector2 EdgeListScrollPos;
        public int EdgeListFilterType; // 0 = all, 1 = rift, 2 = subduction, 3 = transform
        #endregion

        #region Foldout States
        public bool EdgeFeatureListFoldout = true;
        public bool EdgeFeatureInspectorFoldout = true;
        #endregion

        #region SessionState Persistence
        public void SaveToSession() {
            SessionState.SetString(SESSION_KEY_PREFIX + "SelectedEdgeFeatureID", SelectedEdgeFeatureID ?? "");
            SessionState.SetFloat(SESSION_KEY_PREFIX + "EdgeListScrollX", EdgeListScrollPos.x);
            SessionState.SetFloat(SESSION_KEY_PREFIX + "EdgeListScrollY", EdgeListScrollPos.y);
            SessionState.SetInt(SESSION_KEY_PREFIX + "EdgeListFilterType", EdgeListFilterType);

            SessionState.SetBool(SESSION_KEY_PREFIX + "EdgeFeatureListFoldout", EdgeFeatureListFoldout);
            SessionState.SetBool(SESSION_KEY_PREFIX + "EdgeFeatureInspectorFoldout", EdgeFeatureInspectorFoldout);
        }

        public void LoadFromSession() {
            SelectedEdgeFeatureID = SessionState.GetString(SESSION_KEY_PREFIX + "SelectedEdgeFeatureID", "");
            if (string.IsNullOrEmpty(SelectedEdgeFeatureID)) SelectedEdgeFeatureID = null;

            EdgeListScrollPos = new Vector2(
                SessionState.GetFloat(SESSION_KEY_PREFIX + "EdgeListScrollX", 0),
                SessionState.GetFloat(SESSION_KEY_PREFIX + "EdgeListScrollY", 0)
            );
            EdgeListFilterType = SessionState.GetInt(SESSION_KEY_PREFIX + "EdgeListFilterType", 0);

            EdgeFeatureListFoldout = SessionState.GetBool(SESSION_KEY_PREFIX + "EdgeFeatureListFoldout", true);
            EdgeFeatureInspectorFoldout = SessionState.GetBool(SESSION_KEY_PREFIX + "EdgeFeatureInspectorFoldout", true);
        }

        public static TectonicBoundariesWindowState Load() {
            TectonicBoundariesWindowState state = new();
            state.LoadFromSession();
            return state;
        }

        public void Save() {
            SaveToSession();
        }

        public void SyncWithManager(FeaturesManager manager) {
            if (!string.IsNullOrEmpty(SelectedEdgeFeatureID)) {
                Feature feature = manager?.FindFeatureById(SelectedEdgeFeatureID);
                if (feature == null) {
                    SelectedEdgeFeatureID = null;
                }
            }
        }
        #endregion
    }
}
