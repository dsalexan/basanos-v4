namespace Basanos.Runtime.Features.Kinematics.Renderer {
    /// <summary>
    /// Visualization mode for velocity arrows.
    /// </summary>
    public enum VelocityVisualizationMode {
        /// <summary>
        /// Single arrow from the feature's centroid.
        /// </summary>
        Centre,
        
        /// <summary>
        /// One arrow per cell in the feature.
        /// </summary>
        Cells
    }
}
