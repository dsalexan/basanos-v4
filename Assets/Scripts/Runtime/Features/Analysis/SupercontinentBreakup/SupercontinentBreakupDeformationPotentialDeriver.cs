using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Kinematics.AppliedMotion;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    /// <summary>
    /// Scores deformation potential after co-moving cluster membership exists. The pass deliberately
    /// runs after cluster derivation because clusters are the moving material domains for this product;
    /// weak rheology and material context can localize a scored interface but never create potential
    /// without cluster, source-competition, or residual motion evidence in the interface midpoint frame.
    /// </summary>
    public static class SupercontinentBreakupDeformationPotentialDeriver {
        private const double Epsilon = 1e-6d;

        public static void Apply(
            SupercontinentBreakupAnalysisSettings settings,
            int resolution,
            IReadOnlyList<SupercontinentBreakupPerCellReadout> cells,
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> interfaces,
            SupercontinentBreakupClusterResult clusterResult,
            SupercontinentBreakupSourceResolvedMotionSet sourceResolvedMotion) {
            if (interfaces == null) {
                return;
            }

            settings ??= new SupercontinentBreakupAnalysisSettings();
            if (!settings.RunDeformationPotential) {
                ResetAll(
                    interfaces,
                    "Deformation potential was not requested for this run.");
                return;
            }

            if (!HasUsableClusters(clusterResult)) {
                ResetAll(
                    interfaces,
                    "Deformation potential requires derived co-moving clusters and was skipped. Enable Derive Co-Moving Clusters and rerun; the old local relative-motion candidate fallback is intentionally retired.");
                return;
            }

            Dual dual = resolution > 0 ? Builder.GetOrBuild(resolution) : null;
            if (dual?.Cells == null) {
                ResetAll(
                    interfaces,
                    "Deformation potential was skipped because the active planet grid is unavailable.");
                return;
            }

            Dictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex = BuildCellReadoutLookup(cells);
            Dictionary<int, SupercontinentBreakupClusterMembership> clusterById = BuildClusterLookup(clusterResult);
            Dictionary<int, ClusterMotionModel> clusterModelById =
                BuildClusterMotionModels(dual, clusterById, cellReadoutByIndex);
            PotentialWorkingScore[] workingScores = new PotentialWorkingScore[interfaces.Count];

            for (int index = 0; index < interfaces.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = interfaces[index];
                workingScores[index] = ScoreInterface(
                    settings,
                    dual,
                    readout,
                    cellReadoutByIndex,
                    clusterById,
                    clusterModelById,
                    sourceResolvedMotion);
            }

            if (settings.UseOneRingDeformationPotentialSmoothing) {
                ApplyOneRingSmoothing(settings, interfaces, workingScores);
            }

            for (int index = 0; index < interfaces.Count; index++) {
                CommitPotentialScore(settings, interfaces[index], workingScores[index]);
            }
        }

        private static PotentialWorkingScore ScoreInterface(
            SupercontinentBreakupAnalysisSettings settings,
            Dual dual,
            SupercontinentBreakupPerInterfaceReadout readout,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            IReadOnlyDictionary<int, SupercontinentBreakupClusterMembership> clusterById,
            IReadOnlyDictionary<int, ClusterMotionModel> clusterModelById,
            SupercontinentBreakupSourceResolvedMotionSet sourceResolvedMotion) {
            PotentialWorkingScore score = PotentialWorkingScore.Unavailable(
                "Interface skipped because cluster membership or transmitted-motion readouts are incomplete.");
            if (readout == null ||
                !readout.HasClusterMembershipContext ||
                !clusterById.ContainsKey(readout.FirstClusterId) ||
                !clusterById.ContainsKey(readout.SecondClusterId) ||
                !cellReadoutByIndex.TryGetValue(readout.FirstCellIndex, out SupercontinentBreakupPerCellReadout firstCell) ||
                !cellReadoutByIndex.TryGetValue(readout.SecondCellIndex, out SupercontinentBreakupPerCellReadout secondCell)) {
                return score;
            }

            bool isInterCluster = readout.FirstClusterId != readout.SecondClusterId;
            if (isInterCluster && !settings.IncludeInterClusterDeformationPotential) {
                return PotentialWorkingScore.Unavailable(
                    "Inter-cluster deformation potential was disabled for this run.");
            }

            if (!isInterCluster && !settings.IncludeIntraClusterDeformationPotential) {
                return PotentialWorkingScore.Unavailable(
                    "Intra-cluster deformation potential was disabled for this run.");
            }

            Double3 midpoint = readout.InterfaceMidpointDirection.sqrMagnitude > Double3.kEpsilon
                ? readout.InterfaceMidpointDirection.normalized
                : (dual.Cells[readout.FirstCellIndex].Centre + dual.Cells[readout.SecondCellIndex].Centre).normalized;
            Double3 connectionDirection = ResolveConnectionDirection(
                dual.Cells[readout.FirstCellIndex].Centre.normalized,
                dual.Cells[readout.SecondCellIndex].Centre.normalized,
                midpoint);

            PotentialComponentScore clusterRelative = ScoreClusterRelativeEvidence(
                settings,
                readout,
                midpoint,
                connectionDirection,
                clusterModelById);
            PotentialComponentScore sourceCompetition = ScoreSourceCompetitionEvidence(
                settings,
                readout,
                midpoint,
                connectionDirection,
                sourceResolvedMotion);
            PotentialComponentScore residual = ScoreResidualEvidence(
                settings,
                readout,
                firstCell,
                secondCell,
                midpoint,
                connectionDirection,
                clusterModelById);

            bool hasRequiredDriver = isInterCluster
                ? clusterRelative.HasDriver || sourceCompetition.HasDriver
                : sourceCompetition.HasDriver || residual.HasDriver;
            if (!hasRequiredDriver) {
                return PotentialWorkingScore.Unavailable(
                    isInterCluster
                        ? "No inter-cluster deformation potential: cluster-relative and source-competition gates did not pass."
                        : "No intra-cluster deformation potential: source-competition and residual-tension gates did not pass.");
            }

            PotentialWorkingScore combined = new() {
                IsAvailable = true,
                IsInterCluster = isInterCluster,
                StrongestEvidenceChannel = ResolveStrongestChannel(
                    clusterRelative,
                    sourceCompetition,
                    residual)
            };
            combined.OpeningScore = Math.Max(
                Math.Max(clusterRelative.OpeningScore, sourceCompetition.OpeningScore),
                residual.OpeningScore);
            combined.ClosingScore = Math.Max(
                Math.Max(clusterRelative.ClosingScore, sourceCompetition.ClosingScore),
                residual.ClosingScore);
            combined.ShearingScore = Math.Max(
                Math.Max(clusterRelative.ShearingScore, sourceCompetition.ShearingScore),
                residual.ShearingScore);

            ApplyLocalization(settings, readout, isInterCluster, combined);
            combined.MaterialContextTag = ResolveMaterialContextTag(readout, combined);
            combined.DiagnosticStatus = BuildDiagnosticStatus(
                settings,
                readout,
                combined,
                clusterRelative,
                sourceCompetition,
                residual);
            return combined;
        }

        private static PotentialComponentScore ScoreClusterRelativeEvidence(
            SupercontinentBreakupAnalysisSettings settings,
            SupercontinentBreakupPerInterfaceReadout readout,
            Double3 midpoint,
            Double3 connectionDirection,
            IReadOnlyDictionary<int, ClusterMotionModel> clusterModelById) {
            PotentialComponentScore score = new("Cluster-relative motion");
            if (!readout.HasClusterMembershipContext ||
                readout.FirstClusterId == readout.SecondClusterId ||
                !clusterModelById.TryGetValue(readout.FirstClusterId, out ClusterMotionModel firstModel) ||
                !clusterModelById.TryGetValue(readout.SecondClusterId, out ClusterMotionModel secondModel)) {
                return score;
            }

            Double3 firstMotion = firstModel.ResolveMotionAt(midpoint);
            Double3 secondMotion = secondModel.ResolveMotionAt(midpoint);
            Double3 relative = Rotation.ProjectOntoTangent(secondMotion - firstMotion, midpoint);
            double magnitude = relative.magnitude;
            if (magnitude < settings.MinimumClusterRelativeMotionCmPerYear) {
                return score;
            }

            score.HasDriver = true;
            DecomposeEvidence(
                relative,
                connectionDirection,
                settings.MinimumClusterRelativeMotionCmPerYear,
                score);
            return score;
        }

        private static PotentialComponentScore ScoreSourceCompetitionEvidence(
            SupercontinentBreakupAnalysisSettings settings,
            SupercontinentBreakupPerInterfaceReadout readout,
            Double3 midpoint,
            Double3 connectionDirection,
            SupercontinentBreakupSourceResolvedMotionSet sourceResolvedMotion) {
            PotentialComponentScore score = new("Source competition");
            if (sourceResolvedMotion?.Fields == null || sourceResolvedMotion.Fields.Count < 2) {
                return score;
            }

            for (int firstSourceIndex = 0; firstSourceIndex < sourceResolvedMotion.Fields.Count; firstSourceIndex++) {
                SupercontinentBreakupSourceResolvedMotionField firstField =
                    sourceResolvedMotion.Fields[firstSourceIndex];
                if (!TryResolveSourceMotion(
                        firstField,
                        readout.FirstCellIndex,
                        midpoint,
                        out Double3 firstMotion) ||
                    firstMotion.magnitude < settings.MinimumSourceContributionSpeedCmPerYear) {
                    continue;
                }

                for (int secondSourceIndex = 0; secondSourceIndex < sourceResolvedMotion.Fields.Count; secondSourceIndex++) {
                    if (firstSourceIndex == secondSourceIndex) {
                        continue;
                    }

                    SupercontinentBreakupSourceResolvedMotionField secondField =
                        sourceResolvedMotion.Fields[secondSourceIndex];
                    if (!TryResolveSourceMotion(
                            secondField,
                            readout.SecondCellIndex,
                            midpoint,
                            out Double3 secondMotion) ||
                        secondMotion.magnitude < settings.MinimumSourceContributionSpeedCmPerYear) {
                        continue;
                    }

                    double angleDegrees = Rotation.TangentAngleDegrees(
                        firstMotion,
                        midpoint,
                        secondMotion,
                        midpoint);
                    if (angleDegrees < settings.MinimumSourceDivergenceAngleDegrees) {
                        continue;
                    }

                    score.HasDriver = true;
                    score.PrimarySourceId ??= firstField.SourceId;
                    score.SecondarySourceId ??= secondField.SourceId;
                    Double3 relative = Rotation.ProjectOntoTangent(secondMotion - firstMotion, midpoint);
                    double angleScale = Math.Clamp(
                        angleDegrees / Math.Max(settings.MinimumSourceDivergenceAngleDegrees, Epsilon),
                        0d,
                        1d);
                    DecomposeEvidence(
                        relative * angleScale,
                        connectionDirection,
                        settings.MinimumSourceContributionSpeedCmPerYear,
                        score);
                }
            }

            return score;
        }

        private static PotentialComponentScore ScoreResidualEvidence(
            SupercontinentBreakupAnalysisSettings settings,
            SupercontinentBreakupPerInterfaceReadout readout,
            SupercontinentBreakupPerCellReadout firstCell,
            SupercontinentBreakupPerCellReadout secondCell,
            Double3 midpoint,
            Double3 connectionDirection,
            IReadOnlyDictionary<int, ClusterMotionModel> clusterModelById) {
            PotentialComponentScore score = new("Cluster residual tension");
            if (!clusterModelById.TryGetValue(readout.FirstClusterId, out ClusterMotionModel firstModel) ||
                !clusterModelById.TryGetValue(readout.SecondClusterId, out ClusterMotionModel secondModel)) {
                return score;
            }

            Double3 firstLocalMotion = TransportCellMotion(firstCell, midpoint);
            Double3 secondLocalMotion = TransportCellMotion(secondCell, midpoint);
            Double3 firstResidual = Rotation.ProjectOntoTangent(
                firstLocalMotion - firstModel.ResolveMotionAt(midpoint),
                midpoint);
            Double3 secondResidual = Rotation.ProjectOntoTangent(
                secondLocalMotion - secondModel.ResolveMotionAt(midpoint),
                midpoint);
            Double3 relativeResidual = Rotation.ProjectOntoTangent(secondResidual - firstResidual, midpoint);
            if (relativeResidual.magnitude < settings.MinimumResidualTensionCmPerYear) {
                return score;
            }

            score.HasDriver = true;
            DecomposeEvidence(
                relativeResidual,
                connectionDirection,
                settings.MinimumResidualTensionCmPerYear,
                score);
            return score;
        }

        private static void DecomposeEvidence(
            Double3 relativeMotion,
            Double3 connectionDirection,
            double gateCmPerYear,
            PotentialComponentScore score) {
            double magnitude = relativeMotion.magnitude;
            if (score == null || magnitude <= Epsilon || gateCmPerYear <= Epsilon) {
                return;
            }

            double normalComponent = Double3.Dot(relativeMotion, connectionDirection);
            double opening = Math.Max(0d, normalComponent);
            double closing = Math.Max(0d, -normalComponent);
            double shearing = Rotation.ProjectOntoTangent(
                relativeMotion - (connectionDirection * normalComponent),
                connectionDirection).magnitude;
            double scale = Math.Clamp(magnitude / gateCmPerYear, 0d, 1d);
            score.OpeningScore = Math.Max(score.OpeningScore, Math.Clamp(opening / gateCmPerYear, 0d, 1d) * scale);
            score.ClosingScore = Math.Max(score.ClosingScore, Math.Clamp(closing / gateCmPerYear, 0d, 1d) * scale);
            score.ShearingScore = Math.Max(score.ShearingScore, Math.Clamp(shearing / gateCmPerYear, 0d, 1d) * scale);
        }

        private static void ApplyLocalization(
            SupercontinentBreakupAnalysisSettings settings,
            SupercontinentBreakupPerInterfaceReadout readout,
            bool isInterCluster,
            PotentialWorkingScore score) {
            double localization = 1d;
            double weakness = Math.Max(
                readout.RheologyWeaknessSusceptibilityScore,
                readout.WeakZoneSusceptibilityScore);
            localization += weakness * SupercontinentBreakupAnalysisDefaults.WeakZoneThresholdRelief;
            localization += readout.MaterialContrastSusceptibilityScore *
                            (SupercontinentBreakupAnalysisDefaults.MaterialContrastBoost - 1d);
            if (!isInterCluster) {
                localization *= SupercontinentBreakupAnalysisDefaults.IntraClusterEvidenceMultiplier;
            }

            score.OpeningScore = Math.Clamp(score.OpeningScore * localization, 0d, 1d);
            score.ClosingScore = Math.Clamp(score.ClosingScore * localization, 0d, 1d);
            score.ShearingScore = Math.Clamp(score.ShearingScore * localization, 0d, 1d);
            if (readout.CratonInteriorSuppressionScore > 0d) {
                score.OpeningScore *= SupercontinentBreakupAnalysisDefaults.CratonInteriorSuppressionMultiplier;
                score.CratonInteriorSuppressed = true;
            }
        }

        private static void ApplyOneRingSmoothing(
            SupercontinentBreakupAnalysisSettings settings,
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> interfaces,
            PotentialWorkingScore[] workingScores) {
            Dictionary<int, List<int>> interfaceIndexesByCell = new();
            for (int index = 0; index < interfaces.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = interfaces[index];
                if (readout == null || !workingScores[index].IsAvailable) {
                    continue;
                }

                AddInterfaceIndex(interfaceIndexesByCell, readout.FirstCellIndex, index);
                AddInterfaceIndex(interfaceIndexesByCell, readout.SecondCellIndex, index);
            }

            double influence = SupercontinentBreakupAnalysisDefaults.OneRingSmoothingInfluence;
            PotentialWorkingScore[] smoothed = new PotentialWorkingScore[workingScores.Length];
            for (int index = 0; index < workingScores.Length; index++) {
                smoothed[index] = workingScores[index];
                if (!workingScores[index].IsAvailable ||
                    interfaces[index] == null) {
                    continue;
                }

                ResolveNeighbourScoreMean(
                    interfaces[index],
                    index,
                    interfaceIndexesByCell,
                    workingScores,
                    out double openingMean,
                    out double closingMean,
                    out double shearingMean);
                if (openingMean < 0d) {
                    continue;
                }

                smoothed[index].OpeningScore =
                    (workingScores[index].OpeningScore * (1d - influence)) + (openingMean * influence);
                smoothed[index].ClosingScore =
                    (workingScores[index].ClosingScore * (1d - influence)) + (closingMean * influence);
                smoothed[index].ShearingScore =
                    (workingScores[index].ShearingScore * (1d - influence)) + (shearingMean * influence);
                smoothed[index].DiagnosticStatus +=
                    $" One-ring smoothing blended class-specific scores with {influence:F2} influence; labels were assigned only after smoothing.";
            }

            Array.Copy(smoothed, workingScores, workingScores.Length);
        }

        private static void CommitPotentialScore(
            SupercontinentBreakupAnalysisSettings settings,
            SupercontinentBreakupPerInterfaceReadout readout,
            PotentialWorkingScore score) {
            if (readout == null) {
                return;
            }

            ResetPotentialFields(readout);
            readout.HasDeformationDiagnostic = settings.RunDeformationPotential;
            if (!score.IsAvailable) {
                readout.DiagnosticStatus = score.DiagnosticStatus;
                return;
            }

            readout.OpeningCandidateBaseScore = score.OpeningScore;
            readout.ClosingCandidateBaseScore = score.ClosingScore;
            readout.ShearCandidateBaseScore = score.ShearingScore;
            readout.WeightedOpeningCandidateScore = score.OpeningScore;
            readout.WeightedClosingCandidateScore = score.ClosingScore;
            readout.WeightedShearCandidateScore = score.ShearingScore;
            readout.DeformationPotentialStrongestEvidenceChannel = score.StrongestEvidenceChannel;
            readout.DeformationPotentialMaterialContextTag = score.MaterialContextTag;
            readout.DeformationPotentialPrimarySourceId = score.PrimarySourceId;
            readout.DeformationPotentialSecondarySourceId = score.SecondarySourceId;
            readout.IsInterClusterDeformationPotential = score.IsInterCluster;
            readout.CratonInteriorOpeningSuppressed = score.CratonInteriorSuppressed;
            ResolveFinalClass(settings, readout, score);
            readout.DiagnosticStatus = score.DiagnosticStatus;
        }

        private static void ResolveFinalClass(
            SupercontinentBreakupAnalysisSettings settings,
            SupercontinentBreakupPerInterfaceReadout readout,
            PotentialWorkingScore score) {
            double strongest = Math.Max(Math.Max(score.OpeningScore, score.ClosingScore), score.ShearingScore);
            if (strongest < settings.MinimumVisibleDeformationPotentialScore) {
                readout.DominantWeightedCandidateScore = strongest;
                readout.DominantWeightedCandidateTendency =
                    SupercontinentBreakupInterfaceDeformationTendency.None;
                return;
            }

            int nearTieCount = 0;
            double nearTieFloor = strongest * SupercontinentBreakupAnalysisDefaults.MixedClassNearTieRatio;
            if (score.OpeningScore >= nearTieFloor) {
                nearTieCount++;
            }

            if (score.ClosingScore >= nearTieFloor) {
                nearTieCount++;
            }

            if (score.ShearingScore >= nearTieFloor) {
                nearTieCount++;
            }

            if (nearTieCount > 1) {
                readout.WeightedMixedCandidateScore = strongest;
                readout.DominantWeightedCandidateScore = strongest;
                readout.DominantWeightedCandidateTendency =
                    SupercontinentBreakupInterfaceDeformationTendency.Mixed;
                return;
            }

            readout.DominantWeightedCandidateScore = strongest;
            readout.DominantWeightedCandidateTendency =
                score.OpeningScore >= strongest
                    ? SupercontinentBreakupInterfaceDeformationTendency.Opening
                    : score.ClosingScore >= strongest
                        ? SupercontinentBreakupInterfaceDeformationTendency.Closing
                        : SupercontinentBreakupInterfaceDeformationTendency.Shearing;
        }

        private static string BuildDiagnosticStatus(
            SupercontinentBreakupAnalysisSettings settings,
            SupercontinentBreakupPerInterfaceReadout readout,
            PotentialWorkingScore combined,
            PotentialComponentScore clusterRelative,
            PotentialComponentScore sourceCompetition,
            PotentialComponentScore residual) {
            string clusterKind = combined.IsInterCluster ? "inter-cluster" : "intra-cluster";
            string sourceStatus = sourceCompetition.HasDriver
                ? $"source ids {sourceCompetition.PrimarySourceId ?? "unknown"} / {sourceCompetition.SecondarySourceId ?? "unknown"} passed competition gates"
                : "source competition did not pass gates";
            return
                $"Deformation potential scored on a {clusterKind} interface in the interface midpoint tangent plane. " +
                $"Strongest evidence: {combined.StrongestEvidenceChannel}. " +
                $"Scores opening {combined.OpeningScore:F2}, closing {combined.ClosingScore:F2}, shearing {combined.ShearingScore:F2}. " +
                $"Cluster-relative gate {settings.MinimumClusterRelativeMotionCmPerYear:F2} cm/yr {(clusterRelative.HasDriver ? "passed" : "did not pass")}; " +
                $"{sourceStatus}; residual-tension gate {settings.MinimumResidualTensionCmPerYear:F2} cm/yr {(residual.HasDriver ? "passed" : "did not pass")}. " +
                $"Material context: {combined.MaterialContextTag}. " +
                (combined.CratonInteriorSuppressed
                    ? "Craton-interior opening suppression was applied. "
                    : string.Empty) +
                "This is an evidence interpretation layer, not plate-boundary creation or forward simulation.";
        }

        private static string ResolveMaterialContextTag(
            SupercontinentBreakupPerInterfaceReadout readout,
            PotentialWorkingScore score) {
            if (score.CratonInteriorSuppressed && score.OpeningScore > 0d) {
                return "Craton-Interior Suppressed Opening";
            }

            double strongest = Math.Max(Math.Max(score.OpeningScore, score.ClosingScore), score.ShearingScore);
            if (score.ShearingScore >= strongest * SupercontinentBreakupAnalysisDefaults.MixedClassNearTieRatio &&
                score.OpeningScore >= strongest * SupercontinentBreakupAnalysisDefaults.MixedClassNearTieRatio) {
                return "Oblique Rift Potential";
            }

            if (score.ShearingScore >= strongest) {
                return "Transform / Shear Zone Potential";
            }

            if (!readout.HasMaterialData) {
                return "Unknown Material Context";
            }

            bool oceanic = readout.IsOceanicInterface;
            bool highContrast = readout.MaterialContrastSusceptibilityScore >= 0.75d;
            if (score.OpeningScore >= strongest) {
                if (oceanic) {
                    return "Oceanic Extension Potential";
                }

                return highContrast
                    ? "Continental-Oceanic Margin Opening"
                    : "Continental Rift Potential";
            }

            if (score.ClosingScore >= strongest) {
                if (oceanic) {
                    return "Oceanic Convergence / Subduction Potential";
                }

                return highContrast
                    ? "Subduction / Accretion Potential"
                    : "Collision / Shortening Potential";
            }

            return "Unknown Material Context";
        }

        private static string ResolveStrongestChannel(params PotentialComponentScore[] scores) {
            string strongestChannel = "none";
            double strongestScore = 0d;
            for (int index = 0; index < scores.Length; index++) {
                PotentialComponentScore score = scores[index];
                if (score == null || !score.HasDriver) {
                    continue;
                }

                double channelScore = Math.Max(
                    Math.Max(score.OpeningScore, score.ClosingScore),
                    score.ShearingScore);
                if (channelScore > strongestScore) {
                    strongestScore = channelScore;
                    strongestChannel = score.ChannelName;
                }
            }

            return strongestChannel;
        }

        private static Dictionary<int, SupercontinentBreakupPerCellReadout> BuildCellReadoutLookup(
            IReadOnlyList<SupercontinentBreakupPerCellReadout> cells) {
            Dictionary<int, SupercontinentBreakupPerCellReadout> lookup = new();
            if (cells == null) {
                return lookup;
            }

            for (int index = 0; index < cells.Count; index++) {
                SupercontinentBreakupPerCellReadout cell = cells[index];
                if (cell != null && cell.CellIndex >= 0) {
                    lookup[cell.CellIndex] = cell;
                }
            }

            return lookup;
        }

        private static Dictionary<int, SupercontinentBreakupClusterMembership> BuildClusterLookup(
            SupercontinentBreakupClusterResult clusterResult) {
            Dictionary<int, SupercontinentBreakupClusterMembership> lookup = new();
            IReadOnlyList<SupercontinentBreakupClusterMembership> memberships = clusterResult?.Memberships;
            if (memberships == null) {
                return lookup;
            }

            for (int index = 0; index < memberships.Count; index++) {
                SupercontinentBreakupClusterMembership membership = memberships[index];
                if (membership != null && membership.ClusterId >= 0) {
                    lookup[membership.ClusterId] = membership;
                }
            }

            return lookup;
        }

        private static Dictionary<int, ClusterMotionModel> BuildClusterMotionModels(
            Dual dual,
            IReadOnlyDictionary<int, SupercontinentBreakupClusterMembership> clusterById,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex) {
            Dictionary<int, ClusterMotionModel> models = new();
            foreach (KeyValuePair<int, SupercontinentBreakupClusterMembership> pair in clusterById) {
                models[pair.Key] = ClusterMotionModel.Create(dual, pair.Value, cellReadoutByIndex);
            }

            return models;
        }

        private static bool TryResolveSourceMotion(
            SupercontinentBreakupSourceResolvedMotionField field,
            int cellIndex,
            Double3 targetAnchor,
            out Double3 motion) {
            motion = Double3.zero;
            if (field?.MotionByCellIndex == null ||
                !field.MotionByCellIndex.TryGetValue(cellIndex, out SupercontinentBreakupSourceResolvedMotionSample sample)) {
                return false;
            }

            motion = Rotation.ProjectOntoTangent(
                Rotation.TransportTangentVector(
                    sample.MotionCmPerYear,
                    sample.CellCentreDirection,
                    targetAnchor),
                targetAnchor);
            return true;
        }

        private static Double3 TransportCellMotion(
            SupercontinentBreakupPerCellReadout cell,
            Double3 targetAnchor) {
            if (cell == null) {
                return Double3.zero;
            }

            Double3 anchor = cell.CellCentreDirection.sqrMagnitude > Double3.kEpsilon
                ? cell.CellCentreDirection.normalized
                : targetAnchor;
            return Rotation.ProjectOntoTangent(
                Rotation.TransportTangentVector(
                    cell.TransmittedMotionCmPerYear,
                    anchor,
                    targetAnchor),
                targetAnchor);
        }

        private static Double3 ResolveConnectionDirection(
            Double3 firstDirection,
            Double3 secondDirection,
            Double3 midpoint) {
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

        private static void AddInterfaceIndex(
            IDictionary<int, List<int>> lookup,
            int cellIndex,
            int interfaceIndex) {
            if (cellIndex < 0) {
                return;
            }

            if (!lookup.TryGetValue(cellIndex, out List<int> indexes)) {
                indexes = new List<int>();
                lookup[cellIndex] = indexes;
            }

            indexes.Add(interfaceIndex);
        }

        private static void ResolveNeighbourScoreMean(
            SupercontinentBreakupPerInterfaceReadout readout,
            int selfIndex,
            IReadOnlyDictionary<int, List<int>> interfaceIndexesByCell,
            IReadOnlyList<PotentialWorkingScore> scores,
            out double openingMean,
            out double closingMean,
            out double shearingMean) {
            double openingSum = 0d;
            double closingSum = 0d;
            double shearingSum = 0d;
            int count = 0;
            AddNeighbourScores(
                readout.FirstCellIndex,
                selfIndex,
                interfaceIndexesByCell,
                scores,
                ref openingSum,
                ref closingSum,
                ref shearingSum,
                ref count);
            AddNeighbourScores(
                readout.SecondCellIndex,
                selfIndex,
                interfaceIndexesByCell,
                scores,
                ref openingSum,
                ref closingSum,
                ref shearingSum,
                ref count);
            if (count <= 0) {
                openingMean = -1d;
                closingMean = -1d;
                shearingMean = -1d;
                return;
            }

            openingMean = openingSum / count;
            closingMean = closingSum / count;
            shearingMean = shearingSum / count;
        }

        private static void AddNeighbourScores(
            int cellIndex,
            int selfIndex,
            IReadOnlyDictionary<int, List<int>> interfaceIndexesByCell,
            IReadOnlyList<PotentialWorkingScore> scores,
            ref double openingSum,
            ref double closingSum,
            ref double shearingSum,
            ref int count) {
            if (!interfaceIndexesByCell.TryGetValue(cellIndex, out List<int> indexes)) {
                return;
            }

            for (int index = 0; index < indexes.Count; index++) {
                int neighbourIndex = indexes[index];
                if (neighbourIndex == selfIndex || !scores[neighbourIndex].IsAvailable) {
                    continue;
                }

                openingSum += scores[neighbourIndex].OpeningScore;
                closingSum += scores[neighbourIndex].ClosingScore;
                shearingSum += scores[neighbourIndex].ShearingScore;
                count++;
            }
        }

        private static bool HasUsableClusters(SupercontinentBreakupClusterResult clusterResult) {
            return clusterResult != null &&
                   (clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.Derived ||
                    clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField) &&
                   clusterResult.Memberships != null &&
                   clusterResult.Memberships.Count > 0;
        }

        private static void ResetAll(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> interfaces,
            string status) {
            for (int index = 0; index < interfaces.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = interfaces[index];
                if (readout == null) {
                    continue;
                }

                ResetPotentialFields(readout);
                readout.HasDeformationDiagnostic = false;
                readout.DiagnosticStatus = status;
            }
        }

        private static void ResetPotentialFields(SupercontinentBreakupPerInterfaceReadout readout) {
            readout.OpeningCandidateBaseScore = 0d;
            readout.ClosingCandidateBaseScore = 0d;
            readout.ShearCandidateBaseScore = 0d;
            readout.MixedCandidateBaseScore = 0d;
            readout.WeightedOpeningCandidateScore = 0d;
            readout.WeightedClosingCandidateScore = 0d;
            readout.WeightedShearCandidateScore = 0d;
            readout.WeightedMixedCandidateScore = 0d;
            readout.DominantWeightedCandidateScore = 0d;
            readout.DominantWeightedCandidateTendency =
                SupercontinentBreakupInterfaceDeformationTendency.None;
            readout.DeformationPotentialStrongestEvidenceChannel = null;
            readout.DeformationPotentialMaterialContextTag = null;
            readout.DeformationPotentialPrimarySourceId = null;
            readout.DeformationPotentialSecondarySourceId = null;
            readout.IsInterClusterDeformationPotential = false;
            readout.CratonInteriorOpeningSuppressed = false;
        }

        private struct PotentialWorkingScore {
            public bool IsAvailable;
            public bool IsInterCluster;
            public bool CratonInteriorSuppressed;
            public double OpeningScore;
            public double ClosingScore;
            public double ShearingScore;
            public string StrongestEvidenceChannel;
            public string MaterialContextTag;
            public string PrimarySourceId;
            public string SecondarySourceId;
            public string DiagnosticStatus;

            public static PotentialWorkingScore Unavailable(string diagnosticStatus) {
                return new PotentialWorkingScore {
                    IsAvailable = false,
                    DiagnosticStatus = diagnosticStatus
                };
            }
        }

        private sealed class PotentialComponentScore {
            public PotentialComponentScore(string channelName) {
                ChannelName = channelName;
            }

            public string ChannelName { get; }
            public bool HasDriver { get; set; }
            public double OpeningScore { get; set; }
            public double ClosingScore { get; set; }
            public double ShearingScore { get; set; }
            public string PrimarySourceId { get; set; }
            public string SecondarySourceId { get; set; }
        }

        private sealed class ClusterMotionModel {
            private readonly Double3 _anchor;
            private readonly Double3 _representativeMotion;
            private readonly Double3 _representativeDirection;
            private readonly bool _hasFittedPole;
            private readonly Double3 _fittedPoleDirection;
            private readonly double _meanSpeedCmPerYear;

            private ClusterMotionModel(
                Double3 anchor,
                Double3 representativeMotion,
                Double3 representativeDirection,
                bool hasFittedPole,
                Double3 fittedPoleDirection,
                double meanSpeedCmPerYear) {
                _anchor = anchor;
                _representativeMotion = representativeMotion;
                _representativeDirection = representativeDirection;
                _hasFittedPole = hasFittedPole;
                _fittedPoleDirection = fittedPoleDirection;
                _meanSpeedCmPerYear = Math.Max(0d, meanSpeedCmPerYear);
            }

            public static ClusterMotionModel Create(
                Dual dual,
                SupercontinentBreakupClusterMembership membership,
                IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex) {
                Double3 anchorSum = Double3.zero;
                int fallbackCell = -1;
                if (membership?.CellIndices != null) {
                    for (int index = 0; index < membership.CellIndices.Count; index++) {
                        int cellIndex = membership.CellIndices[index];
                        if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                            continue;
                        }

                        anchorSum += dual.Cells[cellIndex].Centre.normalized;
                        if (fallbackCell < 0) {
                            fallbackCell = cellIndex;
                        }
                    }
                }

                Double3 anchor = fallbackCell >= 0
                    ? anchorSum.sqrMagnitude > Double3.kEpsilon
                        ? anchorSum.normalized
                        : dual.Cells[fallbackCell].Centre.normalized
                    : Double3.forward;
                Double3 representativeMotion = Rotation.ProjectOntoTangent(
                    membership?.RepresentativeMotionCmPerYear ?? Double3.zero,
                    anchor);
                Double3 representativeDirection = Rotation.ProjectOntoTangent(
                    membership?.RepresentativeMotionDirection ?? Double3.zero,
                    anchor);
                if (representativeDirection.sqrMagnitude > Double3.kEpsilon) {
                    representativeDirection = representativeDirection.normalized;
                }

                return new ClusterMotionModel(
                    anchor,
                    representativeMotion,
                    representativeDirection,
                    membership?.HasFittedEulerPole == true,
                    membership?.FittedEulerPoleDirection ?? Double3.zero,
                    membership?.MeanTransmittedSpeedCmPerYear ?? 0d);
            }

            public Double3 ResolveMotionAt(Double3 targetAnchor) {
                if (_hasFittedPole && _fittedPoleDirection.sqrMagnitude > Double3.kEpsilon) {
                    Double3 expectedDirection = Rotation.ProjectOntoTangent(
                        Double3.Cross(_fittedPoleDirection.normalized, targetAnchor),
                        targetAnchor);
                    if (expectedDirection.sqrMagnitude > Double3.kEpsilon) {
                        return expectedDirection.normalized * _meanSpeedCmPerYear;
                    }
                }

                if (_representativeMotion.sqrMagnitude > Double3.kEpsilon) {
                    return Rotation.ProjectOntoTangent(
                        Rotation.TransportTangentVector(_representativeMotion, _anchor, targetAnchor),
                        targetAnchor);
                }

                if (_representativeDirection.sqrMagnitude > Double3.kEpsilon) {
                    Double3 transportedDirection = Rotation.ProjectOntoTangent(
                        Rotation.TransportTangentVector(_representativeDirection, _anchor, targetAnchor),
                        targetAnchor);
                    return transportedDirection.sqrMagnitude > Double3.kEpsilon
                        ? transportedDirection.normalized * _meanSpeedCmPerYear
                        : Double3.zero;
                }

                return Double3.zero;
            }
        }
    }

    /// <summary>
    /// Transient source-resolved transmitted-motion fields used only by deformation-potential scoring.
    /// They are kept out of persistence and store cell-local tangent vectors so interface comparisons
    /// can transport each contribution into the midpoint tangent frame before scoring source conflict.
    /// </summary>
    public sealed class SupercontinentBreakupSourceResolvedMotionSet {
        public List<SupercontinentBreakupSourceResolvedMotionField> Fields { get; } = new();

        public string DiagnosticStatus { get; set; }
    }

    public sealed class SupercontinentBreakupSourceResolvedMotionField {
        public string SourceId { get; set; }

        public string SourceLabel { get; set; }

        public AppliedMotionSourceKind SourceKind { get; set; } = AppliedMotionSourceKind.Unknown;

        public bool IsSubductionSource { get; set; }

        public Dictionary<int, SupercontinentBreakupSourceResolvedMotionSample> MotionByCellIndex { get; } = new();
    }

    public readonly struct SupercontinentBreakupSourceResolvedMotionSample {
        public SupercontinentBreakupSourceResolvedMotionSample(
            Double3 cellCentreDirection,
            Double3 motionCmPerYear) {
            CellCentreDirection = cellCentreDirection;
            MotionCmPerYear = motionCmPerYear;
        }

        public Double3 CellCentreDirection { get; }

        public Double3 MotionCmPerYear { get; }
    }
}
