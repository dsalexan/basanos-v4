namespace Basanos.Runtime.Visualization.Projection {
    /// <summary>
    /// Shared options for projecting lines and polygons into visualization-ready world vertices.
    /// </summary>
    public readonly struct ProjectedShapeOptions {
        public ProjectedShapeOptions(
            VisualizationLayer layer = VisualizationLayer.Surface,
            bool closedLoop = false,
            bool duplicateLoopClosureVertex = false) {
            Layer = layer;
            ClosedLoop = closedLoop;
            DuplicateLoopClosureVertex = duplicateLoopClosureVertex;
        }

        public VisualizationLayer Layer { get; }

        public bool ClosedLoop { get; }

        public bool DuplicateLoopClosureVertex { get; }
    }
}
