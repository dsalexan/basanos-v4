namespace Basanos.Runtime.Visualization {
    /// <summary>
    /// Shared rendering layers for projection-aware visualization.
    /// Higher layers render farther above the sphere surface or farther in front of the map plane.
    /// </summary>
    public enum VisualizationLayer {
        Surface = 0,
        Feature = 1,
        Edge = 2,
        Overlay = 3,
        Analysis = 4,
        InteractionPreview = 5
    }
}
