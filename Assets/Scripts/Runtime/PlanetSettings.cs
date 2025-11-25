using UnityEngine;

namespace Basanos.Runtime {
    /// <summary>
    /// Global planet configuration settings.
    /// Stores fundamental planet properties used across the application.
    /// </summary>
    [CreateAssetMenu(fileName = "PlanetSettings", menuName = "Basanos/Planet Settings")]
    public class PlanetSettings : ScriptableObject {
        [Header("Propagation")]
        [Tooltip("When enabled, changes to Radius will propagate to SelectionSettings.")]
        public bool PropagateChanges = true;

        [Header("Planet Properties")]
        [Tooltip("Planet radius in Unity units for visualization.")]
        [Range(1f, 1000f)]
        public float Radius = 100f;

        /// <summary>
        /// Gets the singleton instance of PlanetSettings.
        /// Loads from default path or returns null if not found.
        /// </summary>
        public static PlanetSettings GetInstance() {
            const string DEFAULT_PATH = "Assets/Settings/PlanetSettings.asset";
#if UNITY_EDITOR
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<PlanetSettings>(DEFAULT_PATH);
            return settings;
#else
            // In builds, settings should be loaded via Resources or Addressables
            return Resources.Load<PlanetSettings>("PlanetSettings");
#endif
        }

#if UNITY_EDITOR
        private void OnValidate() {
            if (PropagateChanges) PropagateRadius();
        }

        /// <summary>
        /// Propagates the Radius value to SelectionSettings if it exists.
        /// </summary>
        private void PropagateRadius() {
            var selectionSettings = Selection.SelectionSettings.GetInstance();
            if (selectionSettings != null && selectionSettings.Radius != Radius) {
                selectionSettings.Radius = Radius;
                UnityEditor.EditorUtility.SetDirty(selectionSettings);
            }
        }
#endif
    }
}
