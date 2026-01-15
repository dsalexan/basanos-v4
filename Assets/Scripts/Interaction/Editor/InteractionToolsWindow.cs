using System;
using System.Reflection;
using Basanos.Interaction.Editor.UI;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using UnityEditor;
using UnityEngine;

namespace Basanos.Interaction.Editor {
    /// <summary>
    /// Editor window that surfaces Interaction runtime and editor controls.
    /// </summary>
    public class InteractionToolsWindow : EditorWindow {
        #region Fields

        InteractionManager _manager;
        InteractionController _controller => _manager?.controller;
        InteractionSettings _settings;

        SerializedObject _managerSO;
        SerializedObject _settingsSO;

        Vector2 _scrollPosition;
        bool _hooksEnabled = true;
        bool _brushPreviewEnabled = true;

        string _statusMessage;
        MessageType _statusType = MessageType.Info;

        #endregion

        #region Menu

        [MenuItem("Tools/Basanos/Interaction")]
        public static void ShowWindow() {
            var window = GetWindow<InteractionToolsWindow>("Interaction");
            window.minSize = new Vector2(360, 520);
            window.Show();
        }

        #endregion

        #region Unity Lifecycle

        private void OnEnable() {
            AutoFindTargets();
            RefreshSerializedObjects();
            SubscribeToEvents();
        }

        private void OnDisable() {
            UnsubscribeFromEvents();
        }

        private void OnGUI() {
            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            DrawHeader();
            DrawTargetsSection();
            DrawModeSection();
            DrawSelectionInfoSection();
            DrawSettingsSection();
            DrawActionsSection();
            DrawStatusSection();

            EditorGUILayout.EndScrollView();
        }

        #endregion

        #region Drawers

        /// <summary>
        /// Draws the header.
        /// </summary>
        private void DrawHeader() {
            InteractionToolsWindowUI.DrawHeader();
        }

        /// <summary>
        /// Draws target references and quick actions.
        /// </summary>
        private void DrawTargetsSection() {
            var (manager, settings) = InteractionToolsWindowUI.DrawTargets(_manager, _settings);
            if (manager != _manager) {
                _manager = manager;
                _settings ??= _manager != null ? _manager.settings : null;
                RefreshSerializedObjects();
            }
            if (settings != _settings) {
                _settings = settings;
                RefreshSerializedObjects();
            }

            var (find, ping) = InteractionToolsWindowUI.DrawTargetActions();
            if (find) {
                AutoFindTargets();
                RefreshSerializedObjects();
            }
            if (ping) PingTargets();

            if (_manager == null) {
                InteractionToolsWindowUI.DrawStatus("No InteractionManager found in scene.", MessageType.Warning);
            } else {
                if (_controller == null)
                    InteractionToolsWindowUI.DrawStatus("Manager found but controller is missing.", MessageType.Warning);
                if (_settings == null)
                    InteractionToolsWindowUI.DrawStatus("Manager found but settings asset is missing.", MessageType.Warning);
            }
        }
        
        /// <summary>
        /// Draws the interaction mode selector and state.
        /// </summary>
        private void DrawModeSection() {
            if (_controller == null) return;
            
            var (newMode, exitCaptureMode) = InteractionToolsWindowUI.DrawModeSettings(
                _controller.Mode,
                _controller.CaptureTargetPolygons,
                _controller.LastCapturedPolygonPoint
            );
            
            // Handle mode change
            if (newMode != _controller.Mode) {
                _controller.SetMode(newMode);
            }
            
            // Handle exit capture mode button
            if (exitCaptureMode) {
                _controller.ExitCaptureMode();
            }
        }

        /// <summary>
        /// Draws selection information (selected cells, feature, captured point).
        /// </summary>
        private void DrawSelectionInfoSection() {
            if (_controller == null) return;
            
            InteractionToolsWindowUI.DrawSelectionInfo(
                _controller.Mode,
                _controller.SelectedRegionCells?.Count ?? 0,
                _controller.SelectedAnchorCell,
                _controller.SelectedAnchorPosition,
                _controller.SelectedFeature,
                _controller.LastCapturedPolygonPoint
            );
        }

        /// <summary>
        /// Draws the settings blocks for manager and settings assets.
        /// </summary>
        private void DrawSettingsSection() {
            using (new EditorGUI.DisabledScope(_manager == null || _controller == null || _settings == null)) {
                DrawInteractionToggles();
                DrawInputSettings();
                DrawVisualizationSettings();
                DrawGridSettings();
                DrawRegionSettings();
                DrawBrushSettings();
            }
        }

        /// <summary>
        /// Draws editor-only actions and toolbar.
        /// </summary>
        private void DrawActionsSection() {
            using (new EditorGUI.DisabledScope(_controller == null)) {
                var (forceRebuild, clearHover, clearSelection) = InteractionToolsWindowUI.DrawEditorActions();
                if (forceRebuild) _controller.ForceRebuild();
                if (clearHover) _manager?.ClearHover();
                if (clearSelection) ClearSelection();
            }

            var (toggleHooks, refreshSettings) = InteractionToolsWindowUI.DrawToolbarActions(_hooksEnabled);
            if (toggleHooks) ToggleEditorHooks();
            if (refreshSettings) ReloadSettingsAsset();
        }

        /// <summary>
        /// Draws the status message (if any).
        /// </summary>
        private void DrawStatusSection() {
            if (!string.IsNullOrEmpty(_statusMessage))
                InteractionToolsWindowUI.DrawStatus(_statusMessage, _statusType);
        }

        #endregion

        #region UI Helpers

        /// <summary>
        /// Draws interaction enable toggles.
        /// </summary>
        private void DrawInteractionToggles() {
            bool isEnabled = _controller != null && _controller.IsEnabled;
            bool brushEnabled = GetBrushEnabled();

            var (newEnabled, newBrushEnabled) = InteractionToolsWindowUI.DrawEnableToggles(isEnabled, brushEnabled);
            if (_controller != null && newEnabled != isEnabled)
                _controller.SetEnabled(newEnabled, true);

            if (newBrushEnabled != brushEnabled)
                SetBrushEnabled(newBrushEnabled);
        }

        /// <summary>
        /// Draws input settings on the manager component.
        /// </summary>
        private void DrawInputSettings() {
            if (_managerSO == null) return;

            _managerSO.Update();

            SerializedProperty selectionMouseButton = _managerSO.FindProperty("selectionMouseButton");
            SerializedProperty requireModifier = _managerSO.FindProperty("requireModifier");
            SerializedProperty modifierKey = _managerSO.FindProperty("modifierKey");
            SerializedProperty sceneCamera = _managerSO.FindProperty("sceneCamera");
            SerializedProperty sphereTransform = _managerSO.FindProperty("sphereTransform");

            EditorGUILayout.PropertyField(sceneCamera);
            EditorGUILayout.PropertyField(sphereTransform);

            var (mouseButton, needModifier, key) = InteractionToolsWindowUI.DrawInputSettings(
                selectionMouseButton.intValue,
                requireModifier.boolValue,
                (InteractionManager.ModifierKey)modifierKey.enumValueIndex
            );

            if (mouseButton != selectionMouseButton.intValue) selectionMouseButton.intValue = mouseButton;
            if (needModifier != requireModifier.boolValue) requireModifier.boolValue = needModifier;
            if ((int)key != modifierKey.enumValueIndex) modifierKey.enumValueIndex = (int)key;

            _managerSO.ApplyModifiedProperties();
        }

        /// <summary>
        /// Draws visualization settings from the settings asset.
        /// </summary>
        private void DrawVisualizationSettings() {
            if (_settingsSO == null) return;

            _settingsSO.Update();

            SerializedProperty projection = _settingsSO.FindProperty("ProjectionType");
            SerializedProperty entity = _settingsSO.FindProperty("EntityType");
            SerializedProperty centralMeridian = _settingsSO.FindProperty("CentralMeridianOffset");

            var (newProjection, newEntity, newCentralMeridian) = InteractionToolsWindowUI.DrawVisualization(
                (SphereProjectionType)projection.enumValueIndex,
                (EntityType)entity.enumValueIndex,
                centralMeridian.doubleValue
            );

            projection.enumValueIndex = (int)newProjection;
            entity.enumValueIndex = (int)newEntity;
            centralMeridian.doubleValue = newCentralMeridian;

            _settingsSO.ApplyModifiedProperties();
        }

        /// <summary>
        /// Draws grid settings from the settings asset.
        /// </summary>
        private void DrawGridSettings() {
            if (_settingsSO == null) return;

            _settingsSO.Update();

            SerializedProperty usePlanetSettings = _settingsSO.FindProperty("UsePlanetSettings");
            SerializedProperty resolution = _settingsSO.FindProperty("Resolution");
            SerializedProperty radius = _settingsSO.FindProperty("Radius");

            bool usePlanet = usePlanetSettings.boolValue;
            int displayResolution = resolution.intValue;
            float displayRadius = radius.floatValue;

            if (usePlanet) {
                var planetSettings = PlanetSettings.GetInstance();
                displayResolution = planetSettings.GetResolution();
                displayRadius = planetSettings.GetRadius();
            }

            var (newUsePlanet, newResolution, newRadius) = InteractionToolsWindowUI.DrawGridSettings(
                usePlanet,
                displayResolution,
                displayRadius
            );

            if (newUsePlanet != usePlanetSettings.boolValue) usePlanetSettings.boolValue = newUsePlanet;
            if (!newUsePlanet) {
                resolution.intValue = newResolution;
                radius.floatValue = newRadius;
            }

            _settingsSO.ApplyModifiedProperties();
        }

        /// <summary>
        /// Draws region settings from the settings asset.
        /// </summary>
        private void DrawRegionSettings() {
            if (_settingsSO == null) return;

            _settingsSO.Update();

            SerializedProperty mode = _settingsSO.FindProperty("RegionMode");
            SerializedProperty growthRadius = _settingsSO.FindProperty("GrowthRadius");
            SerializedProperty growthRandomness = _settingsSO.FindProperty("GrowthRandomness");
            SerializedProperty seed = _settingsSO.FindProperty("Seed");

            var (newMode, newRadius, newRandomness, newSeed) = InteractionToolsWindowUI.DrawRegionSettings(
                (CellRegionSpec.RegionMode)mode.enumValueIndex,
                growthRadius.intValue,
                growthRandomness.doubleValue,
                seed.intValue
            );

            mode.enumValueIndex = (int)newMode;
            growthRadius.intValue = newRadius;
            growthRandomness.doubleValue = newRandomness;
            seed.intValue = newSeed;

            _settingsSO.ApplyModifiedProperties();
        }

        /// <summary>
        /// Draws brush preview toggle.
        /// </summary>
        private void DrawBrushSettings() {
            bool newPreview = InteractionToolsWindowUI.DrawBrushPreviewToggle(_brushPreviewEnabled);
            if (newPreview != _brushPreviewEnabled) {
                _brushPreviewEnabled = newPreview;
                if (!_brushPreviewEnabled) _manager?.ClearHover();
            }
        }

        #endregion

        #region Actions

        /// <summary>
        /// Attempts to auto-fill manager/controller/settings from the scene or assets.
        /// </summary>
        private void AutoFindTargets() {
            _manager ??= FindFirstObjectByType<InteractionManager>();
            _settings ??= _manager != null ? _manager.settings : InteractionSettings.GetInstance();
        }

        /// <summary>
        /// Pings the currently assigned targets in the hierarchy/project.
        /// </summary>
        private void PingTargets() {
            if (_manager != null) EditorGUIUtility.PingObject(_manager);
            if (_settings != null) EditorGUIUtility.PingObject(_settings);
        }

        /// <summary>
        /// Clears the current selection by temporarily disabling the controller.
        /// </summary>
        private void ClearSelection() {
            if (_controller == null) return;
            bool wasEnabled = _controller.IsEnabled;
            _controller.SetEnabled(false, true);
            _controller.SetEnabled(wasEnabled, false);
        }

        /// <summary>
        /// Reloads the settings asset from disk.
        /// </summary>
        private void ReloadSettingsAsset() {
            _settings = InteractionSettings.GetInstance();
            if (_settings == null) {
                SetStatus("Could not find InteractionSettings asset at default path.", MessageType.Warning);
                return;
            }

            if (_managerSO != null) {
                _managerSO.Update();
                SerializedProperty settingsProp = _managerSO.FindProperty("settings");
                settingsProp.objectReferenceValue = _settings;
                _managerSO.ApplyModifiedProperties();
            }

            RefreshSerializedObjects();
            SetStatus("Reloaded InteractionSettings asset.", MessageType.Info);
        }

        /// <summary>
        /// Toggles editor SceneView hooks via reflection.
        /// </summary>
        private void ToggleEditorHooks() {
            _hooksEnabled = !_hooksEnabled;
            var hooksType = typeof(InteractionManager).GetNestedType("EditorHooks", BindingFlags.NonPublic);
            if (hooksType == null) {
                SetStatus("Editor hooks type not found on InteractionManager.", MessageType.Warning);
                return;
            }

            MethodInfo setEnabled = hooksType.GetMethod("SetEnabled", BindingFlags.Public | BindingFlags.Static);
            MethodInfo clearCache = hooksType.GetMethod("ClearCache", BindingFlags.Public | BindingFlags.Static);

            setEnabled?.Invoke(null, new object[] { _hooksEnabled });
            clearCache?.Invoke(null, null);

            SetStatus($"Scene hooks {(_hooksEnabled ? "enabled" : "disabled")}.", MessageType.Info);
        }

        #endregion

        #region Utilities

        /// <summary>
        /// Subscribes to controller events for auto-repaint.
        /// </summary>
        private void SubscribeToEvents() {
            if (_controller == null) return;
            _controller.SelectedRegionChanged += OnSelectionChanged;
            _controller.SelectedFeatureChanged += OnFeatureChanged;
            _controller.OnModeEntered += OnModeChanged;
            _controller.OnPolygonPointCaptured += OnPointCaptured;
        }

        /// <summary>
        /// Unsubscribes from controller events.
        /// </summary>
        private void UnsubscribeFromEvents() {
            if (_controller == null) return;
            _controller.SelectedRegionChanged -= OnSelectionChanged;
            _controller.SelectedFeatureChanged -= OnFeatureChanged;
            _controller.OnModeEntered -= OnModeChanged;
            _controller.OnPolygonPointCaptured -= OnPointCaptured;
        }

        private void OnSelectionChanged(CellRegionSpec? spec, System.Collections.Generic.HashSet<int> cells, int anchorCell, Double3 anchorPosition) => Repaint();
        private void OnFeatureChanged(Basanos.Runtime.Features.Data.Feature feature) => Repaint();
        private void OnModeChanged(InteractionController.InteractionMode mode) => Repaint();
        private void OnPointCaptured(Double3 point) => Repaint();

        /// <summary>
        /// Refreshes serialized objects for manager and settings.
        /// </summary>
        private void RefreshSerializedObjects() {
            _managerSO = _manager != null ? new SerializedObject(_manager) : null;
            _settingsSO = _settings != null ? new SerializedObject(_settings) : null;
        }

        /// <summary>
        /// Gets brush enabled state via reflection (private setter).
        /// </summary>
        private bool GetBrushEnabled() {
            if (_controller == null) return false;
            PropertyInfo prop = typeof(InteractionController).GetProperty("IsBrushEnabled");
            return prop != null && (bool)prop.GetValue(_controller);
        }

        /// <summary>
        /// Sets brush enabled state via reflection (private setter).
        /// </summary>
        private void SetBrushEnabled(bool enabled) {
            if (_controller == null) return;
            PropertyInfo prop = typeof(InteractionController).GetProperty("IsBrushEnabled");
            if (prop == null) return;
            prop.SetValue(_controller, enabled);
            if (!enabled) _manager?.ClearHover();
        }

        /// <summary>
        /// Stores a status message to render later.
        /// </summary>
        private void SetStatus(string message, MessageType type) {
            _statusMessage = message;
            _statusType = type;
            Repaint();
        }

        #endregion
    }
}

