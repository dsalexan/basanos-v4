using System;
using Basanos.ICS.Runtime.Projection;
using Basanos.ICS.Runtime.SubdividedIcosahedron;

namespace Basanos.Runtime.Selection {
    /// <summary>
    /// Manages the current cell selection and broadcasts changes to listeners.
    /// Provides a centralized runtime state for cell selection that can be consumed throughout the project.
    /// Works in both Editor and Play mode.
    /// </summary>
    public static class SelectionState {
        private static SelectionSettings _settings;
        private static CellCollection? _currentSelection;
        private static bool _isEnabled = true;

        /// <summary>
        /// Event fired when the cell selection changes.
        /// </summary>
        public static event Action<CellCollection?> OnSelectionChanged;

        /// <summary>
        /// Event fired when the enabled state changes.
        /// </summary>
        public static event Action<bool> OnEnabledChanged;

        /// <summary>
        /// Event fired when settings change (for UI refresh).
        /// </summary>
        public static event Action OnSettingsChanged;

        /// <summary>
        /// Gets or sets the settings ScriptableObject.
        /// </summary>
        public static SelectionSettings Settings {
            get => _settings;
            set {
                _settings = value;
                OnSettingsChanged?.Invoke();
            }
        }

        /// <summary>
        /// Gets the current cell selection. Returns null if selection is disabled.
        /// </summary>
        public static CellCollection? CurrentSelection => _isEnabled ? _currentSelection : null;

        /// <summary>
        /// Gets whether selection is currently enabled.
        /// </summary>
        public static bool IsEnabled {
            get => _isEnabled;
            private set {
                if (_isEnabled != value) {
                    _isEnabled = value;
                    if (_settings != null) _settings.IsEnabled = value;
                    OnEnabledChanged?.Invoke(value);
                    
                    // Also fire selection changed when enabling/disabling
                    OnSelectionChanged?.Invoke(CurrentSelection);
                }
            }
        }

        // ============================================================================================================
        // PROXY PROPERTIES (read from Settings with fallbacks)
        // ============================================================================================================

        /// <summary>
        /// Gets or sets the projection type.
        /// </summary>
        public static ProjectionType ProjectionType {
            get => _settings?.ProjectionType ?? ProjectionType.Orthographic3D;
            set { if (_settings != null) _settings.ProjectionType = value; }
        }

        /// <summary>
        /// Gets or sets the entity type.
        /// </summary>
        public static EntityType EntityType {
            get => _settings?.EntityType ?? EntityType.Hexagon;
            set { if (_settings != null) _settings.EntityType = value; }
        }

        /// <summary>
        /// Gets or sets the resolution level.
        /// </summary>
        public static int Resolution {
            get => _settings?.Resolution ?? 3;
            set { if (_settings != null) _settings.Resolution = value; }
        }

        /// <summary>
        /// Gets or sets the sphere radius.
        /// </summary>
        public static float Radius {
            get => _settings?.Radius ?? 1000f;
            set { if (_settings != null) _settings.Radius = value; }
        }

        /// <summary>
        /// Gets or sets the central meridian offset for projection mode.
        /// </summary>
        public static double CentralMeridianOffset {
            get => _settings?.CentralMeridianOffset ?? 0d;
            set { if (_settings != null) _settings.CentralMeridianOffset = value; }
        }

        /// <summary>
        /// Gets or sets whether the collection is single (true) or growth (false).
        /// </summary>
        public static bool IsSingleCollection {
            get => _settings?.IsSingleCollection ?? true;
            set { if (_settings != null) _settings.IsSingleCollection = value; }
        }

        /// <summary>
        /// Gets or sets the growth radius.
        /// </summary>
        public static int GrowthRadius {
            get => _settings?.GrowthRadius ?? 0;
            set { if (_settings != null) _settings.GrowthRadius = value; }
        }

        /// <summary>
        /// Gets or sets the growth randomness.
        /// </summary>
        public static double GrowthRandomness {
            get => _settings?.GrowthRandomness ?? 0d;
            set { if (_settings != null) _settings.GrowthRandomness = value; }
        }

        // ============================================================================================================
        // METHODS
        // ============================================================================================================

        /// <summary>
        /// Initializes the selection state from settings.
        /// Should be called when the application/editor initializes.
        /// </summary>
        public static void Initialize(SelectionSettings settings) {
            _settings = settings;
            if (_settings != null) _isEnabled = _settings.IsEnabled;
        }

        /// <summary>
        /// Gets the current selection, respecting the enabled state.
        /// Returns null if selection is disabled or no selection exists.
        /// </summary>
        public static CellCollection? GetCurrentSelection() => CurrentSelection;

        /// <summary>
        /// Sets the current selection to a single cell or growth collection.
        /// </summary>
        /// <param name="vertex">The center vertex of the selection.</param>
        /// <param name="isSingle">True for single cell, false for growth collection.</param>
        /// <param name="growthRadius">Growth radius (required if isSingle is false).</param>
        /// <param name="randomness">Growth randomness 0-1 (optional, defaults to 0).</param>
        /// <param name="seed">Random seed (optional).</param>
        public static void SetSelection(Vertex vertex, bool isSingle, int? growthRadius = null, double? randomness = null, int? seed = null) {
            if (isSingle) {
                _currentSelection = CellCollection.Single(vertex, seed);
            } else {
                if (!growthRadius.HasValue) throw new ArgumentException("Growth radius is required for growth collections");
                _currentSelection = CellCollection.Growth(vertex, growthRadius.Value, randomness ?? 0.0, seed);
            }

            OnSelectionChanged?.Invoke(CurrentSelection);
        }

        /// <summary>
        /// Clears the current selection.
        /// </summary>
        public static void ClearSelection() {
            _currentSelection = null;
            OnSelectionChanged?.Invoke(CurrentSelection);
        }

        /// <summary>
        /// Enables or disables the selection system.
        /// When disabled, GetCurrentSelection() will always return null.
        /// </summary>
        public static void SetEnabled(bool enabled) {
            IsEnabled = enabled;
        }
    }
}

