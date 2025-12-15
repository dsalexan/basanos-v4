using Basanos.Utilities.Mathematics.Projection;
using UnityEngine;

namespace Basanos.Runtime.Planet
{
    /// <summary>
    /// Shared state for overlay visualization editor tools and scene view overlays.
    /// </summary>
    public static class OverlayVisualizationState
    {
        #region Toggles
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
        #endregion

        #region Projection
        /// <summary>
        /// Gets or sets the projection type for overlay visualization.
        /// </summary>
        public static SphereProjectionType ProjectionType { get; set; } = SphereProjectionType.Orthographic3D;
        #endregion

        /// <summary>
        /// Gets whether any overlay is currently enabled.
        /// </summary>
        public static bool IsAnyOverlayEnabled => EquatorEnabled || AntimeridianEnabled || Meridians45Enabled || Meridians90Enabled || Meridians135Enabled;
    }
}

