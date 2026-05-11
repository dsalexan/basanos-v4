using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Analysis;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Planet;

namespace Basanos.Runtime.Features.Kinematics.AppliedMotion {
    /// <summary>
    /// Canonical runtime owner for transmitted applied-motion evaluation.
    /// This service builds the physical propagation domain, loads planet-medium data for all
    /// relevant cells, and delegates the through-medium math to a transmitted model.
    /// </summary>
    public sealed class TransmittedAppliedMotionService {
        private const int PropagationDirectFieldCacheCapacity = 8;
        private static readonly object PropagationDirectFieldCacheLock = new();
        private static readonly Dictionary<PropagationDirectFieldCacheKey, DirectAppliedMotionResult> CachedPropagationDirectFields = new();
        private static readonly LinkedList<PropagationDirectFieldCacheKey> PropagationDirectFieldCacheOrder = new();

        private readonly DirectAppliedMotionService _directService = new();
        private readonly ITransmittedAppliedMotionModel _model;

        public TransmittedAppliedMotionService(ITransmittedAppliedMotionModel model = null) {
            _model = model ?? new PropagationDomainTransmittedAppliedMotionModel();
        }

        public AppliedMotionSamplingContext CreateSamplingContext(AnalysisContext context, Feature targetFeature) {
            return AppliedMotionSamplingContext.Ensure(_directService.CreateSamplingContext(context, targetFeature));
        }

        public AppliedMotionSharedContext CreateSharedContext(
            Feature targetFeature,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = null) {
            return _directService.CreateSharedContext(targetFeature, context, discoveredSources);
        }

        public AppliedMotionTargetContext CreateTargetContext(Feature targetFeature, AppliedMotionSamplingContext context) {
            return _directService.CreateTargetContext(targetFeature, AppliedMotionSamplingContext.Ensure(context));
        }

        public AppliedMotionSamplingContext CreatePlanetSamplingContext(AnalysisContext context) {
            return AppliedMotionSamplingContext.Ensure(_directService.CreatePlanetSamplingContext(context));
        }

        public AppliedMotionTargetContext CreatePlanetTargetContext(AppliedMotionSamplingContext context) {
            return _directService.CreatePlanetTargetContext(AppliedMotionSamplingContext.Ensure(context));
        }

        public AppliedMotionSharedContext CreatePlanetSharedContext(
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = null) {
            return _directService.CreatePlanetSharedContext(context, discoveredSources);
        }

        public TransmittedAppliedMotionSample EvaluateAtPoint(
            Double3 position,
            Feature targetFeature,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = null,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            AppliedMotionSharedContext sharedContext = CreateSharedContext(targetFeature, context, discoveredSources);
            AppliedMotionSamplingContext ensuredContext = sharedContext.SamplingContext;
            AppliedMotionTargetContext targetContext = sharedContext.TargetContext;
            List<AppliedMotionSourceHandle> sources = ResolveSources(sharedContext, targetContext, ensuredContext);

            DirectAppliedMotionSample directSample = _directService.EvaluateAtPoint(
                position,
                targetFeature,
                ensuredContext,
                sources);

            DirectAppliedMotionResult sampleDirectField = BuildSingleSampleDirectField(
                directSample,
                targetContext,
                ensuredContext,
                sources);

            TransmittedAppliedMotionResult transmittedField =
                EvaluateFields(
                    sampleDirectField,
                    targetContext,
                    ensuredContext,
                    sources,
                    executionProfile,
                    includeGlobeSubjectField: false);
            return transmittedField.ReadoutSamples.Count > 0 ? transmittedField.ReadoutSamples[0] : null;
        }

        public TransmittedAppliedMotionSample EvaluateAtPoint(
            Double3 position,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            AppliedMotionSamplingContext ensuredContext = AppliedMotionSamplingContext.Ensure(context);
            List<AppliedMotionSourceHandle> sources = discoveredSources != null
                ? new List<AppliedMotionSourceHandle>(discoveredSources)
                : new List<AppliedMotionSourceHandle>();

            DirectAppliedMotionSample directSample = _directService.EvaluateAtPoint(
                position,
                ensuredContext,
                sources);

            DirectAppliedMotionResult sampleDirectField = BuildSingleSampleDirectField(
                directSample,
                null,
                ensuredContext,
                sources);
            TransmittedAppliedMotionResult transmittedField =
                EvaluateFields(
                    sampleDirectField,
                    null,
                    ensuredContext,
                    sources,
                    executionProfile,
                    includeGlobeSubjectField: false);
            return transmittedField.ReadoutSamples.Count > 0 ? transmittedField.ReadoutSamples[0] : null;
        }

        public TransmittedAppliedMotionResult EvaluateForCells(
            AppliedMotionTargetContext targetContext,
            IEnumerable<int> cellIndices,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = null,
            TransmittedAppliedMotionExecutionProfile executionProfile = null,
            AppliedMotionSamplingDomain sampleDomain = AppliedMotionSamplingDomain.Cell) {
            AppliedMotionSamplingContext ensuredContext = AppliedMotionSamplingContext.Ensure(context);
            List<AppliedMotionSourceHandle> sources = ResolveSources(null, targetContext, ensuredContext, discoveredSources);

            DirectAppliedMotionResult sampleDirectField = _directService.EvaluateForCells(
                targetContext,
                cellIndices,
                ensuredContext,
                sources,
                sampleDomain);

            return EvaluateFields(sampleDirectField, targetContext, ensuredContext, sources, executionProfile);
        }

        public TransmittedAppliedMotionResult EvaluateForCells(
            AppliedMotionSharedContext sharedContext,
            IEnumerable<int> cellIndices,
            DirectAppliedMotionResult sampleDirectField = null,
            TransmittedAppliedMotionExecutionProfile executionProfile = null,
            AppliedMotionSamplingDomain sampleDomain = AppliedMotionSamplingDomain.Cell) {
            AppliedMotionSamplingContext ensuredContext =
                AppliedMotionSamplingContext.Ensure(sharedContext?.SamplingContext);
            AppliedMotionTargetContext targetContext = sharedContext?.TargetContext;
            List<AppliedMotionSourceHandle> sources = ResolveSources(sharedContext, targetContext, ensuredContext);

            sampleDirectField ??= _directService.EvaluateForCells(
                targetContext,
                cellIndices,
                ensuredContext,
                sources,
                sampleDomain);

            return EvaluateFields(sampleDirectField, targetContext, ensuredContext, sources, executionProfile);
        }

        public TransmittedAppliedMotionResult SampleFeatureInterior(
            Feature targetFeature,
            AppliedMotionSamplingContext context,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            AppliedMotionSharedContext sharedContext = CreateSharedContext(targetFeature, context);
            return SampleFeatureInterior(sharedContext, null, executionProfile);
        }

        public TransmittedAppliedMotionResult SampleFeatureInterior(
            AppliedMotionSharedContext sharedContext,
            DirectAppliedMotionResult readoutDirectField = null,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            AppliedMotionSamplingContext ensuredContext =
                AppliedMotionSamplingContext.Ensure(sharedContext?.SamplingContext);
            AppliedMotionTargetContext targetContext = sharedContext?.TargetContext;
            if (targetContext?.TargetCells?.Set == null) {
                return CreateEmptyResult(
                    targetContext,
                    ensuredContext,
                    readoutDirectField,
                    TransmittedAppliedMotionExecutionProfile.CreateNormalizedForExecution(executionProfile));
            }

            return EvaluateForCells(
                sharedContext,
                targetContext.TargetCells.Set,
                readoutDirectField,
                executionProfile,
                sampleDomain: AppliedMotionSamplingDomain.FeatureInterior);
        }

        public TransmittedAppliedMotionResult SampleFeatureBoundary(
            Feature targetFeature,
            AppliedMotionSamplingContext context,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            AppliedMotionSharedContext sharedContext = CreateSharedContext(targetFeature, context);
            return SampleFeatureBoundary(sharedContext, executionProfile);
        }

        public TransmittedAppliedMotionResult SampleFeatureBoundary(
            AppliedMotionSharedContext sharedContext,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            AppliedMotionSamplingContext ensuredContext =
                AppliedMotionSamplingContext.Ensure(sharedContext?.SamplingContext);
            AppliedMotionTargetContext targetContext = sharedContext?.TargetContext;
            if (targetContext?.BoundaryCellIndices == null) {
                return CreateEmptyResult(
                    targetContext,
                    ensuredContext,
                    null,
                    TransmittedAppliedMotionExecutionProfile.CreateNormalizedForExecution(executionProfile));
            }

            return EvaluateForCells(
                sharedContext,
                targetContext.BoundaryCellIndices,
                executionProfile: executionProfile,
                sampleDomain: AppliedMotionSamplingDomain.FeatureBoundary);
        }

        public TransmittedAppliedMotionResult SampleFeatureHalo(
            Feature targetFeature,
            double haloWidthKm,
            AppliedMotionSamplingContext context,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            AppliedMotionSharedContext sharedContext = CreateSharedContext(targetFeature, context);
            return SampleFeatureHalo(sharedContext, haloWidthKm, executionProfile);
        }

        public TransmittedAppliedMotionResult SampleFeatureHalo(
            AppliedMotionSharedContext sharedContext,
            double haloWidthKm,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            AppliedMotionSamplingContext ensuredContext =
                AppliedMotionSamplingContext.Ensure(sharedContext?.SamplingContext);
            AppliedMotionTargetContext targetContext = sharedContext?.TargetContext;
            if (targetContext?.TargetCells?.Dual == null || haloWidthKm <= 0d) {
                return CreateEmptyResult(
                    targetContext,
                    ensuredContext,
                    null,
                    TransmittedAppliedMotionExecutionProfile.CreateNormalizedForExecution(executionProfile));
            }

            HashSet<int> haloCells = BuildHaloCellSet(targetContext, haloWidthKm);
            return EvaluateForCells(
                sharedContext,
                haloCells,
                executionProfile: executionProfile,
                sampleDomain: AppliedMotionSamplingDomain.FeatureHalo);
        }

        public TransmittedAppliedMotionResult SamplePlanet(
            AnalysisContext context,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            return SamplePlanet(CreatePlanetSamplingContext(context), executionProfile);
        }

        public TransmittedAppliedMotionResult SamplePlanet(
            AppliedMotionSamplingContext context,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            AppliedMotionSamplingContext ensuredContext = AppliedMotionSamplingContext.Ensure(context);
            AppliedMotionTargetContext targetContext = CreatePlanetTargetContext(ensuredContext);
            TransmittedAppliedMotionExecutionProfile ensuredExecutionProfile =
                TransmittedAppliedMotionExecutionProfile.CreateNormalizedForExecution(
                    executionProfile ?? TransmittedAppliedMotionExecutionProfile.CreateWholePlanetField());
            if (targetContext?.TargetCells?.Dual == null) {
                return CreateEmptyResult(targetContext, ensuredContext, null, ensuredExecutionProfile);
            }

            List<AppliedMotionSourceHandle> sources = _directService.DiscoverSourcesForPlanet(ensuredContext);
            DirectAppliedMotionResult planetDirectField = _directService.EvaluateForCells(
                targetContext,
                EnumerateAllCellIndices(targetContext.TargetCells.Dual),
                ensuredContext,
                sources,
                AppliedMotionSamplingDomain.Planet);

            return EvaluateFields(
                planetDirectField,
                targetContext,
                ensuredContext,
                sources,
                ensuredExecutionProfile,
                includeGlobeSubjectField: false);
        }

        private TransmittedAppliedMotionResult EvaluateFields(
            DirectAppliedMotionResult sampleDirectField,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext samplingContext,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources,
            TransmittedAppliedMotionExecutionProfile executionProfile,
            bool includeGlobeSubjectField = true) {
            TransmittedAppliedMotionExecutionProfile ensuredExecutionProfile =
                TransmittedAppliedMotionExecutionProfile.CreateNormalizedForExecution(executionProfile);
            if (sampleDirectField == null) {
                return CreateEmptyResult(targetContext, samplingContext, null, ensuredExecutionProfile);
            }

            AppliedMotionSamplingContext ensuredContext =
                AppliedMotionSamplingContext.Ensure(samplingContext ?? sampleDirectField.SamplingContext);
            sampleDirectField.SamplingContext = ensuredContext;

            AppliedMotionTargetContext effectiveTargetContext = targetContext ?? sampleDirectField.TargetContext;
            TransmittedAppliedMotionPropagationDomain propagationDomain =
                TransmittedAppliedMotionPropagationDomainBuilder.Build(
                    effectiveTargetContext,
                    sampleDirectField,
                    ensuredContext,
                    ensuredExecutionProfile);
            DirectAppliedMotionResult propagationDirectField =
                BuildPropagationDirectField(
                    effectiveTargetContext,
                    propagationDomain,
                    ensuredContext,
                    discoveredSources,
                    sampleDirectField,
                    ensuredExecutionProfile) ?? sampleDirectField;
            propagationDirectField.SamplingContext = ensuredContext;
            bool needsReadoutSupportField =
                ensuredExecutionProfile.IncludesPayload(TransmittedAppliedMotionPayload.ReadoutSupportSamples);
            DirectAppliedMotionResult readoutSupportDirectField = needsReadoutSupportField
                ? BuildReadoutSupportDirectField(
                    effectiveTargetContext,
                    ensuredContext,
                    discoveredSources)
                : null;
            if (readoutSupportDirectField != null) {
                readoutSupportDirectField.SamplingContext = ensuredContext;
            }

            bool needsGlobeSubjectDirectField = includeGlobeSubjectField &&
                ensuredExecutionProfile.RequiresGlobeSubjectDirectField;
            DirectAppliedMotionResult globeSubjectDirectField = needsGlobeSubjectDirectField
                ? BuildGlobeSubjectDirectField(
                    effectiveTargetContext,
                    ensuredContext,
                    discoveredSources)
                : null;
            if (globeSubjectDirectField != null) {
                globeSubjectDirectField.SamplingContext = ensuredContext;
            }

            return _model.Evaluate(new TransmittedAppliedMotionModelContext {
                SampleDirectField = sampleDirectField,
                ReadoutSupportDirectField = readoutSupportDirectField,
                GlobeSubjectDirectField = globeSubjectDirectField,
                PropagationDirectField = propagationDirectField,
                ExecutionProfile = ensuredExecutionProfile,
                PropagationDomain = propagationDomain
            });
        }

        private DirectAppliedMotionResult BuildPropagationDirectField(
            AppliedMotionTargetContext targetContext,
            TransmittedAppliedMotionPropagationDomain propagationDomain,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources,
            DirectAppliedMotionResult knownReadoutDirectField,
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            if (targetContext?.TargetCells?.Dual == null ||
                propagationDomain?.CellIndices == null ||
                propagationDomain.CellIndices.Count == 0) {
                return null;
            }

            PropagationDirectFieldCacheKey cacheKey =
                PropagationDirectFieldCacheKey.FromInputs(
                    targetContext,
                    propagationDomain,
                    context,
                    discoveredSources,
                    executionProfile);
            if (TryGetCachedPropagationDirectField(cacheKey, out DirectAppliedMotionResult cachedField)) {
                return cachedField;
            }

            DirectAppliedMotionResult propagationDirectField = _directService.EvaluateForCells(
                targetContext,
                propagationDomain.CellIndices,
                context,
                discoveredSources,
                AppliedMotionSamplingDomain.PropagationDomain,
                knownReadoutDirectField);
            CachePropagationDirectField(cacheKey, propagationDirectField);
            return propagationDirectField;
        }

        private DirectAppliedMotionResult BuildGlobeSubjectDirectField(
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources) {
            Dual dual = targetContext?.TargetCells?.Dual;
            if (dual == null) {
                return null;
            }

            return _directService.EvaluateForCells(
                targetContext,
                EnumerateAllCellIndices(dual),
                context,
                discoveredSources,
                AppliedMotionSamplingDomain.Cell);
        }

        private DirectAppliedMotionResult BuildReadoutSupportDirectField(
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources) {
            HashSet<int> supportCells = BuildReadoutSupportCellSet(targetContext);
            if (supportCells.Count == 0) {
                return null;
            }

            return _directService.EvaluateForCells(
                targetContext,
                supportCells,
                context,
                discoveredSources,
                AppliedMotionSamplingDomain.FeatureHalo);
        }

        private List<AppliedMotionSourceHandle> ResolveSources(
            AppliedMotionSharedContext sharedContext,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = null) {
            if (discoveredSources != null) {
                return new List<AppliedMotionSourceHandle>(discoveredSources);
            }

            if (sharedContext?.DiscoveredSources != null && sharedContext.DiscoveredSources.Count > 0) {
                return new List<AppliedMotionSourceHandle>(sharedContext.DiscoveredSources);
            }

            if (targetContext == null) {
                return new List<AppliedMotionSourceHandle>();
            }

            return _directService.DiscoverSourcesForTarget(targetContext, context);
        }

        private static TransmittedAppliedMotionResult CreateEmptyResult(
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context,
            DirectAppliedMotionResult directField = null,
            TransmittedAppliedMotionExecutionProfile executionProfile = null) {
            return new TransmittedAppliedMotionResult {
                TargetContext = targetContext ?? directField?.TargetContext,
                SamplingContext = context ?? directField?.SamplingContext,
                ExecutionProfile = TransmittedAppliedMotionExecutionProfile.CreateNormalizedForExecution(executionProfile),
                ReadoutDirectField = directField
            };
        }

        private static DirectAppliedMotionResult BuildSingleSampleDirectField(
            DirectAppliedMotionSample sample,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources) {
            DirectAppliedMotionResult result = new() {
                TargetContext = targetContext,
                SamplingContext = context
            };

            if (discoveredSources != null) {
                result.DiscoveredSources.AddRange(discoveredSources);
            }

            if (sample != null) {
                EnsureSampleCellIndex(sample, targetContext, context);

                if (result.DiscoveredSources.Count == 0) {
                    foreach (DirectAppliedMotionContribution contribution in sample.Contributions) {
                        if (contribution?.Source != null) {
                            result.DiscoveredSources.Add(contribution.Source);
                        }
                    }
                }

                result.Samples.Add(sample);
            }

            result.RebuildSummary();
            return result;
        }

        private static void EnsureSampleCellIndex(
            DirectAppliedMotionSample sample,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext context) {
            if (sample == null || sample.CellIndex.HasValue) {
                return;
            }

            int resolution = context?.Resolution ?? 0;
            Dual dual = targetContext?.TargetCells?.Dual ?? (resolution > 0 ? Builder.GetOrBuild(resolution) : null);
            Cell closestCell = dual?.GetClosestCell(sample.Position);
            if (closestCell != null) {
                sample.CellIndex = closestCell.Index;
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

        private static HashSet<int> BuildReadoutSupportCellSet(AppliedMotionTargetContext targetContext) {
            HashSet<int> supportCells = new();
            if (targetContext?.TargetCells?.Dual == null || targetContext.TargetCells.Set == null) {
                return supportCells;
            }

            Dual dual = targetContext.TargetCells.Dual;
            IReadOnlyList<int> boundaryCells = targetContext.BoundaryCellIndices;
            IEnumerable<int> seedCells = boundaryCells != null && boundaryCells.Count > 0
                ? boundaryCells
                : targetContext.TargetCells.Set;

            foreach (int readoutCellIndex in seedCells) {
                int[] neighbours = dual.Neighbourhood[readoutCellIndex];
                if (neighbours == null) {
                    continue;
                }

                foreach (int neighbourCellIndex in neighbours) {
                    if (!targetContext.TargetCells.Set.Contains(neighbourCellIndex)) {
                        supportCells.Add(neighbourCellIndex);
                    }
                }
            }

            return supportCells;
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

        private static bool TryGetCachedPropagationDirectField(
            PropagationDirectFieldCacheKey cacheKey,
            out DirectAppliedMotionResult directField) {
            lock (PropagationDirectFieldCacheLock) {
                if (!CachedPropagationDirectFields.TryGetValue(cacheKey, out directField)) {
                    return false;
                }

                MovePropagationDirectFieldCacheKeyToTail(cacheKey);
                return true;
            }
        }

        private static void CachePropagationDirectField(
            PropagationDirectFieldCacheKey cacheKey,
            DirectAppliedMotionResult directField) {
            if (directField == null) {
                return;
            }

            lock (PropagationDirectFieldCacheLock) {
                CachedPropagationDirectFields[cacheKey] = directField;
                MovePropagationDirectFieldCacheKeyToTail(cacheKey);
                if (PropagationDirectFieldCacheOrder.Find(cacheKey) == null) {
                    PropagationDirectFieldCacheOrder.AddLast(cacheKey);
                }

                TrimPropagationDirectFieldCacheIfNeeded();
            }
        }

        private static void MovePropagationDirectFieldCacheKeyToTail(PropagationDirectFieldCacheKey cacheKey) {
            LinkedListNode<PropagationDirectFieldCacheKey> node = PropagationDirectFieldCacheOrder.Find(cacheKey);
            if (node == null || node == PropagationDirectFieldCacheOrder.Last) {
                return;
            }

            PropagationDirectFieldCacheOrder.Remove(node);
            PropagationDirectFieldCacheOrder.AddLast(node);
        }

        private static void TrimPropagationDirectFieldCacheIfNeeded() {
            while (PropagationDirectFieldCacheOrder.Count > PropagationDirectFieldCacheCapacity) {
                LinkedListNode<PropagationDirectFieldCacheKey> oldestNode = PropagationDirectFieldCacheOrder.First;
                if (oldestNode == null) {
                    return;
                }

                CachedPropagationDirectFields.Remove(oldestNode.Value);
                PropagationDirectFieldCacheOrder.RemoveFirst();
            }
        }

        private readonly struct PropagationDirectFieldCacheKey : IEquatable<PropagationDirectFieldCacheKey> {
        public PropagationDirectFieldCacheKey(
            string targetFeatureId,
            string propagationFeatureId,
            int resolution,
            TransmittedAppliedMotionAnalysisLevel analysisLevel,
            long timeMaBits,
            long durationMyrBits,
            int subductionConvergenceOverrideHash,
            int sourceSetHash,
            int propagationDomainHash,
            int materialCompositionInfluenceTenths,
            int rheologyRetentionMinimumThousandths,
            int rheologyRetentionMaximumThousandths) {
            TargetFeatureId = targetFeatureId;
            PropagationFeatureId = propagationFeatureId;
            Resolution = resolution;
            AnalysisLevel = analysisLevel;
            TimeMaBits = timeMaBits;
            DurationMyrBits = durationMyrBits;
            SubductionConvergenceOverrideHash = subductionConvergenceOverrideHash;
            SourceSetHash = sourceSetHash;
            PropagationDomainHash = propagationDomainHash;
            MaterialCompositionInfluenceTenths = materialCompositionInfluenceTenths;
            RheologyRetentionMinimumThousandths = rheologyRetentionMinimumThousandths;
            RheologyRetentionMaximumThousandths = rheologyRetentionMaximumThousandths;
        }

            public string TargetFeatureId { get; }

            public string PropagationFeatureId { get; }

            public int Resolution { get; }

        public TransmittedAppliedMotionAnalysisLevel AnalysisLevel { get; }

            public long TimeMaBits { get; }

            public long DurationMyrBits { get; }

        public int SubductionConvergenceOverrideHash { get; }

        public int SourceSetHash { get; }

        public int PropagationDomainHash { get; }

        public int MaterialCompositionInfluenceTenths { get; }

        public int RheologyRetentionMinimumThousandths { get; }

        public int RheologyRetentionMaximumThousandths { get; }

        public static PropagationDirectFieldCacheKey FromInputs(
            AppliedMotionTargetContext targetContext,
            TransmittedAppliedMotionPropagationDomain propagationDomain,
            AppliedMotionSamplingContext samplingContext,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources,
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            AppliedMotionSamplingContext ensuredContext =
                AppliedMotionSamplingContext.Ensure(samplingContext);
            TransmittedAppliedMotionExecutionProfile profile =
                TransmittedAppliedMotionExecutionProfile.Ensure(executionProfile);
            TransmittedAppliedMotionAnalysisLevel analysisLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(profile.AnalysisLevel);
            int materialCompositionInfluenceTenths =
                TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluenceTenths(
                    analysisLevel,
                    profile.MaterialCompositionInfluence);
            int rheologyRetentionMinimumThousandths = analysisLevel ==
                TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention &&
                materialCompositionInfluenceTenths > 0
                    ? ResolveRheologyRetentionThousandths(
                        TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMinimum(
                            profile.RheologyRetentionMinimum,
                            profile.RheologyRetentionMaximum))
                    : 0;
            int rheologyRetentionMaximumThousandths = analysisLevel ==
                TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention &&
                materialCompositionInfluenceTenths > 0
                    ? ResolveRheologyRetentionThousandths(
                        TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMaximum(
                            profile.RheologyRetentionMinimum,
                            profile.RheologyRetentionMaximum))
                    : 0;
            return new PropagationDirectFieldCacheKey(
                targetContext?.TargetFeature?.ID,
                targetContext?.PropagationFeature?.ID,
                ensuredContext.Resolution,
                analysisLevel,
                BitConverter.DoubleToInt64Bits(ensuredContext.ResolveTimeMa()),
                BitConverter.DoubleToInt64Bits(ensuredContext.DurationMyr),
                ensuredContext.GetSubductionConvergenceRateOverrideHash(),
                HashSourceSet(discoveredSources),
                HashPropagationDomain(propagationDomain),
                materialCompositionInfluenceTenths,
                rheologyRetentionMinimumThousandths,
                rheologyRetentionMaximumThousandths);
        }

            public bool Equals(PropagationDirectFieldCacheKey other) {
                return string.Equals(TargetFeatureId, other.TargetFeatureId, StringComparison.Ordinal) &&
                    string.Equals(PropagationFeatureId, other.PropagationFeatureId, StringComparison.Ordinal) &&
                Resolution == other.Resolution &&
                AnalysisLevel == other.AnalysisLevel &&
                TimeMaBits == other.TimeMaBits &&
                DurationMyrBits == other.DurationMyrBits &&
                SubductionConvergenceOverrideHash == other.SubductionConvergenceOverrideHash &&
                SourceSetHash == other.SourceSetHash &&
                PropagationDomainHash == other.PropagationDomainHash &&
                MaterialCompositionInfluenceTenths == other.MaterialCompositionInfluenceTenths &&
                RheologyRetentionMinimumThousandths == other.RheologyRetentionMinimumThousandths &&
                RheologyRetentionMaximumThousandths == other.RheologyRetentionMaximumThousandths;
            }

            public override bool Equals(object obj) {
                return obj is PropagationDirectFieldCacheKey other && Equals(other);
            }

            public override int GetHashCode() {
                HashCode hash = new();
                AddNullableString(ref hash, TargetFeatureId);
                AddNullableString(ref hash, PropagationFeatureId);
                hash.Add(Resolution);
                hash.Add(AnalysisLevel);
                hash.Add(TimeMaBits);
            hash.Add(DurationMyrBits);
            hash.Add(SubductionConvergenceOverrideHash);
            hash.Add(SourceSetHash);
            hash.Add(PropagationDomainHash);
            hash.Add(MaterialCompositionInfluenceTenths);
            hash.Add(RheologyRetentionMinimumThousandths);
            hash.Add(RheologyRetentionMaximumThousandths);
            return hash.ToHashCode();
        }

            private static int ResolveRheologyRetentionThousandths(double value) {
                return (int)Math.Round(Math.Clamp(value, 0d, 1d) * 1000d);
            }

            private static void AddNullableString(ref HashCode hash, string value) {
                hash.Add(value != null);
                if (value != null) {
                    hash.Add(value, StringComparer.Ordinal);
                }
            }

            private static int HashSourceSet(IReadOnlyList<AppliedMotionSourceHandle> discoveredSources) {
                HashCode hash = new();
                if (discoveredSources == null || discoveredSources.Count == 0) {
                    return hash.ToHashCode();
                }

                List<SourceCacheFingerprint> fingerprints = new(discoveredSources.Count);
                for (int index = 0; index < discoveredSources.Count; index++) {
                    AppliedMotionSourceHandle source = discoveredSources[index];
                    fingerprints.Add(new SourceCacheFingerprint(
                        source?.SourceId ?? string.Empty,
                        HashSource(source)));
                }

                fingerprints.Sort(CompareSourceCacheFingerprints);
                hash.Add(fingerprints.Count);
                for (int index = 0; index < fingerprints.Count; index++) {
                    SourceCacheFingerprint fingerprint = fingerprints[index];
                    hash.Add(fingerprint.SourceId, StringComparer.Ordinal);
                    hash.Add(fingerprint.Hash);
                }

                return hash.ToHashCode();
            }

            private static int CompareSourceCacheFingerprints(
                SourceCacheFingerprint first,
                SourceCacheFingerprint second) {
                int idComparison = string.Compare(first.SourceId, second.SourceId, StringComparison.Ordinal);
                return idComparison != 0
                    ? idComparison
                    : first.Hash.CompareTo(second.Hash);
            }

            private static int HashSource(AppliedMotionSourceHandle source) {
                HashCode hash = new();
                if (source == null) {
                    return hash.ToHashCode();
                }

                AddNullableString(ref hash, source.SourceId);
                hash.Add(source.SourceFeatureType);
                hash.Add(source.Kind);

                Feature feature = source.SourceFeature;
                if (feature != null) {
                    hash.Add(BitConverter.DoubleToInt64Bits(feature.TemporalRange.StartTimestamp));
                    hash.Add(BitConverter.DoubleToInt64Bits(feature.TemporalRange.EndTimestamp));
                    HashDriverData(ref hash, feature.DriverData);
                    HashEdgeFeatureData(ref hash, feature.EdgeData);
                }

                HashResolvedSubductionContext(ref hash, source.ResolvedSubductionContext);
                return hash.ToHashCode();
            }

            private static void HashDriverData(ref HashCode hash, DriverData data) {
                hash.Add(data != null);
                if (data == null) {
                    return;
                }

                hash.Add(data.PropagationDirection);
                switch (data) {
                    case RotationalAxisDriverData rotational:
                        HashDouble3(ref hash, rotational.Axis);
                        hash.Add(BitConverter.DoubleToInt64Bits(rotational.Velocity));
                        break;
                    case PointDriverData point:
                        HashDouble3(ref hash, point.AnchorPoint);
                        hash.Add(BitConverter.DoubleToInt64Bits(point.Velocity));
                        break;
                    case TrenchDriverData trench:
                        HashDouble3Sequence(ref hash, trench.Points);
                        hash.Add(BitConverter.DoubleToInt64Bits(trench.Velocity));
                        break;
                    case SubductionZoneDriverData subduction:
                        HashDouble3Sequence(ref hash, subduction.TrenchPoints);
                        hash.Add(subduction.Closed);
                        hash.Add(subduction.IsLeftSideSubducting);
                        hash.Add(BitConverter.DoubleToInt64Bits(subduction.ConvergenceRate));
                        hash.Add(BitConverter.DoubleToInt64Bits(subduction.RollbackRate));
                        hash.Add(BitConverter.DoubleToInt64Bits(subduction.TrenchParallelRate));
                        hash.Add(BitConverter.DoubleToInt64Bits(subduction.OverridingCompressionCoupling));
                        hash.Add(BitConverter.DoubleToInt64Bits(subduction.InfluenceWidth));
                        hash.Add(BitConverter.DoubleToInt64Bits(subduction.MaxInfluence));
                        AddNullableString(ref hash, subduction.OverridingPlateID);
                        break;
                }
            }

            private static void HashEdgeFeatureData(ref HashCode hash, EdgeFeatureData data) {
                hash.Add(data != null);
                if (data == null) {
                    return;
                }

                HashEdgePolylinePoints(ref hash, data.GetPolylinePoints());
                hash.Add(data.Closed);
                AddNullableString(ref hash, data.AnchorFeatureID);
                hash.Add(BitConverter.DoubleToInt64Bits(data.AnchorMarginKm));
                hash.Add(data.AnchorResolution);

                if (data is not SubductionZoneData subduction) {
                    return;
                }

                hash.Add(subduction.ContourMode);
                hash.Add(subduction.UseStartAppendage);
                HashDouble3(ref hash, subduction.StartAppendagePoint);
                hash.Add(subduction.UseEndAppendage);
                HashDouble3(ref hash, subduction.EndAppendagePoint);
                hash.Add(subduction.IsLeftSideSubducting);
                hash.Add(BitConverter.DoubleToInt64Bits(subduction.ConvergenceRate));
                hash.Add(BitConverter.DoubleToInt64Bits(subduction.RollbackRate));
                hash.Add(BitConverter.DoubleToInt64Bits(subduction.TrenchParallelRate));
                hash.Add(BitConverter.DoubleToInt64Bits(subduction.OverridingCompressionCoupling));
                hash.Add(BitConverter.DoubleToInt64Bits(subduction.InfluenceWidth));
                hash.Add(BitConverter.DoubleToInt64Bits(subduction.MaxInfluence));
            }

            private static void HashEdgePolylinePoints(ref HashCode hash, IReadOnlyList<EdgePolylinePoint> points) {
                hash.Add(points != null);
                if (points == null) {
                    return;
                }

                hash.Add(points.Count);
                for (int index = 0; index < points.Count; index++) {
                    EdgePolylinePoint point = points[index];
                    hash.Add(point != null);
                    if (point == null) {
                        continue;
                    }

                    HashDouble3(ref hash, point.CellCentre);
                    hash.Add((int)point.Kind);
                    hash.Add(point.AnchorCellIndex);
                    hash.Add(point.UseLocalMargin);
                    hash.Add(BitConverter.DoubleToInt64Bits(point.LocalMarginKm));
                }
            }

            private static void HashResolvedSubductionContext(
                ref HashCode hash,
                SubductionZoneResolvedContext context) {
                hash.Add(context != null);
                if (context == null) {
                    return;
                }

                hash.Add(context.Resolution);
                hash.Add(BitConverter.DoubleToInt64Bits(context.SamplingDistanceKm));
                hash.Add(context.UsedAnchorGeometry);
                hash.Add(context.MaterialDataAvailable);
                hash.Add(context.BoundaryRegime);
                hash.Add(context.InferenceBasisKind);
                HashDouble3Sequence(ref hash, context.TrenchPolylinePoints);
                HashIntSequence(ref hash, context.TrenchCellIndices);
                HashSubductionSideSummary(ref hash, context.LeftSide);
                HashSubductionSideSummary(ref hash, context.RightSide);
            }

            private static void HashSubductionSideSummary(
                ref HashCode hash,
                SubductionZoneSideGeologySummary summary) {
                hash.Add(summary != null);
                if (summary == null) {
                    return;
                }

                hash.Add(summary.Side);
                hash.Add(summary.Role);
                HashIntSequence(ref hash, summary.CellIndices);
                hash.Add(summary.OceanicCellCount);
                hash.Add(summary.ContinentalCellCount);
                hash.Add(summary.CratonCellCount);
                hash.Add(summary.OrogenCellCount);
                hash.Add(BitConverter.DoubleToInt64Bits(summary.OceanicFraction));
                hash.Add(BitConverter.DoubleToInt64Bits(summary.ContinentalFraction));
                hash.Add(BitConverter.DoubleToInt64Bits(summary.CratonFraction));
                hash.Add(BitConverter.DoubleToInt64Bits(summary.OrogenFraction));
                hash.Add(BitConverter.DoubleToInt64Bits(summary.MeanOceanicAge));
                hash.Add(summary.HasOceanicAge);
                hash.Add(summary.HasMaterialData);
                hash.Add(summary.DominantBasement);
            }

            private static void HashDouble3Sequence(ref HashCode hash, IReadOnlyList<Double3> values) {
                hash.Add(values?.Count ?? 0);
                if (values == null) {
                    return;
                }

                for (int index = 0; index < values.Count; index++) {
                    HashDouble3(ref hash, values[index]);
                }
            }

            private static void HashDouble3(ref HashCode hash, Double3 value) {
                hash.Add(BitConverter.DoubleToInt64Bits(value.x));
                hash.Add(BitConverter.DoubleToInt64Bits(value.y));
                hash.Add(BitConverter.DoubleToInt64Bits(value.z));
            }

            private static int HashPropagationDomain(TransmittedAppliedMotionPropagationDomain propagationDomain) {
                HashCode hash = new();
                if (propagationDomain == null) {
                    return hash.ToHashCode();
                }

                hash.Add(BitConverter.DoubleToInt64Bits(propagationDomain.SupportWidthKm));
                HashIntSequence(ref hash, propagationDomain.CellIndices);
                HashIntSequence(ref hash, propagationDomain.PropagationFeatureCellIndices);
                HashIntSequence(ref hash, propagationDomain.BoundaryCellIndices);
                return hash.ToHashCode();
            }

            private static void HashIntSequence(ref HashCode hash, IReadOnlyList<int> values) {
                hash.Add(values?.Count ?? 0);
                if (values == null) {
                    return;
                }

                for (int index = 0; index < values.Count; index++) {
                    hash.Add(values[index]);
                }
            }

            private static void HashBoolSequence(ref HashCode hash, IReadOnlyList<bool> values) {
                hash.Add(values?.Count ?? 0);
                if (values == null) {
                    return;
                }

                for (int index = 0; index < values.Count; index++) {
                    hash.Add(values[index]);
                }
            }

            private static void HashDoubleSequence(ref HashCode hash, IReadOnlyList<double> values) {
                hash.Add(values?.Count ?? 0);
                if (values == null) {
                    return;
                }

                for (int index = 0; index < values.Count; index++) {
                    hash.Add(BitConverter.DoubleToInt64Bits(values[index]));
                }
            }

            private readonly struct SourceCacheFingerprint {
                public SourceCacheFingerprint(string sourceId, int hash) {
                    SourceId = sourceId ?? string.Empty;
                    Hash = hash;
                }

                public string SourceId { get; }

                public int Hash { get; }
            }
        }
    }

    /// <summary>
    /// Dedicated propagation-domain assembly seam for transmitted applied motion.
    /// Kept in the active transmitted runtime file so the current generated project includes it.
    /// </summary>
    internal static class TransmittedAppliedMotionPropagationDomainBuilder {
        public static TransmittedAppliedMotionPropagationDomain Build(
            AppliedMotionTargetContext targetContext,
            DirectAppliedMotionResult sampleDirectField,
            AppliedMotionSamplingContext samplingContext,
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            TransmittedAppliedMotionPropagationDomain propagationDomain = new() {
                Resolution = samplingContext?.Resolution ?? 0,
                SupportWidthKm = Math.Max(0d, samplingContext?.SupportWidthKm ?? 0d)
            };

            if (sampleDirectField == null || propagationDomain.Resolution <= 0) {
                propagationDomain.DiagnosticMessage =
                    "Transmission propagation domain unavailable because the request has no direct field or valid resolution.";
                return propagationDomain;
            }

            Dual dual = Builder.GetOrBuild(propagationDomain.Resolution);
            HashSet<int> propagationFeatureCells = ResolvePropagationFeatureCells(targetContext, sampleDirectField, dual);
            if (propagationFeatureCells.Count == 0) {
                propagationDomain.DiagnosticMessage =
                    "Transmission propagation domain unavailable because the request resolved no propagation feature or sampled anchor cells.";
                return propagationDomain;
            }

            propagationDomain.PropagationFeatureCellCount = propagationFeatureCells.Count;

            HashSet<int> boundaryCells = ResolveBoundaryCells(targetContext, sampleDirectField, propagationFeatureCells, dual);
            propagationDomain.PropagationFeatureCellIndices.AddRange(propagationFeatureCells);
            propagationDomain.PropagationFeatureCellIndices.Sort();
            propagationDomain.BoundaryCellIndices.AddRange(boundaryCells);
            propagationDomain.BoundaryCellIndices.Sort();
            bool isWholePlanetPropagationTarget =
                IsWholePlanetPropagationTarget(targetContext, propagationFeatureCells, dual);

            double averageCellEdgeLengthKm = Math.Max(
                Dual.ApproximateEdgeLength(propagationDomain.Resolution) * Earth.RadiusKm,
                1d);
            int approximateRingCount = propagationDomain.SupportWidthKm > 0d
                ? Math.Max(1, (int)Math.Ceiling(propagationDomain.SupportWidthKm / averageCellEdgeLengthKm) + 1)
                : 0;

            HashSet<int> propagationCells = ExpandPropagationCellsWithinSupportWidth(
                dual,
                propagationFeatureCells,
                boundaryCells,
                propagationDomain.SupportWidthKm);

            propagationDomain.CellIndices.AddRange(propagationCells);
            propagationDomain.CellIndices.Sort();
            propagationDomain.ExternalCellCount = Math.Max(
                0,
                propagationDomain.CellIndices.Count - propagationDomain.PropagationFeatureCellCount);

            string mediumDiagnostic = PopulateMaterials(propagationDomain, targetContext, samplingContext);
            propagationDomain.DiagnosticMessage = BuildDiagnosticMessage(
                propagationDomain,
                approximateRingCount,
                averageCellEdgeLengthKm,
                mediumDiagnostic,
                isWholePlanetPropagationTarget,
                executionProfile);

            return propagationDomain;
        }

        private static HashSet<int> ResolvePropagationFeatureCells(
            AppliedMotionTargetContext targetContext,
            DirectAppliedMotionResult sampleDirectField,
            Dual dual) {
            HashSet<int> propagationFeatureCells = new();
            CellCollection targetPropagationCells = targetContext?.ResolvePropagationCells();
            if (targetPropagationCells?.Set != null && targetPropagationCells.Set.Count > 0) {
                propagationFeatureCells.UnionWith(targetPropagationCells.Set);
                return propagationFeatureCells;
            }

            if (sampleDirectField?.TargetContext?.TargetCells?.Set != null &&
                sampleDirectField.TargetContext.TargetCells.Set.Count > 0) {
                propagationFeatureCells.UnionWith(sampleDirectField.TargetContext.TargetCells.Set);
                return propagationFeatureCells;
            }

            if (sampleDirectField?.Samples == null) {
                return propagationFeatureCells;
            }

            foreach (DirectAppliedMotionSample sample in sampleDirectField.Samples) {
                if (sample == null) {
                    continue;
                }

                if (sample.CellIndex.HasValue) {
                    propagationFeatureCells.Add(sample.CellIndex.Value);
                    continue;
                }

                Cell closestCell = dual.GetClosestCell(sample.Position);
                if (closestCell != null) {
                    propagationFeatureCells.Add(closestCell.Index);
                }
            }

            return propagationFeatureCells;
        }

        private static HashSet<int> ResolveBoundaryCells(
            AppliedMotionTargetContext targetContext,
            DirectAppliedMotionResult sampleDirectField,
            HashSet<int> propagationFeatureCells,
            Dual dual) {
            HashSet<int> boundaryCells = new();
            if (IsWholePlanetPropagationTarget(targetContext, propagationFeatureCells, dual)) {
                return boundaryCells;
            }

            IReadOnlyList<int> propagationBoundary = targetContext?.ResolvePropagationBoundaryCellIndices();
            if (propagationBoundary != null && propagationBoundary.Count > 0) {
                boundaryCells.UnionWith(propagationBoundary);
            }

            if (boundaryCells.Count == 0 &&
                sampleDirectField?.TargetContext?.BoundaryCellIndices != null &&
                sampleDirectField.TargetContext.BoundaryCellIndices.Count > 0) {
                boundaryCells.UnionWith(sampleDirectField.TargetContext.BoundaryCellIndices);
            }

            if (boundaryCells.Count == 0) {
                boundaryCells.UnionWith(propagationFeatureCells);
            }

            return boundaryCells;
        }

        private static bool IsWholePlanetPropagationTarget(
            AppliedMotionTargetContext targetContext,
            IReadOnlyCollection<int> propagationFeatureCells,
            Dual dual) {
            return targetContext?.TargetFeature == null &&
                dual?.Cells != null &&
                propagationFeatureCells != null &&
                propagationFeatureCells.Count == dual.Cells.Length;
        }

        private static HashSet<int> ExpandPropagationCellsWithinSupportWidth(
            Dual dual,
            IReadOnlyCollection<int> propagationFeatureCells,
            IEnumerable<int> boundaryCells,
            double supportWidthKm) {
            HashSet<int> propagationCells = propagationFeatureCells != null
                ? new HashSet<int>(propagationFeatureCells)
                : new HashSet<int>();
            if (dual == null || supportWidthKm <= Double3.kEpsilon || boundaryCells == null) {
                return propagationCells;
            }

            Dictionary<int, double> bestDistanceKmByCell = new();
            SortedSet<(double DistanceKm, int Sequence, int CellIndex)> frontier = new(
                Comparer<(double DistanceKm, int Sequence, int CellIndex)>.Create((left, right) => {
                    int distanceComparison = left.DistanceKm.CompareTo(right.DistanceKm);
                    if (distanceComparison != 0) {
                        return distanceComparison;
                    }

                    int sequenceComparison = left.Sequence.CompareTo(right.Sequence);
                    if (sequenceComparison != 0) {
                        return sequenceComparison;
                    }

                    return left.CellIndex.CompareTo(right.CellIndex);
                }));

            int sequence = 0;
            foreach (int boundaryCellIndex in boundaryCells) {
                if (boundaryCellIndex < 0 || boundaryCellIndex >= dual.Cells.Length) {
                    continue;
                }

                if (!bestDistanceKmByCell.TryAdd(boundaryCellIndex, 0d)) {
                    continue;
                }

                frontier.Add((0d, sequence++, boundaryCellIndex));
                propagationCells.Add(boundaryCellIndex);
            }

            while (frontier.Count > 0) {
                (double currentDistanceKm, _, int currentCellIndex) = frontier.Min;
                frontier.Remove(frontier.Min);

                if (!bestDistanceKmByCell.TryGetValue(currentCellIndex, out double bestKnownDistanceKm) ||
                    currentDistanceKm > bestKnownDistanceKm + Double3.kEpsilon) {
                    continue;
                }

                if (currentDistanceKm > supportWidthKm + Double3.kEpsilon) {
                    continue;
                }

                foreach (int neighbourCellIndex in dual.Neighbourhood[currentCellIndex]) {
                    if (neighbourCellIndex < 0 || neighbourCellIndex >= dual.Cells.Length) {
                        continue;
                    }

                    double neighbourDistanceKm =
                        currentDistanceKm + ComputeNeighbourDistanceKm(dual, currentCellIndex, neighbourCellIndex);
                    if (neighbourDistanceKm > supportWidthKm + Double3.kEpsilon) {
                        continue;
                    }

                    if (bestDistanceKmByCell.TryGetValue(neighbourCellIndex, out double existingDistanceKm) &&
                        existingDistanceKm <= neighbourDistanceKm) {
                        continue;
                    }

                    bestDistanceKmByCell[neighbourCellIndex] = neighbourDistanceKm;
                    frontier.Add((neighbourDistanceKm, sequence++, neighbourCellIndex));
                    propagationCells.Add(neighbourCellIndex);
                }
            }

            return propagationCells;
        }

        private static double ComputeNeighbourDistanceKm(Dual dual, int cellIndex, int neighbourCellIndex) {
            Double3 leftCentre = dual.Cells[cellIndex].Centre;
            Double3 rightCentre = dual.Cells[neighbourCellIndex].Centre;
            double dot = Math.Clamp(Double3.Dot(leftCentre, rightCentre), -1d, 1d);
            return Math.Acos(dot) * Earth.RadiusKm;
        }

        private static string PopulateMaterials(
            TransmittedAppliedMotionPropagationDomain propagationDomain,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext samplingContext) {
            string diagnosticMessage = null;
            QueryContext planetQuery = null;

            try {
                planetQuery = PlanetDataProvider.Instance.CreateQueryContext(samplingContext.Resolution);
                propagationDomain.UsedPlanetData = true;
            } catch (Exception ex) {
                diagnosticMessage = string.Format(
                    "Planet-wide material data was unavailable, so transmission fell back to any target-local cached materials only. {0}",
                    ex.Message);
            }

            IReadOnlyDictionary<int, MaterialData> targetMaterialMap = targetContext?.MaterialMap;
            foreach (int cellIndex in propagationDomain.CellIndices) {
                bool foundMaterial = false;

                if (planetQuery != null) {
                    try {
                        propagationDomain.MaterialMap[cellIndex] = planetQuery.GetCellData(cellIndex);
                        foundMaterial = true;
                    } catch {
                        // Missing or unmapped planet data is tracked below and reported in diagnostics.
                    }
                }

                if (!foundMaterial &&
                    targetMaterialMap != null &&
                    targetMaterialMap.TryGetValue(cellIndex, out MaterialData targetMaterial)) {
                    propagationDomain.MaterialMap[cellIndex] = targetMaterial;
                    propagationDomain.UsedTargetMaterialFallback = true;
                    foundMaterial = true;
                }

                if (!foundMaterial) {
                    propagationDomain.MissingMediumCellCount++;
                }
            }

            return diagnosticMessage;
        }

        private static string BuildDiagnosticMessage(
            TransmittedAppliedMotionPropagationDomain propagationDomain,
            int approximateRingCount,
            double averageCellEdgeLengthKm,
            string mediumDiagnostic,
            bool isWholePlanetPropagationTarget,
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            TransmittedAppliedMotionExecutionProfile ensuredExecutionProfile =
                TransmittedAppliedMotionExecutionProfile.Ensure(executionProfile);
            TransmittedAppliedMotionAnalysisLevel analysisLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(
                    ensuredExecutionProfile.AnalysisLevel);
            double materialCompositionInfluence =
                TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                    analysisLevel,
                    ensuredExecutionProfile.MaterialCompositionInfluence);
            bool considerMaterialComposition =
                analysisLevel != TransmittedAppliedMotionAnalysisLevel.TopologyOnly &&
                materialCompositionInfluence > 0d;
            string baseMessage = isWholePlanetPropagationTarget
                ? string.Format(
                    "Propagation domain covers the whole planet: {0} cells at resolution {1}. No feature-local support width or halo expansion is used for this planet-scoped solve.",
                    propagationDomain.CellIndices.Count,
                    propagationDomain.Resolution)
                : string.Format(
                    "Propagation domain covers {0} cells at resolution {1}: {2} propagation-feature cells plus {3} external support cells using a {4:F0} km physical width (~{5} internal rings from ~{6:F0} km average edge length).",
                    propagationDomain.CellIndices.Count,
                    propagationDomain.Resolution,
                    propagationDomain.PropagationFeatureCellCount,
                    propagationDomain.ExternalCellCount,
                    propagationDomain.SupportWidthKm,
                    approximateRingCount,
                    averageCellEdgeLengthKm);

            if (propagationDomain.MissingMediumCellCount > 0) {
                baseMessage = string.Format(
                    "{0} Medium data was missing for {1} propagation-domain cells.",
                    baseMessage,
                    propagationDomain.MissingMediumCellCount);
            }

            string compositionModeMessage;
            if (analysisLevel == TransmittedAppliedMotionAnalysisLevel.TopologyOnly) {
                compositionModeMessage = string.Format(
                    "Transmission analysis level: Level 1 Topology Only. The solve ignores per-cell composition variation and uses a neutral uniform medium across every valid neighboring-cell interface; medium presence is still required. Neutral interface conductance is {0:F2}, and neutral interface retention is {1:F2}.",
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance,
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention);
            } else if (!considerMaterialComposition) {
                compositionModeMessage = string.Format(
                    "Transmission analysis level: {0} with 0.0x composition influence, so it collapses to the Level 1 neutral neighboring-cell topology baseline for every valid interface.",
                    analysisLevel);
            } else if (analysisLevel == TransmittedAppliedMotionAnalysisLevel.SimpleCompositionRetention) {
                compositionModeMessage = string.Format(
                    "Transmission analysis level: Level 2 Simple Composition Retention at {0:F1}x composition influence. Every valid neighboring-cell interface keeps the neutral topology weight {1:F2}, then multiplies neighbor motion by a coarse subtype retention factor. Craton-craton retention is {2:F2}, continental-continental {3:F2}, oceanic-oceanic {4:F2}, orogen-involved {5:F2}, craton contrast {6:F2}, and continental-oceanic contrast {7:F2}. Values above 1.0x are diagnostic sensitivity exaggeration, not calibrated physical constants.",
                    materialCompositionInfluence,
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance,
                    TransmittedAppliedMotionMediumDefaults.Level2CratonToCratonRetention,
                    TransmittedAppliedMotionMediumDefaults.Level2ContinentalToContinentalRetention,
                    TransmittedAppliedMotionMediumDefaults.Level2OceanicToOceanicRetention,
                    TransmittedAppliedMotionMediumDefaults.Level2OrogenInterfaceRetention,
                    TransmittedAppliedMotionMediumDefaults.Level2CratonContrastRetention,
                    TransmittedAppliedMotionMediumDefaults.Level2ContinentalOceanicContrastRetention);
            } else {
                int limitedRheologyCellCount = CountCellsWithoutUsableRheologyProperties(propagationDomain);
                string limitedRheologyMessage = limitedRheologyCellCount > 0
                    ? string.Format(
                        " {0} medium cells do not have enough continuous rheology properties, so their interfaces fall back to the Level 2 subtype baseline.",
                        limitedRheologyCellCount)
                    : string.Empty;
                compositionModeMessage = string.Format(
                    "Transmission analysis level: Level 3 Rheology-Weighted Retention at {0:F1}x composition influence. Every valid neighboring-cell interface keeps the neutral topology conductance {1:F2}, starts from the Level 2 subtype baseline, then uses continuous strength, lithosphere thickness, thermal state, hydration, stiffness, mobility, and interface contrast as pairwise resistance to differential tangent motion. Strong paired rheology cannot be damped below the Level 2 subtype baseline, connected craton domains blend solved motion plus stored zero-magnitude arrow directions toward one best-fit spherical rigid-motion field at standard composition influence, and craton-to-non-orogenic continental contacts keep at least {5:F2}x coupling so craton margins do not cliff abruptly. Weak or high-contrast interfaces outside those craton-domain assumptions allow sharper gradients. Final coupling is clamped to {2:F2}x to {3:F2}x as a geologically motivated heuristic envelope: rheology can weaken or preserve coupling, but cannot exceed topology-only coupling or create a perfect wall.{4} Values above 1.0x are diagnostic sensitivity exaggeration, not calibrated physical constants.",
                    materialCompositionInfluence,
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance,
                    ensuredExecutionProfile.RheologyRetentionMinimum,
                    ensuredExecutionProfile.RheologyRetentionMaximum,
                    limitedRheologyMessage,
                    TransmittedAppliedMotionMediumDefaults.Level3CratonStableContinentalTransitionRetention);
            }
            baseMessage = string.Format("{0} {1}", baseMessage, compositionModeMessage);

            if (!string.IsNullOrWhiteSpace(mediumDiagnostic)) {
                baseMessage = string.Format("{0} {1}", baseMessage, mediumDiagnostic);
            }

            return baseMessage;
        }

        private static int CountCellsWithoutUsableRheologyProperties(
            TransmittedAppliedMotionPropagationDomain propagationDomain) {
            int limitedCellCount = 0;
            if (propagationDomain?.MaterialMap == null) {
                return limitedCellCount;
            }

            foreach (MaterialData material in propagationDomain.MaterialMap.Values) {
                if (material.CrustThickness <= 0f ||
                    material.RigidUpperMantleThickness <= 0f ||
                    material.Temperature <= 0f ||
                    material.OpeningTensileStrength <= 0f ||
                    material.Cohesion <= 0f ||
                    material.NormalStiffness <= 0f ||
                    material.TangentialStiffness <= 0f) {
                    limitedCellCount++;
                }
            }

            return limitedCellCount;
        }
    }
}
