using System;
using System.Collections.Generic;

using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;

namespace Basanos.Runtime.Features.Kinematics.AppliedMotion {
    internal sealed class PropagationDomainTransmittedAppliedMotionModel : ITransmittedAppliedMotionModel {
        private const double MinimumReportedMagnitudeCmPerYear = 0.00001d;
        private const double ReachClassificationMagnitudeCmPerYear = 0.005d;
        private const int MinimumIterationBudget = 24;
        private const int MaximumIterationBudget = 1024;
        private const int DomainStateCacheCapacity = 8;

        private static double ScaleCompositionValue(
            double neutralValue,
            double compositionValue,
            double influence,
            double minimumValue,
            double maximumValue) {
            double normalizedInfluence =
                TransmittedAppliedMotionExecutionProfile.ResolveMaterialCompositionInfluence(influence);
            double scaled = neutralValue + ((compositionValue - neutralValue) * normalizedInfluence);
            return Math.Clamp(scaled, minimumValue, maximumValue);
        }

        public TransmittedAppliedMotionResult Evaluate(TransmittedAppliedMotionModelContext context) {
            DirectAppliedMotionResult sampleDirectField = context?.SampleDirectField;
            DirectAppliedMotionResult readoutSupportDirectField = context?.ReadoutSupportDirectField;
            DirectAppliedMotionResult globeSubjectDirectField = context?.GlobeSubjectDirectField;
            DirectAppliedMotionResult propagationDirectField = context?.PropagationDirectField ?? sampleDirectField;
            TransmittedAppliedMotionExecutionProfile executionProfile =
                TransmittedAppliedMotionExecutionProfile.CreateNormalizedForExecution(context?.ExecutionProfile);
            TransmittedAppliedMotionResult result = new() {
                TargetContext = sampleDirectField?.TargetContext,
                SamplingContext = sampleDirectField?.SamplingContext,
                ExecutionProfile = executionProfile,
                ReadoutDirectField = sampleDirectField,
                GlobeSubjectDirectField = globeSubjectDirectField,
                PropagationDomain = context?.PropagationDomain
            };

            if (sampleDirectField == null) {
                return result;
            }

            result.DiscoveredSources.AddRange(sampleDirectField.DiscoveredSources);
            PropagationDomainState domainState = PropagationDomainState.TryCreate(context);
            bool needsSourceSummaries = executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.SourceSummaries);

            Dictionary<string, TransmittedAppliedMotionSourceSummary> sourceSummaries =
                needsSourceSummaries
                    ? InitializeSourceSummaries(sampleDirectField, propagationDirectField)
                    : null;

            if (!domainState.CanSolve) {
                BuildTransmissionUnavailableResult(
                    result,
                    sampleDirectField,
                    readoutSupportDirectField,
                    globeSubjectDirectField,
                    executionProfile,
                    sourceSummaries,
                    domainState.UnavailabilityReason);
                FinalizeSourceSummaries(result, sourceSummaries, executionProfile);
                result.RebuildSummaries();
                return result;
            }

            SourceFieldSolution aggregateField = SolveAggregateField(propagationDirectField, domainState);
            Dictionary<string, SourceFieldSolution> solvedFields = needsSourceSummaries
                ? SolvePropagationFields(propagationDirectField, domainState)
                : null;
            if (sourceSummaries != null && solvedFields != null) {
                PopulateSourceSampleSummaries(sampleDirectField, sourceSummaries, solvedFields, domainState);
            }

            if (executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.ReadoutSamples)) {
                result.MarkPayloadMaterialized(TransmittedAppliedMotionPayload.ReadoutSamples);
                BuildSamplesForField(
                    sampleDirectField,
                    result.ReadoutSamples,
                    domainState,
                    aggregateField);
            }

            if (executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.ReadoutSupportSamples)) {
                result.MarkPayloadMaterialized(TransmittedAppliedMotionPayload.ReadoutSupportSamples);
                BuildSamplesForField(
                    readoutSupportDirectField,
                    result.ReadoutSupportSamples,
                    domainState,
                    aggregateField);
            }

            if (executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.GlobeSubjectSamples)) {
                result.MarkPayloadMaterialized(TransmittedAppliedMotionPayload.GlobeSubjectSamples);
                BuildSamplesForField(
                    globeSubjectDirectField,
                    result.GlobeSubjectSamples,
                    domainState,
                    aggregateField);
            } else if (executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.GlobeSubjectSummary)) {
                result.GlobeSubjectSummary = BuildCompactWholeSystemSummary(
                    domainState,
                    aggregateField,
                    result.DiscoveredSources,
                    sourceSummaries,
                    executionProfile);
                result.MarkPayloadMaterialized(TransmittedAppliedMotionPayload.GlobeSubjectSummary);
            }

            if (sourceSummaries != null && solvedFields != null) {
                EnrichReachSummaries(sourceSummaries, solvedFields, domainState);
            }

            if (globeSubjectDirectField != null &&
                executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.GlobeSubjectDirectField)) {
                result.MarkPayloadMaterialized(TransmittedAppliedMotionPayload.GlobeSubjectDirectField);
            }

            FinalizeSourceSummaries(result, sourceSummaries, executionProfile);
            result.RebuildSummaries();
            return result;
        }

        private static void BuildTransmissionUnavailableResult(
            TransmittedAppliedMotionResult result,
            DirectAppliedMotionResult sampleDirectField,
            DirectAppliedMotionResult readoutSupportDirectField,
            DirectAppliedMotionResult globeSubjectDirectField,
            TransmittedAppliedMotionExecutionProfile executionProfile,
            Dictionary<string, TransmittedAppliedMotionSourceSummary> sourceSummaries,
            string reason) {
            if (executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.ReadoutSamples)) {
                result.MarkPayloadMaterialized(TransmittedAppliedMotionPayload.ReadoutSamples);
                BuildUnavailableSamplesForField(
                    sampleDirectField,
                    result.ReadoutSamples,
                    sourceSummaries,
                    result.PropagationDomain?.DiagnosticMessage,
                    reason);
            }

            if (executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.ReadoutSupportSamples)) {
                result.MarkPayloadMaterialized(TransmittedAppliedMotionPayload.ReadoutSupportSamples);
                BuildUnavailableSamplesForField(
                    readoutSupportDirectField,
                    result.ReadoutSupportSamples,
                    null,
                    result.PropagationDomain?.DiagnosticMessage,
                    reason);
            }

            if (executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.GlobeSubjectSamples)) {
                result.MarkPayloadMaterialized(TransmittedAppliedMotionPayload.GlobeSubjectSamples);
                BuildUnavailableSamplesForField(
                    globeSubjectDirectField,
                    result.GlobeSubjectSamples,
                    null,
                    result.PropagationDomain?.DiagnosticMessage,
                    reason);
            }

            if (globeSubjectDirectField != null &&
                executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.GlobeSubjectDirectField)) {
                result.MarkPayloadMaterialized(TransmittedAppliedMotionPayload.GlobeSubjectDirectField);
            }

            if (sourceSummaries == null) {
                return;
            }

            foreach (TransmittedAppliedMotionSourceSummary summary in sourceSummaries.Values) {
                summary.ReachKind = TransmittedAppliedMotionSourceReachKind.Unavailable;
                summary.DiagnosticMessage = BuildContributionDiagnostic(summary.DiagnosticMessage, reason);
            }
        }

        private static void BuildSamplesForField(
            DirectAppliedMotionResult directField,
            ICollection<TransmittedAppliedMotionSample> output,
            PropagationDomainState domainState,
            SourceFieldSolution aggregateField) {
            if (directField?.Samples == null || output == null) {
                return;
            }

            foreach (DirectAppliedMotionSample directSample in directField.Samples) {
                TransmittedAppliedMotionSample transmittedSample =
                    BuildSample(directSample, domainState, aggregateField);
                output.Add(transmittedSample);
            }
        }

        private static void BuildUnavailableSamplesForField(
            DirectAppliedMotionResult directField,
            ICollection<TransmittedAppliedMotionSample> output,
            Dictionary<string, TransmittedAppliedMotionSourceSummary> sourceSummaries,
            string existingDiagnostic,
            string reason) {
            if (directField?.Samples == null || output == null) {
                return;
            }

            foreach (DirectAppliedMotionSample directSample in directField.Samples) {
                TransmittedAppliedMotionSample transmittedSample = new() {
                    Domain = directSample?.Domain ?? AppliedMotionSamplingDomain.Point,
                    Label = directSample?.Label,
                    CellIndex = directSample?.CellIndex,
                    Position = directSample?.Position ?? Double3.forward,
                DirectAppliedMotionCmPerYear = directSample?.AppliedMotionCmPerYear ?? Double3.zero,
                AppliedMotionCmPerYear = Double3.zero,
                DiagnosticMessage = BuildContributionDiagnostic(existingDiagnostic, reason)
            };

                if (directSample?.Contributions != null) {
                    foreach (DirectAppliedMotionContribution directContribution in directSample.Contributions) {
                        TransmittedAppliedMotionContribution transmittedContribution =
                            BuildUnavailableContribution(directContribution, reason);
                        transmittedSample.Contributions.Add(transmittedContribution);
                        if (transmittedContribution?.AppliedMotionCmPerYear.sqrMagnitude > Double3.kEpsilon) {
                            transmittedSample.AppliedMotionCmPerYear += transmittedContribution.AppliedMotionCmPerYear;
                        }
                    }
                }

                SetStoredAppliedMotion(transmittedSample, transmittedSample.AppliedMotionCmPerYear);
                output.Add(transmittedSample);
            }
        }

        private static TransmittedAppliedMotionContribution BuildUnavailableContribution(
            DirectAppliedMotionContribution directContribution,
            string reason) {
            if (directContribution == null) {
                return null;
            }

            bool hasDirectMotion =
                directContribution.Status == AppliedMotionContributionStatus.Contributed &&
                directContribution.AppliedMotionCmPerYear.sqrMagnitude > Double3.kEpsilon;

            return new TransmittedAppliedMotionContribution {
                Source = directContribution.Source,
                DirectAppliedMotionCmPerYear = directContribution.AppliedMotionCmPerYear,
                AppliedMotionCmPerYear = hasDirectMotion ? directContribution.AppliedMotionCmPerYear : Double3.zero,
                Status = hasDirectMotion
                    ? AppliedMotionContributionStatus.TransmissionUnavailable
                    : directContribution.Status,
                TransmissionWeight = hasDirectMotion ? 1d : 0d,
                DiagnosticMessage = BuildContributionDiagnostic(directContribution.DiagnosticMessage, reason)
            };
        }

        private static Dictionary<string, SourceFieldSolution> SolvePropagationFields(
            DirectAppliedMotionResult propagationDirectField,
            PropagationDomainState domainState) {
            Dictionary<string, SourceFieldSolution> solvedFields = new();
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources = propagationDirectField?.DiscoveredSources;
            if (discoveredSources == null) {
                return solvedFields;
            }

            foreach (AppliedMotionSourceHandle source in discoveredSources) {
                if (source == null || string.IsNullOrEmpty(source.SourceId)) {
                    continue;
                }

                solvedFields[source.SourceId] = SolveSourceField(source, propagationDirectField, domainState);
            }

            return solvedFields;
        }

        private static SourceFieldSolution SolveAggregateField(
            DirectAppliedMotionResult propagationDirectField,
            PropagationDomainState domainState) {
            Double3[] directField = BuildAggregateDirectField(propagationDirectField, domainState);
            return SolveField(null, directField, domainState);
        }

        private static SourceFieldSolution SolveSourceField(
            AppliedMotionSourceHandle source,
            DirectAppliedMotionResult propagationDirectField,
            PropagationDomainState domainState) {
            Double3[] directField = BuildSourceDirectField(source, propagationDirectField, domainState);
            return SolveField(source, directField, domainState);
        }

        private static Double3[] BuildAggregateDirectField(
            DirectAppliedMotionResult propagationDirectField,
            PropagationDomainState domainState) {
            Double3[] directField = new Double3[domainState.CellCount];
            if (propagationDirectField?.Samples != null) {
                foreach (DirectAppliedMotionSample directSample in propagationDirectField.Samples) {
                    int domainIndex = domainState.ResolveDomainIndex(directSample);
                    if (domainIndex < 0) {
                        continue;
                    }

                    if (directSample.AppliedMotionCmPerYear.sqrMagnitude <= Double3.kEpsilon) {
                        continue;
                    }

                    directField[domainIndex] = ProjectOntoTangent(
                        directSample.AppliedMotionCmPerYear,
                        domainState.CellCentres[domainIndex]);
                }
            }

            return directField;
        }

        private static Double3[] BuildSourceDirectField(
            AppliedMotionSourceHandle source,
            DirectAppliedMotionResult propagationDirectField,
            PropagationDomainState domainState) {
            Double3[] directField = new Double3[domainState.CellCount];
            if (source == null || propagationDirectField?.Samples == null) {
                return directField;
            }

            foreach (DirectAppliedMotionSample directSample in propagationDirectField.Samples) {
                int domainIndex = domainState.ResolveDomainIndex(directSample);
                if (domainIndex < 0) {
                    continue;
                }

                DirectAppliedMotionContribution directContribution =
                    FindContribution(directSample, source.SourceId);
                if (directContribution?.Status != AppliedMotionContributionStatus.Contributed ||
                    directContribution.AppliedMotionCmPerYear.sqrMagnitude <= Double3.kEpsilon) {
                    continue;
                }

                directField[domainIndex] = ProjectOntoTangent(
                    directContribution.AppliedMotionCmPerYear,
                    domainState.CellCentres[domainIndex]);
            }

            return directField;
        }

        private static SourceFieldSolution SolveField(
            AppliedMotionSourceHandle source,
            Double3[] directField,
            PropagationDomainState domainState) {
            int directSeedCount = CountDirectSeeds(directField);

            PlateCouplingModel plateCoupling = BuildPlateCouplingModel(directField, domainState);
            Double3[] drivingField = BuildDrivingField(directField, plateCoupling, domainState);
            Double3[] solvedField = new Double3[domainState.CellCount];
            Array.Copy(drivingField, solvedField, domainState.CellCount);
            if (directSeedCount == 0) {
                Double3[] solvedDirectionField = BuildSolvedDirectionField(solvedField, domainState);
                return new SourceFieldSolution(
                    source,
                    directField,
                    drivingField,
                    solvedField,
                    solvedDirectionField,
                    0,
                    0,
                    0d,
                    plateCoupling.PeakMagnitudeCmPerYear);
            }

            Double3[] nextField = new Double3[domainState.CellCount];
            int completedIterations = 0;
            double lastMaxChange = 0d;

            for (int iteration = 0; iteration < domainState.IterationBudget; iteration++) {
                double maxChange = 0d;
                for (int domainIndex = 0; domainIndex < domainState.CellCount; domainIndex++) {
                    UpdateDomainIndex(
                        domainIndex,
                        drivingField,
                        solvedField,
                        nextField,
                        domainState,
                        ref maxChange);
                }

                ApplyLevel3CratonRigidityCoherenceAndTrackChange(
                    nextField,
                    solvedField,
                    domainState,
                    ref maxChange);

                completedIterations = iteration + 1;
                lastMaxChange = maxChange;

                (solvedField, nextField) = (nextField, solvedField);
            }

            return new SourceFieldSolution(
                source,
                directField,
                drivingField,
                solvedField,
                BuildSolvedDirectionField(solvedField, domainState),
                directSeedCount,
                completedIterations,
                lastMaxChange,
                plateCoupling.PeakMagnitudeCmPerYear);
        }

        private static Double3[] BuildSolvedDirectionField(
            IReadOnlyList<Double3> solvedField,
            PropagationDomainState domainState) {
            int cellCount = domainState?.CellCount ?? 0;
            Double3[] directionField = new Double3[cellCount];
            if (solvedField == null || cellCount == 0) {
                return directionField;
            }

            Queue<int> frontier = new();
            for (int domainIndex = 0; domainIndex < cellCount; domainIndex++) {
                Double3 tangent = ProjectOntoTangent(solvedField[domainIndex], domainState.CellCentres[domainIndex]);
                double magnitude = tangent.magnitude;
                if (magnitude <= Double3.kEpsilon) {
                    continue;
                }

                directionField[domainIndex] = tangent / magnitude;
                frontier.Enqueue(domainIndex);
            }

            while (frontier.Count > 0) {
                int currentDomainIndex = frontier.Dequeue();
                Double3 currentDirection = directionField[currentDomainIndex];
                if (currentDirection.sqrMagnitude <= Double3.kEpsilon) {
                    continue;
                }

                List<NeighbourEdge> neighbourEdges = domainState.NeighbourEdges[currentDomainIndex];
                if (neighbourEdges == null) {
                    continue;
                }

                for (int edgeIndex = 0; edgeIndex < neighbourEdges.Count; edgeIndex++) {
                    int neighbourDomainIndex = neighbourEdges[edgeIndex].DomainIndex;
                    if (neighbourDomainIndex < 0 ||
                        neighbourDomainIndex >= cellCount ||
                        directionField[neighbourDomainIndex].sqrMagnitude > Double3.kEpsilon) {
                        continue;
                    }

                    Double3 transportedDirection = TransportTangentVector(
                        currentDirection,
                        domainState.CellCentres[currentDomainIndex],
                        domainState.CellCentres[neighbourDomainIndex]);
                    if (transportedDirection.sqrMagnitude <= Double3.kEpsilon) {
                        continue;
                    }

                    directionField[neighbourDomainIndex] = transportedDirection.normalized;
                    frontier.Enqueue(neighbourDomainIndex);
                }
            }

            ApplyLevel3CratonRigidityDirectionCoherence(directionField, domainState);
            return directionField;
        }

        private static int CountDirectSeeds(IReadOnlyList<Double3> directField) {
            if (directField == null) {
                return 0;
            }

            int directSeedCount = 0;
            for (int domainIndex = 0; domainIndex < directField.Count; domainIndex++) {
                if (directField[domainIndex].sqrMagnitude > Double3.kEpsilon) {
                    directSeedCount++;
                }
            }

            return directSeedCount;
        }

        private static PlateCouplingModel BuildPlateCouplingModel(
            IReadOnlyList<Double3> directField,
            PropagationDomainState domainState) {
            return PlateCouplingModel.None(domainState?.CellCount ?? 0);
        }

        private static Double3[] BuildDrivingField(
            IReadOnlyList<Double3> directField,
            PlateCouplingModel plateCoupling,
            PropagationDomainState domainState) {
            Double3[] drivingField = new Double3[domainState.CellCount];
            for (int domainIndex = 0; domainIndex < domainState.CellCount; domainIndex++) {
                Double3 directVector = directField[domainIndex];
                Double3 coupledVector =
                    plateCoupling.Field != null && domainIndex < plateCoupling.Field.Length
                        ? plateCoupling.Field[domainIndex]
                        : Double3.zero;
                drivingField[domainIndex] = directVector + coupledVector;
            }

            ApplyLevel3CratonRigidityCoherence(drivingField, domainState);
            return drivingField;
        }

        private static void UpdateDomainIndex(
            int domainIndex,
            IReadOnlyList<Double3> drivingField,
            IReadOnlyList<Double3> solvedField,
            Double3[] nextField,
            PropagationDomainState domainState,
            ref double maxChange) {
            Double3 updated = ComputeRelaxedVector(
                domainIndex,
                drivingField,
                solvedField,
                domainState);
            nextField[domainIndex] = updated;

            double delta = (updated - solvedField[domainIndex]).magnitude;
            if (delta > maxChange) {
                maxChange = delta;
            }
        }

        private static Double3 ComputeRelaxedVector(
            int domainIndex,
            IReadOnlyList<Double3> directField,
            IReadOnlyList<Double3> currentField,
            PropagationDomainState domainState) {
            Double3 cellCentre = domainState.CellCentres[domainIndex];
            Double3 directVector = ProjectOntoTangent(directField[domainIndex], cellCentre);
            List<NeighbourEdge> neighbourEdges = domainState.NeighbourEdges[domainIndex];
            if (neighbourEdges == null || neighbourEdges.Count == 0) {
                return ProjectOntoTangent(directVector, cellCentre);
            }

            Double3 weightedNeighbourSum = Double3.zero;
            double totalEffectiveCoupling = 0d;
            foreach (NeighbourEdge edge in neighbourEdges) {
                Double3 neighbourVector = TransportTangentVector(
                    currentField[edge.DomainIndex],
                    domainState.CellCentres[edge.DomainIndex],
                    cellCentre);
                double effectiveCoupling = edge.TopologicalWeight * edge.MaterialRetention;
                totalEffectiveCoupling += effectiveCoupling;
                weightedNeighbourSum += neighbourVector * effectiveCoupling;
            }

            if (totalEffectiveCoupling <= Double3.kEpsilon) {
                return ProjectOntoTangent(directVector, cellCentre);
            }

            Double3 neighbourAverage = weightedNeighbourSum / totalEffectiveCoupling;
            Double3 blendedVector = directVector.sqrMagnitude > Double3.kEpsilon
                ? (directVector + weightedNeighbourSum) / (1d + totalEffectiveCoupling)
                : neighbourAverage;
            return ProjectOntoTangent(blendedVector, cellCentre);
        }

        private static void ApplyLevel3CratonRigidityCoherence(
            Double3[] field,
            PropagationDomainState domainState) {
            if (field == null ||
                domainState?.CratonRigidityDomains == null ||
                domainState.CratonRigidityDomains.Length == 0 ||
                domainState.CratonRigidityCoherenceBlend <= Double3.kEpsilon) {
                return;
            }

            double coherenceBlend = domainState.CratonRigidityCoherenceBlend;
            for (int domainIndex = 0; domainIndex < domainState.CratonRigidityDomains.Length; domainIndex++) {
                int[] domain = domainState.CratonRigidityDomains[domainIndex];
                if (domain == null || domain.Length < 2) {
                    continue;
                }

                if (!TryFitCratonDomainRigidMotion(
                        domain,
                        field,
                        domainState,
                        out Double3 angularVelocity)) {
                    continue;
                }

                for (int index = 0; index < domain.Length; index++) {
                    int cellDomainIndex = domain[index];
                    Double3 fittedMotion = ProjectOntoTangent(
                        Double3.Cross(angularVelocity, domainState.CellCentres[cellDomainIndex]),
                        domainState.CellCentres[cellDomainIndex]);
                    field[cellDomainIndex] += (fittedMotion - field[cellDomainIndex]) * coherenceBlend;
                }
            }
        }

        private static void ApplyLevel3CratonRigidityCoherenceAndTrackChange(
            Double3[] nextField,
            IReadOnlyList<Double3> previousField,
            PropagationDomainState domainState,
            ref double maxChange) {
            if (nextField == null ||
                previousField == null ||
                domainState?.CratonRigidityDomains == null ||
                domainState.CratonRigidityDomains.Length == 0 ||
                domainState.CratonRigidityCoherenceBlend <= Double3.kEpsilon) {
                return;
            }

            ApplyLevel3CratonRigidityCoherence(nextField, domainState);
            for (int domainIndex = 0; domainIndex < domainState.CratonRigidityDomains.Length; domainIndex++) {
                int[] domain = domainState.CratonRigidityDomains[domainIndex];
                if (domain == null) {
                    continue;
                }

                for (int index = 0; index < domain.Length; index++) {
                    int cellDomainIndex = domain[index];
                    double delta = (nextField[cellDomainIndex] - previousField[cellDomainIndex]).magnitude;
                    if (delta > maxChange) {
                        maxChange = delta;
                    }
                }
            }
        }

        private static bool TryFitCratonDomainRigidMotion(
            IReadOnlyList<int> domain,
            IReadOnlyList<Double3> field,
            PropagationDomainState domainState,
            out Double3 angularVelocity) {
            double m00 = 0d;
            double m01 = 0d;
            double m02 = 0d;
            double m11 = 0d;
            double m12 = 0d;
            double m22 = 0d;
            Double3 rhs = Double3.zero;
            int contributingCellCount = 0;

            for (int index = 0; index < domain.Count; index++) {
                int cellDomainIndex = domain[index];
                Double3 vector = ProjectOntoTangent(
                    field[cellDomainIndex],
                    domainState.CellCentres[cellDomainIndex]);
                double magnitude = vector.magnitude;
                if (magnitude <= Double3.kEpsilon) {
                    continue;
                }

                Double3 centre = domainState.CellCentres[cellDomainIndex];
                double weight = Math.Max(magnitude, 0.05d);

                m00 += weight * (1d - (centre.x * centre.x));
                m01 += weight * (-(centre.x * centre.y));
                m02 += weight * (-(centre.x * centre.z));
                m11 += weight * (1d - (centre.y * centre.y));
                m12 += weight * (-(centre.y * centre.z));
                m22 += weight * (1d - (centre.z * centre.z));
                rhs += Double3.Cross(centre, vector) * weight;
                contributingCellCount++;
            }

            if (contributingCellCount == 0) {
                angularVelocity = Double3.zero;
                return false;
            }

            double regularization = 1e-6;
            m00 += regularization;
            m11 += regularization;
            m22 += regularization;

            return LinearAlgebra.Solve3x3Symmetric(
                m00,
                m01,
                m02,
                m11,
                m12,
                m22,
                rhs.x,
                rhs.y,
                rhs.z,
                out angularVelocity);
        }

        private static void ApplyLevel3CratonRigidityDirectionCoherence(
            Double3[] directionField,
            PropagationDomainState domainState) {
            if (directionField == null ||
                domainState?.CratonRigidityDomains == null ||
                domainState.CratonRigidityDomains.Length == 0 ||
                domainState.CratonRigidityCoherenceBlend <= Double3.kEpsilon) {
                return;
            }

            double coherenceBlend = domainState.CratonRigidityCoherenceBlend;
            for (int domainIndex = 0; domainIndex < domainState.CratonRigidityDomains.Length; domainIndex++) {
                int[] domain = domainState.CratonRigidityDomains[domainIndex];
                if (domain == null || domain.Length < 2) {
                    continue;
                }

                if (!TryFitCratonDomainRigidDirection(
                        domain,
                        directionField,
                        domainState,
                        out Double3 angularVelocity,
                        out Double3 representativeDirection,
                        out Double3 representativeNormal)) {
                    continue;
                }

                for (int index = 0; index < domain.Length; index++) {
                    int cellDomainIndex = domain[index];
                    Double3 fittedDirection = ProjectOntoTangent(
                        Double3.Cross(angularVelocity, domainState.CellCentres[cellDomainIndex]),
                        domainState.CellCentres[cellDomainIndex]);
                    if (fittedDirection.sqrMagnitude <= Double3.kEpsilon) {
                        fittedDirection = TransportTangentVector(
                            representativeDirection,
                            representativeNormal,
                            domainState.CellCentres[cellDomainIndex]);
                    }

                    if (fittedDirection.sqrMagnitude <= Double3.kEpsilon) {
                        continue;
                    }

                    Double3 currentDirection = ProjectOntoTangent(
                        directionField[cellDomainIndex],
                        domainState.CellCentres[cellDomainIndex]);
                    Double3 blendedDirection = currentDirection.sqrMagnitude > Double3.kEpsilon
                        ? currentDirection + ((fittedDirection - currentDirection) * coherenceBlend)
                        : fittedDirection;
                    directionField[cellDomainIndex] = ProjectOntoTangent(
                        blendedDirection,
                        domainState.CellCentres[cellDomainIndex]).normalized;
                }
            }
        }

        private static bool TryFitCratonDomainRigidDirection(
            IReadOnlyList<int> domain,
            IReadOnlyList<Double3> directionField,
            PropagationDomainState domainState,
            out Double3 angularVelocity,
            out Double3 representativeDirection,
            out Double3 representativeNormal) {
            double m00 = 0d;
            double m01 = 0d;
            double m02 = 0d;
            double m11 = 0d;
            double m12 = 0d;
            double m22 = 0d;
            Double3 rhs = Double3.zero;
            int contributingCellCount = 0;
            representativeDirection = Double3.zero;
            representativeNormal = Double3.forward;

            for (int index = 0; index < domain.Count; index++) {
                int cellDomainIndex = domain[index];
                Double3 direction = ProjectOntoTangent(
                    directionField[cellDomainIndex],
                    domainState.CellCentres[cellDomainIndex]);
                if (direction.sqrMagnitude <= Double3.kEpsilon) {
                    continue;
                }

                direction = direction.normalized;
                Double3 centre = domainState.CellCentres[cellDomainIndex];
                if (contributingCellCount == 0) {
                    representativeDirection = direction;
                    representativeNormal = centre;
                }

                const double weight = 1d;
                m00 += weight * (1d - (centre.x * centre.x));
                m01 += weight * (-(centre.x * centre.y));
                m02 += weight * (-(centre.x * centre.z));
                m11 += weight * (1d - (centre.y * centre.y));
                m12 += weight * (-(centre.y * centre.z));
                m22 += weight * (1d - (centre.z * centre.z));
                rhs += Double3.Cross(centre, direction) * weight;
                contributingCellCount++;
            }

            if (contributingCellCount == 0) {
                angularVelocity = Double3.zero;
                return false;
            }

            double regularization = 1e-6;
            m00 += regularization;
            m11 += regularization;
            m22 += regularization;

            return LinearAlgebra.Solve3x3Symmetric(
                m00,
                m01,
                m02,
                m11,
                m12,
                m22,
                rhs.x,
                rhs.y,
                rhs.z,
                out angularVelocity);
        }

        private static TransmittedAppliedMotionSample BuildSample(
            DirectAppliedMotionSample directSample,
            PropagationDomainState domainState,
            SourceFieldSolution aggregateField) {
            int domainIndex = domainState.ResolveDomainIndex(directSample);
            bool sampleInsidePropagationDomain = domainIndex >= 0;
            bool sampleHasMedium = domainIndex >= 0 && domainState.HasMaterial[domainIndex];

            TransmittedAppliedMotionSample transmittedSample = new() {
                Domain = directSample?.Domain ?? AppliedMotionSamplingDomain.Point,
                Label = directSample?.Label,
                CellIndex = directSample?.CellIndex,
                Position = directSample?.Position ?? Double3.forward,
                DirectAppliedMotionCmPerYear = directSample?.AppliedMotionCmPerYear ?? Double3.zero,
                AppliedMotionCmPerYear = Double3.zero
            };

            if (!sampleInsidePropagationDomain || !sampleHasMedium || aggregateField == null) {
                SetStoredAppliedMotion(transmittedSample, directSample?.AppliedMotionCmPerYear ?? Double3.zero);
            } else {
                Double3 solvedVector = aggregateField.SolvedField[domainIndex];
                SetStoredAppliedMotion(
                    transmittedSample,
                    solvedVector.magnitude > MinimumReportedMagnitudeCmPerYear ? solvedVector : Double3.zero,
                    solvedVector.magnitude,
                    ResolveSolvedDirectionVector(aggregateField, domainIndex, solvedVector));
            }

            transmittedSample.DiagnosticMessage = BuildSampleDiagnostic(
                domainState,
                sampleInsidePropagationDomain,
                sampleHasMedium,
                aggregateField?.CompletedIterations ?? 0,
                aggregateField?.LastMaxChangeCmPerYear ?? 0d);
            return transmittedSample;
        }

        private static void SetStoredAppliedMotion(
            TransmittedAppliedMotionSample sample,
            Double3 reportVector,
            double? rawMagnitudeCmPerYear = null,
            Double3? rawDirectionVector = null) {
            if (sample == null) {
                return;
            }

            sample.AppliedMotionCmPerYear = reportVector;
            sample.AppliedMotionMagnitudeCmPerYear = Math.Max(
                0d,
                rawMagnitudeCmPerYear ?? reportVector.magnitude);

            Double3 directionVector = rawDirectionVector ?? reportVector;
            double directionMagnitude = directionVector.magnitude;
            sample.AppliedMotionDirection = directionMagnitude > Double3.kEpsilon
                ? directionVector / directionMagnitude
                : Double3.zero;
        }

        private static Double3 ResolveSolvedDirectionVector(
            SourceFieldSolution solution,
            int domainIndex,
            Double3 fallbackVector) {
            if (solution?.SolvedDirectionField != null &&
                domainIndex >= 0 &&
                domainIndex < solution.SolvedDirectionField.Length &&
                solution.SolvedDirectionField[domainIndex].sqrMagnitude > Double3.kEpsilon) {
                return solution.SolvedDirectionField[domainIndex];
            }

            return fallbackVector;
        }

        private static void EnrichReachSummaries(
            IDictionary<string, TransmittedAppliedMotionSourceSummary> sourceSummaries,
            IReadOnlyDictionary<string, SourceFieldSolution> solvedFields,
            PropagationDomainState domainState) {
            foreach (KeyValuePair<string, TransmittedAppliedMotionSourceSummary> pair in sourceSummaries) {
                string sourceId = pair.Key;
                TransmittedAppliedMotionSourceSummary summary = pair.Value;
                if (summary == null) {
                    continue;
                }

                if (!domainState.CanClassifyReach ||
                    summary.Status == AppliedMotionContributionStatus.TransmissionUnavailable ||
                    !solvedFields.TryGetValue(sourceId, out SourceFieldSolution solution)) {
                    summary.ReachKind = TransmittedAppliedMotionSourceReachKind.Unavailable;
                    summary.DiagnosticMessage = BuildContributionDiagnostic(
                        summary.DiagnosticMessage,
                        domainState.UnavailabilityReason);
                    continue;
                }

                int directBoundarySeedCount = 0;
                int reachedInteriorCellCount = 0;
                int reachedOtherMarginBoundaryCellCount = 0;

                for (int domainIndex = 0; domainIndex < domainState.CellCount; domainIndex++) {
                    if (!domainState.IsPropagationFeatureCell[domainIndex]) {
                        continue;
                    }

                    bool directSeed = solution.DirectField[domainIndex].magnitude > ReachClassificationMagnitudeCmPerYear;
                    bool reachedCell =
                        domainState.HasMaterial[domainIndex] &&
                        solution.SolvedField[domainIndex].magnitude > ReachClassificationMagnitudeCmPerYear;

                    if (domainState.IsBoundaryCell[domainIndex]) {
                        if (directSeed) {
                            directBoundarySeedCount++;
                        } else if (reachedCell) {
                            reachedOtherMarginBoundaryCellCount++;
                        }

                        continue;
                    }

                    if (reachedCell) {
                        reachedInteriorCellCount++;
                    }
                }

                summary.DirectBoundarySeedCellCount = directBoundarySeedCount;
                summary.ReachedInteriorCellCount = reachedInteriorCellCount;
                summary.ReachedOtherMarginBoundaryCellCount = reachedOtherMarginBoundaryCellCount;
                summary.ReachKind = DetermineReachKind(summary, domainState);
                summary.DiagnosticMessage = BuildContributionDiagnostic(
                    summary.DiagnosticMessage,
                    BuildReachDiagnostic(summary));
            }
        }

        private static Double3 ProjectOntoTangent(Double3 vector, Double3 normal) {
            return Rotation.ProjectOntoTangent(vector, normal);
        }

        private static Double3 TransportTangentVector(Double3 vector, Double3 fromNormal, Double3 toNormal) {
            return Rotation.TransportTangentVector(vector, fromNormal, toNormal);
        }

        private static DirectAppliedMotionContribution FindContribution(
            DirectAppliedMotionSample sample,
            string sourceId) {
            if (sample?.Contributions == null || string.IsNullOrEmpty(sourceId)) {
                return null;
            }

            foreach (DirectAppliedMotionContribution contribution in sample.Contributions) {
                if (contribution?.Source?.SourceId == sourceId) {
                    return contribution;
                }
            }

            return null;
        }

        private static Dictionary<string, TransmittedAppliedMotionSourceSummary> InitializeSourceSummaries(
            DirectAppliedMotionResult sampleDirectField,
            DirectAppliedMotionResult propagationDirectField) {
            Dictionary<string, TransmittedAppliedMotionSourceSummary> summaries = new();

            if (sampleDirectField?.SourceSummaries != null && sampleDirectField.SourceSummaries.Count > 0) {
                foreach (DirectAppliedMotionSourceSummary directSummary in sampleDirectField.SourceSummaries) {
                    if (directSummary?.Source == null || string.IsNullOrEmpty(directSummary.Source.SourceId)) {
                        continue;
                    }

                    summaries[directSummary.Source.SourceId] = new TransmittedAppliedMotionSourceSummary {
                        Source = directSummary.Source,
                        Status = directSummary.Status,
                        ContributingSampleCount = 0,
                        PeakAppliedMotionCmPerYear = 0d,
                        DiagnosticMessage = directSummary.DiagnosticMessage
                    };
                }

                return summaries;
            }

            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources =
                sampleDirectField?.DiscoveredSources ?? propagationDirectField?.DiscoveredSources;
            if (discoveredSources == null) {
                return summaries;
            }

            foreach (AppliedMotionSourceHandle source in discoveredSources) {
                if (source == null || string.IsNullOrEmpty(source.SourceId)) {
                    continue;
                }

                summaries[source.SourceId] = new TransmittedAppliedMotionSourceSummary {
                    Source = source,
                    Status = AppliedMotionContributionStatus.FilteredOut,
                    DiagnosticMessage =
                        "Direct source was discovered, but the transmitted field has not found a non-zero reaching contribution inside the sampled region."
                };
            }

            return summaries;
        }

        private static void PopulateSourceSampleSummaries(
            DirectAppliedMotionResult sampleDirectField,
            IDictionary<string, TransmittedAppliedMotionSourceSummary> sourceSummaries,
            IReadOnlyDictionary<string, SourceFieldSolution> solvedFields,
            PropagationDomainState domainState) {
            if (sampleDirectField?.Samples == null ||
                sourceSummaries == null ||
                solvedFields == null ||
                domainState == null) {
                return;
            }

            foreach (DirectAppliedMotionSample directSample in sampleDirectField.Samples) {
                int domainIndex = domainState.ResolveDomainIndex(directSample);
                bool sampleInsidePropagationDomain = domainIndex >= 0;
                bool sampleHasMedium = sampleInsidePropagationDomain && domainState.HasMaterial[domainIndex];

                if (directSample?.Contributions == null) {
                    continue;
                }

                foreach (DirectAppliedMotionContribution directContribution in directSample.Contributions) {
                    if (directContribution?.Source == null ||
                        string.IsNullOrEmpty(directContribution.Source.SourceId) ||
                        !sourceSummaries.TryGetValue(
                            directContribution.Source.SourceId,
                            out TransmittedAppliedMotionSourceSummary summary)) {
                        continue;
                    }

                    if (directContribution.Status == AppliedMotionContributionStatus.Contributed &&
                        directContribution.AppliedMotionCmPerYear.sqrMagnitude > Double3.kEpsilon &&
                        sampleInsidePropagationDomain &&
                        sampleHasMedium &&
                        solvedFields.TryGetValue(directContribution.Source.SourceId, out SourceFieldSolution solution) &&
                        solution.SolvedField[domainIndex].magnitude > MinimumReportedMagnitudeCmPerYear) {
                        summary.Status = AppliedMotionContributionStatus.Contributed;
                        summary.ContributingSampleCount++;
                        summary.PeakAppliedMotionCmPerYear = Math.Max(
                            summary.PeakAppliedMotionCmPerYear,
                            solution.SolvedField[domainIndex].magnitude);
                        summary.DiagnosticMessage =
                            "Source contributes non-zero transmitted motion inside the sampled region.";
                        continue;
                    }

                    if (summary.Status == AppliedMotionContributionStatus.Contributed) {
                        continue;
                    }

                    AppliedMotionContributionStatus summaryStatus;
                    string diagnosticMessage;
                    if (directContribution.Status == AppliedMotionContributionStatus.Contributed &&
                        directContribution.AppliedMotionCmPerYear.sqrMagnitude > Double3.kEpsilon) {
                        summaryStatus = sampleInsidePropagationDomain && sampleHasMedium
                            ? AppliedMotionContributionStatus.OutsideInfluence
                            : AppliedMotionContributionStatus.TransmissionUnavailable;
                        diagnosticMessage = BuildContributionDiagnostic(
                            directContribution.DiagnosticMessage,
                            sampleInsidePropagationDomain
                                ? sampleHasMedium
                                    ? "Source transmits no non-zero motion into this sampled readout cell."
                                    : "Local sample medium data was unavailable, so transmitted reach at this sampled cell could not be evaluated."
                                : "This sample lies outside the active propagation-domain solve, so transmitted reach at this sampled cell falls back to direct motion only.");
                    } else {
                        summaryStatus = directContribution.Status;
                        diagnosticMessage = directContribution.DiagnosticMessage;
                    }

                    UpdateSummaryStatus(summary, summaryStatus, diagnosticMessage);
                }
            }
        }

        private static void UpdateSummaryStatus(
            TransmittedAppliedMotionSourceSummary summary,
            AppliedMotionContributionStatus newStatus,
            string diagnosticMessage) {
            if (summary == null) {
                return;
            }

            if (GetSummaryStatusPriority(newStatus) < GetSummaryStatusPriority(summary.Status)) {
                return;
            }

            summary.Status = newStatus;
            if (!string.IsNullOrWhiteSpace(diagnosticMessage)) {
                summary.DiagnosticMessage = diagnosticMessage;
            }
        }

        private static int GetSummaryStatusPriority(AppliedMotionContributionStatus status) {
            return status switch {
                AppliedMotionContributionStatus.TransmissionUnavailable => 4,
                AppliedMotionContributionStatus.OutsideInfluence => 3,
                AppliedMotionContributionStatus.FilteredOut => 2,
                AppliedMotionContributionStatus.InactiveAtTime => 1,
                AppliedMotionContributionStatus.MissingSourceData => 1,
                AppliedMotionContributionStatus.UnsupportedSourceKind => 1,
                _ => 0
            };
        }

        private static TransmittedAppliedMotionSummary BuildCompactWholeSystemSummary(
            PropagationDomainState domainState,
            SourceFieldSolution aggregateField,
            IReadOnlyList<AppliedMotionSourceHandle> discoveredSources,
            IReadOnlyDictionary<string, TransmittedAppliedMotionSourceSummary> sourceSummaries,
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            TransmittedAppliedMotionExecutionProfile profile =
                TransmittedAppliedMotionExecutionProfile.Ensure(executionProfile);
            TransmittedAppliedMotionAnalysisLevel analysisLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(profile.AnalysisLevel);
            TransmittedAppliedMotionSummary summary = new() {
                AnalysisLevel = analysisLevel,
                MaterialCompositionInfluence =
                    TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                        analysisLevel,
                        profile.MaterialCompositionInfluence),
                RheologyRetentionMinimum = profile.RheologyRetentionMinimum,
                RheologyRetentionMaximum = profile.RheologyRetentionMaximum,
                SampleCount = domainState?.CellCount ?? 0,
                SourceCount = discoveredSources?.Count ?? 0,
                PropagationCellCount = domainState?.Domain?.CellIndices?.Count ?? 0,
                ExternalPropagationCellCount = domainState?.Domain?.ExternalCellCount ?? 0,
                PropagationCellsWithMediumCount = domainState?.Domain?.MaterialMap?.Count ?? 0
            };
            summary.PropagationCellsMissingMediumCount = domainState?.Domain != null
                ? Math.Max(0, summary.PropagationCellCount - summary.PropagationCellsWithMediumCount)
                : 0;

            if (aggregateField?.SolvedField != null) {
                double magnitudeSum = 0d;
                for (int domainIndex = 0; domainIndex < aggregateField.SolvedField.Length; domainIndex++) {
                    double magnitude = aggregateField.SolvedField[domainIndex].magnitude;
                    if (magnitude <= Double3.kEpsilon) {
                        continue;
                    }

                    summary.ContributingSampleCount++;
                    magnitudeSum += magnitude;
                    summary.PeakAppliedMotionCmPerYear = Math.Max(summary.PeakAppliedMotionCmPerYear, magnitude);
                }

                if (summary.ContributingSampleCount > 0) {
                    summary.MeanAppliedMotionCmPerYear = magnitudeSum / summary.ContributingSampleCount;
                }
            }

            if (sourceSummaries != null) {
                foreach (TransmittedAppliedMotionSourceSummary sourceSummary in sourceSummaries.Values) {
                    if (sourceSummary?.Source == null || string.IsNullOrEmpty(sourceSummary.Source.SourceId)) {
                        continue;
                    }

                    switch (sourceSummary.Status) {
                        case AppliedMotionContributionStatus.Contributed:
                            if (sourceSummary.ContributingSampleCount > 0) {
                                summary.ContributingSourceCount++;
                            }
                            break;
                        case AppliedMotionContributionStatus.InactiveAtTime:
                            summary.InactiveSourceCount++;
                            break;
                        case AppliedMotionContributionStatus.FilteredOut:
                        case AppliedMotionContributionStatus.OutsideInfluence:
                            summary.FilteredSourceCount++;
                            break;
                        case AppliedMotionContributionStatus.UnsupportedSourceKind:
                        case AppliedMotionContributionStatus.TransmissionUnavailable:
                            summary.UnsupportedSourceCount++;
                            break;
                    }
                }
            }

            return summary;
        }

        private static void FinalizeSourceSummaries(
            TransmittedAppliedMotionResult result,
            Dictionary<string, TransmittedAppliedMotionSourceSummary> sourceSummaries,
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            result.SourceSummaries.Clear();
            if (sourceSummaries != null &&
                executionProfile.IncludesPayload(TransmittedAppliedMotionPayload.SourceSummaries)) {
                result.SourceSummaries.AddRange(sourceSummaries.Values);
                result.SourceSummaries.Sort((left, right) =>
                    string.CompareOrdinal(left.Source?.Label, right.Source?.Label));
                result.MarkPayloadMaterialized(TransmittedAppliedMotionPayload.SourceSummaries);
            }
        }

        private static string BuildSampleDiagnostic(
            PropagationDomainState domainState,
            bool sampleInsidePropagationDomain,
            bool sampleHasMedium,
            int solveIterations,
            double peakResidualCmPerYear) {
            string mediumMessage;
            if (!sampleInsidePropagationDomain) {
                mediumMessage =
                    "This sample lies outside the active propagation-domain solve, so its globe-subject value is currently a direct-motion fallback rather than a relaxed transmission solve.";
            } else if (sampleHasMedium) {
                mediumMessage = "Local sample medium data was available for the relaxation solve.";
            } else {
                mediumMessage =
                    "Local sample medium data was missing, so this sample fell back to a conservative transmission-unavailable interpretation.";
            }

            return string.Format(
                "{0} Relaxation ran the full {1}-iteration budget from an estimated {2}-hop propagation diameter. Aggregate solve used {3} iterations and ended with a final maximum update of {4:F3} cm/yr. {5}",
                domainState.Domain?.DiagnosticMessage,
                domainState.IterationBudget,
                domainState.ApproximateDiameterHops,
                solveIterations,
                peakResidualCmPerYear,
                mediumMessage);
        }

        private static string BuildSolveDiagnostic(SourceFieldSolution solution, bool sampleHasMedium) {
            if (solution == null) {
                return null;
            }

            string localMediumMessage = sampleHasMedium
                ? "Local medium cell available."
                : "Local medium cell unavailable.";

            return string.Format(
                "Relaxed from {0} direct seed cells in {1} iterations with a final maximum update of {2:F3} cm/yr. Whole-plate coupling peak {3:F3} cm/yr. {4}",
                solution.DirectSeedCount,
                solution.CompletedIterations,
                solution.LastMaxChangeCmPerYear,
                solution.PlateCouplingPeakMagnitudeCmPerYear,
                localMediumMessage);
        }

        private static string BuildContributionDiagnostic(string existingDiagnostic, string transmittedDiagnostic) {
            if (string.IsNullOrWhiteSpace(existingDiagnostic)) {
                return transmittedDiagnostic;
            }

            if (string.IsNullOrWhiteSpace(transmittedDiagnostic)) {
                return existingDiagnostic;
            }

            return string.Format("{0} {1}", existingDiagnostic, transmittedDiagnostic);
        }

        private static TransmittedAppliedMotionSourceReachKind DetermineReachKind(
            TransmittedAppliedMotionSourceSummary summary,
            PropagationDomainState domainState) {
            if (summary == null ||
                summary.Status == AppliedMotionContributionStatus.TransmissionUnavailable ||
                !domainState.CanClassifyReach) {
                return TransmittedAppliedMotionSourceReachKind.Unavailable;
            }

            if (summary.ReachedOtherMarginBoundaryCellCount > 0) {
                return TransmittedAppliedMotionSourceReachKind.OtherMarginReach;
            }

            if (summary.ReachedInteriorCellCount > 0) {
                return TransmittedAppliedMotionSourceReachKind.InteriorReach;
            }

            if (summary.DirectBoundarySeedCellCount > 0) {
                return TransmittedAppliedMotionSourceReachKind.LocalMarginOnly;
            }

            return TransmittedAppliedMotionSourceReachKind.Unavailable;
        }

        private static string BuildReachDiagnostic(TransmittedAppliedMotionSourceSummary summary) {
            if (summary == null) {
                return null;
            }

            return summary.ReachKind switch {
                TransmittedAppliedMotionSourceReachKind.OtherMarginReach =>
                    string.Format(
                        "Reach spans {0} interior cells and {1} other-margin boundary cells beyond {2} directly forced boundary seeds.",
                        summary.ReachedInteriorCellCount,
                        summary.ReachedOtherMarginBoundaryCellCount,
                        summary.DirectBoundarySeedCellCount),
                TransmittedAppliedMotionSourceReachKind.InteriorReach =>
                    string.Format(
                        "Reach extends into {0} interior cells beyond {1} directly forced boundary seeds.",
                        summary.ReachedInteriorCellCount,
                        summary.DirectBoundarySeedCellCount),
                TransmittedAppliedMotionSourceReachKind.LocalMarginOnly =>
                    string.Format(
                        "Reach remains local to {0} directly forced boundary seed cells.",
                        summary.DirectBoundarySeedCellCount),
                _ => "Reach could not be classified from the currently available propagation-domain data."
            };
        }

        private sealed class SourceFieldSolution {
            public SourceFieldSolution(
                AppliedMotionSourceHandle source,
                Double3[] directField,
                Double3[] drivingField,
                Double3[] solvedField,
                Double3[] solvedDirectionField,
                int directSeedCount,
                int completedIterations,
                double lastMaxChangeCmPerYear,
                double plateCouplingPeakMagnitudeCmPerYear) {
                Source = source;
                DirectField = directField;
                DrivingField = drivingField;
                SolvedField = solvedField;
                SolvedDirectionField = solvedDirectionField;
                DirectSeedCount = directSeedCount;
                CompletedIterations = completedIterations;
                LastMaxChangeCmPerYear = lastMaxChangeCmPerYear;
                PlateCouplingPeakMagnitudeCmPerYear = plateCouplingPeakMagnitudeCmPerYear;
            }

            public AppliedMotionSourceHandle Source { get; }

            public Double3[] DirectField { get; }

            public Double3[] DrivingField { get; }

            public Double3[] SolvedField { get; }

            public Double3[] SolvedDirectionField { get; }

            public int DirectSeedCount { get; }

            public int CompletedIterations { get; }

            public double LastMaxChangeCmPerYear { get; }

            public double PlateCouplingPeakMagnitudeCmPerYear { get; }
        }

        private readonly struct PlateCouplingModel {
            public PlateCouplingModel(Double3[] field, double peakMagnitudeCmPerYear) {
                Field = field;
                PeakMagnitudeCmPerYear = peakMagnitudeCmPerYear;
            }

            public Double3[] Field { get; }

            public double PeakMagnitudeCmPerYear { get; }

            public static PlateCouplingModel None(int cellCount) {
                return new PlateCouplingModel(new Double3[Math.Max(0, cellCount)], 0d);
            }
        }

        private readonly struct InterfaceTransmission {
            public InterfaceTransmission(double topologicalWeight, double materialRetention) {
                TopologicalWeight = topologicalWeight;
                MaterialRetention = materialRetention;
            }

            public double TopologicalWeight { get; }

            public double MaterialRetention { get; }

            public static InterfaceTransmission Neutral =>
                new(
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance,
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention);
        }

        private readonly struct RheologyRetentionProfile {
            public RheologyRetentionProfile(
                double preservation,
                double strengthPreservation,
                double lithosphereThickness,
                double thermalPreservation,
                double hydrationPreservation,
                double stiffnessPreservation,
                double lowMobilityPreservation) {
                Preservation = preservation;
                StrengthPreservation = strengthPreservation;
                LithosphereThickness = lithosphereThickness;
                ThermalPreservation = thermalPreservation;
                HydrationPreservation = hydrationPreservation;
                StiffnessPreservation = stiffnessPreservation;
                LowMobilityPreservation = lowMobilityPreservation;
            }

            public double Preservation { get; }

            public double StrengthPreservation { get; }

            public double LithosphereThickness { get; }

            public double ThermalPreservation { get; }

            public double HydrationPreservation { get; }

            public double StiffnessPreservation { get; }

            public double LowMobilityPreservation { get; }
        }

        private readonly struct NeighbourEdge {
            public NeighbourEdge(int domainIndex, double topologicalWeight, double materialRetention) {
                DomainIndex = domainIndex;
                TopologicalWeight = topologicalWeight;
                MaterialRetention = materialRetention;
            }

            public int DomainIndex { get; }

            public double TopologicalWeight { get; }

            public double MaterialRetention { get; }
        }

        private sealed class PropagationDomainState {
            private static readonly object CacheLock = new();
            private static readonly Dictionary<PropagationDomainStateCacheKey, CachedStateData> CachedSupportData = new();
            private static readonly LinkedList<PropagationDomainStateCacheKey> CacheOrder = new();

            private PropagationDomainState(
                TransmittedAppliedMotionPropagationDomain domain,
                TransmittedAppliedMotionAnalysisLevel analysisLevel,
                double materialCompositionInfluence,
                double rheologyRetentionMinimum,
                double rheologyRetentionMaximum,
                Dual dual,
                int[] cellIndices,
                Dictionary<int, int> domainIndexByCell,
                Double3[] cellCentres,
                bool[] hasMaterial,
                bool[] isPropagationFeatureCell,
                bool[] isBoundaryCell,
                List<NeighbourEdge>[] neighbourEdges,
                int[][] cratonRigidityDomains,
                int approximateDiameterHops,
                string unavailabilityReason) {
                Domain = domain;
                AnalysisLevel = TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(analysisLevel);
                MaterialCompositionInfluence = TransmittedAppliedMotionExecutionProfile
                    .ResolveEffectiveMaterialCompositionInfluence(AnalysisLevel, materialCompositionInfluence);
                RheologyRetentionMinimum =
                    TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMinimum(
                        rheologyRetentionMinimum,
                        rheologyRetentionMaximum);
                RheologyRetentionMaximum =
                    TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMaximum(
                        rheologyRetentionMinimum,
                        rheologyRetentionMaximum);
                Dual = dual;
                CellIndices = cellIndices;
                DomainIndexByCell = domainIndexByCell;
                CellCentres = cellCentres;
                HasMaterial = hasMaterial;
                IsPropagationFeatureCell = isPropagationFeatureCell;
                IsBoundaryCell = isBoundaryCell;
                NeighbourEdges = neighbourEdges;
                CratonRigidityDomains = cratonRigidityDomains ?? Array.Empty<int[]>();
                ApproximateDiameterHops = approximateDiameterHops;
                UnavailabilityReason = unavailabilityReason;
                IterationBudget = Math.Clamp((approximateDiameterHops * 4) + 16, MinimumIterationBudget, MaximumIterationBudget);
            }

            public TransmittedAppliedMotionPropagationDomain Domain { get; }

            public TransmittedAppliedMotionAnalysisLevel AnalysisLevel { get; }

            public double MaterialCompositionInfluence { get; }

            public double RheologyRetentionMinimum { get; }

            public double RheologyRetentionMaximum { get; }

            public bool ConsiderMaterialComposition =>
                AnalysisLevel != TransmittedAppliedMotionAnalysisLevel.TopologyOnly &&
                MaterialCompositionInfluence > 0d;

            public Dual Dual { get; }

            public int[] CellIndices { get; }

            public Dictionary<int, int> DomainIndexByCell { get; }

            public Double3[] CellCentres { get; }

            public bool[] HasMaterial { get; }

            public bool[] IsPropagationFeatureCell { get; }

            public bool[] IsBoundaryCell { get; }

            public List<NeighbourEdge>[] NeighbourEdges { get; }

            public int[][] CratonRigidityDomains { get; }

            public double CratonRigidityCoherenceBlend =>
                AnalysisLevel == TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention
                    ? Math.Clamp(
                        MaterialCompositionInfluence *
                        TransmittedAppliedMotionMediumDefaults.Level3CratonRigidityCoherenceBlend,
                        0d,
                        1d)
                    : 0d;

            public int ApproximateDiameterHops { get; }

            public int IterationBudget { get; }

            public string UnavailabilityReason { get; }

            public int CellCount => CellIndices.Length;

            public bool CanSolve =>
                Dual != null &&
                CellCount > 0 &&
                Domain?.MaterialMap != null &&
                Domain.MaterialMap.Count > 0;

            public bool CanClassifyReach => CanSolve && HasStructuredPropagationFeature;

            private bool HasStructuredPropagationFeature {
                get {
                    for (int index = 0; index < IsPropagationFeatureCell.Length; index++) {
                        if (IsPropagationFeatureCell[index]) {
                            return true;
                        }
                    }

                    return false;
                }
            }

            public int ResolveDomainIndex(DirectAppliedMotionSample sample) {
                if (sample == null) {
                    return -1;
                }

                if (sample.CellIndex.HasValue &&
                    DomainIndexByCell.TryGetValue(sample.CellIndex.Value, out int domainIndex)) {
                    return domainIndex;
                }

                Cell closestCell = Dual?.GetClosestCell(sample.Position);
                if (closestCell != null &&
                    DomainIndexByCell.TryGetValue(closestCell.Index, out domainIndex)) {
                    return domainIndex;
                }

                return -1;
            }

            public static PropagationDomainState TryCreate(TransmittedAppliedMotionModelContext context) {
                TransmittedAppliedMotionExecutionProfile profile =
                    TransmittedAppliedMotionExecutionProfile.Ensure(context?.ExecutionProfile);
                TransmittedAppliedMotionAnalysisLevel analysisLevel =
                    TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(profile.AnalysisLevel);
                TransmittedAppliedMotionPropagationDomain domain = context?.PropagationDomain;
                if (domain == null || domain.CellIndices.Count == 0 || domain.Resolution <= 0) {
                    return new PropagationDomainState(
                        domain,
                        analysisLevel,
                        profile.MaterialCompositionInfluence,
                        profile.RheologyRetentionMinimum,
                        profile.RheologyRetentionMaximum,
                        null,
                        Array.Empty<int>(),
                        new Dictionary<int, int>(),
                        Array.Empty<Double3>(),
                        Array.Empty<bool>(),
                        Array.Empty<bool>(),
                        Array.Empty<bool>(),
                        Array.Empty<List<NeighbourEdge>>(),
                        Array.Empty<int[]>(),
                        0,
                        "Transmission propagation domain was unavailable, so the solver could not evaluate whole-plate propagation.");
                }

                double materialCompositionInfluence =
                    TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                        analysisLevel,
                        profile.MaterialCompositionInfluence);
                CachedStateData cachedData = GetOrCreateCachedStateData(
                    domain,
                    analysisLevel,
                    materialCompositionInfluence,
                    profile.RheologyRetentionMinimum,
                    profile.RheologyRetentionMaximum);
                string unavailabilityReason = domain.MaterialMap.Count > 0
                    ? null
                    : BuildContributionDiagnostic(
                        domain.DiagnosticMessage,
                        "No usable propagation-domain medium data was available, so the relaxation solver could not run.");

                return new PropagationDomainState(
                    domain,
                    analysisLevel,
                    materialCompositionInfluence,
                    profile.RheologyRetentionMinimum,
                    profile.RheologyRetentionMaximum,
                    cachedData.Dual,
                    cachedData.CellIndices,
                    cachedData.DomainIndexByCell,
                    cachedData.CellCentres,
                    cachedData.HasMaterial,
                    cachedData.IsPropagationFeatureCell,
                    cachedData.IsBoundaryCell,
                    cachedData.NeighbourEdges,
                    cachedData.CratonRigidityDomains,
                    cachedData.ApproximateDiameterHops,
                    unavailabilityReason);
            }

            private static CachedStateData GetOrCreateCachedStateData(
                TransmittedAppliedMotionPropagationDomain domain,
                TransmittedAppliedMotionAnalysisLevel analysisLevel,
                double materialCompositionInfluence,
                double rheologyRetentionMinimum,
                double rheologyRetentionMaximum) {
                PropagationDomainStateCacheKey cacheKey =
                    PropagationDomainStateCacheKey.FromInputs(
                        domain,
                        analysisLevel,
                        materialCompositionInfluence,
                        rheologyRetentionMinimum,
                        rheologyRetentionMaximum);
                lock (CacheLock) {
                    if (CachedSupportData.TryGetValue(cacheKey, out CachedStateData cachedData)) {
                        MoveCacheKeyToTail(cacheKey);
                        return cachedData;
                    }

                    CachedStateData created = CreateCachedStateData(
                        domain,
                        analysisLevel,
                        materialCompositionInfluence,
                        rheologyRetentionMinimum,
                        rheologyRetentionMaximum);
                    CachedSupportData[cacheKey] = created;
                    CacheOrder.AddLast(cacheKey);
                    TrimCacheIfNeeded();
                    return created;
                }
            }

            private static CachedStateData CreateCachedStateData(
                TransmittedAppliedMotionPropagationDomain domain,
                TransmittedAppliedMotionAnalysisLevel analysisLevel,
                double materialCompositionInfluence,
                double rheologyRetentionMinimum,
                double rheologyRetentionMaximum) {
                Dual dual = Builder.GetOrBuild(domain.Resolution);
                int[] cellIndices = domain.CellIndices.ToArray();
                Dictionary<int, int> domainIndexByCell = new(cellIndices.Length);
                Double3[] cellCentres = new Double3[cellIndices.Length];
                bool[] hasMaterial = new bool[cellIndices.Length];

                for (int index = 0; index < cellIndices.Length; index++) {
                    int cellIndex = cellIndices[index];
                    domainIndexByCell[cellIndex] = index;
                    cellCentres[index] = dual.Cells[cellIndex].Centre;
                    hasMaterial[index] = domain.MaterialMap.ContainsKey(cellIndex);
                }

                HashSet<int> propagationFeatureCells = ResolvePropagationFeatureCells(domain, cellIndices);
                HashSet<int> propagationBoundaryCells = ResolvePropagationBoundaryCells(domain, dual, propagationFeatureCells);

                bool[] isPropagationFeatureCell = new bool[cellIndices.Length];
                bool[] isBoundaryCell = new bool[cellIndices.Length];
                for (int index = 0; index < cellIndices.Length; index++) {
                    int cellIndex = cellIndices[index];
                    isPropagationFeatureCell[index] = propagationFeatureCells.Contains(cellIndex);
                    isBoundaryCell[index] = propagationBoundaryCells.Contains(cellIndex);
                }

                List<NeighbourEdge>[] neighbourEdges = BuildNeighbourEdges(
                    dual,
                    cellIndices,
                    domainIndexByCell,
                    domain,
                    analysisLevel,
                    materialCompositionInfluence,
                    rheologyRetentionMinimum,
                    rheologyRetentionMaximum);
                int[][] cratonRigidityDomains = BuildCratonRigidityDomains(
                    dual,
                    cellIndices,
                    domainIndexByCell,
                    domain,
                    hasMaterial,
                    analysisLevel,
                    materialCompositionInfluence);
                int approximateDiameterHops = ComputeApproximateDiameterHops(cellIndices, domainIndexByCell, dual);
                return new CachedStateData(
                    dual,
                    cellIndices,
                    domainIndexByCell,
                    cellCentres,
                    hasMaterial,
                    isPropagationFeatureCell,
                    isBoundaryCell,
                    neighbourEdges,
                    cratonRigidityDomains,
                    approximateDiameterHops);
            }

            private static void MoveCacheKeyToTail(PropagationDomainStateCacheKey cacheKey) {
                LinkedListNode<PropagationDomainStateCacheKey> node = CacheOrder.Find(cacheKey);
                if (node == null || node == CacheOrder.Last) {
                    return;
                }

                CacheOrder.Remove(node);
                CacheOrder.AddLast(node);
            }

            private static void TrimCacheIfNeeded() {
                while (CacheOrder.Count > DomainStateCacheCapacity) {
                    LinkedListNode<PropagationDomainStateCacheKey> oldestNode = CacheOrder.First;
                    if (oldestNode == null) {
                        return;
                    }

                    CachedSupportData.Remove(oldestNode.Value);
                    CacheOrder.RemoveFirst();
                }
            }

            private static HashSet<int> ResolvePropagationFeatureCells(
                TransmittedAppliedMotionPropagationDomain domain,
                IReadOnlyList<int> domainCellIndices) {
                HashSet<int> propagationFeatureCells = new();
                if (domain?.PropagationFeatureCellIndices != null &&
                    domain.PropagationFeatureCellIndices.Count > 0) {
                    propagationFeatureCells.UnionWith(domain.PropagationFeatureCellIndices);
                } else {
                    propagationFeatureCells.UnionWith(domainCellIndices);
                }

                return propagationFeatureCells;
            }

            private static HashSet<int> ResolvePropagationBoundaryCells(
                TransmittedAppliedMotionPropagationDomain domain,
                Dual dual,
                HashSet<int> propagationFeatureCells) {
                HashSet<int> boundaryCells = new();
                if (domain?.BoundaryCellIndices != null && domain.BoundaryCellIndices.Count > 0) {
                    boundaryCells.UnionWith(domain.BoundaryCellIndices);
                }

                if (boundaryCells.Count == 0 && propagationFeatureCells.Count > 0) {
                    boundaryCells.UnionWith(CellCollection.TraceBoundary(dual, propagationFeatureCells, false));
                }

                return boundaryCells;
            }

            private static List<NeighbourEdge>[] BuildNeighbourEdges(
                Dual dual,
                IReadOnlyList<int> cellIndices,
                IReadOnlyDictionary<int, int> domainIndexByCell,
                TransmittedAppliedMotionPropagationDomain domain,
                TransmittedAppliedMotionAnalysisLevel analysisLevel,
                double materialCompositionInfluence,
                double rheologyRetentionMinimum,
                double rheologyRetentionMaximum) {
                List<NeighbourEdge>[] neighbourEdges = new List<NeighbourEdge>[cellIndices.Count];
                for (int index = 0; index < cellIndices.Count; index++) {
                    int cellIndex = cellIndices[index];
                    if (!domain.MaterialMap.TryGetValue(cellIndex, out MaterialData material)) {
                        continue;
                    }

                    foreach (int neighbourCellIndex in dual.Neighbourhood[cellIndex]) {
                        if (!domainIndexByCell.TryGetValue(neighbourCellIndex, out int neighbourDomainIndex) ||
                            !domain.MaterialMap.TryGetValue(neighbourCellIndex, out MaterialData neighbourMaterial)) {
                            continue;
                        }

                        InterfaceTransmission transmission = ComputeInterfaceTransmission(
                            material,
                            neighbourMaterial,
                            analysisLevel,
                            materialCompositionInfluence,
                            rheologyRetentionMinimum,
                            rheologyRetentionMaximum);
                        if (transmission.TopologicalWeight <= Double3.kEpsilon) {
                            continue;
                        }

                        neighbourEdges[index] ??= new List<NeighbourEdge>();
                        neighbourEdges[index].Add(new NeighbourEdge(
                            neighbourDomainIndex,
                            transmission.TopologicalWeight,
                            transmission.MaterialRetention));
                    }
                }

                return neighbourEdges;
            }

            private static InterfaceTransmission ComputeInterfaceTransmission(
                MaterialData left,
                MaterialData right,
                TransmittedAppliedMotionAnalysisLevel analysisLevel,
                double materialCompositionInfluence,
                double rheologyRetentionMinimum,
                double rheologyRetentionMaximum) {
                if (analysisLevel == TransmittedAppliedMotionAnalysisLevel.TopologyOnly ||
                    materialCompositionInfluence <= 0d) {
                    return InterfaceTransmission.Neutral;
                }

                if (analysisLevel == TransmittedAppliedMotionAnalysisLevel.SimpleCompositionRetention) {
                    return new InterfaceTransmission(
                        TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance,
                        ComputeLevel2SubtypeRetention(left, right, materialCompositionInfluence));
                }

                return new InterfaceTransmission(
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance,
                    ComputeLevel3RheologyRetention(
                        left,
                        right,
                        materialCompositionInfluence,
                        rheologyRetentionMinimum,
                        rheologyRetentionMaximum));
            }

            private static double ComputeLevel2SubtypeRetention(
                MaterialData left,
                MaterialData right,
                double materialCompositionInfluence) {
                double subtypeRetention = ResolveLevel2SubtypeRetention(left, right);
                return ScaleCompositionValue(
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention,
                    subtypeRetention,
                    materialCompositionInfluence,
                    TransmittedAppliedMotionMediumDefaults.Level2MinimumRetention,
                    TransmittedAppliedMotionMediumDefaults.Level2MaximumRetention);
            }

            private static double ResolveLevel2SubtypeRetention(MaterialData left, MaterialData right) {
                if (!HasKnownMaterialClass(left) || !HasKnownMaterialClass(right)) {
                    return TransmittedAppliedMotionMediumDefaults.Level2UnknownMaterialRetention;
                }

                if (left.IsCraton && right.IsCraton) {
                    return TransmittedAppliedMotionMediumDefaults.Level2CratonToCratonRetention;
                }

                if (left.IsCraton || right.IsCraton) {
                    return TransmittedAppliedMotionMediumDefaults.Level2CratonContrastRetention;
                }

                if (left.IsOrogen || right.IsOrogen) {
                    return TransmittedAppliedMotionMediumDefaults.Level2OrogenInterfaceRetention;
                }

                if (left.CrustalBasement != right.CrustalBasement) {
                    return TransmittedAppliedMotionMediumDefaults.Level2ContinentalOceanicContrastRetention;
                }

                if (left.IsContinental && right.IsContinental) {
                    return TransmittedAppliedMotionMediumDefaults.Level2ContinentalToContinentalRetention;
                }

                if (left.IsOceanic && right.IsOceanic) {
                    return TransmittedAppliedMotionMediumDefaults.Level2OceanicToOceanicRetention;
                }

                return TransmittedAppliedMotionMediumDefaults.Level2UnknownMaterialRetention;
            }

            private static double ComputeLevel3RheologyRetention(
                MaterialData left,
                MaterialData right,
                double materialCompositionInfluence,
                double rheologyRetentionMinimum,
                double rheologyRetentionMaximum) {
                double level2Baseline = ResolveLevel2SubtypeRetention(left, right);
                if (IsCratonStableContinentalTransition(left, right)) {
                    level2Baseline = Math.Max(
                        level2Baseline,
                        TransmittedAppliedMotionMediumDefaults.Level3CratonStableContinentalTransitionRetention);
                }

                if (!HasUsableRheologyData(left) || !HasUsableRheologyData(right)) {
                    return ScaleCompositionValue(
                        TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention,
                        level2Baseline,
                        materialCompositionInfluence,
                        rheologyRetentionMinimum,
                        rheologyRetentionMaximum);
                }

                RheologyRetentionProfile leftProfile = ResolveRheologyRetentionProfile(left);
                RheologyRetentionProfile rightProfile = ResolveRheologyRetentionProfile(right);
                double pairedPreservation = Math.Sqrt(
                    leftProfile.Preservation * rightProfile.Preservation);
                double contrastPenalty = 1d - (
                    ComputeRheologyContrast(leftProfile, rightProfile) *
                    TransmittedAppliedMotionMediumDefaults.Level3InterfaceContrastPenaltyWeight);
                double rheologyRetention = ResolveLevel3PropertyRetention(
                    level2Baseline,
                    pairedPreservation);
                rheologyRetention *= Math.Clamp(contrastPenalty, 0d, 1d);
                if (pairedPreservation >= TransmittedAppliedMotionMediumDefaults.Level3NeutralPreservationReference) {
                    rheologyRetention = Math.Max(rheologyRetention, level2Baseline);
                }

                return ScaleCompositionValue(
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention,
                    rheologyRetention,
                    materialCompositionInfluence,
                    rheologyRetentionMinimum,
                    rheologyRetentionMaximum);
            }

            private static double ResolveLevel3PropertyRetention(
                double level2Baseline,
                double pairedPreservation) {
                double reference =
                    TransmittedAppliedMotionMediumDefaults.Level3NeutralPreservationReference;
                double clampedBaseline = Math.Clamp(
                    level2Baseline,
                    0d,
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention);
                double clampedPreservation = Math.Clamp(pairedPreservation, 0d, 1d);
                if (clampedPreservation >= reference) {
                    double strongFraction = reference < 1d
                        ? (clampedPreservation - reference) / (1d - reference)
                        : 0d;
                    return clampedBaseline +
                           ((TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention -
                             clampedBaseline) *
                            Math.Clamp(strongFraction, 0d, 1d) *
                            TransmittedAppliedMotionMediumDefaults.Level3StrongRheologyPreservationWeight);
                }

                double weakFraction = reference > 0d
                    ? (reference - clampedPreservation) / reference
                    : 0d;
                return clampedBaseline *
                       (1d -
                        (Math.Clamp(weakFraction, 0d, 1d) *
                         TransmittedAppliedMotionMediumDefaults.Level3WeakRheologyAttenuationWeight));
            }

            private static RheologyRetentionProfile ResolveRheologyRetentionProfile(MaterialData material) {
                double strengthPreservation = Average(
                    NormalizeRange(material.OpeningTensileStrength, 0d, 10d),
                    NormalizeRange(material.Cohesion, 0d, 30d),
                    NormalizeRange(material.CompressYieldThreshold, 50d, 600d));
                double lithosphereThickness = NormalizeRange(material.LithosphereThickness, 45d, 220d);
                double thermalPreservation = 1d - NormalizeRange(material.Temperature, 300d, 900d);
                double hydrationPreservation = 1d - NormalizeRange(material.Hydration, 20d, 500d);
                double stiffnessPreservation = Average(
                    NormalizeLogRange(material.NormalStiffness, 1e6d, 1e8d),
                    NormalizeLogRange(material.TangentialStiffness, 1e6d, 1e8d));
                double lowMobilityPreservation =
                    1d - NormalizeLogRange(material.Mobility, 0.01d, 3d);

                double preservation =
                    (strengthPreservation * TransmittedAppliedMotionMediumDefaults.Level3StrengthPreservationWeight) +
                    (lithosphereThickness * TransmittedAppliedMotionMediumDefaults.Level3LithosphereThicknessWeight) +
                    (thermalPreservation * TransmittedAppliedMotionMediumDefaults.Level3ThermalPreservationWeight) +
                    (hydrationPreservation * TransmittedAppliedMotionMediumDefaults.Level3HydrationPreservationWeight) +
                    (stiffnessPreservation * TransmittedAppliedMotionMediumDefaults.Level3StiffnessPreservationWeight) +
                    (lowMobilityPreservation * TransmittedAppliedMotionMediumDefaults.Level3LowMobilityPreservationWeight);

                return new RheologyRetentionProfile(
                    Math.Clamp(preservation, 0d, 1d),
                    strengthPreservation,
                    lithosphereThickness,
                    thermalPreservation,
                    hydrationPreservation,
                    stiffnessPreservation,
                    lowMobilityPreservation);
            }

            private static double ComputeRheologyContrast(
                RheologyRetentionProfile left,
                RheologyRetentionProfile right) {
                double contrastSum =
                    Math.Abs(left.StrengthPreservation - right.StrengthPreservation) +
                    Math.Abs(left.LithosphereThickness - right.LithosphereThickness) +
                    Math.Abs(left.ThermalPreservation - right.ThermalPreservation) +
                    Math.Abs(left.HydrationPreservation - right.HydrationPreservation) +
                    Math.Abs(left.StiffnessPreservation - right.StiffnessPreservation) +
                    Math.Abs(left.LowMobilityPreservation - right.LowMobilityPreservation);
                return Math.Clamp(contrastSum / 6d, 0d, 1d);
            }

            private static bool HasUsableRheologyData(MaterialData material) {
                return material.CrustThickness > 0f &&
                    material.RigidUpperMantleThickness > 0f &&
                    material.Temperature > 0f &&
                    material.OpeningTensileStrength > 0f &&
                    material.Cohesion > 0f &&
                    material.NormalStiffness > 0f &&
                    material.TangentialStiffness > 0f;
            }

            private static double NormalizeRange(double value, double minimum, double maximum) {
                if (double.IsNaN(value) || double.IsInfinity(value) || maximum <= minimum) {
                    return 0d;
                }

                return Math.Clamp((value - minimum) / (maximum - minimum), 0d, 1d);
            }

            private static double NormalizeLogRange(double value, double minimum, double maximum) {
                if (double.IsNaN(value) ||
                    double.IsInfinity(value) ||
                    value <= 0d ||
                    minimum <= 0d ||
                    maximum <= minimum) {
                    return 0d;
                }

                double logMinimum = Math.Log10(minimum);
                double logMaximum = Math.Log10(maximum);
                return Math.Clamp((Math.Log10(value) - logMinimum) / (logMaximum - logMinimum), 0d, 1d);
            }

            private static double Average(double first, double second) {
                return (first + second) * 0.5d;
            }

            private static double Average(double first, double second, double third) {
                return (first + second + third) / 3d;
            }

            private static bool HasKnownMaterialClass(MaterialData material) {
                if (!Enum.IsDefined(typeof(CrustalBasementType), material.CrustalBasement)) {
                    return false;
                }

                return material.CrustalBasement != CrustalBasementType.Continental ||
                       Enum.IsDefined(typeof(ContinentalKind), material.ContinentalKind);
            }

            private static bool IsCratonStableContinentalTransition(MaterialData left, MaterialData right) {
                if (!HasKnownMaterialClass(left) || !HasKnownMaterialClass(right)) {
                    return false;
                }

                bool leftCratonToStableContinental =
                    left.IsCraton &&
                    right.IsContinental &&
                    !right.IsCraton &&
                    !right.IsOrogen;
                bool rightCratonToStableContinental =
                    right.IsCraton &&
                    left.IsContinental &&
                    !left.IsCraton &&
                    !left.IsOrogen;
                return leftCratonToStableContinental || rightCratonToStableContinental;
            }

            private static int[][] BuildCratonRigidityDomains(
                Dual dual,
                IReadOnlyList<int> cellIndices,
                IReadOnlyDictionary<int, int> domainIndexByCell,
                TransmittedAppliedMotionPropagationDomain domain,
                IReadOnlyList<bool> hasMaterial,
                TransmittedAppliedMotionAnalysisLevel analysisLevel,
                double materialCompositionInfluence) {
                if (dual == null ||
                    cellIndices == null ||
                    domainIndexByCell == null ||
                    domain?.MaterialMap == null ||
                    hasMaterial == null ||
                    analysisLevel != TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention ||
                    materialCompositionInfluence <= 0d) {
                    return Array.Empty<int[]>();
                }

                bool[] visited = new bool[cellIndices.Count];
                List<int[]> domains = new();
                Queue<int> frontier = new();
                for (int startDomainIndex = 0; startDomainIndex < cellIndices.Count; startDomainIndex++) {
                    if (visited[startDomainIndex] ||
                        !IsCratonRigidityDomainCell(startDomainIndex, cellIndices, domain, hasMaterial)) {
                        continue;
                    }

                    List<int> component = new();
                    visited[startDomainIndex] = true;
                    frontier.Enqueue(startDomainIndex);
                    while (frontier.Count > 0) {
                        int currentDomainIndex = frontier.Dequeue();
                        component.Add(currentDomainIndex);
                        int currentCellIndex = cellIndices[currentDomainIndex];
                        foreach (int neighbourCellIndex in dual.Neighbourhood[currentCellIndex]) {
                            if (!domainIndexByCell.TryGetValue(neighbourCellIndex, out int neighbourDomainIndex) ||
                                visited[neighbourDomainIndex] ||
                                !IsCratonRigidityDomainCell(neighbourDomainIndex, cellIndices, domain, hasMaterial)) {
                                continue;
                            }

                            visited[neighbourDomainIndex] = true;
                            frontier.Enqueue(neighbourDomainIndex);
                        }
                    }

                    if (component.Count > 1) {
                        domains.Add(component.ToArray());
                    }
                }

                return domains.Count > 0 ? domains.ToArray() : Array.Empty<int[]>();
            }

            private static bool IsCratonRigidityDomainCell(
                int domainIndex,
                IReadOnlyList<int> cellIndices,
                TransmittedAppliedMotionPropagationDomain domain,
                IReadOnlyList<bool> hasMaterial) {
                if (domainIndex < 0 ||
                    cellIndices == null ||
                    domainIndex >= cellIndices.Count ||
                    hasMaterial == null ||
                    domainIndex >= hasMaterial.Count ||
                    !hasMaterial[domainIndex]) {
                    return false;
                }

                int cellIndex = cellIndices[domainIndex];
                return domain.MaterialMap.TryGetValue(cellIndex, out MaterialData material) &&
                       material.IsCraton;
            }

            private static int ComputeApproximateDiameterHops(
                IReadOnlyList<int> cellIndices,
                IReadOnlyDictionary<int, int> domainIndexByCell,
                Dual dual) {
                if (cellIndices.Count == 0) {
                    return 0;
                }

                int firstIndex = domainIndexByCell[cellIndices[0]];
                int farthest = FindFarthestDomainIndex(firstIndex, cellIndices, domainIndexByCell, dual, out _);
                FindFarthestDomainIndex(farthest, cellIndices, domainIndexByCell, dual, out int diameterHops);
                return diameterHops;
            }

            private static int FindFarthestDomainIndex(
                int startDomainIndex,
                IReadOnlyList<int> cellIndices,
                IReadOnlyDictionary<int, int> domainIndexByCell,
                Dual dual,
                out int farthestDistance) {
                Queue<int> frontier = new();
                int[] distances = new int[cellIndices.Count];
                for (int index = 0; index < distances.Length; index++) {
                    distances[index] = -1;
                }

                frontier.Enqueue(startDomainIndex);
                distances[startDomainIndex] = 0;

                int farthestDomainIndex = startDomainIndex;
                farthestDistance = 0;

                while (frontier.Count > 0) {
                    int currentDomainIndex = frontier.Dequeue();
                    int currentCellIndex = cellIndices[currentDomainIndex];
                    int currentDistance = distances[currentDomainIndex];
                    if (currentDistance > farthestDistance) {
                        farthestDistance = currentDistance;
                        farthestDomainIndex = currentDomainIndex;
                    }

                    foreach (int neighbourCellIndex in dual.Neighbourhood[currentCellIndex]) {
                        if (!domainIndexByCell.TryGetValue(neighbourCellIndex, out int neighbourDomainIndex) ||
                            distances[neighbourDomainIndex] >= 0) {
                            continue;
                        }

                        distances[neighbourDomainIndex] = currentDistance + 1;
                        frontier.Enqueue(neighbourDomainIndex);
                    }
                }

                return farthestDomainIndex;
            }

            private sealed class CachedStateData {
                public CachedStateData(
                    Dual dual,
                    int[] cellIndices,
                    Dictionary<int, int> domainIndexByCell,
                    Double3[] cellCentres,
                    bool[] hasMaterial,
                    bool[] isPropagationFeatureCell,
                    bool[] isBoundaryCell,
                    List<NeighbourEdge>[] neighbourEdges,
                    int[][] cratonRigidityDomains,
                    int approximateDiameterHops) {
                    Dual = dual;
                    CellIndices = cellIndices;
                    DomainIndexByCell = domainIndexByCell;
                    CellCentres = cellCentres;
                    HasMaterial = hasMaterial;
                    IsPropagationFeatureCell = isPropagationFeatureCell;
                    IsBoundaryCell = isBoundaryCell;
                    NeighbourEdges = neighbourEdges;
                    CratonRigidityDomains = cratonRigidityDomains ?? Array.Empty<int[]>();
                    ApproximateDiameterHops = approximateDiameterHops;
                }

                public Dual Dual { get; }

                public int[] CellIndices { get; }

                public Dictionary<int, int> DomainIndexByCell { get; }

                public Double3[] CellCentres { get; }

                public bool[] HasMaterial { get; }

                public bool[] IsPropagationFeatureCell { get; }

                public bool[] IsBoundaryCell { get; }

                public List<NeighbourEdge>[] NeighbourEdges { get; }

                public int[][] CratonRigidityDomains { get; }

                public int ApproximateDiameterHops { get; }
            }

            private readonly struct PropagationDomainStateCacheKey : IEquatable<PropagationDomainStateCacheKey> {
                public PropagationDomainStateCacheKey(
                    int resolution,
                    TransmittedAppliedMotionAnalysisLevel analysisLevel,
                    int cellSetHash,
                    int propagationFeatureHash,
                    int boundaryHash,
                    int materialSignatureHash,
                    int materialCompositionInfluenceTenths,
                    int rheologyRetentionMinimumThousandths,
                    int rheologyRetentionMaximumThousandths) {
                    Resolution = resolution;
                    AnalysisLevel = analysisLevel;
                    CellSetHash = cellSetHash;
                    PropagationFeatureHash = propagationFeatureHash;
                    BoundaryHash = boundaryHash;
                    MaterialSignatureHash = materialSignatureHash;
                    MaterialCompositionInfluenceTenths = materialCompositionInfluenceTenths;
                    RheologyRetentionMinimumThousandths = rheologyRetentionMinimumThousandths;
                    RheologyRetentionMaximumThousandths = rheologyRetentionMaximumThousandths;
                }

                public int Resolution { get; }

                public TransmittedAppliedMotionAnalysisLevel AnalysisLevel { get; }

                public int CellSetHash { get; }

                public int PropagationFeatureHash { get; }

                public int BoundaryHash { get; }

                public int MaterialSignatureHash { get; }

                public int MaterialCompositionInfluenceTenths { get; }

                public int RheologyRetentionMinimumThousandths { get; }

                public int RheologyRetentionMaximumThousandths { get; }

                public static PropagationDomainStateCacheKey FromInputs(
                    TransmittedAppliedMotionPropagationDomain domain,
                    TransmittedAppliedMotionAnalysisLevel analysisLevel,
                    double materialCompositionInfluence,
                    double rheologyRetentionMinimum,
                    double rheologyRetentionMaximum) {
                    TransmittedAppliedMotionAnalysisLevel resolvedAnalysisLevel =
                        TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(analysisLevel);
                    int materialCompositionInfluenceTenths =
                        TransmittedAppliedMotionExecutionProfile
                            .ResolveEffectiveMaterialCompositionInfluenceTenths(
                                resolvedAnalysisLevel,
                                materialCompositionInfluence);
                    int rheologyRetentionMinimumThousandths = resolvedAnalysisLevel ==
                        TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention &&
                        materialCompositionInfluenceTenths > 0
                            ? ResolveRheologyRetentionThousandths(
                                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMinimum(
                                    rheologyRetentionMinimum,
                                    rheologyRetentionMaximum))
                            : 0;
                    int rheologyRetentionMaximumThousandths = resolvedAnalysisLevel ==
                        TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention &&
                        materialCompositionInfluenceTenths > 0
                            ? ResolveRheologyRetentionThousandths(
                                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMaximum(
                                    rheologyRetentionMinimum,
                                    rheologyRetentionMaximum))
                            : 0;
                    return new PropagationDomainStateCacheKey(
                        domain?.Resolution ?? 0,
                        resolvedAnalysisLevel,
                        HashIntSequence(domain?.CellIndices),
                        HashIntSequence(domain?.PropagationFeatureCellIndices),
                        HashIntSequence(domain?.BoundaryCellIndices),
                        HashMaterialSignature(domain, resolvedAnalysisLevel, materialCompositionInfluenceTenths > 0),
                        materialCompositionInfluenceTenths,
                        rheologyRetentionMinimumThousandths,
                        rheologyRetentionMaximumThousandths);
                }

                public bool Equals(PropagationDomainStateCacheKey other) {
                    return Resolution == other.Resolution &&
                        AnalysisLevel == other.AnalysisLevel &&
                        CellSetHash == other.CellSetHash &&
                        PropagationFeatureHash == other.PropagationFeatureHash &&
                        BoundaryHash == other.BoundaryHash &&
                        MaterialSignatureHash == other.MaterialSignatureHash &&
                        MaterialCompositionInfluenceTenths == other.MaterialCompositionInfluenceTenths &&
                        RheologyRetentionMinimumThousandths == other.RheologyRetentionMinimumThousandths &&
                        RheologyRetentionMaximumThousandths == other.RheologyRetentionMaximumThousandths;
                }

                public override bool Equals(object obj) {
                    return obj is PropagationDomainStateCacheKey other && Equals(other);
                }

                public override int GetHashCode() {
                    HashCode hash = new();
                    hash.Add(Resolution);
                    hash.Add(AnalysisLevel);
                    hash.Add(CellSetHash);
                    hash.Add(PropagationFeatureHash);
                    hash.Add(BoundaryHash);
                    hash.Add(MaterialSignatureHash);
                    hash.Add(MaterialCompositionInfluenceTenths);
                    hash.Add(RheologyRetentionMinimumThousandths);
                    hash.Add(RheologyRetentionMaximumThousandths);
                    return hash.ToHashCode();
                }

                private static int ResolveRheologyRetentionThousandths(double value) {
                    return (int)Math.Round(Math.Clamp(value, 0d, 1d) * 1000d);
                }

                private static int HashIntSequence(IReadOnlyList<int> values) {
                    HashCode hash = new();
                    if (values == null) {
                        return hash.ToHashCode();
                    }

                    hash.Add(values.Count);
                    for (int index = 0; index < values.Count; index++) {
                        hash.Add(values[index]);
                    }

                    return hash.ToHashCode();
                }

                private static int HashMaterialSignature(
                    TransmittedAppliedMotionPropagationDomain domain,
                    TransmittedAppliedMotionAnalysisLevel analysisLevel,
                    bool considerMaterialComposition) {
                    HashCode hash = new();
                    if (domain?.CellIndices == null) {
                        return hash.ToHashCode();
                    }

                    foreach (int cellIndex in domain.CellIndices) {
                        hash.Add(cellIndex);
                        if (!domain.MaterialMap.TryGetValue(cellIndex, out MaterialData material)) {
                            hash.Add(false);
                            continue;
                        }

                        hash.Add(true);
                        if (considerMaterialComposition) {
                            hash.Add(material.CrustalBasement);
                            hash.Add(material.ContinentalKind);
                            if (analysisLevel == TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention) {
                                hash.Add(material.CrustThickness);
                                hash.Add(material.RigidUpperMantleThickness);
                                hash.Add(material.Temperature);
                                hash.Add(material.Hydration);
                                hash.Add(material.Mobility);
                                hash.Add(material.OpeningTensileStrength);
                                hash.Add(material.Cohesion);
                                hash.Add(material.CompressYieldThreshold);
                                hash.Add(material.NormalStiffness);
                                hash.Add(material.TangentialStiffness);
                            }
                        }
                    }

                    return hash.ToHashCode();
                }
            }
        }
    }
}
