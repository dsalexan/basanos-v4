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
    public static class SupercontinentBreakupBreakupDeriver {
        public sealed class DerivedReadoutResult {
            public List<SupercontinentBreakupPerCellReadout> PerCellReadouts { get; set; } = new();

            public List<SupercontinentBreakupPerInterfaceReadout> PerInterfaceReadouts { get; set; } = new();

            public List<SupercontinentBreakupClusterAffinityDiagnostic> InterfaceAffinities { get; set; } = new();

            public int MaterialUnavailableCellCount { get; set; }
        }

        private const double WeakSignalEpsilonCmPerYear = 1e-5d;

        public static DerivedReadoutResult Derive(
            AnalysisContext context,
            SupercontinentBreakupAnalysisSettings settings,
            FeaturesManager manager,
            QueryContext planetQuery,
            bool hasPlanetMaterialData,
            TransmittedAppliedMotionResult transmittedField) {
            _ = manager;

            DerivedReadoutResult result = new();
            if (context.Resolution <= 0) {
                return result;
            }

            Dual dual = Builder.GetOrBuild(context.Resolution);
            if (dual?.Cells == null || dual.Cells.Length == 0) {
                return result;
            }

            Dictionary<int, MotionSample> transmittedMotionByCell = BuildTransmittedMotionLookup(
                dual,
                transmittedField?.ReadoutSamples);

            result.PerCellReadouts.AddRange(BuildGlobalCellReadouts(
                dual,
                context.Resolution,
                planetQuery,
                hasPlanetMaterialData,
                transmittedMotionByCell,
                out int materialUnavailableCellCount));
            result.MaterialUnavailableCellCount = materialUnavailableCellCount;

            bool includeInterfaceDeformationDiagnostics =
                settings?.RunInterfaceDeformationDiagnostics ?? true;
            bool includeClusterInterfaceAffinities =
                settings?.ClusterRunMode == SupercontinentBreakupClusterRunMode.FieldWithClusters;
            result.PerInterfaceReadouts.AddRange(BuildGlobalInterfaceReadouts(
                dual,
                context.Resolution,
                planetQuery,
                hasPlanetMaterialData,
                transmittedMotionByCell,
                ResolveMinimumInterfaceRelativeMotionCmPerYear(settings),
                settings,
                transmittedField?.ExecutionProfile,
                includeInterfaceDeformationDiagnostics,
                includeClusterInterfaceAffinities,
                result.InterfaceAffinities));

            return result;
        }

        private static List<SupercontinentBreakupPerCellReadout> BuildGlobalCellReadouts(
            Dual dual,
            int resolution,
            QueryContext planetQuery,
            bool hasPlanetMaterialData,
            IReadOnlyDictionary<int, MotionSample> transmittedMotionByCell,
            out int materialUnavailableCellCount) {
            List<SupercontinentBreakupPerCellReadout> cells = new();
            materialUnavailableCellCount = 0;
            if (dual?.Cells == null) {
                return cells;
            }

            double cellAreaKm2 = FeatureCompute.ComputeAreaKm2(1, resolution);
            for (int cellIndex = 0; cellIndex < dual.Cells.Length; cellIndex++) {
                transmittedMotionByCell.TryGetValue(cellIndex, out MotionSample motion);
                Double3 cellAnchor = dual.Cells[cellIndex].Centre.normalized;
                Double3 cellMotion = motion.MotionCmPerYear;
                bool hasTransmittedSample = transmittedMotionByCell.ContainsKey(cellIndex);
                bool hasTransmittedDirection = hasTransmittedSample &&
                    motion.Direction.sqrMagnitude > Double3.kEpsilon;
                bool hasMaterial = TryGetMaterial(planetQuery, hasPlanetMaterialData, cellIndex, out MaterialData cellMaterial);
                if (!hasMaterial) {
                    materialUnavailableCellCount++;
                }

                cells.Add(new SupercontinentBreakupPerCellReadout {
                    CellIndex = cellIndex,
                    CellAreaKm2 = cellAreaKm2,
                    CellCentreDirection = cellAnchor,
                    TransmittedMotionCmPerYear = cellMotion,
                    TransmittedMotionMagnitudeCmPerYear = motion.MagnitudeCmPerYear,
                    TransmittedMotionDirection = motion.Direction,
                    HasTransmittedMotionSample = hasTransmittedSample,
                    HasTransmittedMotionDirection = hasTransmittedDirection,
                    IsOceanic = hasMaterial && cellMaterial.IsOceanic,
                    HasMaterialData = hasMaterial,
                    DiagnosticStatus = hasTransmittedSample
                        ? hasTransmittedDirection
                            ? "Transmitted sample and stored direction available"
                            : "Transmitted sample available but no stored direction was resolved"
                        : "No transmitted sample available for this cell"
                });
            }

            return cells;
        }

        private static List<SupercontinentBreakupPerInterfaceReadout> BuildGlobalInterfaceReadouts(
            Dual dual,
            int resolution,
            QueryContext planetQuery,
            bool hasPlanetMaterialData,
            IReadOnlyDictionary<int, MotionSample> transmittedMotionByCell,
            double minimumInterfaceRelativeMotionCmPerYear,
            SupercontinentBreakupAnalysisSettings settings,
            TransmittedAppliedMotionExecutionProfile executionProfile,
            bool includeInterfaceDeformationDiagnostics,
            bool includeClusterInterfaceAffinities,
            List<SupercontinentBreakupClusterAffinityDiagnostic> interfaceAffinities) {
            List<SupercontinentBreakupPerInterfaceReadout> interfaces = new();
            if (dual?.Cells == null || dual.Neighbourhood == null) {
                return interfaces;
            }

            if (!includeInterfaceDeformationDiagnostics && !includeClusterInterfaceAffinities) {
                return interfaces;
            }

            interfaceAffinities ??= new List<SupercontinentBreakupClusterAffinityDiagnostic>();
            TransmittedAppliedMotionExecutionProfile normalizedProfile =
                ResolveExecutionProfile(settings, executionProfile);
            int nextInterfaceId = 0;
            for (int firstCellIndex = 0; firstCellIndex < dual.Cells.Length; firstCellIndex++) {
                int[] neighbours = dual.Neighbourhood[firstCellIndex];
                int[] reciprocalSlots = dual.ReciprocalNeighbourhood[firstCellIndex];
                if (neighbours == null) {
                    continue;
                }

                for (int edgeSlot = 0; edgeSlot < neighbours.Length; edgeSlot++) {
                    int secondCellIndex = neighbours[edgeSlot];
                    if (secondCellIndex < 0 || firstCellIndex >= secondCellIndex) {
                        continue;
                    }

                    int interfaceId = nextInterfaceId++;
                    Double3 midpoint = (dual.Cells[firstCellIndex].Centre + dual.Cells[secondCellIndex].Centre).normalized;
                    bool hasFirstMotion = transmittedMotionByCell.TryGetValue(firstCellIndex, out MotionSample fMotion);
                    bool hasSecondMotion = transmittedMotionByCell.TryGetValue(secondCellIndex, out MotionSample sMotion);
                    Double3 firstMotion = hasFirstMotion
                        ? Rotation.ProjectOntoTangent(Rotation.TransportTangentVector(
                            fMotion.MotionCmPerYear,
                            fMotion.Anchor,
                            midpoint), midpoint)
                        : Double3.zero;
                    Double3 secondMotion = hasSecondMotion
                        ? Rotation.ProjectOntoTangent(Rotation.TransportTangentVector(
                            sMotion.MotionCmPerYear,
                            sMotion.Anchor,
                            midpoint), midpoint)
                        : Double3.zero;
                    Double3 firstDirection = hasFirstMotion
                        ? Rotation.ProjectOntoTangent(Rotation.TransportTangentVector(
                            fMotion.Direction,
                            fMotion.Anchor,
                            midpoint), midpoint)
                        : Double3.zero;
                    Double3 secondDirection = hasSecondMotion
                        ? Rotation.ProjectOntoTangent(Rotation.TransportTangentVector(
                            sMotion.Direction,
                            sMotion.Anchor,
                            midpoint), midpoint)
                        : Double3.zero;

                    Double3 relativeTangential = Double3.zero;
                    double opening = 0d;
                    double closing = 0d;
                    double shear = 0d;
                    double relativeMotionMagnitudeCmPerYear = 0d;
                    bool isMeaningfulRelativeMotion = false;
                    SupercontinentBreakupInterfaceDeformationTendency tendency =
                        SupercontinentBreakupInterfaceDeformationTendency.Weak;
                    if (includeInterfaceDeformationDiagnostics) {
                        Double3 connectionDirection = ResolveConnectionDirection(
                            dual.Cells[firstCellIndex].Centre.normalized,
                            dual.Cells[secondCellIndex].Centre.normalized,
                            midpoint);
                        // Interface deformation is evaluated only in the midpoint tangent plane. Both
                        // cell motions are already transported and projected into this frame, so
                        // subtracting them here produces an interface-owned relative vector rather than
                        // a raw cross-cell tangent-vector difference.
                        Double3 relativeMotion = secondMotion - firstMotion;
                        relativeTangential = Rotation.ProjectOntoTangent(relativeMotion, midpoint);
                        double normalComponent = Double3.Dot(relativeTangential, connectionDirection);
                        opening = Math.Max(0d, normalComponent);
                        closing = Math.Max(0d, -normalComponent);
                        Double3 shearVector = relativeTangential - (connectionDirection * normalComponent);
                        shear = shearVector.magnitude;
                        relativeMotionMagnitudeCmPerYear = relativeTangential.magnitude;
                        isMeaningfulRelativeMotion =
                            relativeMotionMagnitudeCmPerYear >= minimumInterfaceRelativeMotionCmPerYear;
                        tendency = ResolveDominantTendency(
                            opening,
                            closing,
                            shear,
                            relativeMotionMagnitudeCmPerYear,
                            minimumInterfaceRelativeMotionCmPerYear);
                    }
                    bool firstHasMaterial = TryGetMaterial(planetQuery, hasPlanetMaterialData, firstCellIndex, out MaterialData firstMaterial);
                    bool secondHasMaterial = TryGetMaterial(planetQuery, hasPlanetMaterialData, secondCellIndex, out MaterialData secondMaterial);
                    bool hasMaterialData = firstHasMaterial && secondHasMaterial;
                    TransmittedAppliedMotionMaterialRetention susceptibilityRetention = hasMaterialData
                        ? TransmittedAppliedMotionMaterialRetentionHelper.Evaluate(
                            firstMaterial,
                            secondMaterial,
                            TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention,
                            settings?.TransmissionCompositionInfluence ??
                                SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence,
                            settings?.TransmissionRheologyRetentionMinimum ??
                                TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum,
                            settings?.TransmissionRheologyRetentionMaximum ??
                                TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum)
                        : TransmittedAppliedMotionMaterialRetention.Neutral(
                            TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention,
                            settings?.TransmissionCompositionInfluence ??
                                SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence,
                            settings?.TransmissionRheologyRetentionMinimum ??
                                TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum,
                            settings?.TransmissionRheologyRetentionMaximum ??
                                TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum,
                            "Material data missing on one or both cells; susceptibility falls back to neutral retention.");
                    if (hasFirstMotion && hasSecondMotion) {
                        SupercontinentBreakupPerInterfaceReadout readout = new() {
                            InterfaceId = interfaceId,
                            FirstCellIndex = firstCellIndex,
                            FirstEdgeSlot = edgeSlot,
                            SecondCellIndex = secondCellIndex,
                            SecondEdgeSlot = reciprocalSlots != null && edgeSlot < reciprocalSlots.Length
                                ? reciprocalSlots[edgeSlot]
                                : -1,
                            InterfaceLengthKm = EstimateInterfaceLengthKm(resolution),
                            InterfaceMidpointDirection = midpoint,
                            RelativeMotionCmPerYear = relativeTangential,
                            RelativeMotionMagnitudeCmPerYear = relativeMotionMagnitudeCmPerYear,
                            IsMeaningfulRelativeMotion = isMeaningfulRelativeMotion,
                            HasDeformationDiagnostic = includeInterfaceDeformationDiagnostics,
                            OpeningComponentCmPerYear = opening,
                            ClosingComponentCmPerYear = closing,
                            ShearComponentCmPerYear = shear,
                            DominantTendency = tendency,
                            HasMaterialData = hasMaterialData,
                            IsOceanicInterface = firstHasMaterial && secondHasMaterial &&
                                                 firstMaterial.IsOceanic && secondMaterial.IsOceanic,
                            HasMaterialRetention = hasMaterialData,
                            MaterialRetention = susceptibilityRetention.MaterialRetention,
                            DiagnosticStatus = includeInterfaceDeformationDiagnostics
                                ? BuildInterfaceDiagnosticStatus(
                                    tendency,
                                    relativeMotionMagnitudeCmPerYear,
                                    opening,
                                    closing,
                                    shear,
                                    minimumInterfaceRelativeMotionCmPerYear)
                                : "Interface topology retained for co-moving cluster context; opening, closing, and shear deformation diagnostics were not requested for this run."
                        };
                        PopulateMaterialSusceptibilityEvidence(
                            readout,
                            hasMaterialData,
                            firstMaterial,
                            secondMaterial,
                            susceptibilityRetention);
                        ApplyGeologicalSusceptibilityScores(
                            readout,
                            settings,
                            minimumInterfaceRelativeMotionCmPerYear);
                        interfaces.Add(readout);
                    }

                    if (includeClusterInterfaceAffinities) {
                        interfaceAffinities.Add(BuildClusterAffinityDiagnostic(
                            interfaceId,
                            firstCellIndex,
                            secondCellIndex,
                            firstMotion,
                            secondMotion,
                            firstDirection,
                            secondDirection,
                            midpoint,
                            relativeMotionMagnitudeCmPerYear,
                            hasFirstMotion,
                            hasSecondMotion,
                            hasMaterialData,
                            firstMaterial,
                            secondMaterial,
                            settings,
                            normalizedProfile));
                    }
                }
            }

            return interfaces;
        }

        /// <summary>
        /// Resolves the direction-availability diagnostic for one neighboring-cell interface. The
        /// relative-motion readout still reports cm/yr deformation evidence, but cluster membership is
        /// decided later by refitting a direction-only Euler pole to contiguous candidates.
        /// </summary>
        private static SupercontinentBreakupClusterAffinityDiagnostic BuildClusterAffinityDiagnostic(
            int interfaceId,
            int firstCellIndex,
            int secondCellIndex,
            Double3 firstMotionInInterfaceFrame,
            Double3 secondMotionInInterfaceFrame,
            Double3 firstDirectionInInterfaceFrame,
            Double3 secondDirectionInInterfaceFrame,
            Double3 interfaceMidpoint,
            double relativeMotionMagnitudeCmPerYear,
            bool hasFirstMotion,
            bool hasSecondMotion,
            bool hasMaterialData,
            MaterialData firstMaterial,
            MaterialData secondMaterial,
            SupercontinentBreakupAnalysisSettings settings,
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            double maximumResidualDegrees = ResolveMaximumClusterDirectionResidualDegrees(settings);
            TransmittedAppliedMotionMaterialRetention retention = hasMaterialData
                ? TransmittedAppliedMotionMaterialRetentionHelper.Evaluate(
                    firstMaterial,
                    secondMaterial,
                    executionProfile)
                : TransmittedAppliedMotionMaterialRetention.Neutral(
                    executionProfile.AnalysisLevel,
                    executionProfile.MaterialCompositionInfluence,
                    executionProfile.RheologyRetentionMinimum,
                    executionProfile.RheologyRetentionMaximum,
                    "Material data missing on one or both cells; direction-only clusterisation ignores material retention.");
            double firstSpeedCmPerYear = firstMotionInInterfaceFrame.magnitude;
            double secondSpeedCmPerYear = secondMotionInInterfaceFrame.magnitude;
            double speedDifferenceCmPerYear = Math.Abs(firstSpeedCmPerYear - secondSpeedCmPerYear);
            bool hasFirstDirection = firstDirectionInInterfaceFrame.sqrMagnitude > Double3.kEpsilon;
            bool hasSecondDirection = secondDirectionInInterfaceFrame.sqrMagnitude > Double3.kEpsilon;
            bool directionCompatibilityAvailable =
                hasFirstDirection && hasSecondDirection;
            double directionDifferenceDegrees = directionCompatibilityAvailable
                ? Rotation.TangentAngleDegrees(
                    firstDirectionInInterfaceFrame,
                    interfaceMidpoint,
                    secondDirectionInInterfaceFrame,
                    interfaceMidpoint)
                : 0d;
            bool hasTransmittedMotionSamples = hasFirstMotion && hasSecondMotion;
            bool directionCompatible =
                directionCompatibilityAvailable &&
                directionDifferenceDegrees <= maximumResidualDegrees;
            bool linkCandidate =
                hasTransmittedMotionSamples &&
                directionCompatibilityAvailable;
            return new SupercontinentBreakupClusterAffinityDiagnostic {
                InterfaceId = interfaceId,
                FirstCellIndex = firstCellIndex,
                SecondCellIndex = secondCellIndex,
                BaseCoMotionToleranceCmPerYear = 0d,
                BaseSpeedToleranceCmPerYear = 0d,
                MaximumClusterDirectionResidualDegrees = maximumResidualDegrees,
                HasMaterialRetention = hasMaterialData,
                MaterialRetention = retention.MaterialRetention,
                CohesionScore = 0.5d,
                CohesionToleranceMultiplier = 1.0d,
                EffectiveCoMotionToleranceCmPerYear = 0d,
                EffectiveSpeedToleranceCmPerYear = 0d,
                DirectionDifferenceDegrees = directionDifferenceDegrees,
                SpeedDifferenceCmPerYear = speedDifferenceCmPerYear,
                IsSpeedMagnitudeConsidered = false,
                MinimumClusterTransmittedSpeedCmPerYear = 0d,
                HasTransmittedMotionSamples = hasTransmittedMotionSamples,
                FirstCellHasTransmittedDirection = hasFirstDirection,
                SecondCellHasTransmittedDirection = hasSecondDirection,
                FirstCellMeetsClusterSpeedFloor = hasFirstMotion,
                SecondCellMeetsClusterSpeedFloor = hasSecondMotion,
                MeetsClusterSpeedFloor = hasTransmittedMotionSamples,
                IsRelativeMotionCompatible = true,
                IsSpeedCompatible = true,
                DirectionCompatibilityAvailable = directionCompatibilityAvailable,
                IsDirectionCompatible = directionCompatible,
                IsClusterLinkCandidate = linkCandidate,
                IsCoMotionCompatible = linkCandidate,
                DiagnosticStatus = BuildClusterAffinityStatus(
                    linkCandidate,
                    hasTransmittedMotionSamples,
                    hasFirstDirection,
                    hasSecondDirection,
                    directionDifferenceDegrees,
                    maximumResidualDegrees,
                    settings?.ClusterMetric ?? SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual,
                    hasMaterialData,
                    retention)
            };
        }

        /// <summary>
        /// Legacy compatibility path for the retired susceptibility-weighted candidate model. The active
        /// deformation-potential flow runs after cluster membership through
        /// <see cref="SupercontinentBreakupDeformationPotentialDeriver"/> and should be used by product
        /// surfaces instead of this local relative-motion weighting pass.
        /// </summary>
        public static void ApplyGeologicalSusceptibilityScores(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> readouts,
            SupercontinentBreakupAnalysisSettings settings) {
            if (readouts == null) {
                return;
            }

            double minimumInterfaceRelativeMotionCmPerYear =
                ResolveMinimumInterfaceRelativeMotionCmPerYear(settings);
            for (int index = 0; index < readouts.Count; index++) {
                ApplyGeologicalSusceptibilityScores(
                    readouts[index],
                    settings,
                    minimumInterfaceRelativeMotionCmPerYear);
            }
        }

        /// <summary>
        /// Aggregates neighboring-cell interface potential scores back onto adjacent cells for optional
        /// cell fill visualization. The cell value is the strongest nearby interface potential; it is not
        /// deformation at the cell centre and does not alter cell material, motion, or cluster identity.
        /// </summary>
        public static void ApplyAdjacentCellCandidateAggregation(
            IReadOnlyList<SupercontinentBreakupPerCellReadout> cells,
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> interfaces) {
            if (cells == null) {
                return;
            }

            Dictionary<int, SupercontinentBreakupPerCellReadout> cellByIndex = new();
            for (int index = 0; index < cells.Count; index++) {
                SupercontinentBreakupPerCellReadout cell = cells[index];
                if (cell == null) {
                    continue;
                }

                cell.NearbyInterfaceDeformationCandidateScore = 0d;
                cell.NearbyInterfaceDeformationTendency =
                    SupercontinentBreakupInterfaceDeformationTendency.Weak;
                cellByIndex[cell.CellIndex] = cell;
            }

            if (interfaces == null) {
                return;
            }

            for (int index = 0; index < interfaces.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = interfaces[index];
                if (readout == null ||
                    readout.DominantWeightedCandidateScore <= 0d ||
                    readout.DominantWeightedCandidateTendency ==
                    SupercontinentBreakupInterfaceDeformationTendency.Weak) {
                    continue;
                }

                ApplyAdjacentCellCandidate(
                    cellByIndex,
                    readout.FirstCellIndex,
                    readout.DominantWeightedCandidateScore,
                    readout.DominantWeightedCandidateTendency);
                ApplyAdjacentCellCandidate(
                    cellByIndex,
                    readout.SecondCellIndex,
                    readout.DominantWeightedCandidateScore,
                    readout.DominantWeightedCandidateTendency);
            }
        }

        private static void ApplyAdjacentCellCandidate(
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellByIndex,
            int cellIndex,
            double candidateScore,
            SupercontinentBreakupInterfaceDeformationTendency tendency) {
            if (cellByIndex == null ||
                !cellByIndex.TryGetValue(cellIndex, out SupercontinentBreakupPerCellReadout cell) ||
                cell == null ||
                candidateScore <= cell.NearbyInterfaceDeformationCandidateScore) {
                return;
            }

            cell.NearbyInterfaceDeformationCandidateScore = Math.Clamp(candidateScore, 0d, 1d);
            cell.NearbyInterfaceDeformationTendency = tendency;
        }

        private static void PopulateMaterialSusceptibilityEvidence(
            SupercontinentBreakupPerInterfaceReadout readout,
            bool hasMaterialData,
            MaterialData firstMaterial,
            MaterialData secondMaterial,
            TransmittedAppliedMotionMaterialRetention retention) {
            if (readout == null || !hasMaterialData) {
                return;
            }

            readout.RheologyWeaknessSusceptibilityScore =
                1d - Math.Clamp(retention.MaterialRetention, 0d, 1d);
            readout.MaterialContrastSusceptibilityScore =
                ResolveMaterialContrastSusceptibility(firstMaterial, secondMaterial);
            readout.WeakZoneSusceptibilityScore =
                ResolveWeakZoneSusceptibility(firstMaterial, secondMaterial);
            readout.CratonInteriorSuppressionScore =
                firstMaterial.IsCraton && secondMaterial.IsCraton
                    ? SupercontinentBreakupAnalysisDefaults.CratonInteriorSuppression
                    : 0d;
        }

        private static void ApplyGeologicalSusceptibilityScores(
            SupercontinentBreakupPerInterfaceReadout readout,
            SupercontinentBreakupAnalysisSettings settings,
            double minimumInterfaceRelativeMotionCmPerYear) {
            if (readout == null) {
                return;
            }

            PopulateBaseCandidateScores(readout, minimumInterfaceRelativeMotionCmPerYear);
            PopulateClusterContextSusceptibility(readout);

            bool useWeighting =
                settings?.UseGeologicalSusceptibilityWeighting ??
                SupercontinentBreakupAnalysisDefaults.DefaultUseGeologicalSusceptibilityWeighting;
            double multiplier = useWeighting
                ? ResolveGeologicalSusceptibilityMultiplier(readout, settings)
                : 1d;
            readout.GeologicalSusceptibilityMultiplier = multiplier;
            readout.WeightedOpeningCandidateScore =
                Math.Clamp(readout.OpeningCandidateBaseScore * multiplier, 0d, 1d);
            readout.WeightedClosingCandidateScore =
                Math.Clamp(readout.ClosingCandidateBaseScore * multiplier, 0d, 1d);
            readout.WeightedShearCandidateScore =
                Math.Clamp(readout.ShearCandidateBaseScore * multiplier, 0d, 1d);
            readout.WeightedMixedCandidateScore =
                Math.Clamp(readout.MixedCandidateBaseScore * multiplier, 0d, 1d);
            ResolveDominantWeightedCandidate(readout);
        }

        private static void PopulateBaseCandidateScores(
            SupercontinentBreakupPerInterfaceReadout readout,
            double minimumInterfaceRelativeMotionCmPerYear) {
            if (!readout.HasDeformationDiagnostic ||
                readout.DominantTendency == SupercontinentBreakupInterfaceDeformationTendency.Weak ||
                readout.RelativeMotionMagnitudeCmPerYear <= WeakSignalEpsilonCmPerYear) {
                readout.OpeningCandidateBaseScore = 0d;
                readout.ClosingCandidateBaseScore = 0d;
                readout.ShearCandidateBaseScore = 0d;
                readout.MixedCandidateBaseScore = 0d;
                return;
            }

            double relativeMotion = readout.RelativeMotionMagnitudeCmPerYear;
            double significance = minimumInterfaceRelativeMotionCmPerYear > WeakSignalEpsilonCmPerYear
                ? Math.Clamp(relativeMotion / minimumInterfaceRelativeMotionCmPerYear, 0d, 1d)
                : 1d;
            readout.OpeningCandidateBaseScore =
                Math.Clamp((readout.OpeningComponentCmPerYear / relativeMotion) * significance, 0d, 1d);
            readout.ClosingCandidateBaseScore =
                Math.Clamp((readout.ClosingComponentCmPerYear / relativeMotion) * significance, 0d, 1d);
            readout.ShearCandidateBaseScore =
                Math.Clamp((readout.ShearComponentCmPerYear / relativeMotion) * significance, 0d, 1d);
            readout.MixedCandidateBaseScore =
                ResolveMixedCandidateBaseScore(readout, relativeMotion, significance);
        }

        private static double ResolveMixedCandidateBaseScore(
            SupercontinentBreakupPerInterfaceReadout readout,
            double relativeMotion,
            double significance) {
            if (readout.DominantTendency != SupercontinentBreakupInterfaceDeformationTendency.Mixed) {
                return 0d;
            }

            double significantShareThreshold =
                SupercontinentBreakupAnalysisDefaults.MixedCandidateComponentShareThreshold;
            double mixedShareSum = 0d;
            int significantCount = 0;
            AddSignificantComponentShare(
                readout.OpeningComponentCmPerYear,
                relativeMotion,
                significantShareThreshold,
                ref mixedShareSum,
                ref significantCount);
            AddSignificantComponentShare(
                readout.ClosingComponentCmPerYear,
                relativeMotion,
                significantShareThreshold,
                ref mixedShareSum,
                ref significantCount);
            AddSignificantComponentShare(
                readout.ShearComponentCmPerYear,
                relativeMotion,
                significantShareThreshold,
                ref mixedShareSum,
                ref significantCount);

            return significantCount > 1
                ? Math.Clamp((mixedShareSum / significantCount) * significance, 0d, 1d)
                : 0d;
        }

        private static void AddSignificantComponentShare(
            double componentCmPerYear,
            double relativeMotionCmPerYear,
            double significantShareThreshold,
            ref double mixedShareSum,
            ref int significantCount) {
            if (relativeMotionCmPerYear <= WeakSignalEpsilonCmPerYear) {
                return;
            }

            double share = Math.Clamp(componentCmPerYear / relativeMotionCmPerYear, 0d, 1d);
            if (share < significantShareThreshold) {
                return;
            }

            mixedShareSum += share;
            significantCount++;
        }

        private static void PopulateClusterContextSusceptibility(
            SupercontinentBreakupPerInterfaceReadout readout) {
            if (readout == null || !readout.HasClusterMembershipContext) {
                readout.ClusterContextSusceptibilityScore = 0d;
                return;
            }

            readout.ClusterContextSusceptibilityScore = readout.FirstClusterId != readout.SecondClusterId
                ? SupercontinentBreakupAnalysisDefaults.ClusterSeparationBoost
                : -SupercontinentBreakupAnalysisDefaults.InternalClusterInteriorSuppression;
        }

        private static double ResolveGeologicalSusceptibilityMultiplier(
            SupercontinentBreakupPerInterfaceReadout readout,
            SupercontinentBreakupAnalysisSettings settings) {
            settings ??= new SupercontinentBreakupAnalysisSettings();
            double multiplier = 1d;
            multiplier += settings.RheologySusceptibilityInfluence *
                          readout.RheologyWeaknessSusceptibilityScore;
            multiplier += settings.MaterialContrastSusceptibilityInfluence *
                          readout.MaterialContrastSusceptibilityScore;
            multiplier += settings.WeakZoneSusceptibilityInfluence *
                          readout.WeakZoneSusceptibilityScore;
            multiplier += settings.ClusterSeparationSusceptibilityInfluence *
                          readout.ClusterContextSusceptibilityScore;
            multiplier -= readout.CratonInteriorSuppressionScore;
            return Math.Clamp(
                multiplier,
                SupercontinentBreakupAnalysisDefaults.MinimumSusceptibilityMultiplier,
                SupercontinentBreakupAnalysisDefaults.MaximumSusceptibilityMultiplier);
        }

        private static void ResolveDominantWeightedCandidate(
            SupercontinentBreakupPerInterfaceReadout readout) {
            double bestScore = readout.WeightedOpeningCandidateScore;
            SupercontinentBreakupInterfaceDeformationTendency tendency =
                SupercontinentBreakupInterfaceDeformationTendency.Opening;

            if (readout.WeightedClosingCandidateScore > bestScore) {
                bestScore = readout.WeightedClosingCandidateScore;
                tendency = SupercontinentBreakupInterfaceDeformationTendency.Closing;
            }

            if (readout.WeightedShearCandidateScore > bestScore) {
                bestScore = readout.WeightedShearCandidateScore;
                tendency = SupercontinentBreakupInterfaceDeformationTendency.Shearing;
            }

            if (readout.WeightedMixedCandidateScore > bestScore) {
                bestScore = readout.WeightedMixedCandidateScore;
                tendency = SupercontinentBreakupInterfaceDeformationTendency.Mixed;
            }

            readout.DominantWeightedCandidateScore = Math.Clamp(bestScore, 0d, 1d);
            readout.DominantWeightedCandidateTendency =
                readout.DominantWeightedCandidateScore >=
                SupercontinentBreakupAnalysisDefaults.MinimumVisibleDeformationCandidateScore
                    ? tendency
                    : SupercontinentBreakupInterfaceDeformationTendency.Weak;
        }

        private static double ResolveMaterialContrastSusceptibility(
            MaterialData firstMaterial,
            MaterialData secondMaterial) {
            if (firstMaterial.CrustalBasement != secondMaterial.CrustalBasement) {
                return 1.0d;
            }

            bool cratonOrogen =
                (firstMaterial.IsCraton && secondMaterial.IsOrogen) ||
                (secondMaterial.IsCraton && firstMaterial.IsOrogen);
            if (cratonOrogen) {
                return 0.90d;
            }

            if (firstMaterial.IsCraton != secondMaterial.IsCraton) {
                return 0.65d;
            }

            if (firstMaterial.IsOrogen || secondMaterial.IsOrogen) {
                return 0.50d;
            }

            if (firstMaterial.IsOceanic && secondMaterial.IsOceanic) {
                return ResolveOceanicAgeContrastSusceptibility(firstMaterial, secondMaterial);
            }

            return 0d;
        }

        private static double ResolveOceanicAgeContrastSusceptibility(
            MaterialData firstMaterial,
            MaterialData secondMaterial) {
            if (!firstMaterial.HasOceanicAge || !secondMaterial.HasOceanicAge) {
                return 0d;
            }

            // OceanAge currently stores repository-specific ridge-distance age units rather than Ma.
            // Keep this a gentle contrast signal until those units are product-normalized.
            double ageDifference = Math.Abs(firstMaterial.OceanAge - secondMaterial.OceanAge);
            return Math.Clamp(ageDifference / 100d, 0d, 0.35d);
        }

        private static double ResolveWeakZoneSusceptibility(
            MaterialData firstMaterial,
            MaterialData secondMaterial) {
            double weakZoneScore = 0d;
            if (firstMaterial.IsOrogen || secondMaterial.IsOrogen) {
                weakZoneScore = 0.60d;
            }

            // TODO: Add explicit susceptibility inputs for failed rifts, aulacogens, prior rifts,
            // sutures, hotspots, and LIP markers when those data are represented in feature/material
            // state. Until then, do not invent hidden weak-zone evidence.
            return weakZoneScore;
        }

        private static string BuildClusterAffinityStatus(
            bool linkCandidate,
            bool hasTransmittedMotionSamples,
            bool hasFirstDirection,
            bool hasSecondDirection,
            double directionDifferenceDegrees,
            double maximumResidualDegrees,
            SupercontinentBreakupClusterMetric clusterMetric,
            bool hasMaterialData,
            TransmittedAppliedMotionMaterialRetention retention) {
            if (!hasTransmittedMotionSamples) {
                return "Cluster affinity unavailable because one or both cells have no transmitted-motion sample.";
            }

            if (!hasFirstDirection || !hasSecondDirection) {
                return "Cluster affinity unavailable because one or both transmitted samples have no stored direction. Zero-magnitude samples are expected to keep a solved direction.";
            }

            string materialStatus = hasMaterialData
                ? $"Material retention was recorded but ignored for direction-only clusterisation. {retention.DiagnosticStatus}"
                : "Material data missing; material composition is ignored for direction-only clusterisation.";
            string metricStatus = clusterMetric == SupercontinentBreakupClusterMetric.SphericalFlowCoherence
                ? "Final membership is decided by spherical flow coherence after accumulating interface direction-change energy along accepted paths; both the candidate path error and cluster RMS must pass, not this local angle alone."
                : "Final membership is decided by fitted Euler-pole residual, not this local angle.";
            return linkCandidate
                ? $"Cluster adjacency candidate available; stored transmitted-motion directions differ by {directionDifferenceDegrees:F1} degrees in the interface midpoint tangent plane. {metricStatus} Magnitude and composition were ignored. {materialStatus}"
                : $"Cluster adjacency unavailable because one or both cells lack transmitted samples or stored directions. Final membership uses the selected direction-only metric when adjacency is available. Magnitude and composition were ignored. {materialStatus}";
        }

        private static TransmittedAppliedMotionExecutionProfile ResolveExecutionProfile(
            SupercontinentBreakupAnalysisSettings settings,
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            if (executionProfile != null) {
                return TransmittedAppliedMotionExecutionProfile.CreateNormalizedForExecution(executionProfile);
            }

            settings ??= new SupercontinentBreakupAnalysisSettings();
            return TransmittedAppliedMotionExecutionProfile.CreateNormalizedForExecution(
                new TransmittedAppliedMotionExecutionProfile {
                    AnalysisLevel = settings.TransmissionAnalysisLevel,
                    MaterialCompositionInfluence = settings.TransmissionCompositionInfluence,
                    RheologyRetentionMinimum = settings.TransmissionRheologyRetentionMinimum,
                    RheologyRetentionMaximum = settings.TransmissionRheologyRetentionMaximum
                });
        }

        private static double ResolveMaximumClusterDirectionResidualDegrees(
            SupercontinentBreakupAnalysisSettings settings) {
            double tolerance = settings?.MaximumClusterDirectionResidualDegrees ??
                SupercontinentBreakupAnalysisDefaults.DefaultMaximumClusterDirectionResidualDegrees;
            return double.IsNaN(tolerance) || double.IsInfinity(tolerance)
                ? SupercontinentBreakupAnalysisDefaults.DefaultMaximumClusterDirectionResidualDegrees
                : Math.Max(0d, tolerance);
        }

        private static Dictionary<int, MotionSample> BuildTransmittedMotionLookup(
            Dual dual,
            IReadOnlyList<TransmittedAppliedMotionSample> samples) {
            Dictionary<int, MotionSample> lookup = new();
            if (dual?.Cells == null || samples == null) {
                return lookup;
            }

            for (int sampleIndex = 0; sampleIndex < samples.Count; sampleIndex++) {
                TransmittedAppliedMotionSample sample = samples[sampleIndex];
                int cellIndex = ResolveSampleCellIndex(sample, dual);
                if (cellIndex < 0) {
                    continue;
                }

                Double3 anchor = dual.Cells[cellIndex].Centre.normalized;
                Double3 direction = Rotation.ProjectOntoTangent(sample.AppliedMotionDirection, anchor);
                lookup[cellIndex] = new MotionSample(
                    anchor,
                    Rotation.ProjectOntoTangent(sample.AppliedMotionCmPerYear, anchor),
                    sample.AppliedMotionMagnitudeCmPerYear,
                    direction.magnitude > Double3.kEpsilon ? direction.normalized : Double3.zero);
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

        private static string BuildInterfaceDiagnosticStatus(
            SupercontinentBreakupInterfaceDeformationTendency tendency,
            double totalRelativeSpeedCmPerYear,
            double openingCmPerYear,
            double closingCmPerYear,
            double shearCmPerYear,
            double minimumInterfaceRelativeMotionCmPerYear) {
            if (tendency == SupercontinentBreakupInterfaceDeformationTendency.Weak) {
                return $"Weak current relative transmitted motion below {minimumInterfaceRelativeMotionCmPerYear:F2} cm/yr threshold.";
            }

            return $"Current interface deformation tendency resolved in the interface midpoint tangent plane: {tendency} (total {totalRelativeSpeedCmPerYear:F3} cm/yr, opening {openingCmPerYear:F3} cm/yr, closing {closingCmPerYear:F3} cm/yr, shear {shearCmPerYear:F3} cm/yr). This is a snapshot diagnostic, not a future deformation guarantee.";
        }

        private static SupercontinentBreakupInterfaceDeformationTendency ResolveDominantTendency(
            double opening,
            double closing,
            double shear,
            double relativeMotionMagnitudeCmPerYear,
            double minimumInterfaceRelativeMotionCmPerYear) {
            double strongest = Math.Max(Math.Max(opening, closing), shear);
            if (relativeMotionMagnitudeCmPerYear < minimumInterfaceRelativeMotionCmPerYear ||
                strongest <= WeakSignalEpsilonCmPerYear) {
                return SupercontinentBreakupInterfaceDeformationTendency.Weak;
            }

            bool divergent = opening >= strongest * 0.65d;
            bool compressive = closing >= strongest * 0.65d;
            bool shearing = shear >= strongest * 0.65d;
            if ((divergent ? 1 : 0) + (compressive ? 1 : 0) + (shearing ? 1 : 0) > 1) {
                return SupercontinentBreakupInterfaceDeformationTendency.Mixed;
            }

            if (divergent) {
                return SupercontinentBreakupInterfaceDeformationTendency.Opening;
            }

            if (compressive) {
                return SupercontinentBreakupInterfaceDeformationTendency.Closing;
            }

            return shearing
                ? SupercontinentBreakupInterfaceDeformationTendency.Shearing
                : SupercontinentBreakupInterfaceDeformationTendency.Mixed;
        }

        private static double ResolveMinimumInterfaceRelativeMotionCmPerYear(
            SupercontinentBreakupAnalysisSettings settings) {
            double threshold = settings?.MinimumInterfaceRelativeMotionCmPerYear ??
                               SupercontinentBreakupAnalysisDefaults.DefaultMinimumInterfaceRelativeMotionCmPerYear;
            return double.IsNaN(threshold) || double.IsInfinity(threshold)
                ? SupercontinentBreakupAnalysisDefaults.DefaultMinimumInterfaceRelativeMotionCmPerYear
                : Math.Max(0d, threshold);
        }

        private static Double3 ResolveConnectionDirection(Double3 firstDirection, Double3 secondDirection, Double3 midpoint) {
            Double3 connectingPlaneNormal = Double3.Cross(firstDirection, secondDirection);
            if (connectingPlaneNormal.sqrMagnitude <= Double3.kEpsilon) {
                return ResolveFallbackConnectionDirection(secondDirection, midpoint);
            }

            Double3 tangent = Double3.Cross(connectingPlaneNormal.normalized, midpoint);
            return tangent.sqrMagnitude > Double3.kEpsilon
                ? tangent.normalized
                : ResolveFallbackConnectionDirection(secondDirection, midpoint);
        }

        private static Double3 ResolveFallbackConnectionDirection(Double3 secondDirection, Double3 midpoint) {
            Double3 tangent = Rotation.ProjectOntoTangent(secondDirection, midpoint);
            if (tangent.sqrMagnitude > Double3.kEpsilon) {
                return tangent.normalized;
            }

            Double3 east = Rotation.ProjectOntoTangent(Double3.right, midpoint);
            if (east.sqrMagnitude > Double3.kEpsilon) {
                return east.normalized;
            }

            return Rotation.ProjectOntoTangent(Double3.up, midpoint).normalized;
        }

        private static Double3 ResolveTangentialMotion(Double3 anchor, Double3 motion) {
            return Rotation.ProjectOntoTangent(motion, anchor);
        }

        private static bool TryGetMaterial(
            QueryContext planetQuery,
            bool hasPlanetMaterialData,
            int cellIndex,
            out MaterialData materialData) {
            materialData = default;
            if (!hasPlanetMaterialData || planetQuery == null || cellIndex < 0) {
                return false;
            }

            materialData = planetQuery.GetCellData(cellIndex);
            return true;
        }

        private static double EstimateInterfaceLengthKm(int resolution) {
            if (resolution <= 0) {
                return 0d;
            }

            int totalCellCount = Dual.NumberOfCells(resolution);
            if (totalCellCount <= 0) {
                return 0d;
            }

            double averageCellAreaKm2 = Earth.SurfaceAreaKm2 / totalCellCount;
            double averageCellRadiusKm = Math.Sqrt(averageCellAreaKm2 / Math.PI);
            return averageCellRadiusKm * 1.35d;
        }

        private readonly struct MotionSample {
            public MotionSample(
                Double3 anchor,
                Double3 motionCmPerYear,
                double magnitudeCmPerYear,
                Double3 direction) {
                Anchor = anchor;
                MotionCmPerYear = motionCmPerYear;
                MagnitudeCmPerYear = magnitudeCmPerYear;
                Direction = direction;
            }

            public Double3 Anchor { get; }

            public Double3 MotionCmPerYear { get; }

            public double MagnitudeCmPerYear { get; }

            public Double3 Direction { get; }
        }

    }
}
