using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    public partial class FeatureInspectorWindow {
        private const string MoveFeatureUndoName = "Move Feature";
        private static readonly int MoveFeatureControlHash = "FeatureInspectorMoveFeature".GetHashCode();

        private bool _isFeatureMoveModeEnabled;
        private string _featureMoveFeatureId;
        private FeatureMoveDragState _featureMoveDrag;

        /// <summary>
        /// SceneView drag state for moving one direct geometry feature. The authored
        /// spherical polygons remain the source of truth; the state captures the
        /// original normalized directions so every preview frame can be derived from
        /// the same stable footprint instead of accumulating projection or rounding
        /// error.
        /// </summary>
        private sealed class FeatureMoveDragState {
            public string FeatureId;
            public List<List<Double3>> OriginalPolygons;
            public Double3 GrabDirection;
            public Double3 LastDirection;
            public bool IsMollweide;
            public int UndoGroup;
            public FeatureObject FeatureObject;
            public Vector3 OriginalLocalPosition;
            public Quaternion OriginalLocalRotation;
            public Vector3 OriginalLocalScale;
        }

        private readonly struct FeatureMoveAvailability {
            public FeatureMoveAvailability(bool canMove, string reason) {
                CanMove = canMove;
                Reason = reason;
            }

            public bool CanMove { get; }
            public string Reason { get; }
        }

        private void FeatureMove_OnEnable() {
            Undo.undoRedoPerformed += HandleFeatureMoveUndoRedo;
        }

        private void FeatureMove_OnDisable() {
            Undo.undoRedoPerformed -= HandleFeatureMoveUndoRedo;
            ExitFeatureMoveMode(cancelActiveDrag: true);
        }

        /// <summary>
        /// Draws the explicit move toggle for direct geometry features. It is kept
        /// beside grow/shrink because all three operations mutate the selected
        /// feature footprint, but move preserves authored polygon shape instead of
        /// rebuilding from cell rings.
        /// </summary>
        private void DrawFeatureMoveControls(Feature feature) {
            FeatureMoveAvailability availability = GetFeatureMoveAvailability(feature);
            bool isThisFeatureMoveMode = _isFeatureMoveModeEnabled && feature != null && _featureMoveFeatureId == feature.ID;

            if (_isFeatureMoveModeEnabled && !isThisFeatureMoveMode) {
                ExitFeatureMoveMode(cancelActiveDrag: true);
            }

            if (_isFeatureMoveModeEnabled && !availability.CanMove) {
                ExitFeatureMoveMode(cancelActiveDrag: true);
                isThisFeatureMoveMode = false;
            }

            EditorGUILayout.LabelField("Placement", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!availability.CanMove)) {
                GUIContent label = new(
                    isThisFeatureMoveMode ? "Stop Moving Feature" : "Move Feature",
                    "Toggle direct placement editing for the selected direct geometry feature. Click inside its current cell footprint in SceneView, drag across the visible sphere or Mollweide map, and release to commit normalized spherical polygon geometry.");
                bool next = GUILayout.Toggle(isThisFeatureMoveMode, label, "Button", GUILayout.Height(28));
                if (next != isThisFeatureMoveMode) {
                    if (next) {
                        EnterFeatureMoveMode(feature.ID);
                    } else {
                        ExitFeatureMoveMode(cancelActiveDrag: true);
                    }
                }
            }

            if (availability.CanMove) {
                EditorGUILayout.HelpBox(
                    "Move Feature preserves the selected direct geometry feature's spherical shape. It moves only this authored footprint; child drivers, edge-feature polylines, and anchored contour data are not rewritten.",
                    MessageType.None);
            } else {
                EditorGUILayout.HelpBox(availability.Reason, MessageType.Info);
            }
        }

        private FeatureMoveAvailability GetFeatureMoveAvailability(Feature feature) {
            if (feature == null) {
                return new FeatureMoveAvailability(false, "Select one active direct geometry feature to enable Move Feature.");
            }

            if (State.IsMultiSelection) {
                return new FeatureMoveAvailability(false, "Move Feature edits one direct geometry feature at a time. Clear multi-selection to move a single footprint.");
            }

            if (feature.IsEdgeFeature) {
                return new FeatureMoveAvailability(false, "Edge features use their polyline editor; Move Feature only edits direct geometry footprints.");
            }

            if (feature.IsDriver) {
                return new FeatureMoveAvailability(false, "Driver features keep their own kinematic controls. Move Feature only edits direct geometry footprints.");
            }

            if (feature.IsContainer) {
                return new FeatureMoveAvailability(false, "Container features derive their footprint from descendants. Move Feature does not rewrite descendant geometry in this pass.");
            }

            if (!feature.HasGeometry) {
                return new FeatureMoveAvailability(false, "Move Feature requires a direct geometry feature with authored spherical polygons.");
            }

            if (feature.SphericalPolygons == null || !feature.SphericalPolygons.Any(polygon => polygon != null && polygon.Count >= 3)) {
                return new FeatureMoveAvailability(false, "The selected direct geometry feature has no valid spherical polygon footprint to move.");
            }

            if (!feature.TemporalRange.IsActiveAtTime(GetCurrentFeatureInspectorTimeMa())) {
                return new FeatureMoveAvailability(false, "Move Feature is available only while the selected direct geometry feature is active at the current timeline time.");
            }

            if (GetFeatureObject(feature.ID) == null) {
                return new FeatureMoveAvailability(false, "Move Feature needs the live feature visualization object for SceneView feedback at the current timeline time.");
            }

            return new FeatureMoveAvailability(true, null);
        }

        private double GetCurrentFeatureInspectorTimeMa() {
            return Basanos.Runtime.Features.Timeline.Timeline.Instance != null
                ? Basanos.Runtime.Features.Timeline.Timeline.Instance.CurrentTime
                : State.TimelineValue;
        }

        private void EnterFeatureMoveMode(string featureId) {
            _isFeatureMoveModeEnabled = true;
            _featureMoveFeatureId = featureId;
            SceneView.duringSceneGui -= OnSceneGUIFeatureMove;
            SceneView.duringSceneGui += OnSceneGUIFeatureMove;
            SceneView.RepaintAll();
            Repaint();
        }

        private void ExitFeatureMoveMode(bool cancelActiveDrag) {
            if (cancelActiveDrag) {
                CancelFeatureMoveDrag();
            }

            _isFeatureMoveModeEnabled = false;
            _featureMoveFeatureId = null;
            SceneView.duringSceneGui -= OnSceneGUIFeatureMove;
            SceneView.RepaintAll();
            Repaint();
        }

        private void OnSceneGUIFeatureMove(SceneView sceneView) {
            if (!_isFeatureMoveModeEnabled) {
                return;
            }

            Event currentEvent = Event.current;
            if (currentEvent.alt) {
                return;
            }

            Feature feature = FeaturesManager.Instance?.FindFeatureById(_featureMoveFeatureId);
            FeatureMoveAvailability availability = GetFeatureMoveAvailability(feature);
            if (!availability.CanMove) {
                ExitFeatureMoveMode(cancelActiveDrag: true);
                return;
            }

            int controlId = GUIUtility.GetControlID(MoveFeatureControlHash, FocusType.Passive);
            if (currentEvent.type == EventType.Layout) {
                HandleUtility.AddDefaultControl(controlId);
            }

            DrawFeatureMoveSceneOverlay();

            bool handled = currentEvent.type switch {
                EventType.MouseDown when currentEvent.button == 0 => TryBeginFeatureMoveDrag(feature, controlId),
                EventType.MouseDrag when currentEvent.button == 0 && _featureMoveDrag != null => TryUpdateFeatureMoveDrag(feature),
                EventType.MouseUp when currentEvent.button == 0 && _featureMoveDrag != null => TryCommitFeatureMoveDrag(feature),
                EventType.KeyDown when currentEvent.keyCode == KeyCode.Escape => HandleFeatureMoveEscape(),
                _ => false
            };

            if (handled) {
                currentEvent.Use();
                SceneView.RepaintAll();
                Repaint();
            }
        }

        private void DrawFeatureMoveSceneOverlay() {
            Handles.BeginGUI();
            GUI.Label(
                new Rect(10, 10, 520, 22),
                "Move Feature: drag from inside the selected footprint; release commits spherical geometry.",
                new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = Color.white } });
            Handles.EndGUI();
        }

        private bool TryBeginFeatureMoveDrag(Feature feature, int controlId) {
            if (!TryRaycastFeatureMoveSurface(Event.current.mousePosition, out Double3 hitDirection, out VisualizationContext context)) {
                return false;
            }

            if (!IsHitInsideCurrentFeatureFootprint(feature, hitDirection)) {
                return false;
            }

            FeatureObject featureObject = GetFeatureObject(feature.ID);
            if (featureObject == null) {
                return false;
            }

            BeginFeatureMoveUndo(featureObject, out int undoGroup);

            // The grab point is the exact projection-aware surface hit. Cell lookup is
            // used only to verify the click starts inside the current resolved footprint.
            _featureMoveDrag = new FeatureMoveDragState {
                FeatureId = feature.ID,
                OriginalPolygons = ClonePolygons(feature.SphericalPolygons),
                GrabDirection = hitDirection.normalized,
                LastDirection = hitDirection.normalized,
                IsMollweide = context.IsMollweide,
                UndoGroup = undoGroup,
                FeatureObject = featureObject,
                OriginalLocalPosition = featureObject.transform.localPosition,
                OriginalLocalRotation = featureObject.transform.localRotation,
                OriginalLocalScale = featureObject.transform.localScale
            };

            GUIUtility.hotControl = controlId;
            return true;
        }

        private bool TryUpdateFeatureMoveDrag(Feature feature) {
            if (!TryRaycastFeatureMoveSurface(Event.current.mousePosition, out Double3 hitDirection, out VisualizationContext context)) {
                return false;
            }

            if (context.IsMollweide != _featureMoveDrag.IsMollweide) {
                CancelFeatureMoveDrag();
                return true;
            }

            _featureMoveDrag.LastDirection = hitDirection.normalized;
            ApplyFeatureMovePreview(feature, _featureMoveDrag.LastDirection);
            return true;
        }

        private bool TryCommitFeatureMoveDrag(Feature feature) {
            if (feature == null || _featureMoveDrag == null) {
                return false;
            }

            Double3 finalDirection = _featureMoveDrag.LastDirection;
            if (TryRaycastFeatureMoveSurface(Event.current.mousePosition, out Double3 hitDirection, out _)) {
                finalDirection = hitDirection.normalized;
            }

            if (!_featureMoveDrag.IsMollweide) {
                RestoreFeatureMoveTransform(_featureMoveDrag);
            }

            feature.SphericalPolygons = RotatePolygonsFromDrag(_featureMoveDrag, finalDirection);
            CommitFeatureMove(feature);

            Undo.CollapseUndoOperations(_featureMoveDrag.UndoGroup);
            _featureMoveDrag = null;
            GUIUtility.hotControl = 0;
            return true;
        }

        private bool HandleFeatureMoveEscape() {
            if (_featureMoveDrag != null) {
                CancelFeatureMoveDrag();
                return true;
            }

            ExitFeatureMoveMode(cancelActiveDrag: false);
            return true;
        }

        private void ApplyFeatureMovePreview(Feature feature, Double3 currentDirection) {
            if (_featureMoveDrag == null || feature == null) {
                return;
            }

            if (_featureMoveDrag.IsMollweide) {
                // Mollweide is non-linear: a rigid transform of the rendered object
                // would drift from the projected polygon. Preview therefore writes
                // exact rotated spherical directions, dirties only feature-derived
                // caches, and lets release perform the durable persistence commit.
                feature.SphericalPolygons = RotatePolygonsFromDrag(_featureMoveDrag, currentDirection);
                FeatureDataCache.MarkAllDirty(feature.ID);
                FeaturesManager.Instance?.UpdateFeatureVisualization(feature.ID);
                State.StatsCache.MarkDirty();
                return;
            }

            if (!TryResolveShortestSurfaceRotation(
                    _featureMoveDrag.GrabDirection,
                    currentDirection,
                    out Double3 axis,
                    out double angleRadians)) {
                return;
            }

            Quaternion previewRotation = SphericalRotation.ToQuaternion(axis, angleRadians);
            // Sphere preview is transform-only for drag responsiveness. Compose the
            // placement delta after the original local rotation so the mouse preview
            // matches the eventual authored-polygon commit even if kinematic preview
            // has already supplied a local rotation.
            _featureMoveDrag.FeatureObject.transform.localRotation =
                _featureMoveDrag.OriginalLocalRotation * previewRotation;
        }

        private void CommitFeatureMove(Feature feature) {
            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                return;
            }

            // Commit owns cache invalidation and persistence. Edit mode marks the
            // manager/backing asset dirty, while play mode mutates only the runtime
            // manager copy, following the same ownership split as the polyline editor.
            featuresManager.NotifyFeatureModified(feature.ID);
            EditorUtility.SetDirty(featuresManager);
            if (!Application.isPlaying && featuresManager.FeaturesDataAsset != null) {
                EditorUtility.SetDirty(featuresManager.FeaturesDataAsset);
            }

            FeatureObject featureObject = GetFeatureObject(feature.ID);
            if (featureObject != null) {
                EditorUtility.SetDirty(featureObject);
            }

            State.StatsCache.MarkDirty();
            SceneView.RepaintAll();
            Repaint();
        }

        private void CancelFeatureMoveDrag() {
            if (_featureMoveDrag == null) {
                return;
            }

            Feature feature = FeaturesManager.Instance?.FindFeatureById(_featureMoveDrag.FeatureId);
            if (feature != null) {
                feature.SphericalPolygons = ClonePolygons(_featureMoveDrag.OriginalPolygons);
                FeatureDataCache.MarkAllDirty(feature.ID);
                FeaturesManager.Instance?.UpdateFeatureVisualization(feature.ID);
            }

            RestoreFeatureMoveTransform(_featureMoveDrag);
            _featureMoveDrag = null;
            GUIUtility.hotControl = 0;
        }

        private void RestoreFeatureMoveTransform(FeatureMoveDragState dragState) {
            if (dragState?.FeatureObject == null) {
                return;
            }

            dragState.FeatureObject.transform.localPosition = dragState.OriginalLocalPosition;
            dragState.FeatureObject.transform.localRotation = dragState.OriginalLocalRotation;
            dragState.FeatureObject.transform.localScale = dragState.OriginalLocalScale;
        }

        private void HandleFeatureMoveUndoRedo() {
            Feature feature = SelectedFeature;
            if (feature == null || !feature.HasGeometry) {
                SceneView.RepaintAll();
                Repaint();
                return;
            }

            FeatureDataCache.MarkAllDirty(feature.ID);
            FeaturesManager.Instance?.UpdateFeatureVisualization(feature.ID);
            State.StatsCache.MarkDirty();
            SceneView.RepaintAll();
            Repaint();
        }

        private void BeginFeatureMoveUndo(FeatureObject featureObject, out int undoGroup) {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(MoveFeatureUndoName);
            UnityEngine.Object[] targets = GetFeatureMoveUndoTargets(featureObject);
            if (targets.Length > 0) {
                Undo.RecordObjects(targets, MoveFeatureUndoName);
            }

            undoGroup = Undo.GetCurrentGroup();
        }

        private UnityEngine.Object[] GetFeatureMoveUndoTargets(FeatureObject featureObject) {
            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                return Array.Empty<UnityEngine.Object>();
            }

            List<UnityEngine.Object> targets = new() { featuresManager };
            if (!Application.isPlaying && featuresManager.FeaturesDataAsset != null) {
                targets.Add(featuresManager.FeaturesDataAsset);
            }

            if (featureObject != null) {
                targets.Add(featureObject);
            }

            return targets.ToArray();
        }

        private bool TryRaycastFeatureMoveSurface(Vector2 mousePosition, out Double3 direction, out VisualizationContext context) {
            context = VisualizationService.GetCurrentContext();
            Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);
            if (VisualizationService.TryRaycastSurface(ray, out VisualizationSurfaceHit hit)) {
                direction = hit.SphericalDirection.normalized;
                return true;
            }

            direction = Double3.zero;
            return false;
        }

        private bool IsHitInsideCurrentFeatureFootprint(Feature feature, Double3 hitDirection) {
            int resolution = _planetSettings?.GetResolution() ?? PlanetSettings.GetInstance()?.GetResolution() ?? 3;
            Dual dual = Builder.GetOrBuild(resolution);
            CellCollection collection = FeatureDataCache.GetCellCollection(feature, resolution);
            if (collection?.Set == null || collection.Set.Count == 0) {
                return false;
            }

            int nearestCellIndex = dual.GetClosestCell(hitDirection).Index;
            return collection.Set.Contains(nearestCellIndex);
        }

        private static List<List<Double3>> RotatePolygonsFromDrag(FeatureMoveDragState dragState, Double3 currentDirection) {
            if (!TryResolveShortestSurfaceRotation(
                    dragState.GrabDirection,
                    currentDirection,
                    out Double3 axis,
                    out double angleRadians)) {
                return ClonePolygons(dragState.OriginalPolygons);
            }

            List<List<Double3>> rotated = new(dragState.OriginalPolygons.Count);
            foreach (List<Double3> polygon in dragState.OriginalPolygons) {
                rotated.Add(SphericalRotation.RotatePolygon(polygon, axis, angleRadians)
                    .Select(vertex => vertex.normalized)
                    .ToList());
            }

            return rotated;
        }

        private static bool TryResolveShortestSurfaceRotation(
            Double3 fromDirection,
            Double3 toDirection,
            out Double3 axis,
            out double angleRadians) {
            Double3 from = fromDirection.normalized;
            Double3 to = toDirection.normalized;
            double dot = Math.Clamp(Double3.Dot(from, to), -1d, 1d);
            angleRadians = Math.Acos(dot);

            if (angleRadians <= 1e-12d) {
                axis = Double3.up;
                angleRadians = 0d;
                return true;
            }

            axis = Double3.Cross(from, to);
            if (axis.sqrMagnitude <= Double3.kEpsilon) {
                axis = ChoosePerpendicularAxis(from);
            }

            axis = axis.normalized;
            return axis.sqrMagnitude > Double3.kEpsilon;
        }

        private static Double3 ChoosePerpendicularAxis(Double3 direction) {
            Double3 axis = Double3.Cross(direction, Double3.up);
            if (axis.sqrMagnitude <= Double3.kEpsilon) {
                axis = Double3.Cross(direction, Double3.right);
            }

            return axis.normalized;
        }

        private static List<List<Double3>> ClonePolygons(List<List<Double3>> source) {
            if (source == null) {
                return new List<List<Double3>>();
            }

            List<List<Double3>> clone = new(source.Count);
            foreach (List<Double3> polygon in source) {
                clone.Add(polygon != null
                    ? polygon.Select(vertex => vertex.normalized).ToList()
                    : new List<Double3>());
            }

            return clone;
        }
    }
}
