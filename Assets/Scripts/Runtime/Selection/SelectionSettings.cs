using Basanos.ICS.Runtime.Projection;
using UnityEngine;

namespace Basanos.Runtime.Selection {
    /// <summary>
    /// ScriptableObject for persistent selection configuration.
    /// Works in both Editor and Runtime.
    /// </summary>
    [CreateAssetMenu(fileName = "SelectionSettings", menuName = "Basanos/Selection Settings")]
    public class SelectionSettings : ScriptableObject {
        private const string DEFAULT_PATH = "Assets/Settings/SelectionSettings.asset";

        [Header("Grid Settings")]
        [Tooltip("Grid resolution level (0-8)")]
        [Range(0, 8)]
        public int Resolution = 3;
        
        [Tooltip("Sphere radius in world units")]
        public float Radius = 100f;
        
        [Header("Visualization")]
        [Tooltip("Projection type for visualization")]
        public ProjectionType ProjectionType = ProjectionType.Orthographic3D;
        
        [Tooltip("Entity type for selection")]
        public EntityType EntityType = EntityType.Hexagon;
        
        [Tooltip("Central meridian offset for projection mode (degrees)")]
        public double CentralMeridianOffset = 0d;
        
        [Header("Growth Settings")]
        [Tooltip("Whether selection is a single cell or growth collection")]
        public bool IsSingleCollection = true;
        
        [Tooltip("Growth radius (cell count)")]
        [Range(0, 100)]
        public int GrowthRadius = 0;
        
        [Tooltip("Growth randomness (0-1)")]
        [Range(0f, 1f)]
        public double GrowthRandomness = 0d;
        
        [Header("State")]
        [Tooltip("Whether selection is enabled")]
        public bool IsEnabled = true;

        /// <summary>
        /// Gets the singleton instance of SelectionSettings.
        /// Loads from default path or returns null if not found.
        /// </summary>
        public static SelectionSettings GetInstance() {
#if UNITY_EDITOR
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<SelectionSettings>(DEFAULT_PATH);
            return settings;
#else
            // In builds, settings should be loaded via Resources or Addressables
            return Resources.Load<SelectionSettings>("SelectionSettings");
#endif
        }
    }
}
