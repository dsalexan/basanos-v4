using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;
using UnityEngine.Events;
using Builder = Basanos.Topology.Runtime.DualSubdividedIcosahedron.Builder;

namespace Basanos.Interaction.Runtime {
    /// <summary>
    /// Runtime controller that:
    /// - Keeps track of the current cell region (spec + cell set)
    /// - Uses InteractionSettings to build CellRegionSpec
    /// - Broadcasts Interaction changes to other systems.
    /// </summary>
    public class InteractionController : MonoBehaviour {
        #region Nested types

        /// <summary>
        /// UnityEvent wrapper so you can hook listeners in the Inspector.
        /// </summary>
        [Serializable]
        public class RegionChangedEvent : UnityEvent<CellRegionSpec?, HashSet<int>, int, Double3> { }

        /// <summary>
        /// Defines the current interaction mode.
        /// </summary>
        public enum InteractionMode {
            /// <summary>Brush-based cell region selection.</summary>
            RegionSelection,
            /// <summary>Click to select topmost feature (by layer order).</summary>
            FeatureSelection,
            /// <summary>Click to capture closest point on polygon edges.</summary>
            PolygonPointCapture,
            /// <summary>Hold LMB and drag to continuously paint MaterialData into cells.</summary>
            PaintBrush
        }

        #endregion

        #region Inspector fields

        [Header("Configuration")]
        [Tooltip("Selection settings asset that defines how regions are built.")]
        [SerializeField] private InteractionSettings selectionSettings;

        [Tooltip("Rebuild region automatically on OnEnable if we already have a center vertex.")]
        [SerializeField] private bool rebuildOnEnable = true;

        [Header("Events")]
        [Tooltip("Invoked whenever the current selected region changes (for Inspector wiring).")]
        public RegionChangedEvent OnSelectedRegionChangedEvent;
        
        [Tooltip("Invoked whenever the current HOVERED (brush) region changes (for Inspector wiring).")]
        public RegionChangedEvent OnHoveredRegionChangedEvent;

        #endregion

        #region Public API

        /// <summary>Whether the controller should actively maintain and broadcast selection.</summary>
        public bool IsEnabled { get; private set; } = true;
        
        public bool IsBrushEnabled { get; private set; } = true;
        
        //

        /// <summary>Current spec used to build the region.</summary>
        public CellRegionSpec SelectedRegionSpec { get; private set; }

        /// <summary>Current region as a set of cell indices.</summary>
        public HashSet<int> SelectedRegionCells { get; private set; } = new HashSet<int>();
        public int SelectedAnchorCell { get; private set; }
        public Double3 SelectedAnchorPosition { get; private set; }

        /// <summary>C# event version of region-changed, for code subscribers.</summary>
        public event Action<CellRegionSpec?, HashSet<int>, int, Double3> SelectedRegionChanged;
        
        //

        /// <summary>Current spec used to build the region.</summary>
        public CellRegionSpec HoveredRegionSpec { get; private set; }

        /// <summary>Current region as a set of cell indices.</summary>
        public HashSet<int> HoveredRegionCells { get; private set; } = new HashSet<int>();
        

        /// <summary>C# event version of region-changed, for code subscribers.</summary>
        public event Action<CellRegionSpec?, HashSet<int>> HoveredRegionChanged;
        
        //
        
        /// <summary>Current selected Feature, or null if none.</summary>
        public Feature SelectedFeature { get; private set; }

        /// <summary>Fired when the selected feature changes.</summary>
        public event Action<Feature> SelectedFeatureChanged;
        
        //
        
        /// <summary>Current interaction mode.</summary>
        public InteractionMode Mode { get; private set; } = InteractionMode.RegionSelection;
        
        /// <summary>Target polygons for PolygonPointCapture mode (derived from SelectedFeature).</summary>
        public List<List<Double3>> CaptureTargetPolygons => SelectedFeature?.SphericalPolygons;
        
        /// <summary>Last captured point on polygon edge.</summary>
        public Double3? LastCapturedPolygonPoint { get; private set; }
        
        /// <summary>Fired BEFORE mode changes (allows cleanup).</summary>
        public event Action<InteractionMode> OnModeExited;
        
        /// <summary>Fired AFTER mode changes (allows initialization).</summary>
        public event Action<InteractionMode> OnModeEntered;
        
        /// <summary>Fired when a feature is clicked (FeatureSelection mode).</summary>
        public event Action<Feature, Double3> OnFeatureClicked;
        
        /// <summary>Fired when a polygon point is captured (PolygonPointCapture mode).</summary>
        public event Action<Double3> OnPolygonPointCaptured;
        
        /// <summary>Fired when a vertex is clicked (RegionSelection mode).</summary>
        public event Action<Vertex, Double3> OnVertexClicked;

        /// <summary>
        /// Fired when a paint stroke touches a region (PaintBrush mode).
        /// Carries a snapshot of the currently hovered cell indices.
        /// </summary>
        public event Action<HashSet<int>> OnPaintBrushApplied;

        /// <summary>
        /// Fired when an erase stroke touches a region (PaintBrush mode, RMB).
        /// Carries a snapshot of the currently hovered cell indices to erase.
        /// </summary>
        public event Action<HashSet<int>> OnEraseBrushApplied;

        #endregion

        #region Private state

        private bool _hasSelectedVertex;
        private Vertex _selectedVertex;
        private Double3 _selectedPosition;

        //
        
        private bool _hasHoveredVertex;
        private Vertex _hoveredVertex;
        private Double3 _hoveredPosition;
        
        //
        
        private Dual topology => selectionSettings == null ? null : Builder.GetOrBuild(selectionSettings.GetResolution());

        #endregion

        #region Unity lifecycle

        private void Awake() {
            // Fallback: if not wired in inspector, try to load default asset.
            if (selectionSettings == null) selectionSettings = InteractionSettings.GetInstance();
            if (selectionSettings != null) {
                IsEnabled = selectionSettings.DefaultIsEnabled;
                IsBrushEnabled = selectionSettings.DefaultIsBrushEnabled;
            }
        }

        private void OnEnable() {
            if (rebuildOnEnable) {
                RebuildSelectedRegion();
                RebuildHoveredRegion();
            }
        }

        #endregion
        
        #region Public methods

        /// <summary>
        /// Sets the center vertex of the selection. This usually comes from user input
        /// (e.g. picking a point on the sphere).
        /// </summary>
        public void SetSelectedVertex(Double3 sphereSurfacePosition, Vertex vertex, bool rebuild = true) {
            _selectedPosition = sphereSurfacePosition;
            _selectedVertex = vertex;
            _hasSelectedVertex = true;

            if (rebuild) RebuildSelectedRegion();
        }

        /// <summary>
        /// Sets the center vertex of the selection. This usually comes from user input
        /// (e.g. picking a point on the sphere).
        /// </summary>
        public void SetHoveredVertex(Double3 sphereSurfacePosition, Vertex vertex, bool rebuild = true) {
            _hoveredPosition = sphereSurfacePosition;
            _hoveredVertex = vertex;
            _hasHoveredVertex = true;

            if (rebuild) RebuildHoveredRegion();
        }

        /// <summary>
        /// Applies a different InteractionSettings asset at runtime.
        /// </summary>
        public void ApplySettings(InteractionSettings settings, bool rebuild = true) {
            selectionSettings = settings;

            if (rebuild) {
                RebuildSelectedRegion();
                RebuildHoveredRegion();
            }
        }

        /// <summary>
        /// Explicitly rebuilds the region with the current center vertex and settings.
        /// </summary>
        public void ForceRebuild() {
            RebuildSelectedRegion();
            RebuildHoveredRegion();
        }

        /// <summary>
        /// Enable/disable active selection. When disabled, the controller does not rebuild or broadcast.
        /// </summary>
        public void SetEnabled(bool enabled, bool notifyIfDisabled = false) {
            IsEnabled = enabled;

            if (!IsEnabled && notifyIfDisabled) {
                // Optionally broadcast "empty" selection when disabling.
                SelectedRegionCells.Clear();
                SelectedRegionChanged?.Invoke(null, SelectedRegionCells, -1, Double3.zero);
                OnSelectedRegionChangedEvent?.Invoke(null, SelectedRegionCells, -1, Double3.zero);

                HoveredRegionCells.Clear();
                HoveredRegionChanged?.Invoke(null, HoveredRegionCells);
                OnHoveredRegionChangedEvent?.Invoke(null, SelectedRegionCells, -1, Double3.zero);
            }
        }

        /// <summary>
        /// Sets the currently selected feature and broadcasts the change.
        /// </summary>
        public void SetSelectedFeature(Feature feature) {
            if (SelectedFeature == feature) return;
            SelectedFeature = feature;
            FeaturesManager.SetHighlightedFeature(feature?.ID);
            SelectedFeatureChanged?.Invoke(feature);
        }

        /// <summary>
        /// Clears the selected feature.
        /// </summary>
        public void ClearSelectedFeature() {
            SetSelectedFeature(null);
        }
        
        /// <summary>
        /// Sets the interaction mode, firing exit/enter events.
        /// </summary>
        public void SetMode(InteractionMode mode) {
            if (Mode == mode) return;
            OnModeExited?.Invoke(Mode);
            Mode = mode;
            OnModeEntered?.Invoke(mode);
        }
        
        /// <summary>
        /// Exits capture mode and returns to region selection.
        /// </summary>
        public void ExitCaptureMode() {
            SetMode(InteractionMode.RegionSelection);
        }
        
        /// <summary>
        /// Called by InteractionManager when a polygon point is captured.
        /// </summary>
        internal void NotifyPolygonPointCaptured(Double3 point) {
            LastCapturedPolygonPoint = point;
            OnPolygonPointCaptured?.Invoke(point);
        }
        
        /// <summary>
        /// Called by InteractionManager when a feature is clicked.
        /// </summary>
        internal void NotifyFeatureClicked(Feature feature, Double3 clickPosition) {
            SetSelectedFeature(feature);
            OnFeatureClicked?.Invoke(feature, clickPosition);
        }
        
        /// <summary>
        /// Called by InteractionManager when a vertex is clicked.
        /// </summary>
        internal void NotifyVertexClicked(Vertex vertex, Double3 clickPosition) {
            SetSelectedVertex(clickPosition, vertex, true);
            SetHoveredVertex(clickPosition, vertex, true);
            OnVertexClicked?.Invoke(vertex, clickPosition);
        }

        /// <summary>
        /// Called by InteractionManager when the paint brush is applied to a region.
        /// </summary>
        /// <param name="cells">Snapshot of the hovered cell indices to paint.</param>
        internal void NotifyPaintBrushApplied(HashSet<int> cells) {
            OnPaintBrushApplied?.Invoke(cells);
        }

        /// <summary>
        /// Called by InteractionManager when the erase brush (RMB) is applied to a region.
        /// </summary>
        /// <param name="cells">Snapshot of the hovered cell indices to erase.</param>
        internal void NotifyEraseBrushApplied(HashSet<int> cells) {
            OnEraseBrushApplied?.Invoke(cells);
        }

        #endregion
        
        #region Core logic

        private void RebuildSelectedRegion() {
            if (!IsEnabled) return;
            if (selectionSettings == null) {
                Debug.LogWarning($"{nameof(InteractionController)}: InteractionSettings is null; cannot rebuild region.");
                return;
            }
            
            if (topology == null) {
                Debug.LogWarning($"{nameof(InteractionController)}: Topology is null; cannot rebuild region.");
                return;
            }
            
            if (!_hasSelectedVertex) {
                SelectedRegionCells.Clear();
                SelectedRegionChanged?.Invoke(null, SelectedRegionCells, -1, Double3.zero);
                OnSelectedRegionChangedEvent?.Invoke(null, SelectedRegionCells, -1, Double3.zero);
            }
            
            SelectedRegionSpec = selectionSettings.BuildSpec(_selectedVertex);
            SelectedRegionCells = SelectedRegionSpec.BuildRegion(topology);
            SelectedAnchorCell = topology.GetCellByVertex(_selectedVertex).Index;
            SelectedAnchorPosition = _selectedPosition;
            
            SelectedRegionChanged?.Invoke(SelectedRegionSpec, SelectedRegionCells, SelectedAnchorCell, SelectedAnchorPosition);
            OnSelectedRegionChangedEvent?.Invoke(SelectedRegionSpec, SelectedRegionCells, SelectedAnchorCell, SelectedAnchorPosition);
        }

        private void RebuildHoveredRegion() {
            if (!IsEnabled) return;
            if (selectionSettings == null) {
                Debug.LogWarning($"{nameof(InteractionController)}: InteractionSettings is null; cannot rebuild region.");
                return;
            }
            
            if (topology == null) {
                Debug.LogWarning($"{nameof(InteractionController)}: Topology is null; cannot rebuild region.");
                return;
            }
            
            if (!_hasHoveredVertex) {
                HoveredRegionCells.Clear();
                HoveredRegionChanged?.Invoke(null, HoveredRegionCells);
                OnHoveredRegionChangedEvent?.Invoke(null, SelectedRegionCells, -1, Double3.zero);
            }
            
            HoveredRegionSpec = selectionSettings.BuildSpec(_hoveredVertex);
            HoveredRegionCells = HoveredRegionSpec.BuildRegion(topology);
            
            HoveredRegionChanged?.Invoke(HoveredRegionSpec, HoveredRegionCells);
            OnHoveredRegionChangedEvent?.Invoke(HoveredRegionSpec, SelectedRegionCells, -1, Double3.zero);
        }

        #endregion
    }
}
