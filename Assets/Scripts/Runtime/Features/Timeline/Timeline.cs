using System;
using Basanos.Runtime.Features.Data;
using UnityEngine;

namespace Basanos.Runtime.Features.Timeline {
    /// <summary>
    /// Manages the global timeline for geological features.
    /// Provides a single time value that determines which features are active.
    /// </summary>
    public class Timeline : MonoBehaviour {
        private static Timeline _instance;
        private double _currentTime = 0.0;

        /// <summary>
        /// Event fired when the current time changes.
        /// </summary>
        public event Action<double> OnTimeChanged;

        /// <summary>
        /// Gets the singleton instance of the Timeline.
        /// </summary>
        public static Timeline Instance {
            get {
                if (_instance == null) {
                    _instance = FindObjectOfType<Timeline>();
                    if (_instance == null) {
                        var go = new GameObject("Timeline");
                        _instance = go.AddComponent<Timeline>();
                    }
                }
                return _instance;
            }
        }

        /// <summary>
        /// Gets or sets the current time in millions of years ago (Ma).
        /// Setting this value triggers OnTimeChanged event.
        /// </summary>
        public double CurrentTime {
            get => _currentTime;
            set {
                if (Math.Abs(_currentTime - value) > double.Epsilon) {
                    _currentTime = value;
                    OnTimeChanged?.Invoke(_currentTime);
                }
            }
        }

        void Awake() {
            if (_instance != null && _instance != this) {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        /// <summary>
        /// Checks if a feature is active at the current time.
        /// </summary>
        /// <param name="feature">The feature to check.</param>
        /// <returns>True if the feature is active at the current time.</returns>
        public bool IsFeatureActive(Feature feature) {
            if (feature == null) return false;
            return feature.TemporalRange.IsActiveAtTime(_currentTime);
        }

        /// <summary>
        /// Sets the current time without triggering events (for initialization).
        /// </summary>
        /// <param name="time">Time in millions of years ago (Ma).</param>
        public void SetTimeSilent(double time) {
            _currentTime = time;
        }
    }
}

