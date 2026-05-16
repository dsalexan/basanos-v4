using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.AppliedMotion;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Planet;
using Basanos.Utilities.Spherical;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    /// <summary>
    /// Whole-planet scaffold for Supercontinent Breakup.
    /// This phase builds one planet-wide transmitted motion field and derives neighboring-cell
    /// interface diagnostics directly from that current field.
    /// </summary>
    public sealed class SupercontinentBreakupAnalysis
        : IPlanetAnalysis<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> {
        public const string Id = "kinematics.supercontinent-breakup";

        public static readonly AnalysisMetadata Descriptor =
            new(Id, "Supercontinent Breakup Analysis", AnalysisSubjectKind.Planet);

        public AnalysisMetadata Metadata => Descriptor;

        public SupercontinentBreakupAnalysisResult Analyze(
            AnalysisContext context,
            SupercontinentBreakupAnalysisSettings settings) {
            settings ??= new SupercontinentBreakupAnalysisSettings();

            if (context.Resolution <= 0) {
                return Failure("Analysis context must provide a valid resolution.");
            }

            FeaturesManager manager = FeaturesManager.Instance;
            if (manager == null) {
                return Failure("FeaturesManager is not available.");
            }

            Dual dual = Builder.GetOrBuild(context.Resolution);
            if (dual?.Cells == null || dual.Cells.Length == 0) {
                return Failure("The active planet grid is unavailable at the requested resolution.");
            }

            int totalCellCount = dual.Cells.Length;
            double averageCellAreaKm2 = totalCellCount > 0
                ? Earth.SurfaceAreaKm2 / totalCellCount
                : 0d;
            List<SupercontinentBreakupSubductionZoneConvergenceEntry> configuredSubductionZones =
                BuildConfiguredSubductionZoneEntries(manager, context.TimelineTimeMa, settings);

            PlanetDataProvider planetDataProvider = PlanetDataProvider.Instance;
            QueryContext planetQuery = null;
            bool hasPlanetMaterialData = planetDataProvider != null &&
                                         planetDataProvider.TryCreateQueryContext(context.Resolution, out planetQuery);

            int planetMaterialCellCount = 0;
            int planetOceanicCellCount = 0;
            if (hasPlanetMaterialData) {
                for (int cellIndex = 0; cellIndex < dual.Cells.Length; cellIndex++) {
                    MaterialData material = planetQuery.GetCellData(cellIndex);
                    planetMaterialCellCount++;
                    if (material.IsOceanic) {
                        planetOceanicCellCount++;
                    }
                }
            }

            TransmittedAppliedMotionResult planetTransmittedField = BuildPlanetTransmittedField(
                context,
                settings,
                manager,
                configuredSubductionZones);
            SupercontinentBreakupBreakupDeriver.DerivedReadoutResult derivedReadouts =
                SupercontinentBreakupBreakupDeriver.Derive(
                    context,
                    settings,
                    manager,
                    planetQuery,
                    hasPlanetMaterialData,
                    planetTransmittedField);
            SupercontinentBreakupCompositionDeltaDiagnostic compositionDeltaDiagnostic =
                settings.RunCompositionDeltaDiagnostic
                    ? BuildCompositionDeltaDiagnostic(
                        context,
                        settings,
                        manager,
                        configuredSubductionZones,
                        dual,
                        planetQuery,
                        hasPlanetMaterialData,
                        planetTransmittedField)
                    : null;
            // Disabled cluster derivation is a real analysis request, not a hidden visualization toggle:
            // it must avoid assembly cost and leave an explicit skipped status so stale cluster surfaces clear.
            SupercontinentBreakupClusterResult clusterResult =
                settings.ClusterRunMode == SupercontinentBreakupClusterRunMode.FieldWithClusters
                    ? SupercontinentBreakupClusterDeriver.Derive(
                        settings,
                        context.Resolution,
                        averageCellAreaKm2,
                        derivedReadouts.PerCellReadouts,
                        derivedReadouts.PerInterfaceReadouts,
                        derivedReadouts.InterfaceAffinities,
                        planetQuery,
                        hasPlanetMaterialData,
                        planetTransmittedField)
                    : BuildSkippedClusterResult(settings, averageCellAreaKm2);
            ApplyClusterMembershipContext(
                derivedReadouts.PerInterfaceReadouts,
                clusterResult);
            SupercontinentBreakupSourceResolvedMotionSet sourceResolvedMotionFields =
                BuildSourceResolvedTransmittedMotionFieldsIfNeeded(
                    context,
                    settings,
                    manager,
                    configuredSubductionZones,
                    dual,
                    planetTransmittedField,
                    clusterResult);
            SupercontinentBreakupDeformationPotentialDeriver.Apply(
                settings,
                context.Resolution,
                derivedReadouts.PerCellReadouts,
                derivedReadouts.PerInterfaceReadouts,
                clusterResult,
                sourceResolvedMotionFields);
            SupercontinentBreakupBreakupDeriver.ApplyAdjacentCellCandidateAggregation(
                derivedReadouts.PerCellReadouts,
                derivedReadouts.PerInterfaceReadouts);

            return new SupercontinentBreakupAnalysisResult {
                Success = true,
                Summary = BuildSummary(
                    settings,
                    derivedReadouts,
                    planetTransmittedField,
                    configuredSubductionZones,
                    averageCellAreaKm2,
                    planetMaterialCellCount,
                    planetOceanicCellCount,
                    hasPlanetMaterialData,
                    compositionDeltaDiagnostic,
                    clusterResult),
                PerCellReadouts = derivedReadouts.PerCellReadouts,
                PerInterfaceReadouts = derivedReadouts.PerInterfaceReadouts,
                ConfiguredSubductionZones = configuredSubductionZones,
                CompositionDeltaDiagnostic = compositionDeltaDiagnostic,
                ClusterResult = clusterResult,
                PlanetTransmittedMotionField = planetTransmittedField,
                SourceResolvedTransmittedMotionFields = sourceResolvedMotionFields
            };
        }

        /// <summary>
        /// Reinterprets the current transmitted field with updated cluster-only metric settings without
        /// sampling transmission again. The cached field remains the scientific source of truth; only
        /// cell/interface readouts and metric-specific cluster diagnostics are rebuilt after a run.
        /// </summary>
        public static SupercontinentBreakupAnalysisResult DeriveClustersFromCachedField(
            AnalysisContext context,
            SupercontinentBreakupAnalysisSettings settings,
            SupercontinentBreakupAnalysisResult cachedResult) {
            settings = CloneSettingsForClusterDerivation(settings);
            if (cachedResult == null || !cachedResult.Success) {
                return Failure("A successful cached transmitted-field run is required before deriving clusters.");
            }

            double averageCellAreaKm2 = cachedResult.Summary?.AverageCellAreaKm2 > 0d
                ? cachedResult.Summary.AverageCellAreaKm2
                : ResolveAverageCellAreaKm2(context.Resolution);
            TransmittedAppliedMotionResult cachedField = cachedResult.PlanetTransmittedMotionField;
            if (cachedField == null ||
                !cachedField.HasPayload(TransmittedAppliedMotionPayload.ReadoutSamples)) {
                SupercontinentBreakupClusterResult unavailableClusterResult =
                    BuildUnavailableClusterResult(
                        settings,
                        averageCellAreaKm2,
                        "Cached-field cluster derivation is unavailable because the current run has no transmitted-motion readout samples.");
                return BuildResultWithCluster(
                    cachedResult,
                    settings,
                    cachedResult.PerCellReadouts,
                    cachedResult.PerInterfaceReadouts,
                    unavailableClusterResult,
                    cachedResult.Summary?.MaterialUnavailableCellCount ?? 0,
                    cachedResult.Summary?.HasPlanetMaterialData == true,
                    cachedResult.Summary?.PlanetMaterialCellCount ?? 0,
                    cachedResult.Summary?.PlanetOceanicCellCount ?? 0);
            }

            PlanetDataProvider planetDataProvider = PlanetDataProvider.Instance;
            QueryContext planetQuery = null;
            bool hasPlanetMaterialData = planetDataProvider != null &&
                                         planetDataProvider.TryCreateQueryContext(context.Resolution, out planetQuery);
            int planetMaterialCellCount = 0;
            int planetOceanicCellCount = 0;
            if (hasPlanetMaterialData && context.Resolution > 0) {
                Dual dual = Builder.GetOrBuild(context.Resolution);
                if (dual?.Cells != null) {
                    for (int cellIndex = 0; cellIndex < dual.Cells.Length; cellIndex++) {
                        MaterialData material = planetQuery.GetCellData(cellIndex);
                        planetMaterialCellCount++;
                        if (material.IsOceanic) {
                            planetOceanicCellCount++;
                        }
                    }
                }
            }

            // Cached derivation reuses the transmitted field. The readout pass below refreshes
            // metric-specific cluster diagnostics for the current cluster settings, but it never
            // samples transmission.
            SupercontinentBreakupBreakupDeriver.DerivedReadoutResult derivedReadouts =
                SupercontinentBreakupBreakupDeriver.Derive(
                    context,
                    settings,
                    FeaturesManager.Instance,
                    planetQuery,
                    hasPlanetMaterialData,
                    cachedField);
            List<SupercontinentBreakupPerCellReadout> cachedCellReadouts =
                cachedResult.PerCellReadouts != null && cachedResult.PerCellReadouts.Count > 0
                    ? cachedResult.PerCellReadouts
                    : derivedReadouts.PerCellReadouts;
            List<SupercontinentBreakupPerInterfaceReadout> cachedInterfaceReadouts =
                ShouldReuseCachedInterfaceReadouts(settings, cachedResult.PerInterfaceReadouts, derivedReadouts.PerInterfaceReadouts)
                    ? cachedResult.PerInterfaceReadouts
                    : derivedReadouts.PerInterfaceReadouts;
            SupercontinentBreakupClusterResult clusterResult =
                SupercontinentBreakupClusterDeriver.Derive(
                    settings,
                    context.Resolution,
                    averageCellAreaKm2,
                    cachedCellReadouts,
                    cachedInterfaceReadouts,
                    derivedReadouts.InterfaceAffinities,
                    planetQuery,
                    hasPlanetMaterialData,
                    cachedField);
            ApplyClusterMembershipContext(
                cachedInterfaceReadouts,
                clusterResult);
            SupercontinentBreakupSourceResolvedMotionSet sourceResolvedMotionFields =
                cachedResult.SourceResolvedTransmittedMotionFields ??
                BuildSourceResolvedTransmittedMotionFieldsIfNeeded(
                    context,
                    settings,
                    FeaturesManager.Instance,
                    cachedResult.ConfiguredSubductionZones,
                    Builder.GetOrBuild(context.Resolution),
                    cachedField,
                    clusterResult);
            SupercontinentBreakupDeformationPotentialDeriver.Apply(
                settings,
                context.Resolution,
                cachedCellReadouts,
                cachedInterfaceReadouts,
                clusterResult,
                sourceResolvedMotionFields);
            SupercontinentBreakupBreakupDeriver.ApplyAdjacentCellCandidateAggregation(
                cachedCellReadouts,
                cachedInterfaceReadouts);
            if (clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.Derived) {
                clusterResult.Status = SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField;
                clusterResult.DiagnosticStatus =
                    "Co-moving clusters were derived from the cached transmitted-motion field without rebuilding transmission.";
            }

            return BuildResultWithCluster(
                cachedResult,
                settings,
                cachedCellReadouts,
                cachedInterfaceReadouts,
                clusterResult,
                derivedReadouts.MaterialUnavailableCellCount,
                hasPlanetMaterialData,
                planetMaterialCellCount,
                planetOceanicCellCount,
                sourceResolvedMotionFields);
        }

        private static SupercontinentBreakupSummary BuildSummary(
            SupercontinentBreakupAnalysisSettings settings,
            SupercontinentBreakupBreakupDeriver.DerivedReadoutResult derivedReadouts,
            TransmittedAppliedMotionResult planetTransmittedField,
            IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> configuredSubductionZones,
            double averageCellAreaKm2,
            int planetMaterialCellCount,
            int planetOceanicCellCount,
            bool hasPlanetMaterialData,
            SupercontinentBreakupCompositionDeltaDiagnostic compositionDeltaDiagnostic,
            SupercontinentBreakupClusterResult clusterResult) {
            return new SupercontinentBreakupSummary {
                    AnalyzedCellCount = derivedReadouts.PerCellReadouts.Count,
                    MaterialUnavailableCellCount = derivedReadouts.MaterialUnavailableCellCount,
                    AverageCellAreaKm2 = averageCellAreaKm2,
                    PlanetMaterialCellCount = planetMaterialCellCount,
                    PlanetOceanicCellCount = planetOceanicCellCount,
                    HasPlanetMaterialData = hasPlanetMaterialData,
                    HasPlanetTransmittedField = planetTransmittedField != null &&
                        planetTransmittedField.HasPayload(TransmittedAppliedMotionPayload.ReadoutSamples),
                    PlanetDirectSourceCount = planetTransmittedField?.DiscoveredSources?.Count ?? 0,
                    PlanetDirectSeedSampleCount = planetTransmittedField?.ReadoutDirectField?.Summary?.SampleCount ?? 0,
                    PlanetTransmittedSampleCount = planetTransmittedField?.ReadoutSummary?.SampleCount ?? 0,
                    PlanetTransmittedContributingSampleCount =
                        planetTransmittedField?.ReadoutSummary?.ContributingSampleCount ?? 0,
                    PlanetTransmittedMeanSpeedCmPerYear =
                        planetTransmittedField?.ReadoutSummary?.MeanAppliedMotionCmPerYear ?? 0d,
                    PlanetTransmittedPeakSpeedCmPerYear =
                        planetTransmittedField?.ReadoutSummary?.PeakAppliedMotionCmPerYear ?? 0d,
                    PlanetTransmittedPropagationCellCount =
                        planetTransmittedField?.ReadoutSummary?.PropagationCellCount ?? 0,
                    PlanetTransmittedMissingMediumCellCount =
                        planetTransmittedField?.ReadoutSummary?.PropagationCellsMissingMediumCount ?? 0,
                    IdentifiedSubductionZoneCount = configuredSubductionZones.Count,
                    ConfiguredSubductionZoneOverrideCount =
                        CountConfiguredSubductionZoneOverrides(configuredSubductionZones),
                    MinimumInterfaceRelativeMotionCmPerYear =
                        ResolveMinimumInterfaceRelativeMotionCmPerYear(settings),
                    InterfaceDeformationDiagnosticRequested =
                        settings.RunInterfaceDeformationDiagnostics,
                    HasInterfaceDeformationDiagnostics =
                        settings.RunInterfaceDeformationDiagnostics &&
                        HasInterfaceDeformationDiagnostics(derivedReadouts.PerInterfaceReadouts),
                    IncludeInterClusterDeformationPotential =
                        settings.IncludeInterClusterDeformationPotential,
                    IncludeIntraClusterDeformationPotential =
                        settings.IncludeIntraClusterDeformationPotential,
                    UseOneRingDeformationPotentialSmoothing =
                        settings.UseOneRingDeformationPotentialSmoothing,
                    MinimumClusterRelativeMotionCmPerYear =
                        settings.MinimumClusterRelativeMotionCmPerYear,
                    MinimumSourceContributionSpeedCmPerYear =
                        settings.MinimumSourceContributionSpeedCmPerYear,
                    MinimumSourceDivergenceAngleDegrees =
                        settings.MinimumSourceDivergenceAngleDegrees,
                    MinimumResidualTensionCmPerYear =
                        settings.MinimumResidualTensionCmPerYear,
                    InterfaceComparableCount = settings.RunInterfaceDeformationDiagnostics
                        ? CountInterfacesByTendency(derivedReadouts.PerInterfaceReadouts, null)
                        : 0,
                    InterfaceWeakCount = settings.RunInterfaceDeformationDiagnostics
                        ? CountInterfacesByTendency(
                            derivedReadouts.PerInterfaceReadouts,
                            SupercontinentBreakupInterfaceDeformationTendency.Weak)
                        : 0,
                    InterfaceOpeningDominantCount = settings.RunInterfaceDeformationDiagnostics
                        ? CountInterfacesByTendency(
                            derivedReadouts.PerInterfaceReadouts,
                            SupercontinentBreakupInterfaceDeformationTendency.Opening)
                        : 0,
                    InterfaceClosingDominantCount = settings.RunInterfaceDeformationDiagnostics
                        ? CountInterfacesByTendency(
                            derivedReadouts.PerInterfaceReadouts,
                            SupercontinentBreakupInterfaceDeformationTendency.Closing)
                        : 0,
                    InterfaceShearDominantCount = settings.RunInterfaceDeformationDiagnostics
                        ? CountInterfacesByTendency(
                            derivedReadouts.PerInterfaceReadouts,
                            SupercontinentBreakupInterfaceDeformationTendency.Shearing)
                        : 0,
                    InterfaceMixedCount = settings.RunInterfaceDeformationDiagnostics
                        ? CountInterfacesByTendency(
                            derivedReadouts.PerInterfaceReadouts,
                            SupercontinentBreakupInterfaceDeformationTendency.Mixed)
                        : 0,
                    InternalClusterBoundaryComparableInterfaceCount =
                        settings.RunInterfaceDeformationDiagnostics
                            ? CountInternalClusterBoundaryComparableInterfaces(derivedReadouts.PerInterfaceReadouts)
                            : 0,
                    UseGeologicalSusceptibilityWeighting =
                        settings.UseGeologicalSusceptibilityWeighting,
                    RheologySusceptibilityInfluence =
                        settings.RheologySusceptibilityInfluence,
                    MaterialContrastSusceptibilityInfluence =
                        settings.MaterialContrastSusceptibilityInfluence,
                    WeakZoneSusceptibilityInfluence =
                        settings.WeakZoneSusceptibilityInfluence,
                    ClusterSeparationSusceptibilityInfluence =
                        settings.ClusterSeparationSusceptibilityInfluence,
                    DeformationPotentialInterfaceCount =
                        settings.RunInterfaceDeformationDiagnostics
                            ? CountWeightedCandidateInterfaces(derivedReadouts.PerInterfaceReadouts, null)
                            : 0,
                    OpeningPotentialInterfaceCount =
                        settings.RunInterfaceDeformationDiagnostics
                            ? CountWeightedCandidateInterfaces(
                                derivedReadouts.PerInterfaceReadouts,
                                SupercontinentBreakupInterfaceDeformationTendency.Opening)
                            : 0,
                    ClosingPotentialInterfaceCount =
                        settings.RunInterfaceDeformationDiagnostics
                            ? CountWeightedCandidateInterfaces(
                                derivedReadouts.PerInterfaceReadouts,
                                SupercontinentBreakupInterfaceDeformationTendency.Closing)
                            : 0,
                    ShearingPotentialInterfaceCount =
                        settings.RunInterfaceDeformationDiagnostics
                            ? CountWeightedCandidateInterfaces(
                                derivedReadouts.PerInterfaceReadouts,
                                SupercontinentBreakupInterfaceDeformationTendency.Shearing)
                            : 0,
                    MixedPotentialInterfaceCount =
                        settings.RunInterfaceDeformationDiagnostics
                            ? CountWeightedCandidateInterfaces(
                                derivedReadouts.PerInterfaceReadouts,
                                SupercontinentBreakupInterfaceDeformationTendency.Mixed)
                            : 0,
                    PeakDeformationPotentialScore =
                        settings.RunInterfaceDeformationDiagnostics
                            ? ResolvePeakWeightedCandidateScore(derivedReadouts.PerInterfaceReadouts)
                            : 0d,
                    MeanDeformationPotentialScore =
                        settings.RunInterfaceDeformationDiagnostics
                            ? ResolveMeanWeightedCandidateScore(derivedReadouts.PerInterfaceReadouts)
                            : 0d,
                    PlanetTransmittedConsideredComposition =
                        planetTransmittedField?.ExecutionProfile?.ConsiderMaterialComposition ?? true,
                    PlanetTransmittedAnalysisLevel =
                        planetTransmittedField?.ExecutionProfile != null
                            ? TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(
                                planetTransmittedField.ExecutionProfile.AnalysisLevel)
                            : TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel,
                    PlanetTransmittedCompositionInfluence =
                        planetTransmittedField?.ExecutionProfile != null
                            ? TransmittedAppliedMotionExecutionProfile.ResolveMaterialCompositionInfluence(
                                planetTransmittedField.ExecutionProfile.MaterialCompositionInfluence)
                            : SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence,
                    PlanetTransmittedRheologyRetentionMinimum =
                        planetTransmittedField?.ExecutionProfile?.RheologyRetentionMinimum ??
                        TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum,
                    PlanetTransmittedRheologyRetentionMaximum =
                        planetTransmittedField?.ExecutionProfile?.RheologyRetentionMaximum ??
                        TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum,
                    ClusterRunMode = settings.ClusterRunMode,
                    ClusterMetric = settings.ClusterMetric,
                    ApplyRigidDomainPreclustering = settings.ApplyRigidDomainPreclustering,
                    UseRheologyAwareInterfaceCost = settings.UseRheologyAwareInterfaceCost,
                    ClusterCoMotionToleranceCmPerYear = settings.ClusterCoMotionToleranceCmPerYear,
                    MaximumClusterDirectionResidualDegrees = settings.MaximumClusterDirectionResidualDegrees,
                    SphericalFlowCoherenceToleranceDegrees =
                        settings.SphericalFlowCoherenceToleranceDegrees,
                    ClusterSpeedToleranceCmPerYear = settings.ClusterSpeedToleranceCmPerYear,
                    ClusterConsiderSpeedMagnitude = settings.ConsiderClusterSpeedMagnitude,
                    MinimumClusterTransmittedSpeedCmPerYear =
                        settings.MinimumClusterTransmittedSpeedCmPerYear,
                    ClusterCohesionInfluence = settings.ClusterCohesionInfluence,
                    ClusterCohesionToleranceMinimumMultiplier =
                        SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMinimumMultiplier,
                    ClusterCohesionToleranceMaximumMultiplier =
                        SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMaximumMultiplier,
                    MinimumClusterAreaKm2 = settings.MinimumClusterAreaKm2,
                    ClusterDerivationStatus = clusterResult.Status,
                    ClusterCandidateCellCount = clusterResult.DirectionClusterCandidateCellCount,
                    ClusterMissingTransmittedSampleCellCount = clusterResult.MissingTransmittedSampleCellCount,
                    ClusterDirectionlessTransmittedSampleCellCount =
                        clusterResult.DirectionlessTransmittedSampleCellCount,
                    ClusterDirectionComparableInterfaceCount = clusterResult.DirectionComparableInterfaceCount,
                    ClusterAcceptedDirectionInterfaceCount = clusterResult.AcceptedDirectionInterfaceCount,
                    ClusterRejectedHighResidualInterfaceCount =
                        clusterResult.RejectedHighResidualInterfaceCount,
                    ClusterRmsSphericalFlowCoherenceErrorDegrees =
                        clusterResult.RmsSphericalFlowCoherenceErrorDegrees,
                    ClusterMaxSphericalFlowCoherenceErrorDegrees =
                        clusterResult.MaxSphericalFlowCoherenceErrorDegrees,
                    ClusterSphericalFlowComparableInterfaceCount =
                        clusterResult.SphericalFlowComparableInterfaceCount,
                    ClusterSphericalFlowAcceptedInterfaceCount =
                        clusterResult.SphericalFlowAcceptedInterfaceCount,
                    ClusterRigidDomainSeedCount = clusterResult.RigidDomainSeedCount,
                    ClusterRigidDomainCandidateCellCount = clusterResult.RigidDomainCandidateCellCount,
                    ClusterRigidDomainMissingTransmittedSampleCellCount =
                        clusterResult.RigidDomainMissingTransmittedSampleCellCount,
                    ClusterRigidDomainDirectionlessTransmittedSampleCellCount =
                        clusterResult.RigidDomainDirectionlessTransmittedSampleCellCount,
                    ClusterRheologyCostComparableInterfaceCount =
                        clusterResult.RheologyCostComparableInterfaceCount,
                    ClusterRheologyCostAcceptedJoinCount =
                        clusterResult.RheologyCostAcceptedJoinCount,
                    ClusterRheologyCostRejectedJoinCount =
                        clusterResult.RheologyCostRejectedJoinCount,
                    ClusterAcceptedRheologyInterfaceCostMean =
                        clusterResult.AcceptedRheologyInterfaceCostMean,
                    ClusterAcceptedRheologyInterfaceCostMax =
                        clusterResult.AcceptedRheologyInterfaceCostMax,
                    ClusterRejectedRheologyInterfaceCostMean =
                        clusterResult.RejectedRheologyInterfaceCostMean,
                    ClusterRejectedRheologyInterfaceCostMax =
                        clusterResult.RejectedRheologyInterfaceCostMax,
                    CompositionDeltaDiagnosticRequested = settings.RunCompositionDeltaDiagnostic,
                    HasCompositionDeltaDiagnostic = compositionDeltaDiagnostic?.Available == true,
                    PlanetTransmittedFieldDiagnostic = planetTransmittedField?.PropagationDomain?.DiagnosticMessage
            };
        }

        private static SupercontinentBreakupAnalysisResult BuildResultWithCluster(
            SupercontinentBreakupAnalysisResult cachedResult,
            SupercontinentBreakupAnalysisSettings settings,
            List<SupercontinentBreakupPerCellReadout> perCellReadouts,
            List<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts,
            SupercontinentBreakupClusterResult clusterResult,
            int materialUnavailableCellCount,
            bool hasPlanetMaterialData,
            int planetMaterialCellCount,
            int planetOceanicCellCount,
            SupercontinentBreakupSourceResolvedMotionSet sourceResolvedMotionFields = null) {
            SupercontinentBreakupSummary summary = CloneSummary(cachedResult.Summary);
            ApplyClusterMembershipContext(
                perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                clusterResult);
            sourceResolvedMotionFields ??= cachedResult.SourceResolvedTransmittedMotionFields;
            SupercontinentBreakupDeformationPotentialDeriver.Apply(
                settings,
                cachedResult.PlanetTransmittedMotionField?.SamplingContext?.Resolution ?? 0,
                perCellReadouts ?? cachedResult.PerCellReadouts,
                perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                clusterResult,
                sourceResolvedMotionFields);
            SupercontinentBreakupBreakupDeriver.ApplyAdjacentCellCandidateAggregation(
                perCellReadouts ?? cachedResult.PerCellReadouts,
                perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts);
            summary.AnalyzedCellCount = perCellReadouts?.Count ?? cachedResult.PerCellReadouts?.Count ?? 0;
            summary.MaterialUnavailableCellCount = materialUnavailableCellCount;
            summary.HasPlanetMaterialData = hasPlanetMaterialData;
            summary.PlanetMaterialCellCount = planetMaterialCellCount;
            summary.PlanetOceanicCellCount = planetOceanicCellCount;
            summary.ClusterRunMode = settings.ClusterRunMode;
            summary.ClusterMetric = settings.ClusterMetric;
            summary.ApplyRigidDomainPreclustering = settings.ApplyRigidDomainPreclustering;
            summary.UseRheologyAwareInterfaceCost = settings.UseRheologyAwareInterfaceCost;
            summary.ClusterCoMotionToleranceCmPerYear = settings.ClusterCoMotionToleranceCmPerYear;
            summary.MaximumClusterDirectionResidualDegrees = settings.MaximumClusterDirectionResidualDegrees;
            summary.SphericalFlowCoherenceToleranceDegrees =
                settings.SphericalFlowCoherenceToleranceDegrees;
            summary.ClusterSpeedToleranceCmPerYear = settings.ClusterSpeedToleranceCmPerYear;
            summary.ClusterConsiderSpeedMagnitude = settings.ConsiderClusterSpeedMagnitude;
            summary.MinimumClusterTransmittedSpeedCmPerYear =
                settings.MinimumClusterTransmittedSpeedCmPerYear;
            summary.ClusterCohesionInfluence = settings.ClusterCohesionInfluence;
            summary.ClusterCohesionToleranceMinimumMultiplier =
                SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMinimumMultiplier;
            summary.ClusterCohesionToleranceMaximumMultiplier =
                SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMaximumMultiplier;
            summary.MinimumClusterAreaKm2 = settings.MinimumClusterAreaKm2;
            summary.InterfaceDeformationDiagnosticRequested =
                settings.RunInterfaceDeformationDiagnostics;
            summary.HasInterfaceDeformationDiagnostics =
                settings.RunInterfaceDeformationDiagnostics &&
                HasInterfaceDeformationDiagnostics(perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts);
            summary.IncludeInterClusterDeformationPotential =
                settings.IncludeInterClusterDeformationPotential;
            summary.IncludeIntraClusterDeformationPotential =
                settings.IncludeIntraClusterDeformationPotential;
            summary.UseOneRingDeformationPotentialSmoothing =
                settings.UseOneRingDeformationPotentialSmoothing;
            summary.MinimumClusterRelativeMotionCmPerYear =
                settings.MinimumClusterRelativeMotionCmPerYear;
            summary.MinimumSourceContributionSpeedCmPerYear =
                settings.MinimumSourceContributionSpeedCmPerYear;
            summary.MinimumSourceDivergenceAngleDegrees =
                settings.MinimumSourceDivergenceAngleDegrees;
            summary.MinimumResidualTensionCmPerYear =
                settings.MinimumResidualTensionCmPerYear;
            summary.InterfaceComparableCount = settings.RunInterfaceDeformationDiagnostics
                ? CountInterfacesByTendency(perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts, null)
                : 0;
            summary.InterfaceWeakCount = settings.RunInterfaceDeformationDiagnostics
                ? CountInterfacesByTendency(
                    perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                    SupercontinentBreakupInterfaceDeformationTendency.Weak)
                : 0;
            summary.InterfaceOpeningDominantCount = settings.RunInterfaceDeformationDiagnostics
                ? CountInterfacesByTendency(
                    perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                    SupercontinentBreakupInterfaceDeformationTendency.Opening)
                : 0;
            summary.InterfaceClosingDominantCount = settings.RunInterfaceDeformationDiagnostics
                ? CountInterfacesByTendency(
                    perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                    SupercontinentBreakupInterfaceDeformationTendency.Closing)
                : 0;
            summary.InterfaceShearDominantCount = settings.RunInterfaceDeformationDiagnostics
                ? CountInterfacesByTendency(
                    perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                    SupercontinentBreakupInterfaceDeformationTendency.Shearing)
                : 0;
            summary.InterfaceMixedCount = settings.RunInterfaceDeformationDiagnostics
                ? CountInterfacesByTendency(
                    perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                    SupercontinentBreakupInterfaceDeformationTendency.Mixed)
                : 0;
            summary.InternalClusterBoundaryComparableInterfaceCount =
                settings.RunInterfaceDeformationDiagnostics
                    ? CountInternalClusterBoundaryComparableInterfaces(
                        perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts)
                    : 0;
            summary.UseGeologicalSusceptibilityWeighting =
                settings.UseGeologicalSusceptibilityWeighting;
            summary.RheologySusceptibilityInfluence =
                settings.RheologySusceptibilityInfluence;
            summary.MaterialContrastSusceptibilityInfluence =
                settings.MaterialContrastSusceptibilityInfluence;
            summary.WeakZoneSusceptibilityInfluence =
                settings.WeakZoneSusceptibilityInfluence;
            summary.ClusterSeparationSusceptibilityInfluence =
                settings.ClusterSeparationSusceptibilityInfluence;
            summary.DeformationPotentialInterfaceCount =
                settings.RunInterfaceDeformationDiagnostics
                    ? CountWeightedCandidateInterfaces(perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts, null)
                    : 0;
            summary.OpeningPotentialInterfaceCount =
                settings.RunInterfaceDeformationDiagnostics
                    ? CountWeightedCandidateInterfaces(
                        perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                        SupercontinentBreakupInterfaceDeformationTendency.Opening)
                    : 0;
            summary.ClosingPotentialInterfaceCount =
                settings.RunInterfaceDeformationDiagnostics
                    ? CountWeightedCandidateInterfaces(
                        perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                        SupercontinentBreakupInterfaceDeformationTendency.Closing)
                    : 0;
            summary.ShearingPotentialInterfaceCount =
                settings.RunInterfaceDeformationDiagnostics
                    ? CountWeightedCandidateInterfaces(
                        perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                        SupercontinentBreakupInterfaceDeformationTendency.Shearing)
                    : 0;
            summary.MixedPotentialInterfaceCount =
                settings.RunInterfaceDeformationDiagnostics
                    ? CountWeightedCandidateInterfaces(
                        perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                        SupercontinentBreakupInterfaceDeformationTendency.Mixed)
                    : 0;
            summary.PeakDeformationPotentialScore =
                settings.RunInterfaceDeformationDiagnostics
                    ? ResolvePeakWeightedCandidateScore(perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts)
                    : 0d;
            summary.MeanDeformationPotentialScore =
                settings.RunInterfaceDeformationDiagnostics
                    ? ResolveMeanWeightedCandidateScore(perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts)
                    : 0d;
            summary.ClusterDerivationStatus = clusterResult.Status;
            summary.ClusterCandidateCellCount = clusterResult.DirectionClusterCandidateCellCount;
            summary.ClusterMissingTransmittedSampleCellCount = clusterResult.MissingTransmittedSampleCellCount;
            summary.ClusterDirectionlessTransmittedSampleCellCount =
                clusterResult.DirectionlessTransmittedSampleCellCount;
            summary.ClusterDirectionComparableInterfaceCount = clusterResult.DirectionComparableInterfaceCount;
            summary.ClusterAcceptedDirectionInterfaceCount = clusterResult.AcceptedDirectionInterfaceCount;
            summary.ClusterRejectedHighResidualInterfaceCount =
                clusterResult.RejectedHighResidualInterfaceCount;
            summary.ClusterRmsSphericalFlowCoherenceErrorDegrees =
                clusterResult.RmsSphericalFlowCoherenceErrorDegrees;
            summary.ClusterMaxSphericalFlowCoherenceErrorDegrees =
                clusterResult.MaxSphericalFlowCoherenceErrorDegrees;
            summary.ClusterSphericalFlowComparableInterfaceCount =
                clusterResult.SphericalFlowComparableInterfaceCount;
            summary.ClusterSphericalFlowAcceptedInterfaceCount =
                clusterResult.SphericalFlowAcceptedInterfaceCount;
            summary.ClusterRigidDomainSeedCount = clusterResult.RigidDomainSeedCount;
            summary.ClusterRigidDomainCandidateCellCount = clusterResult.RigidDomainCandidateCellCount;
            summary.ClusterRigidDomainMissingTransmittedSampleCellCount =
                clusterResult.RigidDomainMissingTransmittedSampleCellCount;
            summary.ClusterRigidDomainDirectionlessTransmittedSampleCellCount =
                clusterResult.RigidDomainDirectionlessTransmittedSampleCellCount;
            summary.ClusterRheologyCostComparableInterfaceCount =
                clusterResult.RheologyCostComparableInterfaceCount;
            summary.ClusterRheologyCostAcceptedJoinCount =
                clusterResult.RheologyCostAcceptedJoinCount;
            summary.ClusterRheologyCostRejectedJoinCount =
                clusterResult.RheologyCostRejectedJoinCount;
            summary.ClusterAcceptedRheologyInterfaceCostMean =
                clusterResult.AcceptedRheologyInterfaceCostMean;
            summary.ClusterAcceptedRheologyInterfaceCostMax =
                clusterResult.AcceptedRheologyInterfaceCostMax;
            summary.ClusterRejectedRheologyInterfaceCostMean =
                clusterResult.RejectedRheologyInterfaceCostMean;
            summary.ClusterRejectedRheologyInterfaceCostMax =
                clusterResult.RejectedRheologyInterfaceCostMax;

            return new SupercontinentBreakupAnalysisResult {
                Success = true,
                Summary = summary,
                PerCellReadouts = perCellReadouts ?? cachedResult.PerCellReadouts,
                PerInterfaceReadouts = perInterfaceReadouts ?? cachedResult.PerInterfaceReadouts,
                ConfiguredSubductionZones = cachedResult.ConfiguredSubductionZones,
                CompositionDeltaDiagnostic = cachedResult.CompositionDeltaDiagnostic,
                ClusterResult = clusterResult,
                PlanetTransmittedMotionField = cachedResult.PlanetTransmittedMotionField,
                SourceResolvedTransmittedMotionFields = sourceResolvedMotionFields
            };
        }

        private static bool ShouldReuseCachedInterfaceReadouts(
            SupercontinentBreakupAnalysisSettings settings,
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> cachedReadouts,
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> derivedReadouts) {
            if (cachedReadouts == null || cachedReadouts.Count == 0) {
                return false;
            }

            if (settings?.RunInterfaceDeformationDiagnostics != true) {
                return true;
            }

            // Cached cluster derivation may need to refresh interface readouts when the previous run
            // intentionally skipped deformation diagnostics. Reusing topology-only interface support in
            // that case would make the summary claim a requested diagnostic without opening/closing/shear
            // values owned by the interface tangent frame.
            return HasInterfaceDeformationDiagnostics(cachedReadouts) ||
                   !HasInterfaceDeformationDiagnostics(derivedReadouts);
        }

        /// <summary>
        /// Adds optional final-cluster ids to comparable interface diagnostics after cluster membership
        /// exists. The ids are interpretation context only: interface relative motion is already owned by
        /// the midpoint tangent plane and is not recalculated from, filtered by, or weighted by clusters.
        /// </summary>
        private static void ApplyClusterMembershipContext(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts,
            SupercontinentBreakupClusterResult clusterResult) {
            if (perInterfaceReadouts == null) {
                return;
            }

            Dictionary<int, int> clusterIdByCell = BuildClusterIdByCell(clusterResult);
            for (int index = 0; index < perInterfaceReadouts.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = perInterfaceReadouts[index];
                if (readout == null ||
                    clusterIdByCell.Count == 0 ||
                    !clusterIdByCell.TryGetValue(readout.FirstCellIndex, out int firstClusterId) ||
                    !clusterIdByCell.TryGetValue(readout.SecondCellIndex, out int secondClusterId)) {
                    if (readout != null) {
                        readout.HasClusterMembershipContext = false;
                        readout.FirstClusterId = -1;
                        readout.SecondClusterId = -1;
                    }

                    continue;
                }

                readout.HasClusterMembershipContext = true;
                readout.FirstClusterId = firstClusterId;
                readout.SecondClusterId = secondClusterId;
            }
        }

        private static Dictionary<int, int> BuildClusterIdByCell(
            SupercontinentBreakupClusterResult clusterResult) {
            Dictionary<int, int> lookup = new();
            IReadOnlyList<SupercontinentBreakupClusterMembership> memberships = clusterResult?.Memberships;
            if (memberships == null) {
                return lookup;
            }

            for (int membershipIndex = 0; membershipIndex < memberships.Count; membershipIndex++) {
                SupercontinentBreakupClusterMembership membership = memberships[membershipIndex];
                if (membership?.CellIndices == null || membership.ClusterId < 0) {
                    continue;
                }

                for (int cellIndex = 0; cellIndex < membership.CellIndices.Count; cellIndex++) {
                    lookup[membership.CellIndices[cellIndex]] = membership.ClusterId;
                }
            }

            return lookup;
        }

        private static int CountInterfacesByTendency(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts,
            SupercontinentBreakupInterfaceDeformationTendency? tendency) {
            if (perInterfaceReadouts == null) {
                return 0;
            }

            int count = 0;
            for (int index = 0; index < perInterfaceReadouts.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = perInterfaceReadouts[index];
                if (readout == null) {
                    continue;
                }

                if (readout.HasDeformationDiagnostic &&
                    (tendency == null || readout.DominantWeightedCandidateTendency == tendency.Value)) {
                    count++;
                }
            }

            return count;
        }

        private static int CountWeightedCandidateInterfaces(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts,
            SupercontinentBreakupInterfaceDeformationTendency? tendency) {
            if (perInterfaceReadouts == null) {
                return 0;
            }

            int count = 0;
            double floor = SupercontinentBreakupAnalysisDefaults.MinimumVisibleDeformationCandidateScore;
            for (int index = 0; index < perInterfaceReadouts.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = perInterfaceReadouts[index];
                if (readout?.HasDeformationDiagnostic == true &&
                    readout.DominantWeightedCandidateScore >= floor &&
                    readout.DominantWeightedCandidateTendency !=
                    SupercontinentBreakupInterfaceDeformationTendency.Weak &&
                    (tendency == null || readout.DominantWeightedCandidateTendency == tendency.Value)) {
                    count++;
                }
            }

            return count;
        }

        private static double ResolvePeakWeightedCandidateScore(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts) {
            if (perInterfaceReadouts == null) {
                return 0d;
            }

            double peak = 0d;
            for (int index = 0; index < perInterfaceReadouts.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = perInterfaceReadouts[index];
                if (readout?.HasDeformationDiagnostic == true) {
                    peak = Math.Max(peak, readout.DominantWeightedCandidateScore);
                }
            }

            return peak;
        }

        private static double ResolveMeanWeightedCandidateScore(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts) {
            if (perInterfaceReadouts == null) {
                return 0d;
            }

            double sum = 0d;
            int count = 0;
            double floor = SupercontinentBreakupAnalysisDefaults.MinimumVisibleDeformationCandidateScore;
            for (int index = 0; index < perInterfaceReadouts.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = perInterfaceReadouts[index];
                if (readout?.HasDeformationDiagnostic == true &&
                    readout.DominantWeightedCandidateScore >= floor) {
                    sum += readout.DominantWeightedCandidateScore;
                    count++;
                }
            }

            return count > 0 ? sum / count : 0d;
        }

        private static bool HasInterfaceDeformationDiagnostics(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts) {
            if (perInterfaceReadouts == null) {
                return false;
            }

            for (int index = 0; index < perInterfaceReadouts.Count; index++) {
                if (perInterfaceReadouts[index]?.HasDeformationDiagnostic == true) {
                    return true;
                }
            }

            return false;
        }

        private static int CountInternalClusterBoundaryComparableInterfaces(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts) {
            if (perInterfaceReadouts == null) {
                return 0;
            }

            int count = 0;
            for (int index = 0; index < perInterfaceReadouts.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = perInterfaceReadouts[index];
                if (readout?.HasDeformationDiagnostic == true &&
                    readout.HasClusterMembershipContext &&
                    readout.FirstClusterId >= 0 &&
                    readout.SecondClusterId >= 0 &&
                    readout.FirstClusterId != readout.SecondClusterId) {
                    count++;
                }
            }

            return count;
        }

        private static SupercontinentBreakupAnalysisResult Failure(string error) {
            return new SupercontinentBreakupAnalysisResult {
                Success = false,
                ErrorMessage = error ?? "The analysis failed without an error message."
            };
        }

        private static SupercontinentBreakupClusterResult BuildSkippedClusterResult(
            SupercontinentBreakupAnalysisSettings settings,
            double averageCellAreaKm2) {
            return new SupercontinentBreakupClusterResult {
                Status = SupercontinentBreakupClusterDerivationStatus.NotRequested,
                RunMode = SupercontinentBreakupClusterRunMode.FieldOnly,
                Metric = settings.ClusterMetric,
                RigidDomainPreclusteringEnabled = settings.ApplyRigidDomainPreclustering,
                RheologyAwareInterfaceCostEnabled = settings.UseRheologyAwareInterfaceCost,
                DiagnosticStatus = "Cluster derivation was skipped because Derive Co-Moving Clusters was disabled.",
                CoMotionToleranceCmPerYear = settings.ClusterCoMotionToleranceCmPerYear,
                MaximumClusterDirectionResidualDegrees = settings.MaximumClusterDirectionResidualDegrees,
                SphericalFlowCoherenceToleranceDegrees =
                    settings.SphericalFlowCoherenceToleranceDegrees,
                SpeedToleranceCmPerYear = settings.ClusterSpeedToleranceCmPerYear,
                ConsiderSpeedMagnitude = settings.ConsiderClusterSpeedMagnitude,
                MinimumTransmittedSpeedCmPerYear = settings.MinimumClusterTransmittedSpeedCmPerYear,
                CohesionInfluence = settings.ClusterCohesionInfluence,
                CohesionToleranceMinimumMultiplier =
                    SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMinimumMultiplier,
                CohesionToleranceMaximumMultiplier =
                    SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMaximumMultiplier,
                MinimumClusterAreaKm2 = settings.MinimumClusterAreaKm2,
                AverageCellAreaKm2 = Math.Max(0d, averageCellAreaKm2)
            };
        }

        private static SupercontinentBreakupClusterResult BuildUnavailableClusterResult(
            SupercontinentBreakupAnalysisSettings settings,
            double averageCellAreaKm2,
            string diagnosticStatus) {
            return new SupercontinentBreakupClusterResult {
                Status = SupercontinentBreakupClusterDerivationStatus.Unavailable,
                RunMode = settings.ClusterRunMode,
                Metric = settings.ClusterMetric,
                RigidDomainPreclusteringEnabled = settings.ApplyRigidDomainPreclustering,
                RheologyAwareInterfaceCostEnabled = settings.UseRheologyAwareInterfaceCost,
                DiagnosticStatus = diagnosticStatus,
                CoMotionToleranceCmPerYear = settings.ClusterCoMotionToleranceCmPerYear,
                MaximumClusterDirectionResidualDegrees = settings.MaximumClusterDirectionResidualDegrees,
                SphericalFlowCoherenceToleranceDegrees =
                    settings.SphericalFlowCoherenceToleranceDegrees,
                SpeedToleranceCmPerYear = settings.ClusterSpeedToleranceCmPerYear,
                ConsiderSpeedMagnitude = settings.ConsiderClusterSpeedMagnitude,
                MinimumTransmittedSpeedCmPerYear = settings.MinimumClusterTransmittedSpeedCmPerYear,
                CohesionInfluence = settings.ClusterCohesionInfluence,
                CohesionToleranceMinimumMultiplier =
                    SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMinimumMultiplier,
                CohesionToleranceMaximumMultiplier =
                    SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMaximumMultiplier,
                MinimumClusterAreaKm2 = settings.MinimumClusterAreaKm2,
                AverageCellAreaKm2 = Math.Max(0d, averageCellAreaKm2)
            };
        }

        private static SupercontinentBreakupAnalysisSettings CloneSettingsForClusterDerivation(
            SupercontinentBreakupAnalysisSettings source) {
            source ??= new SupercontinentBreakupAnalysisSettings();
            return new SupercontinentBreakupAnalysisSettings {
                IncludeSourceSummaries = source.IncludeSourceSummaries,
                TransmissionAnalysisLevel = source.TransmissionAnalysisLevel,
                TransmissionCompositionInfluence = source.TransmissionCompositionInfluence,
                TransmissionRheologyRetentionMinimum = source.TransmissionRheologyRetentionMinimum,
                TransmissionRheologyRetentionMaximum = source.TransmissionRheologyRetentionMaximum,
                MinimumInterfaceRelativeMotionCmPerYear = source.MinimumInterfaceRelativeMotionCmPerYear,
                RunInterfaceDeformationDiagnostics = source.RunInterfaceDeformationDiagnostics,
                IncludeInterClusterDeformationPotential =
                    source.IncludeInterClusterDeformationPotential,
                IncludeIntraClusterDeformationPotential =
                    source.IncludeIntraClusterDeformationPotential,
                UseOneRingDeformationPotentialSmoothing =
                    source.UseOneRingDeformationPotentialSmoothing,
                MinimumClusterRelativeMotionCmPerYear =
                    source.MinimumClusterRelativeMotionCmPerYear,
                MinimumSourceContributionSpeedCmPerYear =
                    source.MinimumSourceContributionSpeedCmPerYear,
                MinimumSourceDivergenceAngleDegrees =
                    source.MinimumSourceDivergenceAngleDegrees,
                MinimumResidualTensionCmPerYear =
                    source.MinimumResidualTensionCmPerYear,
                MinimumVisibleDeformationPotentialScore =
                    source.MinimumVisibleDeformationPotentialScore,
                UseGeologicalSusceptibilityWeighting = source.UseGeologicalSusceptibilityWeighting,
                RheologySusceptibilityInfluence = source.RheologySusceptibilityInfluence,
                MaterialContrastSusceptibilityInfluence = source.MaterialContrastSusceptibilityInfluence,
                WeakZoneSusceptibilityInfluence = source.WeakZoneSusceptibilityInfluence,
                ClusterSeparationSusceptibilityInfluence = source.ClusterSeparationSusceptibilityInfluence,
                RunCompositionDeltaDiagnostic = source.RunCompositionDeltaDiagnostic,
                CompositionDeltaDirectionThresholdDegrees = source.CompositionDeltaDirectionThresholdDegrees,
                CompositionDeltaFillMinimumVectorDeltaCmPerYear =
                    source.CompositionDeltaFillMinimumVectorDeltaCmPerYear,
                ClusterRunMode = SupercontinentBreakupClusterRunMode.FieldWithClusters,
                ClusterMetric = source.ClusterMetric,
                ApplyRigidDomainPreclustering = source.ApplyRigidDomainPreclustering,
                UseRheologyAwareInterfaceCost = source.UseRheologyAwareInterfaceCost,
                ClusterCoMotionToleranceCmPerYear = source.ClusterCoMotionToleranceCmPerYear,
                MaximumClusterDirectionResidualDegrees = source.MaximumClusterDirectionResidualDegrees,
                SphericalFlowCoherenceToleranceDegrees =
                    source.SphericalFlowCoherenceToleranceDegrees,
                ClusterSpeedToleranceCmPerYear = source.ClusterSpeedToleranceCmPerYear,
                ConsiderClusterSpeedMagnitude = source.ConsiderClusterSpeedMagnitude,
                MinimumClusterTransmittedSpeedCmPerYear =
                    source.MinimumClusterTransmittedSpeedCmPerYear,
                ClusterCohesionInfluence = source.ClusterCohesionInfluence,
                MinimumClusterAreaKm2 = source.MinimumClusterAreaKm2,
                SubductionZoneConvergenceEntries =
                    source.SubductionZoneConvergenceEntries != null
                        ? new List<SupercontinentBreakupSubductionZoneConvergenceEntry>(
                            source.SubductionZoneConvergenceEntries)
                        : new List<SupercontinentBreakupSubductionZoneConvergenceEntry>()
            };
        }

        private static SupercontinentBreakupSummary CloneSummary(SupercontinentBreakupSummary source) {
            source ??= new SupercontinentBreakupSummary();
            return new SupercontinentBreakupSummary {
                AnalyzedCellCount = source.AnalyzedCellCount,
                MaterialUnavailableCellCount = source.MaterialUnavailableCellCount,
                AverageCellAreaKm2 = source.AverageCellAreaKm2,
                PlanetMaterialCellCount = source.PlanetMaterialCellCount,
                PlanetOceanicCellCount = source.PlanetOceanicCellCount,
                HasPlanetMaterialData = source.HasPlanetMaterialData,
                HasPlanetTransmittedField = source.HasPlanetTransmittedField,
                PlanetDirectSourceCount = source.PlanetDirectSourceCount,
                PlanetDirectSeedSampleCount = source.PlanetDirectSeedSampleCount,
                PlanetTransmittedSampleCount = source.PlanetTransmittedSampleCount,
                PlanetTransmittedContributingSampleCount = source.PlanetTransmittedContributingSampleCount,
                PlanetTransmittedMeanSpeedCmPerYear = source.PlanetTransmittedMeanSpeedCmPerYear,
                PlanetTransmittedPeakSpeedCmPerYear = source.PlanetTransmittedPeakSpeedCmPerYear,
                PlanetTransmittedPropagationCellCount = source.PlanetTransmittedPropagationCellCount,
                PlanetTransmittedMissingMediumCellCount = source.PlanetTransmittedMissingMediumCellCount,
                IdentifiedSubductionZoneCount = source.IdentifiedSubductionZoneCount,
                ConfiguredSubductionZoneOverrideCount = source.ConfiguredSubductionZoneOverrideCount,
                MinimumInterfaceRelativeMotionCmPerYear = source.MinimumInterfaceRelativeMotionCmPerYear,
                InterfaceDeformationDiagnosticRequested =
                    source.InterfaceDeformationDiagnosticRequested,
                HasInterfaceDeformationDiagnostics = source.HasInterfaceDeformationDiagnostics,
                IncludeInterClusterDeformationPotential =
                    source.IncludeInterClusterDeformationPotential,
                IncludeIntraClusterDeformationPotential =
                    source.IncludeIntraClusterDeformationPotential,
                UseOneRingDeformationPotentialSmoothing =
                    source.UseOneRingDeformationPotentialSmoothing,
                MinimumClusterRelativeMotionCmPerYear =
                    source.MinimumClusterRelativeMotionCmPerYear,
                MinimumSourceContributionSpeedCmPerYear =
                    source.MinimumSourceContributionSpeedCmPerYear,
                MinimumSourceDivergenceAngleDegrees =
                    source.MinimumSourceDivergenceAngleDegrees,
                MinimumResidualTensionCmPerYear =
                    source.MinimumResidualTensionCmPerYear,
                InterfaceComparableCount = source.InterfaceComparableCount,
                InterfaceWeakCount = source.InterfaceWeakCount,
                InterfaceOpeningDominantCount = source.InterfaceOpeningDominantCount,
                InterfaceClosingDominantCount = source.InterfaceClosingDominantCount,
                InterfaceShearDominantCount = source.InterfaceShearDominantCount,
                InterfaceMixedCount = source.InterfaceMixedCount,
                InternalClusterBoundaryComparableInterfaceCount =
                    source.InternalClusterBoundaryComparableInterfaceCount,
                UseGeologicalSusceptibilityWeighting = source.UseGeologicalSusceptibilityWeighting,
                RheologySusceptibilityInfluence = source.RheologySusceptibilityInfluence,
                MaterialContrastSusceptibilityInfluence = source.MaterialContrastSusceptibilityInfluence,
                WeakZoneSusceptibilityInfluence = source.WeakZoneSusceptibilityInfluence,
                ClusterSeparationSusceptibilityInfluence =
                    source.ClusterSeparationSusceptibilityInfluence,
                DeformationPotentialInterfaceCount =
                    source.DeformationPotentialInterfaceCount,
                OpeningPotentialInterfaceCount =
                    source.OpeningPotentialInterfaceCount,
                ClosingPotentialInterfaceCount =
                    source.ClosingPotentialInterfaceCount,
                ShearingPotentialInterfaceCount =
                    source.ShearingPotentialInterfaceCount,
                MixedPotentialInterfaceCount =
                    source.MixedPotentialInterfaceCount,
                PeakDeformationPotentialScore =
                    source.PeakDeformationPotentialScore,
                MeanDeformationPotentialScore =
                    source.MeanDeformationPotentialScore,
                PlanetTransmittedConsideredComposition = source.PlanetTransmittedConsideredComposition,
                PlanetTransmittedAnalysisLevel = source.PlanetTransmittedAnalysisLevel,
                PlanetTransmittedCompositionInfluence = source.PlanetTransmittedCompositionInfluence,
                PlanetTransmittedRheologyRetentionMinimum = source.PlanetTransmittedRheologyRetentionMinimum,
                PlanetTransmittedRheologyRetentionMaximum = source.PlanetTransmittedRheologyRetentionMaximum,
                ClusterRunMode = source.ClusterRunMode,
                ClusterMetric = source.ClusterMetric,
                ApplyRigidDomainPreclustering = source.ApplyRigidDomainPreclustering,
                UseRheologyAwareInterfaceCost = source.UseRheologyAwareInterfaceCost,
                ClusterCoMotionToleranceCmPerYear = source.ClusterCoMotionToleranceCmPerYear,
                MaximumClusterDirectionResidualDegrees = source.MaximumClusterDirectionResidualDegrees,
                SphericalFlowCoherenceToleranceDegrees = source.SphericalFlowCoherenceToleranceDegrees,
                ClusterSpeedToleranceCmPerYear = source.ClusterSpeedToleranceCmPerYear,
                ClusterConsiderSpeedMagnitude = source.ClusterConsiderSpeedMagnitude,
                MinimumClusterTransmittedSpeedCmPerYear =
                    source.MinimumClusterTransmittedSpeedCmPerYear,
                ClusterCohesionInfluence = source.ClusterCohesionInfluence,
                ClusterCohesionToleranceMinimumMultiplier = source.ClusterCohesionToleranceMinimumMultiplier,
                ClusterCohesionToleranceMaximumMultiplier = source.ClusterCohesionToleranceMaximumMultiplier,
                MinimumClusterAreaKm2 = source.MinimumClusterAreaKm2,
                ClusterDerivationStatus = source.ClusterDerivationStatus,
                ClusterCandidateCellCount = source.ClusterCandidateCellCount,
                ClusterMissingTransmittedSampleCellCount = source.ClusterMissingTransmittedSampleCellCount,
                ClusterDirectionlessTransmittedSampleCellCount =
                    source.ClusterDirectionlessTransmittedSampleCellCount,
                ClusterDirectionComparableInterfaceCount = source.ClusterDirectionComparableInterfaceCount,
                ClusterAcceptedDirectionInterfaceCount = source.ClusterAcceptedDirectionInterfaceCount,
                ClusterRejectedHighResidualInterfaceCount =
                    source.ClusterRejectedHighResidualInterfaceCount,
                ClusterRmsSphericalFlowCoherenceErrorDegrees =
                    source.ClusterRmsSphericalFlowCoherenceErrorDegrees,
                ClusterMaxSphericalFlowCoherenceErrorDegrees =
                    source.ClusterMaxSphericalFlowCoherenceErrorDegrees,
                ClusterSphericalFlowComparableInterfaceCount =
                    source.ClusterSphericalFlowComparableInterfaceCount,
                ClusterSphericalFlowAcceptedInterfaceCount =
                    source.ClusterSphericalFlowAcceptedInterfaceCount,
                ClusterRigidDomainSeedCount = source.ClusterRigidDomainSeedCount,
                ClusterRigidDomainCandidateCellCount = source.ClusterRigidDomainCandidateCellCount,
                ClusterRigidDomainMissingTransmittedSampleCellCount =
                    source.ClusterRigidDomainMissingTransmittedSampleCellCount,
                ClusterRigidDomainDirectionlessTransmittedSampleCellCount =
                    source.ClusterRigidDomainDirectionlessTransmittedSampleCellCount,
                ClusterRheologyCostComparableInterfaceCount =
                    source.ClusterRheologyCostComparableInterfaceCount,
                ClusterRheologyCostAcceptedJoinCount =
                    source.ClusterRheologyCostAcceptedJoinCount,
                ClusterRheologyCostRejectedJoinCount =
                    source.ClusterRheologyCostRejectedJoinCount,
                ClusterAcceptedRheologyInterfaceCostMean =
                    source.ClusterAcceptedRheologyInterfaceCostMean,
                ClusterAcceptedRheologyInterfaceCostMax =
                    source.ClusterAcceptedRheologyInterfaceCostMax,
                ClusterRejectedRheologyInterfaceCostMean =
                    source.ClusterRejectedRheologyInterfaceCostMean,
                ClusterRejectedRheologyInterfaceCostMax =
                    source.ClusterRejectedRheologyInterfaceCostMax,
                CompositionDeltaDiagnosticRequested = source.CompositionDeltaDiagnosticRequested,
                HasCompositionDeltaDiagnostic = source.HasCompositionDeltaDiagnostic,
                PlanetTransmittedFieldDiagnostic = source.PlanetTransmittedFieldDiagnostic
            };
        }

        private static double ResolveAverageCellAreaKm2(int resolution) {
            int totalCellCount = resolution > 0
                ? Dual.NumberOfCells(resolution)
                : 0;
            return totalCellCount > 0
                ? Earth.SurfaceAreaKm2 / totalCellCount
                : 0d;
        }

        private static TransmittedAppliedMotionResult BuildPlanetTransmittedField(
            AnalysisContext context,
            SupercontinentBreakupAnalysisSettings settings,
            FeaturesManager manager,
            IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> configuredSubductionZones) {
            TransmittedAppliedMotionService transmittedService = new();
            TransmittedAppliedMotionPayload requestedPayloads =
                TransmittedAppliedMotionPayload.ReadoutSamples |
                TransmittedAppliedMotionPayload.ReadoutSummary |
                TransmittedAppliedMotionPayload.GlobeSubjectSummary;
            if (settings.IncludeSourceSummaries) {
                requestedPayloads |= TransmittedAppliedMotionPayload.SourceSummaries;
            }

            AppliedMotionSamplingContext samplingContext = new() {
                Resolution = context.Resolution,
                TimeMa = context.TimelineTimeMa,
                DurationMyr = 0d,
                FeaturesManager = manager,
                SubductionConvergenceRateOverridesCmPerYear =
                    BuildSubductionConvergenceOverrideLookup(configuredSubductionZones)
            };

            return transmittedService.SamplePlanet(
                samplingContext,
                new TransmittedAppliedMotionExecutionProfile {
                    RequestedPayloads = requestedPayloads,
                    AnalysisLevel = settings.TransmissionAnalysisLevel,
                    MaterialCompositionInfluence = settings.TransmissionCompositionInfluence,
                    RheologyRetentionMinimum = settings.TransmissionRheologyRetentionMinimum,
                    RheologyRetentionMaximum = settings.TransmissionRheologyRetentionMaximum
                });
        }

        /// <summary>
        /// Builds transient one-source transmitted fields for deformation potential. The combined
        /// planet field remains the normal readout field; these source-resolved solves exist only so
        /// source-competition evidence can compare contributions in the interface midpoint tangent
        /// plane without depending on the optional user-facing source-summary checkbox.
        /// </summary>
        private static SupercontinentBreakupSourceResolvedMotionSet BuildSourceResolvedTransmittedMotionFieldsIfNeeded(
            AnalysisContext context,
            SupercontinentBreakupAnalysisSettings settings,
            FeaturesManager manager,
            IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> configuredSubductionZones,
            Dual dual,
            TransmittedAppliedMotionResult combinedField,
            SupercontinentBreakupClusterResult clusterResult) {
            if (settings?.RunDeformationPotential != true) {
                return null;
            }

            if (clusterResult == null ||
                (clusterResult.Status != SupercontinentBreakupClusterDerivationStatus.Derived &&
                 clusterResult.Status != SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField)) {
                return new SupercontinentBreakupSourceResolvedMotionSet {
                    DiagnosticStatus =
                        "Source-resolved transmitted motion was not computed because deformation potential was skipped without derived co-moving clusters."
                };
            }

            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = combinedField?.DiscoveredSources;
            if (discoveredSources == null || discoveredSources.Count == 0 || dual?.Cells == null) {
                return new SupercontinentBreakupSourceResolvedMotionSet {
                    DiagnosticStatus =
                        "Source-resolved transmitted motion found no discovered applied-motion sources in the combined planet field."
                };
            }

            SupercontinentBreakupSourceResolvedMotionSet set = new();
            TransmittedAppliedMotionService transmittedService = new();
            AppliedMotionSamplingContext samplingContext = new() {
                Resolution = context.Resolution,
                TimeMa = context.TimelineTimeMa,
                DurationMyr = 0d,
                FeaturesManager = manager,
                SubductionConvergenceRateOverridesCmPerYear =
                    BuildSubductionConvergenceOverrideLookup(configuredSubductionZones)
            };
            TransmittedAppliedMotionExecutionProfile executionProfile = new() {
                RequestedPayloads =
                    TransmittedAppliedMotionPayload.ReadoutSamples |
                    TransmittedAppliedMotionPayload.ReadoutSummary,
                AnalysisLevel = settings.TransmissionAnalysisLevel,
                MaterialCompositionInfluence = settings.TransmissionCompositionInfluence,
                RheologyRetentionMinimum = settings.TransmissionRheologyRetentionMinimum,
                RheologyRetentionMaximum = settings.TransmissionRheologyRetentionMaximum
            };

            for (int sourceIndex = 0; sourceIndex < discoveredSources.Count; sourceIndex++) {
                AppliedMotionSourceHandle source = discoveredSources[sourceIndex];
                if (source == null || string.IsNullOrEmpty(source.SourceId)) {
                    continue;
                }

                AppliedMotionSharedContext sharedContext =
                    transmittedService.CreatePlanetSharedContext(
                        samplingContext,
                        new[] { source });
                TransmittedAppliedMotionResult sourceField =
                    transmittedService.EvaluateForCells(
                        sharedContext,
                        EnumerateAllCellIndices(dual),
                        executionProfile: executionProfile,
                        sampleDomain: AppliedMotionSamplingDomain.Planet);
                SupercontinentBreakupSourceResolvedMotionField field = new() {
                    SourceId = source.SourceId,
                    SourceLabel = source.Label,
                    SourceKind = source.Kind,
                    IsSubductionSource = source.IsSubductionSource
                };
                PopulateSourceResolvedMotionSamples(dual, sourceField, field);
                set.Fields.Add(field);
            }

            set.DiagnosticStatus =
                $"Computed {set.Fields.Count} source-resolved transmitted contribution fields for deformation-potential source competition.";
            return set;
        }

        private static void PopulateSourceResolvedMotionSamples(
            Dual dual,
            TransmittedAppliedMotionResult sourceField,
            SupercontinentBreakupSourceResolvedMotionField output) {
            if (dual?.Cells == null || sourceField?.ReadoutSamples == null || output == null) {
                return;
            }

            for (int sampleIndex = 0; sampleIndex < sourceField.ReadoutSamples.Count; sampleIndex++) {
                TransmittedAppliedMotionSample sample = sourceField.ReadoutSamples[sampleIndex];
                int cellIndex = ResolveSampleCellIndex(sample, dual);
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                Double3 anchor = dual.Cells[cellIndex].Centre.normalized;
                output.MotionByCellIndex[cellIndex] =
                    new SupercontinentBreakupSourceResolvedMotionSample(
                        anchor,
                        // Source-competition evidence must see the same tangential vector contract as
                        // the combined transmitted readout. Some transmitted samples preserve a solved
                        // direction plus magnitude even when the raw vector is not the authoritative
                        // storage shape, so reuse the readout resolver instead of sampling the raw
                        // vector field directly.
                        ResolveStoredTangentialMotion(anchor, sample));
            }
        }

        private static IEnumerable<int> EnumerateAllCellIndices(Dual dual) {
            if (dual?.Cells == null) {
                yield break;
            }

            for (int cellIndex = 0; cellIndex < dual.Cells.Length; cellIndex++) {
                yield return cellIndex;
            }
        }

        private static SupercontinentBreakupCompositionDeltaDiagnostic BuildCompositionDeltaDiagnostic(
            AnalysisContext context,
            SupercontinentBreakupAnalysisSettings settings,
            FeaturesManager manager,
            IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> configuredSubductionZones,
            Dual dual,
            QueryContext planetQuery,
            bool hasPlanetMaterialData,
            TransmittedAppliedMotionResult comparedField) {
            if (context.Resolution <= 0 || dual?.Cells == null) {
                return new SupercontinentBreakupCompositionDeltaDiagnostic {
                    DiagnosticStatus = "Composition delta diagnostic could not run because the planet grid is unavailable."
                };
            }

            SupercontinentBreakupAnalysisSettings uniformSettings = CloneSettingsForCompositionDeltaUniformRun(settings);
            TransmittedAppliedMotionResult uniformField = BuildPlanetTransmittedField(
                context,
                uniformSettings,
                manager,
                configuredSubductionZones);

            SupercontinentBreakupCompositionDeltaDiagnostic diagnostic =
                BuildCompositionDeltaDiagnostic(
                    dual,
                    uniformField,
                    comparedField,
                    settings);
            diagnostic.BaselineAnalysisLevel = ResolveResultAnalysisLevel(
                uniformField,
                TransmittedAppliedMotionAnalysisLevel.TopologyOnly);
            diagnostic.ComparedAnalysisLevel = ResolveResultAnalysisLevel(
                comparedField,
                settings.TransmissionAnalysisLevel);
            diagnostic.UniformCompositionInfluence =
                ResolveResultCompositionInfluence(
                    uniformField,
                    TransmittedAppliedMotionAnalysisLevel.TopologyOnly,
                    SupercontinentBreakupAnalysisDefaults.MinimumCompositionInfluence);
            diagnostic.ComparedCompositionInfluence = ResolveResultCompositionInfluence(
                comparedField,
                settings.TransmissionAnalysisLevel,
                settings.TransmissionCompositionInfluence);
            diagnostic.BaselineRheologyRetentionMinimum =
                uniformField?.ExecutionProfile?.RheologyRetentionMinimum ??
                TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum;
            diagnostic.BaselineRheologyRetentionMaximum =
                uniformField?.ExecutionProfile?.RheologyRetentionMaximum ??
                TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum;
            diagnostic.ComparedRheologyRetentionMinimum =
                comparedField?.ExecutionProfile?.RheologyRetentionMinimum ??
                settings.TransmissionRheologyRetentionMinimum;
            diagnostic.ComparedRheologyRetentionMaximum =
                comparedField?.ExecutionProfile?.RheologyRetentionMaximum ??
                settings.TransmissionRheologyRetentionMaximum;
            return diagnostic;
        }

        private static SupercontinentBreakupAnalysisSettings CloneSettingsForCompositionDeltaUniformRun(
            SupercontinentBreakupAnalysisSettings source) {
            source ??= new SupercontinentBreakupAnalysisSettings();
            return new SupercontinentBreakupAnalysisSettings {
                IncludeSourceSummaries = false,
                TransmissionAnalysisLevel = TransmittedAppliedMotionAnalysisLevel.TopologyOnly,
                TransmissionCompositionInfluence =
                    SupercontinentBreakupAnalysisDefaults.MinimumCompositionInfluence,
                TransmissionRheologyRetentionMinimum = source.TransmissionRheologyRetentionMinimum,
                TransmissionRheologyRetentionMaximum = source.TransmissionRheologyRetentionMaximum,
                MinimumInterfaceRelativeMotionCmPerYear = source.MinimumInterfaceRelativeMotionCmPerYear,
                RunInterfaceDeformationDiagnostics = source.RunInterfaceDeformationDiagnostics,
                IncludeInterClusterDeformationPotential =
                    source.IncludeInterClusterDeformationPotential,
                IncludeIntraClusterDeformationPotential =
                    source.IncludeIntraClusterDeformationPotential,
                UseOneRingDeformationPotentialSmoothing =
                    source.UseOneRingDeformationPotentialSmoothing,
                MinimumClusterRelativeMotionCmPerYear =
                    source.MinimumClusterRelativeMotionCmPerYear,
                MinimumSourceContributionSpeedCmPerYear =
                    source.MinimumSourceContributionSpeedCmPerYear,
                MinimumSourceDivergenceAngleDegrees =
                    source.MinimumSourceDivergenceAngleDegrees,
                MinimumResidualTensionCmPerYear =
                    source.MinimumResidualTensionCmPerYear,
                MinimumVisibleDeformationPotentialScore =
                    source.MinimumVisibleDeformationPotentialScore,
                UseGeologicalSusceptibilityWeighting = source.UseGeologicalSusceptibilityWeighting,
                RheologySusceptibilityInfluence = source.RheologySusceptibilityInfluence,
                MaterialContrastSusceptibilityInfluence = source.MaterialContrastSusceptibilityInfluence,
                WeakZoneSusceptibilityInfluence = source.WeakZoneSusceptibilityInfluence,
                ClusterSeparationSusceptibilityInfluence = source.ClusterSeparationSusceptibilityInfluence,
                RunCompositionDeltaDiagnostic = false,
                CompositionDeltaDirectionThresholdDegrees =
                    source.CompositionDeltaDirectionThresholdDegrees,
                CompositionDeltaFillMinimumVectorDeltaCmPerYear =
                    source.CompositionDeltaFillMinimumVectorDeltaCmPerYear,
                ClusterRunMode = source.ClusterRunMode,
                ClusterMetric = source.ClusterMetric,
                ApplyRigidDomainPreclustering = source.ApplyRigidDomainPreclustering,
                UseRheologyAwareInterfaceCost = source.UseRheologyAwareInterfaceCost,
                ClusterCoMotionToleranceCmPerYear = source.ClusterCoMotionToleranceCmPerYear,
                MaximumClusterDirectionResidualDegrees = source.MaximumClusterDirectionResidualDegrees,
                SphericalFlowCoherenceToleranceDegrees =
                    source.SphericalFlowCoherenceToleranceDegrees,
                ClusterSpeedToleranceCmPerYear = source.ClusterSpeedToleranceCmPerYear,
                ConsiderClusterSpeedMagnitude = source.ConsiderClusterSpeedMagnitude,
                MinimumClusterTransmittedSpeedCmPerYear =
                    source.MinimumClusterTransmittedSpeedCmPerYear,
                ClusterCohesionInfluence = source.ClusterCohesionInfluence,
                MinimumClusterAreaKm2 = source.MinimumClusterAreaKm2,
                SubductionZoneConvergenceEntries =
                    source.SubductionZoneConvergenceEntries != null
                        ? new List<SupercontinentBreakupSubductionZoneConvergenceEntry>(
                            source.SubductionZoneConvergenceEntries)
                        : new List<SupercontinentBreakupSubductionZoneConvergenceEntry>()
            };
        }

        private static SupercontinentBreakupCompositionDeltaDiagnostic BuildCompositionDeltaDiagnostic(
            Dual dual,
            TransmittedAppliedMotionResult uniformField,
            TransmittedAppliedMotionResult comparedField,
            SupercontinentBreakupAnalysisSettings settings) {
            Dictionary<int, Double3> uniformMotionByCellIndex =
                BuildTangentialTransmittedMotionLookup(dual, uniformField?.ReadoutSamples);
            Dictionary<int, Double3> comparedMotionByCellIndex =
                BuildTangentialTransmittedMotionLookup(dual, comparedField?.ReadoutSamples);
            double directionThresholdDegrees = Math.Max(
                0d,
                settings?.CompositionDeltaDirectionThresholdDegrees ??
                SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaDirectionThresholdDegrees);
            double fillMinimumVectorDeltaCmPerYear = Math.Max(
                0d,
                settings?.CompositionDeltaFillMinimumVectorDeltaCmPerYear ??
                SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaFillMinimumVectorDeltaCmPerYear);
            int comparedCellCount = 0;
            int directionComparableCellCount = 0;
            int directionChangedCellCount = 0;
            double totalDeltaCmPerYear = 0d;
            double peakDeltaCmPerYear = 0d;
            List<int> filledCellIndices = new();

            foreach (KeyValuePair<int, Double3> pair in comparedMotionByCellIndex) {
                int cellIndex = pair.Key;
                if (!uniformMotionByCellIndex.TryGetValue(cellIndex, out Double3 uniformMotion)) {
                    continue;
                }

                Double3 comparedMotion = pair.Value;
                double vectorDeltaCmPerYear = (comparedMotion - uniformMotion).magnitude;
                comparedCellCount++;
                totalDeltaCmPerYear += vectorDeltaCmPerYear;
                peakDeltaCmPerYear = Math.Max(peakDeltaCmPerYear, vectorDeltaCmPerYear);
                if (vectorDeltaCmPerYear >= fillMinimumVectorDeltaCmPerYear) {
                    filledCellIndices.Add(cellIndex);
                }

                double uniformSpeedCmPerYear = uniformMotion.magnitude;
                double comparedSpeedCmPerYear = comparedMotion.magnitude;
                if (uniformSpeedCmPerYear <= Double3.kEpsilon ||
                    comparedSpeedCmPerYear <= Double3.kEpsilon) {
                    continue;
                }

                directionComparableCellCount++;
                double dot = Double3.Dot(
                    uniformMotion / uniformSpeedCmPerYear,
                    comparedMotion / comparedSpeedCmPerYear);
                double angleDegrees = Math.Acos(Math.Clamp(dot, -1d, 1d)) * Double3.Rad2Deg;
                if (angleDegrees > directionThresholdDegrees) {
                    directionChangedCellCount++;
                }
            }

            TransmittedAppliedMotionAnalysisLevel comparedAnalysisLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(
                    settings?.TransmissionAnalysisLevel ??
                    TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel);
            string comparedLevelLabel = DescribeTransmissionAnalysisLevel(comparedAnalysisLevel);
            return new SupercontinentBreakupCompositionDeltaDiagnostic {
                BaselineAnalysisLevel = TransmittedAppliedMotionAnalysisLevel.TopologyOnly,
                ComparedAnalysisLevel = comparedAnalysisLevel,
                Available = uniformField != null &&
                            comparedField != null &&
                            comparedCellCount > 0,
                DiagnosticStatus = comparedCellCount > 0
                    ? $"Composition delta diagnostic compares the Level 1 topology-only transmitted field with {comparedLevelLabel} using the same source state."
                    : "Composition delta diagnostic found no overlapping transmitted samples to compare.",
                ComparedCellCount = comparedCellCount,
                DirectionComparableCellCount = directionComparableCellCount,
                DirectionChangeThresholdDegrees = directionThresholdDegrees,
                DirectionChangedCellCount = directionChangedCellCount,
                MeanVectorDeltaCmPerYear = comparedCellCount > 0
                    ? totalDeltaCmPerYear / comparedCellCount
                    : 0d,
                PeakVectorDeltaCmPerYear = peakDeltaCmPerYear,
                FillMinimumVectorDeltaCmPerYear = fillMinimumVectorDeltaCmPerYear,
                FilledCellCount = filledCellIndices.Count,
                FilledCellIndices = filledCellIndices
            };
        }

        private static TransmittedAppliedMotionAnalysisLevel ResolveResultAnalysisLevel(
            TransmittedAppliedMotionResult result,
            TransmittedAppliedMotionAnalysisLevel fallback) {
            return TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(
                result?.ExecutionProfile?.AnalysisLevel ?? fallback);
        }

        private static double ResolveResultCompositionInfluence(
            TransmittedAppliedMotionResult result,
            TransmittedAppliedMotionAnalysisLevel fallbackLevel,
            double fallbackInfluence) {
            TransmittedAppliedMotionAnalysisLevel analysisLevel =
                ResolveResultAnalysisLevel(result, fallbackLevel);
            double influence = result?.ExecutionProfile?.MaterialCompositionInfluence ?? fallbackInfluence;
            return TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                analysisLevel,
                influence);
        }

        private static double ResolveMinimumInterfaceRelativeMotionCmPerYear(
            SupercontinentBreakupAnalysisSettings settings) {
            double threshold = settings?.MinimumInterfaceRelativeMotionCmPerYear ??
                               SupercontinentBreakupAnalysisDefaults.DefaultMinimumInterfaceRelativeMotionCmPerYear;
            return double.IsNaN(threshold) || double.IsInfinity(threshold)
                ? SupercontinentBreakupAnalysisDefaults.DefaultMinimumInterfaceRelativeMotionCmPerYear
                : Math.Max(0d, threshold);
        }

        private static string DescribeTransmissionAnalysisLevel(
            TransmittedAppliedMotionAnalysisLevel level) {
            return TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(level) switch {
                TransmittedAppliedMotionAnalysisLevel.TopologyOnly => "Level 1 Topology Only",
                TransmittedAppliedMotionAnalysisLevel.SimpleCompositionRetention =>
                    "Level 2 Simple Composition Retention",
                TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention =>
                    "Level 3 Rheology-Weighted Retention",
                _ => "Unknown transmitted-motion level"
            };
        }

        private static Dictionary<int, Double3> BuildTangentialTransmittedMotionLookup(
            Dual dual,
            IReadOnlyList<TransmittedAppliedMotionSample> samples) {
            Dictionary<int, Double3> lookup = new();
            if (dual?.Cells == null || samples == null) {
                return lookup;
            }

            for (int sampleIndex = 0; sampleIndex < samples.Count; sampleIndex++) {
                TransmittedAppliedMotionSample sample = samples[sampleIndex];
                int cellIndex = ResolveSampleCellIndex(sample, dual);
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                Double3 anchor = dual.Cells[cellIndex].Centre.normalized;
                lookup[cellIndex] = ResolveStoredTangentialMotion(anchor, sample);
            }

            return lookup;
        }

        private static int ResolveSampleCellIndex(TransmittedAppliedMotionSample sample, Dual dual) {
            if (sample == null || dual?.Cells == null) {
                return -1;
            }

            if (sample.CellIndex is int cellIndex &&
                cellIndex >= 0 &&
                cellIndex < dual.Cells.Length) {
                return cellIndex;
            }

            Cell closestCell = sample.Position.sqrMagnitude > Double3.kEpsilon
                ? dual.GetClosestCell(sample.Position)
                : null;
            return closestCell?.Index ?? -1;
        }

        private static Double3 ResolveTangentialMotion(Double3 anchor, Double3 motionCmPerYear) {
            return Rotation.ProjectOntoTangent(motionCmPerYear, anchor);
        }

        private static Double3 ResolveStoredTangentialMotion(
            Double3 anchor,
            TransmittedAppliedMotionSample sample) {
            if (sample == null) {
                return Double3.zero;
            }

            Double3 direction = Rotation.ProjectOntoTangent(sample.AppliedMotionDirection, anchor);
            if (direction.sqrMagnitude > Double3.kEpsilon) {
                return direction.normalized * Math.Max(0d, sample.AppliedMotionMagnitudeCmPerYear);
            }

            return ResolveTangentialMotion(anchor, sample.AppliedMotionCmPerYear);
        }

        private static List<SupercontinentBreakupSubductionZoneConvergenceEntry> BuildConfiguredSubductionZoneEntries(
            FeaturesManager manager,
            double? timelineTimeMa,
            SupercontinentBreakupAnalysisSettings settings) {
            List<SupercontinentBreakupSubductionZoneConvergenceEntry> entries = new();
            if (manager == null) {
                return entries;
            }

            Dictionary<string, SupercontinentBreakupSubductionZoneConvergenceEntry> configuredEntriesById =
                BuildConfiguredSubductionZoneEntryLookup(settings?.SubductionZoneConvergenceEntries);
            HashSet<string> seenSourceIds = new(StringComparer.Ordinal);
            foreach (Feature feature in manager.GetFeaturesByType(FeatureType.SubductionZone)) {
                if (feature?.EdgeData is not SubductionZoneData data ||
                    string.IsNullOrEmpty(feature.ID) ||
                    !seenSourceIds.Add(feature.ID) ||
                    timelineTimeMa.HasValue && !feature.TemporalRange.IsActiveAtTime(timelineTimeMa.Value)) {
                    continue;
                }

                double authoredConvergenceRateCmPerYear = Math.Max(0d, data.ConvergenceRate);
                double configuredConvergenceRateCmPerYear = authoredConvergenceRateCmPerYear;
                if (configuredEntriesById.TryGetValue(
                        feature.ID,
                        out SupercontinentBreakupSubductionZoneConvergenceEntry configuredEntry) &&
                    configuredEntry != null) {
                    configuredConvergenceRateCmPerYear =
                        Math.Max(0d, configuredEntry.ConfiguredConvergenceRateCmPerYear);
                }

                entries.Add(new SupercontinentBreakupSubductionZoneConvergenceEntry {
                    SourceId = feature.ID,
                    SourceLabel = BuildSubductionSourceDisplayLabel(feature),
                    AuthoredConvergenceRateCmPerYear = authoredConvergenceRateCmPerYear,
                    ConfiguredConvergenceRateCmPerYear = configuredConvergenceRateCmPerYear
                });
            }

            entries.Sort(CompareConfiguredSubductionZones);
            return entries;
        }

        private static Dictionary<string, SupercontinentBreakupSubductionZoneConvergenceEntry>
            BuildConfiguredSubductionZoneEntryLookup(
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

        private static IReadOnlyDictionary<string, double> BuildSubductionConvergenceOverrideLookup(
            IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> configuredSubductionZones) {
            Dictionary<string, double> lookup = new(StringComparer.Ordinal);
            if (configuredSubductionZones == null) {
                return lookup;
            }

            for (int index = 0; index < configuredSubductionZones.Count; index++) {
                SupercontinentBreakupSubductionZoneConvergenceEntry entry = configuredSubductionZones[index];
                if (entry == null || string.IsNullOrEmpty(entry.SourceId)) {
                    continue;
                }

                lookup[entry.SourceId] = Math.Max(0d, entry.ConfiguredConvergenceRateCmPerYear);
            }

            return lookup;
        }

        private static int CountConfiguredSubductionZoneOverrides(
            IReadOnlyList<SupercontinentBreakupSubductionZoneConvergenceEntry> configuredSubductionZones) {
            if (configuredSubductionZones == null) {
                return 0;
            }

            int overrideCount = 0;
            for (int index = 0; index < configuredSubductionZones.Count; index++) {
                if (configuredSubductionZones[index]?.UsesAnalysisOverride == true) {
                    overrideCount++;
                }
            }

            return overrideCount;
        }

        private static int CompareConfiguredSubductionZones(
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

    }

}
