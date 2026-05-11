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

            return new SupercontinentBreakupAnalysisResult {
                Success = true,
                Summary = new SupercontinentBreakupSummary {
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
                    CompositionDeltaDiagnosticRequested = settings.RunCompositionDeltaDiagnostic,
                    HasCompositionDeltaDiagnostic = compositionDeltaDiagnostic?.Available == true,
                    PlanetTransmittedFieldDiagnostic = planetTransmittedField?.PropagationDomain?.DiagnosticMessage
                },
                PerCellReadouts = derivedReadouts.PerCellReadouts,
                PerInterfaceReadouts = derivedReadouts.PerInterfaceReadouts,
                ConfiguredSubductionZones = configuredSubductionZones,
                CompositionDeltaDiagnostic = compositionDeltaDiagnostic,
                PlanetTransmittedMotionField = planetTransmittedField
            };
        }

        private static SupercontinentBreakupAnalysisResult Failure(string error) {
            return new SupercontinentBreakupAnalysisResult {
                Success = false,
                ErrorMessage = error ?? "The analysis failed without an error message."
            };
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
                RunCompositionDeltaDiagnostic = false,
                CompositionDeltaDirectionThresholdDegrees =
                    source.CompositionDeltaDirectionThresholdDegrees,
                CompositionDeltaFillMinimumVectorDeltaCmPerYear =
                    source.CompositionDeltaFillMinimumVectorDeltaCmPerYear,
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
