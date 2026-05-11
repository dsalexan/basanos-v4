using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Interaction.Editor.UI {
    /// <summary>
    /// Static UI rendering helpers for the Interaction Tools window.
    /// Mirrors the layout style of TopologyToolsWindowUI.
    /// </summary>
    public static class InteractionToolsWindowUI {
        /// <summary>
        /// Draws the window header.
        /// </summary>
        public static void DrawHeader() {
            GUILayout.Label("Interaction Tools", EditorStyles.boldLabel);
            EditorGUILayout.Space();
        }

        /// <summary>
        /// Draws object fields for key targets.
        /// </summary>
        public static (InteractionManager manager, InteractionSettings settings) DrawTargets(
            InteractionManager manager,
            InteractionSettings settings) {
            EditorGUILayout.LabelField("Targets", EditorStyles.boldLabel);
            var newManager = (InteractionManager)EditorGUILayout.ObjectField("Interaction Manager", manager, typeof(InteractionManager), true);
            var newSettings = (InteractionSettings)EditorGUILayout.ObjectField("Interaction Settings", settings, typeof(InteractionSettings), false);
            EditorGUILayout.Space(3);
            return (newManager, newSettings);
        }

        /// <summary>
        /// Draws quick action buttons for targets.
        /// </summary>
        public static (bool find, bool ping) DrawTargetActions() {
            EditorGUILayout.BeginHorizontal();
            bool find = GUILayout.Button("Find In Scene");
            bool ping = GUILayout.Button("Ping Targets");
            EditorGUILayout.EndHorizontal();
            return (find, ping);
        }

        /// <summary>
        /// Draws manager input configuration.
        /// </summary>
        public static (int mouseButton, bool requireModifier, InteractionManager.ModifierKey modifierKey) DrawInputSettings(
            int mouseButton,
            bool requireModifier,
            InteractionManager.ModifierKey modifierKey) {
            EditorGUILayout.LabelField("Input", EditorStyles.boldLabel);
            int newMouseButton = EditorGUILayout.IntSlider("Selection Mouse Button", mouseButton, 0, 2);
            bool newRequireModifier = EditorGUILayout.Toggle("Require Modifier", requireModifier);
            var newModifierKey = (InteractionManager.ModifierKey)EditorGUILayout.EnumPopup("Modifier Key", modifierKey);
            EditorGUILayout.Space(3);
            return (newMouseButton, newRequireModifier, newModifierKey);
        }

        /// <summary>
        /// Draws enable toggles for interaction and brush.
        /// </summary>
        public static (bool isEnabled, bool brushEnabled) DrawEnableToggles(bool isEnabled, bool brushEnabled) {
            EditorGUILayout.LabelField("Interaction", EditorStyles.boldLabel);
            bool newEnabled = EditorGUILayout.Toggle("Selection Enabled", isEnabled);
            bool newBrush = EditorGUILayout.Toggle("Brush Enabled", brushEnabled);
            EditorGUILayout.Space(3);
            return (newEnabled, newBrush);
        }

        /// <summary>
        /// Draws the readonly shared visualization banner plus interaction-local entity semantics.
        /// </summary>
        public static EntityType DrawVisualization(EntityType entityType) {
            EditorGUILayout.LabelField("Shared Visualization", EditorStyles.boldLabel);

            try {
                VisualizationContext context = VisualizationService.GetCurrentContext();
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                    EditorGUILayout.LabelField(
                        new GUIContent("Projection", "Authoritative projection used by shared hit-testing, brush previews, and other projection-aware rendering."),
                        new GUIContent(context.IsMollweide ? "Mollweide" : "Orthographic 3D"));

                    if (context.IsMollweide) {
                        EditorGUILayout.LabelField(
                            new GUIContent("Central Meridian", "Longitude at the center of the shared Mollweide map, in degrees."),
                            new GUIContent($"{context.CentralMeridianOffsetDegrees:F1} deg"));
                        EditorGUILayout.LabelField(
                            new GUIContent("Projection Equator", "Latitude treated as the centerline of the shared Mollweide map, in degrees."),
                            new GUIContent($"{context.EquatorOffsetDegrees:F1} deg"));
                    }

                    EditorGUILayout.LabelField(
                        new GUIContent("Authority", "Projection changes live in the shared visualization window so edit mode and play mode stay aligned."),
                        new GUIContent("Tools > Planet > Visualization"));

                    EditorGUILayout.LabelField(
                        "Interaction follows this shared visualization state for picking, hover, and brush preview.",
                        EditorStyles.wordWrappedMiniLabel);

                    if (GUILayout.Button("Open Visualization")) {
                        EditorApplication.ExecuteMenuItem("Tools/Planet/Visualization");
                    }
                }
            } catch {
                EditorGUILayout.HelpBox(
                    "Visualization settings could not be resolved. Projection authority should live in Tools > Planet > Visualization.",
                    MessageType.Warning);
            }

            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField("Selection Semantics", EditorStyles.boldLabel);
            var newEntityType = (EntityType)EditorGUILayout.EnumPopup(
                new GUIContent("Entity Type", "Interaction-local selection semantic. This does not own projection or map orientation."),
                entityType);
            EditorGUILayout.Space(3);
            return newEntityType;
        }

        /// <summary>
        /// Draws grid settings with optional planet settings override.
        /// </summary>
        public static (bool usePlanetSettings, int resolution, float radius) DrawGridSettings(
            bool usePlanetSettings,
            int resolution,
            float radius) {
            EditorGUILayout.LabelField("Grid", EditorStyles.boldLabel);
            bool newUsePlanetSettings = EditorGUILayout.Toggle("Use Planet Settings", usePlanetSettings);

            int newResolution = resolution;
            float newRadius = radius;

            if (newUsePlanetSettings) {
                using (new EditorGUI.DisabledScope(true)) {
                    EditorGUILayout.IntField("Resolution", resolution);
                    EditorGUILayout.FloatField("Radius", radius);
                }
            } else {
                newResolution = EditorGUILayout.IntSlider("Resolution", resolution, 0, 8);
                newRadius = EditorGUILayout.FloatField("Radius", radius);
            }

            EditorGUILayout.Space(3);
            return (newUsePlanetSettings, newResolution, newRadius);
        }

        /// <summary>
        /// Draws region settings.
        /// </summary>
        public static (CellRegionSpec.RegionMode mode, int radius, double randomness, int seed) DrawRegionSettings(
            CellRegionSpec.RegionMode mode,
            int radius,
            double randomness,
            int seed) {
            EditorGUILayout.LabelField("Region", EditorStyles.boldLabel);
            var newMode = (CellRegionSpec.RegionMode)EditorGUILayout.EnumPopup("Mode", mode);
            int newRadius = radius;
            double newRandomness = randomness;
            if (newMode == CellRegionSpec.RegionMode.Growth) {
                newRadius = EditorGUILayout.IntSlider("Growth Radius", radius, 0, 100);
                newRandomness = EditorGUILayout.Slider("Growth Randomness", (float)randomness, 0f, 1f);
            }
            int newSeed = EditorGUILayout.IntField("Seed (-1 = random)", seed);
            EditorGUILayout.Space(3);
            return (newMode, newRadius, newRandomness, newSeed);
        }

        /// <summary>
        /// Draws brush preview controls.
        /// </summary>
        public static bool DrawBrushPreviewToggle(bool isEnabled) {
            EditorGUILayout.LabelField("Brush Preview", EditorStyles.boldLabel);
            bool newEnabled = EditorGUILayout.Toggle("Show Brush Preview", isEnabled);
            EditorGUILayout.Space(3);
            return newEnabled;
        }

        /// <summary>
        /// Draws editor-only action buttons.
        /// </summary>
        public static (bool forceRebuild, bool clearHover, bool clearSelection) DrawEditorActions() {
            EditorGUILayout.LabelField("Editor Actions", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            bool forceRebuild = GUILayout.Button("Force Rebuild Regions");
            bool clearHover = GUILayout.Button("Clear Hover");
            bool clearSelection = GUILayout.Button("Clear Selection");
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(3);
            return (forceRebuild, clearHover, clearSelection);
        }

        /// <summary>
        /// Draws toolbar actions for hooks and settings refresh.
        /// </summary>
        public static (bool toggleHooks, bool refreshSettings) DrawToolbarActions(bool hooksEnabled) {
            EditorGUILayout.BeginHorizontal();
            bool toggleHooks = GUILayout.Button(hooksEnabled ? "Disable Scene Hooks" : "Enable Scene Hooks");
            bool refreshSettings = GUILayout.Button("Reload Settings Asset");
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(3);
            return (toggleHooks, refreshSettings);
        }

        /// <summary>
        /// Draws a status message box.
        /// </summary>
        public static void DrawStatus(string message, MessageType type) {
            if (string.IsNullOrEmpty(message)) return;
            EditorGUILayout.HelpBox(message, type);
            EditorGUILayout.Space(3);
        }

        /// <summary>
        /// Draws selection info section showing current selection state based on interaction mode.
        /// </summary>
        public static void DrawSelectionInfo(
            InteractionController.InteractionMode mode,
            int selectedCellCount,
            int anchorCell,
            Double3 anchorPosition,
            Feature selectedFeature,
            Double3? lastCapturedPoint) {
            
            EditorGUILayout.LabelField("Selection Info", EditorStyles.boldLabel);
            
            // 1. Region Selection Info (always show if selected)
            if (selectedCellCount > 0) {
                EditorGUILayout.LabelField("Selected Region", EditorStyles.boldLabel);
                EditorGUI.indentLevel++;
                EditorGUILayout.LabelField("Selected Cells:", selectedCellCount.ToString());
                EditorGUILayout.LabelField("Anchor Cell:", anchorCell.ToString());
                var geo = Basanos.Utilities.Spherical.Sphere.ToGeographic(anchorPosition);
                EditorGUILayout.LabelField("Anchor Position:", $"({geo.latitude:F4}°, {geo.longitude:F4}°)");
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(2);
            }

            // 2. Feature Selection Info (always show if selected)
            if (selectedFeature != null) {
                EditorGUILayout.LabelField("Selected Feature", EditorStyles.boldLabel);
                EditorGUI.indentLevel++;
                EditorGUILayout.LabelField("ID:", selectedFeature.ID);
                EditorGUILayout.LabelField("Type:", selectedFeature.Type.ToString());
                int polygonCount = selectedFeature.SphericalPolygons?.Count ?? 0;
                EditorGUILayout.LabelField("Polygons:", polygonCount.ToString());
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(2);
            }

            // 3. Capture Point Info (always show if captured)
            if (lastCapturedPoint.HasValue) {
                EditorGUILayout.LabelField("Captured Point", EditorStyles.boldLabel);
                EditorGUI.indentLevel++;
                var capturedGeo = Basanos.Utilities.Spherical.Sphere.ToGeographic(lastCapturedPoint.Value);
                EditorGUILayout.LabelField("Position:", $"({capturedGeo.latitude:F4}°, {capturedGeo.longitude:F4}°)");
                EditorGUI.indentLevel--;
                EditorGUILayout.Space(2);
            }
            
            // If nothing is selected at all
            if (selectedCellCount == 0 && selectedFeature == null && !lastCapturedPoint.HasValue) {
                EditorGUILayout.HelpBox("No selection active.", MessageType.Info);
            }
            
            EditorGUILayout.Space(5);
        }

        /// <summary>
        /// Draws the interaction mode selector and mode-specific info.
        /// </summary>
        public static (InteractionController.InteractionMode mode, bool exitCaptureMode) DrawModeSettings(
            InteractionController.InteractionMode currentMode,
            List<List<Double3>> captureTargetPolygons,
            Double3? lastCapturedPoint) {
            
            EditorGUILayout.LabelField("Interaction Mode", EditorStyles.boldLabel);
            
            bool exitCaptureMode = false;
            var newMode = (InteractionController.InteractionMode)EditorGUILayout.EnumPopup("Mode", currentMode);
            
            // Show capture-specific info if active
            if (currentMode == InteractionController.InteractionMode.PolygonPointCapture) {
                EditorGUI.indentLevel++;
                int polygonCount = captureTargetPolygons?.Count ?? 0;
                int pointCount = 0;
                if (captureTargetPolygons != null) {
                    foreach (var p in captureTargetPolygons) 
                        if (p != null) pointCount += p.Count;
                }
                EditorGUILayout.LabelField("Target Polygons:", $"{polygonCount} polygons, {pointCount} points");
                
                if (lastCapturedPoint.HasValue) {
                    var geo = Basanos.Utilities.Spherical.Sphere.ToGeographic(lastCapturedPoint.Value);
                    EditorGUILayout.LabelField("Last Captured:", $"({geo.latitude:F2}°, {geo.longitude:F2}°)");
                }
                
                if (captureTargetPolygons == null || captureTargetPolygons.Count == 0) {
                     EditorGUILayout.HelpBox("No valid polygons found on Selected Feature. Please select a feature with geometry.", MessageType.Warning);
                }
                
                EditorGUI.indentLevel--;
            }
            
            EditorGUILayout.Space(5);
            return (newMode, exitCaptureMode);
        }
    }
}
