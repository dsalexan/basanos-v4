using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Basanos.Runtime.Features {
    /// <summary>
    /// Manages all geological features and their GameObjects.
    /// Responds to timeline changes by creating/destroying feature GameObjects.
    /// </summary>
    public class FeaturesManager : MonoBehaviour {
        private static FeaturesManager _instance;

        [SerializeField]
        private List<Feature> _features = new();

        private Dictionary<string, GameObject> _activeFeatureObjects = new();
        private float _sphereRadius = 1000f;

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

        /// <summary>
        /// Gets or sets the sphere radius for feature visualization.
        /// </summary>
        public float SphereRadius {
            get => _sphereRadius;
            set {
                _sphereRadius = value;
                RefreshAllFeatures();
            }
        }

        void Awake() {
            if (_instance != null && _instance != this) {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            // Load sphere radius from PlanetSettings if available
            var planetSettings = PlanetSettings.GetInstance();
            if (planetSettings != null) _sphereRadius = planetSettings.Radius;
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

        /// <summary>
        /// Handles timeline changes by updating active features.
        /// </summary>
        void HandleTimeChanged(double newTime) {
            UpdateActiveFeatures();
        }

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
            go.transform.SetParent(transform);
            
            var featureObject = go.AddComponent<FeatureObject>();
            featureObject.Initialize(feature, _sphereRadius);
            
            _activeFeatureObjects[feature.ID] = go;
        }

        /// <summary>
        /// Destroys the GameObject for the given feature ID.
        /// </summary>
        void DestroyFeatureObject(string featureID) {
            if (_activeFeatureObjects.TryGetValue(featureID, out var go)) {
                _activeFeatureObjects.Remove(featureID);
                Destroy(go);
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
            foreach (var kvp in _activeFeatureObjects) {
                var featureObject = kvp.Value.GetComponent<FeatureObject>();
                if (featureObject != null) {
                    var feature = _features.FirstOrDefault(f => f.ID == kvp.Key);
                    if (feature != null) featureObject.Initialize(feature, _sphereRadius);
                }
            }
        }

        /// <summary>
        /// Updates the visualization of a specific feature.
        /// </summary>
        public void UpdateFeatureVisualization(string featureID) {
            if (_activeFeatureObjects.TryGetValue(featureID, out var go)) {
                var featureObject = go.GetComponent<FeatureObject>();
                if (featureObject != null) featureObject.UpdateVisualization();
            }
        }
    }
}

