
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using UnityEngine;

namespace Basanos.Interaction.Runtime {
    /// <summary>
    /// ScriptableObject for persistent interaction configuration.
    /// Works in both Editor and Runtime.
    /// </summary>
    [CreateAssetMenu(fileName = "InteractionSettings", menuName = "Basanos/Interaction Settings")]
    public class InteractionSettings : ScriptableObject {
        private const string DEFAULT_PATH = "Assets/Settings/InteractionSettings.asset";
        
        public bool DefaultIsEnabled = true;
        public bool DefaultIsBrushEnabled = true;

        #region Grid Settings
        [Header("Grid Settings")]
        [Tooltip("Pull resolution and radius from PlanetSettings when enabled.")]
        public bool UsePlanetSettings = true;

        [Tooltip("Grid resolution level (0-8)")]
        [Range(0, 8)]
        public int Resolution = 3;
        
        [Tooltip("Sphere radius in world units")]
        public float Radius = 100f;
        #endregion
        
        #region Visualization
        [Header("Visualization")]
        
        [Tooltip("Projection type for visualization")]
        public SphereProjectionType ProjectionType = SphereProjectionType.Orthographic3D;
        
        [Tooltip("Entity type for selection")]
        public EntityType EntityType = EntityType.Hexagon;
        
        [Tooltip("Central meridian offset for projection mode (degrees)")]
        public double CentralMeridianOffset = 0d;
        #endregion
        
        #region Region Settings
        [Header("Region Settings")]
        [Tooltip("Whether selection is a single cell or growth collection")]
        public CellRegionSpec.RegionMode RegionMode = CellRegionSpec.RegionMode.Growth;

        [Tooltip("Random seed (optional)")]
        public int Seed = -1;
        
        [Header("Growth Settings")]
        [Tooltip("Growth radius (cell count)")]
        [Range(0, 100)]
        public int GrowthRadius = 0;
        
        [Tooltip("Growth randomness (0-1)")]
        [Range(0f, 1f)]
        public double GrowthRandomness = 0d;
        #endregion

        /// <summary>
        /// Gets the singleton instance of InteractionSettings.
        /// Loads from default path or returns null if not found.
        /// </summary>
        public static InteractionSettings GetInstance() {
#if UNITY_EDITOR
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<InteractionSettings>(DEFAULT_PATH);
            return settings;
#else
            // In builds, settings should be loaded via Resources or Addressables
            return Resources.Load<InteractionSettings>("InteractionSettings");
#endif
        }

        #region Accessors
        /// <summary>
        /// Gets the effective resolution, optionally from PlanetSettings.
        /// </summary>
        public int GetResolution() => UsePlanetSettings ? PlanetSettings.GetInstance().GetResolution() : Resolution;

        /// <summary>
        /// Gets the effective radius, optionally from PlanetSettings.
        /// </summary>
        public float GetRadius() => UsePlanetSettings ? PlanetSettings.GetInstance().GetRadius() : Radius;
        #endregion

        public CellRegionSpec BuildSpec(Vertex vertex) {
            CellRegionSpec spec;

            int? seed = Seed == -1 ? null : Seed;
            
            if (RegionMode == CellRegionSpec.RegionMode.Single) spec = CellRegionSpec.Single(vertex, seed);
            else if (RegionMode == CellRegionSpec.RegionMode.Growth) spec = CellRegionSpec.Growth(vertex, GrowthRadius, GrowthRandomness, seed);
            else throw new System.Exception($"Invalid region mode: {RegionMode}");
            
            return spec;
        }
    }
}

