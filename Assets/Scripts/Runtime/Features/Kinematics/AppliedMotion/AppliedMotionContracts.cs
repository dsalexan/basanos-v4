using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.AppliedMotion {
    /// <summary>
    /// Canonical unit labels for the applied-motion runtime layer.
    /// Motion vectors are tangential surface velocity in cm/yr.
    /// </summary>
    public static class AppliedMotionUnits {
        public const string Velocity = "cm/yr";
        public const string Time = "Myr";
        public const string SupportWidth = "km";
        public const string AngularDistance = "radians";
    }

    /// <summary>
    /// High-level source family for one discovered applied-motion contributor.
    /// </summary>
    public enum AppliedMotionSourceKind {
        Unknown = 0,
        HierarchyDriver = 1,
        SubductionZone = 2
    }

    /// <summary>
    /// Sampling region that produced an applied-motion sample.
    /// </summary>
    public enum AppliedMotionSamplingDomain {
        Point = 0,
        Cell = 1,
        FeatureInterior = 2,
        FeatureBoundary = 3,
        FeatureHalo = 4,
        PropagationDomain = 5,
        Planet = 6
    }

    /// <summary>
    /// Explains whether and why a source contributed to one sample.
    /// </summary>
    public enum AppliedMotionContributionStatus {
        Contributed = 0,
        InactiveAtTime = 1,
        FilteredOut = 2,
        OutsideInfluence = 3,
        MissingSourceData = 4,
        UnsupportedSourceKind = 5,
        TransmissionUnavailable = 6
    }

    /// <summary>
    /// Stable runtime identifier for one discovered applied-motion source.
    /// </summary>
    public sealed class AppliedMotionSourceHandle {
        public AppliedMotionSourceHandle(
            string sourceId,
            FeatureType sourceFeatureType,
            AppliedMotionSourceKind kind,
            Feature sourceFeature = null,
            string label = null,
            string provenance = null,
            SubductionZoneResolvedContext resolvedSubductionContext = null) {

            SourceId = sourceId;
            SourceFeatureType = sourceFeatureType;
            Kind = kind;
            SourceFeature = sourceFeature;
            Label = string.IsNullOrEmpty(label) ? sourceId : label;
            Provenance = provenance;
            ResolvedSubductionContext = resolvedSubductionContext;
        }

        public string SourceId { get; }

        public FeatureType SourceFeatureType { get; }

        public AppliedMotionSourceKind Kind { get; }

        public Feature SourceFeature { get; }

        public string Label { get; }

        public string Provenance { get; }

        public SubductionZoneResolvedContext ResolvedSubductionContext { get; }

        public bool IsSubductionSource => Kind == AppliedMotionSourceKind.SubductionZone;
    }

    /// <summary>
    /// Reusable per-run context shared across direct and transmitted applied-motion requests.
    /// This keeps one authoritative sampling context, target context, and discovered source set
    /// for a caller's analysis run so downstream steps can reuse them without rediscovery.
    /// </summary>
    public sealed class AppliedMotionSharedContext {
        public AppliedMotionSamplingContext SamplingContext { get; set; }

        public AppliedMotionTargetContext TargetContext { get; set; }

        public List<AppliedMotionSourceHandle> DiscoveredSources { get; } = new();
    }

    /// <summary>
    /// Run-scoped direct-evaluation context created once by
    /// <see cref="DirectAppliedMotionService.EvaluateForCells(AppliedMotionTargetContext, IEnumerable{int}, AppliedMotionSamplingContext, IReadOnlyList{AppliedMotionSourceHandle}, AppliedMotionSamplingDomain, DirectAppliedMotionResult)"/>.
    /// Whole-planet Supercontinent Breakup runs sample every planet cell, then evaluate every
    /// discovered source at each sampled cell. Expensive source data that is stable for that
    /// whole direct-field run, such as resolved trench polylines, belongs here instead of inside
    /// the per-cell source evaluator hot path.
    /// </summary>
    public sealed class DirectAppliedMotionEvaluationContext {
        private readonly Dictionary<string, object> _preparedSourcesByKey = new(StringComparer.Ordinal);

        private DirectAppliedMotionEvaluationContext(
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext samplingContext,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources,
            AppliedMotionSamplingDomain samplingDomain) {
            TargetContext = targetContext;
            SamplingContext = AppliedMotionSamplingContext.Ensure(samplingContext);
            DiscoveredSources = discoveredSources ?? Array.Empty<AppliedMotionSourceHandle>();
            SamplingDomain = samplingDomain;
            Resolution = SamplingContext.Resolution;
        }

        public AppliedMotionTargetContext TargetContext { get; }

        public AppliedMotionSamplingContext SamplingContext { get; }

        public IReadOnlyList<AppliedMotionSourceHandle> DiscoveredSources { get; }

        public AppliedMotionSamplingDomain SamplingDomain { get; }

        public int Resolution { get; }

        public static DirectAppliedMotionEvaluationContext Create(
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext samplingContext,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources,
            AppliedMotionSamplingDomain samplingDomain) {
            return new DirectAppliedMotionEvaluationContext(
                targetContext,
                samplingContext,
                discoveredSources,
                samplingDomain);
        }

        public bool TryGetPreparedSource<TPrepared>(
            AppliedMotionSourceHandle source,
            out TPrepared preparedSource)
            where TPrepared : class {
            return TryGetPreparedSource(source, null, out preparedSource);
        }

        public bool TryGetPreparedSource<TPrepared>(
            AppliedMotionSourceHandle source,
            string sourceFingerprint,
            out TPrepared preparedSource)
            where TPrepared : class {
            preparedSource = null;
            if (source == null ||
                !_preparedSourcesByKey.TryGetValue(BuildPreparedSourceKey(source, typeof(TPrepared), sourceFingerprint), out object stored) ||
                stored is not TPrepared typedPreparedSource) {
                return false;
            }

            preparedSource = typedPreparedSource;
            return true;
        }

        public TPrepared GetOrCreatePreparedSource<TPrepared>(
            AppliedMotionSourceHandle source,
            Func<TPrepared> createPreparedSource)
            where TPrepared : class {
            return GetOrCreatePreparedSource(source, null, createPreparedSource);
        }

        public TPrepared GetOrCreatePreparedSource<TPrepared>(
            AppliedMotionSourceHandle source,
            string sourceFingerprint,
            Func<TPrepared> createPreparedSource)
            where TPrepared : class {
            if (source == null || createPreparedSource == null) {
                return null;
            }

            string key = BuildPreparedSourceKey(source, typeof(TPrepared), sourceFingerprint);
            if (_preparedSourcesByKey.TryGetValue(key, out object stored) &&
                stored is TPrepared typedPreparedSource) {
                return typedPreparedSource;
            }

            TPrepared preparedSource = createPreparedSource();
            if (preparedSource != null) {
                _preparedSourcesByKey[key] = preparedSource;
            }

            return preparedSource;
        }

        private static string BuildPreparedSourceKey(
            AppliedMotionSourceHandle source,
            Type preparedType,
            string sourceFingerprint) {
            string sourceId = string.IsNullOrEmpty(source.SourceId)
                ? source.Label ?? string.Empty
                : source.SourceId;
            return string.Concat(
                preparedType.FullName,
                "|",
                (int)source.Kind,
                "|",
                source.SourceFeatureType,
                "|",
                sourceId,
                "|",
                sourceFingerprint ?? string.Empty);
        }
    }

    /// <summary>
    /// One direct source's evaluated motion at a sampled place.
    /// </summary>
    public sealed class DirectAppliedMotionContribution {
        public AppliedMotionSourceHandle Source { get; set; }

        public Double3 AppliedMotionCmPerYear { get; set; } = Double3.zero;

        public AppliedMotionContributionStatus Status { get; set; } = AppliedMotionContributionStatus.Contributed;

        public double InfluenceWeight { get; set; } = 1.0;

        public string DiagnosticMessage { get; set; }

        public bool IsContributing =>
            Status == AppliedMotionContributionStatus.Contributed &&
            AppliedMotionCmPerYear.sqrMagnitude > Double3.kEpsilon;
    }

    /// <summary>
    /// A sampled direct applied-motion answer at one point, cell, or regional probe.
    /// </summary>
    public sealed class DirectAppliedMotionSample {
        public AppliedMotionSamplingDomain Domain { get; set; } = AppliedMotionSamplingDomain.Point;

        public string Label { get; set; }

        public int? CellIndex { get; set; }

        public Double3 Position { get; set; } = Double3.forward;

        public Double3 AppliedMotionCmPerYear { get; set; } = Double3.zero;

        public string DiagnosticMessage { get; set; }

        public List<DirectAppliedMotionContribution> Contributions { get; } = new();

        public double AppliedMotionMagnitudeCmPerYear => AppliedMotionCmPerYear.magnitude;
    }

    /// <summary>
    /// Compact aggregate metrics for a direct applied-motion result.
    /// Magnitudes are reported in cm/yr.
    /// </summary>
    public sealed class DirectAppliedMotionSummary {
        public int SampleCount { get; set; }

        public int SourceCount { get; set; }

        public int ContributingSampleCount { get; set; }

        public int ContributingSourceCount { get; set; }

        public int InactiveSourceCount { get; set; }

        public int FilteredSourceCount { get; set; }

        public int UnsupportedSourceCount { get; set; }

        public double PeakAppliedMotionCmPerYear { get; set; }

        public double MeanAppliedMotionCmPerYear { get; set; }
    }

    /// <summary>
    /// Aggregate provenance for one discovered direct source across the sampled field.
    /// </summary>
    public sealed class DirectAppliedMotionSourceSummary {
        public AppliedMotionSourceHandle Source { get; set; }

        public AppliedMotionContributionStatus Status { get; set; } = AppliedMotionContributionStatus.FilteredOut;

        public int ContributingSampleCount { get; set; }

        public double PeakAppliedMotionCmPerYear { get; set; }

        public string DiagnosticMessage { get; set; }
    }

    /// <summary>
    /// Canonical direct applied-motion response for one evaluation request.
    /// The target context identifies the requested readout region, not the full scientific subject.
    /// </summary>
    public sealed class DirectAppliedMotionResult {
        public AppliedMotionTargetContext TargetContext { get; set; }

        public AppliedMotionSamplingContext SamplingContext { get; set; }

        public List<AppliedMotionSourceHandle> DiscoveredSources { get; } = new();

        public List<DirectAppliedMotionSourceSummary> SourceSummaries { get; } = new();

        public List<DirectAppliedMotionSample> Samples { get; } = new();

        public DirectAppliedMotionSummary Summary { get; set; } = new();

        public void RebuildSummary() {
            HashSet<string> contributingSources = new();
            HashSet<string> inactiveSources = new();
            HashSet<string> filteredSources = new();
            HashSet<string> unsupportedSources = new();

            double magnitudeSum = 0d;

            Summary.SampleCount = Samples.Count;
            Summary.SourceCount = DiscoveredSources.Count;
            Summary.ContributingSampleCount = 0;
            Summary.PeakAppliedMotionCmPerYear = 0d;
            Summary.MeanAppliedMotionCmPerYear = 0d;

            foreach (DirectAppliedMotionSample sample in Samples) {
                double magnitude = sample.AppliedMotionCmPerYear.magnitude;
                if (magnitude > Double3.kEpsilon) {
                    Summary.ContributingSampleCount++;
                    magnitudeSum += magnitude;
                    if (magnitude > Summary.PeakAppliedMotionCmPerYear) {
                        Summary.PeakAppliedMotionCmPerYear = magnitude;
                    }
                }

                foreach (DirectAppliedMotionContribution contribution in sample.Contributions) {
                    if (contribution?.Source == null || string.IsNullOrEmpty(contribution.Source.SourceId)) {
                        continue;
                    }

                    switch (contribution.Status) {
                        case AppliedMotionContributionStatus.Contributed:
                            if (contribution.IsContributing) {
                                contributingSources.Add(contribution.Source.SourceId);
                            }
                            break;
                        case AppliedMotionContributionStatus.InactiveAtTime:
                            inactiveSources.Add(contribution.Source.SourceId);
                            break;
                        case AppliedMotionContributionStatus.FilteredOut:
                        case AppliedMotionContributionStatus.OutsideInfluence:
                            filteredSources.Add(contribution.Source.SourceId);
                            break;
                        case AppliedMotionContributionStatus.UnsupportedSourceKind:
                            unsupportedSources.Add(contribution.Source.SourceId);
                            break;
                    }
                }
            }

            if (SourceSummaries.Count > 0) {
                contributingSources.Clear();
                inactiveSources.Clear();
                filteredSources.Clear();
                unsupportedSources.Clear();

                foreach (DirectAppliedMotionSourceSummary sourceSummary in SourceSummaries) {
                    if (sourceSummary?.Source == null || string.IsNullOrEmpty(sourceSummary.Source.SourceId)) {
                        continue;
                    }

                    switch (sourceSummary.Status) {
                        case AppliedMotionContributionStatus.Contributed:
                            if (sourceSummary.ContributingSampleCount > 0) {
                                contributingSources.Add(sourceSummary.Source.SourceId);
                            }
                            break;
                        case AppliedMotionContributionStatus.InactiveAtTime:
                            inactiveSources.Add(sourceSummary.Source.SourceId);
                            break;
                        case AppliedMotionContributionStatus.FilteredOut:
                        case AppliedMotionContributionStatus.OutsideInfluence:
                            filteredSources.Add(sourceSummary.Source.SourceId);
                            break;
                        case AppliedMotionContributionStatus.UnsupportedSourceKind:
                            unsupportedSources.Add(sourceSummary.Source.SourceId);
                            break;
                    }
                }
            }

            Summary.ContributingSourceCount = contributingSources.Count;
            Summary.InactiveSourceCount = inactiveSources.Count;
            Summary.FilteredSourceCount = filteredSources.Count;
            Summary.UnsupportedSourceCount = unsupportedSources.Count;

            if (Summary.ContributingSampleCount > 0) {
                Summary.MeanAppliedMotionCmPerYear = magnitudeSum / Summary.ContributingSampleCount;
            }
        }
    }

    /// <summary>
    /// One transmitted source's contribution at a sampled place.
    /// The upstream direct motion remains explicit so consumers can trace what was
    /// imposed versus what the propagation-domain medium allowed to reach the sample.
    /// </summary>
    public sealed class TransmittedAppliedMotionContribution {
        public AppliedMotionSourceHandle Source { get; set; }

        public Double3 DirectAppliedMotionCmPerYear { get; set; } = Double3.zero;

        public Double3 AppliedMotionCmPerYear { get; set; } = Double3.zero;

        public AppliedMotionContributionStatus Status { get; set; } = AppliedMotionContributionStatus.Contributed;

        public double TransmissionWeight { get; set; } = 1.0;

        public string DiagnosticMessage { get; set; }

        public bool IsContributing =>
            Status == AppliedMotionContributionStatus.Contributed &&
            AppliedMotionCmPerYear.sqrMagnitude > Double3.kEpsilon;
    }

    /// <summary>
    /// The physical propagation domain and medium data used to evaluate transmitted motion.
    /// Cell indices are expressed at the sampling resolution.
    /// </summary>
    public sealed class TransmittedAppliedMotionPropagationDomain {
        public int Resolution { get; set; }

        public double SupportWidthKm { get; set; }

        public List<int> CellIndices { get; } = new();

        public List<int> PropagationFeatureCellIndices { get; } = new();

        public List<int> BoundaryCellIndices { get; } = new();

        public Dictionary<int, MaterialData> MaterialMap { get; } = new();

        public int PropagationFeatureCellCount { get; set; }

        public int ExternalCellCount { get; set; }

        public int MissingMediumCellCount { get; set; }

        public bool UsedPlanetData { get; set; }

        public bool UsedTargetMaterialFallback { get; set; }

        public string DiagnosticMessage { get; set; }
    }

    /// <summary>
    /// Runtime evaluation context supplied to transmitted-motion models.
    /// The service owns request assembly and propagation-domain construction; the model
    /// owns the through-medium math.
    /// </summary>
    public sealed class TransmittedAppliedMotionModelContext {
        public DirectAppliedMotionResult SampleDirectField { get; set; }

        public DirectAppliedMotionResult ReadoutSupportDirectField { get; set; }

        public DirectAppliedMotionResult GlobeSubjectDirectField { get; set; }

        public DirectAppliedMotionResult PropagationDirectField { get; set; }

        public TransmittedAppliedMotionExecutionProfile ExecutionProfile { get; set; }

        public TransmittedAppliedMotionPropagationDomain PropagationDomain { get; set; }
    }

    [Flags]
    public enum TransmittedAppliedMotionPayload {
        None = 0,
        ReadoutSamples = 1 << 0,
        ReadoutSummary = 1 << 1,
        ReadoutSupportSamples = 1 << 2,
        GlobeSubjectSummary = 1 << 3,
        GlobeSubjectDirectField = 1 << 4,
        GlobeSubjectSamples = 1 << 5,
        SourceSummaries = 1 << 6
    }

    /// <summary>
    /// Product-level ladder for transmitted-motion material assumptions.
    /// </summary>
    public enum TransmittedAppliedMotionAnalysisLevel {
        TopologyOnly = 1,
        SimpleCompositionRetention = 2,
        RheologyWeightedRetention = 3
    }

    /// <summary>
    /// Explicit execution profile for transmitted applied motion.
    /// This states which payloads a caller expects to be materialized immediately,
    /// separating the default deformation answer from optional globe or provenance diagnostics.
    /// </summary>
    public sealed class TransmittedAppliedMotionExecutionProfile {
        private const double MinimumRheologyRetentionClampValue = 0.0d;
        private const double MaximumRheologyRetentionClampValue = 1.0d;

        private TransmittedAppliedMotionAnalysisLevel _analysisLevel = DefaultAnalysisLevel;
        private double _materialCompositionInfluence = DefaultMaterialCompositionInfluence;
        private double _rheologyRetentionMinimum = DefaultRheologyRetentionMinimum;
        private double _rheologyRetentionMaximum = DefaultRheologyRetentionMaximum;

        public const TransmittedAppliedMotionAnalysisLevel DefaultAnalysisLevel =
            TransmittedAppliedMotionAnalysisLevel.SimpleCompositionRetention;
        public const double MinimumMaterialCompositionInfluence = 0.0d;
        public const double MaximumMaterialCompositionInfluence = 8.0d;
        public const double DefaultMaterialCompositionInfluence = 1.0d;
        public const double MaterialCompositionInfluenceStep = 0.1d;
        public const double DefaultRheologyRetentionMinimum = 0.20d;
        public const double DefaultRheologyRetentionMaximum = 1.00d;

        public static readonly TransmittedAppliedMotionPayload DefaultReadoutDeformationPayloads =
            TransmittedAppliedMotionPayload.ReadoutSamples |
            TransmittedAppliedMotionPayload.ReadoutSummary |
            TransmittedAppliedMotionPayload.ReadoutSupportSamples |
            TransmittedAppliedMotionPayload.GlobeSubjectSummary;

        public static readonly TransmittedAppliedMotionPayload FullDiagnosticPayloads =
            DefaultReadoutDeformationPayloads |
            TransmittedAppliedMotionPayload.GlobeSubjectDirectField |
            TransmittedAppliedMotionPayload.GlobeSubjectSamples |
            TransmittedAppliedMotionPayload.SourceSummaries;

        public static readonly TransmittedAppliedMotionPayload WholePlanetFieldPayloads =
            TransmittedAppliedMotionPayload.ReadoutSamples |
            TransmittedAppliedMotionPayload.ReadoutSummary |
            TransmittedAppliedMotionPayload.GlobeSubjectSummary |
            TransmittedAppliedMotionPayload.SourceSummaries;

        public TransmittedAppliedMotionPayload RequestedPayloads { get; set; } = FullDiagnosticPayloads;

        public TransmittedAppliedMotionAnalysisLevel AnalysisLevel {
            get => ResolveAnalysisLevel(_analysisLevel);
            set => _analysisLevel = ResolveAnalysisLevel(value);
        }

        public double MaterialCompositionInfluence {
            get => ResolveMaterialCompositionInfluence(_materialCompositionInfluence);
            set => _materialCompositionInfluence = ResolveMaterialCompositionInfluence(value);
        }

        public double EffectiveMaterialCompositionInfluence =>
            ResolveEffectiveMaterialCompositionInfluence(AnalysisLevel, MaterialCompositionInfluence);

        public double RheologyRetentionMinimum {
            get => ResolveRheologyRetentionMinimum(_rheologyRetentionMinimum, _rheologyRetentionMaximum);
            set => _rheologyRetentionMinimum = value;
        }

        public double RheologyRetentionMaximum {
            get => ResolveRheologyRetentionMaximum(_rheologyRetentionMinimum, _rheologyRetentionMaximum);
            set => _rheologyRetentionMaximum = value;
        }

        public bool ConsiderMaterialComposition {
            get => AnalysisLevel != TransmittedAppliedMotionAnalysisLevel.TopologyOnly &&
                   MaterialCompositionInfluence > 0d;
            set {
                AnalysisLevel = value
                    ? DefaultAnalysisLevel
                    : TransmittedAppliedMotionAnalysisLevel.TopologyOnly;
                MaterialCompositionInfluence = value
                    ? DefaultMaterialCompositionInfluence
                    : MinimumMaterialCompositionInfluence;
            }
        }

        public bool IncludesPayload(TransmittedAppliedMotionPayload payload) {
            return (RequestedPayloads & payload) == payload;
        }

        public bool RequiresGlobeSubjectDirectField =>
            IncludesPayload(TransmittedAppliedMotionPayload.GlobeSubjectDirectField) ||
            IncludesPayload(TransmittedAppliedMotionPayload.GlobeSubjectSamples);

        public static TransmittedAppliedMotionExecutionProfile CreateDefaultReadoutDeformation() {
            return new TransmittedAppliedMotionExecutionProfile {
                RequestedPayloads = DefaultReadoutDeformationPayloads,
                AnalysisLevel = DefaultAnalysisLevel,
                MaterialCompositionInfluence = DefaultMaterialCompositionInfluence
            };
        }

        public static TransmittedAppliedMotionExecutionProfile CreateFullDiagnostics() {
            return new TransmittedAppliedMotionExecutionProfile {
                RequestedPayloads = FullDiagnosticPayloads,
                AnalysisLevel = DefaultAnalysisLevel,
                MaterialCompositionInfluence = DefaultMaterialCompositionInfluence
            };
        }

        public static TransmittedAppliedMotionExecutionProfile CreateWholePlanetField() {
            return new TransmittedAppliedMotionExecutionProfile {
                RequestedPayloads = WholePlanetFieldPayloads,
                AnalysisLevel = DefaultAnalysisLevel,
                MaterialCompositionInfluence = DefaultMaterialCompositionInfluence
            };
        }

        public static TransmittedAppliedMotionExecutionProfile Ensure(
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            return executionProfile ?? CreateFullDiagnostics();
        }

        public static TransmittedAppliedMotionExecutionProfile CreateNormalizedForExecution(
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            TransmittedAppliedMotionExecutionProfile ensured = Ensure(executionProfile);
            TransmittedAppliedMotionAnalysisLevel analysisLevel = ResolveAnalysisLevel(ensured.AnalysisLevel);
            double effectiveInfluence = ResolveEffectiveMaterialCompositionInfluence(
                analysisLevel,
                ensured.MaterialCompositionInfluence);
            return new TransmittedAppliedMotionExecutionProfile {
                RequestedPayloads = ensured.RequestedPayloads,
                AnalysisLevel = analysisLevel,
                MaterialCompositionInfluence = effectiveInfluence,
                RheologyRetentionMinimum = ensured.RheologyRetentionMinimum,
                RheologyRetentionMaximum = ensured.RheologyRetentionMaximum
            };
        }

        public static TransmittedAppliedMotionAnalysisLevel ResolveAnalysisLevel(
            TransmittedAppliedMotionAnalysisLevel analysisLevel) {
            return Enum.IsDefined(typeof(TransmittedAppliedMotionAnalysisLevel), analysisLevel)
                ? analysisLevel
                : DefaultAnalysisLevel;
        }

        public static double ResolveMaterialCompositionInfluence(double influence) {
            if (double.IsNaN(influence) || double.IsInfinity(influence)) {
                return DefaultMaterialCompositionInfluence;
            }

            double clamped = Math.Clamp(
                influence,
                MinimumMaterialCompositionInfluence,
                MaximumMaterialCompositionInfluence);
            return Math.Round(clamped / MaterialCompositionInfluenceStep) * MaterialCompositionInfluenceStep;
        }

        public static int ResolveMaterialCompositionInfluenceTenths(double influence) {
            return (int)Math.Round(ResolveMaterialCompositionInfluence(influence) * 10d);
        }

        public static double ResolveEffectiveMaterialCompositionInfluence(
            TransmittedAppliedMotionAnalysisLevel analysisLevel,
            double influence) {
            return ResolveAnalysisLevel(analysisLevel) == TransmittedAppliedMotionAnalysisLevel.TopologyOnly
                ? MinimumMaterialCompositionInfluence
                : ResolveMaterialCompositionInfluence(influence);
        }

        public static int ResolveEffectiveMaterialCompositionInfluenceTenths(
            TransmittedAppliedMotionAnalysisLevel analysisLevel,
            double influence) {
            return ResolveMaterialCompositionInfluenceTenths(
                ResolveEffectiveMaterialCompositionInfluence(analysisLevel, influence));
        }

        public static double ResolveRheologyRetentionMinimum(double minimum, double maximum) {
            return ResolveRheologyRetentionRange(minimum, maximum).Minimum;
        }

        public static double ResolveRheologyRetentionMaximum(double minimum, double maximum) {
            return ResolveRheologyRetentionRange(minimum, maximum).Maximum;
        }

        private static (double Minimum, double Maximum) ResolveRheologyRetentionRange(
            double minimum,
            double maximum) {
            if (double.IsNaN(minimum) ||
                double.IsInfinity(minimum) ||
                double.IsNaN(maximum) ||
                double.IsInfinity(maximum)) {
                return (DefaultRheologyRetentionMinimum, DefaultRheologyRetentionMaximum);
            }

            double resolvedMinimum = Math.Clamp(
                minimum,
                MinimumRheologyRetentionClampValue,
                MaximumRheologyRetentionClampValue);
            double resolvedMaximum = Math.Clamp(
                maximum,
                MinimumRheologyRetentionClampValue,
                MaximumRheologyRetentionClampValue);
            return resolvedMinimum <= resolvedMaximum
                ? (resolvedMinimum, resolvedMaximum)
                : (DefaultRheologyRetentionMinimum, DefaultRheologyRetentionMaximum);
        }
    }

    /// <summary>
    /// First-cut medium heuristics for transmitted solves. Level 1 uses only the neutral
    /// interface constants and still requires medium availability. Level 2 uses the surfaced
    /// subtype-retention constants below. Level 3 uses the named rheology-retention factors
    /// as geologically motivated heuristics, not calibrated physical constants.
    /// </summary>
    public static class TransmittedAppliedMotionMediumDefaults {
        public const double Level1NeutralInterfaceConductance = 0.25d;
        public const double Level1NeutralInterfaceRetention = 1.00d;
        public const double Level2CratonToCratonRetention = 0.95d;
        public const double Level2ContinentalToContinentalRetention = 0.82d;
        public const double Level2OceanicToOceanicRetention = 0.70d;
        public const double Level2OrogenInterfaceRetention = 0.58d;
        public const double Level2CratonContrastRetention = 0.55d;
        public const double Level2ContinentalOceanicContrastRetention = 0.62d;
        public const double Level2UnknownMaterialRetention = Level1NeutralInterfaceRetention;
        public const double Level2MinimumRetention = 0.05d;
        public const double Level2MaximumRetention = 1.00d;
        public const double Level3StrengthPreservationWeight = 0.24d;
        public const double Level3LithosphereThicknessWeight = 0.18d;
        public const double Level3ThermalPreservationWeight = 0.18d;
        public const double Level3HydrationPreservationWeight = 0.12d;
        public const double Level3StiffnessPreservationWeight = 0.14d;
        public const double Level3LowMobilityPreservationWeight = 0.14d;
        public const double Level3InterfaceContrastPenaltyWeight = 0.35d;
        public const double Level3NeutralPreservationReference = 0.50d;
        public const double Level3StrongRheologyPreservationWeight = 0.85d;
        public const double Level3WeakRheologyAttenuationWeight = 0.65d;
        public const double Level3CratonRigidityCoherenceBlend = 1.00d;
        public const double Level3CratonStableContinentalTransitionRetention = 0.78d;
    }

    /// <summary>
    /// Describes how far a transmitted source meaningfully reaches inside the propagation domain.
    /// </summary>
    public enum TransmittedAppliedMotionSourceReachKind {
        Unavailable = 0,
        LocalMarginOnly = 1,
        InteriorReach = 2,
        OtherMarginReach = 3
    }

    /// <summary>
    /// A sampled transmitted applied-motion answer at one readout-region or subject-surface location.
    /// </summary>
    public sealed class TransmittedAppliedMotionSample {
        public AppliedMotionSamplingDomain Domain { get; set; } = AppliedMotionSamplingDomain.Point;

        public string Label { get; set; }

        public int? CellIndex { get; set; }

        public Double3 Position { get; set; } = Double3.forward;

        public Double3 DirectAppliedMotionCmPerYear { get; set; } = Double3.zero;

        public Double3 AppliedMotionCmPerYear { get; set; } = Double3.zero;

        public double AppliedMotionMagnitudeCmPerYear { get; set; }

        public Double3 AppliedMotionDirection { get; set; } = Double3.zero;

        public string DiagnosticMessage { get; set; }

        public List<TransmittedAppliedMotionContribution> Contributions { get; } = new();

        public double DirectAppliedMotionMagnitudeCmPerYear => DirectAppliedMotionCmPerYear.magnitude;
    }

    /// <summary>
    /// Compact aggregate metrics for a transmitted applied-motion result.
    /// </summary>
    public sealed class TransmittedAppliedMotionSummary {
        public TransmittedAppliedMotionAnalysisLevel AnalysisLevel { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel;

        public double MaterialCompositionInfluence { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultMaterialCompositionInfluence;

        public double RheologyRetentionMinimum { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum;

        public double RheologyRetentionMaximum { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum;

        public int SampleCount { get; set; }

        public int SourceCount { get; set; }

        public int ContributingSampleCount { get; set; }

        public int ContributingSourceCount { get; set; }

        public int InactiveSourceCount { get; set; }

        public int FilteredSourceCount { get; set; }

        public int UnsupportedSourceCount { get; set; }

        public double PeakAppliedMotionCmPerYear { get; set; }

        public double MeanAppliedMotionCmPerYear { get; set; }

        public int PropagationCellCount { get; set; }

        public int ExternalPropagationCellCount { get; set; }

        public int PropagationCellsWithMediumCount { get; set; }

        public int PropagationCellsMissingMediumCount { get; set; }
    }

    /// <summary>
    /// Aggregate provenance for one source across a transmitted field.
    /// </summary>
    public sealed class TransmittedAppliedMotionSourceSummary {
        public AppliedMotionSourceHandle Source { get; set; }

        public AppliedMotionContributionStatus Status { get; set; } = AppliedMotionContributionStatus.FilteredOut;

        public TransmittedAppliedMotionSourceReachKind ReachKind { get; set; } =
            TransmittedAppliedMotionSourceReachKind.Unavailable;

        public int ContributingSampleCount { get; set; }

        public int ReachedInteriorCellCount { get; set; }

        public int ReachedOtherMarginBoundaryCellCount { get; set; }

        public int DirectBoundarySeedCellCount { get; set; }

        public double PeakAppliedMotionCmPerYear { get; set; }

        public string DiagnosticMessage { get; set; }
    }

    /// <summary>
    /// Canonical transmitted applied-motion response for one evaluation request.
    /// Readout-scoped and globe-subject sample surfaces stay separate so callers do not have to
    /// infer scope from one ambiguous transmitted field.
    /// </summary>
    public sealed class TransmittedAppliedMotionResult {
        public AppliedMotionTargetContext TargetContext { get; set; }

        public AppliedMotionSamplingContext SamplingContext { get; set; }

        public TransmittedAppliedMotionExecutionProfile ExecutionProfile { get; set; } =
            TransmittedAppliedMotionExecutionProfile.CreateFullDiagnostics();

        public TransmittedAppliedMotionPayload MaterializedPayloads { get; set; } =
            TransmittedAppliedMotionPayload.None;

        public DirectAppliedMotionResult ReadoutDirectField { get; set; }

        public DirectAppliedMotionResult GlobeSubjectDirectField { get; set; }

        public TransmittedAppliedMotionPropagationDomain PropagationDomain { get; set; }

        public List<AppliedMotionSourceHandle> DiscoveredSources { get; } = new();

        public List<TransmittedAppliedMotionSourceSummary> SourceSummaries { get; } = new();

        public List<TransmittedAppliedMotionSample> ReadoutSamples { get; } = new();

        public List<TransmittedAppliedMotionSample> ReadoutSupportSamples { get; } = new();

        public List<TransmittedAppliedMotionSample> GlobeSubjectSamples { get; } = new();

        public TransmittedAppliedMotionSummary ReadoutSummary { get; set; } = new();

        public TransmittedAppliedMotionSummary GlobeSubjectSummary { get; set; } = new();

        public bool HasPayload(TransmittedAppliedMotionPayload payload) {
            return (MaterializedPayloads & payload) == payload;
        }

        public void MarkPayloadMaterialized(TransmittedAppliedMotionPayload payload) {
            MaterializedPayloads |= payload;
        }

        public void RebuildSummaries() {
            if (HasPayload(TransmittedAppliedMotionPayload.ReadoutSamples)) {
                RebuildSummary(ReadoutSamples, ReadoutSummary);
                MarkPayloadMaterialized(TransmittedAppliedMotionPayload.ReadoutSummary);
            }

            if (HasPayload(TransmittedAppliedMotionPayload.GlobeSubjectSamples)) {
                RebuildSummary(GlobeSubjectSamples, GlobeSubjectSummary);
                MarkPayloadMaterialized(TransmittedAppliedMotionPayload.GlobeSubjectSummary);
            }
        }

        private void RebuildSummary(
            IReadOnlyList<TransmittedAppliedMotionSample> samples,
            TransmittedAppliedMotionSummary summary) {
            summary ??= new TransmittedAppliedMotionSummary();
            ApplyExecutionProfileToSummary(summary);

            HashSet<string> contributingSources = new();
            HashSet<string> inactiveSources = new();
            HashSet<string> filteredSources = new();
            HashSet<string> unsupportedSources = new();

            double magnitudeSum = 0d;

            summary.SampleCount = samples?.Count ?? 0;
            summary.SourceCount = DiscoveredSources.Count;
            summary.ContributingSampleCount = 0;
            summary.PeakAppliedMotionCmPerYear = 0d;
            summary.MeanAppliedMotionCmPerYear = 0d;

            if (samples == null) {
                summary.ContributingSourceCount = 0;
                summary.InactiveSourceCount = 0;
                summary.FilteredSourceCount = 0;
                summary.UnsupportedSourceCount = 0;
                summary.PropagationCellCount = PropagationDomain?.CellIndices?.Count ?? 0;
                summary.ExternalPropagationCellCount = PropagationDomain?.ExternalCellCount ?? 0;
                summary.PropagationCellsWithMediumCount = PropagationDomain?.MaterialMap?.Count ?? 0;
                summary.PropagationCellsMissingMediumCount = PropagationDomain != null
                    ? Math.Max(0, summary.PropagationCellCount - summary.PropagationCellsWithMediumCount)
                    : 0;
                return;
            }

            foreach (TransmittedAppliedMotionSample sample in samples) {
                double magnitude = sample.AppliedMotionMagnitudeCmPerYear;
                if (magnitude > Double3.kEpsilon) {
                    summary.ContributingSampleCount++;
                    magnitudeSum += magnitude;
                    if (magnitude > summary.PeakAppliedMotionCmPerYear) {
                        summary.PeakAppliedMotionCmPerYear = magnitude;
                    }
                }

                foreach (TransmittedAppliedMotionContribution contribution in sample.Contributions) {
                    if (contribution?.Source == null || string.IsNullOrEmpty(contribution.Source.SourceId)) {
                        continue;
                    }

                    switch (contribution.Status) {
                        case AppliedMotionContributionStatus.Contributed:
                            if (contribution.IsContributing) {
                                contributingSources.Add(contribution.Source.SourceId);
                            }
                            break;
                        case AppliedMotionContributionStatus.InactiveAtTime:
                            inactiveSources.Add(contribution.Source.SourceId);
                            break;
                        case AppliedMotionContributionStatus.FilteredOut:
                        case AppliedMotionContributionStatus.OutsideInfluence:
                            filteredSources.Add(contribution.Source.SourceId);
                            break;
                        case AppliedMotionContributionStatus.UnsupportedSourceKind:
                        case AppliedMotionContributionStatus.TransmissionUnavailable:
                            unsupportedSources.Add(contribution.Source.SourceId);
                            break;
                    }
                }
            }

            summary.ContributingSourceCount = contributingSources.Count;
            summary.InactiveSourceCount = inactiveSources.Count;
            summary.FilteredSourceCount = filteredSources.Count;
            summary.UnsupportedSourceCount = unsupportedSources.Count;

            if (summary.ContributingSampleCount > 0) {
                summary.MeanAppliedMotionCmPerYear = magnitudeSum / summary.ContributingSampleCount;
            }

            summary.PropagationCellCount = PropagationDomain?.CellIndices?.Count ?? 0;
            summary.ExternalPropagationCellCount = PropagationDomain?.ExternalCellCount ?? 0;
            summary.PropagationCellsWithMediumCount = PropagationDomain?.MaterialMap?.Count ?? 0;
            summary.PropagationCellsMissingMediumCount = PropagationDomain != null
                ? Math.Max(0, summary.PropagationCellCount - summary.PropagationCellsWithMediumCount)
                : 0;
        }

        private void ApplyExecutionProfileToSummary(TransmittedAppliedMotionSummary summary) {
            if (summary == null) {
                return;
            }

            TransmittedAppliedMotionExecutionProfile profile =
                TransmittedAppliedMotionExecutionProfile.Ensure(ExecutionProfile);
            TransmittedAppliedMotionAnalysisLevel analysisLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(profile.AnalysisLevel);
            summary.AnalysisLevel = analysisLevel;
            summary.MaterialCompositionInfluence =
                TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                    analysisLevel,
                    profile.MaterialCompositionInfluence);
            summary.RheologyRetentionMinimum =
                profile.RheologyRetentionMinimum;
            summary.RheologyRetentionMaximum =
                profile.RheologyRetentionMaximum;
        }
    }
}
