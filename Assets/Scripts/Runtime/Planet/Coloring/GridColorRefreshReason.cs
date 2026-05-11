namespace Basanos.Runtime.Planet.Coloring {
    /// <summary>
    /// Explicit reasons that can invalidate and rebuild the active shared planet color surface.
    /// </summary>
    public enum GridColorRefreshReason {
        ColorModeChanged = 0,
        FeatureAuthoringChanged = 1,
        TimelineChanged = 2,
        AnalysisActivationChanged = 3,
        ResolutionChanged = 4,
        PlanetDataChanged = 5,
        SelectionChanged = 6,
        ManualRecoveryRebuild = 7
    }
}
