using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Analysis;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Planet;
using Basanos.Utilities.Spherical;

namespace Basanos.Runtime.Features.Kinematics.AppliedMotion {
    /// <summary>
    /// Canonical runtime owner for direct applied-motion sampling.
    /// 1. Discover sources.
    /// 2. Evaluate each source at the sampled positions.
    /// 3. Preserve direct source-imposed motion without transmission shaping.
    /// </summary>
    public sealed partial class DirectAppliedMotionService {
        private readonly SubductionZoneResolvedContextResolver _subductionContextResolver = new();
        private readonly List<IDirectAppliedMotionSourceEvaluator> _evaluators = new() {
            new RotationalAxisDirectAppliedMotionEvaluator(),
            new PointDirectAppliedMotionEvaluator(),
            new TrenchDirectAppliedMotionEvaluator(),
            new SubductionZoneDirectAppliedMotionEvaluator()
        };

        public AppliedMotionSamplingContext CreateSamplingContext(AnalysisContext context, Feature targetFeature) {
            return new AppliedMotionSamplingContext {
                Resolution = context.Resolution,
                TimeMa = context.TimelineTimeMa,
                DurationMyr = 0d,
                SupportWidthKm = AppliedMotionSamplingContext.DefaultSupportWidthKm,
                FeaturesManager = FeaturesManager.Instance
            };
        }

        public AppliedMotionSamplingContext CreatePlanetSamplingContext(AnalysisContext context) {
            return new AppliedMotionSamplingContext {
                Resolution = context.Resolution,
                TimeMa = context.TimelineTimeMa,
                DurationMyr = 0d,
                SupportWidthKm = AppliedMotionSamplingContext.DefaultSupportWidthKm,
                FeaturesManager = FeaturesManager.Instance
            };
        }

        public AppliedMotionSharedContext CreateSharedContext(
            Feature targetFeature,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = null) {
            AppliedMotionSamplingContext ensuredContext = AppliedMotionSamplingContext.Ensure(context);
            AppliedMotionTargetContext targetContext = CreateTargetContext(targetFeature, ensuredContext);
            AppliedMotionSharedContext sharedContext = new() {
                SamplingContext = ensuredContext,
                TargetContext = targetContext
            };

            List<AppliedMotionSourceHandle> sources = discoveredSources != null
                ? new List<AppliedMotionSourceHandle>(discoveredSources)
                : DiscoverSourcesForTarget(targetContext, ensuredContext);
            sharedContext.DiscoveredSources.AddRange(sources);
            return sharedContext;
        }

        public AppliedMotionTargetContext CreateTargetContext(Feature targetFeature, AppliedMotionSamplingContext context) {
            if (targetFeature == null) {
                return null;
            }

            int resolution = context?.Resolution ?? 0;
            if (resolution <= 0) {
                return null;
            }

            Feature propagationFeature = AppliedMotionTargetResolver.ResolvePropagationFeature(targetFeature);
            return new AppliedMotionTargetContext {
                TargetFeature = targetFeature,
                SourceRootFeature = AppliedMotionTargetResolver.ResolveHierarchyRoot(targetFeature),
                PropagationFeature = propagationFeature,
                TargetCells = FeatureDataCache.GetCellCollectionForFeatureOrDescendants(targetFeature, resolution),
                BoundaryCellIndices = FeatureDataCache.GetPrimaryBoundaryLoopForFeatureOrDescendants(targetFeature, resolution),
                PropagationCells = FeatureDataCache.GetCellCollectionForFeatureOrDescendants(propagationFeature, resolution),
                PropagationBoundaryCellIndices = FeatureDataCache.GetPrimaryBoundaryLoopForFeatureOrDescendants(propagationFeature, resolution),
                MaterialMap = FeatureDataCache.GetMaterialMapForFeatureOrDescendants(targetFeature, resolution)
            };
        }

        public AppliedMotionTargetContext CreatePlanetTargetContext(AppliedMotionSamplingContext context) {
            AppliedMotionSamplingContext ensuredContext = AppliedMotionSamplingContext.Ensure(context);
            int resolution = ensuredContext.Resolution;
            if (resolution <= 0) {
                return null;
            }

            Dual dual = Builder.GetOrBuild(resolution);
            if (dual?.Cells == null || dual.Cells.Length == 0) {
                return null;
            }

            List<int> allCellIndices = new(dual.Cells.Length);
            for (int cellIndex = 0; cellIndex < dual.Cells.Length; cellIndex++) {
                allCellIndices.Add(cellIndex);
            }

            CellCollection planetCells = new(dual, allCellIndices);
            return new AppliedMotionTargetContext {
                TargetCells = planetCells,
                BoundaryCellIndices = Array.Empty<int>(),
                PropagationCells = planetCells,
                PropagationBoundaryCellIndices = Array.Empty<int>()
            };
        }

        public AppliedMotionSharedContext CreatePlanetSharedContext(
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = null) {
            AppliedMotionSamplingContext ensuredContext = AppliedMotionSamplingContext.Ensure(context);
            AppliedMotionTargetContext targetContext = CreatePlanetTargetContext(ensuredContext);
            AppliedMotionSharedContext sharedContext = new() {
                SamplingContext = ensuredContext,
                TargetContext = targetContext
            };

            List<AppliedMotionSourceHandle> sources = discoveredSources != null
                ? new List<AppliedMotionSourceHandle>(discoveredSources)
                : DiscoverSourcesForPlanet(ensuredContext);
            sharedContext.DiscoveredSources.AddRange(sources);
            return sharedContext;
        }

        public List<AppliedMotionSourceHandle> DiscoverSourcesForFeature(
            Feature targetFeature,
            AppliedMotionSamplingContext context) {
            AppliedMotionTargetContext targetContext = CreateTargetContext(targetFeature, context);
            return DiscoverSourcesForTarget(targetContext, context);
        }

        public List<AppliedMotionSourceHandle> DiscoverSourcesForTarget(
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context) {
            List<AppliedMotionSourceHandle> sources = new();
            if (targetContext?.TargetFeature == null) {
                return sources;
            }

            Feature rootFeature = targetContext.ResolveSourceRoot();
            foreach (Feature driver in rootFeature.GetAllDriversInSubtree()) {
                if (!driver.HasDriverData || !DoesDriverAffect(driver, targetContext.TargetFeature, rootFeature)) {
                    continue;
                }

                sources.Add(new AppliedMotionSourceHandle(
                    driver.ID,
                    driver.Type,
                    AppliedMotionSourceKind.HierarchyDriver,
                    driver,
                    label: BuildDriverLabel(driver)));
            }

            AppendRelevantSubductionSources(sources, targetContext, context);
            return sources;
        }

        public List<AppliedMotionSourceHandle> DiscoverSourcesForPlanet(AppliedMotionSamplingContext context) {
            List<AppliedMotionSourceHandle> sources = new();
            AppliedMotionSamplingContext ensuredContext = AppliedMotionSamplingContext.Ensure(context);
            FeaturesManager manager = ensuredContext.ResolveFeaturesManager() ?? FeaturesManager.Instance;
            if (manager == null) {
                return sources;
            }

            HashSet<string> discoveredSourceIds = new(StringComparer.Ordinal);
            foreach (Feature root in manager.Features) {
                AppendPlanetDriverSources(sources, discoveredSourceIds, root);
            }

            int resolution = ensuredContext.Resolution;
            if (resolution <= 0) {
                return sources;
            }

            foreach (Feature feature in manager.GetFeaturesByType(FeatureType.SubductionZone)) {
                if (feature?.EdgeData is not SubductionZoneData data ||
                    string.IsNullOrEmpty(feature.ID) ||
                    !discoveredSourceIds.Add(feature.ID)) {
                    continue;
                }

                SubductionZoneResolvedContext resolvedContext = _subductionContextResolver.Resolve(data, resolution);
                sources.Add(new AppliedMotionSourceHandle(
                    feature.ID,
                    feature.Type,
                    AppliedMotionSourceKind.SubductionZone,
                    feature,
                    label: BuildSubductionLabel(feature),
                    provenance: string.Format(
                        "Included because this whole-planet direct seed field uses all authored subduction sources at the sampled resolution. {0}",
                        BuildResolvedSubductionContextSummary(resolvedContext)),
                    resolvedSubductionContext: resolvedContext));
            }

            return sources;
        }

        public DirectAppliedMotionSample EvaluateAtPoint(
            Double3 position,
            Feature targetFeature,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = null) {
            AppliedMotionTargetContext targetContext = CreateTargetContext(targetFeature, context);
            return EvaluateSample(
                null,
                position.normalized,
                targetContext,
                context,
                discoveredSources,
                sampleDomain: AppliedMotionSamplingDomain.Point);
        }

        public DirectAppliedMotionSample EvaluateAtPoint(
            Double3 position,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources) {
            return EvaluateSample(
                null,
                position.normalized,
                null,
                context,
                discoveredSources,
                sampleDomain: AppliedMotionSamplingDomain.Point);
        }

        public DirectAppliedMotionResult EvaluateForCells(
            AppliedMotionTargetContext targetContext,
            IEnumerable<int> cellIndices,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = null,
            AppliedMotionSamplingDomain sampleDomain = AppliedMotionSamplingDomain.Cell,
            DirectAppliedMotionResult knownField = null) {
            DirectAppliedMotionResult result = new() {
                TargetContext = targetContext,
                SamplingContext = context
            };

            if (targetContext?.TargetCells?.Dual == null || cellIndices == null) {
                return result;
            }

            List<AppliedMotionSourceHandle> sources = discoveredSources != null
                ? new List<AppliedMotionSourceHandle>(discoveredSources)
                : DiscoverSourcesForTarget(targetContext, context);
            result.DiscoveredSources.AddRange(sources);

            Dictionary<string, DirectAppliedMotionSourceSummary> sourceSummaries =
                InitializeSourceSummaries(sources);
            Dictionary<int, DirectAppliedMotionSample> knownSamplesByCell =
                BuildSampleLookup(knownField?.Samples, targetContext, context);
            DirectAppliedMotionEvaluationContext evaluationContext =
                DirectAppliedMotionEvaluationContext.Create(targetContext, context, sources, sampleDomain);

            foreach (int cellIndex in cellIndices) {
                if (cellIndex < 0 || cellIndex >= targetContext.TargetCells.Dual.Cells.Length) {
                    continue;
                }

                DirectAppliedMotionSample sample;
                if (knownSamplesByCell.TryGetValue(cellIndex, out DirectAppliedMotionSample knownSample)) {
                    sample = CloneSample(knownSample, sampleDomain);
                    UpdateSourceSummariesFromSample(sourceSummaries, sample);
                } else {
                    Cell cell = targetContext.TargetCells.Dual.GetCell(cellIndex);
                    sample = EvaluateSample(
                        cellIndex,
                        cell.Centre,
                        targetContext,
                        context,
                        sources,
                        sourceSummaries,
                        sampleDomain,
                        evaluationContext);
                }

                result.Samples.Add(sample);
            }

            FinalizeSummary(result, sourceSummaries);
            return result;
        }

        public DirectAppliedMotionResult EvaluateForCells(
            AppliedMotionSharedContext sharedContext,
            IEnumerable<int> cellIndices,
            AppliedMotionSamplingDomain sampleDomain = AppliedMotionSamplingDomain.Cell) {
            AppliedMotionSamplingContext ensuredContext =
                AppliedMotionSamplingContext.Ensure(sharedContext?.SamplingContext);
            AppliedMotionTargetContext targetContext = sharedContext?.TargetContext;

            return EvaluateForCells(
                targetContext,
                cellIndices,
                ensuredContext,
                ResolveSharedSources(sharedContext, targetContext, ensuredContext),
                sampleDomain);
        }

        public DirectAppliedMotionResult SampleFeatureInterior(Feature targetFeature, AppliedMotionSamplingContext context) {
            AppliedMotionSharedContext sharedContext = CreateSharedContext(targetFeature, context);
            return SampleFeatureInterior(sharedContext);
        }

        public DirectAppliedMotionResult SampleFeatureInterior(AppliedMotionSharedContext sharedContext) {
            AppliedMotionTargetContext targetContext = sharedContext?.TargetContext;
            if (targetContext?.TargetCells?.Set == null) {
                return new DirectAppliedMotionResult {
                    TargetContext = targetContext,
                    SamplingContext = AppliedMotionSamplingContext.Ensure(sharedContext?.SamplingContext)
                };
            }

            return EvaluateForCells(sharedContext, targetContext.TargetCells.Set, AppliedMotionSamplingDomain.FeatureInterior);
        }

        public DirectAppliedMotionResult SampleFeatureBoundary(Feature targetFeature, AppliedMotionSamplingContext context) {
            AppliedMotionSharedContext sharedContext = CreateSharedContext(targetFeature, context);
            return SampleFeatureBoundary(sharedContext);
        }

        public DirectAppliedMotionResult SampleFeatureBoundary(AppliedMotionSharedContext sharedContext) {
            AppliedMotionTargetContext targetContext = sharedContext?.TargetContext;
            if (targetContext?.BoundaryCellIndices == null) {
                return new DirectAppliedMotionResult {
                    TargetContext = targetContext,
                    SamplingContext = AppliedMotionSamplingContext.Ensure(sharedContext?.SamplingContext)
                };
            }

            return EvaluateForCells(sharedContext, targetContext.BoundaryCellIndices, AppliedMotionSamplingDomain.FeatureBoundary);
        }

        public DirectAppliedMotionResult SampleFeatureHalo(
            Feature targetFeature,
            double haloWidthKm,
            AppliedMotionSamplingContext context) {
            AppliedMotionSharedContext sharedContext = CreateSharedContext(targetFeature, context);
            return SampleFeatureHalo(sharedContext, haloWidthKm);
        }

        public DirectAppliedMotionResult SampleFeatureHalo(
            AppliedMotionSharedContext sharedContext,
            double haloWidthKm) {
            AppliedMotionTargetContext targetContext = sharedContext?.TargetContext;
            if (targetContext?.TargetCells?.Dual == null || haloWidthKm <= 0d) {
                return new DirectAppliedMotionResult {
                    TargetContext = targetContext,
                    SamplingContext = AppliedMotionSamplingContext.Ensure(sharedContext?.SamplingContext)
                };
            }

            HashSet<int> haloCells = BuildHaloCellSet(targetContext, haloWidthKm);
            return EvaluateForCells(sharedContext, haloCells, AppliedMotionSamplingDomain.FeatureHalo);
        }
    }

    public sealed partial class DirectAppliedMotionService {
        private List<AppliedMotionSourceHandle> ResolveSharedSources(
            AppliedMotionSharedContext sharedContext,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context) {
            if (sharedContext?.DiscoveredSources != null && sharedContext.DiscoveredSources.Count > 0) {
                return new List<AppliedMotionSourceHandle>(sharedContext.DiscoveredSources);
            }

            if (targetContext == null) {
                return new List<AppliedMotionSourceHandle>();
            }

            return DiscoverSourcesForTarget(targetContext, context);
        }

        private DirectAppliedMotionSample EvaluateSample(
            int? cellIndex,
            Double3 position,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources,
            Dictionary<string, DirectAppliedMotionSourceSummary> sourceSummaries = null,
            AppliedMotionSamplingDomain sampleDomain = AppliedMotionSamplingDomain.Cell,
            DirectAppliedMotionEvaluationContext evaluationContext = null) {
            List<AppliedMotionSourceHandle> sources = discoveredSources != null
                ? new List<AppliedMotionSourceHandle>(discoveredSources)
                : DiscoverSourcesForTarget(targetContext, context);

            DirectAppliedMotionSample sample = new() {
                CellIndex = cellIndex,
                Position = position.normalized,
                Domain = sampleDomain,
                AppliedMotionCmPerYear = Double3.zero
            };

            foreach (AppliedMotionSourceHandle source in sources) {
                DirectAppliedMotionContribution contribution =
                    EvaluateSourceAtPoint(sample.Position, source, targetContext, context, evaluationContext);

                if (contribution == null) {
                    continue;
                }

                sample.Contributions.Add(contribution);

                if (contribution.Status == AppliedMotionContributionStatus.Contributed &&
                    contribution.AppliedMotionCmPerYear.sqrMagnitude > Double3.kEpsilon) {
                    sample.AppliedMotionCmPerYear += contribution.AppliedMotionCmPerYear;
                }

                if (sourceSummaries != null &&
                    !string.IsNullOrEmpty(source.SourceId) &&
                    sourceSummaries.TryGetValue(source.SourceId, out DirectAppliedMotionSourceSummary sourceSummary)) {
                    UpdateSourceSummary(sourceSummary, contribution);
                }
            }

            return sample;
        }

        private DirectAppliedMotionContribution EvaluateSourceAtPoint(
            Double3 position,
            AppliedMotionSourceHandle source,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context,
            DirectAppliedMotionEvaluationContext evaluationContext) {
            foreach (IDirectAppliedMotionSourceEvaluator evaluator in _evaluators) {
                if (!evaluator.CanEvaluate(source)) {
                    continue;
                }

                return evaluator.EvaluateAtPoint(
                    source,
                    position,
                    targetContext,
                    context,
                    evaluationContext);
            }

            return new DirectAppliedMotionContribution {
                Source = source,
                Status = AppliedMotionContributionStatus.UnsupportedSourceKind,
                DiagnosticMessage = "No evaluator is registered for this source kind."
            };
        }

        private static Dictionary<string, DirectAppliedMotionSourceSummary> InitializeSourceSummaries(
            IEnumerable<AppliedMotionSourceHandle> sources) {
            Dictionary<string, DirectAppliedMotionSourceSummary> summaries = new();
            if (sources == null) {
                return summaries;
            }

            foreach (AppliedMotionSourceHandle source in sources) {
                if (source == null || string.IsNullOrEmpty(source.SourceId)) {
                    continue;
                }

                summaries[source.SourceId] = new DirectAppliedMotionSourceSummary {
                    Source = source,
                    Status = AppliedMotionContributionStatus.FilteredOut,
                    DiagnosticMessage = BuildSourceSummaryDiagnostic(source)
                };
            }

            return summaries;
        }

        private static Dictionary<int, DirectAppliedMotionSample> BuildSampleLookup(
            IReadOnlyList<DirectAppliedMotionSample> samples,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context) {
            Dictionary<int, DirectAppliedMotionSample> lookup = new();
            if (samples == null || samples.Count == 0) {
                return lookup;
            }

            Dual dual = targetContext?.TargetCells?.Dual;
            if (dual == null && (context?.Resolution ?? 0) > 0) {
                dual = Builder.GetOrBuild(context.Resolution);
            }

            if (dual == null) {
                return lookup;
            }

            foreach (DirectAppliedMotionSample sample in samples) {
                int cellIndex = ResolveSampleCellIndex(sample, dual);
                if (cellIndex < 0) {
                    continue;
                }

                lookup[cellIndex] = sample;
            }

            return lookup;
        }

        private static int ResolveSampleCellIndex(DirectAppliedMotionSample sample, Dual dual) {
            if (sample == null || dual == null) {
                return -1;
            }

            if (sample.CellIndex.HasValue) {
                return sample.CellIndex.Value;
            }

            Cell closestCell = dual.GetClosestCell(sample.Position);
            return closestCell?.Index ?? -1;
        }

        private static void UpdateSourceSummary(
            DirectAppliedMotionSourceSummary sourceSummary,
            DirectAppliedMotionContribution contribution) {
            if (sourceSummary == null || contribution == null) {
                return;
            }

            if (contribution.Status == AppliedMotionContributionStatus.Contributed &&
                contribution.AppliedMotionCmPerYear.sqrMagnitude > Double3.kEpsilon) {
                sourceSummary.Status = AppliedMotionContributionStatus.Contributed;
                sourceSummary.ContributingSampleCount++;
                sourceSummary.PeakAppliedMotionCmPerYear = Math.Max(
                    sourceSummary.PeakAppliedMotionCmPerYear,
                    contribution.AppliedMotionCmPerYear.magnitude);
                sourceSummary.DiagnosticMessage = BuildSourceSummaryDiagnostic(sourceSummary.Source);
                return;
            }

            if (sourceSummary.Status == AppliedMotionContributionStatus.Contributed) {
                return;
            }

            sourceSummary.Status = contribution.Status;
            sourceSummary.DiagnosticMessage = BuildSourceSummaryDiagnostic(
                sourceSummary.Source,
                contribution.DiagnosticMessage,
                contribution.Status);
        }

        private static void UpdateSourceSummariesFromSample(
            IReadOnlyDictionary<string, DirectAppliedMotionSourceSummary> sourceSummaries,
            DirectAppliedMotionSample sample) {
            if (sourceSummaries == null || sample?.Contributions == null) {
                return;
            }

            foreach (DirectAppliedMotionContribution contribution in sample.Contributions) {
                if (contribution?.Source == null ||
                    string.IsNullOrEmpty(contribution.Source.SourceId) ||
                    !sourceSummaries.TryGetValue(contribution.Source.SourceId, out DirectAppliedMotionSourceSummary summary)) {
                    continue;
                }

                UpdateSourceSummary(summary, contribution);
            }
        }

        private static void FinalizeSummary(
            DirectAppliedMotionResult result,
            Dictionary<string, DirectAppliedMotionSourceSummary> sourceSummaries) {
            if (sourceSummaries != null) {
                result.SourceSummaries.Clear();
                result.SourceSummaries.AddRange(sourceSummaries.Values);
                result.SourceSummaries.Sort((left, right) =>
                    string.CompareOrdinal(left.Source?.Label, right.Source?.Label));
            }

            result.RebuildSummary();
        }

        private static DirectAppliedMotionSample CloneSample(
            DirectAppliedMotionSample source,
            AppliedMotionSamplingDomain sampleDomain) {
            if (source == null) {
                return null;
            }

            DirectAppliedMotionSample clone = new() {
                Domain = sampleDomain,
                Label = source.Label,
                CellIndex = source.CellIndex,
                Position = source.Position,
                AppliedMotionCmPerYear = source.AppliedMotionCmPerYear,
                DiagnosticMessage = source.DiagnosticMessage
            };

            foreach (DirectAppliedMotionContribution contribution in source.Contributions) {
                clone.Contributions.Add(CloneContribution(contribution));
            }

            return clone;
        }

        private static DirectAppliedMotionContribution CloneContribution(DirectAppliedMotionContribution source) {
            if (source == null) {
                return null;
            }

            return new DirectAppliedMotionContribution {
                Source = source.Source,
                AppliedMotionCmPerYear = source.AppliedMotionCmPerYear,
                Status = source.Status,
                InfluenceWeight = source.InfluenceWeight,
                DiagnosticMessage = source.DiagnosticMessage
            };
        }

        private static HashSet<int> BuildHaloCellSet(AppliedMotionTargetContext targetContext, double haloWidthKm) {
            HashSet<int> haloCells = new();
            if (targetContext?.TargetCells?.Dual == null) {
                return haloCells;
            }

            double haloRadians = haloWidthKm / Earth.RadiusKm;
            IReadOnlyList<int> boundaryCells = targetContext.BoundaryCellIndices ?? Array.Empty<int>();
            if (boundaryCells.Count == 0) {
                return haloCells;
            }

            Dual dual = targetContext.TargetCells.Dual;
            for (int cellIndex = 0; cellIndex < dual.Cells.Length; cellIndex++) {
                if (targetContext.TargetCells.Set.Contains(cellIndex)) {
                    continue;
                }

                Double3 cellCentre = dual.Cells[cellIndex].Centre;
                if (IsWithinHaloDistance(cellCentre, boundaryCells, dual, haloRadians)) {
                    haloCells.Add(cellIndex);
                }
            }

            return haloCells;
        }

        private static bool IsWithinHaloDistance(
            Double3 cellCentre,
            IEnumerable<int> boundaryCells,
            Dual dual,
            double maxDistanceRadians) {
            foreach (int boundaryCellIndex in boundaryCells) {
                Double3 boundaryCentre = dual.Cells[boundaryCellIndex].Centre;
                double dot = Double3.Dot(cellCentre, boundaryCentre);
                double angularDistance = Math.Acos(Math.Clamp(dot, -1d, 1d));
                if (angularDistance <= maxDistanceRadians) {
                    return true;
                }
            }

            return false;
        }

        private static string BuildSourceSummaryDiagnostic(
            AppliedMotionSourceHandle source,
            string diagnosticMessage = null,
            AppliedMotionContributionStatus? status = null) {
            string detail = diagnosticMessage;
            if (status.HasValue &&
                string.Equals(detail, GetDefaultSourceStatusDetail(status.Value), StringComparison.Ordinal)) {
                detail = null;
            }

            if (string.IsNullOrWhiteSpace(source?.Provenance)) {
                return string.IsNullOrWhiteSpace(detail) ? null : detail;
            }

            if (string.IsNullOrWhiteSpace(detail)) {
                return source.Provenance;
            }

            return string.Format("{0} {1}", detail, source.Provenance);
        }

        private static string GetDefaultSourceStatusDetail(AppliedMotionContributionStatus status) {
            return status switch {
                AppliedMotionContributionStatus.FilteredOut =>
                    "Active at the sampled time, but contributes no non-zero direct motion inside the sampled cells.",
                AppliedMotionContributionStatus.OutsideInfluence =>
                    "Outside the sampled influence region for this target.",
                AppliedMotionContributionStatus.InactiveAtTime =>
                    "Inactive at the sampled time.",
                AppliedMotionContributionStatus.MissingSourceData =>
                    "Source data was missing, so this target could not be evaluated against that direct forcing input.",
                AppliedMotionContributionStatus.UnsupportedSourceKind =>
                    "Source kind is not yet supported by the direct forcing evaluator.",
                _ => null
            };
        }
    }

    public sealed partial class DirectAppliedMotionService {
        private void AppendRelevantSubductionSources(
            List<AppliedMotionSourceHandle> sources,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context) {
            if (sources == null || targetContext?.TargetFeature == null) {
                return;
            }

            int resolution = context?.Resolution ?? 0;
            if (resolution <= 0) {
                return;
            }

            FeaturesManager manager = context?.ResolveFeaturesManager() ?? FeaturesManager.Instance;
            if (manager == null) {
                return;
            }

            Dual dual = Builder.GetOrBuild(resolution);
            HashSet<string> discoveredSourceIds = new();
            foreach (AppliedMotionSourceHandle source in sources) {
                if (!string.IsNullOrEmpty(source?.SourceId)) {
                    discoveredSourceIds.Add(source.SourceId);
                }
            }

            foreach (Feature feature in manager.GetFeaturesByType(FeatureType.SubductionZone)) {
                if (feature?.EdgeData is not SubductionZoneData data || !discoveredSourceIds.Add(feature.ID)) {
                    continue;
                }

                SubductionZoneResolvedContext resolvedContext = _subductionContextResolver.Resolve(data, resolution);
                if (!TryBuildSubductionDiscoveryProvenance(
                        data,
                        resolvedContext,
                        targetContext,
                        context,
                        dual,
                        out string provenance)) {
                    continue;
                }

                sources.Add(new AppliedMotionSourceHandle(
                    feature.ID,
                    feature.Type,
                    AppliedMotionSourceKind.SubductionZone,
                    feature,
                    label: BuildSubductionLabel(feature),
                    provenance: provenance,
                    resolvedSubductionContext: resolvedContext));
            }
        }

        private static void AppendPlanetDriverSources(
            ICollection<AppliedMotionSourceHandle> sources,
            ISet<string> discoveredSourceIds,
            Feature feature) {
            if (sources == null || discoveredSourceIds == null || feature == null) {
                return;
            }

            if (feature.HasDriverData &&
                !string.IsNullOrEmpty(feature.ID) &&
                discoveredSourceIds.Add(feature.ID)) {
                sources.Add(new AppliedMotionSourceHandle(
                    feature.ID,
                    feature.Type,
                    AppliedMotionSourceKind.HierarchyDriver,
                    feature,
                    label: BuildDriverLabel(feature),
                    provenance: "Included because this whole-planet direct seed field uses all authored hierarchy drivers as source candidates before transmission."));
            }

            if (feature.Children == null) {
                return;
            }

            foreach (Feature child in feature.Children) {
                AppendPlanetDriverSources(sources, discoveredSourceIds, child);
            }
        }

        private static bool DoesDriverAffect(Feature driver, Feature target, Feature root) {
            if (driver == target || driver == null || target == null || !driver.HasDriverData) {
                return false;
            }

            ForcePropagationDirection direction = driver.DriverData.PropagationDirection;
            if (direction == ForcePropagationDirection.None) {
                return false;
            }

            if (direction.HasFlag(ForcePropagationDirection.Sideways) && AreSiblings(driver, target)) {
                return true;
            }

            if (direction.HasFlag(ForcePropagationDirection.Upwards) && IsAncestor(target, driver, root)) {
                return true;
            }

            if (direction.HasFlag(ForcePropagationDirection.Downwards) &&
                IsAffectedByDownwardsPropagation(driver, target, root)) {
                return true;
            }

            return false;
        }

        private static bool AreSiblings(Feature left, Feature right) {
            if (left == null || right == null) {
                return false;
            }

            if (string.IsNullOrEmpty(left.ParentID) && string.IsNullOrEmpty(right.ParentID)) {
                return true;
            }

            return left.ParentID == right.ParentID;
        }

        private static bool IsAncestor(Feature potentialAncestor, Feature feature, Feature root) {
            Feature current = FindParent(feature, root);
            while (current != null) {
                if (current.ID == potentialAncestor.ID) {
                    return true;
                }

                current = FindParent(current, root);
            }

            return false;
        }

        private static bool IsAffectedByDownwardsPropagation(Feature driver, Feature target, Feature root) {
            Feature driverParent = FindParent(driver, root);
            if (driverParent == null) {
                return false;
            }

            foreach (Feature sibling in driverParent.Children) {
                if (sibling.ID == driver.ID) {
                    continue;
                }

                if (sibling.ID == target.ID || IsDescendantOf(target, sibling)) {
                    return true;
                }
            }

            return false;
        }

        private static bool IsDescendantOf(Feature target, Feature ancestor) {
            if (ancestor?.Children == null) {
                return false;
            }

            foreach (Feature child in ancestor.Children) {
                if (child.ID == target.ID || IsDescendantOf(target, child)) {
                    return true;
                }
            }

            return false;
        }

        private static Feature FindParent(Feature feature, Feature root) {
            if (feature == null || root == null || string.IsNullOrEmpty(feature.ParentID)) {
                return null;
            }

            return FindFeatureById(root, feature.ParentID);
        }

        private static Feature FindFeatureById(Feature root, string id) {
            if (root == null) {
                return null;
            }

            if (root.ID == id) {
                return root;
            }

            if (root.Children == null) {
                return null;
            }

            foreach (Feature child in root.Children) {
                Feature match = FindFeatureById(child, id);
                if (match != null) {
                    return match;
                }
            }

            return null;
        }

        private static string BuildDriverLabel(Feature driver) {
            string typeLabel = driver.Type switch {
                FeatureType.RotationalAxisDriver => "Rotational axis driver",
                FeatureType.PointVelocityDriver => "Point velocity driver",
                FeatureType.TrenchVelocityDriver => "Trench velocity driver",
                _ => driver.Type.ToString()
            };

            return string.Format("{0} [{1}]", typeLabel, BuildShortId(driver.ID));
        }

        private static string BuildSubductionLabel(Feature feature) {
            return string.Format("Subduction zone [{0}]", BuildShortId(feature?.ID));
        }

        private static string BuildShortId(string id) {
            if (string.IsNullOrEmpty(id) || id.Length <= 8) {
                return id;
            }

            return id.Substring(0, 8);
        }

        internal static DirectAppliedMotionContribution CreateContribution(
            AppliedMotionSourceHandle source,
            Double3 appliedMotion,
            Double3 normalizedPosition) {
            Double3 tangentAppliedMotion =
                appliedMotion - normalizedPosition * Double3.Dot(appliedMotion, normalizedPosition);
            return new DirectAppliedMotionContribution {
                Source = source,
                AppliedMotionCmPerYear = tangentAppliedMotion,
                Status = tangentAppliedMotion.sqrMagnitude > Double3.kEpsilon
                    ? AppliedMotionContributionStatus.Contributed
                    : AppliedMotionContributionStatus.OutsideInfluence
            };
        }

        internal static DirectAppliedMotionContribution CreateOutsideInfluenceContribution(
            AppliedMotionSourceHandle source,
            string diagnosticMessage) {
            return new DirectAppliedMotionContribution {
                Source = source,
                Status = AppliedMotionContributionStatus.OutsideInfluence,
                DiagnosticMessage = diagnosticMessage
            };
        }

        internal static DirectAppliedMotionContribution CreateUnsupportedContribution(
            AppliedMotionSourceHandle source,
            string diagnosticMessage) {
            return new DirectAppliedMotionContribution {
                Source = source,
                Status = AppliedMotionContributionStatus.UnsupportedSourceKind,
                DiagnosticMessage = diagnosticMessage
            };
        }

        private static bool TryBuildSubductionDiscoveryProvenance(
            SubductionZoneData data,
            SubductionZoneResolvedContext resolvedContext,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context,
            Dual dual,
            out string provenance) {
            provenance = null;

            if (data == null || targetContext == null || dual == null) {
                return false;
            }

            ICollection<int> supportCells = targetContext.ResolveSupportCells()?.Set;
            IReadOnlyList<int> supportBoundaryCells = targetContext.ResolveSupportBoundaryCellIndices();
            IReadOnlyList<Double3> trenchPoints = resolvedContext?.TrenchPolylinePoints;
            if ((trenchPoints == null || trenchPoints.Count == 0) &&
                (resolvedContext?.TrenchCellIndices == null || resolvedContext.TrenchCellIndices.Count == 0)) {
                return false;
            }

            int overlapCount = CountOverlap(resolvedContext?.TrenchCellIndices, supportCells);
            if (overlapCount > 0) {
                provenance = string.Format(
                    "Included because the resolved trench intersects the support feature footprint at this resolution ({0} overlapping trench cells). {1}",
                    overlapCount,
                    BuildResolvedSubductionContextSummary(resolvedContext));
                return true;
            }

            double supportWidthKm = Math.Max(0d, context?.SupportWidthKm ?? 0d);
            if (supportWidthKm <= 0d) {
                return false;
            }

            IEnumerable<int> distanceProbeCells;
            string distanceLabel;
            if (supportBoundaryCells != null && supportBoundaryCells.Count > 0) {
                distanceProbeCells = supportBoundaryCells;
                distanceLabel = "support boundary";
            } else if (supportCells != null && supportCells.Count > 0) {
                distanceProbeCells = supportCells;
                distanceLabel = "support footprint";
            } else {
                return false;
            }

            if (!TryMeasureClosestTrenchDistanceKm(data, trenchPoints, distanceProbeCells, dual, out double closestDistanceKm) ||
                closestDistanceKm > supportWidthKm) {
                return false;
            }

            provenance = string.Format(
                "Included because the resolved trench lies within the {0:F0} km support region (closest approach to the {1} is ~{2:F0} km). {3}",
                supportWidthKm,
                distanceLabel,
                closestDistanceKm,
                BuildResolvedSubductionContextSummary(resolvedContext));
            return true;
        }

        private static int CountOverlap(
            IReadOnlyList<int> trenchCellIndices,
            ICollection<int> supportCells) {
            if (trenchCellIndices == null || trenchCellIndices.Count == 0 || supportCells == null || supportCells.Count == 0) {
                return 0;
            }

            int overlapCount = 0;
            foreach (int trenchCellIndex in trenchCellIndices) {
                if (supportCells.Contains(trenchCellIndex)) {
                    overlapCount++;
                }
            }

            return overlapCount;
        }

        private static bool TryMeasureClosestTrenchDistanceKm(
            SubductionZoneData data,
            IReadOnlyList<Double3> trenchPoints,
            IEnumerable<int> supportCellIndices,
            Dual dual,
            out double closestDistanceKm) {
            closestDistanceKm = double.PositiveInfinity;
            if (data == null || trenchPoints == null || trenchPoints.Count == 0 || supportCellIndices == null || dual == null) {
                return false;
            }

            bool foundCandidate = false;
            foreach (int supportCellIndex in supportCellIndices) {
                if (supportCellIndex < 0 || supportCellIndex >= dual.Cells.Length) {
                    continue;
                }

                Double3 supportCentre = dual.Cells[supportCellIndex].Centre;
                Double3 closestPoint = GetClosestPointOnTrench(data, trenchPoints, supportCentre);
                double angularDistance = Math.Acos(Math.Clamp(Double3.Dot(supportCentre, closestPoint), -1d, 1d));
                closestDistanceKm = Math.Min(closestDistanceKm, angularDistance * Earth.RadiusKm);
                foundCandidate = true;
            }

            return foundCandidate && !double.IsInfinity(closestDistanceKm);
        }

        private static string BuildResolvedSubductionContextSummary(SubductionZoneResolvedContext resolvedContext) {
            if (resolvedContext == null) {
                return "Resolved trench-side geology is unavailable for this source.";
            }

            string basis = string.IsNullOrWhiteSpace(resolvedContext.InferenceBasis)
                ? "No trench-side inference basis was available."
                : resolvedContext.InferenceBasis;

            return resolvedContext.BoundaryRegime switch {
                SubductionZoneBoundaryRegime.Subduction when resolvedContext.DowngoingSide.HasValue &&
                    resolvedContext.OverridingSide.HasValue =>
                    string.Format(
                        "Resolved trench-side geology identifies the {0} side as downgoing and the {1} side as overriding. {2}",
                        resolvedContext.DowngoingSide.Value.ToString().ToLowerInvariant(),
                        resolvedContext.OverridingSide.Value.ToString().ToLowerInvariant(),
                        basis),
                SubductionZoneBoundaryRegime.CollisionLike =>
                    string.Format("Resolved trench-side geology is collision-like. {0}", basis),
                _ =>
                    string.Format("Resolved trench-side geology remains ambiguous. {0}", basis)
            };
        }

        private static Double3 GetClosestPointOnTrench(
            SubductionZoneData data,
            IReadOnlyList<Double3> trenchPoints,
            Double3 position) {
            if (trenchPoints == null || trenchPoints.Count == 0) {
                return Double3.forward;
            }

            if (trenchPoints.Count == 1) {
                return trenchPoints[0];
            }

            Double3 pos = position.normalized;
            Double3 closest = trenchPoints[0];
            double closestDistanceSquared = double.MaxValue;
            int segmentCount = data.Closed ? trenchPoints.Count : Math.Max(0, trenchPoints.Count - 1);

            for (int index = 0; index < segmentCount; index++) {
                Double3 segStart = trenchPoints[index];
                Double3 segEnd = trenchPoints[(index + 1) % trenchPoints.Count];
                Double3 candidate = GetClosestPointOnSegment(pos, segStart, segEnd);
                double distanceSquared = (candidate - pos).sqrMagnitude;
                if (distanceSquared < closestDistanceSquared) {
                    closestDistanceSquared = distanceSquared;
                    closest = candidate;
                }
            }

            return closest;
        }

        private static Double3 GetClosestPointOnSegment(Double3 position, Double3 segStart, Double3 segEnd) {
            Double3 arcNormal = Double3.Cross(segStart, segEnd);
            if (arcNormal.sqrMagnitude < Double3.kEpsilon) {
                return segStart;
            }

            arcNormal = arcNormal.normalized;
            Double3 projected = position - arcNormal * Double3.Dot(position, arcNormal);
            if (projected.sqrMagnitude < Double3.kEpsilon) {
                return segStart;
            }

            projected = projected.normalized;
            Double3 startToEnd = Double3.Cross(arcNormal, segStart);
            double dotStart = Double3.Dot(projected, segStart);
            double dotTangent = Double3.Dot(projected, startToEnd);
            double angleToProjected = Math.Atan2(dotTangent, dotStart);
            double arcAngle = Math.Acos(Math.Clamp(Double3.Dot(segStart, segEnd), -1d, 1d));

            if (angleToProjected < 0d) {
                return segStart;
            }

            if (angleToProjected > arcAngle) {
                return segEnd;
            }

            return projected;
        }
    }

    internal static class AppliedMotionTargetResolver {
        public static Feature ResolveHierarchyRoot(Feature targetFeature) {
            if (targetFeature == null) {
                return null;
            }

            FeaturesManager manager = FeaturesManager.Instance;
            if (manager == null) {
                return targetFeature;
            }

            Feature current = targetFeature;
            Feature parent = manager.GetParent(current);
            while (parent != null) {
                current = parent;
                parent = manager.GetParent(current);
            }

            return current;
        }

        public static Feature ResolvePropagationFeature(Feature targetFeature) {
            if (targetFeature == null) {
                return null;
            }

            FeaturesManager manager = FeaturesManager.Instance;
            Feature enclosingContainer = ResolveNearestEnclosingContainer(targetFeature, manager);
            if (enclosingContainer?.IsContainer == true) {
                return enclosingContainer;
            }

            Feature hierarchyRoot = ResolveHierarchyRoot(targetFeature);
            if (hierarchyRoot?.IsContainer == true) {
                return hierarchyRoot;
            }

            return targetFeature;
        }

        private static Feature ResolveNearestEnclosingContainer(Feature targetFeature, FeaturesManager manager) {
            if (targetFeature == null) {
                return null;
            }

            if (targetFeature.IsContainer) {
                return targetFeature;
            }

            Feature current = targetFeature;
            while (current != null && !string.IsNullOrEmpty(current.ParentID) && manager != null) {
                Feature parent = manager.FindFeatureById(current.ParentID);
                if (parent == null) {
                    break;
                }

                if (parent.IsContainer) {
                    return parent;
                }

                current = parent;
            }

            return null;
        }
    }

    internal readonly struct AppliedMotionSubductionResponse {
        public AppliedMotionSubductionResponse(
            Double3 appliedMotionCmPerYear,
            double falloffWeight,
            SubductionZoneTrenchSide trenchSide,
            SubductionZoneResolvedRole responseRole,
            bool usedResolvedRole,
            string diagnosticMessage) {
            AppliedMotionCmPerYear = appliedMotionCmPerYear;
            FalloffWeight = falloffWeight;
            TrenchSide = trenchSide;
            ResponseRole = responseRole;
            UsedResolvedRole = usedResolvedRole;
            DiagnosticMessage = diagnosticMessage;
        }

        public Double3 AppliedMotionCmPerYear { get; }

        public double FalloffWeight { get; }

        public SubductionZoneTrenchSide TrenchSide { get; }

        public SubductionZoneResolvedRole ResponseRole { get; }

        public bool UsedResolvedRole { get; }

        public string DiagnosticMessage { get; }
    }

    internal readonly struct PreparedSubductionTrenchSegment {
        public PreparedSubductionTrenchSegment(int index, Double3 start, Double3 end) {
            Index = index;
            Start = start.normalized;
            End = end.normalized;
            ArcNormal = Double3.Cross(Start, End);
            HasArc = ArcNormal.sqrMagnitude > Double3.kEpsilon;
            ArcNormal = HasArc ? ArcNormal.normalized : Double3.zero;
            ArcAngleRadians = HasArc
                ? Math.Acos(Math.Clamp(Double3.Dot(Start, End), -1d, 1d))
                : 0d;
        }

        public int Index { get; }

        public Double3 Start { get; }

        public Double3 End { get; }

        public Double3 ArcNormal { get; }

        public double ArcAngleRadians { get; }

        public bool HasArc { get; }
    }

    internal readonly struct PreparedSubductionNearestFrame {
        public PreparedSubductionNearestFrame(
            Double3 closestPoint,
            Double3 trenchTangent,
            Double3 trenchNormal,
            int segmentIndex,
            double angularDistanceRadians,
            SubductionZoneTrenchSide trenchSide,
            double falloffWeight) {
            ClosestPoint = closestPoint.normalized;
            TrenchTangent = trenchTangent;
            TrenchNormal = trenchNormal;
            SegmentIndex = segmentIndex;
            AngularDistanceRadians = angularDistanceRadians;
            TrenchSide = trenchSide;
            FalloffWeight = falloffWeight;
        }

        public Double3 ClosestPoint { get; }

        public Double3 TrenchTangent { get; }

        public Double3 TrenchNormal { get; }

        public int SegmentIndex { get; }

        public double AngularDistanceRadians { get; }

        public SubductionZoneTrenchSide TrenchSide { get; }

        public double FalloffWeight { get; }
    }

    internal sealed class PreparedSubductionSource {
        private PreparedSubductionSource(
            string sourceId,
            int resolution,
            SubductionZoneData effectiveData,
            List<Double3> trenchPolylinePoints,
            SubductionZoneResolvedContext resolvedContext,
            List<PreparedSubductionTrenchSegment> segments,
            string fingerprint) {
            SourceId = sourceId;
            Resolution = resolution;
            EffectiveData = effectiveData;
            TrenchPolylinePoints = trenchPolylinePoints ?? new List<Double3>();
            ResolvedContext = resolvedContext;
            Segments = segments ?? new List<PreparedSubductionTrenchSegment>();
            Fingerprint = fingerprint ?? string.Empty;
        }

        public string SourceId { get; }

        public int Resolution { get; }

        public SubductionZoneData EffectiveData { get; }

        public List<Double3> TrenchPolylinePoints { get; }

        public SubductionZoneResolvedContext ResolvedContext { get; }

        public List<PreparedSubductionTrenchSegment> Segments { get; }

        public string Fingerprint { get; }

        public bool HasUsableGeometry =>
            EffectiveData != null &&
            TrenchPolylinePoints.Count >= 2 &&
            Segments.Count > 0;

        public bool TryEvaluateNearestFrame(
            Double3 position,
            out PreparedSubductionNearestFrame frame) {
            frame = default;
            if (!HasUsableGeometry) {
                return false;
            }

            Double3 pos = position.normalized;
            PreparedSubductionTrenchSegment closestSegment = Segments[0];
            Double3 closestPoint = closestSegment.Start;
            double closestDistanceSquared = double.MaxValue;

            for (int index = 0; index < Segments.Count; index++) {
                PreparedSubductionTrenchSegment segment = Segments[index];
                Double3 candidate = GetClosestPointOnSegment(pos, segment);
                double distanceSquared = (candidate - pos).sqrMagnitude;
                if (distanceSquared < closestDistanceSquared) {
                    closestDistanceSquared = distanceSquared;
                    closestPoint = candidate;
                    closestSegment = segment;
                }
            }

            Double3 trenchTangent = BuildTangentAtClosestPoint(closestPoint, closestSegment.End);
            Double3 trenchNormal = Double3.Cross(closestPoint, trenchTangent);
            trenchNormal = trenchNormal.sqrMagnitude > Double3.kEpsilon
                ? trenchNormal.normalized
                : BuildTangentAtClosestPoint(closestPoint, trenchTangent);

            Double3 projectedSample = Rotation.ProjectOntoTangent(pos, closestPoint);
            double sideSign = Double3.Dot(projectedSample, trenchNormal);
            SubductionZoneTrenchSide trenchSide = sideSign >= 0d
                ? SubductionZoneTrenchSide.Left
                : SubductionZoneTrenchSide.Right;

            double angularDistanceRadians = Math.Acos(Math.Clamp(
                Double3.Dot(pos, closestPoint),
                -1d,
                1d));
            double falloffWeight = angularDistanceRadians > EffectiveData.MaxInfluence
                ? 0d
                : Math.Exp(-(angularDistanceRadians * angularDistanceRadians) /
                    ((EffectiveData.InfluenceWidth + Double3.kEpsilon) *
                        (EffectiveData.InfluenceWidth + Double3.kEpsilon)));

            frame = new PreparedSubductionNearestFrame(
                closestPoint,
                trenchTangent,
                trenchNormal,
                closestSegment.Index,
                angularDistanceRadians,
                trenchSide,
                falloffWeight);
            return true;
        }

        public static PreparedSubductionSource Create(
            AppliedMotionSourceHandle source,
            AppliedMotionSamplingContext samplingContext) {
            SubductionZoneData authoredData = source?.SourceFeature?.EdgeData as SubductionZoneData;
            int resolution = samplingContext?.Resolution ?? 0;
            SubductionZoneData effectiveData = ResolveEffectiveSubductionZoneData(
                source,
                samplingContext,
                authoredData);
            List<Double3> trenchPoints = ResolveTrenchPolylinePoints(
                effectiveData,
                resolution,
                source?.ResolvedSubductionContext);
            List<PreparedSubductionTrenchSegment> segments = BuildSegments(effectiveData, trenchPoints);

            return new PreparedSubductionSource(
                source?.SourceId,
                resolution,
                effectiveData,
                trenchPoints,
                source?.ResolvedSubductionContext,
                segments,
                BuildFingerprint(source, samplingContext, authoredData));
        }

        public static PreparedSubductionSource CreateForOneOff(
            SubductionZoneData data,
            int resolution,
            SubductionZoneResolvedContext resolvedContext = null) {
            List<Double3> trenchPoints = ResolveTrenchPolylinePoints(data, resolution, resolvedContext);
            List<PreparedSubductionTrenchSegment> segments = BuildSegments(data, trenchPoints);
            return new PreparedSubductionSource(
                null,
                resolution,
                data,
                trenchPoints,
                resolvedContext,
                segments,
                string.Empty);
        }

        public static string BuildFingerprint(
            AppliedMotionSourceHandle source,
            AppliedMotionSamplingContext samplingContext,
            SubductionZoneData authoredData) {
            HashCode hash = new();
            hash.Add(source?.SourceId, StringComparer.Ordinal);
            hash.Add(source != null ? source.SourceFeatureType : default);
            hash.Add(samplingContext?.Resolution ?? 0);
            hash.Add(samplingContext?.GetSubductionConvergenceRateOverrideHash() ?? 0);
            AddSubductionData(hash, authoredData);

            SubductionZoneResolvedContext resolvedContext = source?.ResolvedSubductionContext;
            hash.Add(resolvedContext?.Resolution ?? 0);
            hash.Add((int)(resolvedContext?.BoundaryRegime ?? SubductionZoneBoundaryRegime.Ambiguous));
            hash.Add((int)(resolvedContext?.InferenceBasisKind ?? SubductionZoneInferenceBasisKind.None));
            hash.Add((int)(resolvedContext?.DowngoingSide ?? SubductionZoneTrenchSide.Left));
            hash.Add((int)(resolvedContext?.OverridingSide ?? SubductionZoneTrenchSide.Left));
            hash.Add(resolvedContext?.TrenchPolylinePoints?.Count ?? 0);

            return string.Format(
                "{0}|r{1}|{2:X8}",
                source?.SourceId ?? "subduction",
                samplingContext?.Resolution ?? 0,
                hash.ToHashCode());
        }

        private static List<Double3> ResolveTrenchPolylinePoints(
            SubductionZoneData data,
            int resolution,
            SubductionZoneResolvedContext resolvedContext) {
            if (data == null) {
                return new List<Double3>();
            }

            if (resolvedContext?.Resolution == resolution &&
                resolvedContext.TrenchPolylinePoints.Count >= 2) {
                return CopyNormalized(resolvedContext.TrenchPolylinePoints);
            }

            if ((!data.IsAnchorMode && !data.HasControlPoints) ||
                data.GetPolylinePoints().Count < 2 ||
                resolution <= 0) {
                return CopyNormalized(data.GetEffectivePoints());
            }

            List<Double3> renderedPoints = AppliedMotionSubductionMath.BuildRenderedAnchorPolylinePoints(data, resolution);
            return renderedPoints.Count >= 2
                ? CopyNormalized(renderedPoints)
                : CopyNormalized(data.GetEffectivePoints());
        }

        private static List<PreparedSubductionTrenchSegment> BuildSegments(
            SubductionZoneData data,
            IReadOnlyList<Double3> trenchPoints) {
            List<PreparedSubductionTrenchSegment> segments = new();
            if (data == null || trenchPoints == null || trenchPoints.Count < 2) {
                return segments;
            }

            int segmentCount = data.Closed
                ? trenchPoints.Count
                : Math.Max(0, trenchPoints.Count - 1);
            for (int index = 0; index < segmentCount; index++) {
                segments.Add(new PreparedSubductionTrenchSegment(
                    index,
                    trenchPoints[index],
                    trenchPoints[(index + 1) % trenchPoints.Count]));
            }

            return segments;
        }

        private static Double3 GetClosestPointOnSegment(
            Double3 position,
            PreparedSubductionTrenchSegment segment) {
            if (!segment.HasArc) {
                return segment.Start;
            }

            Double3 projected = position - segment.ArcNormal * Double3.Dot(position, segment.ArcNormal);
            if (projected.sqrMagnitude < Double3.kEpsilon) {
                return segment.Start;
            }

            projected = projected.normalized;
            Double3 startToEnd = Double3.Cross(segment.ArcNormal, segment.Start);
            double dotStart = Double3.Dot(projected, segment.Start);
            double dotTangent = Double3.Dot(projected, startToEnd);
            double angleToProjected = Math.Atan2(dotTangent, dotStart);

            if (angleToProjected < 0d) {
                return segment.Start;
            }

            if (angleToProjected > segment.ArcAngleRadians) {
                return segment.End;
            }

            return projected;
        }

        private static Double3 BuildTangentAtClosestPoint(Double3 closestPoint, Double3 segmentEnd) {
            Double3 tangent = Rotation.ProjectOntoTangent(segmentEnd, closestPoint);
            if (tangent.sqrMagnitude > Double3.kEpsilon) {
                return tangent.normalized;
            }

            Double3 fallbackAxis = Math.Abs(Double3.Dot(closestPoint.normalized, Double3.up)) < 0.99d
                ? Double3.up
                : Double3.right;
            tangent = Double3.Cross(closestPoint, fallbackAxis);
            return tangent.sqrMagnitude > Double3.kEpsilon
                ? tangent.normalized
                : Double3.forward;
        }

        private static List<Double3> CopyNormalized(IReadOnlyList<Double3> points) {
            List<Double3> copied = new(points?.Count ?? 0);
            if (points == null) {
                return copied;
            }

            for (int index = 0; index < points.Count; index++) {
                copied.Add(points[index].normalized);
            }

            return copied;
        }

        private static void AddSubductionData(HashCode hash, SubductionZoneData data) {
            if (data == null) {
                hash.Add(0);
                return;
            }

            hash.Add(1);
            hash.Add(data.Closed);
            hash.Add(data.AnchorFeatureID, StringComparer.Ordinal);
            AddDouble(hash, data.AnchorMarginKm);
            hash.Add((int)data.GetContourMode());
            hash.Add(data.UseStartAppendage);
            AddDouble3(hash, data.StartAppendagePoint);
            hash.Add(data.UseEndAppendage);
            AddDouble3(hash, data.EndAppendagePoint);
            hash.Add(data.IsLeftSideSubducting);
            AddDouble(hash, data.ConvergenceRate);
            AddDouble(hash, data.RollbackRate);
            AddDouble(hash, data.TrenchParallelRate);
            AddDouble(hash, data.OverridingCompressionCoupling);
            AddDouble(hash, data.InfluenceWidth);
            AddDouble(hash, data.MaxInfluence);

            IReadOnlyList<EdgePolylinePoint> points = data.GetPolylinePoints();
            hash.Add(points.Count);
            for (int index = 0; index < points.Count; index++) {
                EdgePolylinePoint point = points[index];
                hash.Add((int)point.Kind);
                hash.Add(point.AnchorCellIndex);
                hash.Add(point.UseLocalMargin);
                AddDouble(hash, point.LocalMarginKm);
                AddDouble3(hash, point.CellCentre);
            }
        }

        private static void AddDouble(HashCode hash, double value) {
            hash.Add(BitConverter.DoubleToInt64Bits(value));
        }

        private static void AddDouble3(HashCode hash, Double3 value) {
            AddDouble(hash, value.x);
            AddDouble(hash, value.y);
            AddDouble(hash, value.z);
        }

        private static SubductionZoneData ResolveEffectiveSubductionZoneData(
            AppliedMotionSourceHandle source,
            AppliedMotionSamplingContext samplingContext,
            SubductionZoneData authoredData) {
            if (authoredData == null ||
                samplingContext == null ||
                !samplingContext.TryGetSubductionConvergenceRateOverride(
                    source?.SourceId,
                    out double configuredConvergenceRateCmPerYear) ||
                Math.Abs(configuredConvergenceRateCmPerYear - authoredData.ConvergenceRate) <= Double3.kEpsilon) {
                return authoredData;
            }

            return CloneSubductionZoneDataWithConvergenceRate(
                authoredData,
                Math.Max(0d, configuredConvergenceRateCmPerYear));
        }

        private static SubductionZoneData CloneSubductionZoneDataWithConvergenceRate(
            SubductionZoneData sourceData,
            double convergenceRateCmPerYear) {
            if (sourceData == null) {
                return null;
            }

            List<EdgePolylinePoint> clonedPolylinePoints = new();
            IReadOnlyList<EdgePolylinePoint> sourcePolylinePoints = sourceData.GetPolylinePoints();
            for (int index = 0; index < sourcePolylinePoints.Count; index++) {
                EdgePolylinePoint point = sourcePolylinePoints[index];
                clonedPolylinePoints.Add(new EdgePolylinePoint(point.CellCentre, point.Kind, point.AnchorCellIndex) {
                    UseLocalMargin = point.UseLocalMargin,
                    LocalMarginKm = point.LocalMarginKm
                });
            }

            return new SubductionZoneData {
                PolylinePoints = clonedPolylinePoints,
                Points = sourceData.Points != null ? new List<Double3>(sourceData.Points) : new List<Double3>(),
                Closed = sourceData.Closed,
                IsPreviewVisible = sourceData.IsPreviewVisible,
                AnchorFeatureID = sourceData.AnchorFeatureID,
                AnchorMarginKm = sourceData.AnchorMarginKm,
                AnchorCellIndices = sourceData.AnchorCellIndices != null
                    ? new List<int>(sourceData.AnchorCellIndices)
                    : new List<int>(),
                AnchorResolution = sourceData.AnchorResolution,
                AnchorContour = sourceData.ContourMode,
                ContourMode = sourceData.ContourMode,
                UseStartAppendage = sourceData.UseStartAppendage,
                StartAppendagePoint = sourceData.StartAppendagePoint,
                UseEndAppendage = sourceData.UseEndAppendage,
                EndAppendagePoint = sourceData.EndAppendagePoint,
                IsLeftSideSubducting = sourceData.IsLeftSideSubducting,
                ConvergenceRate = Math.Max(0d, convergenceRateCmPerYear),
                RollbackRate = sourceData.RollbackRate,
                TrenchParallelRate = sourceData.TrenchParallelRate,
                OverridingCompressionCoupling = sourceData.OverridingCompressionCoupling,
                InfluenceWidth = sourceData.InfluenceWidth,
                MaxInfluence = sourceData.MaxInfluence
            };
        }
    }

    internal static class AppliedMotionSubductionMath {
        public static Double3 GetVelocityAtPoint(
            SubductionZoneData data,
            Double3 position,
            int resolution,
            SubductionZoneResolvedContext resolvedContext = null) {
            return EvaluateResponseAtPoint(data, position, resolution, resolvedContext).AppliedMotionCmPerYear;
        }

        public static AppliedMotionSubductionResponse EvaluateResponseAtPoint(
            SubductionZoneData data,
            Double3 position,
            int resolution,
            SubductionZoneResolvedContext resolvedContext = null) {
            if (data == null) {
                return new AppliedMotionSubductionResponse(
                    Double3.zero,
                    0d,
                    SubductionZoneTrenchSide.Left,
                    SubductionZoneResolvedRole.Ambiguous,
                    false,
                    "Subduction source data is unavailable.");
            }

            return EvaluateResponseAtPoint(
                PreparedSubductionSource.CreateForOneOff(data, resolution, resolvedContext),
                position);
        }

        internal static AppliedMotionSubductionResponse EvaluateResponseAtPoint(
            PreparedSubductionSource preparedSource,
            Double3 position) {
            if (preparedSource == null || preparedSource.EffectiveData == null) {
                return new AppliedMotionSubductionResponse(
                    Double3.zero,
                    0d,
                    SubductionZoneTrenchSide.Left,
                    SubductionZoneResolvedRole.Ambiguous,
                    false,
                    "Subduction source data is unavailable.");
            }

            if (!preparedSource.HasUsableGeometry) {
                return new AppliedMotionSubductionResponse(
                    Double3.zero,
                    0d,
                    SubductionZoneTrenchSide.Left,
                    SubductionZoneResolvedRole.Ambiguous,
                    false,
                    "Subduction trench geometry is insufficient for role-aware evaluation.");
            }

            if (!preparedSource.TryEvaluateNearestFrame(position, out PreparedSubductionNearestFrame nearestFrame)) {
                return new AppliedMotionSubductionResponse(
                    Double3.zero,
                    0d,
                    SubductionZoneTrenchSide.Left,
                    SubductionZoneResolvedRole.Ambiguous,
                    false,
                    "Subduction trench geometry is insufficient for role-aware evaluation.");
            }

            return EvaluateResponseAtPoint(
                preparedSource.EffectiveData,
                position,
                preparedSource.ResolvedContext,
                nearestFrame);
        }

        public static double GetFalloffWeightAtPoint(SubductionZoneData data, Double3 position, int resolution) {
            if (data == null) {
                return 0d;
            }

            PreparedSubductionSource preparedSource =
                PreparedSubductionSource.CreateForOneOff(data, resolution);
            return preparedSource.TryEvaluateNearestFrame(position, out PreparedSubductionNearestFrame nearestFrame)
                ? nearestFrame.FalloffWeight
                : 0d;
        }

        internal static List<Double3> BuildRenderedAnchorPolylinePoints(SubductionZoneData data, int resolution) {
            if (AnchorPolylineResolver.TryResolve(data, resolution, out _)) {
                return AnchorPolylineResolver.BuildEffectivePolylinePoints(data, resolution, out _);
            }

            List<Double3> polylinePoints = new();
            FeaturesManager manager = FeaturesManager.Instance;
            Feature anchorFeature = manager?.FindFeatureById(data.AnchorFeatureID);
            if (anchorFeature == null) {
                return polylinePoints;
            }

            Dual dual = Builder.GetOrBuild(resolution);
            CellCollection anchorCollection = FeatureDataCache.GetCellCollectionForFeatureOrDescendants(anchorFeature, resolution);
            if (anchorCollection?.Set == null || anchorCollection.Set.Count == 0) {
                return polylinePoints;
            }

            bool hasMargin = data.AnchorMarginKm > 0.0;
            HashSet<int> traceSet;
            if (hasMargin) {
                int growthRings = MarginKmToRings(data.AnchorMarginKm, resolution);
                growthRings = Math.Max(1, growthRings);
                CellCollection grownCollection = new(dual, anchorCollection.Set);
                traceSet = grownCollection.Grow(growthRings);
            } else {
                traceSet = anchorCollection.Set;
            }

            List<int> orderedBoundary = CellCollection.TraceOrderedBoundary(dual, traceSet);
            if (orderedBoundary.Count < 2) {
                return polylinePoints;
            }

            Dictionary<int, int> boundaryPosMap = new(orderedBoundary.Count);
            for (int index = 0; index < orderedBoundary.Count; index++) {
                boundaryPosMap[orderedBoundary[index]] = index;
            }

            AnchorContourMode contourMode = data.GetContourMode();
            int anchorCount = data.AnchorCellIndices.Count;
            int[] mappedAnchors = new int[anchorCount];
            bool remapAnchorsToBoundary = hasMargin || contourMode != AnchorContourMode.Centre;
            for (int index = 0; index < anchorCount; index++) {
                int originalCell = data.AnchorCellIndices[index];
                mappedAnchors[index] = remapAnchorsToBoundary
                    ? FindNearestInList(dual.Cells[originalCell].Centre, orderedBoundary, dual)
                    : originalCell;
            }

            if (data.UseStartAppendage) {
                int startCell = dual.GetClosestCell(data.StartAppendagePoint).Index;
                AppendCellPathCenters(polylinePoints, AStarCellPath(dual, startCell, mappedAnchors[0]), dual);
            }

            int segmentCount = data.Closed ? anchorCount : anchorCount - 1;
            if (contourMode == AnchorContourMode.Centre) {
                for (int segmentIndex = 0; segmentIndex < segmentCount; segmentIndex++) {
                    int fromCell = mappedAnchors[segmentIndex];
                    int toCell = mappedAnchors[(segmentIndex + 1) % anchorCount];
                    List<int> boundarySegment = GetBoundarySegment(orderedBoundary, boundaryPosMap, fromCell, toCell);
                    AppendCellPathCenters(polylinePoints, boundarySegment, dual);
                }
            } else if (contourMode == AnchorContourMode.Inner) {
                List<(Double3 Position, int Cell, Double3 Vector)> contour = BuildInnerBoundaryContour(orderedBoundary, traceSet, dual);
                List<ContourRun> contourRuns = BuildContourRuns(contour);

                for (int segmentIndex = 0; segmentIndex < segmentCount; segmentIndex++) {
                    int fromCell = mappedAnchors[segmentIndex];
                    int toCell = mappedAnchors[(segmentIndex + 1) % anchorCount];
                    List<int> boundarySegment = GetBoundarySegment(orderedBoundary, boundaryPosMap, fromCell, toCell);
                    List<Double3> contourSegment = GetContourSegment(contour, contourRuns, boundarySegment);
                    AppendPositions(polylinePoints, contourSegment);
                }
            } else {
                CellCollection contourCollection = new(dual, traceSet) { Boundary = orderedBoundary };
                CellCollection.ContourCorridor contourCorridor = contourCollection.TraceContourCorridor();
                CellCollection.ContourLoop contourLoop = contourCorridor.OuterLoop;
                int[] anchorSampleIndices = new int[anchorCount];
                for (int index = 0; index < anchorCount; index++) {
                    int anchorCell = mappedAnchors[index];
                    anchorSampleIndices[index] = FindNearestContourSampleIndex(
                        contourLoop.Samples,
                        dual.Cells[anchorCell].Centre,
                        anchorCell);
                }

                for (int segmentIndex = 0; segmentIndex < segmentCount; segmentIndex++) {
                    List<Double3> contourSegment = GetContourSegment(
                        contourLoop.Samples,
                        anchorSampleIndices[segmentIndex],
                        anchorSampleIndices[(segmentIndex + 1) % anchorCount]);
                    AppendPositions(polylinePoints, contourSegment);
                }
            }

            if (data.UseEndAppendage) {
                int endCell = dual.GetClosestCell(data.EndAppendagePoint).Index;
                AppendCellPathCenters(polylinePoints, AStarCellPath(dual, mappedAnchors[^1], endCell), dual);
            }

            return polylinePoints;
        }

        private static AppliedMotionSubductionResponse EvaluateResponseAtPoint(
            SubductionZoneData data,
            Double3 position,
            SubductionZoneResolvedContext resolvedContext,
            PreparedSubductionNearestFrame nearestFrame) {
            Double3 pos = position.normalized;
            double weight = nearestFrame.FalloffWeight;
            if (weight < Double3.kEpsilon) {
                return new AppliedMotionSubductionResponse(
                    Double3.zero,
                    0d,
                    nearestFrame.TrenchSide,
                    SubductionZoneResolvedRole.Ambiguous,
                    false,
                    "Outside subduction influence.");
            }

            (SubductionZoneResolvedRole responseRole, bool usedResolvedRole, string roleBasis) =
                ResolveResponseRole(data, resolvedContext, nearestFrame.TrenchSide);

            Double3 toTrench = Rotation.ProjectOntoTangent(nearestFrame.ClosestPoint, pos);
            Double3 directionToTrench = toTrench.sqrMagnitude > Double3.kEpsilon
                ? toTrench.normalized
                : Double3.zero;

            Double3 tangentAtPosition = Rotation.ProjectOntoTangent(nearestFrame.TrenchTangent, pos);
            tangentAtPosition = tangentAtPosition.sqrMagnitude > Double3.kEpsilon
                ? tangentAtPosition.normalized
                : Double3.zero;
            Double3 shear = tangentAtPosition * data.TrenchParallelRate * weight;

            double overridingCompressionRate =
                data.ConvergenceRate * Math.Clamp(data.OverridingCompressionCoupling, 0d, 1d);
            Double3 normalResponse;
            Double3 rollback = Double3.zero;

            switch (responseRole) {
                case SubductionZoneResolvedRole.Downgoing:
                    normalResponse = directionToTrench * data.ConvergenceRate * weight;
                    break;
                case SubductionZoneResolvedRole.CollisionLike:
                    normalResponse = directionToTrench * data.ConvergenceRate * weight;
                    break;
                default:
                    normalResponse = directionToTrench * overridingCompressionRate * weight;
                    if (Math.Abs(data.RollbackRate) > Double3.kEpsilon) {
                        rollback = -directionToTrench * data.RollbackRate * weight;
                    }
                    break;
            }

            Double3 appliedMotion = normalResponse + rollback + shear;
            return new AppliedMotionSubductionResponse(
                appliedMotion,
                weight,
                nearestFrame.TrenchSide,
                responseRole,
                usedResolvedRole,
                BuildRoleAwareDiagnostic(data, responseRole, overridingCompressionRate, roleBasis));
        }

        private static (SubductionZoneResolvedRole Role, bool UsedResolvedRole, string Basis) ResolveResponseRole(
            SubductionZoneData data,
            SubductionZoneResolvedContext resolvedContext,
            SubductionZoneTrenchSide trenchSide) {
            SubductionZoneSideGeologySummary summary = resolvedContext?.GetSideSummary(trenchSide);
            if (resolvedContext?.BoundaryRegime == SubductionZoneBoundaryRegime.Subduction &&
                summary != null &&
                (summary.Role == SubductionZoneResolvedRole.Downgoing ||
                    summary.Role == SubductionZoneResolvedRole.Overriding)) {
                return (
                    summary.Role,
                    true,
                    string.Format(
                        "Resolved trench-side geology marks the {0} side as {1}. {2}",
                        trenchSide.ToString().ToLowerInvariant(),
                        summary.Role.ToString().ToLowerInvariant(),
                        resolvedContext.InferenceBasis));
            }

            if (resolvedContext?.BoundaryRegime == SubductionZoneBoundaryRegime.CollisionLike ||
                summary?.Role == SubductionZoneResolvedRole.CollisionLike) {
                return (
                    SubductionZoneResolvedRole.CollisionLike,
                    true,
                    string.IsNullOrWhiteSpace(resolvedContext?.InferenceBasis)
                        ? "Resolved trench-side geology indicates a collision-like seam."
                        : string.Format("Resolved trench-side geology indicates a collision-like seam. {0}", resolvedContext.InferenceBasis));
            }

            bool isDowngoingByAuthoredPolarity = data.IsLeftSideSubducting
                ? trenchSide == SubductionZoneTrenchSide.Left
                : trenchSide == SubductionZoneTrenchSide.Right;
            string fallbackReason = string.IsNullOrWhiteSpace(resolvedContext?.InferenceBasis)
                ? "Resolved trench-side geology is unavailable, so the evaluator falls back to the authored trench polarity."
                : string.Format(
                    "Resolved trench-side geology does not give a confident downgoing/overriding split here, so the evaluator falls back to the authored trench polarity. {0}",
                    resolvedContext.InferenceBasis);
            return (
                isDowngoingByAuthoredPolarity
                    ? SubductionZoneResolvedRole.Downgoing
                    : SubductionZoneResolvedRole.Overriding,
                false,
                fallbackReason);
        }

        private static string BuildRoleAwareDiagnostic(
            SubductionZoneData data,
            SubductionZoneResolvedRole responseRole,
            double overridingCompressionRate,
            string roleBasis) {
            string responseSummary = responseRole switch {
                SubductionZoneResolvedRole.Downgoing =>
                    string.Format(
                        "Role-aware subduction response uses full downgoing slab-pull closure ({0:F2} cm/yr) plus trench-parallel shear ({1:F2} cm/yr).",
                        data.ConvergenceRate,
                        data.TrenchParallelRate),
                SubductionZoneResolvedRole.CollisionLike =>
                    string.Format(
                        "Role-aware subduction response treats this seam as collision-like, applying trench-normal compression ({0:F2} cm/yr) plus trench-parallel shear ({1:F2} cm/yr) without rollback.",
                        data.ConvergenceRate,
                        data.TrenchParallelRate),
                _ =>
                    string.Format(
                        "Role-aware subduction response uses overriding-side coupled compression ({0:F2} cm/yr), rollback ({1:F2} cm/yr), and trench-parallel shear ({2:F2} cm/yr).",
                        overridingCompressionRate,
                        data.RollbackRate,
                        data.TrenchParallelRate)
            };

            return string.IsNullOrWhiteSpace(roleBasis)
                ? responseSummary
                : string.Format("{0} {1}", responseSummary, roleBasis);
        }

        private static void AppendCellPathCenters(ICollection<Double3> output, IEnumerable<int> cellIndices, Dual dual) {
            if (output == null || cellIndices == null || dual == null) {
                return;
            }

            foreach (int cellIndex in cellIndices) {
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                AppendPosition(output, dual.Cells[cellIndex].Centre);
            }
        }

        private static void AppendPositions(ICollection<Double3> output, IEnumerable<Double3> positions) {
            if (output == null || positions == null) {
                return;
            }

            foreach (Double3 position in positions) {
                AppendPosition(output, position);
            }
        }

        private static void AppendPosition(ICollection<Double3> output, Double3 position) {
            if (output is List<Double3> points &&
                points.Count > 0 &&
                (points[^1] - position).sqrMagnitude <= 1e-12) {
                return;
            }

            output.Add(position);
        }

        private static int MarginKmToRings(double marginKm, int resolution) {
            int frequency = 1 << resolution;
            double cellSpacingKm = 6371.0 * 1.051 / frequency;
            return Math.Max(0, (int)Math.Round(Math.Max(0d, marginKm) / cellSpacingKm));
        }

        private static int FindNearestInList(Double3 position, IReadOnlyList<int> cellIndices, Dual dual) {
            int nearest = cellIndices[0];
            double maxDot = -2.0;
            for (int index = 0; index < cellIndices.Count; index++) {
                double dot = Double3.Dot(position, dual.Cells[cellIndices[index]].Centre);
                if (dot > maxDot) {
                    maxDot = dot;
                    nearest = cellIndices[index];
                }
            }

            return nearest;
        }

        private static List<int> GetBoundarySegment(
            IReadOnlyList<int> orderedBoundary,
            IReadOnlyDictionary<int, int> boundaryPositionByCell,
            int fromCell,
            int toCell) {
            if (!boundaryPositionByCell.TryGetValue(fromCell, out int fromPosition) ||
                !boundaryPositionByCell.TryGetValue(toCell, out int toPosition)) {
                return new List<int> { fromCell, toCell };
            }

            int count = orderedBoundary.Count;
            int forward = (toPosition - fromPosition + count) % count;
            int backward = count - forward;
            List<int> segment = new();

            if (forward <= backward) {
                for (int index = 0; index <= forward; index++) {
                    segment.Add(orderedBoundary[(fromPosition + index) % count]);
                }
            } else {
                for (int index = 0; index <= backward; index++) {
                    segment.Add(orderedBoundary[(fromPosition - index + count) % count]);
                }
            }

            return segment;
        }

        private static List<Double3> GetContourSegment(
            IReadOnlyList<CellCollection.ContourSample> contourSamples,
            int fromIndex,
            int toIndex) {
            if (contourSamples == null || contourSamples.Count == 0 || fromIndex < 0 || toIndex < 0) {
                return new List<Double3>();
            }

            int count = contourSamples.Count;
            if (fromIndex >= count || toIndex >= count) {
                return new List<Double3>();
            }

            int forward = (toIndex - fromIndex + count) % count;
            int backward = (fromIndex - toIndex + count) % count;
            bool walkForward = forward <= backward;
            int stepCount = walkForward ? forward : backward;
            List<Double3> segment = new();

            for (int step = 0; step <= stepCount; step++) {
                int sampleIndex = walkForward
                    ? (fromIndex + step) % count
                    : (fromIndex - step + count) % count;
                AppendPosition(segment, contourSamples[sampleIndex].Position);
            }

            return segment;
        }

        private static int FindNearestContourSampleIndex(
            IReadOnlyList<CellCollection.ContourSample> contourSamples,
            Double3 referencePoint,
            int preferredCell) {
            if (contourSamples == null || contourSamples.Count == 0) {
                return -1;
            }

            int bestIndex = -1;
            double bestDot = double.NegativeInfinity;
            for (int index = 0; index < contourSamples.Count; index++) {
                CellCollection.ContourSample sample = contourSamples[index];
                if (sample.Cell != preferredCell) {
                    continue;
                }

                double dot = Double3.Dot(referencePoint, sample.Position);
                if (dot > bestDot) {
                    bestDot = dot;
                    bestIndex = index;
                }
            }

            if (bestIndex >= 0) {
                return bestIndex;
            }

            for (int index = 0; index < contourSamples.Count; index++) {
                double dot = Double3.Dot(referencePoint, contourSamples[index].Position);
                if (dot > bestDot) {
                    bestDot = dot;
                    bestIndex = index;
                }
            }

            return bestIndex;
        }

        private static List<(Double3 Position, int Cell, Double3 Vector)> BuildInnerBoundaryContour(
            IReadOnlyList<int> orderedBoundary,
            HashSet<int> traceSet,
            Dual dual) {
            List<(Double3 Position, int Cell, Double3 Vector)> contour = new();
            if (orderedBoundary == null || orderedBoundary.Count < 2 || traceSet == null || dual == null) {
                return contour;
            }

            int count = orderedBoundary.Count;
            for (int index = 0; index < count; index++) {
                int cell = orderedBoundary[index];
                int previousBoundaryCell = orderedBoundary[(index - 1 + count) % count];
                int nextBoundaryCell = orderedBoundary[(index + 1) % count];
                List<Double3> insideVertices = GetInsideOnlyBoundaryVerticesForCell(
                    cell,
                    previousBoundaryCell,
                    nextBoundaryCell,
                    traceSet,
                    dual);

                for (int vertexIndex = 0; vertexIndex < insideVertices.Count; vertexIndex++) {
                    AppendBoundaryContourPoint(contour, insideVertices[vertexIndex], cell);
                }
            }

            return contour;
        }

        private static List<Double3> GetInsideOnlyBoundaryVerticesForCell(
            int cellIndex,
            int previousBoundaryCell,
            int nextBoundaryCell,
            HashSet<int> traceSet,
            Dual dual) {
            List<Double3> empty = new();
            if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                return empty;
            }

            int[] neighbours = dual.Neighbourhood[cellIndex];
            List<Double3> boundary = dual.Cells[cellIndex].Boundary;
            if (neighbours == null || boundary == null || neighbours.Length == 0 || boundary.Count != neighbours.Length) {
                return empty;
            }

            int previousIndex = Array.IndexOf(neighbours, previousBoundaryCell);
            int nextIndex = Array.IndexOf(neighbours, nextBoundaryCell);
            if (previousIndex < 0 || nextIndex < 0) {
                return empty;
            }

            List<Double3> backwardArc = CollectInsideArcVertices(boundary, neighbours, previousIndex, nextIndex, -1, traceSet);
            if (backwardArc.Count > 0) {
                return backwardArc;
            }

            List<Double3> forwardArc = CollectInsideArcVertices(boundary, neighbours, previousIndex, nextIndex, 1, traceSet);
            if (forwardArc.Count > 0) {
                return forwardArc;
            }

            return empty;
        }

        private static List<Double3> CollectInsideArcVertices(
            IReadOnlyList<Double3> boundary,
            IReadOnlyList<int> neighbours,
            int startNeighbourIndex,
            int endNeighbourIndex,
            int step,
            HashSet<int> traceSet) {
            List<Double3> vertices = new();
            int count = neighbours.Count;
            int currentIndex = startNeighbourIndex;

            while (currentIndex != endNeighbourIndex) {
                int nextIndex = (currentIndex + step + count) % count;
                if (!traceSet.Contains(neighbours[currentIndex]) || !traceSet.Contains(neighbours[nextIndex])) {
                    vertices.Clear();
                    return vertices;
                }

                int boundaryIndex = step > 0 ? currentIndex : nextIndex;
                AppendPosition(vertices, boundary[boundaryIndex]);
                currentIndex = nextIndex;
            }

            return vertices;
        }

        private readonly struct ContourRun {
            public ContourRun(int cell, int startIndex, int endIndex) {
                Cell = cell;
                StartIndex = startIndex;
                EndIndex = endIndex;
            }

            public int Cell { get; }
            public int StartIndex { get; }
            public int EndIndex { get; }
        }

        private static List<ContourRun> BuildContourRuns(IReadOnlyList<(Double3 Position, int Cell, Double3 Vector)> contour) {
            List<ContourRun> runs = new();
            if (contour == null || contour.Count == 0) {
                return runs;
            }

            int runStart = 0;
            int currentCell = contour[0].Cell;
            for (int index = 1; index <= contour.Count; index++) {
                if (index < contour.Count && contour[index].Cell == currentCell) {
                    continue;
                }

                runs.Add(new ContourRun(currentCell, runStart, index - 1));
                if (index < contour.Count) {
                    runStart = index;
                    currentCell = contour[index].Cell;
                }
            }

            return runs;
        }

        private static List<Double3> GetContourSegment(
            IReadOnlyList<(Double3 Position, int Cell, Double3 Vector)> contour,
            IReadOnlyList<ContourRun> contourRuns,
            IReadOnlyList<int> boundarySegment) {
            if (contour == null || contour.Count == 0 || contourRuns == null || contourRuns.Count == 0 || boundarySegment == null || boundarySegment.Count == 0) {
                return new List<Double3>();
            }

            int startRunIndex = FindBestStartRunIndex(contourRuns, boundarySegment);
            if (startRunIndex < 0) {
                return new List<Double3>();
            }

            bool forward = IsForwardContourWalk(contourRuns, startRunIndex, boundarySegment);
            int currentRunIndex = startRunIndex;
            List<Double3> segment = new();

            for (int boundaryIndex = 0; boundaryIndex < boundarySegment.Count; boundaryIndex++) {
                int targetCell = boundarySegment[boundaryIndex];
                currentRunIndex = FindNextRunIndex(contourRuns, currentRunIndex, targetCell, forward);
                if (currentRunIndex < 0) {
                    return new List<Double3>();
                }

                AppendContourRun(segment, contour, contourRuns[currentRunIndex], forward);
            }

            return segment;
        }

        private static int FindBestStartRunIndex(IReadOnlyList<ContourRun> contourRuns, IReadOnlyList<int> boundarySegment) {
            if (boundarySegment == null || boundarySegment.Count == 0) {
                return -1;
            }

            int targetCell = boundarySegment[0];
            int bestRunIndex = -1;
            int bestDistance = int.MaxValue;
            for (int runIndex = 0; runIndex < contourRuns.Count; runIndex++) {
                if (contourRuns[runIndex].Cell != targetCell) {
                    continue;
                }

                if (boundarySegment.Count == 1) {
                    return runIndex;
                }

                int nextCell = boundarySegment[1];
                int forwardDistance = DistanceToRunCell(contourRuns, runIndex, nextCell, true);
                int backwardDistance = DistanceToRunCell(contourRuns, runIndex, nextCell, false);
                int distance = Math.Min(forwardDistance, backwardDistance);
                if (distance < bestDistance) {
                    bestDistance = distance;
                    bestRunIndex = runIndex;
                }
            }

            return bestRunIndex;
        }

        private static bool IsForwardContourWalk(IReadOnlyList<ContourRun> contourRuns, int startRunIndex, IReadOnlyList<int> boundarySegment) {
            if (startRunIndex < 0 || boundarySegment == null || boundarySegment.Count < 2) {
                return true;
            }

            int nextCell = boundarySegment[1];
            int forwardDistance = DistanceToRunCell(contourRuns, startRunIndex, nextCell, true);
            int backwardDistance = DistanceToRunCell(contourRuns, startRunIndex, nextCell, false);
            return forwardDistance <= backwardDistance;
        }

        private static int DistanceToRunCell(IReadOnlyList<ContourRun> contourRuns, int startRunIndex, int targetCell, bool forward) {
            int currentRunIndex = startRunIndex;
            for (int distance = 0; distance < contourRuns.Count; distance++) {
                if (distance > 0) {
                    currentRunIndex = StepRunIndex(contourRuns, currentRunIndex, forward);
                }

                if (contourRuns[currentRunIndex].Cell == targetCell) {
                    return distance;
                }
            }

            return int.MaxValue;
        }

        private static int FindNextRunIndex(IReadOnlyList<ContourRun> contourRuns, int startRunIndex, int targetCell, bool forward) {
            int currentRunIndex = startRunIndex;
            for (int distance = 0; distance < contourRuns.Count; distance++) {
                if (contourRuns[currentRunIndex].Cell == targetCell) {
                    return currentRunIndex;
                }

                currentRunIndex = StepRunIndex(contourRuns, currentRunIndex, forward);
            }

            return -1;
        }

        private static int StepRunIndex(IReadOnlyList<ContourRun> contourRuns, int runIndex, bool forward) {
            int count = contourRuns.Count;
            return forward
                ? (runIndex + 1) % count
                : (runIndex - 1 + count) % count;
        }

        private static void AppendContourRun(
            ICollection<Double3> target,
            IReadOnlyList<(Double3 Position, int Cell, Double3 Vector)> contour,
            ContourRun run,
            bool forward) {
            if (forward) {
                for (int index = run.StartIndex; index <= run.EndIndex; index++) {
                    AppendPosition(target, contour[index].Position);
                }
            } else {
                for (int index = run.EndIndex; index >= run.StartIndex; index--) {
                    AppendPosition(target, contour[index].Position);
                }
            }
        }

        private static void AppendBoundaryContourPoint(
            ICollection<(Double3 Position, int Cell, Double3 Vector)> contour,
            Double3 position,
            int cell) {
            if (contour is List<(Double3 Position, int Cell, Double3 Vector)> list &&
                list.Count > 0 &&
                list[^1].Cell == cell &&
                (list[^1].Position - position).sqrMagnitude <= 1e-12) {
                return;
            }

            contour.Add((position.normalized, cell, Double3.zero));
        }

        private static List<int> AStarCellPath(Dual dual, int startIdx, int endIdx) {
            if (startIdx == endIdx) {
                return new List<int> { startIdx };
            }

            Double3 targetCentre = dual.Cells[endIdx].Centre;
            SortedList<double, int> openSet = new(Comparer<double>.Create((a, b) => a == b ? 1 : a.CompareTo(b)));
            Dictionary<int, int> cameFrom = new();
            Dictionary<int, int> gScore = new();

            gScore[startIdx] = 0;
            double h0 = 1.0 - Double3.Dot(dual.Cells[startIdx].Centre, targetCentre);
            openSet.Add(h0, startIdx);

            int maxHops = dual.Cells.Length;
            while (openSet.Count > 0) {
                KeyValuePair<double, int> first = new(openSet.Keys[0], openSet.Values[0]);
                openSet.RemoveAt(0);
                int current = first.Value;

                if (current == endIdx) {
                    List<int> path = new();
                    int node = endIdx;
                    while (cameFrom.TryGetValue(node, out int previous)) {
                        path.Add(node);
                        node = previous;
                    }

                    path.Add(startIdx);
                    path.Reverse();
                    return path;
                }

                int currentScore = gScore.TryGetValue(current, out int storedScore) ? storedScore : int.MaxValue;
                if (currentScore >= maxHops) {
                    continue;
                }

                int[] neighbours = dual.Neighbourhood[current];
                if (neighbours == null) {
                    continue;
                }

                foreach (int neighbour in neighbours) {
                    int tentativeScore = currentScore + 1;
                    if (gScore.TryGetValue(neighbour, out int existingScore) && tentativeScore >= existingScore) {
                        continue;
                    }

                    gScore[neighbour] = tentativeScore;
                    cameFrom[neighbour] = current;

                    double heuristic = 1.0 - Double3.Dot(dual.Cells[neighbour].Centre, targetCentre);
                    double priority = tentativeScore + heuristic;
                    while (openSet.ContainsKey(priority)) {
                        priority += 1e-10;
                    }

                    openSet.Add(priority, neighbour);
                }
            }

            return new List<int> { startIdx, endIdx };
        }
    }

    internal sealed class RotationalAxisDirectAppliedMotionEvaluator : IDirectAppliedMotionSourceEvaluator {
        public bool CanEvaluate(AppliedMotionSourceHandle source) {
            return source?.SourceFeature?.DriverData is RotationalAxisDriverData;
        }

        public DirectAppliedMotionContribution EvaluateAtPoint(
            AppliedMotionSourceHandle source,
            Double3 normalizedPosition,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext samplingContext,
            DirectAppliedMotionEvaluationContext evaluationContext) {
            if (!source.SourceFeature.TemporalRange.IsActiveAtTime(samplingContext.ResolveTimeMa())) {
                return new DirectAppliedMotionContribution {
                    Source = source,
                    Status = AppliedMotionContributionStatus.InactiveAtTime,
                    DiagnosticMessage = "Inactive at the sampled time."
                };
            }

            RotationalAxisDriverData driver = (RotationalAxisDriverData)source.SourceFeature.DriverData;
            if (Math.Abs(driver.Velocity) < Double3.kEpsilon) {
                return DirectAppliedMotionService.CreateOutsideInfluenceContribution(source, "Driver magnitude is zero.");
            }

            Double3 appliedMotion = Double3.Cross(driver.Axis, normalizedPosition) * driver.Velocity;
            return DirectAppliedMotionService.CreateContribution(source, appliedMotion, normalizedPosition);
        }
    }

    internal sealed class PointDirectAppliedMotionEvaluator : IDirectAppliedMotionSourceEvaluator {
        public bool CanEvaluate(AppliedMotionSourceHandle source) {
            return source?.SourceFeature?.DriverData is PointDriverData;
        }

        public DirectAppliedMotionContribution EvaluateAtPoint(
            AppliedMotionSourceHandle source,
            Double3 normalizedPosition,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext samplingContext,
            DirectAppliedMotionEvaluationContext evaluationContext) {
            if (!source.SourceFeature.TemporalRange.IsActiveAtTime(samplingContext.ResolveTimeMa())) {
                return new DirectAppliedMotionContribution {
                    Source = source,
                    Status = AppliedMotionContributionStatus.InactiveAtTime,
                    DiagnosticMessage = "Inactive at the sampled time."
                };
            }

            PointDriverData driver = (PointDriverData)source.SourceFeature.DriverData;
            if (Math.Abs(driver.Velocity) < Double3.kEpsilon) {
                return DirectAppliedMotionService.CreateOutsideInfluenceContribution(source, "Driver magnitude is zero.");
            }

            Double3 axis = driver.GetRotationAxis(normalizedPosition);
            if (axis.sqrMagnitude <= Double3.kEpsilon) {
                return DirectAppliedMotionService.CreateUnsupportedContribution(
                    source,
                    "Point driver could not resolve a valid rotation axis.");
            }

            Double3 appliedMotion = Double3.Cross(axis, normalizedPosition) * driver.Velocity;
            return DirectAppliedMotionService.CreateContribution(source, appliedMotion, normalizedPosition);
        }
    }

    internal sealed class TrenchDirectAppliedMotionEvaluator : IDirectAppliedMotionSourceEvaluator {
        public bool CanEvaluate(AppliedMotionSourceHandle source) {
            return source?.SourceFeature?.DriverData is TrenchDriverData;
        }

        public DirectAppliedMotionContribution EvaluateAtPoint(
            AppliedMotionSourceHandle source,
            Double3 normalizedPosition,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext samplingContext,
            DirectAppliedMotionEvaluationContext evaluationContext) {
            if (!source.SourceFeature.TemporalRange.IsActiveAtTime(samplingContext.ResolveTimeMa())) {
                return new DirectAppliedMotionContribution {
                    Source = source,
                    Status = AppliedMotionContributionStatus.InactiveAtTime,
                    DiagnosticMessage = "Inactive at the sampled time."
                };
            }

            TrenchDriverData driver = (TrenchDriverData)source.SourceFeature.DriverData;
            if (Math.Abs(driver.Velocity) < Double3.kEpsilon) {
                return DirectAppliedMotionService.CreateOutsideInfluenceContribution(source, "Driver magnitude is zero.");
            }

            Double3 tractionDirection = driver.GetTractionDirection(normalizedPosition);
            if (tractionDirection.sqrMagnitude <= Double3.kEpsilon) {
                return DirectAppliedMotionService.CreateOutsideInfluenceContribution(
                    source,
                    "No trench traction reaches this sample.");
            }

            double distance = driver.GetDistanceToTrench(normalizedPosition);
            double weight = 1d / (1d + (distance * distance * 10d));
            Double3 appliedMotion = tractionDirection * driver.Velocity * weight;
            DirectAppliedMotionContribution contribution =
                DirectAppliedMotionService.CreateContribution(source, appliedMotion, normalizedPosition);
            contribution.InfluenceWeight = weight;
            return contribution;
        }
    }

    internal sealed class SubductionZoneDirectAppliedMotionEvaluator : IDirectAppliedMotionSourceEvaluator {
        public bool CanEvaluate(AppliedMotionSourceHandle source) {
            return source?.SourceFeature?.EdgeData is SubductionZoneData;
        }

        public DirectAppliedMotionContribution EvaluateAtPoint(
            AppliedMotionSourceHandle source,
            Double3 normalizedPosition,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext samplingContext,
            DirectAppliedMotionEvaluationContext evaluationContext) {
            SubductionZoneData authoredData = (SubductionZoneData)source.SourceFeature.EdgeData;
            if (!source.SourceFeature.TemporalRange.IsActiveAtTime(samplingContext.ResolveTimeMa())) {
                return new DirectAppliedMotionContribution {
                    Source = source,
                    Status = AppliedMotionContributionStatus.InactiveAtTime,
                    DiagnosticMessage = "Inactive at the sampled time."
                };
            }

            string sourceFingerprint = PreparedSubductionSource.BuildFingerprint(source, samplingContext, authoredData);
            PreparedSubductionSource preparedSource = evaluationContext?.GetOrCreatePreparedSource(
                source,
                sourceFingerprint,
                () => PreparedSubductionSource.Create(source, samplingContext)) ??
                PreparedSubductionSource.Create(source, samplingContext);
            AppliedMotionSubductionResponse response = AppliedMotionSubductionMath.EvaluateResponseAtPoint(
                preparedSource,
                normalizedPosition);
            if (response.AppliedMotionCmPerYear.sqrMagnitude <= Double3.kEpsilon) {
                return DirectAppliedMotionService.CreateOutsideInfluenceContribution(
                    source,
                    response.DiagnosticMessage ?? "Outside subduction influence.");
            }

            DirectAppliedMotionContribution contribution =
                DirectAppliedMotionService.CreateContribution(
                    source,
                    response.AppliedMotionCmPerYear,
                    normalizedPosition);
            contribution.InfluenceWeight = response.FalloffWeight;
            contribution.DiagnosticMessage = response.DiagnosticMessage;
            return contribution;
        }
    }
}
