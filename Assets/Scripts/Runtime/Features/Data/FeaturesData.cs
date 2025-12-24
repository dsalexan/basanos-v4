using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// ScriptableObject that stores all geological features.
    /// Provides persistence across sessions and can be shared across scenes.
    /// </summary>
    [CreateAssetMenu(fileName = "FeaturesData", menuName = "Basanos/Features Data")]
    public class FeaturesData : ScriptableObject {
        #region Fields
        [SerializeField]
        private List<Feature> _features = new();
        #endregion

        #region Properties
        /// <summary>
        /// Gets all features stored in this data asset.
        /// </summary>
        public List<Feature> Features => _features;
        #endregion

        #region Methods
        /// <summary>
        /// Adds a feature to the data store.
        /// </summary>
        public void AddFeature(Feature feature) {
            if (feature == null) return;
            _features.Add(feature);
        }

        /// <summary>
        /// Removes a feature from the data store by ID.
        /// </summary>
        public bool RemoveFeature(string featureID) {
            return _features.RemoveAll(f => f.ID == featureID) > 0;
        }

        /// <summary>
        /// Clears all features from the data store.
        /// </summary>
        public void ClearFeatures() {
            _features.Clear();
        }

        /// <summary>
        /// Gets a feature by its ID.
        /// </summary>
        public Feature GetFeature(string featureID) {
            return _features.Find(f => f.ID == featureID);
        }

        /// <summary>
        /// Checks if a feature with the given ID exists.
        /// </summary>
        public bool HasFeature(string featureID) {
            return _features.Exists(f => f.ID == featureID);
        }
        #endregion
    }
}
