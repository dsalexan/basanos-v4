using System;
using System.Collections.Generic;

using Basanos.Interaction.Runtime.Rendering;
using Basanos.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;

using UnityEngine;

using Builder = Basanos.Topology.Runtime.DualSubdividedIcosahedron.Builder;
using Object = UnityEngine.Object;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Interaction.Runtime {
    /// <summary>
    ///     Manages mouse interactions (hover and click) with the planet sphere mesh.
    ///     Works in both play mode (using Input.*) and editor mode (via SceneView hooks).
    /// </summary>
    public class InteractionManager : MonoBehaviour {
        #region Enums
        public enum ModifierKey { None, Shift, Control, Alt }
        #endregion

        #region Editor Scene View Hooks
        #if UNITY_EDITOR
        /// <summary>
        ///     Handles editor scene view input when not in play mode.
        ///     Uses [InitializeOnLoad] to hook into SceneView.duringSceneGui.
        /// </summary>
        [InitializeOnLoad]
        private static class EditorHooks {
            private static InteractionManager _cached;
            private static bool _enabled = true;

            // Tracks whether a paint stroke is in progress (LMB held in PaintBrush mode)
            private static bool _isPainting;
            // Tracks whether an erase stroke is in progress (RMB held in PaintBrush mode)
            private static bool _isErasing;

            static EditorHooks() {
                SceneView.duringSceneGui -= OnSceneGUI;
                SceneView.duringSceneGui += OnSceneGUI;

                // Reset paint/erase state on domain reload
                AssemblyReloadEvents.beforeAssemblyReload += () => { _isPainting = false; _isErasing = false; };
            }

            public static void SetEnabled(bool enabled) {
                _enabled = enabled;
                _isPainting = false;
                _isErasing = false;
                SceneView.RepaintAll();
            }

            public static void ClearCache() {
                _cached = null;
                _isPainting = false;
                _isErasing = false;
            }

            private static void OnSceneGUI(SceneView sceneView) {
                if (Application.isPlaying) return;
                if (!_enabled) return;

                if (_cached == null) _cached = FindFirstObjectByType<InteractionManager>();
                if (_cached == null) return;
                if (_cached.settings == null || _cached.controller == null) return;
                if (!_cached.controller.IsEnabled) return;

                HandleEditorHover();
                HandleEditorClick();
                HandleEditorPaintBrush();
            }

            private static void HandleEditorHover() {
                Event e = Event.current;
                if (e.type != EventType.MouseMove && e.type != EventType.Repaint) return;

                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                _cached.ProcessHover(ray);

                if (e.type == EventType.MouseMove) SceneView.RepaintAll();
            }

            private static void HandleEditorClick() {
                Event e = Event.current;

                // Guard: not in PaintBrush mode (that has its own handler)
                if (_cached.controller.Mode == InteractionController.InteractionMode.PaintBrush) return;
                if (e.type != EventType.MouseDown || e.button != 0 || e.alt || !e.shift) return;

                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                _cached.ProcessClick(ray);
                e.Use();
            }

            private static void HandleEditorPaintBrush() {
                if (_cached.controller.Mode != InteractionController.InteractionMode.PaintBrush) return;
                Event e = Event.current;

                // LMB MouseDown → start paint stroke
                if (e.type == EventType.MouseDown && e.button == 0 && !e.alt) {
                    _isPainting = true;
                    Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                    _cached.ProcessPaintBrush(ray);
                    e.Use();
                    SceneView.RepaintAll();
                    return;
                }

                // RMB MouseDown → start erase stroke
                if (e.type == EventType.MouseDown && e.button == 1 && !e.alt) {
                    _isErasing = true;
                    Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                    _cached.ProcessEraseBrush(ray);
                    e.Use();
                    SceneView.RepaintAll();
                    return;
                }

                // LMB MouseDrag → continue painting
                if (e.type == EventType.MouseDrag && e.button == 0 && _isPainting) {
                    Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                    _cached.ProcessHover(ray);
                    _cached.ProcessPaintBrush(ray);
                    e.Use();
                    SceneView.RepaintAll();
                    return;
                }

                // RMB MouseDrag → continue erasing
                if (e.type == EventType.MouseDrag && e.button == 1 && _isErasing) {
                    Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                    _cached.ProcessHover(ray);
                    _cached.ProcessEraseBrush(ray);
                    e.Use();
                    SceneView.RepaintAll();
                    return;
                }

                // LMB MouseUp → end paint stroke
                if (e.type == EventType.MouseUp && e.button == 0 && _isPainting) {
                    _isPainting = false;
                    e.Use();
                    return;
                }

                // RMB MouseUp → end erase stroke
                if (e.type == EventType.MouseUp && e.button == 1 && _isErasing) {
                    _isErasing = false;
                    e.Use();
                }
            }
        }
        #endif
        #endregion
        #region Inspector Fields
        [Header("References")]
        [Tooltip("Camera used for raycasting. If null, uses Camera.main.")]
        public Camera sceneCamera;

        [Tooltip("Settings asset for interaction configuration.")]
        public InteractionSettings settings;

        [Tooltip("Controller that manages selection state and events.")]
        public InteractionController controller;

        [Header("Sphere")]
        [Tooltip("Transform of the sphere mesh. Used to determine sphere center. If null, assumes origin.")]
        public Transform sphereTransform;

        [Header("Input")]
        [Tooltip("Mouse button for selection (0=Left, 1=Right, 2=Middle).")]
        public int selectionMouseButton;

        [Tooltip("Whether to require modifier key for selection.")]
        public bool requireModifier;

        [Tooltip("Which modifier key is required (if requireModifier is true).")]
        public ModifierKey modifierKey = ModifierKey.Shift;
        #endregion

        #region Events
        /// <summary>
        ///     Fired when a valid sphere position is clicked.
        /// </summary>
        public event Action<Double3> OnSphereClicked;

        /// <summary>
        ///     Fired when a valid plane position is clicked (Mollweide mode).
        /// </summary>
        public event Action<Double3> OnPlaneClicked;

        /// <summary>
        ///     Fired when the hover position changes.
        /// </summary>
        public event Action<Vertex?> OnHoverChanged;
        #endregion

        #region State
        [HideInInspector] public bool hasHover;
        [HideInInspector] public Vertex hoveredVertex;
        [HideInInspector] public Double3 hoveredPosition;

        private Camera _activeCamera;
        private BrushRenderer _brushRenderer;
        #endregion

        #region Unity Lifecycle
        private void Awake() {
            if (settings == null) settings = InteractionSettings.GetInstance();
        }

        private void OnEnable() {
            // Unity can destroy hidden brush renderers on domain reload; force refresh.
            if (_brushRenderer == null || _brushRenderer.gameObject == null) _brushRenderer = null;
        }

        private void Update() {
            // Only process input in play mode - editor input is handled by EditorHooks
            if (!Application.isPlaying) return;

            _activeCamera = sceneCamera != null ? sceneCamera : Camera.main;
            if (_activeCamera == null) return;

            HandleHover(Input.mousePosition);
            HandleClick(Input.mousePosition);
            HandlePaintBrush(Input.mousePosition);
        }

        private void HandlePaintBrush(Vector3 screenPosition) {
            if (controller?.Mode != InteractionController.InteractionMode.PaintBrush) return;
            Ray ray = _activeCamera.ScreenPointToRay(screenPosition);
            if (Input.GetMouseButton(selectionMouseButton))
                ProcessPaintBrush(ray);
            else if (Input.GetMouseButton(1))
                ProcessEraseBrush(ray);
        }

        private void OnDestroy() {
            if (_brushRenderer != null) {
                SafeDestroy(_brushRenderer.gameObject);
                _brushRenderer = null;
            }
        }
        #endregion

        #region Public Methods
        /// <summary>
        ///     Processes hover at the given screen position.
        ///     Can be called from editor scripts for scene view interaction.
        /// </summary>
        public void ProcessHover(Ray ray) {
            if (settings == null || controller == null) return;
            if (!controller.IsEnabled || !controller.IsBrushEnabled) {
                ClearHover();
                return;
            }

            if (TryResolveHitVertex(ray, out Double3 sphericalDirection, out Vertex vertex)) {
                hasHover = true;
                hoveredVertex = vertex;
                hoveredPosition = sphericalDirection;

                controller.SetHoveredVertex(sphericalDirection, hoveredVertex);
                OnHoverChanged?.Invoke(hoveredVertex);

                EnsureBrushRenderer();
                CellRegionSpec spec = settings.BuildSpec(hoveredVertex);
                _brushRenderer.Show(hoveredVertex, spec);

                return;
            }

            ClearHover();
        }

        /// <summary>
        ///     Processes a click at the given ray.
        ///     Can be called from editor scripts for scene view interaction.
        /// </summary>
        public void ProcessClick(Ray ray) {
            if (settings == null || controller == null) return;
            if (!controller.IsEnabled) return;

            if (!VisualizationService.TryRaycastSurface(ray, out VisualizationSurfaceHit hit)) return;
            Double3 sphereSurfacePos = hit.SphericalDirection;

            if (hit.HitProjectedPlane) OnPlaneClicked?.Invoke(sphereSurfacePos);
            else OnSphereClicked?.Invoke(sphereSurfacePos);

            switch (controller.Mode) {
                case InteractionController.InteractionMode.RegionSelection:
                    Vertex? clickedVertex = ResolveVertex(sphereSurfacePos);
                    if (clickedVertex.HasValue) {
                        controller.NotifyVertexClicked(clickedVertex.Value, sphereSurfacePos);

                        hasHover = true;
                        hoveredVertex = clickedVertex.Value;
                        hoveredPosition = sphereSurfacePos;

                        if (controller.IsBrushEnabled) {
                            EnsureBrushRenderer();
                            CellRegionSpec spec = settings.BuildSpec(clickedVertex.Value);
                            _brushRenderer.Show(clickedVertex.Value, spec);
                        }
                    }
                    break;

                case InteractionController.InteractionMode.FeatureSelection:
                    Feature feature = FindTopmostFeatureAtPoint(sphereSurfacePos);
                    if (feature != null) Debug.Log($"[InteractionManager] Feature clicked: {feature.ID} ({feature.Type})");
                    else Debug.Log("[InteractionManager] Feature clicked: (none)");
                    controller.NotifyFeatureClicked(feature, sphereSurfacePos);
                    break;

                case InteractionController.InteractionMode.PolygonPointCapture:
                    if (controller.CaptureTargetPolygons != null) {
                        Double3 capturedPoint = GetClosestPolygonEdgePoint(sphereSurfacePos, controller.CaptureTargetPolygons);
                        Debug.Log($"[InteractionManager] Polygon point captured: {capturedPoint}");
                        controller.NotifyPolygonPointCaptured(capturedPoint);
                    }
                    break;
            }
        }

        /// <summary>
        ///     Processes a paint brush stroke at the given ray.
        ///     Called from EditorHooks during MouseDown/MouseDrag when in PaintBrush mode.
        ///     Raycasts to sphere, finds vertex, builds brush region, fires OnPaintBrushApplied.
        /// </summary>
        public void ProcessPaintBrush(Ray ray) {
            if (settings == null || controller == null) return;
            if (!controller.IsEnabled) return;
            if (controller.Mode != InteractionController.InteractionMode.PaintBrush) return;

            if (!TryResolveHitVertex(ray, out Double3 sphereSurfacePos, out Vertex vertex)) return;

            controller.SetHoveredVertex(sphereSurfacePos, vertex);

            CellRegionSpec spec = settings.BuildSpec(vertex);
            Dual topology = Builder.GetOrBuild(settings.GetResolution());
            HashSet<int> cells = spec.BuildRegion(topology);
            if (cells != null && cells.Count > 0)
                controller.NotifyPaintBrushApplied(new HashSet<int>(cells));

            if (controller.IsBrushEnabled) {
                EnsureBrushRenderer();
                _brushRenderer.Show(vertex, spec);
            }
        }

        /// <summary>
        ///     Processes an erase brush stroke at the given ray (RMB in PaintBrush mode).
        ///     Identical to ProcessPaintBrush but fires OnEraseBrushApplied instead.
        /// </summary>
        public void ProcessEraseBrush(Ray ray) {
            if (settings == null || controller == null) return;
            if (!controller.IsEnabled) return;
            if (controller.Mode != InteractionController.InteractionMode.PaintBrush) return;

            if (!TryResolveHitVertex(ray, out Double3 sphereSurfacePos, out Vertex vertex)) return;

            controller.SetHoveredVertex(sphereSurfacePos, vertex);

            CellRegionSpec spec = settings.BuildSpec(vertex);
            Dual topology = Builder.GetOrBuild(settings.GetResolution());
            HashSet<int> cells = spec.BuildRegion(topology);
            if (cells != null && cells.Count > 0)
                controller.NotifyEraseBrushApplied(new HashSet<int>(cells));

            if (controller.IsBrushEnabled) {
                EnsureBrushRenderer();
                _brushRenderer.Show(vertex, spec);
            }
        }

        /// <summary>
        ///     Clears the current hover state.
        /// </summary>
        public void ClearHover() {
            if (!hasHover) return;

            hasHover = false;
            OnHoverChanged?.Invoke(null);

            if (_brushRenderer != null) {
                if (_brushRenderer.gameObject == null) _brushRenderer = null;
                else _brushRenderer.Hide();
            }
        }

        /// <summary>
        ///     Shows the brush preview for the given hover.
        /// </summary>
        public void ShowBrushPreview(Vertex centerVertex, CellRegionSpec spec) {
            if (settings == null) return;
            EnsureBrushRenderer();
            _brushRenderer.Show(centerVertex, spec);
        }

        /// <summary>
        ///     Hides the brush preview.
        /// </summary>
        public void HideBrushPreview() {
            if (_brushRenderer != null) {
                if (_brushRenderer.gameObject == null) _brushRenderer = null;
                else _brushRenderer.Hide();
            }
        }
        #endregion

        #region Private Methods
        /// <summary>
        ///     Handles hover detection in play mode.
        /// </summary>
        private void HandleHover(Vector3 screenPosition) {
            Ray ray = _activeCamera.ScreenPointToRay(screenPosition);
            ProcessHover(ray);
        }

        /// <summary>
        ///     Handles click detection in play mode.
        /// </summary>
        private void HandleClick(Vector3 screenPosition) {
            if (!Input.GetMouseButtonDown(selectionMouseButton)) return;
            if (requireModifier && !IsModifierPressed()) return;

            Ray ray = _activeCamera.ScreenPointToRay(screenPosition);
            ProcessClick(ray);
        }

        /// <summary>
        ///     Checks if the required modifier key is pressed.
        /// </summary>
        private bool IsModifierPressed() {
            return modifierKey switch {
                ModifierKey.Shift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                ModifierKey.Control => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl),
                ModifierKey.Alt => Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt),
                _ => true
            };
        }

        /// <summary>
        ///     Creates the brush renderer if it doesn't exist.
        /// </summary>
        private bool TryResolveHitVertex(Ray ray, out Double3 sphericalDirection, out Vertex vertex) {
            if (!VisualizationService.TryRaycastSurface(ray, out VisualizationSurfaceHit hit)) {
                sphericalDirection = Double3.zero;
                vertex = default;
                return false;
            }

            sphericalDirection = hit.SphericalDirection;
            Vertex? resolvedVertex = ResolveVertex(sphericalDirection);
            if (!resolvedVertex.HasValue) {
                vertex = default;
                return false;
            }

            vertex = resolvedVertex.Value;
            return true;
        }

        private Vertex? ResolveVertex(Double3 sphericalDirection) {
            Dual topology = Builder.GetOrBuild(settings.GetResolution());
            var geographic = Sphere.ToGeographic(sphericalDirection.normalized);
            return ProjectedTopology.GeographicToVertex(topology.Primal, geographic.latitude, geographic.longitude);
        }

        private void EnsureBrushRenderer() {
            if (_brushRenderer != null) {
                if (_brushRenderer.gameObject == null) _brushRenderer = null;
                else return;
            }

            GameObject go = new("BrushRenderer");
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(transform);

            _brushRenderer = go.AddComponent<BrushRenderer>();
            _brushRenderer.interactionSettings = settings;
        }

        /// <summary>
        ///     Destroys a Unity object using the appropriate method for the current context.
        /// </summary>
        private static void SafeDestroy(Object obj) {
            if (obj == null) return;
            #if UNITY_EDITOR
            if (!Application.isPlaying) {
                DestroyImmediate(obj);
                return;
            }
            #endif
            Destroy(obj);
        }

        /// <summary>
        ///     Finds the topmost feature at the given point, based on layer order.
        ///     Uses direct spherical polygon containment check instead of cell-based approach.
        /// </summary>
        private Feature FindTopmostFeatureAtPoint(Double3 point) {
            FeaturesManager featuresManager = FindFirstObjectByType<FeaturesManager>();
            if (featuresManager == null) return null;

            Double3 normalizedPoint = point.normalized;

            // Iterate features in layer order (first = topmost)
            foreach (Feature feature in featuresManager.GetFeaturesInLayerOrder()) {
                if (!feature.HasGeometry) continue;
                if (feature.SphericalPolygons == null || feature.SphericalPolygons.Count == 0) continue;

                // Check if point is inside any of this feature's polygons
                foreach (List<Double3> polygon in feature.SphericalPolygons) {
                    if (Double3.IsInsideSphericalPolygon(normalizedPoint, polygon)) {
                        return feature;
                    }
                }
            }

            return null;
        }

        /// <summary>
        ///     Finds the closest point on polygon edges to the given point.
        ///     Returns a point ON the polygon edges (great-circle arcs), not vertices only.
        /// </summary>
        private Double3 GetClosestPolygonEdgePoint(Double3 point, List<List<Double3>> polygons) {
            Double3 closest = point;
            double minDist = double.MaxValue;

            foreach (List<Double3> polygon in polygons) {
                if (polygon == null || polygon.Count < 2) continue;

                for (int i = 0; i < polygon.Count; i++) {
                    Double3 a = polygon[i];
                    Double3 b = polygon[(i + 1) % polygon.Count];

                    Double3 candidate = ClosestPointOnGreatCircleArc(point, a, b);
                    double dist = Double3.Angle(point, candidate);

                    if (dist < minDist) {
                        minDist = dist;
                        closest = candidate;
                    }
                }
            }

            return closest.normalized;
        }

        /// <summary>
        ///     Finds the closest point on a great-circle arc from A to B.
        /// </summary>
        private Double3 ClosestPointOnGreatCircleArc(Double3 point, Double3 a, Double3 b) {
            // Normalize inputs
            point = point.normalized;
            a = a.normalized;
            b = b.normalized;

            // Get the normal of the great circle containing A and B
            Double3 arcNormal = Double3.Cross(a, b);
            if (arcNormal.sqrMagnitude < Double3.kEpsilon) {
                // A and B are the same or antipodal - return closest endpoint
                return Double3.Dot(point, a) > Double3.Dot(point, b) ? a : b;
            }
            arcNormal = arcNormal.normalized;

            // Project point onto the great circle plane
            Double3 projected = point - (arcNormal * Double3.Dot(point, arcNormal));
            if (projected.sqrMagnitude < Double3.kEpsilon) {
                // Point is at a pole of the great circle - return closest endpoint
                return Double3.Dot(point, a) > Double3.Dot(point, b) ? a : b;
            }
            projected = projected.normalized;

            // Check if projected point is within the arc
            // The point is in the arc if it's on the same side of both endpoints
            Double3 crossA = Double3.Cross(a, projected);
            Double3 crossB = Double3.Cross(projected, b);
            Double3 crossAB = Double3.Cross(a, b);

            bool withinArc = Double3.Dot(crossA, crossAB) >= 0 && Double3.Dot(crossB, crossAB) >= 0;

            if (withinArc) {
                return projected;
            }

            // Point is outside the arc - return closest endpoint
            double distA = Double3.Angle(point, a);
            double distB = Double3.Angle(point, b);
            return distA < distB ? a : b;
        }
        #endregion
    }
}
