using System;
using System.Collections.Generic;

using Basanos.Editor;
using Basanos.Runtime.Features.Analysis;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;

using UnityEditor;

using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Thin shared base for dedicated feature analysis windows.
    /// It standardizes SessionState persistence, target selection, run orchestration,
    /// shared-selection syncing, and visualization-host access without owning analysis math.
    /// </summary>
    public abstract class FeatureAnalysisWindow<TSettings, TResult, TState> : EditorWindow
        where TSettings : class, IAnalysisSettings
        where TResult : class, IAnalysisResult
        where TState : AnalysisWindowState, new() {
        private static readonly GUIContent TargetFeatureHeaderContent = new(
            "Target Feature",
            "Choose which feature or plate-like container this analysis should run against. The window keeps its own target instead of relying only on shared selection.");

        private static readonly GUIContent AdoptPrimarySelectionButtonContent = new(
            "Adopt Primary Selection",
            "Copy the current primary shared feature selection into this analysis window as its explicit target.");

        private static readonly GUIContent ClearTargetButtonContent = new(
            "Clear Target",
            "Remove the current explicit target from this analysis window and clear any stale run tied to it.");

        private static readonly GUIContent FeaturePopupContent = new(
            "Feature",
            "Pick the explicit feature or geometry-owning container that this analysis should target.");

        private static readonly GUIContent RunStatusHeaderContent = new(
            "Run Status",
            "Review the last execution envelope for this window, including target, resolution, mode, and success state.");

        private static readonly GUIContent VisualizationHeaderContent = new(
            "Visualization",
            "Show or hide scene overlays for the current successful analysis run and configure supporting display options.");

        private static readonly GUIContent ShowVisualizationButtonContent = new(
            "Show Visualization",
            "Create or refresh the scene overlay for the current successful run using the shared runtime visualization host.");

        private static readonly GUIContent HideVisualizationButtonContent = new(
            "Hide Visualization",
            "Clear the current scene overlay for this analysis without discarding the computed result in the window.");

        private TState _state;
        private Feature _selectedTargetFeature;
        private AnalysisRun<TSettings, TResult> _currentRun;
        private double _timelineValue;

        protected TState State => _state ??= LoadState();

        protected Feature SelectedTargetFeature => _selectedTargetFeature;

        protected AnalysisRun<TSettings, TResult> CurrentRun => _currentRun;

        protected TResult CurrentResult => _currentRun?.Result;

        protected bool HasRun => _currentRun != null;

        protected double TimelineValue => _timelineValue;

        protected abstract string WindowDisplayName { get; }

        protected virtual string WindowDescription => null;

        protected abstract IFeatureAnalysis<TSettings, TResult> AnalysisDefinition { get; }

        protected virtual bool SupportsVisualization => true;

        protected virtual void OnEnable() {
            titleContent = new GUIContent(WindowDisplayName);

            if (Timeline.Instance != null) {
                _timelineValue = Timeline.Instance.CurrentTime;
                Timeline.Instance.OnTimeChanged += HandleTimeChanged;
            }

            FeaturesManager.OnFeaturesRecreated += HandleFeaturesRecreated;
            if (FeaturesManager.Instance != null) {
                FeaturesManager.Instance.OnFeatureRemoved += HandleFeatureRemoved;
            }

            FeatureToolsWindowState.OnSelectionChanged += HandleSharedSelectionChanged;
            VisualizationService.OnVisualizationContextChanged += HandleVisualizationChanged;

            SyncStateWithManager();
            ResolveSelectedTargetFeature();
            OnWindowEnabled();
        }

        protected virtual void OnDisable() {
            State.SaveToSession();

            if (Timeline.Instance != null) {
                Timeline.Instance.OnTimeChanged -= HandleTimeChanged;
            }

            FeaturesManager.OnFeaturesRecreated -= HandleFeaturesRecreated;
            if (FeaturesManager.Instance != null) {
                FeaturesManager.Instance.OnFeatureRemoved -= HandleFeatureRemoved;
            }

            FeatureToolsWindowState.OnSelectionChanged -= HandleSharedSelectionChanged;
            VisualizationService.OnVisualizationContextChanged -= HandleVisualizationChanged;

            OnWindowDisabled();
        }

        protected virtual void OnGUI() {
            State.ScrollPosition = EditorGUILayout.BeginScrollView(State.ScrollPosition);

            DrawHeader();
            DrawWindowContents();

            EditorGUILayout.EndScrollView();

            if (GUI.changed) {
                State.SaveToSession();
            }
        }

        protected abstract void DrawWindowContents();

        protected virtual void OnWindowEnabled() {
        }

        protected virtual void OnWindowDisabled() {
        }

        protected virtual void OnTargetFeatureChanged(Feature previousTarget, Feature currentTarget) {
        }

        protected virtual void OnSharedSelectionChanged() {
        }

        protected virtual void OnVisualizationChanged(VisualizationContext context) {
        }

        protected virtual void OnAnalysisRunCompleted(AnalysisRun<TSettings, TResult> run) {
        }

        protected virtual void OnAnalysisRunCleared() {
        }

        protected virtual bool IsValidTargetFeature(Feature feature) {
            return AnalysisWindowFeatureTargets.IsSupportedTargetFeature(feature);
        }

        protected bool DrawTargetFeatureSection(string helpText = null) {
            State.TargetSelectionFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(
                State.TargetSelectionFoldout,
                TargetFeatureHeaderContent);

            bool changed = false;

            if (State.TargetSelectionFoldout) {
                if (!string.IsNullOrEmpty(helpText)) {
                    EditorGUILayout.HelpBox(helpText, MessageType.Info);
                }

                FeaturesManager manager = FeaturesManager.Instance;
                if (manager == null) {
                    EditorGUILayout.HelpBox("FeaturesManager is not available.", MessageType.Warning);
                } else {
                    Feature sharedTarget = AnalysisWindowFeatureTargets.GetPrimarySharedSelectionTarget(manager);
                    using (new EditorGUILayout.HorizontalScope()) {
                        using (new EditorGUI.DisabledGroupScope(sharedTarget == null ||
                                                                sharedTarget == SelectedTargetFeature)) {
                            if (GUILayout.Button(AdoptPrimarySelectionButtonContent)) {
                                changed = SetSelectedTargetFeature(sharedTarget);
                            }
                        }

                        using (new EditorGUI.DisabledGroupScope(SelectedTargetFeature == null)) {
                            if (GUILayout.Button(ClearTargetButtonContent)) {
                                changed = SetSelectedTargetFeature(null);
                            }
                        }
                    }

                    if (sharedTarget == null) {
                        EditorGUILayout.HelpBox(
                            "Shared feature selection does not currently point at a geometry feature or a container with geometry descendants.",
                            MessageType.None);
                    } else {
                        EditorGUILayout.LabelField(
                            "Primary Shared Selection",
                            AnalysisWindowFeatureTargets.GetDisplayName(sharedTarget, _timelineValue),
                            EditorStyles.miniLabel);
                    }

                    List<Feature> candidates = AnalysisWindowFeatureTargets.GetSupportedTargetFeatures(manager);
                    if (candidates.Count == 0) {
                        EditorGUILayout.HelpBox(
                            "No geometry features or geometry-owning containers are available for analysis.",
                            MessageType.Info);
                    } else {
                        string[] names = new string[candidates.Count + 1];
                        names[0] = "-- Select Feature --";

                        int selectedIndex = 0;
                        for (int i = 0; i < candidates.Count; i++) {
                            Feature candidate = candidates[i];
                            names[i + 1] = AnalysisWindowFeatureTargets.GetDisplayName(candidate, _timelineValue);
                            if (SelectedTargetFeature != null && candidate.ID == SelectedTargetFeature.ID) {
                                selectedIndex = i + 1;
                            }
                        }

                        EditorGUI.BeginChangeCheck();
                        int newIndex = EditorGUILayout.Popup(FeaturePopupContent, selectedIndex, names);
                        if (EditorGUI.EndChangeCheck()) {
                            Feature newTarget = newIndex > 0 ? candidates[newIndex - 1] : null;
                            changed = SetSelectedTargetFeature(newTarget) || changed;
                        }
                    }
                }

                if (SelectedTargetFeature != null) {
                    string selectionSummary = string.Format(
                        "Current target: {0}",
                        AnalysisWindowFeatureTargets.GetDisplayName(SelectedTargetFeature, _timelineValue));
                    EditorGUILayout.HelpBox(selectionSummary, MessageType.None);
                } else {
                    EditorGUILayout.HelpBox(
                        "Choose a geometry feature or container feature with geometry descendants before running the analysis.",
                        MessageType.None);
                }
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
            return changed;
        }

        protected void DrawRunStatusSection() {
            State.RunStatusFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(State.RunStatusFoldout, RunStatusHeaderContent);

            if (State.RunStatusFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                if (_currentRun == null) {
                    EditorGUILayout.HelpBox("No analysis run has been executed in this window yet.", MessageType.Info);
                } else {
                    EditorGUILayout.LabelField("Analysis", _currentRun.Metadata.DisplayName);
                    EditorGUILayout.LabelField(
                        "Target",
                        AnalysisWindowFeatureTargets.GetDisplayName(_currentRun.TargetFeature, _timelineValue));
                    EditorGUILayout.LabelField("Resolution", _currentRun.Context.Resolution.ToString());
                    EditorGUILayout.LabelField("Mode", _currentRun.Context.IsPlayMode ? "Play mode" : "Edit mode");
                    EditorGUILayout.LabelField("Executed", _currentRun.ExecutedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"));

                    if (_currentRun.Result.Success) {
                        EditorGUILayout.HelpBox("Analysis completed successfully.", MessageType.Info);
                    } else {
                        string error = string.IsNullOrEmpty(_currentRun.Result.ErrorMessage)
                            ? "The analysis reported a failure without an error message."
                            : _currentRun.Result.ErrorMessage;
                        EditorGUILayout.HelpBox(error, MessageType.Error);
                    }
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        protected void DrawVisualizationSection(Action drawVisualizationOptions, Action showVisualization, Action hideVisualization) {
            if (!SupportsVisualization) {
                return;
            }

            State.VisualizationFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(State.VisualizationFoldout, VisualizationHeaderContent);

            if (State.VisualizationFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                if (_currentRun == null || !_currentRun.Result.Success) {
                    EditorGUILayout.HelpBox("Run the analysis successfully before showing a visualization.", MessageType.Info);
                } else {
                    using (new EditorGUILayout.HorizontalScope()) {
                        GUIContent buttonContent = State.ShowVisualization
                            ? HideVisualizationButtonContent
                            : ShowVisualizationButtonContent;
                        if (GUILayout.Button(buttonContent, GUILayout.Height(24f))) {
                            State.ShowVisualization = !State.ShowVisualization;
                            if (State.ShowVisualization) {
                                showVisualization?.Invoke();
                            } else {
                                hideVisualization?.Invoke();
                            }
                        }
                    }

                    drawVisualizationOptions?.Invoke();
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        protected bool SetSelectedTargetFeature(Feature feature, bool clearRun = true) {
            if (feature != null && !IsValidTargetFeature(feature)) {
                return false;
            }

            Feature previousTarget = _selectedTargetFeature;
            string previousId = previousTarget?.ID;
            string nextId = feature?.ID;
            if (string.Equals(previousId, nextId, StringComparison.Ordinal)) {
                return false;
            }

            _selectedTargetFeature = feature;
            State.SelectedTargetFeatureId = nextId;

            if (clearRun) {
                ClearCurrentRun();
            }

            OnTargetFeatureChanged(previousTarget, feature);
            Repaint();
            return true;
        }

        protected AnalysisRun<TSettings, TResult> RunAnalysis(TSettings settings) {
            if (SelectedTargetFeature == null) {
                throw new InvalidOperationException("A target feature must be selected before running the analysis.");
            }

            AnalysisContext context = AnalysisRunner.CreateCurrentContext(_timelineValue);
            _currentRun = AnalysisRunner.Run(AnalysisDefinition, SelectedTargetFeature, settings, context);

            OnAnalysisRunCompleted(_currentRun);
            Repaint();
            return _currentRun;
        }

        protected void SetCurrentRun(AnalysisRun<TSettings, TResult> run) {
            _currentRun = run;
            Repaint();
        }

        protected void ClearCurrentRun() {
            if (_currentRun == null) {
                return;
            }

            _currentRun = null;
            OnAnalysisRunCleared();
            Repaint();
        }

        protected bool TryRenderVisualization<TVisualizer, TOptions>(TOptions options, string childName = null)
            where TVisualizer : MonoBehaviour, IAnalysisVisualizer<TSettings, TResult, TOptions> {
            if (_currentRun == null || !_currentRun.Result.Success) {
                return false;
            }

            if (!TryGetVisualizationHost(out AnalysisVisualizationHost host, out AnalysisVisualizationContext context)) {
                return false;
            }

            host.Render<TVisualizer, TSettings, TResult, TOptions>(_currentRun, options, context, childName);
            SceneView.RepaintAll();
            return true;
        }

        protected void ClearVisualization() {
            if (!TryGetVisualizationHost(out AnalysisVisualizationHost host, out _)) {
                return;
            }

            host.Clear(AnalysisDefinition.Metadata.Id);
            SceneView.RepaintAll();
        }

        protected bool TryGetVisualizationHost(out AnalysisVisualizationHost host, out AnalysisVisualizationContext context) {
            host = null;
            context = default;

            KinematicsVisualization visualization = KinematicsVisualization.Instance;
            Feature targetFeature = _currentRun?.TargetFeature ?? SelectedTargetFeature;

            if (visualization == null || targetFeature == null) {
                return false;
            }

            VisualizationContext visualizationContext = VisualizationService.GetCurrentContext();

            host = visualization.GetAnalysisVisualizationHost();
            context = new AnalysisVisualizationContext(
                targetFeature,
                _currentRun?.Context.Resolution ?? visualizationContext.Resolution,
                visualizationContext);
            return host != null;
        }

        private TState LoadState() {
            TState state = new();
            state.LoadFromSession();
            return state;
        }

        private void ResolveSelectedTargetFeature() {
            FeaturesManager manager = FeaturesManager.Instance;
            if (manager == null || string.IsNullOrEmpty(State.SelectedTargetFeatureId)) {
                _selectedTargetFeature = null;
                return;
            }

            Feature feature = manager.FindFeatureById(State.SelectedTargetFeatureId);
            _selectedTargetFeature = IsValidTargetFeature(feature) ? feature : null;
            if (_selectedTargetFeature == null) {
                State.SelectedTargetFeatureId = null;
            }
        }

        private void SyncStateWithManager() {
            State.SyncWithManager(FeaturesManager.Instance);
        }

        private void DrawHeader() {
            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField(WindowDisplayName, EditorStyles.boldLabel);
            if (!string.IsNullOrEmpty(WindowDescription)) {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(WindowDescription, MessageType.Info);
            }

            EditorGUILayout.Space(4f);
            VisualizationReadoutGUI.DrawProjectionBanner(
                "This analysis window reads projection, central meridian, and projection equator from the shared visualization subsystem. Change them in Tools > Planet > Visualization so analysis overlays, hit-testing, and the planet stay aligned.");
            EditorGUILayout.Space(8f);
        }

        private void HandleTimeChanged(double timeMa) {
            _timelineValue = timeMa;
            Repaint();
        }

        private void HandleFeaturesRecreated() {
            SyncStateWithManager();
            Feature previousTarget = _selectedTargetFeature;
            string previousTargetId = _selectedTargetFeature?.ID;
            ResolveSelectedTargetFeature();

            // Recreated features may point to a new object graph or remove the previous target entirely.
            // Clear the current run so the window does not keep showing stale conclusions or overlays.
            if (_currentRun != null) {
                ClearCurrentRun();
            }

            if (!string.Equals(previousTargetId, _selectedTargetFeature?.ID, StringComparison.Ordinal)) {
                OnTargetFeatureChanged(previousTarget, _selectedTargetFeature);
            }

            Repaint();
        }

        private void HandleFeatureRemoved(string featureId) {
            if (string.IsNullOrEmpty(featureId)) {
                SetSelectedTargetFeature(null);
                return;
            }

            if (SelectedTargetFeature != null &&
                string.Equals(SelectedTargetFeature.ID, featureId, StringComparison.Ordinal)) {
                SetSelectedTargetFeature(null);
            }
        }

        private void HandleSharedSelectionChanged() {
            OnSharedSelectionChanged();
            Repaint();
        }

        private void HandleVisualizationChanged(VisualizationContext context) {
            OnVisualizationChanged(context);
            Repaint();
        }
    }
}
