using System;
using System.Collections.Generic;

using Basanos.Runtime.Features;
using Basanos.Runtime.Features.Analysis;
using Basanos.Runtime.Features.Analysis.SupercontinentBreakup;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.AppliedMotion;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Planet.Coloring;
using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Planet;

using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Dedicated whole-planet editor shell for Supercontinent Breakup.
    /// This cut builds the planet-wide transmitted field and visualizes transmitted motion
    /// plus optional composition delta fills.
    /// </summary>
    public sealed class SupercontinentBreakupAnalysisWindow
        : PlanetAnalysisWindow<
            SupercontinentBreakupAnalysisSettings,
            SupercontinentBreakupAnalysisResult,
            SupercontinentBreakupAnalysisWindowState> {
        private static readonly SupercontinentBreakupAnalysis Analysis = new();

        private static readonly TransmittedAppliedMotionAnalysisLevel[] TransmissionAnalysisLevelValues = {
            TransmittedAppliedMotionAnalysisLevel.TopologyOnly,
            TransmittedAppliedMotionAnalysisLevel.SimpleCompositionRetention,
            TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention
        };

        private static readonly GUIContent[] TransmissionAnalysisLevelOptions = {
            new(
                "Level 1: Topology Only",
                "Uniform topology-only transmitted motion. Motion spreads through valid neighboring-cell interfaces with no material subtype or rheology retention contrast."),
            new(
                "Level 2: Simple Composition Retention",
                "Coarse crust or lithosphere subtype controls how much motion survives crossing each neighboring-cell interface."),
            new(
                "Level 3: Rheology-Weighted Retention",
                "Continuous MaterialData properties refine interface retention inside the surfaced 0.20x to 1.00x geologically motivated clamp.")
        };

        private static readonly GUIContent AnalysisHeaderContent = new(
            "Analysis",
            "Run the whole-planet Supercontinent Breakup scaffold. This builds a planet-wide transmitted motion field from the current source configuration and derives neighboring-cell interface diagnostics from that field.");

        private static readonly GUIContent RunAnalysisButtonContent = new(
            "Run Planet Field Scaffold",
            "Build one whole-planet direct seed field and one whole-planet transmitted motion field using the current subduction-source convergence entries, then derive neighboring-cell interface relative-motion diagnostics.");

        private static readonly GUIContent IncludeSourceSummariesContent = new(
            "Source Summaries",
            "When enabled, the transmitted field computes per-source provenance summaries so the analysis can explain which subduction systems or drivers contribute. This can require one extra whole-planet solve per source and affects diagnostics and cost.");

        private static readonly GUIContent TransmissionAnalysisLevelContent = new(
            "Transmitted-Motion Level",
            "Select the material-assumption level for the transmitted applied-motion solve. Level 1 is topology-only and uses a uniform material-neutral medium, Level 2 uses coarse subtype resistance to differential motion, and Level 3 adds continuous rheology-weighted resistance inside the surfaced clamp. Changing this control requires rerunning the planet field.");

        private static readonly GUIContent TransmissionCompositionInfluenceContent = new(
            "Composition Influence In Transmission (x)",
            "Dimensionless sensitivity multiplier for composition-aware transmitted-motion levels. It is active for Level 2 and Level 3. 0.0x matches the Level 1 topology-only baseline, 1.0x is the standard geologically motivated heuristic for the active level, and values above 1.0x are diagnostic sensitivity exaggeration rather than calibrated physical constants. Changing this slider requires rerunning the planet field.");

        private static readonly GUIContent TransmissionRheologyRetentionMinimumContent = new(
            "Level 3 Retention Min (x)",
            "Lower bound for Level 3 rheology-weighted neighboring-cell coupling. This dimensionless clamp is a geologically motivated interpretation envelope, not a calibrated physical constant. Raising it makes weak or contrasting rheology resist differential motion more strongly; changing it requires rerunning the planet field.");

        private static readonly GUIContent TransmissionRheologyRetentionMaximumContent = new(
            "Level 3 Retention Max (x)",
            "Upper bound for Level 3 rheology-weighted neighboring-cell coupling. The default 1.00x prevents rheology from coupling more strongly than the topology-only field. Lowering it reduces even favorable rheology's resistance to differential motion; changing it requires rerunning the planet field.");

        private static readonly GUIContent SubductionSettingsHeaderContent = new(
            "Subduction Sources",
            "Configure analysis-local subduction convergence rates for the identified subduction-zone sources at the current evaluation age. Each entry defaults to the authored source feature's convergence rate in cm/yr. These values affect the transmitted field for this analysis run only; they do not edit the underlying feature assets.");

        private static readonly GUIContent SubductionConvergenceRateContent = new(
            "Convergence (cm/yr)",
            "Analysis-local trench-normal convergence rate used for this identified subduction-zone source while running Supercontinent Breakup. The default comes from the authored SubductionZoneData on the feature. Rollback and trench-parallel shear remain authored on the source feature.");

        private static readonly GUIContent MinimumInterfaceRelativeMotionContent = new(
            "Minimum Interface Relative Motion (cm/yr)",
            "Minimum transmitted-motion difference across a neighboring-cell interface before it is treated as a meaningful interface diagnostic. Scientific control.");

        private static readonly GUIContent RunCompositionDeltaDiagnosticContent = new(
            "Composition Delta Diagnostic",
            "When enabled, the run also solves a Level 1 topology-only transmitted field using the same source state, compares it against the active transmitted-motion level, and reports vector delta plus direction-change counts. Scientific diagnostic; this increases run cost.");

        private static readonly GUIContent CompositionDeltaDirectionThresholdContent = new(
            "Direction Change Threshold (degrees)",
            "Unsigned motion-direction change threshold used by the composition delta diagnostic. Cells whose Level 1 baseline and active-level transmitted directions differ by more than this value are counted when both vectors have a stable non-zero direction.");

        private static readonly GUIContent CompositionDeltaFillMinimumVectorDeltaContent = new(
            "Delta Fill Minimum (cm/yr)",
            "Minimum vector difference between the Level 1 baseline and active-level transmitted fields before a cell is included in the optional composition delta cell fill. This threshold prevents tiny numerical changes from appearing as meaningful map cells.");

        private static readonly GUIContent AssumptionsHeaderContent = new(
            "Assumptions",
            "Review what this current whole-planet shell computes, including transmitted-field assumptions, neighboring-cell interface diagnostics, and display/readability constants.");

        private static readonly GUIContent SummaryHeaderContent = new(
            "Whole-Planet Summary",
            "Review current planet material coverage, transmitted field metrics, neighboring-cell interface diagnostics, average cell area, and the meaning of the current analysis-owned visualization layers.");

        private static readonly GUIContent ShowPlanetTransmittedMotionArrowsContent = new(
            "Show Transmitted Motion Field",
            "Render display-only motion arrows for the current whole-planet transmitted field. Arrow direction follows tangential transmitted motion, arrow color encodes local motion angle, and arrow length is either normalized for readability or scaled against the selected reference speed in cm/yr. This changes visualization only; it does not recompute the field.");

        private static readonly GUIContent ShowPlanetTransmittedMotionArrowsForOceanicCrustOnlyContent = new(
            "Oceanic Crust Only",
            "When enabled, transmitted motion arrows are limited to cells whose current MaterialData resolves as oceanic crust. This is a display filter only; it does not change the transmitted field or interface diagnostics.");

        private static readonly GUIContent ShowZeroMagnitudeTransmittedMotionArrowsContent = new(
            "Show Zero Magnitude Arrows",
            "When enabled in Normalized arrow length mode, cells whose stored transmitted speed is zero still draw a direction-only arrow when the solve preserved a stored direction. Zero-speed arrows are hidden in Reference-Speed Scaled mode because a scaled zero-speed arrow would have no physical display length.");

        private static readonly GUIContent ArrowLengthModeContent = new(
            "Arrow Length Mode",
            "Choose whether transmitted motion arrows all use one normalized average-cell diameter for readability, or scale non-zero arrows by transmitted speed relative to the reference speed in cm/yr. Zero-magnitude arrows are available only in Normalized mode. This changes display only.");

        private static readonly GUIContent ArrowReferenceSpeedContent = new(
            "Reference Speed (cm/yr)",
            "Reference speed used when Arrow Length Mode is Scaled To Reference Speed. Arrows at this transmitted speed draw at one average-cell diameter; faster arrows lengthen up to the capped display multiplier, and slower arrows shorten. Display/readability constant.");

        private static readonly GUIContent ArrowCellPercentageContent = new(
            "Arrow Coverage (%)",
            "Percentage of eligible cells requested for transmitted motion arrows. Eligible means all planet cells, or oceanic cells when Oceanic Crust Only is enabled. The analysis orders candidate cells from subduction-proximal and direct-influence-rich toward more distant cells, then keeps this prefix. At 100%, every eligible cell is requested and should draw in Normalized mode when stored direction data exists. Higher percentages show denser coverage but can reduce readability. Display/readability control.");

        private static readonly GUIContent ShowCompositionDeltaFillsContent = new(
            "Show Composition Delta Fills",
            "Paint cells where the composition delta diagnostic found that the active-level transmitted motion differs from the Level 1 topology-only baseline by at least the surfaced delta fill minimum in cm/yr. This is a diagnostic cell fill; it does not recompute transmission.");

        protected override string WindowDisplayName => "Supercontinent Breakup";

        protected override string WindowDescription =>
            "Whole-planet shell for Supercontinent Breakup. This cut runs without shared feature selection, builds a planet-wide transmitted motion field, derives neighboring-cell interface diagnostics, and visualizes transmitted motion with optional composition delta fills.";

        protected override IPlanetAnalysis<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult>
            AnalysisDefinition => Analysis;

        [MenuItem("Tools/Features/Analyses/Supercontinent Breakup Analysis")]
        public static void ShowWindow() {
            SupercontinentBreakupAnalysisWindow window =
                GetWindow<SupercontinentBreakupAnalysisWindow>("Supercontinent Breakup");
            window.minSize = new Vector2(460f, 520f);
            window.Show();
        }

        protected override void OnWindowEnabled() {
            minSize = new Vector2(460f, 520f);
        }

        protected override void OnWindowDisabled() {
            ClearVisualization();
            SupercontinentBreakupSurfaceState.Clear();
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.AnalysisActivationChanged);
            SceneView.RepaintAll();
        }

        protected override void OnVisualizationChanged(VisualizationContext context) {
            if (State.ShowVisualization) {
                RenderVisualization();
            }
        }

        protected override void OnAnalysisRunCompleted(
            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> run) {
            if (State.ShowVisualization) {
                RenderVisualization();
            }
        }

        protected override void OnAnalysisRunCleared() {
            State.ShowVisualization = false;
            ClearVisualization();
            SupercontinentBreakupSurfaceState.Clear();
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.AnalysisActivationChanged);
        }

        protected override void DrawWindowContents() {
            DrawAnalysisSection();

            EditorGUILayout.Space(8f);
            DrawSubductionSettingsSection();

            EditorGUILayout.Space(8f);
            DrawAssumptionsSection();

            if (CurrentResult != null && CurrentResult.Success) {
                EditorGUILayout.Space(8f);
                DrawSummarySection();

                EditorGUILayout.Space(8f);
                DrawVisualizationSection(DrawVisualizationOptions, RenderVisualization, HideVisualization);
            }

            EditorGUILayout.Space(8f);
            DrawRunStatusSection();
        }

        private void DrawAnalysisSection() {
            State.AnalysisSectionFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(
                State.AnalysisSectionFoldout,
                AnalysisHeaderContent);

            if (State.AnalysisSectionFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.HelpBox(
                    "This scaffold builds one direct applied-motion seed field, then one planet-wide transmitted applied-motion field in cm/yr using the current analysis-local subduction-source convergence entries. Neighboring-cell interface diagnostics are derived directly from that transmitted field.",
                    MessageType.Info);
                EditorGUILayout.HelpBox(
                    $"Current evaluation age: {TimelineValue:F2} Ma. The source inventory and transmitted field follow the current timeline context.",
                    MessageType.None);
                State.IncludeSourceSummaries = EditorGUILayout.Toggle(
                    IncludeSourceSummariesContent,
                    State.IncludeSourceSummaries);
                if (State.IncludeSourceSummaries) {
                    EditorGUILayout.HelpBox(
                        "Source summaries are provenance diagnostics and can add one whole-planet transmitted solve per discovered source. Leave this off for ordinary field and interface exploration.",
                        MessageType.Warning);
                }

                State.TransmissionAnalysisLevel = DrawTransmissionAnalysisLevelPopup(
                    State.TransmissionAnalysisLevel);
                using (new EditorGUI.DisabledScope(
                           State.TransmissionAnalysisLevel == TransmittedAppliedMotionAnalysisLevel.TopologyOnly)) {
                    State.TransmissionCompositionInfluence = DrawCompositionInfluenceSlider(
                        TransmissionCompositionInfluenceContent,
                        State.TransmissionCompositionInfluence);
                }

                if (State.TransmissionAnalysisLevel ==
                    TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention) {
                    DrawTransmissionRheologyRetentionClampControls();
                }

                EditorGUILayout.HelpBox(
                    BuildTransmissionLevelHelp(
                        State.TransmissionAnalysisLevel,
                        State.TransmissionRheologyRetentionMinimum,
                        State.TransmissionRheologyRetentionMaximum),
                    MessageType.None);
                State.MinimumInterfaceRelativeMotionCmPerYear = Math.Max(
                    0.0d,
                    EditorGUILayout.DoubleField(
                        MinimumInterfaceRelativeMotionContent,
                        State.MinimumInterfaceRelativeMotionCmPerYear));
                State.RunCompositionDeltaDiagnostic = EditorGUILayout.Toggle(
                    RunCompositionDeltaDiagnosticContent,
                    State.RunCompositionDeltaDiagnostic);
                if (State.RunCompositionDeltaDiagnostic) {
                    State.CompositionDeltaDirectionThresholdDegrees = Math.Max(
                        0.0d,
                        EditorGUILayout.DoubleField(
                            CompositionDeltaDirectionThresholdContent,
                            State.CompositionDeltaDirectionThresholdDegrees));
                    State.CompositionDeltaFillMinimumVectorDeltaCmPerYear = Math.Max(
                        0.0d,
                        EditorGUILayout.DoubleField(
                            CompositionDeltaFillMinimumVectorDeltaContent,
                            State.CompositionDeltaFillMinimumVectorDeltaCmPerYear));
                    EditorGUILayout.HelpBox(
                        "This comparison runs one extra Level 1 topology-only transmitted solve and compares it to the active transmitted-motion level using the same source state. Mean and peak vector delta are reported in cm/yr; direction-change counts use the degree threshold above.",
                        MessageType.None);
                }

                if (HasPendingTransmissionLevelChange(
                        out TransmittedAppliedMotionAnalysisLevel currentRunAnalysisLevel,
                        out TransmittedAppliedMotionAnalysisLevel pendingAnalysisLevel)) {
                    EditorGUILayout.HelpBox(
                        $"Pending transmitted-motion level differs from the current run. Last run used {DescribeTransmissionAnalysisLevel(currentRunAnalysisLevel)}. The selector is set to {DescribeTransmissionAnalysisLevel(pendingAnalysisLevel)}. Run Planet Field Scaffold again to rebuild the transmitted field and neighboring-cell interface diagnostics.",
                        MessageType.Warning);
                }

                if (HasPendingTransmissionCompositionChange(
                        out double currentRunCompositionInfluence,
                        out double pendingCompositionInfluence)) {
                    EditorGUILayout.HelpBox(
                        $"Pending transmission composition influence differs from the current run. Last run used {DescribeCompositionInfluence(currentRunCompositionInfluence)}. The slider is set to {DescribeCompositionInfluence(pendingCompositionInfluence)}. Run Planet Field Scaffold again to rebuild the transmitted field and neighboring-cell interface diagnostics.",
                        MessageType.Warning);
                }

                if (HasPendingTransmissionRheologyRetentionChange(
                        out double currentRunRheologyMinimum,
                        out double currentRunRheologyMaximum,
                        out double pendingRheologyMinimum,
                        out double pendingRheologyMaximum)) {
                    EditorGUILayout.HelpBox(
                        $"Pending Level 3 rheology-retention clamp differs from the current run. Last run used {currentRunRheologyMinimum:F2}x to {currentRunRheologyMaximum:F2}x. The pending assumption is {pendingRheologyMinimum:F2}x to {pendingRheologyMaximum:F2}x. Run Planet Field Scaffold again to rebuild the transmitted field and neighboring-cell interface diagnostics.",
                        MessageType.Warning);
                }

                if (HasPendingCompositionDeltaDiagnosticChange()) {
                    EditorGUILayout.HelpBox(
                        "Pending composition delta diagnostic settings differ from the current run. The current transmitted field and neighboring-cell interface diagnostics remain readable, but rerun Planet Field Scaffold to refresh the Level 1 baseline comparison and its cell fill threshold.",
                        MessageType.Warning);
                }

                if (GUILayout.Button(RunAnalysisButtonContent, GUILayout.Height(30f))) {
                    RunBreakupScaffold();
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawSubductionSettingsSection() {
            SyncSubductionZoneConvergenceEntries();

            State.SubductionSettingsFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(
                State.SubductionSettingsFoldout,
                SubductionSettingsHeaderContent);

            if (State.SubductionSettingsFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.HelpBox(
                    "The current applied-motion stack reads subduction convergence from each authored subduction-zone feature. In the runtime source data, the default field initializer is 5.0 cm/yr on SubductionZoneData.ConvergenceRate, but each feature may already carry a different authored value. The entries below let this analysis override only convergence locally for the current run; rollback and trench-parallel shear still follow the authored source feature.",
                    MessageType.Info);

                if (State.SubductionZoneConvergenceEntries == null ||
                    State.SubductionZoneConvergenceEntries.Count == 0) {
                    EditorGUILayout.HelpBox(
                        $"No active subduction-zone sources were identified at {TimelineValue:F2} Ma, so there are no analysis-local convergence entries to configure for this run.",
                        MessageType.None);
                } else {
                    EditorGUILayout.LabelField(
                        "Identified subduction zones",
                        State.SubductionZoneConvergenceEntries.Count.ToString());
                    EditorGUILayout.LabelField(
                        "Analysis-local overrides",
                        CountActiveSubductionZoneOverrides(State.SubductionZoneConvergenceEntries).ToString());

                    EditorGUI.BeginChangeCheck();
                    for (int index = 0; index < State.SubductionZoneConvergenceEntries.Count; index++) {
                        SupercontinentBreakupSubductionZoneConvergenceEntry entry =
                            State.SubductionZoneConvergenceEntries[index];
                        if (entry == null) {
                            continue;
                        }

                        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                        EditorGUILayout.LabelField(
                            entry.SourceLabel ?? "Subduction Zone",
                            EditorStyles.boldLabel);
                        EditorGUILayout.LabelField("Source ID", entry.SourceId ?? "Unavailable");
                        entry.ConfiguredConvergenceRateCmPerYear = Math.Max(
                            0d,
                            EditorGUILayout.DoubleField(
                                SubductionConvergenceRateContent,
                                entry.ConfiguredConvergenceRateCmPerYear));
                        EditorGUILayout.LabelField(
                            "Authored default",
                            $"{entry.AuthoredConvergenceRateCmPerYear:F2} cm/yr");
                        EditorGUILayout.LabelField(
                            "Current mode",
                            entry.UsesAnalysisOverride
                                ? $"Analysis override active ({entry.ConfiguredConvergenceRateCmPerYear:F2} cm/yr)"
                                : "Using authored feature value");
                        EditorGUILayout.EndVertical();
                    }

                    if (EditorGUI.EndChangeCheck()) {
                        Repaint();
                    }
                }

                if (HasPendingSubductionConvergenceChange(
                        out int currentRunSubductionZoneCount,
                        out int currentRunOverrideCount,
                        out int pendingSubductionZoneCount,
                        out int pendingOverrideCount)) {
                    EditorGUILayout.HelpBox(
                        $"Pending subduction-source convergence settings differ from the current run. Last run used {currentRunOverrideCount} analysis-local overrides across {currentRunSubductionZoneCount} identified subduction zones. The current controls define {pendingOverrideCount} overrides across {pendingSubductionZoneCount} identified subduction zones. Run Planet Field Scaffold again to rebuild the transmitted field and neighboring-cell interface diagnostics with the updated convergence entries.",
                        MessageType.Warning);
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }
        private void DrawAssumptionsSection() {
            State.AssumptionsFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(
                State.AssumptionsFoldout,
                AssumptionsHeaderContent);

            if (State.AssumptionsFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("Scientific subject", "Whole planet");
                EditorGUILayout.LabelField("Motion-field architecture", "One planet-wide direct seed field, then one planet-wide transmitted field");
                EditorGUILayout.LabelField("Analysis scope", "All planet cells and neighboring-cell interfaces; no domain partitioning is produced in this cut");
                EditorGUILayout.LabelField(
                    "Transmitted-motion analysis level",
                    ResolveAssumptionsTransmissionAnalysisLevelLabel());
                EditorGUILayout.LabelField(
                    "Transmission composition influence",
                    ResolveAssumptionsTransmissionCompositionModeLabel());
                EditorGUILayout.LabelField(
                    "Level 3 rheology retention clamp",
                    ResolveAssumptionsRheologyRetentionClampLabel());
                EditorGUILayout.LabelField(
                    "Minimum interface relative motion",
                    $"{ResolveEffectiveMinimumInterfaceRelativeMotionCmPerYear():F2} cm/yr (geologically motivated interface diagnostic heuristic)");
                EditorGUILayout.LabelField(
                    "Composition delta diagnostic",
                    State.RunCompositionDeltaDiagnostic
                        ? $"Enabled: Level 1 topology-only comparison against {DescribeTransmissionAnalysisLevel(State.TransmissionAnalysisLevel)}"
                        : "Disabled");
                EditorGUILayout.LabelField(
                    "Composition delta direction threshold",
                    $"{State.CompositionDeltaDirectionThresholdDegrees:F1} degrees (geologically motivated diagnostic threshold)");
                EditorGUILayout.LabelField(
                    "Composition delta fill minimum",
                    $"{State.CompositionDeltaFillMinimumVectorDeltaCmPerYear:F2} cm/yr (display/readout threshold)");
                EditorGUILayout.LabelField(
                    "Subduction convergence source control",
                    $"{ResolveCurrentOrPendingSubductionZoneCount()} identified zones, {ResolveCurrentOrPendingSubductionOverrideCount()} analysis-local overrides");
                EditorGUILayout.LabelField(
                    "Source-geometry treatment",
                    "Subduction zones remain authored source geometry for this cut; the analysis does not advect or re-sample them across other ages");
                EditorGUILayout.LabelField(
                    "Visualization ownership",
                    "Transmitted-field arrow glyph mesh and optional shared planet composition delta fill");
                EditorGUILayout.LabelField("Visualization story", DescribeVisualizationStory());
                EditorGUILayout.LabelField(
                    "Arrow coverage",
                    $"{State.ArrowCellPercentage:F0}% of eligible cells requested (display/readability control)");
                bool zeroMagnitudeArrowsEffective =
                    State.ArrowLengthMode == SupercontinentBreakupArrowLengthMode.Normalized &&
                    State.ShowZeroMagnitudeTransmittedMotionArrows;
                EditorGUILayout.LabelField(
                    "Zero magnitude arrows",
                    zeroMagnitudeArrowsEffective
                        ? "Shown in Normalized mode when a raw pre-threshold direction is available (display/readability control)"
                        : State.ArrowLengthMode == SupercontinentBreakupArrowLengthMode.ScaledToReferenceSpeed
                            ? "Hidden in Reference-Speed Scaled mode because zero-speed arrows have no scaled length (display/readability control)"
                            : "Hidden even when coverage requests their cells (display/readability control)");
                EditorGUILayout.LabelField(
                    "Arrow length mode",
                    DescribeArrowLengthMode(State.ArrowLengthMode));
                EditorGUILayout.LabelField(
                    "Uniform-medium conductance",
                    $"{TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance:F2} (dimensionless Level 1 topological interface weight)");
                EditorGUILayout.LabelField(
                    "Uniform-medium interface retention",
                    $"{TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention:F2} (dimensionless Level 1 neutral retention)");
                EditorGUILayout.LabelField(
                    "Level 1 topology behavior",
                    "Uniform material-neutral neighboring-cell interfaces; material subtype and continuous rheology do not change retention");
                EditorGUILayout.LabelField(
                    "Level 2 craton-craton retention",
                    $"{TransmittedAppliedMotionMediumDefaults.Level2CratonToCratonRetention:F2} (dimensionless geologically motivated subtype-retention heuristic)");
                EditorGUILayout.LabelField(
                    "Level 2 continental-continental retention",
                    $"{TransmittedAppliedMotionMediumDefaults.Level2ContinentalToContinentalRetention:F2} (dimensionless geologically motivated subtype-retention heuristic)");
                EditorGUILayout.LabelField(
                    "Level 2 oceanic-oceanic retention",
                    $"{TransmittedAppliedMotionMediumDefaults.Level2OceanicToOceanicRetention:F2} (dimensionless geologically motivated subtype-retention heuristic)");
                EditorGUILayout.LabelField(
                    "Level 2 orogen-involved retention",
                    $"{TransmittedAppliedMotionMediumDefaults.Level2OrogenInterfaceRetention:F2} (dimensionless geologically motivated subtype-retention heuristic)");
                EditorGUILayout.LabelField(
                    "Level 2 craton contrast retention",
                    $"{TransmittedAppliedMotionMediumDefaults.Level2CratonContrastRetention:F2} (dimensionless geologically motivated subtype-retention heuristic)");
                EditorGUILayout.LabelField(
                    "Level 2 continental-oceanic retention",
                    $"{TransmittedAppliedMotionMediumDefaults.Level2ContinentalOceanicContrastRetention:F2} (dimensionless geologically motivated subtype-retention heuristic)");
                EditorGUILayout.LabelField(
                    "Level 2 retention clamp",
                    $"{TransmittedAppliedMotionMediumDefaults.Level2MinimumRetention:F2} to {TransmittedAppliedMotionMediumDefaults.Level2MaximumRetention:F2} (dimensionless diagnostic-sensitivity guard)");
                EditorGUILayout.LabelField(
                    "Level 3 rheology retention clamp visibility",
                    "Surfaced as editable Level 3 controls, summary readout, and this assumptions panel");
                EditorGUILayout.LabelField(
                    "Level 3 property weights",
                    $"strength {TransmittedAppliedMotionMediumDefaults.Level3StrengthPreservationWeight:F2}, lithosphere thickness {TransmittedAppliedMotionMediumDefaults.Level3LithosphereThicknessWeight:F2}, thermal state {TransmittedAppliedMotionMediumDefaults.Level3ThermalPreservationWeight:F2}, hydration {TransmittedAppliedMotionMediumDefaults.Level3HydrationPreservationWeight:F2} (dimensionless geologically motivated heuristic)");
                EditorGUILayout.LabelField(
                    "Level 3 stiffness and mobility weights",
                    $"stiffness {TransmittedAppliedMotionMediumDefaults.Level3StiffnessPreservationWeight:F2}, low mobility {TransmittedAppliedMotionMediumDefaults.Level3LowMobilityPreservationWeight:F2}, interface contrast penalty {TransmittedAppliedMotionMediumDefaults.Level3InterfaceContrastPenaltyWeight:F2} (dimensionless geologically motivated heuristic)");
                EditorGUILayout.LabelField(
                    "Level 3 coupling response",
                    $"neutral reference {TransmittedAppliedMotionMediumDefaults.Level3NeutralPreservationReference:F2}, strong-rheology coupling {TransmittedAppliedMotionMediumDefaults.Level3StrongRheologyPreservationWeight:F2}, weak-rheology decoupling {TransmittedAppliedMotionMediumDefaults.Level3WeakRheologyAttenuationWeight:F2} (dimensionless geologically motivated heuristic)");
                EditorGUILayout.LabelField(
                    "Level 3 craton rigidity coherence",
                    $"connected craton domains blend {TransmittedAppliedMotionMediumDefaults.Level3CratonRigidityCoherenceBlend:F2} toward one best-fit spherical rigid-motion field, including stored zero-magnitude arrow directions, at 1.0x composition influence (dimensionless geologically motivated heuristic)");
                EditorGUILayout.LabelField(
                    "Level 3 craton-stable continental transition",
                    $"{TransmittedAppliedMotionMediumDefaults.Level3CratonStableContinentalTransitionRetention:F2} minimum coupling for craton to non-orogenic continental interfaces (dimensionless geologically motivated heuristic)");
                EditorGUILayout.LabelField(
                    "Level 3 rheology inputs",
                    "MaterialData crust/lithosphere thickness in km, temperature in degrees C, hydration in ppm H2O, tensile strength/cohesion/compressive yield in MPa, stiffness, and computed mobility");
                EditorGUILayout.HelpBox(
                    "Supercontinent Breakup currently produces a transmitted motion field plus neighboring-cell interface relative-motion diagnostics. Domain partitioning overlays and centroid summaries are not produced in this cut.",
                    MessageType.Info);
                EditorGUILayout.HelpBox(
                    "The composition delta diagnostic isolates transmission composition sensitivity by solving the same source state twice: once at Level 1 Topology Only and once at the active transmitted-motion level. It reports vector delta in cm/yr and counts cells whose stable transmitted direction changes by more than the surfaced degree threshold.",
                    MessageType.None);
                EditorGUILayout.HelpBox(
                    "The transmitted motion layer shows tangential surface motion in cm/yr. Arrow direction follows transmitted motion direction, arrow color encodes local motion angle, and arrow length is either normalized for readability or scaled to the selected reference speed. Optional composition delta fills mark cells whose active-level transmitted vector differs from the Level 1 baseline by at least the surfaced cm/yr threshold.",
                    MessageType.None);
                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }
        private void DrawSummarySection() {
            SupercontinentBreakupAnalysisResult result = CurrentResult;
            if (result == null) {
                return;
            }

            State.SummaryFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(State.SummaryFoldout, SummaryHeaderContent);
            if (State.SummaryFoldout) {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawCompositionDeltaSummary(result);
                if (result.Summary.CompositionDeltaDiagnosticRequested) {
                    EditorGUILayout.Space(4f);
                }

                EditorGUILayout.LabelField("Analyzed cells", result.Summary.AnalyzedCellCount.ToString());
                EditorGUILayout.LabelField(
                    "Cells without material data",
                    result.Summary.MaterialUnavailableCellCount.ToString());
                EditorGUILayout.LabelField("Average cell area", $"{result.Summary.AverageCellAreaKm2:N0} km2");
                EditorGUILayout.LabelField(
                    "Identified subduction zones",
                    result.Summary.IdentifiedSubductionZoneCount.ToString());
                EditorGUILayout.LabelField(
                    "Analysis-local subduction overrides",
                    result.Summary.ConfiguredSubductionZoneOverrideCount.ToString());
                EditorGUILayout.LabelField(
                    "Minimum interface relative motion",
                    $"{result.Summary.MinimumInterfaceRelativeMotionCmPerYear:F2} cm/yr");
                EditorGUILayout.LabelField(
                    "Planet material cells",
                    result.Summary.HasPlanetMaterialData
                        ? result.Summary.PlanetMaterialCellCount.ToString()
                        : "Unavailable");
                EditorGUILayout.LabelField(
                    "Resolved oceanic crust cells",
                    result.Summary.HasPlanetMaterialData
                        ? result.Summary.PlanetOceanicCellCount.ToString()
                        : "Unavailable");
                EditorGUILayout.LabelField(
                    "Resolved oceanic crust share",
                    result.Summary.HasPlanetMaterialData
                        ? $"{result.Summary.PlanetOceanicCellShare * 100d:F1}%"
                        : "Unavailable");
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("Planet transmitted field", result.Summary.HasPlanetTransmittedField ? "Available" : "Unavailable");
                EditorGUILayout.LabelField(
                    "Transmission analysis level",
                    DescribeTransmissionAnalysisLevel(result.Summary.PlanetTransmittedAnalysisLevel));
                EditorGUILayout.LabelField(
                    "Transmission composition influence",
                    DescribeCompositionInfluence(result.Summary.PlanetTransmittedCompositionInfluence));
                if (result.Summary.PlanetTransmittedAnalysisLevel ==
                    TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention) {
                    EditorGUILayout.LabelField(
                        "Level 3 rheology retention clamp",
                        $"{result.Summary.PlanetTransmittedRheologyRetentionMinimum:F2}x to {result.Summary.PlanetTransmittedRheologyRetentionMaximum:F2}x");
                }

                EditorGUILayout.LabelField("Direct source inventory", result.Summary.PlanetDirectSourceCount.ToString());
                EditorGUILayout.LabelField("Direct seed samples", result.Summary.PlanetDirectSeedSampleCount.ToString());
                EditorGUILayout.LabelField("Transmitted samples", result.Summary.PlanetTransmittedSampleCount.ToString());
                EditorGUILayout.LabelField("Contributing transmitted samples", result.Summary.PlanetTransmittedContributingSampleCount.ToString());
                EditorGUILayout.LabelField(
                    "Mean transmitted speed",
                    $"{result.Summary.PlanetTransmittedMeanSpeedCmPerYear:F3} cm/yr");
                EditorGUILayout.LabelField(
                    "Peak transmitted speed",
                    $"{result.Summary.PlanetTransmittedPeakSpeedCmPerYear:F3} cm/yr");
                EditorGUILayout.LabelField(
                    "Propagation cells",
                    result.Summary.PlanetTransmittedPropagationCellCount.ToString());
                EditorGUILayout.LabelField(
                    "Missing medium cells",
                    result.Summary.PlanetTransmittedMissingMediumCellCount.ToString());
                if (!string.IsNullOrWhiteSpace(result.Summary.PlanetTransmittedFieldDiagnostic)) {
                    EditorGUILayout.HelpBox(result.Summary.PlanetTransmittedFieldDiagnostic, MessageType.None);
                }
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("Current visualization", DescribeVisualizationStory());
                DrawVisualizationSummary(result);

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawCompositionDeltaSummary(SupercontinentBreakupAnalysisResult result) {
            if (result?.Summary?.CompositionDeltaDiagnosticRequested != true) {
                return;
            }

            SupercontinentBreakupCompositionDeltaDiagnostic diagnostic = result.CompositionDeltaDiagnostic;
            EditorGUILayout.LabelField("Composition Delta Diagnostic", EditorStyles.boldLabel);
            if (diagnostic?.Available != true) {
                EditorGUILayout.HelpBox(
                    diagnostic?.DiagnosticStatus ??
                    "Composition delta diagnostic was requested, but no comparison result is available.",
                    MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField(
                "Compared transmission fields",
                $"{DescribeTransmissionAnalysisLevel(diagnostic.BaselineAnalysisLevel)} ({DescribeCompositionInfluence(diagnostic.UniformCompositionInfluence)}) vs {DescribeTransmissionAnalysisLevel(diagnostic.ComparedAnalysisLevel)} ({DescribeCompositionInfluence(diagnostic.ComparedCompositionInfluence)})");
            if (diagnostic.ComparedAnalysisLevel ==
                TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention) {
                EditorGUILayout.LabelField(
                    "Compared Level 3 clamp",
                    $"{diagnostic.ComparedRheologyRetentionMinimum:F2}x to {diagnostic.ComparedRheologyRetentionMaximum:F2}x");
            }

            EditorGUILayout.LabelField("Compared cells", diagnostic.ComparedCellCount.ToString());
            EditorGUILayout.LabelField(
                "Mean vector delta",
                $"{diagnostic.MeanVectorDeltaCmPerYear:F3} cm/yr");
            EditorGUILayout.LabelField(
                "Peak vector delta",
                $"{diagnostic.PeakVectorDeltaCmPerYear:F3} cm/yr");
            EditorGUILayout.LabelField(
                $"Cells with direction change > {diagnostic.DirectionChangeThresholdDegrees:F1} degrees",
                $"{diagnostic.DirectionChangedCellCount} of {diagnostic.DirectionComparableCellCount} direction-comparable cells");
            EditorGUILayout.LabelField(
                "Composition delta fill cells",
                $"{diagnostic.FilledCellCount} cells at >= {diagnostic.FillMinimumVectorDeltaCmPerYear:F2} cm/yr vector delta");
            if (!string.IsNullOrWhiteSpace(diagnostic.DiagnosticStatus)) {
                EditorGUILayout.HelpBox(diagnostic.DiagnosticStatus, MessageType.None);
            }
        }

        private void DrawVisualizationOptions() {
            EditorGUI.BeginChangeCheck();

            EditorGUILayout.Space(4f);
            DrawColorModeGateHelpBox();
            DrawTransmittedMotionVisualizationOptions();
            EditorGUILayout.Space(6f);
            DrawCompositionDeltaVisualizationOptions();

            if (EditorGUI.EndChangeCheck() && State.ShowVisualization) {
                RenderVisualization();
            }
        }

        private void DrawTransmittedMotionVisualizationOptions() {
            EditorGUILayout.LabelField("Transmitted Motion Field", EditorStyles.boldLabel);
            State.ShowPlanetTransmittedMotionArrows = EditorGUILayout.Toggle(
                ShowPlanetTransmittedMotionArrowsContent,
                State.ShowPlanetTransmittedMotionArrows);

            if (!State.ShowPlanetTransmittedMotionArrows) {
                EditorGUILayout.HelpBox(
                    "The transmitted motion field is currently hidden. Enable it to draw display-only arrows for the current whole-planet transmitted motion solve in cm/yr.",
                    MessageType.None);
                return;
            }

            State.ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly = EditorGUILayout.Toggle(
                ShowPlanetTransmittedMotionArrowsForOceanicCrustOnlyContent,
                State.ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly);
            State.ArrowLengthMode = (SupercontinentBreakupArrowLengthMode)EditorGUILayout.EnumPopup(
                ArrowLengthModeContent,
                State.ArrowLengthMode);

            if (State.ArrowLengthMode == SupercontinentBreakupArrowLengthMode.ScaledToReferenceSpeed) {
                State.ArrowReferenceSpeedCmPerYear = Math.Max(
                    0.01d,
                    EditorGUILayout.DoubleField(
                        ArrowReferenceSpeedContent,
                        State.ArrowReferenceSpeedCmPerYear));
            }

            bool zeroMagnitudeArrowsControlActive =
                State.ArrowLengthMode == SupercontinentBreakupArrowLengthMode.Normalized;
            using (new EditorGUI.DisabledScope(!zeroMagnitudeArrowsControlActive)) {
                bool requestedZeroMagnitudeArrows = EditorGUILayout.Toggle(
                    ShowZeroMagnitudeTransmittedMotionArrowsContent,
                    zeroMagnitudeArrowsControlActive && State.ShowZeroMagnitudeTransmittedMotionArrows);
                if (zeroMagnitudeArrowsControlActive) {
                    State.ShowZeroMagnitudeTransmittedMotionArrows = requestedZeroMagnitudeArrows;
                }
            }

            State.ArrowCellPercentage = SupercontinentBreakupVisualizationOptions.ClampArrowCellPercentage(
                EditorGUILayout.Slider(
                    ArrowCellPercentageContent,
                    (float)State.ArrowCellPercentage,
                    (float)SupercontinentBreakupVisualizationOptions.MinimumArrowCellPercentage,
                    (float)SupercontinentBreakupVisualizationOptions.MaximumArrowCellPercentage));

            EditorGUILayout.HelpBox(
                "Transmitted motion arrows are display-only glyphs for the current whole-planet transmitted field. Direction shows stored tangential transmitted motion direction, color encodes local motion angle, and length is normalized or reference-scaled according to the selected display mode. Arrow coverage requests a percentage of eligible cells. Zero-magnitude cells draw only in Normalized mode when Show Zero Magnitude Arrows is enabled and stored direction data is available.",
                MessageType.None);
        }

        private void DrawCompositionDeltaVisualizationOptions() {
            EditorGUILayout.LabelField("Composition Delta Fill", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Average cell area",
                $"{ResolveCurrentAverageCellAreaKm2():N0} km2 at resolution {ResolveCurrentResolution()}");

            bool hasCompositionDeltaDiagnostic = CurrentResult?.CompositionDeltaDiagnostic?.Available == true;
            if (!hasCompositionDeltaDiagnostic) {
                State.ShowCompositionDeltaFills = false;
            }

            using (new EditorGUI.DisabledScope(!hasCompositionDeltaDiagnostic)) {
                State.ShowCompositionDeltaFills = EditorGUILayout.Toggle(
                    ShowCompositionDeltaFillsContent,
                    State.ShowCompositionDeltaFills);
            }

            if (State.ShowCompositionDeltaFills &&
                hasCompositionDeltaDiagnostic) {
                DrawLegendSwatch(
                    SupercontinentBreakupSurfaceState.CompositionDeltaFillColor,
                    "Composition delta cell fill (active level differs from Level 1 baseline)");
            }

            EditorGUILayout.HelpBox(
                "Composition delta fills paint the shared planet surface only when the diagnostic is available. They mark cells whose active-level transmitted vector differs from the Level 1 topology-only baseline by at least the surfaced cm/yr threshold.",
                MessageType.None);
        }

        private void RunBreakupScaffold() {
            bool shouldRestoreVisualization = State.ShowVisualization;
            ClearVisualization();
            State.ShowVisualization = false;
            SyncSubductionZoneConvergenceEntries();

            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> run =
                RunAnalysis(BuildSettingsFromState());
            if (run?.Result == null || !run.Result.Success || !shouldRestoreVisualization) {
                return;
            }

            State.ShowVisualization = true;
            RenderVisualization();
        }

        private void RenderVisualization() {
            TryRenderVisualization<
                SupercontinentBreakupBuilder,
                SupercontinentBreakupVisualizationOptions>(
                BuildVisualizationOptions(),
                "SupercontinentBreakupVisualization");
        }

        private SupercontinentBreakupVisualizationOptions BuildVisualizationOptions() {
            return new SupercontinentBreakupVisualizationOptions {
                ShowCompositionDeltaFills = State.ShowCompositionDeltaFills,
                ShowPlanetTransmittedMotionArrows = State.ShowPlanetTransmittedMotionArrows,
                ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly =
                    State.ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly,
                ShowZeroMagnitudeTransmittedMotionArrows =
                    State.ShowZeroMagnitudeTransmittedMotionArrows,
                ArrowLengthMode = State.ArrowLengthMode,
                ArrowReferenceSpeedCmPerYear = State.ArrowReferenceSpeedCmPerYear,
                ArrowCellPercentage = State.ArrowCellPercentage
            };
        }

        private void HideVisualization() {
            ClearVisualization();
            SupercontinentBreakupSurfaceState.Clear();
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.AnalysisActivationChanged);
        }

        private void DrawColorModeGateHelpBox() {
            PlanetMeshSettings.CellColorMode activeColorMode = ResolveActiveSharedColorMode();
            string message = State.ShowCompositionDeltaFills
                ? $"Shared Cell Color Mode is currently {activeColorMode}. Composition delta fills paint an analysis-owned cell fill on top of that current shared base mode. Changing Cell Color Mode stays allowed and immediately updates the base surface under the diagnostic fill."
                : $"Shared Cell Color Mode is currently {activeColorMode}. No shared analysis surface fill is active, so transmitted motion arrows do not require any special shared Cell Color Mode.";
            EditorGUILayout.HelpBox(message, MessageType.Info);
        }

        private static void DrawLegendSwatch(Color color, string label) {
            EditorGUILayout.BeginHorizontal(GUILayout.Height(16f));
            GUILayout.Space(4f);
            Rect lineRect = GUILayoutUtility.GetRect(16f, 14f, GUILayout.Width(16f), GUILayout.Height(14f));
            Rect colorRect = new(lineRect.x, lineRect.y + 1f, 14f, 12f);
            EditorGUI.DrawRect(colorRect, color);
            EditorGUI.DrawRect(new Rect(colorRect.x, colorRect.y, colorRect.width, 1f), Color.black);
            EditorGUI.DrawRect(new Rect(colorRect.x, colorRect.yMax - 1f, colorRect.width, 1f), Color.black);
            EditorGUI.DrawRect(new Rect(colorRect.x, colorRect.y, 1f, colorRect.height), Color.black);
            EditorGUI.DrawRect(new Rect(colorRect.xMax - 1f, colorRect.y, 1f, colorRect.height), Color.black);
            GUILayout.Space(6f);
            GUILayout.Label(label, EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        private static double DrawCompositionInfluenceSlider(GUIContent content, double currentValue) {
            double normalized = SupercontinentBreakupAnalysisDefaults.NormalizeCompositionInfluence(currentValue);
            float sliderValue = EditorGUILayout.Slider(
                content,
                (float)normalized,
                (float)SupercontinentBreakupAnalysisDefaults.MinimumCompositionInfluence,
                (float)SupercontinentBreakupAnalysisDefaults.MaximumCompositionInfluence);
            return SupercontinentBreakupAnalysisDefaults.NormalizeCompositionInfluence(sliderValue);
        }

        private void DrawTransmissionRheologyRetentionClampControls() {
            double requestedMinimum = Math.Clamp(
                EditorGUILayout.DoubleField(
                    TransmissionRheologyRetentionMinimumContent,
                    State.TransmissionRheologyRetentionMinimum),
                0d,
                1d);
            double requestedMaximum = Math.Clamp(
                EditorGUILayout.DoubleField(
                    TransmissionRheologyRetentionMaximumContent,
                    State.TransmissionRheologyRetentionMaximum),
                0d,
                1d);

            State.TransmissionRheologyRetentionMinimum =
                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMinimum(
                    requestedMinimum,
                    requestedMaximum);
            State.TransmissionRheologyRetentionMaximum =
                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMaximum(
                    requestedMinimum,
                    requestedMaximum);
        }

        private static TransmittedAppliedMotionAnalysisLevel DrawTransmissionAnalysisLevelPopup(
            TransmittedAppliedMotionAnalysisLevel currentLevel) {
            TransmittedAppliedMotionAnalysisLevel resolvedLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(currentLevel);
            int selectedIndex = Array.IndexOf(TransmissionAnalysisLevelValues, resolvedLevel);
            if (selectedIndex < 0) {
                selectedIndex = Array.IndexOf(
                    TransmissionAnalysisLevelValues,
                    TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel);
            }

            int nextIndex = EditorGUILayout.Popup(
                TransmissionAnalysisLevelContent,
                Math.Max(0, selectedIndex),
                TransmissionAnalysisLevelOptions);
            return TransmissionAnalysisLevelValues[Math.Clamp(
                nextIndex,
                0,
                TransmissionAnalysisLevelValues.Length - 1)];
        }

        private static string BuildTransmissionLevelHelp(
            TransmittedAppliedMotionAnalysisLevel level,
            double rheologyRetentionMinimum,
            double rheologyRetentionMaximum) {
            double resolvedRheologyMinimum =
                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMinimum(
                    rheologyRetentionMinimum,
                    rheologyRetentionMaximum);
            double resolvedRheologyMaximum =
                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMaximum(
                    rheologyRetentionMinimum,
                    rheologyRetentionMaximum);
            return TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(level) switch {
                TransmittedAppliedMotionAnalysisLevel.TopologyOnly =>
                    "Level 1 is the topology-only baseline. Composition influence is inactive and the effective value is 0.0x; every valid neighboring-cell interface uses uniform material-neutral retention.",
                TransmittedAppliedMotionAnalysisLevel.SimpleCompositionRetention =>
                    "Level 2 is active. The composition influence slider scales coarse subtype-retention contrast across neighboring-cell interfaces: 0.0x matches Level 1, 1.0x is the standard heuristic, and higher values are diagnostic sensitivity.",
                TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention =>
                    $"Level 3 is active. The composition influence slider scales continuous rheology-weighted resistance to differential neighboring-cell motion after the Level 2 subtype baseline, then clamps final coupling to {resolvedRheologyMinimum:F2}x to {resolvedRheologyMaximum:F2}x. Connected craton domains blend toward one best-fit spherical rigid-motion field at standard influence; weak or high-contrast interfaces outside that assumption allow sharper direction and speed gradients.",
                _ =>
                    "The selected transmitted-motion level is not recognized and will fall back to the standard Level 2 composition-retention heuristic."
            };
        }

        private string ResolveAssumptionsTransmissionAnalysisLevelLabel() {
            if (CurrentResult != null && CurrentResult.Success) {
                string currentRunLevel = DescribeTransmissionAnalysisLevel(
                    CurrentResult.Summary.PlanetTransmittedAnalysisLevel);
                if (HasPendingTransmissionLevelChange(out _, out TransmittedAppliedMotionAnalysisLevel pendingLevel)) {
                    return $"{currentRunLevel} (pending rerun: {DescribeTransmissionAnalysisLevel(pendingLevel)})";
                }

                return currentRunLevel;
            }

            return $"{DescribeTransmissionAnalysisLevel(State.TransmissionAnalysisLevel)} (pending run setting)";
        }

        private string ResolveAssumptionsTransmissionCompositionModeLabel() {
            if (CurrentResult != null && CurrentResult.Success) {
                string currentRunMode = DescribeCompositionInfluence(
                    CurrentResult.Summary.PlanetTransmittedCompositionInfluence);
                if (HasPendingTransmissionCompositionChange(out _, out double pendingCompositionInfluence)) {
                    return $"{currentRunMode} (pending rerun: {DescribeCompositionInfluence(pendingCompositionInfluence)})";
                }

                return currentRunMode;
            }

            double pendingEffectiveInfluence =
                TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                    State.TransmissionAnalysisLevel,
                    State.TransmissionCompositionInfluence);
            string inactiveNote = TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(
                    State.TransmissionAnalysisLevel) == TransmittedAppliedMotionAnalysisLevel.TopologyOnly
                ? ", Level 1 effective value"
                : string.Empty;
            return $"{DescribeCompositionInfluence(pendingEffectiveInfluence)} (pending run setting{inactiveNote})";
        }

        private string ResolveAssumptionsRheologyRetentionClampLabel() {
            string pendingClamp =
                $"{State.TransmissionRheologyRetentionMinimum:F2}x to {State.TransmissionRheologyRetentionMaximum:F2}x";
            if (CurrentResult != null && CurrentResult.Success) {
                string currentRunClamp =
                    $"{CurrentResult.Summary.PlanetTransmittedRheologyRetentionMinimum:F2}x to {CurrentResult.Summary.PlanetTransmittedRheologyRetentionMaximum:F2}x";
                if (HasPendingTransmissionRheologyRetentionChange(out _, out _, out double pendingMinimum, out double pendingMaximum)) {
                    return $"{currentRunClamp} (pending rerun: {pendingMinimum:F2}x to {pendingMaximum:F2}x)";
                }

                return currentRunClamp;
            }

            return $"{pendingClamp} (pending run setting, dimensionless geologically motivated interpretation envelope)";
        }

        private double ResolveCurrentOrPendingRheologyRetentionMinimum() {
            if (CurrentResult != null && CurrentResult.Success) {
                return CurrentResult.Summary.PlanetTransmittedRheologyRetentionMinimum;
            }

            return State.TransmissionRheologyRetentionMinimum;
        }

        private double ResolveCurrentOrPendingRheologyRetentionMaximum() {
            if (CurrentResult != null && CurrentResult.Success) {
                return CurrentResult.Summary.PlanetTransmittedRheologyRetentionMaximum;
            }

            return State.TransmissionRheologyRetentionMaximum;
        }

        private bool HasPendingTransmissionCompositionChange(
            out double currentRunCompositionInfluence,
            out double pendingCompositionInfluence) {
            TransmittedAppliedMotionAnalysisLevel currentRunLevel =
                CurrentRun?.Settings?.TransmissionAnalysisLevel ??
                TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel;
            TransmittedAppliedMotionAnalysisLevel pendingLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(State.TransmissionAnalysisLevel);
            currentRunCompositionInfluence =
                TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                    currentRunLevel,
                    CurrentRun?.Settings?.TransmissionCompositionInfluence ??
                    SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence);
            pendingCompositionInfluence =
                TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                    pendingLevel,
                    State.TransmissionCompositionInfluence);
            return CurrentRun != null &&
                   Math.Abs(currentRunCompositionInfluence - pendingCompositionInfluence) > 1e-6d;
        }

        private bool HasPendingTransmissionLevelChange(
            out TransmittedAppliedMotionAnalysisLevel currentRunAnalysisLevel,
            out TransmittedAppliedMotionAnalysisLevel pendingAnalysisLevel) {
            currentRunAnalysisLevel = TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(
                CurrentRun?.Settings?.TransmissionAnalysisLevel ??
                TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel);
            pendingAnalysisLevel = TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(
                State.TransmissionAnalysisLevel);
            return CurrentRun != null && currentRunAnalysisLevel != pendingAnalysisLevel;
        }

        private bool HasPendingTransmissionRheologyRetentionChange(
            out double currentRunMinimum,
            out double currentRunMaximum,
            out double pendingMinimum,
            out double pendingMaximum) {
            currentRunMinimum = CurrentRun?.Settings?.TransmissionRheologyRetentionMinimum ??
                TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum;
            currentRunMaximum = CurrentRun?.Settings?.TransmissionRheologyRetentionMaximum ??
                TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum;
            pendingMinimum = State.TransmissionRheologyRetentionMinimum;
            pendingMaximum = State.TransmissionRheologyRetentionMaximum;

            if (CurrentRun == null) {
                return false;
            }

            TransmittedAppliedMotionAnalysisLevel currentRunLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(
                    CurrentRun.Settings?.TransmissionAnalysisLevel ??
                    TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel);
            TransmittedAppliedMotionAnalysisLevel pendingLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(State.TransmissionAnalysisLevel);
            double currentRunInfluence =
                TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                    currentRunLevel,
                    CurrentRun.Settings?.TransmissionCompositionInfluence ??
                    SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence);
            double pendingInfluence =
                TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                    pendingLevel,
                    State.TransmissionCompositionInfluence);
            bool clampAffectsCurrentRun =
                currentRunLevel == TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention &&
                currentRunInfluence > 0d;
            bool clampAffectsPendingRun =
                pendingLevel == TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention &&
                pendingInfluence > 0d;
            return (clampAffectsCurrentRun || clampAffectsPendingRun) &&
                   (Math.Abs(currentRunMinimum - pendingMinimum) > 1e-6d ||
                    Math.Abs(currentRunMaximum - pendingMaximum) > 1e-6d);
        }

        private bool HasPendingCompositionDeltaDiagnosticChange() {
            if (CurrentRun == null) {
                return false;
            }

            SupercontinentBreakupAnalysisSettings currentSettings = CurrentRun.Settings;
            if (currentSettings == null) {
                return State.RunCompositionDeltaDiagnostic;
            }

            return currentSettings.RunCompositionDeltaDiagnostic != State.RunCompositionDeltaDiagnostic ||
                   Math.Abs(
                       currentSettings.CompositionDeltaDirectionThresholdDegrees -
                       State.CompositionDeltaDirectionThresholdDegrees) > 1e-6d ||
                   Math.Abs(
                       currentSettings.CompositionDeltaFillMinimumVectorDeltaCmPerYear -
                       State.CompositionDeltaFillMinimumVectorDeltaCmPerYear) > 1e-6d;
        }

        private bool HasPendingSubductionConvergenceChange(
            out int currentRunSubductionZoneCount,
            out int currentRunOverrideCount,
            out int pendingSubductionZoneCount,
            out int pendingOverrideCount) {
            List<SupercontinentBreakupSubductionZoneConvergenceEntry> currentRunEntries =
                CurrentRun?.Settings?.SubductionZoneConvergenceEntries ??
                new List<SupercontinentBreakupSubductionZoneConvergenceEntry>();
            List<SupercontinentBreakupSubductionZoneConvergenceEntry> pendingEntries =
                State.SubductionZoneConvergenceEntries ??
                new List<SupercontinentBreakupSubductionZoneConvergenceEntry>();

            currentRunSubductionZoneCount = currentRunEntries.Count;
            currentRunOverrideCount = CountActiveSubductionZoneOverrides(currentRunEntries);
            pendingSubductionZoneCount = pendingEntries.Count;
            pendingOverrideCount = CountActiveSubductionZoneOverrides(pendingEntries);

            return CurrentRun != null &&
                   !AreSubductionZoneConvergenceEntriesEquivalent(currentRunEntries, pendingEntries);
        }

        private int ResolveCurrentOrPendingSubductionZoneCount() {
            List<SupercontinentBreakupSubductionZoneConvergenceEntry> entries =
                CurrentRun?.Settings?.SubductionZoneConvergenceEntries ??
                State.SubductionZoneConvergenceEntries;
            return entries?.Count ?? 0;
        }

        private int ResolveCurrentOrPendingSubductionOverrideCount() {
            List<SupercontinentBreakupSubductionZoneConvergenceEntry> entries =
                CurrentRun?.Settings?.SubductionZoneConvergenceEntries ??
                State.SubductionZoneConvergenceEntries;
            return CountActiveSubductionZoneOverrides(entries);
        }

        private SupercontinentBreakupAnalysisSettings BuildSettingsFromState() {
            return new SupercontinentBreakupAnalysisSettings {
                IncludeSourceSummaries = State.IncludeSourceSummaries,
                TransmissionAnalysisLevel = State.TransmissionAnalysisLevel,
                TransmissionCompositionInfluence = State.TransmissionCompositionInfluence,
                TransmissionRheologyRetentionMinimum = State.TransmissionRheologyRetentionMinimum,
                TransmissionRheologyRetentionMaximum = State.TransmissionRheologyRetentionMaximum,
                MinimumInterfaceRelativeMotionCmPerYear = State.MinimumInterfaceRelativeMotionCmPerYear,
                RunCompositionDeltaDiagnostic = State.RunCompositionDeltaDiagnostic,
                CompositionDeltaDirectionThresholdDegrees = State.CompositionDeltaDirectionThresholdDegrees,
                CompositionDeltaFillMinimumVectorDeltaCmPerYear =
                    State.CompositionDeltaFillMinimumVectorDeltaCmPerYear,
                SubductionZoneConvergenceEntries =
                    CloneSubductionZoneConvergenceEntries(State.SubductionZoneConvergenceEntries)
            };
        }

        private double ResolveEffectiveMinimumInterfaceRelativeMotionCmPerYear() {
            return Math.Max(0d, State.MinimumInterfaceRelativeMotionCmPerYear);
        }

        private static string DescribeThresholdOrigin(bool usesCustomValue) {
            return usesCustomValue
                ? "custom threshold"
                : "default heuristic";
        }

        private void SyncSubductionZoneConvergenceEntries() {
            List<SupercontinentBreakupSubductionZoneConvergenceEntry> discoveredEntries =
                DiscoverSubductionZoneConvergenceEntries();
            Dictionary<string, SupercontinentBreakupSubductionZoneConvergenceEntry> existingEntriesById =
                BuildSubductionZoneConvergenceEntryLookup(State.SubductionZoneConvergenceEntries);
            List<SupercontinentBreakupSubductionZoneConvergenceEntry> syncedEntries = new(discoveredEntries.Count);

            for (int index = 0; index < discoveredEntries.Count; index++) {
                SupercontinentBreakupSubductionZoneConvergenceEntry discoveredEntry = discoveredEntries[index];
                if (discoveredEntry == null) {
                    continue;
                }

                if (existingEntriesById.TryGetValue(
                        discoveredEntry.SourceId,
                        out SupercontinentBreakupSubductionZoneConvergenceEntry existingEntry) &&
                    existingEntry != null) {
                    syncedEntries.Add(new SupercontinentBreakupSubductionZoneConvergenceEntry {
                        SourceId = discoveredEntry.SourceId,
                        SourceLabel = discoveredEntry.SourceLabel,
                        AuthoredConvergenceRateCmPerYear = discoveredEntry.AuthoredConvergenceRateCmPerYear,
                        ConfiguredConvergenceRateCmPerYear =
                            Math.Max(0d, existingEntry.ConfiguredConvergenceRateCmPerYear)
                    });
                    continue;
                }

                syncedEntries.Add(new SupercontinentBreakupSubductionZoneConvergenceEntry {
                    SourceId = discoveredEntry.SourceId,
                    SourceLabel = discoveredEntry.SourceLabel,
                    AuthoredConvergenceRateCmPerYear = discoveredEntry.AuthoredConvergenceRateCmPerYear,
                    ConfiguredConvergenceRateCmPerYear = discoveredEntry.ConfiguredConvergenceRateCmPerYear
                });
            }

            if (!AreSubductionZoneConvergenceEntriesEquivalent(
                    State.SubductionZoneConvergenceEntries,
                    syncedEntries)) {
                State.SubductionZoneConvergenceEntries = syncedEntries;
            }
        }

        private List<SupercontinentBreakupSubductionZoneConvergenceEntry> DiscoverSubductionZoneConvergenceEntries() {
            List<SupercontinentBreakupSubductionZoneConvergenceEntry> entries = new();
            FeaturesManager manager = FeaturesManager.Instance;
            if (manager == null) {
                return entries;
            }

            HashSet<string> seenSourceIds = new(StringComparer.Ordinal);
            foreach (Feature feature in manager.GetFeaturesByType(FeatureType.SubductionZone)) {
                if (feature?.EdgeData is not SubductionZoneData subductionData ||
                    string.IsNullOrEmpty(feature.ID) ||
                    !seenSourceIds.Add(feature.ID) ||
                    !feature.TemporalRange.IsActiveAtTime(TimelineValue)) {
                    continue;
                }

                double authoredConvergenceRateCmPerYear = Math.Max(0d, subductionData.ConvergenceRate);
                entries.Add(new SupercontinentBreakupSubductionZoneConvergenceEntry {
                    SourceId = feature.ID,
                    SourceLabel = BuildSubductionSourceDisplayLabel(feature),
                    AuthoredConvergenceRateCmPerYear = authoredConvergenceRateCmPerYear,
                    ConfiguredConvergenceRateCmPerYear = authoredConvergenceRateCmPerYear
                });
            }

            entries.Sort(CompareSubductionZoneConvergenceEntries);
            return entries;
        }

        private static Dictionary<string, SupercontinentBreakupSubductionZoneConvergenceEntry>
            BuildSubductionZoneConvergenceEntryLookup(
                IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> entries) {
            Dictionary<string, SupercontinentBreakupSubductionZoneConvergenceEntry> lookup =
                new(StringComparer.Ordinal);
            if (entries == null) {
                return lookup;
            }

            for (int index = 0; index < entries.Count; index++) {
                SupercontinentBreakupSubductionZoneConvergenceEntry entry = entries[index];
                if (entry == null || string.IsNullOrEmpty(entry.SourceId)) {
                    continue;
                }

                lookup[entry.SourceId] = entry;
            }

            return lookup;
        }

        private static bool AreSubductionZoneConvergenceEntriesEquivalent(
            IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> first,
            IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> second) {
            int firstCount = first?.Count ?? 0;
            int secondCount = second?.Count ?? 0;
            if (firstCount != secondCount) {
                return false;
            }

            for (int index = 0; index < firstCount; index++) {
                SupercontinentBreakupSubductionZoneConvergenceEntry firstEntry = first[index];
                SupercontinentBreakupSubductionZoneConvergenceEntry secondEntry = second[index];
                if (!string.Equals(firstEntry?.SourceId, secondEntry?.SourceId, StringComparison.Ordinal) ||
                    !string.Equals(firstEntry?.SourceLabel, secondEntry?.SourceLabel, StringComparison.Ordinal) ||
                    !Mathf.Approximately(
                        (float)(firstEntry?.AuthoredConvergenceRateCmPerYear ?? 0d),
                        (float)(secondEntry?.AuthoredConvergenceRateCmPerYear ?? 0d)) ||
                    !Mathf.Approximately(
                        (float)(firstEntry?.ConfiguredConvergenceRateCmPerYear ?? 0d),
                        (float)(secondEntry?.ConfiguredConvergenceRateCmPerYear ?? 0d))) {
                    return false;
                }
            }

            return true;
        }

        private static List<SupercontinentBreakupSubductionZoneConvergenceEntry> CloneSubductionZoneConvergenceEntries(
            IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> entries) {
            List<SupercontinentBreakupSubductionZoneConvergenceEntry> clone = new();
            if (entries == null) {
                return clone;
            }

            for (int index = 0; index < entries.Count; index++) {
                SupercontinentBreakupSubductionZoneConvergenceEntry entry = entries[index];
                if (entry == null) {
                    continue;
                }

                clone.Add(new SupercontinentBreakupSubductionZoneConvergenceEntry {
                    SourceId = entry.SourceId,
                    SourceLabel = entry.SourceLabel,
                    AuthoredConvergenceRateCmPerYear = entry.AuthoredConvergenceRateCmPerYear,
                    ConfiguredConvergenceRateCmPerYear =
                        Math.Max(0d, entry.ConfiguredConvergenceRateCmPerYear)
                });
            }

            return clone;
        }

        private static int CountActiveSubductionZoneOverrides(
            IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> entries) {
            if (entries == null) {
                return 0;
            }

            int overrideCount = 0;
            for (int index = 0; index < entries.Count; index++) {
                if (entries[index]?.UsesAnalysisOverride == true) {
                    overrideCount++;
                }
            }

            return overrideCount;
        }

        private static int CompareSubductionZoneConvergenceEntries(
            SupercontinentBreakupSubductionZoneConvergenceEntry first,
            SupercontinentBreakupSubductionZoneConvergenceEntry second) {
            string firstLabel = first?.SourceLabel ?? first?.SourceId ?? string.Empty;
            string secondLabel = second?.SourceLabel ?? second?.SourceId ?? string.Empty;
            int labelComparison = string.Compare(firstLabel, secondLabel, StringComparison.OrdinalIgnoreCase);
            if (labelComparison != 0) {
                return labelComparison;
            }

            return string.Compare(first?.SourceId, second?.SourceId, StringComparison.Ordinal);
        }

        private static string BuildSubductionSourceDisplayLabel(Feature feature) {
            if (feature == null) {
                return "Subduction Zone";
            }

            string shortId = feature.ID;
            if (!string.IsNullOrEmpty(shortId) && shortId.Length > 8) {
                shortId = shortId.Substring(0, 8);
            }

            return string.IsNullOrEmpty(shortId)
                ? "Subduction Zone"
                : $"Subduction Zone [{shortId}]";
        }

        private int ResolveCurrentResolution() {
            int resolution = CurrentRun?.Context.Resolution ?? 0;
            if (resolution > 0) {
                return resolution;
            }

            try {
                return PlanetSettings.GetInstance().GetResolution();
            } catch {
                return 0;
            }
        }

        private double ResolveCurrentAverageCellAreaKm2() {
            int resolution = ResolveCurrentResolution();
            int totalCellCount = resolution > 0 ? Dual.NumberOfCells(resolution) : 0;
            return totalCellCount > 0
                ? Earth.SurfaceAreaKm2 / totalCellCount
                : 0d;
        }

        private void DrawVisualizationSummary(SupercontinentBreakupAnalysisResult result) {
            if (result == null) {
                return;
            }

            if (State.ShowPlanetTransmittedMotionArrows) {
                SupercontinentBreakupArrowGlyphRenderer.ArrowSelectionStats arrowStats =
                    SupercontinentBreakupArrowGlyphRenderer.ResolveSelectionStats(
                        CurrentRun,
                        BuildVisualizationOptions(),
                        ResolveCurrentResolution());
                string coverageScope = State.ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly
                    ? "oceanic-crust eligible"
                    : "planet eligible";
                EditorGUILayout.HelpBox(
                    $"Transmitted motion field arrows are enabled. Current display requests up to {arrowStats.RequestedCellCount} arrows from {arrowStats.EligibleCellCount} {coverageScope} cells ({State.ArrowCellPercentage:F0}% coverage). {arrowStats.DrawableArrowCount} requested cells currently draw arrows, {arrowStats.HiddenZeroMagnitudeCellCount} zero-magnitude requested cells are hidden by the active zero-magnitude arrow policy, {arrowStats.DirectionlessZeroMagnitudeCellCount} zero-magnitude requested cells have no stored direction, and {arrowStats.MissingSampleCellCount} requested cells are missing transmitted samples. Direction shows stored tangential transmitted motion direction, color encodes local motion angle, and length uses {DescribeArrowLengthMode(State.ArrowLengthMode).ToLowerInvariant()}; zero-magnitude arrows are Normalized-mode only.",
                    MessageType.None);
            } else {
                EditorGUILayout.HelpBox(
                    "Transmitted motion field arrows are currently hidden, so the current visualization does not show the resolved planet-wide transmitted direction field in scene view.",
                    MessageType.None);
            }

            if (State.ShowCompositionDeltaFills &&
                result.CompositionDeltaDiagnostic?.Available == true) {
                EditorGUILayout.HelpBox(
                    $"Composition delta fills are enabled for {result.CompositionDeltaDiagnostic.FilledCellCount} cells whose active-level transmitted motion differs from the Level 1 topology-only baseline by at least {result.CompositionDeltaDiagnostic.FillMinimumVectorDeltaCmPerYear:F2} cm/yr.",
                    MessageType.None);
                DrawLegendSwatch(
                    SupercontinentBreakupSurfaceState.CompositionDeltaFillColor,
                    "Composition delta cell fill (active level differs from Level 1 baseline)");
            }

        }

        private static string DescribeCompositionInfluence(double influence) {
            double normalized = SupercontinentBreakupAnalysisDefaults.NormalizeCompositionInfluence(influence);
            if (normalized <= 0d) {
                return "0.0x, uniform/off";
            }

            if (Math.Abs(normalized - SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence) <= 1e-6d) {
                return "1.0x, standard heuristic";
            }

            return normalized > SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence
                ? $"{normalized:F1}x, diagnostic sensitivity"
                : $"{normalized:F1}x, subtle heuristic";
        }

        private static string DescribeTransmissionAnalysisLevel(TransmittedAppliedMotionAnalysisLevel level) {
            return TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(level) switch {
                TransmittedAppliedMotionAnalysisLevel.TopologyOnly =>
                    "Level 1: Topology Only",
                TransmittedAppliedMotionAnalysisLevel.SimpleCompositionRetention =>
                    "Level 2: Simple Composition Retention",
                TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention =>
                    "Level 3: Rheology-Weighted Retention",
                _ =>
                    "Level 2: Simple Composition Retention"
            };
        }

        private string DescribeVisualizationStory() {
            string transmittedField = State.ShowPlanetTransmittedMotionArrows
                ? $"Angle-colored transmitted motion arrows ({DescribeArrowLengthMode(State.ArrowLengthMode)})"
                : "Transmitted motion arrows hidden";
            string surfaceOverlay = State.ShowCompositionDeltaFills
                ? "composition delta cell fill"
                : "no shared surface overlay";
            return $"{transmittedField}; {surfaceOverlay}";
        }

        private bool IsAnySurfaceOverlayEnabled() {
            return State.ShowCompositionDeltaFills;
        }

        private static string DescribeArrowLengthMode(SupercontinentBreakupArrowLengthMode mode) {
            return mode switch {
                SupercontinentBreakupArrowLengthMode.Normalized =>
                    "Normalized average-cell length",
                SupercontinentBreakupArrowLengthMode.ScaledToReferenceSpeed =>
                    "Reference-speed scaled length",
                _ =>
                    "Unknown arrow length mode"
            };
        }

        private static PlanetMeshSettings.CellColorMode ResolveActiveSharedColorMode() {
            try {
                PlanetSettings settings = PlanetSettings.GetInstance();
                return settings != null
                    ? settings.GetColorMode()
                    : PlanetMeshSettings.CellColorMode.CellIndex;
            } catch {
                return PlanetMeshSettings.CellColorMode.CellIndex;
            }
        }

    }
}
