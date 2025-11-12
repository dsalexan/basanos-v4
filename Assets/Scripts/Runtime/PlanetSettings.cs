using UnityEngine;

namespace Basanos.Runtime {
    /// <summary>
    /// Global planet configuration settings.
    /// Stores fundamental planet properties used across the application.
    /// </summary>
    [CreateAssetMenu(fileName = "PlanetSettings", menuName = "Basanos/Planet Settings")]
    public class PlanetSettings : ScriptableObject {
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
    }
}

