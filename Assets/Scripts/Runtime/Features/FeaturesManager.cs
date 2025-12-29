using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Features.Timeline;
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
            // Subscribe to editor update to handle reload after domain reload completes
            EditorApplication.delayCall += OnDomainReloadComplete;
        }

        static void OnDomainReloadComplete() {
            if (Application.isPlaying) return;
            
            // Find all FeaturesManager instances in the scene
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
    /// Responds to timeline changes by creating/destroying feature GameObjects.
    /// Uses ScriptableObject for editor persistence and JSON for runtime persistence.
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
        /// Runtime copy of features. In editor mode, this mirrors the ScriptableObject.
        /// In runtime builds, this is loaded from/saved to JSON.
        /// </summary>
        private List<Feature> _runtimeFeatures = new();

        private Dictionary<string, GameObject> _activeFeatureObjects = new();
        private bool _isInitialized;
        #endregion

        #region Properties
        /// <summary>
        /// Gets the singleton instance of FeaturesManager.
        /// </summary>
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
        /// Gets all features managed by this manager.
        /// </summary>
        public IReadOnlyList<Feature> Features => _runtimeFeatures;
        
        /// <summary>
        /// Event fired when a feature is removed. Parameter is the feature ID.
        /// </summary>
        public event Action<string> OnFeatureRemoved;

        /// <summary>
        /// Gets the path to the runtime save file.
        /// </summary>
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
            DestroyAllFeatureObjects();  // Clean slate on reload
            _isInitialized = true;
            
            // Recreate features immediately to maintain parity with data
            UpdateActiveFeatures();
            if (Timeline.Instance != null) {
                UpdateAllKinematics(Timeline.Instance.CurrentTime);
            }
        }

        /// <summary>
        /// Destroys all existing feature GameObjects and clears the dictionary.
        /// Called on reload to ensure a clean slate before recreating features.
        /// Preserves KinematicsManager and other non-feature children.
        /// </summary>
        void DestroyAllFeatureObjects() {
            _activeFeatureObjects.Clear();
            
            // Destroy all FeatureObject children, but preserve KinematicsManager
            var featureObjects = GetComponentsInChildren<FeatureObject>();
            foreach (var featureObject in featureObjects) {
                if (featureObject != null && featureObject.gameObject != null) {
                    // Skip if this object has KinematicsManager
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
        /// <summary>
        /// Loads features from the appropriate source based on the current context.
        /// In editor: loads from ScriptableObject.
        /// At runtime: loads from JSON if it exists, otherwise from ScriptableObject.
        /// </summary>
        void LoadFeatures() {
            _runtimeFeatures.Clear();

#if UNITY_EDITOR
            // In editor, always use the ScriptableObject directly
            if (_featuresData != null) {
                // Create a deep copy to avoid modifying the asset directly during play mode
                if (Application.isPlaying) {
                    _runtimeFeatures = DeepCopyFeatures(_featuresData.Features);
                } else {
                    _runtimeFeatures = _featuresData.Features;
                }
            }
#else
            // In runtime build, try to load from JSON first
            if (File.Exists(RuntimeSavePath)) {
                LoadFromJson();
            } else if (_featuresData != null) {
                // Fall back to ScriptableObject data
                _runtimeFeatures = DeepCopyFeatures(_featuresData.Features);
            }
#endif
        }

        /// <summary>
        /// Saves features to the appropriate storage based on the current context.
        /// </summary>
        public void SaveFeatures() {
            if (!_isInitialized) return;

#if UNITY_EDITOR
            if (Application.isPlaying) {
                // During play mode, save to JSON for runtime persistence
                SaveToJson();
            } else {
                // In edit mode, save to ScriptableObject
                SaveToScriptableObject();
            }
#else
            // In runtime build, always save to JSON
            SaveToJson();
#endif
        }

        /// <summary>
        /// Saves features to the ScriptableObject asset (editor only).
        /// </summary>
        void SaveToScriptableObject() {
#if UNITY_EDITOR
            if (_featuresData == null) {
                Debug.LogWarning("FeaturesManager: No FeaturesData asset assigned. Cannot save features.");
                return;
            }

            // Copy the list first since _runtimeFeatures may reference the same list as _featuresData.Features
            var featuresToSave = new List<Feature>(_runtimeFeatures);
            
            _featuresData.ClearFeatures();
            foreach (var feature in featuresToSave) {
                _featuresData.AddFeature(feature);
            }
            
            // Restore the reference so future modifications go to the ScriptableObject
            _runtimeFeatures = _featuresData.Features;
            
            EditorUtility.SetDirty(_featuresData);
#endif
        }

        /// <summary>
        /// Saves features to a JSON file for runtime persistence.
        /// </summary>
        void SaveToJson() {
            try {
                var wrapper = new FeaturesWrapper { Features = _runtimeFeatures };
                var json = JsonUtility.ToJson(wrapper, prettyPrint: true);
                File.WriteAllText(RuntimeSavePath, json);
            } catch (Exception e) {
                Debug.LogError($"FeaturesManager: Failed to save features to JSON: {e.Message}");
            }
        }

        /// <summary>
        /// Loads features from a JSON file.
        /// </summary>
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
        /// Creates a deep copy of the features list.
        /// </summary>
        List<Feature> DeepCopyFeatures(List<Feature> source) {
            if (source == null) return new List<Feature>();

            var copy = new List<Feature>(source.Count);
            foreach (var feature in source) {
                // Deep copy temporal range (struct, so already a copy, but being explicit)
                var temporalRangeCopy = new TemporalRange(feature.TemporalRange.StartTimestamp, feature.TemporalRange.EndTimestamp);

                // Deep copy forces dictionary
                var forcesCopy = new Dictionary<KinematicDriverType, List<BaseKinematicDriver>>();
                if (feature.Forces != null) {
                    foreach (var kvp in feature.Forces) {
                        if (kvp.Value == null || kvp.Value.Count == 0) continue;
                        
                        var driversCopy = new List<BaseKinematicDriver>();
                        foreach (var driver in kvp.Value) {
                            BaseKinematicDriver driverCopy = driver switch {
                                RotationalAxisVelocityDriver rotDriver => new RotationalAxisVelocityDriver(
                                    rotDriver.Axis, 
                                    rotDriver.Velocity, 
                                    rotDriver.Color, 
                                    rotDriver.IsPreviewVisible),
                                
                                PointVelocityDriver pointDriver => new PointVelocityDriver(
                                    pointDriver.AnchorPoint, 
                                    pointDriver.Velocity, 
                                    pointDriver.Color, 
                                    pointDriver.IsPreviewVisible),
                                
                                TrenchVelocityDriver trenchDriver => new TrenchVelocityDriver(
                                    new System.Collections.Generic.List<Utilities.Mathematics.Double3>(trenchDriver.Points), 
                                    trenchDriver.Velocity, 
                                    trenchDriver.Color, 
                                    trenchDriver.IsPreviewVisible),
                                _ => throw new Exception($"Unknown driver type: {driver.GetType()}")
                            };
                            driversCopy.Add(driverCopy);
                        }
                        forcesCopy[kvp.Key] = driversCopy;
                    }
                }

                var featureCopy = new Feature(
                    feature.ID,
                    feature.Type,
                    feature.SphericalPolygons.Count > 0 ? new List<Utilities.Mathematics.Double3>(feature.SphericalPolygons[0]) : new List<Utilities.Mathematics.Double3>(),
                    temporalRangeCopy,
                    feature.VisualColor,
                    forcesCopy
                );
                // Copy additional polygons
                for (int i = 1; i < feature.SphericalPolygons.Count; i++) {
                    featureCopy.SphericalPolygons.Add(new List<Utilities.Mathematics.Double3>(feature.SphericalPolygons[i]));
                }

                copy.Add(featureCopy);
            }
            return copy;
        }

        /// <summary>
        /// Marks the data as dirty, triggering auto-save in appropriate context.
        /// </summary>
        void MarkDirty() {
#if UNITY_EDITOR
            if (!Application.isPlaying && _featuresData != null) {
                SaveToScriptableObject();
            }
#endif
        }

        /// <summary>
        /// Clears the runtime save file.
        /// </summary>
        public void ClearRuntimeSave() {
            if (File.Exists(RuntimeSavePath)) {
                File.Delete(RuntimeSavePath);
            }
        }

        /// <summary>
        /// Wrapper class for JSON serialization of features list.
        /// </summary>
        [Serializable]
        private class FeaturesWrapper {
            public List<Feature> Features = new();
        }
        #endregion

        #region Event Handlers

        /// <summary>
        /// Handles timeline changes by updating active features.
        /// </summary>
        void HandleTimeChanged(double newTime) {
            UpdateActiveFeatures();
            UpdateAllKinematics(newTime);
        }

        #endregion

        #region Feature Updates
        /// <summary>
        /// Updates which features are visible based on current timeline.
        /// Creates GameObjects for newly active features, destroys inactive ones.
        /// </summary>
        void UpdateActiveFeatures() {
            var timeline = Timeline.Instance;
            if (timeline == null) return;

            var activeFeatureIDs = new HashSet<string>();

            foreach (var feature in _runtimeFeatures) {
                if (timeline.IsFeatureActive(feature)) {
                    activeFeatureIDs.Add(feature.ID);
                    if (!_activeFeatureObjects.ContainsKey(feature.ID)) CreateFeatureObject(feature);
                }
            }

            var inactiveIDs = _activeFeatureObjects.Keys.Where(id => !activeFeatureIDs.Contains(id)).ToList();
            foreach (var id in inactiveIDs) DestroyFeatureObject(id);
        }

        /// <summary>
        /// Creates a GameObject for the given feature.
        /// </summary>
        void CreateFeatureObject(Feature feature) {
            var go = new GameObject();
            go.transform.SetParent(transform, worldPositionStays: false);
            go.transform.localScale = Vector3.one;

            var planetSettings = PlanetSettings.GetInstance();
            
            var featureObject = go.AddComponent<FeatureObject>();
            featureObject.Initialize(feature, planetSettings.GetResolution(), planetSettings.GetRadius());
            
            _activeFeatureObjects[feature.ID] = go;
        }

        /// <summary>
        /// Destroys the GameObject for the given feature ID.
        /// Searches through child objects if not found in dictionary.
        /// </summary>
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

        /// <summary>
        /// Updates kinematics for all active feature objects.
        /// </summary>
        /// <param name="currentTime">Current time in millions of years ago (Ma).</param>
        void UpdateAllKinematics(double currentTime) {
            foreach (var kvp in _activeFeatureObjects) {
                var featureObject = kvp.Value?.GetComponent<FeatureObject>();
                if (featureObject != null) {
                    featureObject.UpdateKinematics(currentTime);
                }
            }
        }

        /// <summary>
        /// Adds a new feature to the manager.
        /// </summary>
        public void AddFeature(Feature feature) {
            if (feature == null) return;
            if (_runtimeFeatures.Any(f => f.ID == feature.ID)) {
                Debug.LogWarning($"Feature with ID {feature.ID} already exists.");
                return;
            }

            _runtimeFeatures.Add(feature);
            MarkDirty();
            UpdateActiveFeatures();
        }

        /// <summary>
        /// Removes a feature from the manager.
        /// </summary>
        public void RemoveFeature(string featureID) {
            var feature = _runtimeFeatures.FirstOrDefault(f => f.ID == featureID);
            if (feature != null) {
                _runtimeFeatures.Remove(feature);
                DestroyFeatureObject(featureID);
                MarkDirty();
                
                // Hide kinematics preview if it was showing this feature
                var kinematicsManager = KinematicsVisualization.Instance;
                if (kinematicsManager != null && kinematicsManager.CurrentPreviewFeature?.ID == featureID) {
                    kinematicsManager.HidePreview();
                }
                
                // Fire event for other listeners (e.g., color updates)
                OnFeatureRemoved?.Invoke(featureID);
            }
        }

        /// <summary>
        /// Removes a feature from the manager.
        /// </summary>
        public void RemoveFeature(Feature feature) {
            if (feature != null) RemoveFeature(feature.ID);
        }

        /// <summary>
        /// Gets all features of a specific type.
        /// </summary>
        public List<Feature> GetFeaturesByType(FeatureType type) {
            return _runtimeFeatures.Where(f => f.Type == type).ToList();
        }

        /// <summary>
        /// Gets a feature by its ID.
        /// </summary>
        public Feature GetFeature(string featureID) {
            return _runtimeFeatures.FirstOrDefault(f => f.ID == featureID);
        }

        /// <summary>
        /// Clears all features.
        /// </summary>
        public void ClearFeatures() {
            foreach (var id in _activeFeatureObjects.Keys.ToList()) DestroyFeatureObject(id);
            _runtimeFeatures.Clear();
            MarkDirty();
            
            // Hide kinematics preview
            var kinematicsManager = KinematicsVisualization.Instance;
            if (kinematicsManager != null) {
                kinematicsManager.HidePreview();
            }
            
            // Fire event to notify listeners
            OnFeatureRemoved?.Invoke(null);
        }

        /// <summary>
        /// Refreshes all active feature visualizations.
        /// </summary>
        void RefreshAllFeatures() {
            var planetSettings = PlanetSettings.GetInstance();
            
            foreach (var kvp in _activeFeatureObjects) {
                var featureObject = kvp.Value.GetComponent<FeatureObject>();
                if (featureObject != null) {
                    var feature = _runtimeFeatures.FirstOrDefault(f => f.ID == kvp.Key);
                    if (feature != null) featureObject.Initialize(feature, planetSettings.GetResolution(), planetSettings.GetRadius());
                }
            }
        }

        /// <summary>
        /// Updates the visualization of a specific feature.
        /// Creates the GameObject if it doesn't exist yet.
        /// </summary>
        public void UpdateFeatureVisualization(string featureID) {
            var feature = _runtimeFeatures.FirstOrDefault(f => f.ID == featureID);
            if (feature == null) return;

            if (_activeFeatureObjects.TryGetValue(featureID, out var go)) {
                var planetSettings = PlanetSettings.GetInstance();
                var featureObject = go.GetComponent<FeatureObject>();
                if (featureObject != null) featureObject.UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
            } else {
                CreateFeatureObject(feature);
            }
        }

        /// <summary>
        /// Notifies the manager that a feature has been modified.
        /// Call this after directly modifying a Feature's properties.
        /// </summary>
        public void NotifyFeatureModified(string featureID) {
            MarkDirty();
            UpdateFeatureVisualization(featureID);
        }
        #endregion

        #region Editor Support
#if UNITY_EDITOR
        /// <summary>
        /// Called from editor after domain reload to rebuild all feature GameObjects.
        /// </summary>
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
