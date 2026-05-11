using System;

using Basanos.Editor;
using Basanos.Runtime.Features.Analysis;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;

using UnityEditor;

using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Thin shared base for dedicated whole-planet analysis windows.
    /// It mirrors the shared feature-analysis execution envelope, but intentionally omits
    /// target-selection UI because whole-planet analyses run against the current planetary state.
    /// </summary>
    public abstract class PlanetAnalysisWindow<TSettings, TResult, TState> : EditorWindow
        where TSettings : class, IAnalysisSettings
        where TResult : class, IAnalysisResult
        where TState : AnalysisWindowState, new() {
        private static readonly GUIContent RunStatusHeaderContent = new(
            "Run Status",
            "Review the last execution envelope for this whole-planet analysis, including subject, resolution, mode, and success state.");

        private static readonly GUIContent VisualizationHeaderContent = new(
            "Visualization",
            "Show or hide scene overlays for the current successful whole-planet analysis run and configure supporting display options.");

        private static readonly GUIContent ShowVisualizationButtonContent = new(
            "Show Visualization",
            "Create or refresh the scene overlay for the current successful run using the shared runtime visualization host.");

        private static readonly GUIContent HideVisualizationButtonContent = new(
            "Hide Visualization",
            "Clear the current scene overlay for this analysis without discarding the computed result in the window.");

        private TState _state;
        private AnalysisRun<TSettings, TResult> _currentRun;
        private double _timelineValue;

        protected TState State => _state ??= LoadState();

        protected AnalysisRun<TSettings, TResult> CurrentRun => _currentRun;

        protected TResult CurrentResult => _currentRun?.Result;

        protected bool HasRun => _currentRun != null;

        protected double TimelineValue => _timelineValue;

        protected abstract string WindowDisplayName { get; }

        protected virtual string WindowDescription => null;

        protected abstract IPlanetAnalysis<TSettings, TResult> AnalysisDefinition { get; }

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

            PlanetSettings.OnResolutionChanged += HandleResolutionChanged;
            VisualizationService.OnVisualizationContextChanged += HandleVisualizationChanged;

            State.SyncWithManager(FeaturesManager.Instance);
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

            PlanetSettings.OnResolutionChanged -= HandleResolutionChanged;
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

        protected virtual void OnVisualizationChanged(VisualizationContext context) {
        }

        protected virtual void OnAnalysisRunCompleted(AnalysisRun<TSettings, TResult> run) {
        }

        protected virtual void OnAnalysisRunCleared() {
        }

        protected void DrawRunStatusSection() {
            State.RunStatusFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(State.RunStatusFoldout, RunStatusHeaderContent);

            if (State.RunStatusFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                if (_currentRun == null) {
                    EditorGUILayout.HelpBox("No analysis run has been executed in this window yet.", MessageType.Info);
                } else {
                    EditorGUILayout.LabelField("Analysis", _currentRun.Metadata.DisplayName);
                    EditorGUILayout.LabelField("Subject", "Whole planet");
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

        protected AnalysisRun<TSettings, TResult> RunAnalysis(TSettings settings) {
            AnalysisContext context = AnalysisRunner.CreateCurrentContext(_timelineValue);
            _currentRun = AnalysisRunner.Run(AnalysisDefinition, settings, context);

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
            if (visualization == null) {
                return false;
            }

            VisualizationContext visualizationContext = VisualizationService.GetCurrentContext();
            host = visualization.GetAnalysisVisualizationHost();
            context = new AnalysisVisualizationContext(
                null,
                _currentRun?.Context.Resolution ?? visualizationContext.Resolution,
                visualizationContext);
            return host != null;
        }

        private TState LoadState() {
            TState state = new();
            state.LoadFromSession();
            return state;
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
            State.SyncWithManager(FeaturesManager.Instance);
            ClearCurrentRun();
            Repaint();
        }

        private void HandleFeatureRemoved(string _) {
            ClearCurrentRun();
        }

        private void HandleResolutionChanged(int _) {
            ClearCurrentRun();
        }

        private void HandleVisualizationChanged(VisualizationContext context) {
            OnVisualizationChanged(context);
            Repaint();
        }
    }
}
