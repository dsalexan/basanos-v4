using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;

using UnityEditor;

using UnityEngine;
namespace Basanos.Editor.Features {
    /// <summary>
    ///     Centralized state container for FeatureToolsWindow.
    ///     Provides SessionState persistence for domain reload survival.
    /// </summary>
    [Serializable]
    public class FeatureToolsWindowState {
        private const string SESSION_KEY_PREFIX = "FeatureToolsWindow_";

        // ── Static Singleton ──────────────────────────────────────────────────────
        private static FeatureToolsWindowState _instance;

        /// <summary>
        /// Shared singleton instance. Lazily initialized from SessionState.
        /// Resets to null on domain reload (Unity clears statics); OnEnable of
        /// either window will re-create and reload from SessionState.
        /// </summary>
        public static FeatureToolsWindowState Instance {
            get {
                if (_instance == null) {
                    _instance = new FeatureToolsWindowState();
                    _instance.LoadFromSession();
                }
                return _instance;
            }
        }

        /// <summary>
        /// Fired whenever the selection changes so any open window can repaint.
        /// Subscribe in OnEnable, unsubscribe in OnDisable.
        /// </summary>
        public static event System.Action OnSelectionChanged;

        /// <summary>Fires OnSelectionChanged. Call this after any selection mutation.</summary>
        public static void NotifySelectionChanged() => OnSelectionChanged?.Invoke();

        #region Timeline State
        public double TimelineValue;
        #endregion

        #region Feature List State
        public FeatureType FilterType = FeatureType.Craton;
        #endregion

        #region Planet Data State
        public PlanetMeshSettings.FeatureMeshMode TargetMeshMode = PlanetMeshSettings.FeatureMeshMode.Cells;
        #endregion

        #region Stats Cache
        public FeatureStatsCache StatsCache = new();
        #endregion

        #region UI State
        /// <summary>Scroll position for the Feature Tools (hierarchy) window.</summary>
        public Vector2 HierarchyScrollPosition;

        /// <summary>Scroll position for the Feature Inspector window.</summary>
        public Vector2 InspectorScrollPosition;

        public Dictionary<string, bool> FoldoutStates = new();

        // Driver tab selection
        public int DriverTypeTab;
        #endregion

        #region Selection State
        /// <summary>ID of the primary selected feature (last added to multi-selection).</summary>
        public string SelectedFeatureId;

        /// <summary>All selected feature IDs for multi-select. Primary is last item.</summary>
        public List<string> SelectedFeatureIds = new();

        /// <summary>
        /// Anchor for shift-click range selection. Set on plain click or Ctrl-click.
        /// Never changed by shift-click. Reset to null on ClearSelection.
        /// </summary>
        public string SelectionAnchorFeatureId;
        #endregion

        #region Multi-Selection Helpers
        /// <summary>Returns true if any features are selected.</summary>
        public bool HasSelection => SelectedFeatureIds != null && SelectedFeatureIds.Count > 0;

        /// <summary>Returns true if exactly one feature is selected.</summary>
        public bool IsSingleSelection => SelectedFeatureIds?.Count == 1;

        /// <summary>Returns true if two or more features are selected.</summary>
        public bool IsMultiSelection => SelectedFeatureIds?.Count > 1;

        /// <summary>
        ///     Sets the selection to exactly one feature. Updates both SelectedFeatureId
        ///     and SelectedFeatureIds to maintain consistency.
        /// </summary>
        public void SetSingleSelection(string featureId) {
            SelectedFeatureIds ??= new List<string>();
            SelectedFeatureIds.Clear();
            if (featureId != null) SelectedFeatureIds.Add(featureId);
            SelectedFeatureId = featureId;
            SelectionAnchorFeatureId = featureId;
            NotifySelectionChanged();
        }

        /// <summary>
        ///     Toggles a feature in/out of the multi-selection set.
        ///     If adding, the feature becomes the new primary.
        /// </summary>
        public void ToggleSelection(string featureId) {
            SelectedFeatureIds ??= new List<string>();
            if (SelectedFeatureIds.Contains(featureId)) {
                SelectedFeatureIds.Remove(featureId);
                SelectedFeatureId = SelectedFeatureIds.Count > 0
                    ? SelectedFeatureIds[^1]
                    : null;
            } else {
                SelectedFeatureIds.Add(featureId);
                SelectedFeatureId = featureId;
                SelectionAnchorFeatureId = featureId;
            }
        }

        /// <summary>
        ///     Clears all selections.
        /// </summary>
        public void ClearSelection() {
            SelectedFeatureIds ??= new List<string>();
            SelectedFeatureIds.Clear();
            SelectedFeatureId = null;
            SelectionAnchorFeatureId = null;
            NotifySelectionChanged();
        }

        /// <summary>
        ///     Returns true if a feature ID is currently in the selection set.
        /// </summary>
        public bool IsSelected(string featureId) {
            return SelectedFeatureIds != null && SelectedFeatureIds.Contains(featureId);
        }
        #endregion

        #region Editing Mode State
        public EditingMode CurrentEditingMode = EditingMode.Idle;
        public EditingContext EditingContext = new();
        #endregion

        #region Geometry Feature State
        public float GrowthRandomness;
        public int BoundaryRadius = 1;
        public int SelectionRadius = 1;
        public bool ApplyChangesAutomatically;
        public float SeedSubductionCoverage = 0.425f;
        public int SeedSubductionProvinceCount = 3;
        public float SeedSubductionMarginKm = 0f;
        #endregion

        #region Polyline Editor State
        public bool IsEditingPolyline;
        public string EditingPolylineFeatureID;
        public PolylineLockMode PolylineLockMode = PolylineLockMode.None;
        public string SelectedAnchorPointFeatureID;
        public int SelectedAnchorPointIndex = -1;
        #endregion

        #region SessionState Persistence
        public void SaveToSession() {
            SessionState.SetFloat(SESSION_KEY_PREFIX + "HScrollX", HierarchyScrollPosition.x);
            SessionState.SetFloat(SESSION_KEY_PREFIX + "HScrollY", HierarchyScrollPosition.y);
            SessionState.SetFloat(SESSION_KEY_PREFIX + "IScrollX", InspectorScrollPosition.x);
            SessionState.SetFloat(SESSION_KEY_PREFIX + "IScrollY", InspectorScrollPosition.y);

            // SessionState.SetString(SESSION_KEY_PREFIX + "DriverTypeTab", DriverTypeTab);
            SessionState.SetString(SESSION_KEY_PREFIX + "SelectedFeatureId", SelectedFeatureId ?? "");
            SessionState.SetString(SESSION_KEY_PREFIX + "SelectionAnchorId", SelectionAnchorFeatureId ?? "");
            string selectedIdsJson = SelectedFeatureIds != null
                ? JsonUtility.ToJson(new SerializableStringList { Items = SelectedFeatureIds })
                : "";
            SessionState.SetString(SESSION_KEY_PREFIX + "SelectedFeatureIds", selectedIdsJson);
            SessionState.SetFloat(SESSION_KEY_PREFIX + "TimelineValue", (float)TimelineValue);
            SessionState.SetInt(SESSION_KEY_PREFIX + "EditingMode", (int)CurrentEditingMode);

            // Geometry state
            SessionState.SetFloat(SESSION_KEY_PREFIX + "GrowthRandomness", GrowthRandomness);
            SessionState.SetInt(SESSION_KEY_PREFIX + "BoundaryRadius", BoundaryRadius);
            SessionState.SetInt(SESSION_KEY_PREFIX + "SelectionRadius", SelectionRadius);
            SessionState.SetBool(SESSION_KEY_PREFIX + "ApplyChangesAutomatically", ApplyChangesAutomatically);
            SessionState.SetFloat(SESSION_KEY_PREFIX + "SeedSubductionCoverage", SeedSubductionCoverage);
            SessionState.SetInt(SESSION_KEY_PREFIX + "SeedSubductionProvinceCount", SeedSubductionProvinceCount);
            SessionState.SetFloat(SESSION_KEY_PREFIX + "SeedSubductionMarginKm", SeedSubductionMarginKm);

            // Feature list state
            SessionState.SetInt(SESSION_KEY_PREFIX + "FilterType", (int)FilterType);

            // Polyline
            SessionState.SetBool(SESSION_KEY_PREFIX + "IsEditingPolyline", IsEditingPolyline);
            SessionState.SetString(SESSION_KEY_PREFIX + "EditingPolylineFeatureID", EditingPolylineFeatureID ?? "");
            SessionState.SetInt(SESSION_KEY_PREFIX + "PolylineLockMode", (int)PolylineLockMode);
            SessionState.SetString(SESSION_KEY_PREFIX + "SelectedAnchorPointFeatureID", SelectedAnchorPointFeatureID ?? "");
            SessionState.SetInt(SESSION_KEY_PREFIX + "SelectedAnchorPointIndex", SelectedAnchorPointIndex);

            // Planet data state
            SessionState.SetInt(SESSION_KEY_PREFIX + "TargetMeshMode", (int)TargetMeshMode);

            // Serialize foldout states
            string foldoutJson = JsonUtility.ToJson(new SerializableFoldouts(FoldoutStates));
            SessionState.SetString(SESSION_KEY_PREFIX + "Foldouts", foldoutJson);

            // Save editing context
            EditingContext.SaveToSession(SESSION_KEY_PREFIX);
        }

        public void LoadFromSession() {
            HierarchyScrollPosition = new Vector2(
                SessionState.GetFloat(SESSION_KEY_PREFIX + "HScrollX", 0),
                SessionState.GetFloat(SESSION_KEY_PREFIX + "HScrollY", 0)
            );
            InspectorScrollPosition = new Vector2(
                SessionState.GetFloat(SESSION_KEY_PREFIX + "IScrollX", 0),
                SessionState.GetFloat(SESSION_KEY_PREFIX + "IScrollY", 0)
            );
            DriverTypeTab = SessionState.GetInt(SESSION_KEY_PREFIX + "DriverTypeTab", 0);
            SelectedFeatureId = SessionState.GetString(SESSION_KEY_PREFIX + "SelectedFeatureId", "");
            if (string.IsNullOrEmpty(SelectedFeatureId)) SelectedFeatureId = null;

            SelectionAnchorFeatureId = SessionState.GetString(SESSION_KEY_PREFIX + "SelectionAnchorId", "");
            if (string.IsNullOrEmpty(SelectionAnchorFeatureId)) SelectionAnchorFeatureId = null;

            string selectedIdsJson = SessionState.GetString(SESSION_KEY_PREFIX + "SelectedFeatureIds", "");
            if (!string.IsNullOrEmpty(selectedIdsJson)) {
                try {
                    SerializableStringList list = JsonUtility.FromJson<SerializableStringList>(selectedIdsJson);
                    SelectedFeatureIds = list?.Items ?? new List<string>();
                } catch { SelectedFeatureIds = new List<string>(); }
            } else {
                SelectedFeatureIds = new List<string>();
            }

            // Sync SelectedFeatureId from list
            SelectedFeatureId = SelectedFeatureIds.Count > 0 ? SelectedFeatureIds[^1] : null;

            TimelineValue = SessionState.GetFloat(SESSION_KEY_PREFIX + "TimelineValue", 0);
            CurrentEditingMode = (EditingMode)SessionState.GetInt(SESSION_KEY_PREFIX + "EditingMode", 0);

            // Geometry state
            GrowthRandomness = SessionState.GetFloat(SESSION_KEY_PREFIX + "GrowthRandomness", 0);
            BoundaryRadius = SessionState.GetInt(SESSION_KEY_PREFIX + "BoundaryRadius", 1);
            SelectionRadius = SessionState.GetInt(SESSION_KEY_PREFIX + "SelectionRadius", 1);
            ApplyChangesAutomatically = SessionState.GetBool(SESSION_KEY_PREFIX + "ApplyChangesAutomatically", false);
            SeedSubductionCoverage = SessionState.GetFloat(SESSION_KEY_PREFIX + "SeedSubductionCoverage", 0.425f);
            SeedSubductionProvinceCount = SessionState.GetInt(SESSION_KEY_PREFIX + "SeedSubductionProvinceCount", 3);
            SeedSubductionMarginKm = SessionState.GetFloat(SESSION_KEY_PREFIX + "SeedSubductionMarginKm", 0f);

            // Feature list state
            FilterType = (FeatureType)SessionState.GetInt(SESSION_KEY_PREFIX + "FilterType", (int)FeatureType.Craton);

            // Polyline
            IsEditingPolyline = SessionState.GetBool(SESSION_KEY_PREFIX + "IsEditingPolyline", false);
            EditingPolylineFeatureID = SessionState.GetString(SESSION_KEY_PREFIX + "EditingPolylineFeatureID", "");
            if (string.IsNullOrEmpty(EditingPolylineFeatureID)) EditingPolylineFeatureID = null;
            PolylineLockMode = (PolylineLockMode)SessionState.GetInt(SESSION_KEY_PREFIX + "PolylineLockMode", 0);
            SelectedAnchorPointFeatureID = SessionState.GetString(SESSION_KEY_PREFIX + "SelectedAnchorPointFeatureID", "");
            if (string.IsNullOrEmpty(SelectedAnchorPointFeatureID)) SelectedAnchorPointFeatureID = null;
            SelectedAnchorPointIndex = SessionState.GetInt(SESSION_KEY_PREFIX + "SelectedAnchorPointIndex", -1);

            // Planet data state
            TargetMeshMode = (PlanetMeshSettings.FeatureMeshMode)SessionState.GetInt(SESSION_KEY_PREFIX + "TargetMeshMode",
                (int)PlanetMeshSettings.FeatureMeshMode.Cells);

            // Deserialize foldout states
            string foldoutJson = SessionState.GetString(SESSION_KEY_PREFIX + "Foldouts", "{}");
            try {
                SerializableFoldouts foldouts = JsonUtility.FromJson<SerializableFoldouts>(foldoutJson);
                FoldoutStates = foldouts?.ToDictionary() ?? new Dictionary<string, bool>();
            } catch {
                FoldoutStates = new Dictionary<string, bool>();
            }

            // Load editing context
            EditingContext.LoadFromSession(SESSION_KEY_PREFIX);
        }

        public void SyncWithManager(FeaturesManager manager) {
            // Validate selected feature still exists
            if (!string.IsNullOrEmpty(SelectedFeatureId)) {
                Feature feature = manager?.FindFeatureById(SelectedFeatureId);
                if (feature == null) {
                    SelectedFeatureId = null;
                    CurrentEditingMode = EditingMode.Idle;
                }
            }

            // Prune SelectedFeatureIds: remove any IDs that no longer exist in FeaturesManager
            if (SelectedFeatureIds != null) {
                SelectedFeatureIds.RemoveAll(id =>
                    string.IsNullOrEmpty(id) ||
                    manager?.FindFeatureById(id) == null);

                // Re-sync primary
                SelectedFeatureId = SelectedFeatureIds.Count > 0 ? SelectedFeatureIds[^1] : null;
            }

            if (!string.IsNullOrEmpty(SelectionAnchorFeatureId) &&
                manager?.FindFeatureById(SelectionAnchorFeatureId) == null) {
                SelectionAnchorFeatureId = null;
            }

            // Validate editing context
            if (CurrentEditingMode != EditingMode.Idle) {
                if (!EditingContext.IsValid(manager)) {
                    CurrentEditingMode = EditingMode.Idle;
                    EditingContext.Clear();
                }
            }

            if (IsEditingPolyline && !string.IsNullOrEmpty(EditingPolylineFeatureID)) {
                if (manager?.FindFeatureById(EditingPolylineFeatureID) == null) {
                    IsEditingPolyline = false;
                    EditingPolylineFeatureID = null;
                }
            }

            if (!string.IsNullOrEmpty(SelectedAnchorPointFeatureID)) {
                Feature anchorPointFeature = manager?.FindFeatureById(SelectedAnchorPointFeatureID);
                int anchorPointCount = anchorPointFeature?.EdgeData?.GetPolylinePoints().Count ?? 0;
                if (anchorPointFeature == null ||
                    !anchorPointFeature.IsEdgeFeature ||
                    SelectedAnchorPointIndex < 0 ||
                    SelectedAnchorPointIndex >= anchorPointCount) {
                    ClearSelectedAnchorPoint();
                }
            }
        }

        public void SetSelectedAnchorPoint(string featureId, int pointIndex) {
            SelectedAnchorPointFeatureID = featureId;
            SelectedAnchorPointIndex = pointIndex;
        }

        public void ClearSelectedAnchorPoint() {
            SelectedAnchorPointFeatureID = null;
            SelectedAnchorPointIndex = -1;
        }
        #endregion

        #region Foldout Helpers
        public bool GetFoldout(string key, bool defaultValue = false) {
            return FoldoutStates.TryGetValue(key, out bool value) ? value : defaultValue;
        }

        public void SetFoldout(string key, bool value) {
            FoldoutStates[key] = value;
        }
        #endregion
    }

    #region Editing Mode Enums and Classes
    public enum EditingMode {
        Idle,
        SelectingCaptureSource,
        SelectingOverridingPlate,
        SinglePointCapture,
        ContinuousPointCapture,
        LegacyTrenchCapture
    }

    [Serializable]
    public class EditingContext {
        public enum PointSettingOperation { None, Set, InsertBefore, InsertAfter, Append }
        public string TargetFeatureId;
        public string SourceFeatureId;
        public string CaptureParentFeatureId;
        public int SelectedPointIndex = -1;
        public List<Double3> CapturedPoints = new();
        public int CaptureStartIndex;

        // Point setting operation state
        public PointSettingOperation PendingOperation;
        public int SettingPointIndex = -1;

        public bool IsValid(FeaturesManager manager) {
            if (string.IsNullOrEmpty(TargetFeatureId)) return false;
            return manager?.FindFeatureById(TargetFeatureId) != null;
        }

        public void Clear() {
            TargetFeatureId = null;
            SourceFeatureId = null;
            CaptureParentFeatureId = null;
            SelectedPointIndex = -1;
            CapturedPoints.Clear();
            CaptureStartIndex = 0;
            PendingOperation = PointSettingOperation.None;
            SettingPointIndex = -1;
        }

        public void SaveToSession(string prefix) {
            SessionState.SetString(prefix + "Context_TargetId", TargetFeatureId ?? "");
            SessionState.SetString(prefix + "Context_SourceId", SourceFeatureId ?? "");
            SessionState.SetString(prefix + "Context_CaptureParentId", CaptureParentFeatureId ?? "");
            SessionState.SetInt(prefix + "Context_PointIndex", SelectedPointIndex);
            SessionState.SetInt(prefix + "Context_PendingOp", (int)PendingOperation);
            SessionState.SetInt(prefix + "Context_SettingPointIndex", SettingPointIndex);

            // Don't persist captured points - they're transient
        }

        public void LoadFromSession(string prefix) {
            TargetFeatureId = SessionState.GetString(prefix + "Context_TargetId", "");
            if (string.IsNullOrEmpty(TargetFeatureId)) TargetFeatureId = null;

            SourceFeatureId = SessionState.GetString(prefix + "Context_SourceId", "");
            if (string.IsNullOrEmpty(SourceFeatureId)) SourceFeatureId = null;

            CaptureParentFeatureId = SessionState.GetString(prefix + "Context_CaptureParentId", "");
            if (string.IsNullOrEmpty(CaptureParentFeatureId)) CaptureParentFeatureId = null;

            SelectedPointIndex = SessionState.GetInt(prefix + "Context_PointIndex", -1);
            PendingOperation = (PointSettingOperation)SessionState.GetInt(prefix + "Context_PendingOp", 0);
            SettingPointIndex = SessionState.GetInt(prefix + "Context_SettingPointIndex", -1);
            CapturedPoints.Clear();
            CaptureStartIndex = 0;
        }
    }
    #endregion

    #region Stats Cache
    [Serializable]
    public class FeatureStatsCache {
        public string CachedFeatureId;
        public int CellCount;
        public double AreaKm2;
        public int PolygonCount;
        public bool IsDirty;

        public void MarkDirty() {
            IsDirty = true;
        }

        public void Clear() {
            CachedFeatureId = null;
            CellCount = 0;
            AreaKm2 = 0;
            PolygonCount = 0;
            IsDirty = false;
        }

        public void Update(Feature feature, int resolution) {
            CachedFeatureId = feature.ID;
            CellCount = FeatureDataCache.GetCellCount(feature, resolution);
            AreaKm2 = FeatureDataCache.GetAreaKm2(feature, resolution);
            PolygonCount = feature.SphericalPolygons.Count;
            IsDirty = false;
        }
    }
    #endregion

    #region Serialization Helpers
    [Serializable]
    internal class SerializableFoldouts {
        public List<string> Keys = new();
        public List<bool> Values = new();

        public SerializableFoldouts() { }

        public SerializableFoldouts(Dictionary<string, bool> dict) {
            foreach (KeyValuePair<string, bool> kvp in dict) {
                Keys.Add(kvp.Key);
                Values.Add(kvp.Value);
            }
        }

        public Dictionary<string, bool> ToDictionary() {
            Dictionary<string, bool> dict = new();
            for (int i = 0; i < Keys.Count && i < Values.Count; i++)
                dict[Keys[i]] = Values[i];
            return dict;
        }
    }

    [Serializable]
    internal class SerializableStringList {
        public List<string> Items = new();
    }
    #endregion

    public enum PolylineLockMode {
        None, // context-sensitive auto-detect
        Add, // always append to end
        Drag, // always drag nearest point
        Insert, // always insert on segment
        Delete // always delete hovered point
    }
}
