using UnityEngine;

namespace Basanos.Runtime {
    /// <summary>
    /// Projection type for overlay visualization.
    /// </summary>
    public enum ProjectionType {
        Orthographic3D,
        Mollweide
    }

    /// <summary>
    /// Shared state for overlay visualization editor tools and scene view overlays.
    /// </summary>
    public static class OverlayVisualizationState {
        /// <summary>
        /// Gets or sets whether the equator overlay is enabled in the scene view.
        /// </summary>
        public static bool EquatorEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the antimeridian overlay is enabled in the scene view.
    /// </summary>
    public static bool AntimeridianEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets whether the 45° meridians overlay is enabled in the scene view.
    /// Shows both -45° and +45° longitude lines.
    /// </summary>
    public static bool Meridians45Enabled { get; set; } = false;

    /// <summary>
    /// Gets or sets whether the 90° meridians overlay is enabled in the scene view.
    /// Shows both -90° and +90° longitude lines.
    /// </summary>
    public static bool Meridians90Enabled { get; set; } = false;

    /// <summary>
    /// Gets or sets whether the 135° meridians overlay is enabled in the scene view.
    /// Shows both -135° and +135° longitude lines.
    /// </summary>
    public static bool Meridians135Enabled { get; set; } = false;

    /// <summary>
    /// Gets or sets the projection type for overlay visualization.
    /// </summary>
    public static ProjectionType ProjectionType { get; set; } = ProjectionType.Orthographic3D;

    /// <summary>
    /// Gets or sets the central meridian offset in degrees for Mollweide projection.
    /// Positive values rotate eastward, negative values rotate westward.
    /// Range: -180 to 180 degrees.
    /// </summary>
    public static float CentralMeridianOffsetDegrees { get; set; } = 0.0f;

    /// <summary>
    /// Gets the radius/scale for overlay rendering based on current planet settings.
    /// </summary>
    /// <param name="settings">Fallback settings if no planet exists.</param>
    /// <returns>The radius/scale in Unity units.</returns>
    public static float GetRadius(PlanetMeshSettings settings = null) {
        return PlanetToolsState.GetSphereRadius(settings);
    }

        /// <summary>
        /// Gets whether any overlay is currently enabled.
        /// </summary>
        public static bool IsAnyOverlayEnabled => EquatorEnabled || AntimeridianEnabled || Meridians45Enabled || Meridians90Enabled || Meridians135Enabled;
    }
}

