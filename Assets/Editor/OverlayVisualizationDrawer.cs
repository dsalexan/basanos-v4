using UnityEditor;
using UnityEngine;
using Basanos.Runtime.Planet;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;

namespace Basanos.Editor {
    /// <summary>
    /// Scene view overlay drawer for geographic overlays (Equator, Antimeridian).
    /// Integrated with Overlay Visualization window.
    /// </summary>
    [InitializeOnLoad]
    public static class OverlayVisualizationDrawer {
        #region Fields
        const string SETTINGS_PATH = "Assets/Settings/PlanetSettings.asset";
        static PlanetSettings _cachedSettings;
        #endregion

        #region Lifecycle
        static OverlayVisualizationDrawer() {
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.projectChanged += OnProjectChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
        }

        static void OnProjectChanged() {
            _cachedSettings = null;
        }

        static void OnPlayModeStateChanged(PlayModeStateChange state) {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode) {
                MollweideLineRendererManager.Cleanup();
            }
        }

        static void OnBeforeAssemblyReload() {
            MollweideLineRendererManager.Cleanup();
        }
        #endregion

        /// <summary>
        /// Scene GUI callback for drawing geographic overlays.
        /// </summary>
        static void OnSceneGUI(SceneView sceneView) {
            if (!OverlayVisualizationState.IsAnyOverlayEnabled) return;
            if (Event.current.type != EventType.Repaint) return;

            var settings = GetSettings();
            DrawOverlays(settings);
        }

        /// <summary>
        /// Draws all enabled overlays based on current state.
        /// </summary>
        static void DrawOverlays(PlanetSettings settings) {
            try {
                float radius = settings.GetRadius();
                var projectionType = OverlayVisualizationState.ProjectionType;
                
                if (projectionType == SphereProjectionType.Orthographic3D) {
                    // Hide Mollweide LineRenderers when in Orthographic3D mode
                    MollweideLineRendererManager.HideAll();
                    
                    if (OverlayVisualizationState.EquatorEnabled) {
                        Handles.color = Color.cyan;
                        Handles.DrawWireDisc(Vector3.zero, Vector3.up, radius);
                    }
                
                    if (OverlayVisualizationState.PrimeMeridianEnabled) {
                        Handles.color = Color.blue;
                        // Prime meridian at 0° longitude (opposite of antimeridian)
                        Handles.DrawWireArc(Vector3.zero, Vector3.right, Vector3.up, -180, radius);
                    }

                    if (OverlayVisualizationState.AntimeridianEnabled) {
                        Handles.color = Color.red;
                        Handles.DrawWireArc(Vector3.zero, Vector3.left, Vector3.up, -180, radius);
                    }

                    if (OverlayVisualizationState.Meridians45Enabled) {
                        Handles.color = Color.yellow;
                        // East: +45° - rotate axis by 45° around Y
                        Vector3 axis45East = Quaternion.Euler(0, 45, 0) * Vector3.left;
                        Handles.DrawWireArc(Vector3.zero, axis45East, Vector3.up, -180, radius);
                        // West: -45° - rotate axis by -45° around Y
                        Vector3 axis45West = Quaternion.Euler(0, -45, 0) * Vector3.left;
                        Handles.DrawWireArc(Vector3.zero, axis45West, Vector3.up, -180, radius);
                    }

                    if (OverlayVisualizationState.Meridians90Enabled) {
                        Handles.color = Color.magenta;
                        // East/West: ±90° - perpendicular to antimeridian (forward/back)
                        Handles.DrawWireArc(Vector3.zero, Vector3.forward, Vector3.up, -180, radius);
                        Handles.DrawWireArc(Vector3.zero, Vector3.back, Vector3.up, -180, radius);
                    }

                    if (OverlayVisualizationState.Meridians135Enabled) {
                        Handles.color = Color.green;
                        // East: +135° - rotate axis by 135° around Y
                        Vector3 axis135East = Quaternion.Euler(0, 135, 0) * Vector3.left;
                        Handles.DrawWireArc(Vector3.zero, axis135East, Vector3.up, -180, radius);
                        // West: -135° - rotate axis by -135° around Y
                        Vector3 axis135West = Quaternion.Euler(0, -135, 0) * Vector3.left;
                        Handles.DrawWireArc(Vector3.zero, axis135West, Vector3.up, -180, radius);
                    }
                } else if (projectionType == SphereProjectionType.Mollweide) {
                    float centralMeridianOffset = settings.CentralMeridianOffset;
                    MollweideLineRendererManager.UpdateLineRenderers(radius, centralMeridianOffset);
                }
            } catch (System.Exception ex) {
                Debug.LogWarning($"Overlay Visualization error: {ex.Message}");
            }
        }

        /// <summary>
        /// Calculates Mollweide projection points for a meridian line.
        /// </summary>
        static Vector3[] CalculateMollweideMeridianPoints(float longitudeDegrees, float radius, float centralMeridianOffset) {
            int segments = 64;
            Vector3[] points = new Vector3[segments + 1];
            
            // Apply central meridian offset BEFORE projection
            float adjustedLon = longitudeDegrees - centralMeridianOffset;
            // Normalize to -180 to 180 range
            while (adjustedLon > 180f) adjustedLon -= 360f;
            while (adjustedLon < -180f) adjustedLon += 360f;
            
            for (int i = 0; i <= segments; i++) {
                float t = i / (float)segments;
                float lat = Mathf.Lerp(-90f, 90f, t);
                
                // Convert lat/lon to Mollweide coordinates
                float latRad = lat * Mathf.Deg2Rad;
                float lonRad = adjustedLon * Mathf.Deg2Rad;
                
                // Mollweide projection formulas
                float theta = latRad;
                // Newton-Raphson iteration to find theta
                for (int iter = 0; iter < 10; iter++) {
                    float sinTheta = Mathf.Sin(theta);
                    float cosTheta = Mathf.Cos(theta);
                    float numerator = 2f * theta + Mathf.Sin(2f * theta) - Mathf.PI * Mathf.Sin(latRad);
                    float denominator = 2f + 2f * cosTheta * cosTheta;
                    theta -= numerator / denominator;
                }
                
                float x = (2f * Mathf.Sqrt(2f) / Mathf.PI) * lonRad * Mathf.Cos(theta) * radius;
                float y = Mathf.Sqrt(2f) * Mathf.Sin(theta) * radius;
                
                points[i] = new Vector3(x, y, 0);
            }
            
            return points;
        }

        /// <summary>
        /// Calculates straight line points for prime meridian or antimeridian in Mollweide projection.
        /// </summary>
        static Vector3[] CalculateMollweideStraightLine(float longitudeDegrees, float radius, float centralMeridianOffset) {
            // Apply central meridian offset BEFORE projection
            float adjustedLon = longitudeDegrees - centralMeridianOffset;
            // Normalize to -180 to 180 range
            while (adjustedLon > 180f) adjustedLon -= 360f;
            while (adjustedLon < -180f) adjustedLon += 360f;

            float mollweideWidth = 2.828f * radius; // 2*sqrt(2)
            float mollweideHeight = 1.414f * radius; // sqrt(2)

            // Check if this is at 0° (prime meridian - center vertical line) or ±180° (antimeridian - edge vertical lines)
            if (Mathf.Abs(adjustedLon) < 0.01f) {
                // Prime meridian at center
                return new Vector3[] {
                    new Vector3(0, -mollweideHeight, 0),
                    new Vector3(0, mollweideHeight, 0)
                };
            } else if (Mathf.Abs(Mathf.Abs(adjustedLon) - 180f) < 0.01f) {
                // Antimeridian at edges
                float xPos = adjustedLon > 0 ? mollweideWidth : -mollweideWidth;
                return new Vector3[] {
                    new Vector3(xPos, -mollweideHeight, 0),
                    new Vector3(xPos, mollweideHeight, 0)
                };
            }

            // Not a straight line, return null to indicate curved line should be used
            return null;
        }

        /// <summary>
        /// Manages LineRenderer components for Mollweide projection overlays.
        /// </summary>
        static class MollweideLineRendererManager {
            static GameObject _containerObject;
            static Dictionary<string, LineRenderer> _lineRenderers = new Dictionary<string, LineRenderer>();

            /// <summary>
            /// Updates all line renderers based on current state and radius.
            /// </summary>
            public static void UpdateLineRenderers(float radius, float centralMeridianOffset) {
                float lineWidth = 5f; // Mathf.Max(0.1f, radius * 0.002f);
                float mollweideWidth = 2.828f * radius; // 2*sqrt(2)

                // Get camera offset to avoid z-fighting
                Camera sceneCamera = SceneView.lastActiveSceneView?.camera;
                Vector3 cameraOffset = sceneCamera != null ? -sceneCamera.transform.forward * 0.5f : Vector3.zero;

                // Equator (always straight horizontal line)
                UpdateLine("Equator", OverlayVisualizationState.EquatorEnabled, Color.cyan, lineWidth, 
                    ApplyOffset(new Vector3[] {
                        new Vector3(-mollweideWidth, 0, 0),
                        new Vector3(mollweideWidth, 0, 0)
                    }, cameraOffset));

                // Antimeridian (±180°)
                // Prime Meridian (0°)
                UpdateMeridianLine("PrimeMeridian", OverlayVisualizationState.PrimeMeridianEnabled, Color.blue, lineWidth, 0f, radius, centralMeridianOffset, cameraOffset);

                // Antimeridian (±180°)
                UpdateMeridianLine("Antimeridian_Left", OverlayVisualizationState.AntimeridianEnabled, Color.red, lineWidth, -180f, radius, centralMeridianOffset, cameraOffset);
                UpdateMeridianLine("Antimeridian_Right", OverlayVisualizationState.AntimeridianEnabled, Color.red, lineWidth, 180f, radius, centralMeridianOffset, cameraOffset);

                // 45° Meridians
                UpdateMeridianLine("Meridian_45E", OverlayVisualizationState.Meridians45Enabled, Color.yellow, lineWidth, 45f, radius, centralMeridianOffset, cameraOffset);
                UpdateMeridianLine("Meridian_45W", OverlayVisualizationState.Meridians45Enabled, Color.yellow, lineWidth, -45f, radius, centralMeridianOffset, cameraOffset);

                // 90° Meridians
                UpdateMeridianLine("Meridian_90E", OverlayVisualizationState.Meridians90Enabled, Color.magenta, lineWidth, 90f, radius, centralMeridianOffset, cameraOffset);
                UpdateMeridianLine("Meridian_90W", OverlayVisualizationState.Meridians90Enabled, Color.magenta, lineWidth, -90f, radius, centralMeridianOffset, cameraOffset);

                // 135° Meridians
                UpdateMeridianLine("Meridian_135E", OverlayVisualizationState.Meridians135Enabled, Color.green, lineWidth, 135f, radius, centralMeridianOffset, cameraOffset);
                UpdateMeridianLine("Meridian_135W", OverlayVisualizationState.Meridians135Enabled, Color.green, lineWidth, -135f, radius, centralMeridianOffset, cameraOffset);
            }

            static void UpdateMeridianLine(string name, bool enabled, Color color, float lineWidth, float longitude, float radius, float centralMeridianOffset, Vector3 cameraOffset) {
                if (!enabled) {
                    if (_lineRenderers.TryGetValue(name, out var existingRenderer)) {
                        existingRenderer.enabled = false;
                    }
                    return;
                }

                // Try to get straight line first (for prime meridian and antimeridian)
                Vector3[] points = CalculateMollweideStraightLine(longitude, radius, centralMeridianOffset);
                
                // If not a straight line, calculate curved meridian
                if (points == null) {
                    points = CalculateMollweideMeridianPoints(longitude, radius, centralMeridianOffset);
                }

                // Apply camera offset
                points = ApplyOffset(points, cameraOffset);

                UpdateLine(name, enabled, color, lineWidth, points);
            }

            static Vector3[] ApplyOffset(Vector3[] points, Vector3 offset) {
                Vector3[] offsetPoints = new Vector3[points.Length];
                for (int i = 0; i < points.Length; i++) {
                    offsetPoints[i] = points[i] + offset;
                }
                return offsetPoints;
            }

            static void UpdateLine(string name, bool enabled, Color color, float width, Vector3[] points) {
                if (!enabled) {
                    if (_lineRenderers.TryGetValue(name, out var existingRenderer)) {
                        existingRenderer.enabled = false;
                    }
                    return;
                }

                LineRenderer lineRenderer = GetOrCreateLineRenderer(name, color);
                lineRenderer.enabled = true;
                lineRenderer.startWidth = width;
                lineRenderer.endWidth = width;
                lineRenderer.positionCount = points.Length;
                lineRenderer.SetPositions(points);
            }

            static LineRenderer GetOrCreateLineRenderer(string name, Color color) {
                if (_lineRenderers.TryGetValue(name, out var existingRenderer) && existingRenderer != null) {
                    return existingRenderer;
                }

                if (_containerObject == null) {
                    _containerObject = new GameObject("MollweideOverlayLines");
                    _containerObject.hideFlags = HideFlags.HideAndDontSave;
                }

                GameObject lineObj = new GameObject(name);
                lineObj.hideFlags = HideFlags.HideAndDontSave;
                lineObj.transform.SetParent(_containerObject.transform);

                LineRenderer lineRenderer = lineObj.AddComponent<LineRenderer>();
                lineRenderer.useWorldSpace = true;
                lineRenderer.numCapVertices = 2;
                lineRenderer.numCornerVertices = 5;

                // Create material
                Material material = new Material(Shader.Find("Sprites/Default"));
                material.color = color;
                lineRenderer.material = material;

                _lineRenderers[name] = lineRenderer;
                return lineRenderer;
            }

            /// <summary>
            /// Hides all line renderers.
            /// </summary>
            public static void HideAll() {
                foreach (var kvp in _lineRenderers) {
                    if (kvp.Value != null) {
                        kvp.Value.enabled = false;
                    }
                }
            }

            /// <summary>
            /// Cleans up all line renderers and GameObjects.
            /// </summary>
            public static void Cleanup() {
                foreach (var kvp in _lineRenderers) {
                    if (kvp.Value != null) Object.DestroyImmediate(kvp.Value.gameObject);
                }
                _lineRenderers.Clear();

                if (_containerObject != null) {
                    Object.DestroyImmediate(_containerObject);
                    _containerObject = null;
                }
            }
        }

        /// <summary>
        /// Gets the current planet mesh settings asset with caching.
        /// </summary>
        static PlanetSettings GetSettings() {
            if (_cachedSettings == null) _cachedSettings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(SETTINGS_PATH);
            if (_cachedSettings == null) {
                string[] guids = AssetDatabase.FindAssets("t:PlanetSettings");
                if (guids.Length > 0) {
                    string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    _cachedSettings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(path);
                }
            }
            return _cachedSettings;
        }
    }
}

