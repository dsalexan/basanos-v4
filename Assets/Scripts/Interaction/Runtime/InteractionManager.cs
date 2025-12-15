using System;
using Basanos.Interaction.Runtime.Rendering;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Icosahedron;
using Basanos.Topology.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Spherical;
using Unity.Mathematics;
using UnityEngine;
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

            Vertex? vertex = RaycastToVertex(ray);
            
            if (vertex.HasValue) {
                hasHover = true;
                hoveredVertex = vertex.Value;
                
                controller.SetHoveredVertex(hoveredVertex, true);
                OnHoverChanged?.Invoke(hoveredVertex);
                
                EnsureBrushRenderer();
                var spec = settings.BuildSpec(hoveredVertex);
                _brushRenderer.Show(hoveredVertex, spec);
            } else {
                ClearHover();
            }
        }

        /// <summary>
        /// Processes a click at the given ray.
        /// Can be called from editor scripts for scene view interaction.
        /// </summary>
        public void ProcessClick(Ray ray) {
            if (settings == null || controller == null) return;
            if (!controller.IsEnabled) return;

            float radius = settings.GetRadius();
            Vertex? clickedVertex = RaycastToVertex(ray);

            Double3 center = sphereTransform != null ? (Double3)sphereTransform.position : Double3.zero;

            if (settings.ProjectionType == SphereProjectionType.Mollweide) {
                if (Double3.RayPlaneIntersection(ray, center, Double3.forward, out Double3 planeHitPoint)) {
                    Double3 localHit = planeHitPoint - center;
                    
                    // Check if point is inside the Mollweide ellipse boundary
                    const double semiMajor = 2.8284271247461903; // 2√2
                    const double semiMinor = 1.4142135623730951; // √2
                    double nx = localHit.x / (semiMajor * radius);
                    double ny = localHit.y / (semiMinor * radius);
                    if (nx * nx + ny * ny <= 1.0) {
                        OnPlaneClicked?.Invoke(planeHitPoint);
                        if (clickedVertex.HasValue) ApplySelectionFromClick(clickedVertex.Value);
                    }
                }
            } else {
                if (Double3.RaySphereIntersection(ray, center, radius, out Double3 hitPoint)) {
                    hoveredPosition = hitPoint;
                    OnSphereClicked?.Invoke(hitPoint);
                    if (clickedVertex.HasValue) ApplySelectionFromClick(clickedVertex.Value);
                }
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
        /// Raycasts to find the vertex under the given ray.
        /// </summary>
        private Vertex? RaycastToVertex(Ray ray) {
            Double3 center = sphereTransform != null ? (Double3)sphereTransform.position : Double3.zero;
            float radius = settings.GetRadius();
            
            if (settings.ProjectionType == SphereProjectionType.Mollweide) {
                if (Double3.RayPlaneIntersection(ray, center, Double3.forward, out Double3 planeHitPoint)) {
                    Double3 localHit = planeHitPoint - center;
                    
                    // Check if point is inside the Mollweide ellipse boundary
                    // Ellipse: semi-major axis = 2√2, semi-minor axis = √2
                    const double semiMajor = 2.8284271247461903; // 2√2
                    const double semiMinor = 1.4142135623730951; // √2
                    double nx = localHit.x / (semiMajor * radius);
                    double ny = localHit.y / (semiMinor * radius);
                    if (nx * nx + ny * ny > 1.0) return null;
                    
                    return UnprojectMollweideToVertex(localHit);
                }
            } else {
                if (Double3.RaySphereIntersection(ray, center, radius, out Double3 hitPoint)) {
                    hoveredPosition = hitPoint;
                    return WorldPositionToVertex(hitPoint, center);
                }
            }
            
            return null;
        }

        /// <summary>
        /// Converts a world position on the sphere to a vertex.
        /// </summary>
        private Vertex? WorldPositionToVertex(Double3 worldPos, Double3 center) {
            try {
                Double3 direction = (worldPos - center).normalized;
                var geographic = Sphere.ToGeographic(direction);
                return LatLonToVertex(geographic.latitude, geographic.longitude);
            } catch (Exception e) {
                Debug.LogWarning($"[InteractionManager] Failed to convert position to vertex: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Converts lat/lon to a vertex at the current resolution.
        /// </summary>
        private Vertex? LatLonToVertex(double lat, double lon) {
            try {
                int resolution = settings.GetResolution();
                var primal = Basanos.Topology.SubdividedIcosahedron.Builder.GetOrBuild(resolution);
                Double3 direction = Sphere.FromGeographic(lat, lon);
                
                Face face = Basanos.Topology.Icosahedron.Icosahedron.PickFace(direction);
                var barycentric = face.ToBarycentric(direction);
                
                int frequency = 1 << resolution;
                double uf = barycentric.x * frequency;
                double vf = barycentric.y * frequency;
                
                int i = (int)Math.Round(uf);
                int j = (int)Math.Round(vf);
                
                var vertex = new Vertex(resolution, face.ID, new int2(i, j));
                return vertex.GetSafe();
            } catch (Exception e) {
                Debug.LogWarning($"[InteractionManager] Failed to convert lat/lon to vertex: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Converts a Mollweide plane position to a vertex.
        /// </summary>
        private Vertex? UnprojectMollweideToVertex(Double3 planePosition) {
            var direction = Mollweide.UnprojectScaled(planePosition.x, planePosition.y, settings.GetRadius());
            if (!direction.HasValue) return null;
            
            var geographic = Sphere.ToGeographic(direction.Value);
            return LatLonToVertex(geographic.latitude, geographic.longitude);
        }

        /// <summary>
        /// Commits the currently hovered vertex as the selected vertex.
        /// </summary>
        private void CommitHoveredSelection() {
            if (!hasHover || controller == null) return;
            controller.SetSelectedVertex(hoveredVertex, true);
        }

        /// <summary>
        /// Applies selection from a clicked vertex and keeps hover/brush in sync.
        /// </summary>
        private void ApplySelectionFromClick(Vertex vertex) {
            controller.SetSelectedVertex(vertex, true);

            hasHover = true;
            hoveredVertex = vertex;
            controller.SetHoveredVertex(vertex, true);

            if (controller.IsBrushEnabled) {
                EnsureBrushRenderer();
                var spec = settings.BuildSpec(vertex);
                _brushRenderer.Show(vertex, spec);
            }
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
