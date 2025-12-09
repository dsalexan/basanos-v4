using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Basanos.Runtime.Features {
    /// <summary>
    /// Manages all geological features and their GameObjects.
    /// Responds to timeline changes by creating/destroying feature GameObjects.
    /// </summary>
    public class FeaturesManager : MonoBehaviour {
        #region Fields
        private static FeaturesManager _instance;
        [SerializeField]
        private List<Feature> _features = new();

        private Dictionary<string, GameObject> _activeFeatureObjects = new();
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
        public IReadOnlyList<Feature> Features => _features;
        #endregion

        #region Unity Lifecycle
        void Awake() {
            if (_instance != null && _instance != this) {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            // Rebuild dictionary from existing child GameObjects (after Unity reload)
            RebuildActiveFeatureObjectsDict();
        }

        /// <summary>
        /// Rebuilds the _activeFeatureObjects dictionary from child GameObjects.
        /// This is necessary after Unity reload since the dictionary is not serialized.
        /// Also cleans up any orphaned GameObjects that don't have a corresponding Feature.
        /// </summary>
        void RebuildActiveFeatureObjectsDict() {
            _activeFeatureObjects.Clear();
            
            var featureObjects = GetComponentsInChildren<FeatureObject>();
            var validFeatureIDs = new HashSet<string>(_features.Select(f => f.ID));
            
            foreach (var featureObject in featureObjects) {
                if (string.IsNullOrEmpty(featureObject.FeatureID)) {
                    // Orphaned GameObject with no feature ID, destroy it
                    DestroyImmediate(featureObject.gameObject);
                } else if (!validFeatureIDs.Contains(featureObject.FeatureID)) {
                    // GameObject exists but feature was deleted, clean up
                    DestroyImmediate(featureObject.gameObject);
                } else {
                    // Valid feature, add to dictionary
                    _activeFeatureObjects[featureObject.FeatureID] = featureObject.gameObject;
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
            // Initial update to show features at current time
            UpdateActiveFeatures();
        }
        #endregion

        #region Event Handlers
        /// <summary>
        /// Handles timeline changes by updating active features.
        /// </summary>
        void HandleTimeChanged(double newTime) {
            UpdateActiveFeatures();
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

            // Find all features that should be active
            foreach (var feature in _features) {
                if (timeline.IsFeatureActive(feature)) {
                    activeFeatureIDs.Add(feature.ID);
                    
                    // Create GameObject if it doesn't exist
                    if (!_activeFeatureObjects.ContainsKey(feature.ID)) CreateFeatureObject(feature);
                }
            }

            // Destroy GameObjects for features that are no longer active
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
            
            // Try to get from dictionary first
            if (_activeFeatureObjects.TryGetValue(featureID, out go)) {
                _activeFeatureObjects.Remove(featureID);
                if (go != null) DestroyImmediate(go);
            } else {
                // Dictionary might be out of sync, search through children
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
        /// Adds a new feature to the manager.
        /// </summary>
        public void AddFeature(Feature feature) {
            if (feature == null) return;
            if (_features.Any(f => f.ID == feature.ID)) {
                Debug.LogWarning($"Feature with ID {feature.ID} already exists.");
                return;
            }

            _features.Add(feature);
            UpdateActiveFeatures();
        }

        /// <summary>
        /// Removes a feature from the manager.
        /// </summary>
        public void RemoveFeature(string featureID) {
            var feature = _features.FirstOrDefault(f => f.ID == featureID);
            if (feature != null) {
                _features.Remove(feature);
                DestroyFeatureObject(featureID);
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
            return _features.Where(f => f.Type == type).ToList();
        }

        /// <summary>
        /// Gets a feature by its ID.
        /// </summary>
        public Feature GetFeature(string featureID) {
            return _features.FirstOrDefault(f => f.ID == featureID);
        }

        /// <summary>
        /// Clears all features.
        /// </summary>
        public void ClearFeatures() {
            foreach (var id in _activeFeatureObjects.Keys.ToList()) DestroyFeatureObject(id);
            _features.Clear();
        }

        /// <summary>
        /// Refreshes all active feature visualizations.
        /// </summary>
        void RefreshAllFeatures() {
            var planetSettings = PlanetSettings.GetInstance();
            
            foreach (var kvp in _activeFeatureObjects) {
                var featureObject = kvp.Value.GetComponent<FeatureObject>();
                if (featureObject != null) {
                    var feature = _features.FirstOrDefault(f => f.ID == kvp.Key);
                    if (feature != null) featureObject.Initialize(feature, planetSettings.GetResolution(), planetSettings.GetRadius());
                }
            }
        }

        /// <summary>
        /// Updates the visualization of a specific feature.
        /// Creates the GameObject if it doesn't exist yet.
        /// </summary>
        public void UpdateFeatureVisualization(string featureID) {
            var feature = _features.FirstOrDefault(f => f.ID == featureID);
            if (feature == null) return;

            if (_activeFeatureObjects.TryGetValue(featureID, out var go)) {
                var planetSettings = PlanetSettings.GetInstance();
                
                // Object already exists, just update it
                var featureObject = go.GetComponent<FeatureObject>();
                if (featureObject != null) featureObject.UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
            } else {
                // Feature doesn't have a GameObject yet, create it
                CreateFeatureObject(feature);
            }
        }
        #endregion
    }
}

