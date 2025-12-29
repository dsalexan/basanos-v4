using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Timeline;
using Basanos.Utilities.Mathematics;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Runtime.Planet {
    #region Editor Reload Handler
#if UNITY_EDITOR
    /// <summary>
    /// Handles domain reload in the editor to ensure features are recreated after code changes.
    /// </summary>
    [InitializeOnLoad]
    static class FeaturesManagerEditorReloadHandler {
        static FeaturesManagerEditorReloadHandler() {
            EditorApplication.delayCall += OnDomainReloadComplete;
        }

        static void OnDomainReloadComplete() {
            if (Application.isPlaying) return;
            
            var managers = UnityEngine.Object.FindObjectsByType<FeaturesManager>(FindObjectsSortMode.None);
            foreach (var manager in managers) {
                manager.EditorRebuildFeatures();
            }
        }
    }
#endif
    #endregion
    
    /// <summary>
    /// Manages all geological features and their GameObjects.
    /// Supports hierarchical features with parent-child relationships.
    /// </summary>
    public class FeaturesManager : MonoBehaviour {
        #region Constants
        private const string RUNTIME_SAVE_FILENAME = "features.json";
        #endregion

        #region Fields
        private static FeaturesManager _instance;
        
        [SerializeField]
        [Tooltip("Reference to the FeaturesData ScriptableObject asset")]
        private FeaturesData _featuresData;

        /// <summary>
        /// Runtime list of root features (features with no parent).
        /// Child features are stored within their parent's Children list.
        /// </summary>
        private List<Feature> _runtimeFeatures = new();

        private Dictionary<string, GameObject> _activeFeatureObjects = new();
        private bool _isInitialized;
        #endregion

        #region Properties
        public static FeaturesManager Instance {
            get {
                if (_instance == null) {
                    _instance = FindObjectOfType<FeaturesManager>();
                    if (_instance == null) {
                        var go = new GameObject("FeaturesManager");
                        _instance = go.AddComponent<FeaturesManager>();
                    }
                }
                return _instance;
            }
        }

        /// <summary>
        /// Gets all root features (features without parents).
        /// </summary>
        public IReadOnlyList<Feature> Features => _runtimeFeatures;
        
        /// <summary>
        /// Event fired when a feature is removed.
        /// </summary>
        public event Action<string> OnFeatureRemoved;

        private string RuntimeSavePath => Path.Combine(Application.persistentDataPath, RUNTIME_SAVE_FILENAME);
        #endregion

        #region Unity Lifecycle
        void Awake() {
            if (_instance != null && _instance != this) {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            LoadFeatures();
            DestroyAllFeatureObjects();
            _isInitialized = true;
            
            UpdateActiveFeatures();
            if (Timeline.Instance != null) {
                UpdateAllKinematics(Timeline.Instance.CurrentTime);
            }
        }

        void DestroyAllFeatureObjects() {
            _activeFeatureObjects.Clear();
            
            var featureObjects = GetComponentsInChildren<FeatureObject>();
            foreach (var featureObject in featureObjects) {
                if (featureObject != null && featureObject.gameObject != null) {
                    if (featureObject.GetComponent<KinematicsVisualization>() != null) continue;
                    DestroyImmediate(featureObject.gameObject);
                }
            }
        }

        void OnEnable() {
            if (Timeline.Instance != null) Timeline.Instance.OnTimeChanged += HandleTimeChanged;
        }

        void OnDisable() {
            if (Timeline.Instance != null) Timeline.Instance.OnTimeChanged -= HandleTimeChanged;
        }

        void Start() {
            UpdateActiveFeatures();
        }

        void OnApplicationQuit() {
            SaveFeatures();
        }

        void OnApplicationPause(bool pauseStatus) {
            if (pauseStatus) SaveFeatures();
        }
        #endregion

        #region Persistence
        void LoadFeatures() {
            _runtimeFeatures.Clear();

#if UNITY_EDITOR
            if (_featuresData != null) {
                if (Application.isPlaying) {
                    _runtimeFeatures = DeepCopyFeatures(_featuresData.Features);
                } else {
                    _runtimeFeatures = _featuresData.Features;
                }
            }
#else
            if (File.Exists(RuntimeSavePath)) {
                LoadFromJson();
            } else if (_featuresData != null) {
                _runtimeFeatures = DeepCopyFeatures(_featuresData.Features);
            }
#endif
        }

        public void SaveFeatures() {
            if (!_isInitialized) return;

#if UNITY_EDITOR
            if (Application.isPlaying) {
                SaveToJson();
            } else {
                SaveToScriptableObject();
            }
#else
            SaveToJson();
#endif
        }

        void SaveToScriptableObject() {
#if UNITY_EDITOR
            if (_featuresData == null) {
                Debug.LogWarning("FeaturesManager: No FeaturesData asset assigned. Cannot save features.");
                return;
            }

            var featuresToSave = new List<Feature>(_runtimeFeatures);
            
            _featuresData.ClearFeatures();
            foreach (var feature in featuresToSave) {
                _featuresData.AddFeature(feature);
            }
            
            _runtimeFeatures = _featuresData.Features;
            
            EditorUtility.SetDirty(_featuresData);
#endif
        }

        void SaveToJson() {
            try {
                var wrapper = new FeaturesWrapper { Features = _runtimeFeatures };
                var json = JsonUtility.ToJson(wrapper, prettyPrint: true);
                File.WriteAllText(RuntimeSavePath, json);
            } catch (Exception e) {
                Debug.LogError($"FeaturesManager: Failed to save features to JSON: {e.Message}");
            }
        }

        void LoadFromJson() {
            try {
                var json = File.ReadAllText(RuntimeSavePath);
                var wrapper = JsonUtility.FromJson<FeaturesWrapper>(json);
                if (wrapper?.Features != null) {
                    _runtimeFeatures = wrapper.Features;
                }
            } catch (Exception e) {
                Debug.LogError($"FeaturesManager: Failed to load features from JSON: {e.Message}");
            }
        }

        /// <summary>
        /// Creates a deep copy of the features list, including all children recursively.
        /// </summary>
        List<Feature> DeepCopyFeatures(List<Feature> source) {
            if (source == null) return new List<Feature>();

            var copy = new List<Feature>(source.Count);
            foreach (var feature in source) {
                copy.Add(DeepCopyFeature(feature));
            }
            return copy;
        }
        
        /// <summary>
        /// Creates a deep copy of a single feature, including its children and driver data.
        /// </summary>
        Feature DeepCopyFeature(Feature source) {
            if (source == null) return null;
            
            var temporalRangeCopy = new TemporalRange(source.TemporalRange.StartTimestamp, source.TemporalRange.EndTimestamp);
            
            Feature copy;
            
            if (source.IsDriver && source.DriverData != null) {
                // Deep copy driver data
                DriverData driverDataCopy = source.DriverData switch {
                    RotationalAxisDriverData rot => new RotationalAxisDriverData(
                        rot.Axis, rot.Velocity, rot.Color, rot.IsPreviewVisible, rot.PropagationDirection),
                    PointDriverData point => new PointDriverData(
                        point.AnchorPoint, point.Velocity, point.Color, point.IsPreviewVisible, point.PropagationDirection),
                    TrenchDriverData trench => new TrenchDriverData(
                        new List<Double3>(trench.Points), trench.Velocity, trench.Color, trench.IsPreviewVisible, trench.PropagationDirection),
                    _ => null
                };
                
                copy = new Feature(source.ID, source.Type, driverDataCopy, temporalRangeCopy);
            } else {
                // Geometry or container feature
                var polygonCopy = source.SphericalPolygons.Count > 0 
                    ? new List<Double3>(source.SphericalPolygons[0]) 
                    : new List<Double3>();
                
                copy = new Feature(source.ID, source.Type, polygonCopy, temporalRangeCopy, source.VisualColor);
                
                // Copy additional polygons
                for (int i = 1; i < source.SphericalPolygons.Count; i++) {
                    copy.SphericalPolygons.Add(new List<Double3>(source.SphericalPolygons[i]));
                }
            }
            
            copy.ParentID = source.ParentID;
            
            // Recursively copy children
            if (source.Children != null) {
                foreach (var child in source.Children) {
                    var childCopy = DeepCopyFeature(child);
                    copy.AddChild(childCopy);
                }
            }
            
            return copy;
        }

        void MarkDirty() {
#if UNITY_EDITOR
            if (!Application.isPlaying && _featuresData != null) {
                SaveToScriptableObject();
            }
#endif
        }

        public void ClearRuntimeSave() {
            if (File.Exists(RuntimeSavePath)) {
                File.Delete(RuntimeSavePath);
            }
        }

        [Serializable]
        private class FeaturesWrapper {
            public List<Feature> Features = new();
        }
        #endregion

        #region Hierarchy Helpers
        
        /// <summary>
        /// Finds a feature by ID anywhere in the hierarchy.
        /// </summary>
        public Feature FindFeatureById(string id) {
            foreach (var root in _runtimeFeatures) {
                var found = FindFeatureByIdRecursive(root, id);
                if (found != null) return found;
            }
            return null;
        }
        
        private Feature FindFeatureByIdRecursive(Feature current, string id) {
            if (current.ID == id) return current;
            if (current.Children == null) return null;
            
            foreach (var child in current.Children) {
                var found = FindFeatureByIdRecursive(child, id);
                if (found != null) return found;
            }
            return null;
        }
        
        /// <summary>
        /// Gets the parent feature of a given feature.
        /// </summary>
        public Feature GetParent(Feature feature) {
            if (feature == null || string.IsNullOrEmpty(feature.ParentID)) return null;
            return FindFeatureById(feature.ParentID);
        }
        
        /// <summary>
        /// Sets the parent of a feature. Pass null to make it a root feature.
        /// Handles removing from old parent/root and adding to new parent/root.
        /// </summary>
        public void SetParent(Feature child, Feature newParent) {
            if (child == null) return;
            if (newParent != null && child.ID == newParent.ID) return; // Can't parent to self
            
            // Remove from current parent or root list
            var currentParent = GetParent(child);
            if (currentParent != null) {
                currentParent.RemoveChild(child.ID);
            } else {
                _runtimeFeatures.Remove(child);
            }
            
            // Add to new parent or root list
            if (newParent != null) {
                newParent.AddChild(child);
            } else {
                child.ParentID = null;
                if (!_runtimeFeatures.Contains(child)) {
                    _runtimeFeatures.Add(child);
                }
            }
            
            MarkDirty();
            UpdateActiveFeatures();
        }
        
        /// <summary>
        /// Moves a root-level feature to a specific position in the Features list.
        /// </summary>
        public void MoveFeatureInOrder(Feature feature, int newPosition) {
            if (feature == null) return;
            
            int currentIndex = _runtimeFeatures.IndexOf(feature);
            if (currentIndex < 0) return; // Not a root feature
            if (currentIndex == newPosition) return; // Already at position
            
            newPosition = Mathf.Clamp(newPosition, 0, _runtimeFeatures.Count - 1);
            
            _runtimeFeatures.Remove(feature);
            _runtimeFeatures.Insert(newPosition, feature);
            
            MarkDirty();
        }
        
        /// <summary>
        /// Gets all geometry features in the entire hierarchy.
        /// </summary>
        public List<Feature> GetAllGeometryFeatures() {
            var result = new List<Feature>();
            foreach (var root in _runtimeFeatures) {
                CollectGeometryFeatures(root, result);
            }
            return result;
        }
        
        private void CollectGeometryFeatures(Feature feature, List<Feature> result) {
            if (feature.HasGeometry) result.Add(feature);
            if (feature.Children == null) return;
            foreach (var child in feature.Children) {
                CollectGeometryFeatures(child, result);
            }
        }
        
        /// <summary>
        /// Gets all driver features in the entire hierarchy.
        /// </summary>
        public List<Feature> GetAllDriverFeatures() {
            var result = new List<Feature>();
            foreach (var root in _runtimeFeatures) {
                CollectDriverFeatures(root, result);
            }
            return result;
        }
        
        private void CollectDriverFeatures(Feature feature, List<Feature> result) {
            if (feature.IsDriver) result.Add(feature);
            if (feature.Children == null) return;
            foreach (var child in feature.Children) {
                CollectDriverFeatures(child, result);
            }
        }
        
        #endregion

        #region Event Handlers
        void HandleTimeChanged(double newTime) {
            UpdateActiveFeatures();
            UpdateAllKinematics(newTime);
        }
        #endregion

        #region Feature Updates
        void UpdateActiveFeatures() {
            var timeline = Timeline.Instance;
            if (timeline == null) return;

            var activeFeatureIDs = new HashSet<string>();

            // Process all features recursively
            foreach (var feature in _runtimeFeatures) {
                UpdateActiveFeaturesRecursive(feature, timeline, activeFeatureIDs);
            }

            var inactiveIDs = _activeFeatureObjects.Keys.Where(id => !activeFeatureIDs.Contains(id)).ToList();
            foreach (var id in inactiveIDs) DestroyFeatureObject(id);
        }
        
        void UpdateActiveFeaturesRecursive(Feature feature, Timeline timeline, HashSet<string> activeFeatureIDs) {
            if (timeline.IsFeatureActive(feature)) {
                // Only create GameObjects for geometry features
                if (feature.HasGeometry) {
                    activeFeatureIDs.Add(feature.ID);
                    if (!_activeFeatureObjects.ContainsKey(feature.ID)) CreateFeatureObject(feature);
                }
                
                // Process children
                if (feature.Children != null) {
                    foreach (var child in feature.Children) {
                        UpdateActiveFeaturesRecursive(child, timeline, activeFeatureIDs);
                    }
                }
            }
        }

        void CreateFeatureObject(Feature feature) {
            if (!feature.HasGeometry) return; // Only geometry features get GameObjects
            
            var go = new GameObject();
            go.transform.SetParent(transform, worldPositionStays: false);
            go.transform.localScale = Vector3.one;

            var planetSettings = PlanetSettings.GetInstance();
            
            var featureObject = go.AddComponent<FeatureObject>();
            featureObject.Initialize(feature, planetSettings.GetResolution(), planetSettings.GetRadius());
            
            _activeFeatureObjects[feature.ID] = go;
        }

        void DestroyFeatureObject(string featureID) {
            GameObject go = null;
            
            if (_activeFeatureObjects.TryGetValue(featureID, out go)) {
                _activeFeatureObjects.Remove(featureID);
                if (go != null) DestroyImmediate(go);
            } else {
                var featureObjects = GetComponentsInChildren<FeatureObject>();
                foreach (var featureObject in featureObjects) {
                    if (featureObject.FeatureID == featureID) {
                        DestroyImmediate(featureObject.gameObject);
                        break;
                    }
                }
            }
        }

        void UpdateAllKinematics(double currentTime) {
            foreach (var kvp in _activeFeatureObjects) {
                var featureObject = kvp.Value?.GetComponent<FeatureObject>();
                if (featureObject != null) {
                    featureObject.UpdateKinematics(currentTime);
                }
            }
        }

        /// <summary>
        /// Adds a root feature.
        /// </summary>
        public void AddFeature(Feature feature) {
            if (feature == null) return;
            if (FindFeatureById(feature.ID) != null) {
                Debug.LogWarning($"Feature with ID {feature.ID} already exists.");
                return;
            }

            _runtimeFeatures.Add(feature);
            MarkDirty();
            UpdateActiveFeatures();
        }
        
        /// <summary>
        /// Adds a child feature to a parent.
        /// </summary>
        public void AddChildFeature(Feature parent, Feature child) {
            if (parent == null || child == null) return;
            parent.AddChild(child);
            MarkDirty();
            UpdateActiveFeatures();
        }

        public void RemoveFeature(string featureID) {
            // Try root features first
            var feature = _runtimeFeatures.FirstOrDefault(f => f.ID == featureID);
            if (feature != null) {
                _runtimeFeatures.Remove(feature);
            } else {
                // Search in hierarchy and remove from parent
                var found = FindFeatureById(featureID);
                if (found != null) {
                    var parent = GetParent(found);
                    parent?.RemoveChild(featureID);
                }
            }
            
            DestroyFeatureObject(featureID);
            MarkDirty();
            
            var kinematicsManager = KinematicsVisualization.Instance;
            if (kinematicsManager != null && kinematicsManager.CurrentPreviewFeature?.ID == featureID) {
                kinematicsManager.HidePreview();
            }
            
            OnFeatureRemoved?.Invoke(featureID);
        }

        public void RemoveFeature(Feature feature) {
            if (feature != null) RemoveFeature(feature.ID);
        }

        public List<Feature> GetFeaturesByType(FeatureType type) {
            var result = new List<Feature>();
            foreach (var root in _runtimeFeatures) {
                CollectFeaturesByType(root, type, result);
            }
            return result;
        }
        
        private void CollectFeaturesByType(Feature feature, FeatureType type, List<Feature> result) {
            if (feature.Type == type) result.Add(feature);
            if (feature.Children == null) return;
            foreach (var child in feature.Children) {
                CollectFeaturesByType(child, type, result);
            }
        }

        public Feature GetFeature(string featureID) {
            return FindFeatureById(featureID);
        }

        public void ClearFeatures() {
            foreach (var id in _activeFeatureObjects.Keys.ToList()) DestroyFeatureObject(id);
            _runtimeFeatures.Clear();
            MarkDirty();
            
            var kinematicsManager = KinematicsVisualization.Instance;
            if (kinematicsManager != null) {
                kinematicsManager.HidePreview();
            }
            
            OnFeatureRemoved?.Invoke(null);
        }

        void RefreshAllFeatures() {
            var planetSettings = PlanetSettings.GetInstance();
            
            foreach (var kvp in _activeFeatureObjects) {
                var featureObject = kvp.Value.GetComponent<FeatureObject>();
                if (featureObject != null) {
                    var feature = FindFeatureById(kvp.Key);
                    if (feature != null) featureObject.Initialize(feature, planetSettings.GetResolution(), planetSettings.GetRadius());
                }
            }
        }

        public void UpdateFeatureVisualization(string featureID) {
            var feature = FindFeatureById(featureID);
            if (feature == null || !feature.HasGeometry) return;

            if (_activeFeatureObjects.TryGetValue(featureID, out var go)) {
                var planetSettings = PlanetSettings.GetInstance();
                var featureObject = go.GetComponent<FeatureObject>();
                if (featureObject != null) featureObject.UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
            } else {
                CreateFeatureObject(feature);
            }
        }

        public void NotifyFeatureModified(string featureID) {
            MarkDirty();
            UpdateFeatureVisualization(featureID);
        }
        #endregion

        #region Editor Support
#if UNITY_EDITOR
        public void EditorRebuildFeatures() {
            if (Application.isPlaying) return;
            
            LoadFeatures();
            DestroyAllFeatureObjects();
            UpdateActiveFeatures();
            
            if (Timeline.Instance != null) {
                UpdateAllKinematics(Timeline.Instance.CurrentTime);
            }
        }
#endif
        #endregion
    }
}
