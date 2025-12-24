namespace Basanos.Runtime.Features.Timeline {
    /// <summary>
    /// Represents the temporal existence state of a timeline-bound entity at a given time.
    /// </summary>
    public enum TemporalState {
        /// <summary>Entity does not exist at the current time (before start or after end).</summary>
        NonExistent,
        /// <summary>Entity exists and is active at the current time.</summary>
        Active
    }
}

