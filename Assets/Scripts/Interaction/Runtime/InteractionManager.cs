using System;
using System.Collections.Generic;
using Basanos.Interaction.Runtime.Rendering;
using Basanos.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Icosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using Basanos.Utilities.Spherical;
using Unity.Mathematics;
using UnityEngine;
using Builder = Basanos.Topology.Runtime.SubdividedIcosahedron.Builder;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Interaction.Runtime {
    /// <summary>
    /// Manages mouse interactions (hover and click) with the planet sphere mesh.
    /// Works in both play mode (using Input.*) and editor mode (via SceneView hooks).
    /// </summary>
    public class InteractionManager : MonoBehaviour {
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
        public int selectionMouseButton = 0;
        
        [Tooltip("Whether to require modifier key for selection.")]
        public bool requireModifier = false;
        
        [Tooltip("Which modifier key is required (if requireModifier is true).")]
        public ModifierKey modifierKey = ModifierKey.Shift;

        #endregion

        #region Enums

        public enum ModifierKey { None, Shift, Control, Alt }

        #endregion

        #region Events

        /// <summary>
        /// Fired when a valid sphere position is clicked.
        /// </summary>
        public event Action<Double3> OnSphereClicked;
        
        /// <summary>
        /// Fired when a valid plane position is clicked (Mollweide mode).
        /// </summary>
        public event Action<Double3> OnPlaneClicked;
        
        /// <summary>
        /// Fired when the hover position changes.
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
        /// Processes hover at the given screen position.
        /// Can be called from editor scripts for scene view interaction.
        /// </summary>
        public void ProcessHover(Ray ray) {
            if (settings == null || controller == null) return;
            if (!controller.IsEnabled || !controller.IsBrushEnabled) {
                ClearHover();
                return;
            }

            if (SphereProjection.RaycastToSurface(settings.ProjectionType, settings.GetRadius(), ray, out Double3 sphereSurfacePos)) {
                var topology = Builder.GetOrBuild(settings.GetResolution()); // primal vertex is dual's cell centre
                Vertex? vertex = ProjectedTopology.ProjectedPositionToVertex(topology, settings.ProjectionType, settings.GetRadius(), sphereSurfacePos);
                
                if (vertex.HasValue) {
                    hasHover = true;
                    hoveredVertex = vertex.Value;
                    hoveredPosition = sphereSurfacePos;
                
                    controller.SetHoveredVertex(sphereSurfacePos, hoveredVertex, true);
                    OnHoverChanged?.Invoke(hoveredVertex);
                
                    EnsureBrushRenderer();
                    var spec = settings.BuildSpec(hoveredVertex);
                    _brushRenderer.Show(hoveredVertex, spec);

                    return;
                }
            }
            
            ClearHover();
        }

        /// <summary>
        /// Processes a click at the given ray.
        /// Can be called from editor scripts for scene view interaction.
        /// </summary>
        public void ProcessClick(Ray ray) {
            if (settings == null || controller == null) return;
            if (!controller.IsEnabled) return;

            // First, get sphere surface position (needed for all modes)
            if (!SphereProjection.RaycastToSurface(settings.ProjectionType, settings.GetRadius(), ray, out Double3 sphereSurfacePos)) return;
            
            // Fire generic click events based on projection type
            if (settings.ProjectionType == SphereProjectionType.Mollweide) OnPlaneClicked?.Invoke(sphereSurfacePos);
            else OnSphereClicked?.Invoke(sphereSurfacePos);
            
            // Handle based on current mode
            switch (controller.Mode) {
                case InteractionController.InteractionMode.RegionSelection:
                    // Only RegionSelection needs the vertex
                    var topology = Builder.GetOrBuild(settings.GetResolution()); // primal vertex is dual's cell centre
                    Vertex? clickedVertex = ProjectedTopology.ProjectedPositionToVertex(topology, settings.ProjectionType, settings.GetRadius(), sphereSurfacePos);
                    
                    if (clickedVertex.HasValue) {
                        controller.NotifyVertexClicked(clickedVertex.Value, sphereSurfacePos);
                        
                        // Sync local hover state
                        hasHover = true;
                        hoveredVertex = clickedVertex.Value;
                        hoveredPosition = sphereSurfacePos;
                        
                        // Update brush if enabled
                        if (controller.IsBrushEnabled) {
                            EnsureBrushRenderer();
                            var spec = settings.BuildSpec(clickedVertex.Value);
                            _brushRenderer.Show(clickedVertex.Value, spec);
                        }
                    }
                    break;
                    
                case InteractionController.InteractionMode.FeatureSelection:
                    var feature = FindTopmostFeatureAtPoint(sphereSurfacePos);
                    if (feature != null) Debug.Log($"[InteractionManager] Feature clicked: {feature.ID} ({feature.Type})");
                    else Debug.Log("[InteractionManager] Feature clicked: (none)");
                    controller.NotifyFeatureClicked(feature, sphereSurfacePos);
                    break;
                    
                case InteractionController.InteractionMode.PolygonPointCapture:
                    if (controller.CaptureTargetPolygons != null) {
                        var capturedPoint = GetClosestPolygonEdgePoint(sphereSurfacePos, controller.CaptureTargetPolygons);
                        Debug.Log($"[InteractionManager] Polygon point captured: {capturedPoint}");
                        controller.NotifyPolygonPointCaptured(capturedPoint);
                    }
                    break;
            }
        }

        /// <summary>
        /// Clears the current hover state.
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
        /// Shows the brush preview for the given hover.
        /// </summary>
        public void ShowBrushPreview(Vertex centerVertex, CellRegionSpec spec) {
            if (settings == null) return;
            EnsureBrushRenderer();
            _brushRenderer.Show(centerVertex, spec);
        }

        /// <summary>
        /// Hides the brush preview.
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
        /// Handles hover detection in play mode.
        /// </summary>
        private void HandleHover(Vector3 screenPosition) {
            Ray ray = _activeCamera.ScreenPointToRay(screenPosition);
            ProcessHover(ray);
        }

        /// <summary>
        /// Handles click detection in play mode.
        /// </summary>
        private void HandleClick(Vector3 screenPosition) {
            if (!Input.GetMouseButtonDown(selectionMouseButton)) return;
            if (requireModifier && !IsModifierPressed()) return;
            
            Ray ray = _activeCamera.ScreenPointToRay(screenPosition);
            ProcessClick(ray);
        }

        /// <summary>
        /// Checks if the required modifier key is pressed.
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
        /// Creates the brush renderer if it doesn't exist.
        /// </summary>
        private void EnsureBrushRenderer() {
            if (_brushRenderer != null) {
                if (_brushRenderer.gameObject == null) _brushRenderer = null;
                else return;
            }
            
            var go = new GameObject("BrushRenderer");
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetParent(transform);
            
            _brushRenderer = go.AddComponent<BrushRenderer>();
            _brushRenderer.interactionSettings = settings;
        }

        /// <summary>
        /// Destroys a Unity object using the appropriate method for the current context.
        /// </summary>
        private static void SafeDestroy(UnityEngine.Object obj) {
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
        /// Finds the topmost feature at the given point, based on layer order.
        /// Uses direct spherical polygon containment check instead of cell-based approach.
        /// </summary>
        private Feature FindTopmostFeatureAtPoint(Double3 point) {
            var featuresManager = FindFirstObjectByType<FeaturesManager>();
            if (featuresManager == null) return null;
            
            var normalizedPoint = point.normalized;
            
            // Iterate features in layer order (first = topmost)
            foreach (var feature in featuresManager.GetFeaturesInLayerOrder()) {
                if (!feature.HasGeometry) continue;
                if (feature.SphericalPolygons == null || feature.SphericalPolygons.Count == 0) continue;
                
                // Check if point is inside any of this feature's polygons
                foreach (var polygon in feature.SphericalPolygons) {
                    if (Double3.IsInsideSphericalPolygon(normalizedPoint, polygon)) {
                        return feature;
                    }
                }
            }
            
            return null;
        }
        
        /// <summary>
        /// Finds the closest point on polygon edges to the given point.
        /// Returns a point ON the polygon edges (great-circle arcs), not vertices only.
        /// </summary>
        private Double3 GetClosestPolygonEdgePoint(Double3 point, List<List<Double3>> polygons) {
            Double3 closest = point;
            double minDist = double.MaxValue;
            
            foreach (var polygon in polygons) {
                if (polygon == null || polygon.Count < 2) continue;
                
                for (int i = 0; i < polygon.Count; i++) {
                    var a = polygon[i];
                    var b = polygon[(i + 1) % polygon.Count];
                    
                    var candidate = ClosestPointOnGreatCircleArc(point, a, b);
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
        /// Finds the closest point on a great-circle arc from A to B.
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
            Double3 projected = point - arcNormal * Double3.Dot(point, arcNormal);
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

        #region Editor Scene View Hooks
#if UNITY_EDITOR
        /// <summary>
        /// Handles editor scene view input when not in play mode.
        /// Uses [InitializeOnLoad] to hook into SceneView.duringSceneGui.
        /// </summary>
        [InitializeOnLoad]
        private static class EditorHooks {
            private static InteractionManager _cached;
            private static bool _enabled = true;

            static EditorHooks() {
                SceneView.duringSceneGui -= OnSceneGUI;
                SceneView.duringSceneGui += OnSceneGUI;
            }

            public static void SetEnabled(bool enabled) {
                _enabled = enabled;
                SceneView.RepaintAll();
            }

            public static void ClearCache() => _cached = null;

            private static void OnSceneGUI(SceneView sceneView) {
                if (Application.isPlaying) return;
                if (!_enabled) return;

                if (_cached == null) _cached = FindFirstObjectByType<InteractionManager>();
                if (_cached == null) return;
                if (_cached.settings == null || _cached.controller == null) return;
                if (!_cached.controller.IsEnabled) return;

                HandleEditorHover();
                HandleEditorClick();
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
                if (e.type != EventType.MouseDown || e.button != 0 || e.alt || !e.shift) return;

                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                _cached.ProcessClick(ray);
                e.Use();
            }
        }
#endif
        #endregion
    }
}
