using System;
using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Topology.Editor.TopologyDebug {
    /// <summary>
    /// Draws debug visuals in the Scene view for both edit and play mode.
    /// Organized into partial classes by interaction mode.
    /// </summary>
    [InitializeOnLoad]
    public static partial class DebugController {
        static DebugSettings _settings;
        static bool _subscribed;
        static string _lastError;
        
        // Interaction state
        static InteractionController _interactionController;
        static Feature _selectedFeature;
        static List<List<Double3>> _captureTargetPolygons;
        static Double3? _lastCapturedPoint;

        static DebugController() => Subscribe();

        #region Lifecycle
        
        public static void SetSettings(DebugSettings settings) {
            _settings = settings;
            _lastError = null;
            SceneView.RepaintAll();
        }

        public static void ClearSettings(DebugSettings settings) {
            if (_settings != settings) return;
            _settings = null;
            _lastError = null;
        }
        
        #endregion

        #region Scene Hooks
        
        static void Subscribe() {
            if (_subscribed) return;
            SceneView.duringSceneGui += HandleSceneGUI;
            EditorApplication.playModeStateChanged += _ => SceneView.RepaintAll();
            EditorApplication.delayCall += SubscribeToInteraction;
            _subscribed = true;
        }
        
        static void SubscribeToInteraction() {
            if (_interactionController != null) return;
            _interactionController = UnityEngine.Object.FindFirstObjectByType<InteractionController>();
            if (_interactionController != null) {
                // Region selection
                _interactionController.SelectedRegionChanged += OnSelectedRegionChanged;
                
                // Feature selection
                _interactionController.SelectedFeatureChanged += OnSelectedFeatureChanged;
                _selectedFeature = _interactionController.SelectedFeature;
                
                // Mode changes
                _interactionController.OnModeEntered += OnModeEntered;
                _interactionController.OnModeExited += OnModeExited;
                
                // Polygon capture
                _interactionController.OnPolygonPointCaptured += OnPolygonPointCaptured;
                
                // Sync current state from controller (handles domain reload)
                SyncStateFromController();
            }
        }
        
        static void OnSelectedRegionChanged(CellRegionSpec? spec, HashSet<int> cells, int anchorCell, Double3 anchorPosition) {
            SceneView.RepaintAll();
        }
        
        /// <summary>
        /// Syncs runtime state from InteractionController after domain reload.
        /// </summary>
        static void SyncStateFromController() {
            if (_interactionController == null) return;
            
            // Sync mode-specific state
            if (_interactionController.Mode == InteractionController.InteractionMode.PolygonPointCapture) {
                _captureTargetPolygons = _interactionController.CaptureTargetPolygons;
                _lastCapturedPoint = _interactionController.LastCapturedPolygonPoint;
            } else {
                _captureTargetPolygons = null;
                _lastCapturedPoint = null;
            }
        }
        
        static void OnSelectedFeatureChanged(Feature feature) {
            _selectedFeature = feature;
            SceneView.RepaintAll();
        }
        
        static void OnModeEntered(InteractionController.InteractionMode mode) {
            if (mode == InteractionController.InteractionMode.PolygonPointCapture) {
                _captureTargetPolygons = _interactionController?.CaptureTargetPolygons;
                _lastCapturedPoint = null;
            }
            SceneView.RepaintAll();
        }
        
        static void OnModeExited(InteractionController.InteractionMode mode) {
            if (mode == InteractionController.InteractionMode.PolygonPointCapture) {
                _captureTargetPolygons = null;
                _lastCapturedPoint = null;
            }
            SceneView.RepaintAll();
        }
        
        static void OnPolygonPointCaptured(Double3 point) {
            _lastCapturedPoint = point;
            SceneView.RepaintAll();
        }

        static void HandleSceneGUI(SceneView sceneView) {
            var settings = GetSettings();
            if (settings == null || !settings.Enabled) return;
            if (Event.current.type != EventType.Repaint) return;

            // Try to connect to interaction if not yet
            if (_interactionController == null) {
                SubscribeToInteraction();
            }

            // Draw based on current mode
            var mode = _interactionController?.Mode ?? InteractionController.InteractionMode.RegionSelection;
            
            // Always draw cells if we have a valid vertex
            if (settings.TryGetVertex(out Vertex vertex, out string error)) {
                _lastError = null;
                DrawAllCells(sceneView, settings, vertex);
            } else {
                DrawSceneError(error);
                _lastError = error;
            }

            // Draw mode-specific overlays
            switch (mode) {
                case InteractionController.InteractionMode.FeatureSelection:
                case InteractionController.InteractionMode.RegionSelection:
                    DrawAllFeatures(sceneView, settings);
                    break;
                    
                case InteractionController.InteractionMode.PolygonPointCapture:
                    DrawPolygonCaptureOverlay(settings);
                    break;
            }
        }
        
        #endregion

        #region Helpers

        static DebugSettings GetSettings() {
            if (_settings != null) return _settings;
            _settings = DebugSettings.LoadOrCreate();
            return _settings;
        }

        static void DrawSceneError(string message) {
            if (string.IsNullOrEmpty(message)) return;

            Handles.BeginGUI();
            var rect = new Rect(12f, 12f, 380f, 42f);
            EditorGUI.HelpBox(rect, message, MessageType.Warning);
            Handles.EndGUI();
        }

        static VisualizationContext ResolveVisualizationContext(DebugSettings settings) {
            VisualizationContext current = VisualizationService.GetCurrentContext();
            return new VisualizationContext(
                current.PlanetSettings,
                settings.Radius,
                settings.Resolution,
                current.DisplayMode,
                current.ProjectionType,
                current.CentralMeridianOffsetDegrees,
                current.EquatorOffsetDegrees,
                current.SphereLayerScaleStep,
                current.MapLayerDepthStep,
                current.SharedGridEdgeBandCount,
                current.SharedGridEdgeBandWidthFraction);
        }

        #endregion
    }
}
