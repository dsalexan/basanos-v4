using UnityEngine;

namespace Basanos.Runtime {
    /// <summary>
    /// Shared state for planet editor tools and scene view overlays.
    /// </summary>
    public static class PlanetToolsState {
        /// <summary>
        /// Gets or sets whether the H3 grid overlay is enabled in the scene view.
        /// </summary>
        public static bool H3OverlayEnabled { get; set; } = false;

        /// <summary>
        /// Finds the current planet renderer in the scene.
        /// </summary>
        /// <returns>The PlanetRenderer component if found, otherwise null.</returns>
        public static PlanetRenderer GetPlanetRenderer() {
            var go = GameObject.Find("Planet");
            return go != null ? go.GetComponent<PlanetRenderer>() : null;
        }

        /// <summary>
        /// Gets the sphere radius from the current planet or settings.
        /// </summary>
        /// <param name="settings">Fallback settings if no planet exists.</param>
        /// <returns>The sphere radius in Unity units.</returns>
        public static float GetSphereRadius(PlanetMeshSettings settings) {
            var renderer = GetPlanetRenderer();
            if (renderer != null) return renderer.SphereRadius;
            return settings != null ? settings.Radius : 1000f;
        }
    }
}

