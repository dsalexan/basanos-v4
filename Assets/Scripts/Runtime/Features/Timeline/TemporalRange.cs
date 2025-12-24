namespace Basanos.Runtime.Features.Timeline {
    /// <summary>
    /// Represents a temporal range with start and end timestamps.
    /// Provides methods for querying temporal state at a given time.
    /// </summary>
    public struct TemporalRange {
        /// <summary>
        /// Start timestamp (in millions of years ago, Ma).
        /// Entity comes into existence at this time.
        /// </summary>
        public double StartTimestamp;
        
        /// <summary>
        /// End timestamp (in millions of years ago, Ma).
        /// Entity ceases to exist at this time.
        /// </summary>
        public double EndTimestamp;
        
        /// <summary>
        /// Creates a new temporal range with the specified start and end times.
        /// </summary>
        /// <param name="startTimestamp">Start time in millions of years ago (Ma).</param>
        /// <param name="endTimestamp">End time in millions of years ago (Ma).</param>
        public TemporalRange(double startTimestamp, double endTimestamp) {
            StartTimestamp = startTimestamp;
            EndTimestamp = endTimestamp;
        }
        
        /// <summary>
        /// Checks if this range is active at the given time.
        /// </summary>
        /// <param name="time">Time in millions of years ago (Ma).</param>
        /// <returns>True if the range is active at the given time.</returns>
        public bool IsActiveAtTime(double time) {
            return time >= StartTimestamp && time <= EndTimestamp;
        }
        
        /// <summary>
        /// Gets the temporal existence state at the given time.
        /// </summary>
        /// <param name="time">Time in millions of years ago (Ma).</param>
        /// <returns>TemporalState indicating whether the range is active at the given time.</returns>
        public TemporalState GetState(double time) {
            if (time < StartTimestamp || time > EndTimestamp) return TemporalState.NonExistent;
            return TemporalState.Active;
        }
    }
}

