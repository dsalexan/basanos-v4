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
using Basanos.Utilities.Mathematics;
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

        private static readonly SupercontinentBreakupClusterMetric[] ClusterMetricValues = {
            SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual,
            SupercontinentBreakupClusterMetric.SphericalFlowCoherence
        };

        private static readonly GUIContent[] ClusterMetricOptions = {
            new(
                "Fitted-Pole Direction Residual",
                "Default current metric. A contiguous cluster may grow only while one fitted spherical angular-velocity axis explains every member's stored direction within the maximum residual."),
            new(
                "Spherical Flow Coherence",
                "Clusters smooth transmitted direction-field patches on the sphere. Neighboring stored directions are parallel-transported into their shared interface midpoint tangent plane, then accumulated along accepted paths; each candidate path and the cluster RMS must remain within tolerance.")
        };

        private static readonly GUIContent AnalysisHeaderContent = new(
            "Analysis",
            "Run the whole-planet Supercontinent Breakup analysis. This builds a planet-wide transmitted motion field from the current source configuration, derives co-moving clusters when enabled, and optionally scores deformation potential on neighboring-cell interfaces.");

        private static readonly GUIContent RunAnalysisButtonContent = new(
            "Run Planet Analysis",
            "Build one whole-planet direct seed field and one whole-planet transmitted motion field using the current subduction-source convergence entries, then derive clusters and deformation potential only when their run options are enabled.");

        private static readonly GUIContent DeriveClustersFromCachedFieldButtonContent = new(
            "Derive Clusters From Cached Field",
            "Use the current transmitted-motion field and neighboring-cell interface diagnostics to derive co-moving clusters with the selected metric and tolerance. This does not rerun transmission.");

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

        private static readonly GUIContent RunInterfaceDeformationDiagnosticsContent = new(
            "Derive Deformation Potential",
            "When enabled, score neighboring-cell interfaces from co-moving clusters, source-resolved transmitted contributions, residual tension, and material context. Co-moving clusters are required; if clusters are disabled, scoring is skipped with a warning rather than falling back to the retired local relative-motion candidate workflow.");

        private static readonly GUIContent IncludeInterClusterDeformationPotentialContent = new(
            "Include Inter-Cluster Potential",
            "Allow deformation-potential scoring on interfaces whose two cells belong to different final co-moving clusters. These interfaces can score from cluster-relative motion or source competition.");

        private static readonly GUIContent IncludeIntraClusterDeformationPotentialContent = new(
            "Include Intra-Cluster Potential",
            "Allow deformation-potential scoring inside one final co-moving cluster. Intra-cluster potential requires source competition or residual tension; weak material alone does not create potential.");

        private static readonly GUIContent UseOneRingDeformationPotentialSmoothingContent = new(
            "Use One-Ring Evidence Smoothing",
            "Blend opening, closing, and shearing evidence scores with adjacent interfaces sharing either cell. Final labels are assigned after smoothing, so class names are not averaged directly.");

        private static readonly GUIContent MinimumClusterRelativeMotionContent = new(
            "Minimum Cluster-Relative Motion (cm/yr)",
            "Physical gate for representative cluster-side motion across an interface. Raising it makes inter-cluster cluster-motion evidence harder to pass without changing the transmitted field.");

        private static readonly GUIContent MinimumSourceContributionSpeedContent = new(
            "Minimum Source Contribution Speed (cm/yr)",
            "Physical gate for each source-resolved transmitted contribution used by source-competition evidence. Contributions below this speed do not drive deformation potential.");

        private static readonly GUIContent MinimumSourceDivergenceAngleContent = new(
            "Minimum Source Divergence Angle (degrees)",
            "Minimum angle between source-resolved contribution vectors before source competition can drive opening, closing, or shearing potential.");

        private static readonly GUIContent MinimumResidualTensionContent = new(
            "Minimum Residual Tension (cm/yr)",
            "Physical gate for local transmitted motion that differs from the representative cluster motion model. This is one of the required drivers for intra-cluster deformation potential.");

        private static readonly GUIContent RheologySusceptibilityInfluenceContent = new(
            "Rheology Susceptibility Influence (x)",
            "Dimensionless influence for low-retention Level 3 rheology evidence. Lower retention means weaker or higher-contrast rheology and raises candidate susceptibility; this is a heuristic weighting, not a measured physical property.");

        private static readonly GUIContent MaterialContrastSusceptibilityInfluenceContent = new(
            "Material Contrast Influence (x)",
            "Dimensionless influence for material contrast across the neighboring-cell interface, such as continent/ocean or craton/orogen contacts. Higher values make high-contrast interfaces brighter when motion diagnostics already support deformation.");

        private static readonly GUIContent WeakZoneSusceptibilityInfluenceContent = new(
            "Weak-Zone Influence (x)",
            "Dimensionless influence for represented weak-zone evidence. Current data exposes orogenic/mobile-belt style material; failed rifts, aulacogens, sutures, hotspots, and LIP markers are future explicit inputs rather than hidden assumptions.");

        private static readonly GUIContent ClusterSeparationSusceptibilityInfluenceContent = new(
            "Cluster-Separation Influence (x)",
            "Dimensionless influence for co-moving cluster context. Interfaces between different clusters can receive a boost and interfaces inside one cluster a mild suppression, but cluster separation cannot create deformation without opening, closing, shear, or mixed interface diagnostics.");

        private static readonly GUIContent RunCompositionDeltaDiagnosticContent = new(
            "Composition Delta Diagnostic",
            "When enabled, the run also solves a Level 1 topology-only transmitted field using the same source state, compares it against the active transmitted-motion level, and reports vector delta plus direction-change counts. Scientific diagnostic; this increases run cost.");

        private static readonly GUIContent CompositionDeltaDirectionThresholdContent = new(
            "Direction Change Threshold (degrees)",
            "Unsigned motion-direction change threshold used by the composition delta diagnostic. Cells whose Level 1 baseline and active-level transmitted directions differ by more than this value are counted when both vectors have a stable non-zero direction.");

        private static readonly GUIContent CompositionDeltaFillMinimumVectorDeltaContent = new(
            "Delta Fill Minimum (cm/yr)",
            "Minimum vector difference between the Level 1 baseline and active-level transmitted fields before a cell is included in the optional composition delta cell fill. This threshold prevents tiny numerical changes from appearing as meaningful map cells.");

        private static readonly GUIContent DeriveCoMovingClustersContent = new(
            "Derive Co-Moving Clusters",
            "When enabled, the next planet analysis derives co-moving cluster memberships from cells with transmitted samples and stored directions using the selected cluster metric.");

        private static readonly GUIContent ClusterMetricContent = new(
            "Cluster Metric",
            "Choose how stored transmitted-motion directions become co-moving clusters. Fitted-Pole Direction Residual keeps the current rigid-direction model; Spherical Flow Coherence groups smooth tangent direction-field patches after interface-midpoint parallel transport.");

        private static readonly GUIContent ApplyRigidDomainPreclusteringContent = new(
            "Apply Rigid Domain Preclustering",
            "When enabled, each connected craton/rigid-domain footprint is seeded as one indivisible co-moving cluster candidate before direction clustering. The domain may merge with compatible neighboring cells, but its member cells are not split across multiple final clusters. This is a rheology-motivated interpretation rule, not a speed, area, or deformation threshold.");

        private static readonly GUIContent UseRheologyAwareInterfaceCostContent = new(
            "Use Rheology-Aware Interface Cost",
            "When enabled, candidate cluster joins across neighboring-cell interfaces include a Level 3 rheology-aware cost in addition to the selected direction metric. The cost can make weak, low-retention, or high-contrast interfaces harder to cross and similarly rigid, strongly coupled interiors easier to keep coherent. This affects cluster membership only, not the transmitted-motion solve.");

        private static readonly GUIContent ClusterDirectionToleranceContent = new(
            "Maximum Cluster Direction Residual (degrees)",
            "Maximum angular residual between each member's stored transmitted-motion direction and the direction predicted by the fitted Euler pole at that cell centre. Magnitude, composition, speed floors, cohesion, and area cleanup do not affect membership.");

        private static readonly GUIContent SphericalFlowCoherenceToleranceContent = new(
            "Spherical Flow Coherence Tolerance (degrees)",
            "Maximum accumulated direction-field change allowed for a candidate path and as cluster RMS. Each neighboring-cell comparison transports both stored TransmittedMotionDirection vectors into the shared interface midpoint tangent plane before measuring angular change; this is not a flat-space identical-direction or magnitude test.");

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

        private static readonly GUIContent ShowClusterFillsContent = new(
            "Show Cluster Fills",
            "Paint cluster identity cell fills for derived co-moving clusters. Colors are stable display categories by cluster id; they do not encode speed, area, material composition, or deformation intensity. Composition delta remains a fallback fill. Deformation-potential cell fill is a separate inspection mode that can temporarily replace cluster color where potential-adjacent cells are highlighted.");

        private static readonly GUIContent ShowInternalClusterBoundaryBorderBandsContent = new(
            "Show Internal Cluster Boundary Border Bands",
            "Paint border bands along interfaces where neighboring cells belong to different final clusters. The bands identify internal cluster boundaries and do not encode motion magnitude in this phase.");

        private static readonly GUIContent ShowDeformationCandidateBorderBandsContent = new(
            "Deformation Potential Border Bands",
            "Render dedicated neighboring-cell interface border bands. Colors distinguish opening, closing, shearing, and mixed potential; intensity is the current dimensionless potential score, not cm/yr. These bands are separate from internal cluster boundary border bands.");

        private static readonly GUIContent ShowAdjacentCellDeformationCandidateFillsContent = new(
            "Deformation Potential Cell Fill",
            "Optional adjacent-cell aggregation of neighboring-cell interface potential score. This is a deliberate inspection mode for nearby interface potential, not deformation at the cell centre. When enabled together with cluster fills, the potential fill temporarily replaces cluster color at potential-adjacent cells.");

        private static readonly GUIContent MinimumDeformationCandidateScoreContent = new(
            "Minimum Visible Potential Score",
            "Minimum dimensionless score required before deformation-potential border bands or deformation-potential cell fill appear. Raising this hides weaker potential without changing physical gates, transmitted-motion solving, or cluster membership.");

        private static readonly GUIContent ShowOpeningCandidatesContent = new(
            "Show Opening Potential",
            "Show rift / extension potential where evidence favors opening.");

        private static readonly GUIContent ShowClosingCandidatesContent = new(
            "Show Closing Potential",
            "Show collision, shortening, subduction, or accretion potential where evidence favors closing.");

        private static readonly GUIContent ShowShearCandidatesContent = new(
            "Show Shearing Potential",
            "Show transform-like or distributed shear-zone potential where evidence is shear-dominant.");

        private static readonly GUIContent ShowMixedCandidatesContent = new(
            "Show Mixed Potential",
            "Show neighboring-cell interfaces where multiple deformation-potential class scores remain strong enough to classify as mixed.");

        private static readonly GUIContent ShowClusterNumberLabelsContent = new(
            "Show Cluster Number Labels",
            "Draw display-only numeric labels at representative positions for final co-moving clusters. The number is the cluster id; it does not encode speed, area, material composition, or motion magnitude.");

        private static readonly GUIContent ShowClusterDirectionArrowsContent = new(
            "Show Cluster Direction Arrows",
            $"Draw black display-only arrows at representative cluster positions. Fitted-pole clusters sample normalize(Omega x anchor); Spherical Flow Coherence clusters use a transported mean stored direction at the representative anchor. Arrow length is fixed at {SupercontinentBreakupClusterLabelRenderer.ClusterDirectionArrowReferenceCellLengths:F0} resolution {SupercontinentBreakupClusterLabelRenderer.LabelReferenceResolution} reference cell lengths and does not encode magnitude, speed, area, or material composition.");

        protected override string WindowDisplayName => "Supercontinent Breakup";

        protected override string WindowDescription =>
            "Whole-planet shell for Supercontinent Breakup. This cut runs without shared feature selection, builds a planet-wide transmitted motion field, can interpret co-moving clusters from the current field, and can score deformation potential on neighboring-cell interfaces.";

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
                    "This scaffold builds one direct applied-motion seed field, then one planet-wide transmitted applied-motion field in cm/yr using the current analysis-local subduction-source convergence entries. Optional deformation potential is scored on neighboring-cell interfaces when enabled and co-moving clusters are available.",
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

                EditorGUILayout.Space(6f);
                DrawClusterDerivationControls();
                EditorGUILayout.Space(6f);
                DrawInterfaceDeformationDiagnosticsControls();

                if (HasPendingTransmissionLevelChange(
                        out TransmittedAppliedMotionAnalysisLevel currentRunAnalysisLevel,
                        out TransmittedAppliedMotionAnalysisLevel pendingAnalysisLevel)) {
                    EditorGUILayout.HelpBox(
                        $"Pending transmitted-motion level differs from the current run. Last run used {DescribeTransmissionAnalysisLevel(currentRunAnalysisLevel)}. The selector is set to {DescribeTransmissionAnalysisLevel(pendingAnalysisLevel)}. Run Planet Analysis again to rebuild the transmitted field and neighboring-cell interface diagnostics.",
                        MessageType.Warning);
                }

                if (HasPendingTransmissionCompositionChange(
                        out double currentRunCompositionInfluence,
                        out double pendingCompositionInfluence)) {
                    EditorGUILayout.HelpBox(
                        $"Pending transmission composition influence differs from the current run. Last run used {DescribeCompositionInfluence(currentRunCompositionInfluence)}. The slider is set to {DescribeCompositionInfluence(pendingCompositionInfluence)}. Run Planet Analysis again to rebuild the transmitted field and neighboring-cell interface diagnostics.",
                        MessageType.Warning);
                }

                if (HasPendingTransmissionRheologyRetentionChange(
                        out double currentRunRheologyMinimum,
                        out double currentRunRheologyMaximum,
                        out double pendingRheologyMinimum,
                        out double pendingRheologyMaximum)) {
                    EditorGUILayout.HelpBox(
                        $"Pending Level 3 rheology-retention clamp differs from the current run. Last run used {currentRunRheologyMinimum:F2}x to {currentRunRheologyMaximum:F2}x. The pending assumption is {pendingRheologyMinimum:F2}x to {pendingRheologyMaximum:F2}x. Run Planet Analysis again to rebuild the transmitted field and neighboring-cell interface diagnostics.",
                        MessageType.Warning);
                }

                if (HasPendingMinimumInterfaceRelativeMotionChange()) {
                    EditorGUILayout.HelpBox(
                        "Pending deformation-potential gates differ from the current run. Rerun Planet Analysis to refresh opening, closing, and shearing potential readouts.",
                        MessageType.Warning);
                }

                if (HasPendingInterfaceDeformationDiagnosticRequestChange()) {
                    EditorGUILayout.HelpBox(
                        "Pending deformation-potential derivation differs from the current run. Rerun Planet Analysis to refresh opening, closing, and shearing potential readouts; cached cluster derivation can still reinterpret the transmitted field.",
                        MessageType.Warning);
                }

                if (HasPendingGeologicalSusceptibilityChange()) {
                    EditorGUILayout.HelpBox(
                        "Pending deformation-potential settings differ from the current run. Rerun Planet Analysis, or use Derive Clusters From Cached Field when available, to refresh potential scores and surface layers without changing raw cm/yr motion inputs.",
                        MessageType.Warning);
                }

                if (HasPendingTimelineChange()) {
                    EditorGUILayout.HelpBox(
                        $"Pending evaluation age differs from the current run. Last run used {CurrentRun?.Context.TimelineTimeMa ?? 0d:F2} Ma; the window is at {TimelineValue:F2} Ma. Rerun Planet Analysis so source activity and transmitted motion match the timeline.",
                        MessageType.Warning);
                }

                if (HasPendingCompositionDeltaDiagnosticChange()) {
                    EditorGUILayout.HelpBox(
                        "Pending composition delta diagnostic settings differ from the current run. The current transmitted field and neighboring-cell interface diagnostics remain readable, but rerun Planet Analysis to refresh the Level 1 baseline comparison and its cell fill threshold.",
                        MessageType.Warning);
                }

                if (HasPendingClusterSettingChange()) {
                    EditorGUILayout.HelpBox(
                        HasPendingFieldRerunRequirement()
                            ? "The cluster metric, tolerance, rigid-domain preclustering, or rheology-aware interface-cost setting differs from the current cluster result, but the transmitted field also has pending field-affecting changes. Rerun Planet Analysis before deriving clusters."
                            : "The cluster metric, tolerance, rigid-domain preclustering, or rheology-aware interface-cost setting differs from the current cluster result. You can use Derive Clusters From Cached Field to reinterpret the current transmitted field without rerunning transmission.",
                        MessageType.Warning);
                }

                if (GUILayout.Button(RunAnalysisButtonContent, GUILayout.Height(30f))) {
                    RunBreakupScaffold();
                }

                bool canDeriveClustersFromCachedField = CanDeriveClustersFromCachedField(
                    out string cachedDeriveStatus);
                if (canDeriveClustersFromCachedField &&
                    GUILayout.Button(DeriveClustersFromCachedFieldButtonContent, GUILayout.Height(24f))) {
                    DeriveClustersFromCachedField();
                }

                if (!string.IsNullOrWhiteSpace(cachedDeriveStatus)) {
                    EditorGUILayout.HelpBox(
                        cachedDeriveStatus,
                        canDeriveClustersFromCachedField ? MessageType.Info : MessageType.Warning);
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawClusterDerivationControls() {
            EditorGUILayout.LabelField("Co-Moving Clusters", EditorStyles.boldLabel);
            State.ClusterRunMode = DrawDeriveCoMovingClustersToggle(State.ClusterRunMode);
            State.ClusterMetric = DrawClusterMetricPopup(State.ClusterMetric);
            State.ApplyRigidDomainPreclustering = EditorGUILayout.Toggle(
                ApplyRigidDomainPreclusteringContent,
                State.ApplyRigidDomainPreclustering);
            if (State.ApplyRigidDomainPreclustering) {
                EditorGUILayout.HelpBox(
                    "Rigid-domain preclustering is a cluster assembly rule only. It discovers connected craton / rigid-domain cell footprints from material data, excludes cells without transmitted samples or stored directions diagnostically, and seeds the remaining cells as indivisible final co-moving cluster candidates before the selected direction metric runs.",
                    MessageType.None);
            }

            State.UseRheologyAwareInterfaceCost = EditorGUILayout.Toggle(
                UseRheologyAwareInterfaceCostContent,
                State.UseRheologyAwareInterfaceCost);
            if (State.UseRheologyAwareInterfaceCost) {
                EditorGUILayout.HelpBox(
                    "Rheology-aware interface cost is a cluster-only compatibility penalty. It derives a dimensionless neighboring-cell interface cost from Level 3 material retention using current MaterialData and the surfaced Level 3 retention clamp, then converts that cost into degree pressure against the selected metric tolerance. It does not rerun or alter transmitted-motion samples, interface relative-motion readouts, or source solves.",
                    MessageType.None);
            }

            if (State.ClusterMetric == SupercontinentBreakupClusterMetric.SphericalFlowCoherence) {
                State.SphericalFlowCoherenceToleranceDegrees = Math.Max(
                    0.0d,
                    EditorGUILayout.DoubleField(
                        SphericalFlowCoherenceToleranceContent,
                        State.SphericalFlowCoherenceToleranceDegrees));
                EditorGUILayout.HelpBox(
                    "Spherical Flow Coherence uses only stored TransmittedMotionDirection. Neighboring cells are contiguous candidates, then each candidate join accumulates local direction-change angle along its best accepted path from the cluster seed and retains squared-degree energy for RMS diagnostics. A join accepts only while both the candidate's accumulated path drift and the cluster RMS accumulated error stay within tolerance. Each interface comparison parallel-transports both directions into the shared interface midpoint tangent plane. Magnitude, composition, scalar speed, minimum speed, cohesion, and physical area are ignored for membership.",
                    MessageType.None);
            } else {
                State.ClusterDirectionToleranceDegrees = Math.Max(
                    0.0d,
                    EditorGUILayout.DoubleField(
                        ClusterDirectionToleranceContent,
                        State.ClusterDirectionToleranceDegrees));
                EditorGUILayout.HelpBox(
                    "Fitted-Pole Direction Residual uses only stored transmitted-motion direction. Neighboring cells are contiguous candidates, then each candidate cluster is refit to one angular-velocity axis and every member must stay within the maximum residual from normalize(Omega x cell centre). Magnitude, composition, scalar speed, minimum speed, cohesion, and physical area are ignored for membership.",
                    MessageType.None);
            }

            EditorGUILayout.HelpBox(
                "Co-moving clusters are diagnostic direction regions derived across analyzed planet cells with transmitted samples and stored directions. They are not source-proximal filters, material classes, magnitude bins, or deformation predictions.",
                MessageType.Info);
        }

        private void DrawInterfaceDeformationDiagnosticsControls() {
            EditorGUILayout.LabelField("Deformation Potential", EditorStyles.boldLabel);
            State.RunInterfaceDeformationDiagnostics = EditorGUILayout.Toggle(
                RunInterfaceDeformationDiagnosticsContent,
                State.RunInterfaceDeformationDiagnostics);
            if (State.RunInterfaceDeformationDiagnostics) {
                State.IncludeInterClusterDeformationPotential = EditorGUILayout.Toggle(
                    IncludeInterClusterDeformationPotentialContent,
                    State.IncludeInterClusterDeformationPotential);
                State.IncludeIntraClusterDeformationPotential = EditorGUILayout.Toggle(
                    IncludeIntraClusterDeformationPotentialContent,
                    State.IncludeIntraClusterDeformationPotential);
                State.UseOneRingDeformationPotentialSmoothing = EditorGUILayout.Toggle(
                    UseOneRingDeformationPotentialSmoothingContent,
                    State.UseOneRingDeformationPotentialSmoothing);
                State.MinimumClusterRelativeMotionCmPerYear = Math.Max(
                    0d,
                    EditorGUILayout.DoubleField(
                        MinimumClusterRelativeMotionContent,
                        State.MinimumClusterRelativeMotionCmPerYear));
                State.MinimumSourceContributionSpeedCmPerYear = Math.Max(
                    0d,
                    EditorGUILayout.DoubleField(
                        MinimumSourceContributionSpeedContent,
                        State.MinimumSourceContributionSpeedCmPerYear));
                State.MinimumSourceDivergenceAngleDegrees = Math.Max(
                    0d,
                    EditorGUILayout.DoubleField(
                        MinimumSourceDivergenceAngleContent,
                        State.MinimumSourceDivergenceAngleDegrees));
                State.MinimumResidualTensionCmPerYear = Math.Max(
                    0d,
                    EditorGUILayout.DoubleField(
                        MinimumResidualTensionContent,
                        State.MinimumResidualTensionCmPerYear));

                EditorGUILayout.HelpBox(
                    "Deformation potential uses neighboring-cell interfaces as the scientific unit. It requires co-moving clusters, automatically computes source-resolved transmitted contribution fields when enabled, and treats rheology/material context as localization evidence rather than a standalone driver.",
                    MessageType.None);
            }
            else {
                EditorGUILayout.HelpBox(
                    "Deformation potential will be skipped. Co-moving cluster derivation can still build cluster fills and internal cluster boundary border bands.",
                    MessageType.Info);
            }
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
                        $"Pending subduction-source convergence settings differ from the current run. Last run used {currentRunOverrideCount} analysis-local overrides across {currentRunSubductionZoneCount} identified subduction zones. The current controls define {pendingOverrideCount} overrides across {pendingSubductionZoneCount} identified subduction zones. Run Planet Analysis again to rebuild the transmitted field and neighboring-cell interface diagnostics with the updated convergence entries.",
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
                EditorGUILayout.LabelField("Analysis scope", "All planet cells, neighboring-cell interfaces, and optional co-moving clusters");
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
                    "Deformation potential",
                    State.RunInterfaceDeformationDiagnostics
                        ? "Enabled: cluster/source/residual evidence scored on neighboring-cell interfaces"
                        : "Disabled: skip deformation-potential scoring for this run");
                EditorGUILayout.LabelField(
                    "Cluster-relative motion gate",
                    State.RunInterfaceDeformationDiagnostics
                        ? $"{State.MinimumClusterRelativeMotionCmPerYear:F2} cm/yr"
                        : "Not used while deformation potential is disabled");
                EditorGUILayout.LabelField(
                    "Source contribution gate",
                    State.RunInterfaceDeformationDiagnostics
                        ? $"{State.MinimumSourceContributionSpeedCmPerYear:F2} cm/yr and {State.MinimumSourceDivergenceAngleDegrees:F1} degrees"
                        : "Not used while deformation potential is disabled");
                EditorGUILayout.LabelField(
                    "Residual tension gate",
                    State.RunInterfaceDeformationDiagnostics
                        ? $"{State.MinimumResidualTensionCmPerYear:F2} cm/yr"
                        : "Not used while deformation potential is disabled");
                EditorGUILayout.LabelField(
                    "Heuristic localization",
                    $"intra-cluster {SupercontinentBreakupAnalysisDefaults.IntraClusterEvidenceMultiplier:F2}x, craton interior opening {SupercontinentBreakupAnalysisDefaults.CratonInteriorSuppressionMultiplier:F2}x, weak-zone relief {SupercontinentBreakupAnalysisDefaults.WeakZoneThresholdRelief:P0}, material contrast {SupercontinentBreakupAnalysisDefaults.MaterialContrastBoost:F2}x");
                EditorGUILayout.LabelField(
                    "One-ring smoothing",
                    State.UseOneRingDeformationPotentialSmoothing
                        ? $"{SupercontinentBreakupAnalysisDefaults.OneRingSmoothingInfluence:F2} influence on class-specific scores"
                        : "Disabled");
                EditorGUILayout.LabelField(
                    "Deformation visualization threshold",
                    $"{SupercontinentBreakupVisualizationOptions.ClampDeformationPotentialScore(State.MinimumDeformationCandidateScore):F2} minimum score; opening {(State.ShowOpeningCandidates ? "on" : "off")}, closing {(State.ShowClosingCandidates ? "on" : "off")}, shearing {(State.ShowShearCandidates ? "on" : "off")}, mixed {(State.ShowMixedCandidates ? "on" : "off")}");
                EditorGUILayout.LabelField(
                    "Mixed candidate component share",
                    $"{SupercontinentBreakupAnalysisDefaults.MixedCandidateComponentShareThreshold * 100d:F0}% of interface-relative motion (dimensionless heuristic)");
                EditorGUILayout.LabelField(
                    "Craton interior suppression",
                    $"{SupercontinentBreakupAnalysisDefaults.CratonInteriorSuppression:F2}x subtracted inside craton-to-craton interiors; craton margins can still score through weak or high-contrast neighbors");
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
                    "Derive co-moving clusters",
                    DescribeClusterDerivationRequest(State.ClusterRunMode));
                EditorGUILayout.LabelField(
                    "Cluster metric",
                    DescribeClusterMetric(State.ClusterMetric));
                EditorGUILayout.LabelField(
                    "Rigid-domain preclustering",
                    State.ApplyRigidDomainPreclustering
                        ? "Enabled: connected craton / rigid-domain footprints seed indivisible final co-moving cluster candidates"
                        : "Disabled: default direction-only cluster assembly");
                EditorGUILayout.LabelField(
                    "Rheology-aware interface cost",
                    State.UseRheologyAwareInterfaceCost
                        ? "Enabled: Level 3 interface retention adds cluster-only degree cost across weak or high-contrast interfaces"
                        : "Disabled: legacy direction-only cluster membership");
                EditorGUILayout.LabelField(
                    "Cluster metric tolerance",
                    State.ClusterMetric == SupercontinentBreakupClusterMetric.SphericalFlowCoherence
                        ? $"{State.SphericalFlowCoherenceToleranceDegrees:F1} degrees accumulated candidate path and RMS covariant direction change across interface midpoint tangent planes"
                        : $"{State.ClusterDirectionToleranceDegrees:F1} degrees against the fitted Euler-pole direction model");
                EditorGUILayout.LabelField(
                    "Subduction convergence source control",
                    $"{ResolveCurrentOrPendingSubductionZoneCount()} identified zones, {ResolveCurrentOrPendingSubductionOverrideCount()} analysis-local overrides");
                EditorGUILayout.LabelField(
                    "Source-geometry treatment",
                    "Subduction zones remain authored source geometry for this cut; the analysis does not advect or re-sample them across other ages");
                EditorGUILayout.LabelField(
                    "Visualization ownership",
                    "Runtime analysis host owns transmitted-field arrows, deformation-potential border bands/cell fill, cluster fills, internal cluster boundary border bands, and composition delta fills");
                EditorGUILayout.LabelField("Visualization story", DescribeVisualizationStory());
                EditorGUILayout.LabelField(
                    "Cluster fill colors",
                    "Stable categorical display colors by cluster id; not speed, area, material composition, or magnitude");
                EditorGUILayout.LabelField(
                    "Internal cluster boundary border bands",
                    "Black display/readability bands on interfaces between final clusters; not a magnitude or force readout");
                EditorGUILayout.LabelField(
                    "Deformation-potential border bands",
                    "Colored neighboring-cell interface border bands for opening, closing, shearing, or mixed potential. Scores are evidence interpretation, not a forward tectonic simulation.");
                EditorGUILayout.LabelField(
                    "Cluster number labels",
                    $"Display/readability text glyphs showing final cluster id at a representative cluster position; measured glyph height is fitted to the approximate resolution {SupercontinentBreakupClusterLabelRenderer.LabelReferenceResolution} cell edge length, not speed, area, or ranking");
                EditorGUILayout.LabelField(
                    "Cluster direction arrows",
                    $"Black display/readability arrows showing fitted-pole expected direction or representative flow direction, depending on the cluster metric; length is {SupercontinentBreakupClusterLabelRenderer.ClusterDirectionArrowReferenceCellLengths:F0} approximate resolution {SupercontinentBreakupClusterLabelRenderer.LabelReferenceResolution} cell lengths, not speed, area, or magnitude");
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
                    "Supercontinent Breakup can stop at the transmitted motion field or derive co-moving clusters from stored transmitted-motion directions in the current field. Cluster membership is selected before derivation: the default fitted-pole metric finds contiguous regions explainable by one angular-velocity axis, while Spherical Flow Coherence finds smooth tangent direction-field patches on the sphere.",
                    MessageType.Info);
                EditorGUILayout.HelpBox(
                    "The composition delta diagnostic isolates transmission composition sensitivity by solving the same source state twice: once at Level 1 Topology Only and once at the active transmitted-motion level. It reports vector delta in cm/yr and counts cells whose stable transmitted direction changes by more than the surfaced degree threshold.",
                    MessageType.None);
                EditorGUILayout.HelpBox(
                    "The transmitted motion layer shows tangential surface motion in cm/yr. Spherical Flow Coherence compares neighboring stored directions only after parallel transport into the shared interface midpoint tangent plane, then gates each candidate by accumulated path drift from the cluster seed and gates the cluster by RMS accumulated error. Optional composition delta fills mark cells whose active-level transmitted vector differs from the Level 1 baseline by at least the surfaced cm/yr threshold.",
                    MessageType.None);
                EditorGUILayout.HelpBox(
                    "Deformation potential compares cluster, source, and residual evidence only after vectors are transported into the interface midpoint tangent plane. Opening, closing, and shearing classes are evidence interpretations, not future deformation guarantees or plate-boundary creation.",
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
                    "Deformation potential",
                    result.Summary.InterfaceDeformationDiagnosticRequested
                        ? result.Summary.HasInterfaceDeformationDiagnostics
                            ? "Derived for this run"
                            : "Requested; no comparable interfaces available"
                        : "Not requested for this run");
                DrawInterfaceDeformationSummary(result);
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
                DrawClusterSummary(result);
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("Current visualization", DescribeVisualizationStory());
                DrawVisualizationSummary(result);

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private static void DrawInterfaceDeformationSummary(
            SupercontinentBreakupAnalysisResult result) {
            if (result?.Summary == null) {
                return;
            }

            EditorGUILayout.LabelField("Deformation Potential", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Run status",
                result.Summary.InterfaceDeformationDiagnosticRequested
                    ? result.Summary.HasInterfaceDeformationDiagnostics
                        ? "Derived for this run"
                        : "Requested, but no comparable interfaces were available"
                    : "Not requested for this run");
            if (!result.Summary.InterfaceDeformationDiagnosticRequested) {
                EditorGUILayout.HelpBox(
                    "Deformation-potential scoring was skipped. This run may still include interface topology for co-moving cluster context when cluster derivation was enabled.",
                    MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField(
                "Cluster-relative motion gate",
                $"{result.Summary.MinimumClusterRelativeMotionCmPerYear:F2} cm/yr");
            EditorGUILayout.LabelField(
                "Source contribution gate",
                $"{result.Summary.MinimumSourceContributionSpeedCmPerYear:F2} cm/yr, {result.Summary.MinimumSourceDivergenceAngleDegrees:F1} degrees");
            EditorGUILayout.LabelField(
                "Residual tension gate",
                $"{result.Summary.MinimumResidualTensionCmPerYear:F2} cm/yr");
            EditorGUILayout.LabelField(
                "Comparable interfaces",
                result.Summary.InterfaceComparableCount.ToString());
            EditorGUILayout.LabelField(
                "No-potential interfaces",
                result.Summary.InterfaceWeakCount.ToString());
            EditorGUILayout.LabelField(
                "Opening-potential interfaces",
                result.Summary.InterfaceOpeningDominantCount.ToString());
            EditorGUILayout.LabelField(
                "Closing-potential interfaces",
                result.Summary.InterfaceClosingDominantCount.ToString());
            EditorGUILayout.LabelField(
                "Shearing-potential interfaces",
                result.Summary.InterfaceShearDominantCount.ToString());
            EditorGUILayout.LabelField(
                "Mixed-potential interfaces",
                result.Summary.InterfaceMixedCount.ToString());
            EditorGUILayout.LabelField(
                "Source-resolved fields",
                result.SourceResolvedTransmittedMotionFields?.DiagnosticStatus ?? "Not computed");
            EditorGUILayout.LabelField(
                "Visible potential",
                $"{result.Summary.DeformationPotentialInterfaceCount} interfaces, mean score {result.Summary.MeanDeformationPotentialScore:F2}, peak {result.Summary.PeakDeformationPotentialScore:F2}");
            EditorGUILayout.LabelField(
                "Opening potential",
                result.Summary.OpeningPotentialInterfaceCount.ToString());
            EditorGUILayout.LabelField(
                "Closing potential",
                result.Summary.ClosingPotentialInterfaceCount.ToString());
            EditorGUILayout.LabelField(
                "Shearing potential",
                result.Summary.ShearingPotentialInterfaceCount.ToString());
            EditorGUILayout.LabelField(
                "Mixed potential",
                result.Summary.MixedPotentialInterfaceCount.ToString());
            if (result.Summary.InternalClusterBoundaryComparableInterfaceCount > 0 ||
                result.Summary.ClusterDerivationStatus == SupercontinentBreakupClusterDerivationStatus.Derived ||
                result.Summary.ClusterDerivationStatus ==
                SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField) {
                EditorGUILayout.LabelField(
                    "Internal-cluster-boundary comparable interfaces",
                    result.Summary.InternalClusterBoundaryComparableInterfaceCount.ToString());
            }

            EditorGUILayout.HelpBox(
                "Counts use evidence scored in each interface midpoint tangent plane. Clusters are required, source-resolved fields are computed automatically when potential is enabled, and material/rheology localizes scored evidence without creating potential by itself. The visualization threshold and class filters do not change the stored run summary.",
                MessageType.None);
        }

        private void DrawClusterSummary(SupercontinentBreakupAnalysisResult result) {
            if (result?.ClusterResult == null) {
                return;
            }

            SupercontinentBreakupClusterResult clusterResult = result.ClusterResult;
            EditorGUILayout.LabelField("Co-Moving Clusters", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Derive co-moving clusters",
                DescribeClusterDerivationRequest(result.Summary.ClusterRunMode));
            EditorGUILayout.LabelField("Derivation status", DescribeClusterDerivationStatus(clusterResult.Status));
            EditorGUILayout.LabelField("Cluster metric", DescribeClusterMetric(result.Summary.ClusterMetric));
            EditorGUILayout.LabelField(
                "Rigid-domain preclustering",
                result.Summary.ApplyRigidDomainPreclustering ? "Enabled" : "Disabled");
            EditorGUILayout.LabelField(
                "Rheology-aware interface cost",
                result.Summary.UseRheologyAwareInterfaceCost ? "Enabled" : "Disabled");
            EditorGUILayout.LabelField(
                "Cluster settings",
                result.Summary.ClusterMetric == SupercontinentBreakupClusterMetric.SphericalFlowCoherence
                    ? $"{result.Summary.SphericalFlowCoherenceToleranceDegrees:F1} degrees accumulated candidate-path and RMS spherical flow coherence tolerance; magnitude, scalar speed, composition-delta diagnostics, and area cleanup ignored"
                    : $"{result.Summary.MaximumClusterDirectionResidualDegrees:F1} degrees maximum fitted-pole residual; magnitude, scalar speed, composition-delta diagnostics, and area cleanup ignored");

            if (clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.NotRequested ||
                clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.Unavailable) {
                EditorGUILayout.HelpBox(
                    clusterResult.DiagnosticStatus ?? "Cluster derivation did not produce memberships for this run.",
                    clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.NotRequested
                        ? MessageType.Info
                        : MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("Clusters", clusterResult.ClusterCount.ToString());
            if (result.Summary.ApplyRigidDomainPreclustering) {
                EditorGUILayout.LabelField(
                    "Rigid-domain seeds",
                    result.Summary.ClusterRigidDomainSeedCount.ToString());
                EditorGUILayout.LabelField(
                    "Rigid-domain candidate cells",
                    result.Summary.ClusterRigidDomainCandidateCellCount.ToString());
                EditorGUILayout.LabelField(
                    "Rigid-domain cells missing transmitted sample",
                    result.Summary.ClusterRigidDomainMissingTransmittedSampleCellCount.ToString());
                EditorGUILayout.LabelField(
                    "Rigid-domain samples missing stored direction",
                    result.Summary.ClusterRigidDomainDirectionlessTransmittedSampleCellCount.ToString());
                DrawRigidDomainSeedDiagnostics(clusterResult);
            }

            EditorGUILayout.LabelField("Cluster candidate cells", result.Summary.ClusterCandidateCellCount.ToString());
            EditorGUILayout.LabelField(
                "Cells missing transmitted sample",
                result.Summary.ClusterMissingTransmittedSampleCellCount.ToString());
            EditorGUILayout.LabelField(
                "Samples missing stored direction",
                result.Summary.ClusterDirectionlessTransmittedSampleCellCount.ToString());
            EditorGUILayout.LabelField(
                "Direction-comparable interfaces",
                result.Summary.ClusterDirectionComparableInterfaceCount.ToString());
            EditorGUILayout.LabelField(
                result.Summary.ClusterMetric == SupercontinentBreakupClusterMetric.SphericalFlowCoherence
                    ? "Accepted flow-coherence interfaces"
                    : "Accepted residual-fit interfaces",
                result.Summary.ClusterAcceptedDirectionInterfaceCount.ToString());
            EditorGUILayout.LabelField(
                result.Summary.ClusterMetric == SupercontinentBreakupClusterMetric.SphericalFlowCoherence
                    ? "Rejected high-coherence-error interfaces"
                    : "Rejected high-residual interfaces",
                result.Summary.ClusterRejectedHighResidualInterfaceCount.ToString());
            if (result.Summary.UseRheologyAwareInterfaceCost) {
                EditorGUILayout.LabelField(
                    "Rheology-cost comparable interfaces",
                    result.Summary.ClusterRheologyCostComparableInterfaceCount.ToString());
                EditorGUILayout.LabelField(
                    "Joins accepted with rheology cost",
                    $"{result.Summary.ClusterRheologyCostAcceptedJoinCount} (mean {result.Summary.ClusterAcceptedRheologyInterfaceCostMean:F2}, max {result.Summary.ClusterAcceptedRheologyInterfaceCostMax:F2})");
                EditorGUILayout.LabelField(
                    "Joins rejected by rheology cost",
                    $"{result.Summary.ClusterRheologyCostRejectedJoinCount} (mean {result.Summary.ClusterRejectedRheologyInterfaceCostMean:F2}, max {result.Summary.ClusterRejectedRheologyInterfaceCostMax:F2})");
            }

            if (result.Summary.ClusterMetric == SupercontinentBreakupClusterMetric.SphericalFlowCoherence) {
                DrawClusterFlowCoherenceDiagnostics(result, clusterResult);
            } else {
                DrawClusterResidualDiagnostics(clusterResult);
            }
            ResolveClusterAreaStats(clusterResult, out double meanAreaKm2, out double peakAreaKm2);
            EditorGUILayout.LabelField(
                "Mean cluster area",
                $"{meanAreaKm2:N0} km2");
            EditorGUILayout.LabelField(
                "Peak cluster area",
                $"{peakAreaKm2:N0} km2");
            EditorGUILayout.LabelField(
                "Internal cluster boundaries",
                clusterResult.InternalClusterBoundaryCount.ToString());
            if (!string.IsNullOrWhiteSpace(clusterResult.DiagnosticStatus)) {
                EditorGUILayout.HelpBox(clusterResult.DiagnosticStatus, MessageType.None);
            }
        }

        private static void DrawRigidDomainSeedDiagnostics(
            SupercontinentBreakupClusterResult clusterResult) {
            IReadOnlyList<SupercontinentBreakupRigidDomainSeedDiagnostic> diagnostics =
                clusterResult?.RigidDomainSeedDiagnostics;
            if (diagnostics == null || diagnostics.Count == 0) {
                return;
            }

            SupercontinentBreakupRigidDomainSeedDiagnostic largestSeed = null;
            SupercontinentBreakupRigidDomainSeedDiagnostic highestErrorSeed = null;
            for (int index = 0; index < diagnostics.Count; index++) {
                SupercontinentBreakupRigidDomainSeedDiagnostic diagnostic = diagnostics[index];
                if (diagnostic == null) {
                    continue;
                }

                if (largestSeed == null || diagnostic.MemberCellCount > largestSeed.MemberCellCount) {
                    largestSeed = diagnostic;
                }

                if (highestErrorSeed == null ||
                    diagnostic.InternalDirectionMaxErrorDegrees >
                    highestErrorSeed.InternalDirectionMaxErrorDegrees) {
                    highestErrorSeed = diagnostic;
                }
            }

            if (largestSeed != null) {
                EditorGUILayout.LabelField(
                    "Largest rigid-domain seed",
                    $"#{largestSeed.SeedId}: {largestSeed.MemberCellCount} members, {largestSeed.ComponentCandidateCellCount} candidate cells");
            }

            if (highestErrorSeed != null) {
                EditorGUILayout.LabelField(
                    "Highest-error rigid-domain seed",
                    $"#{highestErrorSeed.SeedId}: RMS {highestErrorSeed.InternalDirectionRmsErrorDegrees:F1} deg, max {highestErrorSeed.InternalDirectionMaxErrorDegrees:F1} deg");
            }
        }

        private static void DrawClusterResidualDiagnostics(SupercontinentBreakupClusterResult clusterResult) {
            SupercontinentBreakupClusterSummary highestResidualCluster = null;
            IReadOnlyList<SupercontinentBreakupClusterSummary> summaries = clusterResult?.ClusterSummaries;
            if (summaries != null) {
                for (int index = 0; index < summaries.Count; index++) {
                    SupercontinentBreakupClusterSummary summary = summaries[index];
                    if (summary?.HasFittedEulerPole != true) {
                        continue;
                    }

                    if (highestResidualCluster == null ||
                        summary.MaxDirectionResidualDegrees >
                        highestResidualCluster.MaxDirectionResidualDegrees) {
                        highestResidualCluster = summary;
                    }
                }
            }

            if (highestResidualCluster != null) {
                EditorGUILayout.LabelField(
                    "Highest-residual cluster",
                    $"#{highestResidualCluster.ClusterId}: mean {highestResidualCluster.MeanDirectionResidualDegrees:F1} deg, max {highestResidualCluster.MaxDirectionResidualDegrees:F1} deg, pole {FormatDirection(highestResidualCluster.FittedEulerPoleDirection)}");
            }

            IReadOnlyList<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejected =
                clusterResult?.RejectedHighResidualInterfaces;
            if (rejected == null || rejected.Count == 0) {
                return;
            }

            SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic highestRejected = null;
            SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic highestCostRejected = null;
            for (int index = 0; index < rejected.Count; index++) {
                SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic diagnostic = rejected[index];
                if (diagnostic == null) {
                    continue;
                }

                if (highestRejected == null ||
                    diagnostic.MaxDirectionResidualDegrees > highestRejected.MaxDirectionResidualDegrees) {
                    highestRejected = diagnostic;
                }

                if (diagnostic.RejectedByRheologyCost &&
                    (highestCostRejected == null ||
                     diagnostic.RheologyInterfaceCost > highestCostRejected.RheologyInterfaceCost)) {
                    highestCostRejected = diagnostic;
                }
            }

            if (highestRejected != null) {
                EditorGUILayout.LabelField(
                    "Highest rejected interface",
                    $"Interface {highestRejected.InterfaceId}: cells {highestRejected.FirstCellIndex}/{highestRejected.SecondCellIndex}, max {highestRejected.MaxDirectionResidualDegrees:F1} deg, pole {FormatDirection(highestRejected.FittedEulerPoleDirection)}");
            }

            if (highestCostRejected != null) {
                EditorGUILayout.LabelField(
                    "Highest rheology-cost rejection",
                    $"Interface {highestCostRejected.InterfaceId}: cost {highestCostRejected.RheologyInterfaceCost:F2}, penalty {highestCostRejected.RheologyPenaltyDegrees:F1} deg");
            }
        }

        private static void DrawClusterFlowCoherenceDiagnostics(
            SupercontinentBreakupAnalysisResult result,
            SupercontinentBreakupClusterResult clusterResult) {
            EditorGUILayout.LabelField(
                "RMS coherence error",
                $"{result.Summary.ClusterRmsSphericalFlowCoherenceErrorDegrees:F1} deg");
            EditorGUILayout.LabelField(
                "Max coherence error",
                $"{result.Summary.ClusterMaxSphericalFlowCoherenceErrorDegrees:F1} deg");
            EditorGUILayout.LabelField(
                "Flow-comparable internal interfaces",
                result.Summary.ClusterSphericalFlowComparableInterfaceCount.ToString());
            EditorGUILayout.LabelField(
                "Flow-accepted internal interfaces",
                result.Summary.ClusterSphericalFlowAcceptedInterfaceCount.ToString());

            SupercontinentBreakupClusterSummary highestErrorCluster = null;
            IReadOnlyList<SupercontinentBreakupClusterSummary> summaries = clusterResult?.ClusterSummaries;
            if (summaries != null) {
                for (int index = 0; index < summaries.Count; index++) {
                    SupercontinentBreakupClusterSummary summary = summaries[index];
                    if (summary == null) {
                        continue;
                    }

                    if (highestErrorCluster == null ||
                        summary.MaxSphericalFlowCoherenceErrorDegrees >
                        highestErrorCluster.MaxSphericalFlowCoherenceErrorDegrees) {
                        highestErrorCluster = summary;
                    }
                }
            }

            if (highestErrorCluster != null) {
                EditorGUILayout.LabelField(
                    "Highest-coherence-error cluster",
                    $"#{highestErrorCluster.ClusterId}: RMS {highestErrorCluster.RmsSphericalFlowCoherenceErrorDegrees:F1} deg, max {highestErrorCluster.MaxSphericalFlowCoherenceErrorDegrees:F1} deg, interfaces {highestErrorCluster.SphericalFlowComparableInterfaceCount}");
            }

            IReadOnlyList<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejected =
                clusterResult?.RejectedHighResidualInterfaces;
            SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic highestCostRejected = null;
            if (rejected != null) {
                for (int index = 0; index < rejected.Count; index++) {
                    SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic diagnostic = rejected[index];
                    if (diagnostic?.RejectedByRheologyCost != true) {
                        continue;
                    }

                    if (highestCostRejected == null ||
                        diagnostic.RheologyInterfaceCost > highestCostRejected.RheologyInterfaceCost) {
                        highestCostRejected = diagnostic;
                    }
                }
            }

            if (highestCostRejected != null) {
                EditorGUILayout.LabelField(
                    "Highest rheology-cost rejection",
                    $"Interface {highestCostRejected.InterfaceId}: cost {highestCostRejected.RheologyInterfaceCost:F2}, penalty {highestCostRejected.RheologyPenaltyDegrees:F1} deg");
            }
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
            DrawClusterVisualizationOptions();
            EditorGUILayout.Space(6f);
            DrawDeformationCandidateVisualizationOptions();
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

        private void DrawDeformationCandidateVisualizationOptions() {
            EditorGUILayout.LabelField("Deformation Potential Surface", EditorStyles.boldLabel);
            bool hasCandidateDiagnostics = CurrentResult?.Summary?.HasInterfaceDeformationDiagnostics == true;
            bool hasCandidateScores = CurrentResult?.Summary?.DeformationPotentialInterfaceCount > 0;
            using (new EditorGUI.DisabledScope(!hasCandidateDiagnostics || !hasCandidateScores)) {
                State.ShowDeformationCandidateBorderBands = EditorGUILayout.Toggle(
                    ShowDeformationCandidateBorderBandsContent,
                    State.ShowDeformationCandidateBorderBands);
                State.ShowAdjacentCellDeformationCandidateFills = EditorGUILayout.Toggle(
                    ShowAdjacentCellDeformationCandidateFillsContent,
                    State.ShowAdjacentCellDeformationCandidateFills);
                State.MinimumDeformationCandidateScore =
                    SupercontinentBreakupVisualizationOptions.ClampDeformationCandidateScore(
                        EditorGUILayout.Slider(
                            MinimumDeformationCandidateScoreContent,
                            (float)State.MinimumDeformationCandidateScore,
                            0f,
                            1f));
                State.ShowOpeningCandidates = EditorGUILayout.Toggle(
                    ShowOpeningCandidatesContent,
                    State.ShowOpeningCandidates);
                State.ShowClosingCandidates = EditorGUILayout.Toggle(
                    ShowClosingCandidatesContent,
                    State.ShowClosingCandidates);
                State.ShowShearCandidates = EditorGUILayout.Toggle(
                    ShowShearCandidatesContent,
                    State.ShowShearCandidates);
                State.ShowMixedCandidates = EditorGUILayout.Toggle(
                    ShowMixedCandidatesContent,
                    State.ShowMixedCandidates);
            }

            int visibleCandidateCount = CountVisibleDeformationCandidateInterfaces();
            if (State.ShowDeformationCandidateBorderBands && visibleCandidateCount > 0) {
                DrawLegendSwatch(
                    SupercontinentBreakupSurfaceState.OpeningPotentialColor,
                    "Opening potential border band (rift / extension potential)");
                DrawLegendSwatch(
                    SupercontinentBreakupSurfaceState.ClosingPotentialColor,
                    "Closing potential border band (collision / shortening / subduction potential)");
                DrawLegendSwatch(
                    SupercontinentBreakupSurfaceState.ShearingPotentialColor,
                    "Shearing potential border band (transform-like / distributed shear potential)");
                DrawLegendSwatch(
                    SupercontinentBreakupSurfaceState.MixedPotentialColor,
                    "Mixed potential border band (multiple strong evidence classes)");
            }

            EditorGUILayout.HelpBox(
                !hasCandidateDiagnostics
                    ? "No deformation-potential surface is available because deformation potential was not derived for this run."
                    : !hasCandidateScores
                        ? "No visible deformation potential is available for this run at the analysis default score floor."
                        : (!State.ShowDeformationCandidateBorderBands &&
                           !State.ShowAdjacentCellDeformationCandidateFills)
                            ? "All deformation-potential surface channels are currently hidden. Enable Deformation Potential Border Bands or Deformation Potential Cell Fill to inspect locations without changing the underlying run."
                        : !BuildVisualizationOptions().HasAnyEnabledDeformationPotentialClass
                            ? "All deformation-potential classes are currently hidden, so no deformation-potential surface will render until at least one class filter is enabled."
                            : visibleCandidateCount > 0
                                ? $"Deformation-potential border bands show neighboring-cell interface potential only. {visibleCandidateCount} interfaces currently pass the {State.MinimumDeformationCandidateScore:F2} minimum score and class filters. Intensity is the dimensionless final potential score after evidence scoring and optional class-specific smoothing. This is an interpretation layer, not a forward tectonic simulation. If deformation-potential cell fill is also enabled, it temporarily replaces cluster fill at potential-adjacent cells for inspection."
                                : $"Deformation potential exists, but no interfaces currently pass the {State.MinimumDeformationCandidateScore:F2} minimum score and class filters. Lower the threshold or widen the class filters to show more potential.",
                MessageType.None);
        }

        private void DrawClusterVisualizationOptions() {
            EditorGUILayout.LabelField("Co-Moving Cluster Surface", EditorStyles.boldLabel);
            bool hasClusterResult = CurrentResult?.ClusterResult?.Memberships != null &&
                                    CurrentResult.ClusterResult.Memberships.Count > 0 &&
                                    (CurrentResult.ClusterResult.Status ==
                                     SupercontinentBreakupClusterDerivationStatus.Derived ||
                                     CurrentResult.ClusterResult.Status ==
                                     SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField);
            using (new EditorGUI.DisabledScope(!hasClusterResult)) {
                State.ShowClusterFills = EditorGUILayout.Toggle(
                    ShowClusterFillsContent,
                    State.ShowClusterFills);
                State.ShowInternalClusterBoundaryBorderBands = EditorGUILayout.Toggle(
                    ShowInternalClusterBoundaryBorderBandsContent,
                    State.ShowInternalClusterBoundaryBorderBands);
                State.ShowClusterNumberLabels = EditorGUILayout.Toggle(
                    ShowClusterNumberLabelsContent,
                    State.ShowClusterNumberLabels);
                State.ShowClusterDirectionArrows = EditorGUILayout.Toggle(
                    ShowClusterDirectionArrowsContent,
                    State.ShowClusterDirectionArrows);
            }

            if (State.ShowClusterFills && hasClusterResult) {
                DrawLegendSwatch(
                    SupercontinentBreakupSurfaceState.ResolveClusterFillColor(0),
                    "Cluster fill (stable categorical identity color by cluster id)");
            }

            if (State.ShowInternalClusterBoundaryBorderBands && hasClusterResult) {
                DrawLegendSwatch(
                    SupercontinentBreakupSurfaceState.InternalClusterBoundaryBorderBandColor,
                    "Internal cluster boundary border band (neighboring final clusters differ)");
            }

            EditorGUILayout.HelpBox(
                "Cluster fills and internal cluster boundary border bands paint the shared planet surface only when a derived cluster result is available. Cluster number labels draw the final cluster id at a representative position. Black cluster direction arrows show the selected metric's representative direction: fitted-pole expected direction for fitted-pole clusters, or transported mean stored direction for Spherical Flow Coherence clusters. They are fixed-length readability markers, not magnitude readouts. Cluster fills identify final co-moving cluster membership only. Internal cluster boundary border bands mark interfaces where neighboring cells belong to different final clusters and are not deformation evidence by themselves. Composition delta remains the fallback fill when cluster fills are visible. Deformation-potential cell fill, when enabled, is a deliberate inspection surface layer that temporarily replaces cluster color at potential-adjacent cells.",
                MessageType.None);
        }

        private void RunBreakupScaffold() {
            bool shouldRestoreVisualization = State.ShowVisualization;
            ClearVisualization();
            SupercontinentBreakupSurfaceState.Clear();
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.AnalysisActivationChanged);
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

        private void DeriveClustersFromCachedField() {
            if (CurrentRun == null || CurrentResult == null) {
                return;
            }

            // Cached derivation keeps one visible result owner by replacing the shared analysis run
            // envelope. The transmitted field is reused; only cluster interpretation is refreshed.
            bool shouldRestoreVisualization = State.ShowVisualization;
            ClearVisualization();
            SupercontinentBreakupSurfaceState.Clear();
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.AnalysisActivationChanged);
            State.ShowVisualization = false;

            SupercontinentBreakupAnalysisSettings settings = BuildSettingsFromState();
            settings.ClusterRunMode = SupercontinentBreakupClusterRunMode.FieldWithClusters;
            SupercontinentBreakupAnalysisResult result =
                SupercontinentBreakupAnalysis.DeriveClustersFromCachedField(
                    CurrentRun.Context,
                    settings,
                    CurrentResult);
            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> replacementRun =
                new(
                    Analysis.Metadata,
                    CurrentRun.Context,
                    null,
                    settings,
                    result);
            SetCurrentRun(replacementRun);

            if (result.Success && shouldRestoreVisualization) {
                State.ShowVisualization = true;
                RenderVisualization();
            }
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
                ShowClusterFills = State.ShowClusterFills,
                ShowInternalClusterBoundaryBorderBands = State.ShowInternalClusterBoundaryBorderBands,
                ShowDeformationPotentialBorderBands = State.ShowDeformationCandidateBorderBands,
                ShowAdjacentCellDeformationPotentialFills =
                    State.ShowAdjacentCellDeformationCandidateFills,
                MinimumVisibleDeformationPotentialScore = State.MinimumDeformationCandidateScore,
                ShowOpeningPotential = State.ShowOpeningCandidates,
                ShowClosingPotential = State.ShowClosingCandidates,
                ShowShearingPotential = State.ShowShearCandidates,
                ShowMixedPotential = State.ShowMixedCandidates,
                ShowClusterNumberLabels = State.ShowClusterNumberLabels,
                ShowClusterDirectionArrows = State.ShowClusterDirectionArrows,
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
            string message = IsAnySurfaceOverlayEnabled()
                ? $"Shared Cell Color Mode is currently {activeColorMode}. Supercontinent Breakup surface layers paint analysis-owned cluster fills, internal cluster boundary border bands, deformation-potential border bands or deformation-potential cell fill, and composition delta fills on top of that current shared base mode. Changing Cell Color Mode stays allowed and immediately updates the base surface under the analysis layer."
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

        private static double DrawSusceptibilityInfluenceSlider(
            GUIContent content,
            double currentValue,
            double fallback) {
            double normalized = SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                currentValue,
                fallback);
            float sliderValue = EditorGUILayout.Slider(
                content,
                (float)normalized,
                (float)SupercontinentBreakupAnalysisDefaults.MinimumSusceptibilityInfluence,
                (float)SupercontinentBreakupAnalysisDefaults.MaximumSusceptibilityInfluence);
            return SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                sliderValue,
                fallback);
        }

        private static SupercontinentBreakupClusterRunMode DrawDeriveCoMovingClustersToggle(
            SupercontinentBreakupClusterRunMode currentMode) {
            bool deriveClusters = currentMode != SupercontinentBreakupClusterRunMode.FieldOnly;
            return EditorGUILayout.Toggle(DeriveCoMovingClustersContent, deriveClusters)
                ? SupercontinentBreakupClusterRunMode.FieldWithClusters
                : SupercontinentBreakupClusterRunMode.FieldOnly;
        }

        private static SupercontinentBreakupClusterMetric DrawClusterMetricPopup(
            SupercontinentBreakupClusterMetric currentMetric) {
            int selectedIndex = Array.IndexOf(ClusterMetricValues, currentMetric);
            if (selectedIndex < 0) {
                selectedIndex = Array.IndexOf(
                    ClusterMetricValues,
                    SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual);
            }

            int nextIndex = EditorGUILayout.Popup(
                ClusterMetricContent,
                Math.Max(0, selectedIndex),
                ClusterMetricOptions);
            return ClusterMetricValues[Math.Clamp(
                nextIndex,
                0,
                ClusterMetricValues.Length - 1)];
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

        private bool HasPendingFieldRerunRequirement() {
            // These settings change the transmitted field or source inventory. Optional deformation
            // readout settings are deliberately excluded so cached-field cluster derivation remains
            // available when the user only changed a diagnostic toggle.
            // Cluster-only controls are deliberately excluded so cached-field derivation remains available.
            return HasPendingTransmissionLevelChange(out _, out _) ||
                   HasPendingTransmissionCompositionChange(out _, out _) ||
                   HasPendingTransmissionRheologyRetentionChange(out _, out _, out _, out _) ||
                   HasPendingTimelineChange() ||
                   HasPendingSubductionConvergenceChange(out _, out _, out _, out _);
        }

        private bool HasPendingMinimumInterfaceRelativeMotionChange() {
            if (CurrentRun?.Settings == null) {
                return false;
            }

            if (!State.RunInterfaceDeformationDiagnostics &&
                !CurrentRun.Settings.RunInterfaceDeformationDiagnostics) {
                return false;
            }

            return Math.Abs(
                Math.Max(0d, CurrentRun.Settings.MinimumInterfaceRelativeMotionCmPerYear) -
                Math.Max(0d, State.MinimumInterfaceRelativeMotionCmPerYear)) > 1e-6d;
        }

        private bool HasPendingInterfaceDeformationDiagnosticRequestChange() {
            return CurrentRun?.Settings != null &&
                   CurrentRun.Settings.RunInterfaceDeformationDiagnostics !=
                   State.RunInterfaceDeformationDiagnostics;
        }

        private bool HasPendingGeologicalSusceptibilityChange() {
            SupercontinentBreakupAnalysisSettings currentSettings = CurrentRun?.Settings;
            if (currentSettings == null) {
                return false;
            }

            return currentSettings.UseGeologicalSusceptibilityWeighting !=
                   State.UseGeologicalSusceptibilityWeighting ||
                   Math.Abs(
                       currentSettings.RheologySusceptibilityInfluence -
                       State.RheologySusceptibilityInfluence) > 1e-6d ||
                   Math.Abs(
                       currentSettings.MaterialContrastSusceptibilityInfluence -
                       State.MaterialContrastSusceptibilityInfluence) > 1e-6d ||
                   Math.Abs(
                       currentSettings.WeakZoneSusceptibilityInfluence -
                       State.WeakZoneSusceptibilityInfluence) > 1e-6d ||
                   Math.Abs(
                       currentSettings.ClusterSeparationSusceptibilityInfluence -
                       State.ClusterSeparationSusceptibilityInfluence) > 1e-6d;
        }

        private bool HasPendingTimelineChange() {
            if (CurrentRun == null) {
                return false;
            }

            double currentRunTime = CurrentRun.Context.TimelineTimeMa ?? double.NaN;
            return Math.Abs(currentRunTime - TimelineValue) > 1e-6d;
        }

        private bool HasPendingClusterSettingChange() {
            if (CurrentRun?.Settings == null) {
                return false;
            }

            SupercontinentBreakupAnalysisSettings currentSettings = CurrentRun.Settings;
            return currentSettings.ClusterMetric != State.ClusterMetric ||
                   currentSettings.ApplyRigidDomainPreclustering != State.ApplyRigidDomainPreclustering ||
                   currentSettings.UseRheologyAwareInterfaceCost != State.UseRheologyAwareInterfaceCost ||
                   Math.Abs(
                       currentSettings.MaximumClusterDirectionResidualDegrees -
                       State.ClusterDirectionToleranceDegrees) > 1e-6d ||
                   Math.Abs(
                       currentSettings.SphericalFlowCoherenceToleranceDegrees -
                       State.SphericalFlowCoherenceToleranceDegrees) > 1e-6d;
        }

        private bool CanDeriveClustersFromCachedField(out string status) {
            status = null;
            if (CurrentRun == null || CurrentResult == null) {
                status = "Run Planet Analysis once before deriving clusters from a cached transmitted field.";
                return false;
            }

            if (!CurrentResult.Success) {
                status = "The current run failed, so there is no compatible transmitted field for cached cluster derivation.";
                return false;
            }

            if (CurrentResult.PlanetTransmittedMotionField == null ||
                !CurrentResult.PlanetTransmittedMotionField.HasPayload(
                    TransmittedAppliedMotionPayload.ReadoutSamples)) {
                status = "The current run has no transmitted-motion readout samples to reuse for cached cluster derivation.";
                return false;
            }

            if (HasPendingFieldRerunRequirement()) {
                status = "Cached cluster derivation is disabled because transmission, source, or timeline settings changed. Rerun Planet Analysis first.";
                return false;
            }

            bool hasPendingClusterSettingChange = HasPendingClusterSettingChange();
            bool hasPendingSusceptibilityChange = HasPendingGeologicalSusceptibilityChange();
            SupercontinentBreakupClusterDerivationStatus clusterStatus =
                CurrentResult.ClusterResult?.Status ??
                SupercontinentBreakupClusterDerivationStatus.NotYetDerived;
            if ((clusterStatus == SupercontinentBreakupClusterDerivationStatus.Derived ||
                clusterStatus == SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField) &&
                !hasPendingClusterSettingChange &&
                !hasPendingSusceptibilityChange) {
                status = "Clusters and deformation-potential scores already match the current cluster and potential settings for this transmitted field. Change one cluster-only or potential setting to make cached-field derivation available.";
                return false;
            }

            status = clusterStatus switch {
                SupercontinentBreakupClusterDerivationStatus.NotRequested =>
                    "The current run skipped cluster derivation, but can derive clusters from its cached transmitted field without rerunning transmission.",
                SupercontinentBreakupClusterDerivationStatus.Derived =>
                    "Pending cluster metric, tolerance, rigid-domain preclustering, rheology-aware interface cost, or susceptibility weighting can reinterpret the current transmitted field without rerunning transmission.",
                SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField =>
                    "Pending cluster metric, tolerance, rigid-domain preclustering, rheology-aware interface cost, or susceptibility weighting can reinterpret the current transmitted field without rerunning transmission.",
                _ =>
                    "The current transmitted field can be reused for cached cluster derivation."
            };
            return true;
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
                RunInterfaceDeformationDiagnostics = State.RunInterfaceDeformationDiagnostics,
                IncludeInterClusterDeformationPotential =
                    State.IncludeInterClusterDeformationPotential,
                IncludeIntraClusterDeformationPotential =
                    State.IncludeIntraClusterDeformationPotential,
                UseOneRingDeformationPotentialSmoothing =
                    State.UseOneRingDeformationPotentialSmoothing,
                MinimumClusterRelativeMotionCmPerYear =
                    State.MinimumClusterRelativeMotionCmPerYear,
                MinimumSourceContributionSpeedCmPerYear =
                    State.MinimumSourceContributionSpeedCmPerYear,
                MinimumSourceDivergenceAngleDegrees =
                    State.MinimumSourceDivergenceAngleDegrees,
                MinimumResidualTensionCmPerYear =
                    State.MinimumResidualTensionCmPerYear,
                MinimumVisibleDeformationPotentialScore =
                    State.MinimumDeformationCandidateScore,
                UseGeologicalSusceptibilityWeighting = State.UseGeologicalSusceptibilityWeighting,
                RheologySusceptibilityInfluence = State.RheologySusceptibilityInfluence,
                MaterialContrastSusceptibilityInfluence = State.MaterialContrastSusceptibilityInfluence,
                WeakZoneSusceptibilityInfluence = State.WeakZoneSusceptibilityInfluence,
                ClusterSeparationSusceptibilityInfluence =
                    State.ClusterSeparationSusceptibilityInfluence,
                RunCompositionDeltaDiagnostic = State.RunCompositionDeltaDiagnostic,
                CompositionDeltaDirectionThresholdDegrees = State.CompositionDeltaDirectionThresholdDegrees,
                CompositionDeltaFillMinimumVectorDeltaCmPerYear =
                    State.CompositionDeltaFillMinimumVectorDeltaCmPerYear,
                ClusterRunMode = State.ClusterRunMode,
                ClusterMetric = State.ClusterMetric,
                ApplyRigidDomainPreclustering = State.ApplyRigidDomainPreclustering,
                UseRheologyAwareInterfaceCost = State.UseRheologyAwareInterfaceCost,
                ClusterCoMotionToleranceCmPerYear = State.ClusterCoMotionToleranceCmPerYear,
                MaximumClusterDirectionResidualDegrees = State.ClusterDirectionToleranceDegrees,
                SphericalFlowCoherenceToleranceDegrees =
                    State.SphericalFlowCoherenceToleranceDegrees,
                ClusterSpeedToleranceCmPerYear = State.ClusterSpeedToleranceCmPerYear,
                MinimumClusterTransmittedSpeedCmPerYear =
                    State.MinimumClusterTransmittedSpeedCmPerYear,
                ConsiderClusterSpeedMagnitude = State.ConsiderClusterSpeedMagnitude,
                ClusterCohesionInfluence = State.ClusterCohesionInfluence,
                MinimumClusterAreaKm2 = State.MinimumClusterAreaKm2,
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

        private static void ResolveClusterAreaStats(
            SupercontinentBreakupClusterResult clusterResult,
            out double meanAreaKm2,
            out double peakAreaKm2) {
            meanAreaKm2 = 0d;
            peakAreaKm2 = 0d;
            if (clusterResult == null) {
                return;
            }

            IReadOnlyList<SupercontinentBreakupClusterSummary> summaries = clusterResult.ClusterSummaries;
            int countedClusters = 0;
            if (summaries != null && summaries.Count > 0) {
                for (int index = 0; index < summaries.Count; index++) {
                    double areaKm2 = Math.Max(0d, summaries[index]?.AreaKm2 ?? 0d);
                    meanAreaKm2 += areaKm2;
                    peakAreaKm2 = Math.Max(peakAreaKm2, areaKm2);
                    countedClusters++;
                }
            } else if (clusterResult.Memberships != null) {
                for (int index = 0; index < clusterResult.Memberships.Count; index++) {
                    double areaKm2 = Math.Max(0d, clusterResult.Memberships[index]?.AreaKm2 ?? 0d);
                    meanAreaKm2 += areaKm2;
                    peakAreaKm2 = Math.Max(peakAreaKm2, areaKm2);
                    countedClusters++;
                }
            }

            if (countedClusters > 0) {
                meanAreaKm2 /= countedClusters;
            }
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

            if (result.Summary?.DeformationPotentialInterfaceCount > 0 &&
                (State.ShowDeformationCandidateBorderBands ||
                 State.ShowAdjacentCellDeformationCandidateFills)) {
                int visibleCandidateCount = CountVisibleDeformationCandidateInterfaces();
                string borderBandStatus = State.ShowDeformationCandidateBorderBands
                    ? visibleCandidateCount > 0
                        ? $"{visibleCandidateCount} deformation-potential border bands"
                        : "deformation-potential border bands enabled, but no interfaces currently pass the active score/class filters"
                    : "deformation-potential border bands hidden";
                string adjacentFillStatus = State.ShowAdjacentCellDeformationCandidateFills
                    ? "deformation-potential cell fill enabled for nearby interface potential"
                    : "deformation-potential cell fill hidden";
                EditorGUILayout.HelpBox(
                    $"Deformation-potential visualization is enabled: {borderBandStatus}; {adjacentFillStatus}. Minimum score is {State.MinimumDeformationCandidateScore:F2}; opening {(State.ShowOpeningCandidates ? "on" : "off")}, closing {(State.ShowClosingCandidates ? "on" : "off")}, shearing {(State.ShowShearCandidates ? "on" : "off")}, mixed {(State.ShowMixedCandidates ? "on" : "off")}. High scores mean stronger deformation-potential evidence, not predictions. Cluster fills, when shown, remain categorical identity only, and internal cluster boundary border bands are not deformation evidence by themselves.",
                    MessageType.None);
            }

            bool hasClusterResult = result.ClusterResult?.Memberships != null &&
                                    result.ClusterResult.Memberships.Count > 0 &&
                                    (result.ClusterResult.Status ==
                                     SupercontinentBreakupClusterDerivationStatus.Derived ||
                                     result.ClusterResult.Status ==
                                     SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField);
            if (hasClusterResult &&
                (State.ShowClusterFills ||
                 State.ShowInternalClusterBoundaryBorderBands ||
                 State.ShowClusterNumberLabels ||
                 State.ShowClusterDirectionArrows)) {
                string fillStatus = State.ShowClusterFills
                    ? $"{result.ClusterResult.ClusterCount} stable categorical cluster fills"
                    : "cluster fills hidden";
                string boundaryStatus = State.ShowInternalClusterBoundaryBorderBands
                    ? $"{result.ClusterResult.InternalClusterBoundaryCount} internal cluster boundary border bands"
                    : "internal cluster boundary border bands hidden";
                string labelStatus = State.ShowClusterNumberLabels
                    ? $"{result.ClusterResult.ClusterCount} cluster number labels"
                    : "cluster number labels hidden";
                string arrowStatus = State.ShowClusterDirectionArrows
                    ? $"{result.ClusterResult.ClusterCount} black cluster direction arrows"
                    : "cluster direction arrows hidden";
                EditorGUILayout.HelpBox(
                    $"Co-moving cluster visualization is enabled: {fillStatus}; {boundaryStatus}; {labelStatus}; {arrowStatus}. Cluster fill color identifies final cluster membership only. Boundary bands identify interfaces between different final clusters and do not encode motion magnitude. Labels show the final cluster id. Black arrows show the selected metric's representative direction only.",
                    MessageType.None);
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
                : "no shared surface layer";
            if (HasCurrentDeformationCandidateSurfaceResult()) {
                string candidateBands = State.ShowDeformationCandidateBorderBands
                    ? "deformation-potential border bands"
                    : "deformation-potential border bands hidden";
                string candidateFills = State.ShowAdjacentCellDeformationCandidateFills
                    ? "deformation-potential cell fill"
                    : "deformation-potential cell fill hidden";
                surfaceOverlay = State.ShowCompositionDeltaFills
                    ? $"{candidateBands}, {candidateFills}, and composition delta fills"
                    : $"{candidateBands} and {candidateFills}";
            }
            if (HasCurrentClusterSurfaceResult() &&
                (State.ShowClusterFills ||
                 State.ShowInternalClusterBoundaryBorderBands ||
                 State.ShowClusterNumberLabels ||
                 State.ShowClusterDirectionArrows)) {
                string clusterFill = State.ShowClusterFills
                    ? "cluster fills"
                    : "cluster fills hidden";
                string clusterBands = State.ShowInternalClusterBoundaryBorderBands
                    ? "internal cluster boundary border bands"
                    : "internal cluster boundary border bands hidden";
                string clusterLabels = State.ShowClusterNumberLabels
                    ? "cluster number labels"
                    : "cluster number labels hidden";
                string clusterArrows = State.ShowClusterDirectionArrows
                    ? "black cluster direction arrows"
                    : "cluster direction arrows hidden";
                string candidateOverlay = HasCurrentDeformationCandidateSurfaceResult()
                    ? ", separate deformation-potential surface layers"
                    : string.Empty;
                surfaceOverlay = State.ShowCompositionDeltaFills
                    ? $"{clusterFill}, {clusterBands}, {clusterLabels}, {clusterArrows}{candidateOverlay}, and composition delta fallback fills"
                    : $"{clusterFill}, {clusterBands}, {clusterLabels}, {clusterArrows}{candidateOverlay}";
            }
            return $"{transmittedField}; {surfaceOverlay}";
        }

        private static string DescribeClusterDerivationRequest(SupercontinentBreakupClusterRunMode mode) {
            return mode == SupercontinentBreakupClusterRunMode.FieldOnly
                ? "Disabled: stop after field and neighboring-cell interface diagnostics"
                : "Enabled: derive co-moving clusters from transmitted-motion directions";
        }

        private static string DescribeClusterMetric(SupercontinentBreakupClusterMetric metric) {
            return metric == SupercontinentBreakupClusterMetric.SphericalFlowCoherence
                ? "Spherical Flow Coherence"
                : "Fitted-Pole Direction Residual";
        }

        private static string DescribeClusterDerivationStatus(
            SupercontinentBreakupClusterDerivationStatus status) {
            return status switch {
                SupercontinentBreakupClusterDerivationStatus.NotRequested =>
                    "Skipped because Derive Co-Moving Clusters was disabled",
                SupercontinentBreakupClusterDerivationStatus.NotYetDerived =>
                    "Not yet derived",
                SupercontinentBreakupClusterDerivationStatus.Unavailable =>
                    "Unavailable",
                SupercontinentBreakupClusterDerivationStatus.Derived =>
                    "Derived during analysis run",
                SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField =>
                    "Derived from cached transmitted field",
                _ =>
                    "Unknown"
            };
        }

        private static string FormatDirection(Double3 direction) {
            return direction.sqrMagnitude > Double3.kEpsilon
                ? $"({direction.normalized.x:F3}, {direction.normalized.y:F3}, {direction.normalized.z:F3})"
                : "unavailable";
        }

        private int CountVisibleDeformationCandidateInterfaces() {
            if (CurrentResult?.PerInterfaceReadouts == null) {
                return 0;
            }

            SupercontinentBreakupVisualizationOptions options = BuildVisualizationOptions();
            int count = 0;
            for (int index = 0; index < CurrentResult.PerInterfaceReadouts.Count; index++) {
                if (options.MatchesVisibleDeformationPotential(
                        CurrentResult.PerInterfaceReadouts[index],
                        out _,
                        out _)) {
                    count++;
                }
            }

            return count;
        }

        private bool IsAnySurfaceOverlayEnabled() {
            return State.ShowCompositionDeltaFills ||
                   HasCurrentDeformationCandidateSurfaceResult() ||
                   (HasCurrentClusterSurfaceResult() &&
                    (State.ShowClusterFills || State.ShowInternalClusterBoundaryBorderBands));
        }

        private bool HasCurrentDeformationCandidateSurfaceResult() {
            return BuildVisualizationOptions().HasVisibleDeformationPotential(CurrentResult?.PerInterfaceReadouts);
        }

        private bool HasCurrentClusterSurfaceResult() {
            return CurrentResult?.ClusterResult?.Memberships != null &&
                   CurrentResult.ClusterResult.Memberships.Count > 0 &&
                   (CurrentResult.ClusterResult.Status == SupercontinentBreakupClusterDerivationStatus.Derived ||
                    CurrentResult.ClusterResult.Status ==
                    SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField);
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
