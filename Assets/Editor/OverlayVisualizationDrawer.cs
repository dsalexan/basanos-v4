using System.Collections.Generic;
using Basanos.Runtime.Visualization.Projection;
using Basanos.Utilities.Mathematics;
using Basanos.Runtime.Visualization;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor {
    /// <summary>
    /// Scene view overlay drawer for shared geographic overlays.
    /// </summary>
    [InitializeOnLoad]
    public static class OverlayVisualizationDrawer {
        static VisualizationSettings _cachedSettings;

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

        static void OnSceneGUI(SceneView sceneView) {
            VisualizationSettings settings = GetSettings();
            if (settings == null) {
                return;
            }

            if (!IsAnyOverlayEnabled(settings)) {
                MollweideLineRendererManager.HideAll();
                return;
            }

            if (Event.current.type != EventType.Repaint) {
                return;
            }

            DrawOverlays(settings, VisualizationService.GetCurrentContext());
        }

        static void DrawOverlays(VisualizationSettings settings, VisualizationContext context) {
            try {
                float radius = context.SphereRadius;

                if (context.IsSphere) {
                    MollweideLineRendererManager.HideAll();

                    if (settings.ShowEquatorOverlay) {
                        Handles.color = Color.cyan;
                        Handles.DrawWireDisc(Vector3.zero, Vector3.up, radius);
                    }

                    if (settings.ShowPrimeMeridianOverlay) {
                        Handles.color = Color.blue;
                        Handles.DrawWireArc(Vector3.zero, Vector3.right, Vector3.up, -180f, radius);
                    }

                    if (settings.ShowAntimeridianOverlay) {
                        Handles.color = Color.red;
                        Handles.DrawWireArc(Vector3.zero, Vector3.left, Vector3.up, -180f, radius);
                    }

                    if (settings.Show45DegreeMeridians) {
                        Handles.color = Color.yellow;
                        Handles.DrawWireArc(Vector3.zero, Quaternion.Euler(0f, 45f, 0f) * Vector3.left, Vector3.up, -180f, radius);
                        Handles.DrawWireArc(Vector3.zero, Quaternion.Euler(0f, -45f, 0f) * Vector3.left, Vector3.up, -180f, radius);
                    }

                    if (settings.Show90DegreeMeridians) {
                        Handles.color = Color.magenta;
                        Handles.DrawWireArc(Vector3.zero, Vector3.forward, Vector3.up, -180f, radius);
                        Handles.DrawWireArc(Vector3.zero, Vector3.back, Vector3.up, -180f, radius);
                    }

                    if (settings.Show135DegreeMeridians) {
                        Handles.color = Color.green;
                        Handles.DrawWireArc(Vector3.zero, Quaternion.Euler(0f, 135f, 0f) * Vector3.left, Vector3.up, -180f, radius);
                        Handles.DrawWireArc(Vector3.zero, Quaternion.Euler(0f, -135f, 0f) * Vector3.left, Vector3.up, -180f, radius);
                    }

                    return;
                }

                MollweideLineRendererManager.UpdateLineRenderers(settings, context);
            } catch (System.Exception ex) {
                Debug.LogWarning($"Overlay Visualization error: {ex.Message}");
            }
        }

        static Vector3[] CalculateMollweideMeridianPoints(float longitudeDegrees, float radius, float centralMeridianOffset) {
            const int segments = 64;
            Vector3[] points = new Vector3[segments + 1];

            float adjustedLon = longitudeDegrees - centralMeridianOffset;
            while (adjustedLon > 180f) adjustedLon -= 360f;
            while (adjustedLon < -180f) adjustedLon += 360f;

            for (int i = 0; i <= segments; i++) {
                float t = i / (float)segments;
                float lat = Mathf.Lerp(-90f, 90f, t);

                float latRad = lat * Mathf.Deg2Rad;
                float lonRad = adjustedLon * Mathf.Deg2Rad;

                float theta = latRad;
                for (int iter = 0; iter < 10; iter++) {
                    float cosTheta = Mathf.Cos(theta);
                    float numerator = 2f * theta + Mathf.Sin(2f * theta) - Mathf.PI * Mathf.Sin(latRad);
                    float denominator = 2f + 2f * cosTheta * cosTheta;
                    theta -= numerator / denominator;
                }

                float x = (2f * Mathf.Sqrt(2f) / Mathf.PI) * lonRad * Mathf.Cos(theta) * radius;
                float y = Mathf.Sqrt(2f) * Mathf.Sin(theta) * radius;
                points[i] = new Vector3(x, y, 0f);
            }

            return points;
        }

        static Vector3[] CalculateMollweideStraightLine(float longitudeDegrees, float radius, float centralMeridianOffset) {
            float adjustedLon = longitudeDegrees - centralMeridianOffset;
            while (adjustedLon > 180f) adjustedLon -= 360f;
            while (adjustedLon < -180f) adjustedLon += 360f;

            float mollweideWidth = 2.828f * radius;
            float mollweideHeight = 1.414f * radius;

            if (Mathf.Abs(adjustedLon) < 0.01f) {
                return new[] {
                    new Vector3(0f, -mollweideHeight, 0f),
                    new Vector3(0f, mollweideHeight, 0f)
                };
            }

            if (Mathf.Abs(Mathf.Abs(adjustedLon) - 180f) < 0.01f) {
                float xPos = adjustedLon > 0f ? mollweideWidth : -mollweideWidth;
                return new[] {
                    new Vector3(xPos, -mollweideHeight, 0f),
                    new Vector3(xPos, mollweideHeight, 0f)
                };
            }

            return null;
        }

        static bool IsAnyOverlayEnabled(VisualizationSettings settings) {
            return settings.ShowEquatorOverlay
                || settings.ShowAntimeridianOverlay
                || settings.ShowPrimeMeridianOverlay
                || settings.Show45DegreeMeridians
                || settings.Show90DegreeMeridians
                || settings.Show135DegreeMeridians;
        }

        static VisualizationSettings GetSettings() {
            if (_cachedSettings != null) {
                return _cachedSettings;
            }

            try {
                _cachedSettings = VisualizationSettings.GetInstance();
            } catch {
                _cachedSettings = null;
            }

            return _cachedSettings;
        }

        static class MollweideLineRendererManager {
            static GameObject _containerObject;
            static readonly Dictionary<string, LineRenderer> _lineRenderers = new();

            public static void UpdateLineRenderers(VisualizationSettings settings, VisualizationContext context) {
                float lineWidth = 5f;

                UpdateLatitudeLine(context, "Equator", settings.ShowEquatorOverlay, Color.cyan, lineWidth, 0f);
                UpdateLongitudeLine(context, "PrimeMeridian", settings.ShowPrimeMeridianOverlay, Color.blue, lineWidth, 0f);
                UpdateLongitudeLine(context, "Antimeridian", settings.ShowAntimeridianOverlay, Color.red, lineWidth, 180f);
                UpdateLongitudeLine(context, "Meridian_45E", settings.Show45DegreeMeridians, Color.yellow, lineWidth, 45f);
                UpdateLongitudeLine(context, "Meridian_45W", settings.Show45DegreeMeridians, Color.yellow, lineWidth, -45f);
                UpdateLongitudeLine(context, "Meridian_90E", settings.Show90DegreeMeridians, Color.magenta, lineWidth, 90f);
                UpdateLongitudeLine(context, "Meridian_90W", settings.Show90DegreeMeridians, Color.magenta, lineWidth, -90f);
                UpdateLongitudeLine(context, "Meridian_135E", settings.Show135DegreeMeridians, Color.green, lineWidth, 135f);
                UpdateLongitudeLine(context, "Meridian_135W", settings.Show135DegreeMeridians, Color.green, lineWidth, -135f);
            }

            static void UpdateLatitudeLine(VisualizationContext context, string name, bool enabled, Color color, float lineWidth, float latitude) {
                if (!enabled) {
                    HideLineFamily(name);
                    return;
                }

                List<Double3> directions = new();
                const int segments = 128;
                for (int i = 0; i < segments; i++) {
                    float longitude = -180f + (360f * i / segments);
                    directions.Add(FromLatLon(latitude, longitude));
                }

                ProjectedPolyline projected = VisualizationService.ProjectPolyline(
                    context,
                    directions,
                    new ProjectedShapeOptions(VisualizationLayer.Overlay, closedLoop: true));
                UpdateLineFamily(name, color, lineWidth, projected);
            }

            static void UpdateLongitudeLine(VisualizationContext context, string name, bool enabled, Color color, float lineWidth, float longitude) {
                if (!enabled) {
                    HideLineFamily(name);
                    return;
                }

                List<Double3> directions = new();
                const int segments = 128;
                for (int i = 0; i <= segments; i++) {
                    float latitude = Mathf.Lerp(-90f, 90f, i / (float)segments);
                    directions.Add(FromLatLon(latitude, longitude));
                }

                ProjectedPolyline projected = VisualizationService.ProjectPolyline(
                    context,
                    directions,
                    new ProjectedShapeOptions(VisualizationLayer.Overlay));
                UpdateLineFamily(name, color, lineWidth, projected);
            }

            static Double3 FromLatLon(float latitudeDegrees, float longitudeDegrees) {
                double latitude = latitudeDegrees * Mathf.Deg2Rad;
                double longitude = longitudeDegrees * Mathf.Deg2Rad;
                double cosLatitude = System.Math.Cos(latitude);
                return new Double3(
                    System.Math.Sin(longitude) * cosLatitude,
                    System.Math.Sin(latitude),
                    -System.Math.Cos(longitude) * cosLatitude);
            }

            static void UpdateLineFamily(string name, Color color, float lineWidth, ProjectedPolyline projected) {
                HideLineFamily(name);

                for (int pieceIndex = 0; pieceIndex < projected.Pieces.Count; pieceIndex++) {
                    ProjectedPolyline.Piece piece = projected.Pieces[pieceIndex];
                    if (piece.VertexCount < 2) {
                        continue;
                    }

                    Vector3[] points = new Vector3[piece.VertexCount];
                    for (int i = 0; i < piece.VertexCount; i++) {
                        points[i] = piece.WorldVertices[i];
                    }

                    UpdateLine($"{name}_{pieceIndex}", true, color, lineWidth, points);
                }
            }

            static void HideLineFamily(string name) {
                foreach ((string rendererName, LineRenderer lineRenderer) in _lineRenderers) {
                    if (lineRenderer == null) {
                        continue;
                    }

                    if (rendererName == name || rendererName.StartsWith(name + "_")) {
                        lineRenderer.enabled = false;
                    }
                }
            }

            static void UpdateLine(string name, bool enabled, Color color, float width, Vector3[] points) {
                if (!enabled) {
                    if (_lineRenderers.TryGetValue(name, out LineRenderer existingRenderer)) {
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
                if (_lineRenderers.TryGetValue(name, out LineRenderer existingRenderer) && existingRenderer != null) {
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

                Material material = new Material(Shader.Find("Sprites/Default"));
                material.color = color;
                lineRenderer.material = material;

                _lineRenderers[name] = lineRenderer;
                return lineRenderer;
            }

            public static void HideAll() {
                foreach ((_, LineRenderer lineRenderer) in _lineRenderers) {
                    if (lineRenderer != null) {
                        lineRenderer.enabled = false;
                    }
                }
            }

            public static void Cleanup() {
                foreach ((_, LineRenderer lineRenderer) in _lineRenderers) {
                    if (lineRenderer != null) {
                        Object.DestroyImmediate(lineRenderer.gameObject);
                    }
                }

                _lineRenderers.Clear();

                if (_containerObject != null) {
                    Object.DestroyImmediate(_containerObject);
                    _containerObject = null;
                }
            }
        }
    }
}
