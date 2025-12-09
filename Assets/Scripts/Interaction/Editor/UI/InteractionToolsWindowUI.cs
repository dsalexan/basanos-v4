using Basanos.Interaction.Runtime;
using Basanos.Runtime;
using Basanos.Topology.Selection;
using Basanos.Utilities.Mathematics.Projection;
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
        /// Draws visualization settings.
        /// </summary>
        public static (SphereProjectionType projection, EntityType entityType, double centralMeridian) DrawVisualization(
            SphereProjectionType projection,
            EntityType entityType,
            double centralMeridian) {
            EditorGUILayout.LabelField("Visualization", EditorStyles.boldLabel);
            var newProjection = (SphereProjectionType)EditorGUILayout.EnumPopup("Projection", projection);
            var newEntityType = (EntityType)EditorGUILayout.EnumPopup("Entity Type", entityType);
            double newCentralMeridian = centralMeridian;
            if (newProjection == SphereProjectionType.Mollweide)
                newCentralMeridian = EditorGUILayout.DoubleField("Central Meridian Offset", centralMeridian);
            EditorGUILayout.Space(3);
            return (newProjection, newEntityType, newCentralMeridian);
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
    }
}

