using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    public partial class FeatureInspectorWindow {
        private const float PointHitRadius = 12f;
        private const float SegmentHitRadius = 8f;

        enum ActivePolylineMode { Add, Drag, Insert, Delete }

        private int _hoveredPointIndex = -1;
        private int _hoveredSegmentIndex = -1;
        private bool _isDraggingPoint;
        private int _dragPointIndex = -1;
        private int _dragUndoGroup = -1;
        private DragTargetKind _hoveredAppendageKind = DragTargetKind.None;
        private DragTargetKind _dragTargetKind = DragTargetKind.None;

        enum DragTargetKind {
            None,
            CorePoint,
            StartAppendage,
            EndAppendage
        }

        private void PolylineEditor_OnEnable() {
            Undo.undoRedoPerformed += HandlePolylineUndoRedo;
            if (State.IsEditingPolyline) {
                SceneView.duringSceneGui += OnSceneGUIPolylineEdit;
            }
        }

        private void PolylineEditor_OnDisable() {
            Undo.undoRedoPerformed -= HandlePolylineUndoRedo;
            SceneView.duringSceneGui -= OnSceneGUIPolylineEdit;
        }

        internal void EnterPolylineEditor(string featureID) {
            State.IsEditingPolyline = true;
            State.EditingPolylineFeatureID = featureID;
            State.PolylineLockMode = PolylineLockMode.None;
            SceneView.duringSceneGui -= OnSceneGUIPolylineEdit;
            SceneView.duringSceneGui += OnSceneGUIPolylineEdit;
            SceneView.RepaintAll();
            Repaint();
        }

        internal void ExitPolylineEditor() {
            State.IsEditingPolyline = false;
            State.EditingPolylineFeatureID = null;
            SceneView.duringSceneGui -= OnSceneGUIPolylineEdit;
            SceneView.RepaintAll();
            Repaint();
        }

        void HandlePolylineUndoRedo() {
            Feature feature = GetEditingFeature() ?? SelectedFeature;
            if (feature == null) {
                SceneView.RepaintAll();
                Repaint();
                return;
            }

            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                SceneView.RepaintAll();
                Repaint();
                return;
            }

            if (feature.IsEdgeFeature) {
                feature.EdgeData?.EnsurePolylinePointData();
                featuresManager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
            } else {
                featuresManager.NotifyFeatureModified(feature.ID);
            }

            SceneView.RepaintAll();
            Repaint();
        }

        void DrawPolylineInlineEditorButton(Feature feature) {
            bool isEditing = State.IsEditingPolyline && State.EditingPolylineFeatureID == feature.ID;
            if (isEditing) {
                Color oldColor = GUI.color;
                GUI.color = new Color(0.6f, 1f, 0.6f);
                if (GUILayout.Button("Stop Editing Polyline", GUILayout.Height(28))) {
                    ExitPolylineEditor();
                }

                GUI.color = oldColor;
                EditorGUILayout.HelpBox(
                    "All points snap to cell centres. Click an eligible boundary cell to add an anchored point; click elsewhere to add a free point. Convert a selected point to Control in the inspector if you want it to guide spherical curvature instead of lying directly on the realized path. Drag points, click segments to insert, and press Delete to remove.",
                    MessageType.Info);
                DrawPolylineLockModeToolbar();
            } else {
                if (GUILayout.Button("Edit Polyline", GUILayout.Height(28))) {
                    EnterPolylineEditor(feature.ID);
                }
            }
        }

        void DrawPolylineLockModeToolbar() {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Lock Mode:", GUILayout.Width(75));
            string[] modes = { "Auto", "+ Add", "<-> Drag", "+ Insert", "X Delete" };
            EditorGUI.BeginChangeCheck();
            int newMode = GUILayout.Toolbar((int)State.PolylineLockMode, modes);
            if (EditorGUI.EndChangeCheck()) {
                State.PolylineLockMode = (PolylineLockMode)newMode;
                SceneView.RepaintAll();
            }

            EditorGUILayout.EndHorizontal();
        }

        void OnSceneGUIPolylineEdit(SceneView sceneView) {
            if (!State.IsEditingPolyline || Event.current.alt) {
                return;
            }

            Feature feature = GetEditingFeature();
            if (feature == null || !feature.HasEdgeData || feature.EdgeData == null) {
                ExitPolylineEditor();
                return;
            }

            feature.EdgeData.EnsurePolylinePointData();
            IReadOnlyList<EdgePolylinePoint> points = feature.EdgeData.GetPolylinePoints();
            List<Double3> pointCentres = points.Select(point => point.CellCentre).ToList();
            Event currentEvent = Event.current;
            int resolution = PlanetSettings.GetInstance()?.GetResolution() ?? 3;
            Dual dual = Builder.GetOrBuild(resolution);
            List<int> boundaryCells = GetSharedAnchorBoundary(feature, resolution);

            List<Vector2> screenPoints = ProjectPointsToScreen(pointCentres, sceneView);
            ActivePolylineMode activeMode = DetectActiveMode(currentEvent.mousePosition, screenPoints, pointCentres, feature);
            UpdateHoveredAppendage(feature, currentEvent.mousePosition, sceneView);
            if (_hoveredAppendageKind != DragTargetKind.None && State.PolylineLockMode != PolylineLockMode.Add) {
                activeMode = ActivePolylineMode.Drag;
            }

            Double3? hitSphere = currentEvent.type != EventType.Repaint
                ? RayCastSphere(currentEvent.mousePosition, sceneView)
                : (Double3?)null;
            int hoveredBoundaryCell = hitSphere.HasValue && boundaryCells.Count > 0
                ? FindNearestBoundaryCell(hitSphere.Value, boundaryCells, dual)
                : -1;

            DrawPolylineOverlay(feature, screenPoints, activeMode, dual, boundaryCells, hoveredBoundaryCell);
            DrawAppendageOverlay(feature, sceneView);

            bool handled = false;
            if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0) {
                handled = HandlePolylineMouseDown(
                    feature,
                    pointCentres,
                    screenPoints,
                    activeMode,
                    sceneView,
                    dual,
                    boundaryCells,
                    hoveredBoundaryCell,
                    resolution);
            } else if (currentEvent.type == EventType.MouseDrag && currentEvent.button == 0 && _isDraggingPoint) {
                handled = HandlePolylineMouseDrag(feature, dual, boundaryCells, hitSphere);
            } else if (currentEvent.type == EventType.MouseUp && currentEvent.button == 0 && _isDraggingPoint) {
                Undo.CollapseUndoOperations(_dragUndoGroup);
                _isDraggingPoint = false;
                _dragPointIndex = -1;
                _dragTargetKind = DragTargetKind.None;
                handled = true;
            } else if (currentEvent.type == EventType.KeyDown && currentEvent.keyCode == KeyCode.Delete) {
                handled = HandleDeleteKey(feature, screenPoints);
            } else if (currentEvent.type == EventType.KeyDown && currentEvent.keyCode == KeyCode.Escape) {
                ExitPolylineEditor();
                handled = true;
            }

            if (handled) {
                currentEvent.Use();
                SceneView.RepaintAll();
                Repaint();
            }

            if (currentEvent.type == EventType.Layout) {
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            }
        }

        List<int> GetSharedAnchorBoundary(Feature feature, int resolution) {
            if (feature?.EdgeData == null || string.IsNullOrEmpty(feature.EdgeData.AnchorFeatureID)) {
                return new List<int>();
            }

            FeaturesManager manager = FeaturesManager.Instance;
            Feature anchorFeature = manager?.FindFeatureById(feature.EdgeData.AnchorFeatureID);
            if (anchorFeature == null) {
                return new List<int>();
            }

            return FeatureDataCache.GetPrimaryBoundaryLoopForFeatureOrDescendants(anchorFeature, resolution) ?? new List<int>();
        }

        int FindNearestBoundaryCell(Double3 spherePos, IReadOnlyList<int> boundaryCells, Dual dual) {
            int nearest = -1;
            double maxDot = -2.0;
            for (int index = 0; index < boundaryCells.Count; index++) {
                int boundaryCell = boundaryCells[index];
                if (boundaryCell < 0 || boundaryCell >= dual.Cells.Length) {
                    continue;
                }

                double dot = Double3.Dot(spherePos, dual.Cells[boundaryCell].Centre);
                if (dot > maxDot) {
                    maxDot = dot;
                    nearest = boundaryCell;
                }
            }

            return nearest;
        }

        bool HandlePolylineMouseDown(
            Feature feature,
            List<Double3> pointCentres,
            List<Vector2> screenPoints,
            ActivePolylineMode mode,
            SceneView sceneView,
            Dual dual,
            IReadOnlyList<int> boundaryCells,
            int hoveredBoundaryCell,
            int resolution) {
            Event currentEvent = Event.current;
            Double3? hitSphere = RayCastSphere(currentEvent.mousePosition, sceneView);
            if (hitSphere == null && mode != ActivePolylineMode.Delete) {
                return false;
            }

            if (_hoveredAppendageKind != DragTargetKind.None && mode == ActivePolylineMode.Drag) {
                BeginDragUndo("Drag Appendage Point");
                _isDraggingPoint = true;
                _dragPointIndex = -1;
                _dragTargetKind = _hoveredAppendageKind;
                return true;
            }

            switch (mode) {
                case ActivePolylineMode.Add:
                    RecordPolylineUndo("Add Polyline Point");
                    AddPolylinePoint(feature, feature.EdgeData.GetPolylinePoints().Count, hitSphere.Value, dual, hoveredBoundaryCell, resolution);
                    FinalizeEdit(feature);
                    return true;
                case ActivePolylineMode.Drag:
                    if (_hoveredPointIndex < 0) {
                        return false;
                    }

                    SelectAnchorPoint(feature, _hoveredPointIndex);
                    BeginDragUndo("Drag Polyline Point");
                    _isDraggingPoint = true;
                    _dragPointIndex = _hoveredPointIndex;
                    _dragTargetKind = DragTargetKind.CorePoint;
                    return true;
                case ActivePolylineMode.Insert:
                    if (_hoveredSegmentIndex < 0) {
                        return false;
                    }

                    RecordPolylineUndo("Insert Polyline Point");
                    AddPolylinePoint(feature, _hoveredSegmentIndex + 1, hitSphere.Value, dual, hoveredBoundaryCell, resolution);
                    FinalizeEdit(feature);
                    return true;
                case ActivePolylineMode.Delete:
                    if (_hoveredPointIndex < 0 || _hoveredPointIndex >= pointCentres.Count) {
                        return false;
                    }

                    RecordPolylineUndo("Delete Polyline Point");
                    RemovePolylinePoint(feature, _hoveredPointIndex);
                    FinalizeEdit(feature);
                    return true;
                default:
                    return false;
            }
        }

        void AddPolylinePoint(
            Feature feature,
            int insertIndex,
            Double3 hitSphere,
            Dual dual,
            int hoveredBoundaryCell,
            int resolution) {
            feature.EdgeData.EnsurePolylinePointData();
            List<EdgePolylinePoint> points = feature.EdgeData.PolylinePoints;
            int safeIndex = Math.Clamp(insertIndex, 0, points.Count);
            bool addAnchoredPoint = hoveredBoundaryCell >= 0 &&
                                    !string.IsNullOrEmpty(feature.EdgeData.AnchorFeatureID);

            EdgePolylinePoint point = addAnchoredPoint
                ? new EdgePolylinePoint(dual.Cells[hoveredBoundaryCell].Centre, EdgePolylinePointKind.Anchored, hoveredBoundaryCell)
                : new EdgePolylinePoint(SnapToCell(hitSphere), EdgePolylinePointKind.Free);
            points.Insert(safeIndex, point);

            if (addAnchoredPoint) {
                feature.EdgeData.AnchorResolution = resolution;
            }

            feature.EdgeData.EnsurePolylinePointData();
            SelectAnchorPoint(feature, safeIndex);
        }

        bool HandlePolylineMouseDrag(
            Feature feature,
            Dual dual,
            IReadOnlyList<int> boundaryCells,
            Double3? hitSphere) {
            if (_dragTargetKind == DragTargetKind.StartAppendage || _dragTargetKind == DragTargetKind.EndAppendage) {
                return HandleAppendageDrag(feature, hitSphere, dual);
            }

            if (_dragPointIndex < 0 || hitSphere == null) {
                return false;
            }

            feature.EdgeData.EnsurePolylinePointData();
            IReadOnlyList<EdgePolylinePoint> points = feature.EdgeData.GetPolylinePoints();
            if (_dragPointIndex >= points.Count) {
                return false;
            }

            EdgePolylinePoint point = points[_dragPointIndex];
            if (point.IsAnchored && boundaryCells.Count > 0) {
                int boundaryCell = FindNearestBoundaryCell(hitSphere.Value, boundaryCells, dual);
                if (boundaryCell < 0) {
                    return false;
                }

                feature.EdgeData.ResnapAnchoredPoint(_dragPointIndex, boundaryCell, dual.Cells[boundaryCell].Centre);
                FinalizeEdit(feature);
                return true;
            }

            if (point.IsControl) {
                feature.EdgeData.ResnapControlPoint(_dragPointIndex, SnapToCell(hitSphere.Value));
            } else {
                feature.EdgeData.ResnapFreePoint(_dragPointIndex, SnapToCell(hitSphere.Value));
            }
            FinalizeEdit(feature);
            return true;
        }

        bool HandleDeleteKey(Feature feature, List<Vector2> screenPoints) {
            int nearest = FindNearestPoint(Event.current.mousePosition, screenPoints, PointHitRadius * 2f);
            if (nearest < 0) {
                return false;
            }

            RecordPolylineUndo("Delete Polyline Point");
            RemovePolylinePoint(feature, nearest);
            FinalizeEdit(feature);
            return true;
        }

        void RemovePolylinePoint(Feature feature, int pointIndex) {
            if (feature?.EdgeData == null) {
                return;
            }

            feature.EdgeData.EnsurePolylinePointData();
            if (pointIndex < 0 || pointIndex >= feature.EdgeData.PolylinePoints.Count) {
                return;
            }

            feature.EdgeData.PolylinePoints.RemoveAt(pointIndex);
            feature.EdgeData.EnsurePolylinePointData();

            if (feature.EdgeData.Closed && feature.EdgeData.GetPolylinePoints().Count < 3) {
                feature.EdgeData.Closed = false;
            }

            if (feature.EdgeData.GetPolylinePoints().Count == 0) {
                State.ClearSelectedAnchorPoint();
                return;
            }

            int nextIndex = Math.Min(pointIndex, feature.EdgeData.GetPolylinePoints().Count - 1);
            SelectAnchorPoint(feature, nextIndex);
        }

        void SelectAnchorPoint(Feature feature, int pointIndex) {
            State.SetSelectedAnchorPoint(feature.ID, pointIndex);
            Repaint();
        }

        static Vector3 ToWorldSpaceEditor(Double3 dir) {
            return VisualizationService.ProjectDirectionToWorld(dir, VisualizationLayer.Edge);
        }

        ActivePolylineMode DetectActiveMode(Vector2 mousePos, List<Vector2> screenPts, List<Double3> pts, Feature feature) {
            if (State.PolylineLockMode != PolylineLockMode.None) {
                ActivePolylineMode forcedMode = (ActivePolylineMode)((int)State.PolylineLockMode - 1);
                _hoveredPointIndex = FindNearestPoint(mousePos, screenPts, PointHitRadius);
                _hoveredSegmentIndex = FindNearestSegment(mousePos, screenPts, pts, feature);
                return forcedMode;
            }

            _hoveredPointIndex = FindNearestPoint(mousePos, screenPts, PointHitRadius);
            if (_hoveredPointIndex >= 0) {
                return ActivePolylineMode.Drag;
            }

            _hoveredSegmentIndex = FindNearestSegment(mousePos, screenPts, pts, feature);
            if (_hoveredSegmentIndex >= 0) {
                return ActivePolylineMode.Insert;
            }

            return ActivePolylineMode.Add;
        }

        int FindNearestPoint(Vector2 mousePos, IReadOnlyList<Vector2> screenPts, float maxRadius) {
            int nearest = -1;
            float minDist = maxRadius;
            for (int index = 0; index < screenPts.Count; index++) {
                float dist = Vector2.Distance(mousePos, screenPts[index]);
                if (dist < minDist) {
                    minDist = dist;
                    nearest = index;
                }
            }

            return nearest;
        }

        int FindNearestSegment(Vector2 mousePos, IReadOnlyList<Vector2> screenPts, IReadOnlyList<Double3> pts, Feature feature) {
            int nearest = -1;
            float minDist = SegmentHitRadius;
            int segCount = pts.Count >= 2 ? (feature.EdgeData.Closed ? pts.Count : pts.Count - 1) : 0;

            for (int index = 0; index < segCount; index++) {
                int nextIndex = (index + 1) % pts.Count;
                float dist = DistanceToSegment2D(mousePos, screenPts[index], screenPts[nextIndex]);
                if (dist < minDist) {
                    minDist = dist;
                    nearest = index;
                }
            }

            return nearest;
        }

        static float DistanceToSegment2D(Vector2 p, Vector2 a, Vector2 b) {
            Vector2 ab = b - a;
            Vector2 ap = p - a;
            float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / (ab.sqrMagnitude + 0.0001f));
            return Vector2.Distance(p, a + ab * t);
        }

        Double3 SnapToCell(Double3 spherePos) {
            int resolution = PlanetSettings.GetInstance()?.GetResolution() ?? 3;
            Dual dual = Builder.GetOrBuild(resolution);
            return dual.GetClosestCell(spherePos).Centre;
        }

        void UpdateHoveredAppendage(Feature feature, Vector2 mousePosition, SceneView sceneView) {
            _hoveredAppendageKind = DragTargetKind.None;
            if (feature.EdgeData is not SubductionZoneData subductionData) {
                return;
            }

            List<Double3> appendagePoints = new();
            List<DragTargetKind> appendageKinds = new();

            if (subductionData.UseStartAppendage) {
                appendagePoints.Add(subductionData.StartAppendagePoint);
                appendageKinds.Add(DragTargetKind.StartAppendage);
            }

            if (subductionData.UseEndAppendage) {
                appendagePoints.Add(subductionData.EndAppendagePoint);
                appendageKinds.Add(DragTargetKind.EndAppendage);
            }

            if (appendagePoints.Count == 0) {
                return;
            }

            List<Vector2> screenPts = ProjectPointsToScreen(appendagePoints, sceneView);
            int hoveredIndex = FindNearestPoint(mousePosition, screenPts, PointHitRadius);
            if (hoveredIndex >= 0 && hoveredIndex < appendageKinds.Count) {
                _hoveredAppendageKind = appendageKinds[hoveredIndex];
            }
        }

        bool HandleAppendageDrag(Feature feature, Double3? hitSphere, Dual dual) {
            if (!hitSphere.HasValue || feature.EdgeData is not SubductionZoneData subductionData) {
                return false;
            }

            Double3 snappedPoint = dual.GetClosestCell(hitSphere.Value).Centre;
            switch (_dragTargetKind) {
                case DragTargetKind.StartAppendage:
                    subductionData.StartAppendagePoint = snappedPoint;
                    FinalizeEdit(feature);
                    return true;
                case DragTargetKind.EndAppendage:
                    subductionData.EndAppendagePoint = snappedPoint;
                    FinalizeEdit(feature);
                    return true;
                default:
                    return false;
            }
        }

        void DrawAppendageOverlay(Feature feature, SceneView sceneView) {
            if (feature.EdgeData is not SubductionZoneData subductionData) {
                return;
            }

            List<(Double3 point, DragTargetKind kind)> appendagePoints = new();
            if (subductionData.UseStartAppendage) {
                appendagePoints.Add((subductionData.StartAppendagePoint, DragTargetKind.StartAppendage));
            }

            if (subductionData.UseEndAppendage) {
                appendagePoints.Add((subductionData.EndAppendagePoint, DragTargetKind.EndAppendage));
            }

            if (appendagePoints.Count == 0) {
                return;
            }

            List<Vector2> screenPts = ProjectPointsToScreen(appendagePoints.Select(point => point.point).ToList(), sceneView);

            Handles.BeginGUI();
            for (int index = 0; index < screenPts.Count; index++) {
                Vector2 screenPoint = screenPts[index];
                bool isHovered = appendagePoints[index].kind == _hoveredAppendageKind;
                float size = isHovered ? 11f : 7f;
                Color color = isHovered ? new Color(1f, 0.75f, 0.2f) : new Color(0.8f, 0.9f, 1f);
                EditorGUI.DrawRect(new Rect(screenPoint.x - size / 2, screenPoint.y - size / 2, size, size), color);
                string label = appendagePoints[index].kind == DragTargetKind.StartAppendage ? "S" : "E";
                GUI.Label(new Rect(screenPoint.x + 8, screenPoint.y - 8, 20, 16), label,
                    new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = color } });
            }

            Handles.EndGUI();
        }

        Double3? RayCastSphere(Vector2 mousePos, SceneView sceneView) {
            Ray ray = HandleUtility.GUIPointToWorldRay(mousePos);
            return VisualizationService.TryRaycastSurface(ray, out VisualizationSurfaceHit hit)
                ? hit.SphericalDirection
                : null;
        }

        List<Vector2> ProjectPointsToScreen(IReadOnlyList<Double3> pts, SceneView sceneView) {
            if (pts == null) {
                return new List<Vector2>();
            }

            List<Vector2> result = new(pts.Count);
            for (int index = 0; index < pts.Count; index++) {
                result.Add(HandleUtility.WorldToGUIPoint(ToWorldSpaceEditor(pts[index])));
            }

            return result;
        }

        void DrawPolylineOverlay(
            Feature feature,
            IReadOnlyList<Vector2> screenPoints,
            ActivePolylineMode mode,
            Dual dual,
            IReadOnlyList<int> boundaryCells,
            int hoveredBoundaryCell) {
            feature.EdgeData.EnsurePolylinePointData();
            IReadOnlyList<EdgePolylinePoint> points = feature.EdgeData.GetPolylinePoints();

            Handles.BeginGUI();

            string modeLabel = mode switch {
                ActivePolylineMode.Add => boundaryCells.Count > 0
                    ? "Add Point (boundary = anchored, elsewhere = free)"
                    : "Add Free Point",
                ActivePolylineMode.Drag => "Drag Point",
                ActivePolylineMode.Insert => "Insert Point",
                ActivePolylineMode.Delete => "Delete Point",
                _ => string.Empty
            };
            GUI.Label(new Rect(10, 10, 420, 20), modeLabel,
                new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = Color.white } });

            for (int index = 0; index < boundaryCells.Count; index++) {
                int boundaryCell = boundaryCells[index];
                if (boundaryCell < 0 || boundaryCell >= dual.Cells.Length) {
                    continue;
                }

                Vector2 boundaryScreenPoint = HandleUtility.WorldToGUIPoint(ToWorldSpaceEditor(dual.Cells[boundaryCell].Centre));
                bool isHovered = boundaryCell == hoveredBoundaryCell;
                float size = isHovered ? 10f : 4f;
                Color color = isHovered ? Color.cyan : new Color(0.4f, 0.8f, 1f, 0.35f);
                EditorGUI.DrawRect(new Rect(boundaryScreenPoint.x - size / 2, boundaryScreenPoint.y - size / 2, size, size), color);
            }

            for (int index = 0; index < screenPoints.Count; index++) {
                Vector2 screenPoint = screenPoints[index];
                bool isHovered = index == _hoveredPointIndex;
                bool isSelected = State.SelectedAnchorPointFeatureID == GetEditingFeature()?.ID &&
                                  State.SelectedAnchorPointIndex == index;
                bool isAnchored = index < points.Count && points[index].IsAnchored;
                bool isControl = index < points.Count && points[index].IsControl;
                float size = isHovered ? 10f : 6f;
                Color color = isSelected
                    ? new Color(1f, 0.55f, 0.1f)
                    : isHovered
                        ? Color.yellow
                        : isControl
                            ? new Color(0.7f, 1f, 0.35f)
                            : isAnchored
                            ? new Color(0.55f, 0.95f, 1f)
                            : Color.white;
                EditorGUI.DrawRect(new Rect(screenPoint.x - size / 2, screenPoint.y - size / 2, size, size), color);
                GUI.Label(new Rect(screenPoint.x + 8, screenPoint.y - 8, 30, 16), index.ToString(),
                    new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = color } });
            }

            if (_hoveredSegmentIndex >= 0 && mode == ActivePolylineMode.Insert && screenPoints.Count > 1) {
                int nextIndex = (_hoveredSegmentIndex + 1) % screenPoints.Count;
                Vector2 mid = (screenPoints[_hoveredSegmentIndex] + screenPoints[nextIndex]) * 0.5f;
                EditorGUI.DrawRect(new Rect(mid.x - 5, mid.y - 5, 10, 10), new Color(0.3f, 1f, 0.3f));
            }

            Handles.EndGUI();
        }

        void FinalizeEdit(Feature feature) {
            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                return;
            }

            feature.EdgeData?.EnsurePolylinePointData();
            EditorUtility.SetDirty(featuresManager);
            if (!Application.isPlaying && featuresManager.FeaturesDataAsset != null) {
                EditorUtility.SetDirty(featuresManager.FeaturesDataAsset);
            }

            featuresManager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
        }

        void BeginDragUndo(string label) {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(label);
            RecordPolylineUndo(label);
            _dragUndoGroup = Undo.GetCurrentGroup();
        }

        void RecordPolylineUndo(string label) {
            UnityEngine.Object[] targets = GetPolylineUndoTargets();
            if (targets.Length == 0) {
                return;
            }

            Undo.RecordObjects(targets, label);
        }

        UnityEngine.Object[] GetPolylineUndoTargets() {
            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                return Array.Empty<UnityEngine.Object>();
            }

            if (!Application.isPlaying && featuresManager.FeaturesDataAsset != null) {
                return new UnityEngine.Object[] { featuresManager, featuresManager.FeaturesDataAsset };
            }

            return new UnityEngine.Object[] { featuresManager };
        }

        Feature GetEditingFeature() {
            if (string.IsNullOrEmpty(State.EditingPolylineFeatureID)) {
                return null;
            }

            return FeaturesManager.Instance?.FindFeatureById(State.EditingPolylineFeatureID);
        }
    }
}
