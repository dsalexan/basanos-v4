using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.AppliedMotion;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    /// <summary>
    /// Assembles co-moving clusters from neighboring-cell interface affinity diagnostics. Membership is
    /// intentionally narrow: cells join only when the contiguous candidate can still be explained by one
    /// direction-only angular-velocity axis. Magnitude, composition, speed floors, cohesion, and area
    /// cleanup stay out of the graph.
    /// </summary>
    public static class SupercontinentBreakupClusterDeriver {
        private const double WeakMotionEpsilonCmPerYear = 1e-5d;
        private const double EulerPoleFitRegularizer = 1e-9d;

        public static SupercontinentBreakupClusterResult Derive(
            SupercontinentBreakupAnalysisSettings settings,
            int resolution,
            double averageCellAreaKm2,
            IReadOnlyList<SupercontinentBreakupPerCellReadout> perCellReadouts,
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts,
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> interfaceAffinities,
            QueryContext planetQuery,
            bool hasPlanetMaterialData,
            TransmittedAppliedMotionResult planetTransmittedField) {
            settings ??= new SupercontinentBreakupAnalysisSettings();
            SupercontinentBreakupClusterResult result = CreateBaseResult(settings, averageCellAreaKm2);

            if (settings.ClusterRunMode == SupercontinentBreakupClusterRunMode.FieldOnly) {
                result.Status = SupercontinentBreakupClusterDerivationStatus.NotRequested;
                result.DiagnosticStatus = "Cluster derivation was skipped because Derive Co-Moving Clusters was disabled.";
                return result;
            }

            bool hasTransmittedField = planetTransmittedField != null &&
                planetTransmittedField.HasPayload(TransmittedAppliedMotionPayload.ReadoutSamples);
            if (!hasTransmittedField) {
                result.Status = SupercontinentBreakupClusterDerivationStatus.Unavailable;
                result.DiagnosticStatus =
                    "Cluster derivation is unavailable because no planet transmitted-motion field was materialized.";
                return result;
            }

            Dual dual = resolution > 0 ? Builder.GetOrBuild(resolution) : null;
            if (dual?.Cells == null || dual.Cells.Length == 0 || perCellReadouts == null) {
                result.Status = SupercontinentBreakupClusterDerivationStatus.Unavailable;
                result.DiagnosticStatus =
                    "Cluster derivation is unavailable because the planet grid or cell readouts are missing.";
                return result;
            }

            Dictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex =
                BuildCellReadoutLookup(
                    perCellReadouts,
                    dual.Cells.Length);
            result.DirectionClusterCandidateCellCount = cellReadoutByIndex.Count;
            result.MissingTransmittedSampleCellCount = CountMissingTransmittedSampleCells(perCellReadouts);
            result.DirectionlessTransmittedSampleCellCount = CountDirectionlessTransmittedSampleCells(perCellReadouts);
            if (cellReadoutByIndex.Count == 0) {
                result.Status = SupercontinentBreakupClusterDerivationStatus.Unavailable;
                result.DiagnosticStatus =
                    "Cluster derivation found no cells with both a transmitted-motion sample and a stored transmitted direction. Zero-magnitude samples are expected to keep a solved direction.";
                return result;
            }

            List<SupercontinentBreakupClusterAffinityDiagnostic> affinities =
                interfaceAffinities != null
                    ? new List<SupercontinentBreakupClusterAffinityDiagnostic>(interfaceAffinities)
                    : new List<SupercontinentBreakupClusterAffinityDiagnostic>();
            result.InterfaceAffinities = affinities;
            result.DirectionComparableInterfaceCount = CountDirectionComparableInterfaces(affinities);
            RigidDomainSeedPlan rigidDomainSeedPlan = settings.ApplyRigidDomainPreclustering
                ? BuildRigidDomainSeedPlan(
                    dual,
                    perCellReadouts,
                    cellReadoutByIndex,
                    planetQuery,
                    hasPlanetMaterialData)
                : RigidDomainSeedPlan.Disabled;
            ApplyRigidDomainSeedPlanDiagnostics(result, rigidDomainSeedPlan);

            Dictionary<int, SupercontinentBreakupClusterAffinityDiagnostic> affinityByInterfaceId =
                BuildAffinityLookup(affinities);
            RheologyInterfaceCostContext rheologyCostContext = BuildRheologyInterfaceCostContext(
                settings,
                affinities,
                planetQuery,
                hasPlanetMaterialData);
            ApplyRheologyInterfaceCostDiagnostics(result, rheologyCostContext);
            List<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejectedHighResidualInterfaces = new();
            List<ProvisionalCluster> provisionalClusters;
            int acceptedResidualInterfaceCount = 0;
            if (settings.ClusterMetric == SupercontinentBreakupClusterMetric.SphericalFlowCoherence) {
                provisionalClusters =
                    settings.ApplyRigidDomainPreclustering
                        ? BuildRigidPreclusteredSphericalFlowCoherenceClusters(
                            dual,
                            cellReadoutByIndex,
                            affinities,
                            rheologyCostContext,
                            rigidDomainSeedPlan,
                            settings.SphericalFlowCoherenceToleranceDegrees,
                            averageCellAreaKm2,
                            rejectedHighResidualInterfaces,
                            out acceptedResidualInterfaceCount)
                        : BuildSphericalFlowCoherenceClusters(
                            dual,
                            cellReadoutByIndex,
                            affinities,
                            rheologyCostContext,
                            settings.SphericalFlowCoherenceToleranceDegrees,
                            averageCellAreaKm2,
                            rejectedHighResidualInterfaces,
                            out acceptedResidualInterfaceCount);
            } else {
                provisionalClusters =
                    settings.ApplyRigidDomainPreclustering
                        ? BuildRigidPreclusteredEulerPoleResidualClusters(
                            dual,
                            cellReadoutByIndex,
                            affinities,
                            rheologyCostContext,
                            rigidDomainSeedPlan,
                            settings.MaximumClusterDirectionResidualDegrees,
                            averageCellAreaKm2,
                            rejectedHighResidualInterfaces,
                            out acceptedResidualInterfaceCount)
                        : BuildEulerPoleResidualClusters(
                            dual,
                            cellReadoutByIndex,
                            affinities,
                            rheologyCostContext,
                            settings.MaximumClusterDirectionResidualDegrees,
                            averageCellAreaKm2,
                            rejectedHighResidualInterfaces,
                            out acceptedResidualInterfaceCount);
            }
            DisjointSet provisionalSets = new(provisionalClusters.Count);
            Dictionary<int, List<ProvisionalCluster>> finalGroups =
                BuildFinalGroups(provisionalClusters, provisionalSets);
            Dictionary<int, int> finalClusterIdByRoot = BuildFinalClusterIdLookup(finalGroups);
            Dictionary<int, int> finalClusterIdByCell =
                BuildFinalClusterIdByCell(finalGroups, finalClusterIdByRoot);

            List<SupercontinentBreakupInternalClusterBoundaryDiagnostic> internalBoundaries =
                BuildInternalClusterBoundaries(
                    perInterfaceReadouts,
                    affinityByInterfaceId,
                    finalClusterIdByCell);
            Dictionary<int, int> internalBoundaryCountByCluster =
                CountInternalBoundariesByCluster(internalBoundaries);

            List<SupercontinentBreakupClusterMembership> memberships =
                BuildMemberships(
                    dual,
                    finalGroups,
                    finalClusterIdByRoot,
                    internalBoundaryCountByCluster,
                    cellReadoutByIndex,
                    planetQuery,
                    hasPlanetMaterialData);
            List<SupercontinentBreakupClusterSummary> summaries =
                BuildSummaries(memberships, internalBoundaryCountByCluster);

            result.Status = SupercontinentBreakupClusterDerivationStatus.Derived;
            result.DiagnosticStatus = BuildResultDiagnosticStatus(
                settings,
                cellReadoutByIndex.Count,
                rigidDomainSeedPlan,
                rheologyCostContext);
            result.ClusterCount = memberships.Count;
            result.MicroClusterCount = 0;
            result.MergedMicroClusterCount = 0;
            result.UnmergedMicroClusterCount = 0;
            result.InternalClusterBoundaryCount = internalBoundaries.Count;
            result.AcceptedDirectionInterfaceCount = acceptedResidualInterfaceCount;
            result.RejectedHighResidualInterfaceCount = rejectedHighResidualInterfaces.Count;
            FinalizeRheologyInterfaceCostDiagnostics(result, rheologyCostContext);
            ResolveGlobalSphericalFlowStats(
                memberships,
                out double rmsFlowError,
                out double maxFlowError,
                out int flowComparableInterfaces,
                out int flowAcceptedInterfaces);
            result.RmsSphericalFlowCoherenceErrorDegrees = rmsFlowError;
            result.MaxSphericalFlowCoherenceErrorDegrees = maxFlowError;
            result.SphericalFlowComparableInterfaceCount = flowComparableInterfaces;
            result.SphericalFlowAcceptedInterfaceCount = flowAcceptedInterfaces;
            result.Memberships = memberships;
            result.ClusterSummaries = summaries;
            result.MicroClusterMergeDiagnostics = new List<SupercontinentBreakupMicroClusterMergeDiagnostic>();
            result.InternalClusterBoundaries = internalBoundaries;
            result.RejectedHighResidualInterfaces = rejectedHighResidualInterfaces;
            return result;
        }

        private static SupercontinentBreakupClusterResult CreateBaseResult(
            SupercontinentBreakupAnalysisSettings settings,
            double averageCellAreaKm2) {
            return new SupercontinentBreakupClusterResult {
                RunMode = settings.ClusterRunMode,
                Metric = settings.ClusterMetric,
                RigidDomainPreclusteringEnabled = settings.ApplyRigidDomainPreclustering,
                RheologyAwareInterfaceCostEnabled = settings.UseRheologyAwareInterfaceCost,
                CoMotionToleranceCmPerYear = settings.ClusterCoMotionToleranceCmPerYear,
                MaximumClusterDirectionResidualDegrees = settings.MaximumClusterDirectionResidualDegrees,
                SphericalFlowCoherenceToleranceDegrees = settings.SphericalFlowCoherenceToleranceDegrees,
                SpeedToleranceCmPerYear = settings.ClusterSpeedToleranceCmPerYear,
                ConsiderSpeedMagnitude = settings.ConsiderClusterSpeedMagnitude,
                MinimumTransmittedSpeedCmPerYear = ResolveMinimumClusterTransmittedSpeedCmPerYear(settings),
                CohesionInfluence = settings.ClusterCohesionInfluence,
                CohesionToleranceMinimumMultiplier =
                    SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMinimumMultiplier,
                CohesionToleranceMaximumMultiplier =
                    SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMaximumMultiplier,
                MinimumClusterAreaKm2 = ResolveMinimumClusterAreaKm2(settings),
                AverageCellAreaKm2 = Math.Max(0d, averageCellAreaKm2)
            };
        }

        private static Dictionary<int, SupercontinentBreakupPerCellReadout> BuildCellReadoutLookup(
            IReadOnlyList<SupercontinentBreakupPerCellReadout> perCellReadouts,
            int cellCapacity) {
            Dictionary<int, SupercontinentBreakupPerCellReadout> lookup = new();
            for (int index = 0; index < perCellReadouts.Count; index++) {
                SupercontinentBreakupPerCellReadout readout = perCellReadouts[index];
                // Direction-only clusterisation deliberately does not filter by magnitude. It does,
                // however, require the transmitted service's promised stored direction; a missing
                // direction is surfaced as a diagnostic instead of becoming a topology-only singleton.
                if (readout == null ||
                    readout.CellIndex < 0 ||
                    readout.CellIndex >= cellCapacity ||
                    !readout.HasTransmittedMotionSample ||
                    !readout.HasTransmittedMotionDirection) {
                    continue;
                }

                lookup[readout.CellIndex] = readout;
            }

            return lookup;
        }

        private static int CountMissingTransmittedSampleCells(
            IReadOnlyList<SupercontinentBreakupPerCellReadout> perCellReadouts) {
            int count = 0;
            if (perCellReadouts == null) {
                return count;
            }

            for (int index = 0; index < perCellReadouts.Count; index++) {
                if (perCellReadouts[index]?.HasTransmittedMotionSample != true) {
                    count++;
                }
            }

            return count;
        }

        private static int CountDirectionlessTransmittedSampleCells(
            IReadOnlyList<SupercontinentBreakupPerCellReadout> perCellReadouts) {
            int count = 0;
            if (perCellReadouts == null) {
                return count;
            }

            for (int index = 0; index < perCellReadouts.Count; index++) {
                SupercontinentBreakupPerCellReadout readout = perCellReadouts[index];
                if (readout?.HasTransmittedMotionSample == true &&
                    !readout.HasTransmittedMotionDirection) {
                    count++;
                }
            }

            return count;
        }

        private static int CountDirectionComparableInterfaces(
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities) {
            int count = 0;
            if (affinities == null) {
                return count;
            }

            for (int index = 0; index < affinities.Count; index++) {
                if (affinities[index]?.DirectionCompatibilityAvailable == true) {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Discovers connected craton / rigid-domain components from MaterialData before metric
        /// clustering. The component walk uses neighboring-cell interfaces on the planet grid, while
        /// eligibility for a seed is stricter: only cells with transmitted samples and stored tangent
        /// directions enter the indivisible cluster unit. Missing samples and missing directions remain
        /// diagnostics instead of being silently painted into final co-moving cluster membership.
        /// </summary>
        private static RigidDomainSeedPlan BuildRigidDomainSeedPlan(
            Dual dual,
            IReadOnlyList<SupercontinentBreakupPerCellReadout> perCellReadouts,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> eligibleReadoutsByCell,
            QueryContext planetQuery,
            bool hasPlanetMaterialData) {
            if (dual?.Cells == null || dual.Neighbourhood == null || !hasPlanetMaterialData || planetQuery == null) {
                return RigidDomainSeedPlan.EnabledEmpty(
                    "Rigid-domain preclustering was enabled, but no planet material query was available.");
            }

            Dictionary<int, SupercontinentBreakupPerCellReadout> allReadoutsByCell =
                BuildAllCellReadoutLookup(perCellReadouts, dual.Cells.Length);
            bool[] isRigidDomainCell = new bool[dual.Cells.Length];
            int rigidCandidateCellCount = 0;
            for (int cellIndex = 0; cellIndex < dual.Cells.Length; cellIndex++) {
                MaterialData material = planetQuery.GetCellData(cellIndex);
                if (!IsRigidDomainMaterialCell(material)) {
                    continue;
                }

                isRigidDomainCell[cellIndex] = true;
                rigidCandidateCellCount++;
            }

            bool[] visited = new bool[dual.Cells.Length];
            List<RigidDomainSeed> seeds = new();
            List<SupercontinentBreakupRigidDomainSeedDiagnostic> diagnostics = new();
            int excludedMissingSamples = 0;
            int excludedDirectionlessSamples = 0;
            Queue<int> frontier = new();
            for (int startCell = 0; startCell < isRigidDomainCell.Length; startCell++) {
                if (visited[startCell] || !isRigidDomainCell[startCell]) {
                    continue;
                }

                List<int> componentCells = new();
                visited[startCell] = true;
                frontier.Enqueue(startCell);
                while (frontier.Count > 0) {
                    int currentCell = frontier.Dequeue();
                    componentCells.Add(currentCell);
                    foreach (int neighbourCell in dual.Neighbourhood[currentCell]) {
                        if (neighbourCell < 0 ||
                            neighbourCell >= isRigidDomainCell.Length ||
                            visited[neighbourCell] ||
                            !isRigidDomainCell[neighbourCell]) {
                            continue;
                        }

                        visited[neighbourCell] = true;
                        frontier.Enqueue(neighbourCell);
                    }
                }

                List<int> eligibleCells = new();
                int componentMissingSamples = 0;
                int componentDirectionlessSamples = 0;
                for (int index = 0; index < componentCells.Count; index++) {
                    int cellIndex = componentCells[index];
                    if (!allReadoutsByCell.TryGetValue(
                            cellIndex,
                            out SupercontinentBreakupPerCellReadout readout) ||
                        !readout.HasTransmittedMotionSample) {
                        componentMissingSamples++;
                        continue;
                    }

                    if (!readout.HasTransmittedMotionDirection ||
                        !eligibleReadoutsByCell.ContainsKey(cellIndex)) {
                        componentDirectionlessSamples++;
                        continue;
                    }

                    eligibleCells.Add(cellIndex);
                }

                excludedMissingSamples += componentMissingSamples;
                excludedDirectionlessSamples += componentDirectionlessSamples;
                if (eligibleCells.Count == 0) {
                    continue;
                }

                eligibleCells.Sort();
                RigidDomainDirectionStats directionStats =
                    ResolveRigidDomainDirectionStats(dual, eligibleCells, eligibleReadoutsByCell);
                int seedId = seeds.Count;
                RigidDomainSeed seed = new(
                    seedId,
                    eligibleCells,
                    directionStats.Anchor,
                    directionStats.RepresentativeDirection,
                    directionStats.RmsErrorDegrees,
                    directionStats.MaxErrorDegrees);
                seeds.Add(seed);
                diagnostics.Add(new SupercontinentBreakupRigidDomainSeedDiagnostic {
                    SeedId = seedId,
                    MemberCellCount = eligibleCells.Count,
                    ComponentCandidateCellCount = componentCells.Count,
                    ExcludedMissingTransmittedSampleCellCount = componentMissingSamples,
                    ExcludedDirectionlessTransmittedSampleCellCount = componentDirectionlessSamples,
                    InternalDirectionRmsErrorDegrees = directionStats.RmsErrorDegrees,
                    InternalDirectionMaxErrorDegrees = directionStats.MaxErrorDegrees,
                    DiagnosticStatus =
                        $"Rigid-domain seed {seedId} keeps {eligibleCells.Count} direction-bearing craton cells indivisible during cluster assembly. Internal direction error was measured after transporting member directions into the seed representative tangent frame."
                });
            }

            return new RigidDomainSeedPlan(
                true,
                rigidCandidateCellCount,
                excludedMissingSamples,
                excludedDirectionlessSamples,
                seeds,
                diagnostics,
                seeds.Count > 0
                    ? "Rigid-domain preclustering seeded connected craton components as indivisible cluster units."
                    : "Rigid-domain preclustering was enabled, but no connected craton components had eligible transmitted samples and stored directions.");
        }

        private static Dictionary<int, SupercontinentBreakupPerCellReadout> BuildAllCellReadoutLookup(
            IReadOnlyList<SupercontinentBreakupPerCellReadout> perCellReadouts,
            int cellCapacity) {
            Dictionary<int, SupercontinentBreakupPerCellReadout> lookup = new();
            if (perCellReadouts == null) {
                return lookup;
            }

            for (int index = 0; index < perCellReadouts.Count; index++) {
                SupercontinentBreakupPerCellReadout readout = perCellReadouts[index];
                if (readout == null ||
                    readout.CellIndex < 0 ||
                    readout.CellIndex >= cellCapacity) {
                    continue;
                }

                lookup[readout.CellIndex] = readout;
            }

            return lookup;
        }

        private static bool IsRigidDomainMaterialCell(MaterialData material) {
            return material.IsCraton;
        }

        /// <summary>
        /// Chooses the normalized mean cell-centre direction of the seed as the named representative
        /// anchor/frame. Every member's stored transmitted-motion direction is parallel-transported into
        /// that tangent plane before averaging or measuring error, so the rigid-domain summary never
        /// compares tangent vectors from different cells as raw 3D vectors.
        /// </summary>
        private static RigidDomainDirectionStats ResolveRigidDomainDirectionStats(
            Dual dual,
            IReadOnlyList<int> cells,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex) {
            if (dual?.Cells == null || cells == null || cells.Count == 0) {
                return RigidDomainDirectionStats.Empty;
            }

            Double3 anchorSum = Double3.zero;
            int fallbackCell = -1;
            for (int index = 0; index < cells.Count; index++) {
                int cellIndex = cells[index];
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                anchorSum += dual.Cells[cellIndex].Centre.normalized;
                if (fallbackCell < 0) {
                    fallbackCell = cellIndex;
                }
            }

            if (fallbackCell < 0) {
                return RigidDomainDirectionStats.Empty;
            }

            Double3 anchor = anchorSum.sqrMagnitude > Double3.kEpsilon
                ? anchorSum.normalized
                : dual.Cells[fallbackCell].Centre.normalized;
            Double3 transportedDirectionSum = Double3.zero;
            List<Double3> transportedDirections = new();
            for (int index = 0; index < cells.Count; index++) {
                int cellIndex = cells[index];
                if (!cellReadoutByIndex.TryGetValue(cellIndex, out SupercontinentBreakupPerCellReadout readout) ||
                    readout.TransmittedMotionDirection.sqrMagnitude <= Double3.kEpsilon) {
                    continue;
                }

                Double3 cellAnchor = ResolveCellAnchor(dual, cellIndex, readout);
                Double3 transportedDirection = Rotation.TransportTangentVector(
                    readout.TransmittedMotionDirection,
                    cellAnchor,
                    anchor);
                transportedDirection = Rotation.ProjectOntoTangent(transportedDirection, anchor);
                if (transportedDirection.sqrMagnitude <= Double3.kEpsilon) {
                    continue;
                }

                Double3 normalizedDirection = transportedDirection.normalized;
                transportedDirections.Add(normalizedDirection);
                transportedDirectionSum += normalizedDirection;
            }

            Double3 representativeDirection = transportedDirections.Count > 0
                ? Rotation.ProjectOntoTangent(transportedDirectionSum / transportedDirections.Count, anchor)
                : Double3.zero;
            if (representativeDirection.sqrMagnitude <= Double3.kEpsilon) {
                return new RigidDomainDirectionStats(anchor, Double3.zero, 0d, 0d);
            }

            representativeDirection = representativeDirection.normalized;
            double errorSumSquared = 0d;
            double maxError = 0d;
            for (int index = 0; index < transportedDirections.Count; index++) {
                double angleDegrees = Rotation.TangentAngleDegrees(
                    transportedDirections[index],
                    anchor,
                    representativeDirection,
                    anchor);
                errorSumSquared += angleDegrees * angleDegrees;
                maxError = Math.Max(maxError, angleDegrees);
            }

            return new RigidDomainDirectionStats(
                anchor,
                representativeDirection,
                transportedDirections.Count > 0 ? Math.Sqrt(errorSumSquared / transportedDirections.Count) : 0d,
                maxError);
        }

        private static void ApplyRigidDomainSeedPlanDiagnostics(
            SupercontinentBreakupClusterResult result,
            RigidDomainSeedPlan seedPlan) {
            if (result == null || seedPlan == null) {
                return;
            }

            result.RigidDomainPreclusteringEnabled = seedPlan.Enabled;
            result.RigidDomainSeedCount = seedPlan.Seeds.Count;
            result.RigidDomainCandidateCellCount = seedPlan.CandidateCellCount;
            result.RigidDomainMissingTransmittedSampleCellCount = seedPlan.ExcludedMissingTransmittedSampleCellCount;
            result.RigidDomainDirectionlessTransmittedSampleCellCount =
                seedPlan.ExcludedDirectionlessTransmittedSampleCellCount;
            result.RigidDomainSeedDiagnostics =
                new List<SupercontinentBreakupRigidDomainSeedDiagnostic>(seedPlan.Diagnostics);
        }

        private static int CountAcceptedDirectionInterfaces(
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities) {
            int count = 0;
            if (affinities == null) {
                return count;
            }

            for (int index = 0; index < affinities.Count; index++) {
                if (affinities[index]?.IsClusterLinkCandidate == true) {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Builds optional neighboring-cell interface costs from the same Level 3 rheology-retention
        /// policy used by transmitted-motion propagation. The stored cost is dimensionless
        /// (0 means no extra resistance, 1 means maximal rheology resistance) and is converted to a
        /// degree penalty at each metric gate from the selected direction tolerance. Missing material or
        /// missing Level 3 rheology properties leave the interface unpenalized but diagnostically
        /// unavailable so cached-field derivation can still reuse the transmitted field.
        /// </summary>
        private static RheologyInterfaceCostContext BuildRheologyInterfaceCostContext(
            SupercontinentBreakupAnalysisSettings settings,
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities,
            QueryContext planetQuery,
            bool hasPlanetMaterialData) {
            if (settings?.UseRheologyAwareInterfaceCost != true) {
                return RheologyInterfaceCostContext.Disabled;
            }

            RheologyInterfaceCostContext context = new(true);
            if (!hasPlanetMaterialData || planetQuery == null || affinities == null) {
                return context;
            }

            for (int index = 0; index < affinities.Count; index++) {
                SupercontinentBreakupClusterAffinityDiagnostic affinity = affinities[index];
                if (affinity == null ||
                    !affinity.IsClusterLinkCandidate ||
                    affinity.InterfaceId < 0) {
                    continue;
                }

                MaterialData firstMaterial = planetQuery.GetCellData(affinity.FirstCellIndex);
                MaterialData secondMaterial = planetQuery.GetCellData(affinity.SecondCellIndex);
                TransmittedAppliedMotionMaterialRetention retention =
                    TransmittedAppliedMotionMaterialRetentionHelper.Evaluate(
                        firstMaterial,
                        secondMaterial,
                        TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention,
                        settings.TransmissionCompositionInfluence,
                        settings.TransmissionRheologyRetentionMinimum,
                        settings.TransmissionRheologyRetentionMaximum);
                if (!retention.HasUsableRheologyData) {
                    continue;
                }

                double interfaceCost = 1d - Math.Clamp(retention.MaterialRetention, 0d, 1d);
                context.CostByInterfaceId[affinity.InterfaceId] = new RheologyInterfaceCost(
                    affinity.InterfaceId,
                    interfaceCost,
                    retention.MaterialRetention,
                    retention.DiagnosticStatus);
            }

            return context;
        }

        private static void ApplyRheologyInterfaceCostDiagnostics(
            SupercontinentBreakupClusterResult result,
            RheologyInterfaceCostContext context) {
            if (result == null || context == null) {
                return;
            }

            result.RheologyAwareInterfaceCostEnabled = context.Enabled;
            result.RheologyCostComparableInterfaceCount = context.CostByInterfaceId.Count;
        }

        private static void FinalizeRheologyInterfaceCostDiagnostics(
            SupercontinentBreakupClusterResult result,
            RheologyInterfaceCostContext context) {
            if (result == null || context == null) {
                return;
            }

            result.RheologyCostAcceptedJoinCount = context.Accepted.Count;
            result.RheologyCostRejectedJoinCount = context.Rejected.Count;
            result.AcceptedRheologyInterfaceCostMean = context.Accepted.MeanCost;
            result.AcceptedRheologyInterfaceCostMax = context.Accepted.MaxCost;
            result.RejectedRheologyInterfaceCostMean = context.Rejected.MeanCost;
            result.RejectedRheologyInterfaceCostMax = context.Rejected.MaxCost;
        }

        private static RheologyInterfaceCost ResolveRheologyInterfaceCost(
            RheologyInterfaceCostContext context,
            int interfaceId) {
            if (context?.Enabled != true ||
                context.CostByInterfaceId == null ||
                !context.CostByInterfaceId.TryGetValue(interfaceId, out RheologyInterfaceCost cost)) {
                return RheologyInterfaceCost.Unavailable(interfaceId);
            }

            return cost;
        }

        private static double ResolveRheologyPenaltyDegrees(
            RheologyInterfaceCostContext context,
            int interfaceId,
            double toleranceDegrees) {
            RheologyInterfaceCost cost = ResolveRheologyInterfaceCost(context, interfaceId);
            return cost.HasCost
                ? cost.Cost * Math.Max(0d, toleranceDegrees)
                : 0d;
        }

        private static string BuildRheologyCostStatus(RheologyInterfaceCostContext context) {
            if (context?.Enabled != true) {
                return " Rheology-aware interface cost was disabled, preserving legacy direction-only cluster behavior.";
            }

            return $" Rheology-aware interface cost was enabled for cluster membership only: {context.CostByInterfaceId.Count} neighboring-cell interfaces had usable Level 3 rheology cost. Accepted joins with cost: {context.Accepted.Count} (mean {context.Accepted.MeanCost:F2}, max {context.Accepted.MaxCost:F2}); rejected by cost: {context.Rejected.Count} (mean {context.Rejected.MeanCost:F2}, max {context.Rejected.MaxCost:F2}). Cluster fills remain categorical membership colors only.";
        }

        private static string BuildResultDiagnosticStatus(
            SupercontinentBreakupAnalysisSettings settings,
            int candidateCellCount,
            RigidDomainSeedPlan rigidDomainSeedPlan,
            RheologyInterfaceCostContext rheologyCostContext) {
            string rigidDomainStatus = rigidDomainSeedPlan?.Enabled == true
                ? $" Rigid-domain preclustering was enabled: {rigidDomainSeedPlan.Seeds.Count} connected craton / rigid-domain seeds were kept indivisible from {rigidDomainSeedPlan.CandidateCellCount} candidate cells; {rigidDomainSeedPlan.ExcludedMissingTransmittedSampleCellCount} rigid-domain cells lacked transmitted samples and {rigidDomainSeedPlan.ExcludedDirectionlessTransmittedSampleCellCount} lacked stored transmitted-motion directions."
                : " Rigid-domain preclustering was disabled.";
            string rheologyCostStatus = BuildRheologyCostStatus(rheologyCostContext);
            if (settings?.ClusterMetric == SupercontinentBreakupClusterMetric.SphericalFlowCoherence) {
                return $"Co-moving clusters were assembled from {candidateCellCount} cells with transmitted samples and stored directions. Neighboring cells joined only when both the candidate's accumulated covariant direction-field change and the cluster RMS stayed within {settings.SphericalFlowCoherenceToleranceDegrees:F1} degrees after comparing directions in each interface midpoint tangent plane; magnitude, scalar speed floors, area cleanup, and composition-delta diagnostics were ignored.{rigidDomainStatus}{rheologyCostStatus}";
            }

            return $"Co-moving clusters were assembled from {candidateCellCount} cells with transmitted samples and stored directions. Neighboring cells joined only when one fitted Euler pole kept every member within {settings?.MaximumClusterDirectionResidualDegrees ?? SupercontinentBreakupAnalysisDefaults.DefaultMaximumClusterDirectionResidualDegrees:F1} degrees residual; magnitude, scalar speed floors, area cleanup, and composition-delta diagnostics were ignored.{rigidDomainStatus}{rheologyCostStatus}";
        }

        private static Dictionary<int, SupercontinentBreakupClusterAffinityDiagnostic> BuildAffinityLookup(
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities) {
            Dictionary<int, SupercontinentBreakupClusterAffinityDiagnostic> lookup = new();
            if (affinities == null) {
                return lookup;
            }

            for (int index = 0; index < affinities.Count; index++) {
                SupercontinentBreakupClusterAffinityDiagnostic affinity = affinities[index];
                if (affinity == null || affinity.InterfaceId < 0) {
                    continue;
                }

                lookup[affinity.InterfaceId] = affinity;
            }

            return lookup;
        }

        /// <summary>
        /// Builds contiguous clusters from accumulated covariant direction-field change. Every
        /// neighboring comparison is owned by the interface midpoint tangent plane, then each accepted
        /// cell carries the squared direction-change energy accumulated along its best connection path
        /// from the cluster seed. When rheology cost is enabled, the same interface-midpoint comparison
        /// is evaluated twice: once as the primary direction metric, and once with a Level 3
        /// retention-derived degree penalty so diagnostics can distinguish direction rejections from
        /// rheology-cost rejections. This prevents a smooth low-gradient field from percolating across
        /// the whole planet while still ignoring transmitted-motion magnitude.
        /// </summary>
        private static List<ProvisionalCluster> BuildSphericalFlowCoherenceClusters(
            Dual dual,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities,
            RheologyInterfaceCostContext rheologyCostContext,
            double toleranceDegrees,
            double averageCellAreaKm2,
            List<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejectedHighResidualInterfaces,
            out int acceptedInterfaceCount) {
            Dictionary<int, List<FlowInterface>> flowInterfacesByCell =
                BuildFlowInterfaceLookup(dual, cellReadoutByIndex, affinities, rheologyCostContext, toleranceDegrees);
            List<int> orderedCells = new(cellReadoutByIndex.Keys);
            orderedCells.Sort();

            HashSet<int> assigned = new();
            List<ProvisionalCluster> clusters = new();
            acceptedInterfaceCount = 0;
            for (int index = 0; index < orderedCells.Count; index++) {
                int seedCell = orderedCells[index];
                if (assigned.Contains(seedCell)) {
                    continue;
                }

                ProvisionalCluster cluster = GrowSphericalFlowCoherenceCluster(
                    clusters.Count,
                    seedCell,
                    flowInterfacesByCell,
                    assigned,
                    rheologyCostContext,
                    toleranceDegrees,
                    averageCellAreaKm2,
                    rejectedHighResidualInterfaces,
                    ref acceptedInterfaceCount);
                cluster.CellIndices.Sort();
                clusters.Add(cluster);
            }

            return clusters;
        }

        private static Dictionary<int, List<FlowInterface>> BuildFlowInterfaceLookup(
            Dual dual,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities,
            RheologyInterfaceCostContext rheologyCostContext,
            double toleranceDegrees) {
            Dictionary<int, List<FlowInterface>> lookup = new();
            if (dual?.Cells == null || affinities == null) {
                return lookup;
            }

            for (int index = 0; index < affinities.Count; index++) {
                SupercontinentBreakupClusterAffinityDiagnostic affinity = affinities[index];
                if (affinity == null ||
                    !affinity.HasTransmittedMotionSamples ||
                    !affinity.FirstCellHasTransmittedDirection ||
                    !affinity.SecondCellHasTransmittedDirection ||
                    !cellReadoutByIndex.TryGetValue(
                        affinity.FirstCellIndex,
                        out SupercontinentBreakupPerCellReadout firstReadout) ||
                    !cellReadoutByIndex.TryGetValue(
                        affinity.SecondCellIndex,
                        out SupercontinentBreakupPerCellReadout secondReadout)) {
                    continue;
                }

                Double3 firstAnchor = ResolveCellAnchor(dual, affinity.FirstCellIndex, firstReadout);
                Double3 secondAnchor = ResolveCellAnchor(dual, affinity.SecondCellIndex, secondReadout);
                Double3 midpoint = (firstAnchor + secondAnchor).normalized;
                if (midpoint.sqrMagnitude <= Double3.kEpsilon) {
                    continue;
                }

                Double3 firstDirection = Rotation.TransportTangentVector(
                    firstReadout.TransmittedMotionDirection,
                    firstAnchor,
                    midpoint);
                Double3 secondDirection = Rotation.TransportTangentVector(
                    secondReadout.TransmittedMotionDirection,
                    secondAnchor,
                    midpoint);
                firstDirection = Rotation.ProjectOntoTangent(firstDirection, midpoint);
                secondDirection = Rotation.ProjectOntoTangent(secondDirection, midpoint);
                if (firstDirection.sqrMagnitude <= Double3.kEpsilon ||
                    secondDirection.sqrMagnitude <= Double3.kEpsilon) {
                    continue;
                }

                double angleDegrees = Rotation.TangentAngleDegrees(
                    firstDirection.normalized,
                    midpoint,
                    secondDirection.normalized,
                    midpoint);
                FlowInterface flowInterface = new(
                    affinity.InterfaceId,
                    affinity.FirstCellIndex,
                    affinity.SecondCellIndex,
                    angleDegrees,
                    angleDegrees * angleDegrees,
                    ResolveRheologyInterfaceCost(rheologyCostContext, affinity.InterfaceId),
                    ResolveRheologyPenaltyDegrees(rheologyCostContext, affinity.InterfaceId, toleranceDegrees));
                AddFlowInterface(lookup, affinity.FirstCellIndex, flowInterface);
                AddFlowInterface(lookup, affinity.SecondCellIndex, flowInterface);
            }

            return lookup;
        }

        private static ProvisionalCluster GrowSphericalFlowCoherenceCluster(
            int clusterId,
            int seedCell,
            IReadOnlyDictionary<int, List<FlowInterface>> flowInterfacesByCell,
            HashSet<int> assigned,
            RheologyInterfaceCostContext rheologyCostContext,
            double toleranceDegrees,
            double averageCellAreaKm2,
            List<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejectedHighResidualInterfaces,
            ref int acceptedInterfaceCount) {
            List<int> cells = new();
            HashSet<int> cellSet = new();
            Queue<int> frontier = new();
            HashSet<int> recordedRejectedInterfaces = new();
            FlowClusterStats currentStats = FlowClusterStats.CreateSeed(seedCell);
            FlowClusterStats currentDirectionOnlyStats = FlowClusterStats.CreateSeed(seedCell);
            assigned.Add(seedCell);
            cellSet.Add(seedCell);
            frontier.Enqueue(seedCell);
            cells.Add(seedCell);

            while (frontier.Count > 0) {
                int currentCell = frontier.Dequeue();
                if (!flowInterfacesByCell.TryGetValue(currentCell, out List<FlowInterface> interfaces)) {
                    continue;
                }

                interfaces.Sort((first, second) => {
                    int neighbourComparison = first.OtherCell(currentCell).CompareTo(second.OtherCell(currentCell));
                    return neighbourComparison != 0
                        ? neighbourComparison
                        : first.InterfaceId.CompareTo(second.InterfaceId);
                });
                for (int index = 0; index < interfaces.Count; index++) {
                    FlowInterface flowInterface = interfaces[index];
                    int candidateCell = flowInterface.OtherCell(currentCell);
                    if (candidateCell < 0 || assigned.Contains(candidateCell)) {
                        continue;
                    }

                    if (!TryBuildCandidateFlowStats(
                            currentDirectionOnlyStats,
                            candidateCell,
                            cellSet,
                            flowInterfacesByCell,
                            includeRheologyCost: false,
                            out FlowClusterStats directionOnlyCandidateStats,
                            out double directionOnlyAccumulatedErrorDegrees)) {
                        continue;
                    }

                    if (directionOnlyCandidateStats.RmsErrorDegrees > toleranceDegrees ||
                        directionOnlyAccumulatedErrorDegrees > toleranceDegrees) {
                        if (recordedRejectedInterfaces.Add(flowInterface.InterfaceId)) {
                            rejectedHighResidualInterfaces?.Add(
                                BuildRejectedFlowCoherenceInterfaceDiagnostic(
                                    clusterId,
                                    flowInterface,
                                    directionOnlyCandidateStats,
                                    directionOnlyAccumulatedErrorDegrees,
                                    toleranceDegrees,
                                    rejectedByRheologyCost: false));
                        }

                        continue;
                    }

                    FlowClusterStats candidateStats = directionOnlyCandidateStats;
                    double candidateAccumulatedErrorDegrees = directionOnlyAccumulatedErrorDegrees;
                    if (rheologyCostContext?.Enabled == true) {
                        if (!TryBuildCandidateFlowStats(
                                currentStats,
                                candidateCell,
                                cellSet,
                                flowInterfacesByCell,
                                includeRheologyCost: true,
                                out candidateStats,
                                out candidateAccumulatedErrorDegrees)) {
                            continue;
                        }

                        if (candidateStats.RmsErrorDegrees > toleranceDegrees ||
                            candidateAccumulatedErrorDegrees > toleranceDegrees) {
                            if (recordedRejectedInterfaces.Add(flowInterface.InterfaceId)) {
                                rheologyCostContext.Rejected.Add(flowInterface.RheologyCost);
                                rejectedHighResidualInterfaces?.Add(
                                    BuildRejectedFlowCoherenceInterfaceDiagnostic(
                                        clusterId,
                                        flowInterface,
                                        candidateStats,
                                        candidateAccumulatedErrorDegrees,
                                        toleranceDegrees,
                                        rejectedByRheologyCost: true));
                            }

                            continue;
                        }
                    }

                    int addedInterfaceCount =
                        candidateStats.ComparableInterfaceCount - currentStats.ComparableInterfaceCount;
                    currentStats = candidateStats;
                    currentDirectionOnlyStats = directionOnlyCandidateStats;
                    assigned.Add(candidateCell);
                    cellSet.Add(candidateCell);
                    frontier.Enqueue(candidateCell);
                    cells.Add(candidateCell);
                    acceptedInterfaceCount += Math.Max(0, addedInterfaceCount);
                    rheologyCostContext?.Accepted.Add(flowInterface.RheologyCost);
                }
            }

            return new ProvisionalCluster {
                Id = clusterId,
                CellIndices = cells,
                AreaKm2 = cells.Count * Math.Max(0d, averageCellAreaKm2),
                Fit = EulerPoleFit.Invalid,
                FlowStats = currentStats
            };
        }

        private static bool TryBuildCandidateFlowStats(
            FlowClusterStats currentStats,
            int candidateCell,
            HashSet<int> existingCells,
            IReadOnlyDictionary<int, List<FlowInterface>> flowInterfacesByCell,
            bool includeRheologyCost,
            out FlowClusterStats candidateStats,
            out double candidateAccumulatedErrorDegrees) {
            candidateStats = currentStats.Clone();
            candidateAccumulatedErrorDegrees = 0d;
            if (!flowInterfacesByCell.TryGetValue(candidateCell, out List<FlowInterface> interfaces)) {
                candidateStats = null;
                return false;
            }

            bool hasConnection = false;
            double bestAccumulatedEnergy = double.PositiveInfinity;
            double bestAccumulatedPathAngleDegrees = double.PositiveInfinity;
            for (int index = 0; index < interfaces.Count; index++) {
                FlowInterface flowInterface = interfaces[index];
                int otherCell = flowInterface.OtherCell(candidateCell);
                if (!existingCells.Contains(otherCell)) {
                    continue;
                }

                hasConnection = true;
                double interfaceAngleDegrees = flowInterface.ResolveAngleDegrees(includeRheologyCost);
                double connectionEnergy =
                    currentStats.GetAccumulatedEnergy(otherCell) + (interfaceAngleDegrees * interfaceAngleDegrees);
                double connectionPathAngle =
                    currentStats.GetAccumulatedPathAngleDegrees(otherCell) + interfaceAngleDegrees;
                if (connectionPathAngle < bestAccumulatedPathAngleDegrees ||
                    (Math.Abs(connectionPathAngle - bestAccumulatedPathAngleDegrees) < 1e-9d &&
                     connectionEnergy < bestAccumulatedEnergy)) {
                    bestAccumulatedPathAngleDegrees = connectionPathAngle;
                    bestAccumulatedEnergy = connectionEnergy;
                }

                candidateStats.AddInternalInterface(flowInterface);
            }

            if (!hasConnection ||
                double.IsInfinity(bestAccumulatedEnergy) ||
                double.IsInfinity(bestAccumulatedPathAngleDegrees)) {
                candidateStats = null;
                return false;
            }

            // RMS energy remains the cluster summary, but the candidate gate uses angular path
            // length. L2 energy lets many tiny local turns sum to a visually huge oceanic drift
            // while staying numerically modest; path length preserves the geological meaning that
            // a patch should not rotate far from its seed direction through gradual percolation.
            candidateAccumulatedErrorDegrees = Math.Max(0d, bestAccumulatedPathAngleDegrees);
            candidateStats.AddCell(
                candidateCell,
                bestAccumulatedEnergy,
                candidateAccumulatedErrorDegrees);
            return true;
        }

        private static void AddFlowInterface(
            Dictionary<int, List<FlowInterface>> lookup,
            int cellIndex,
            FlowInterface flowInterface) {
            if (!lookup.TryGetValue(cellIndex, out List<FlowInterface> interfaces)) {
                interfaces = new List<FlowInterface>();
                lookup[cellIndex] = interfaces;
            }

            interfaces.Add(flowInterface);
        }

        /// <summary>
        /// Builds fitted-pole clusters from cluster units instead of raw cells. A rigid-domain unit can
        /// contain many cells, and candidate joins append the whole unit before refitting the Euler-pole
        /// direction model. That is the assembly point that preserves craton cluster membership without
        /// changing transmitted-motion solving or per-interface readouts. The optional rheology-aware
        /// interface cost is applied only after the direction refit succeeds, so the fitted-pole metric
        /// remains the primary membership rule and the checkbox can preserve legacy behavior when off.
        /// </summary>
        private static List<ProvisionalCluster> BuildRigidPreclusteredEulerPoleResidualClusters(
            Dual dual,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities,
            RheologyInterfaceCostContext rheologyCostContext,
            RigidDomainSeedPlan rigidDomainSeedPlan,
            double maximumResidualDegrees,
            double averageCellAreaKm2,
            List<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejectedHighResidualInterfaces,
            out int acceptedResidualInterfaceCount) {
            List<ClusterUnit> units = BuildClusterUnits(cellReadoutByIndex, rigidDomainSeedPlan);
            Dictionary<int, int> unitIdByCell = BuildUnitIdByCell(units);
            Dictionary<int, List<CandidateInterface>> unitNeighbours =
                BuildUnitCandidateNeighbourLookup(cellReadoutByIndex, affinities, unitIdByCell);

            bool[] assignedUnits = new bool[units.Count];
            List<ProvisionalCluster> clusters = new();
            acceptedResidualInterfaceCount = 0;
            for (int unitIndex = 0; unitIndex < units.Count; unitIndex++) {
                ClusterUnit seedUnit = units[unitIndex];
                if (assignedUnits[seedUnit.Id]) {
                    continue;
                }

                ProvisionalCluster cluster = GrowRigidPreclusteredEulerPoleResidualCluster(
                    dual,
                    clusters.Count,
                    seedUnit,
                    units,
                    cellReadoutByIndex,
                    unitNeighbours,
                    assignedUnits,
                    rheologyCostContext,
                    maximumResidualDegrees,
                    averageCellAreaKm2,
                    rejectedHighResidualInterfaces,
                    ref acceptedResidualInterfaceCount);
                cluster.CellIndices.Sort();
                clusters.Add(cluster);
            }

            return clusters;
        }

        private static ProvisionalCluster GrowRigidPreclusteredEulerPoleResidualCluster(
            Dual dual,
            int clusterId,
            ClusterUnit seedUnit,
            IReadOnlyList<ClusterUnit> units,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            IReadOnlyDictionary<int, List<CandidateInterface>> unitNeighbours,
            bool[] assignedUnits,
            RheologyInterfaceCostContext rheologyCostContext,
            double maximumResidualDegrees,
            double averageCellAreaKm2,
            List<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejectedHighResidualInterfaces,
            ref int acceptedResidualInterfaceCount) {
            List<int> cells = new(seedUnit.CellIndices);
            Queue<int> frontierUnits = new();
            HashSet<int> recordedRejectedInterfaces = new();
            assignedUnits[seedUnit.Id] = true;
            frontierUnits.Enqueue(seedUnit.Id);
            EulerPoleFit currentFit = FitEulerPoleResidualModel(dual, cells, cellReadoutByIndex);

            while (frontierUnits.Count > 0) {
                int currentUnitId = frontierUnits.Dequeue();
                if (!unitNeighbours.TryGetValue(currentUnitId, out List<CandidateInterface> neighbours)) {
                    continue;
                }

                neighbours.Sort((first, second) => first.NeighbourCellIndex.CompareTo(second.NeighbourCellIndex));
                for (int index = 0; index < neighbours.Count; index++) {
                    CandidateInterface candidate = neighbours[index];
                    int candidateUnitId = candidate.NeighbourCellIndex;
                    if (candidateUnitId < 0 ||
                        candidateUnitId >= assignedUnits.Length ||
                        assignedUnits[candidateUnitId]) {
                        continue;
                    }

                    ClusterUnit candidateUnit = units[candidateUnitId];
                    cells.AddRange(candidateUnit.CellIndices);
                    EulerPoleFit candidateFit = FitEulerPoleResidualModel(dual, cells, cellReadoutByIndex);
                    double rheologyPenaltyDegrees = ResolveRheologyPenaltyDegrees(
                        rheologyCostContext,
                        candidate.InterfaceId,
                        maximumResidualDegrees);
                    if (!candidateFit.IsValid ||
                        candidateFit.MaxResidualDegrees > maximumResidualDegrees ||
                        candidateFit.MaxResidualDegrees + rheologyPenaltyDegrees > maximumResidualDegrees) {
                        cells.RemoveRange(cells.Count - candidateUnit.CellIndices.Count, candidateUnit.CellIndices.Count);
                        if (recordedRejectedInterfaces.Add(candidate.InterfaceId)) {
                            bool rejectedByRheologyCost =
                                candidateFit.IsValid &&
                                candidateFit.MaxResidualDegrees <= maximumResidualDegrees &&
                                rheologyPenaltyDegrees > 0d;
                            if (rejectedByRheologyCost) {
                                rheologyCostContext?.Rejected.Add(
                                    ResolveRheologyInterfaceCost(rheologyCostContext, candidate.InterfaceId));
                            }

                            rejectedHighResidualInterfaces?.Add(
                                BuildRejectedHighResidualInterfaceDiagnostic(
                                    clusterId,
                                    candidate,
                                    candidateFit,
                                    maximumResidualDegrees,
                                    rejectedByRheologyCost,
                                    ResolveRheologyInterfaceCost(rheologyCostContext, candidate.InterfaceId),
                                    rheologyPenaltyDegrees));
                        }

                        continue;
                    }

                    currentFit = candidateFit;
                    assignedUnits[candidateUnitId] = true;
                    frontierUnits.Enqueue(candidateUnitId);
                    acceptedResidualInterfaceCount++;
                    rheologyCostContext?.Accepted.Add(
                        ResolveRheologyInterfaceCost(rheologyCostContext, candidate.InterfaceId));
                }
            }

            return new ProvisionalCluster {
                Id = clusterId,
                CellIndices = cells,
                AreaKm2 = cells.Count * Math.Max(0d, averageCellAreaKm2),
                Fit = currentFit
            };
        }

        /// <summary>
        /// Builds Spherical Flow Coherence clusters from cluster units. Rigid-domain seeds enter as one
        /// candidate batch; when such a batch joins, member directions are still evaluated with
        /// interface-midpoint transported local changes and seed-internal tangent-frame diagnostics.
        /// With rheology-aware interface cost enabled, the direction-only stats remain available as the
        /// primary metric proof while accepted cluster stats carry the cost-inflated accumulated error.
        /// </summary>
        private static List<ProvisionalCluster> BuildRigidPreclusteredSphericalFlowCoherenceClusters(
            Dual dual,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities,
            RheologyInterfaceCostContext rheologyCostContext,
            RigidDomainSeedPlan rigidDomainSeedPlan,
            double toleranceDegrees,
            double averageCellAreaKm2,
            List<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejectedHighResidualInterfaces,
            out int acceptedInterfaceCount) {
            Dictionary<int, List<FlowInterface>> flowInterfacesByCell =
                BuildFlowInterfaceLookup(dual, cellReadoutByIndex, affinities, rheologyCostContext, toleranceDegrees);
            List<ClusterUnit> units = BuildClusterUnits(cellReadoutByIndex, rigidDomainSeedPlan);
            Dictionary<int, int> unitIdByCell = BuildUnitIdByCell(units);
            Dictionary<int, List<CandidateInterface>> unitNeighbours =
                BuildUnitCandidateNeighbourLookup(cellReadoutByIndex, affinities, unitIdByCell);

            bool[] assignedUnits = new bool[units.Count];
            List<ProvisionalCluster> clusters = new();
            acceptedInterfaceCount = 0;
            for (int unitIndex = 0; unitIndex < units.Count; unitIndex++) {
                ClusterUnit seedUnit = units[unitIndex];
                if (assignedUnits[seedUnit.Id]) {
                    continue;
                }

                ProvisionalCluster cluster = GrowRigidPreclusteredSphericalFlowCoherenceCluster(
                    clusters.Count,
                    seedUnit,
                    units,
                    flowInterfacesByCell,
                    unitNeighbours,
                    assignedUnits,
                    rheologyCostContext,
                    toleranceDegrees,
                    averageCellAreaKm2,
                    rejectedHighResidualInterfaces,
                    ref acceptedInterfaceCount);
                cluster.CellIndices.Sort();
                clusters.Add(cluster);
            }

            return clusters;
        }

        private static ProvisionalCluster GrowRigidPreclusteredSphericalFlowCoherenceCluster(
            int clusterId,
            ClusterUnit seedUnit,
            IReadOnlyList<ClusterUnit> units,
            IReadOnlyDictionary<int, List<FlowInterface>> flowInterfacesByCell,
            IReadOnlyDictionary<int, List<CandidateInterface>> unitNeighbours,
            bool[] assignedUnits,
            RheologyInterfaceCostContext rheologyCostContext,
            double toleranceDegrees,
            double averageCellAreaKm2,
            List<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejectedHighResidualInterfaces,
            ref int acceptedInterfaceCount) {
            List<int> cells = new(seedUnit.CellIndices);
            HashSet<int> cellSet = new(seedUnit.CellIndices);
            Queue<int> frontierUnits = new();
            HashSet<int> recordedRejectedInterfaces = new();
            FlowClusterStats currentStats = BuildInitialUnitFlowStats(seedUnit);
            FlowClusterStats currentDirectionOnlyStats = BuildInitialUnitFlowStats(seedUnit);
            assignedUnits[seedUnit.Id] = true;
            frontierUnits.Enqueue(seedUnit.Id);

            while (frontierUnits.Count > 0) {
                int currentUnitId = frontierUnits.Dequeue();
                if (!unitNeighbours.TryGetValue(currentUnitId, out List<CandidateInterface> neighbours)) {
                    continue;
                }

                neighbours.Sort((first, second) => first.NeighbourCellIndex.CompareTo(second.NeighbourCellIndex));
                for (int index = 0; index < neighbours.Count; index++) {
                    CandidateInterface candidate = neighbours[index];
                    int candidateUnitId = candidate.NeighbourCellIndex;
                    if (candidateUnitId < 0 ||
                        candidateUnitId >= assignedUnits.Length ||
                        assignedUnits[candidateUnitId]) {
                        continue;
                    }

                    ClusterUnit candidateUnit = units[candidateUnitId];
                    if (!TryBuildCandidateUnitFlowStats(
                            currentDirectionOnlyStats,
                            candidateUnit,
                            cellSet,
                            flowInterfacesByCell,
                            includeRheologyCost: false,
                            out FlowClusterStats directionOnlyCandidateStats,
                            out double directionOnlyAccumulatedErrorDegrees,
                            out int directionOnlyAddedInterfaceCount)) {
                        continue;
                    }

                    if (directionOnlyCandidateStats.RmsErrorDegrees > toleranceDegrees ||
                        directionOnlyAccumulatedErrorDegrees > toleranceDegrees) {
                        if (recordedRejectedInterfaces.Add(candidate.InterfaceId)) {
                            FlowInterface rejectedInterface =
                                ResolveFlowInterfaceForDiagnostic(
                                    flowInterfacesByCell,
                                    candidate.FirstCellIndex,
                                    candidate.InterfaceId,
                                    candidate.SecondCellIndex,
                                    directionOnlyAccumulatedErrorDegrees);
                            rejectedHighResidualInterfaces?.Add(
                                BuildRejectedFlowCoherenceInterfaceDiagnostic(
                                    clusterId,
                                    rejectedInterface,
                                    directionOnlyCandidateStats,
                                    directionOnlyAccumulatedErrorDegrees,
                                    toleranceDegrees,
                                    rejectedByRheologyCost: false));
                        }

                        continue;
                    }

                    FlowClusterStats candidateStats = directionOnlyCandidateStats;
                    double candidateAccumulatedErrorDegrees = directionOnlyAccumulatedErrorDegrees;
                    int addedInterfaceCount = directionOnlyAddedInterfaceCount;
                    if (rheologyCostContext?.Enabled == true) {
                        if (!TryBuildCandidateUnitFlowStats(
                                currentStats,
                                candidateUnit,
                                cellSet,
                                flowInterfacesByCell,
                                includeRheologyCost: true,
                                out candidateStats,
                                out candidateAccumulatedErrorDegrees,
                                out addedInterfaceCount)) {
                            continue;
                        }

                        if (candidateStats.RmsErrorDegrees > toleranceDegrees ||
                            candidateAccumulatedErrorDegrees > toleranceDegrees) {
                            if (recordedRejectedInterfaces.Add(candidate.InterfaceId)) {
                                FlowInterface rejectedInterface =
                                    ResolveFlowInterfaceForDiagnostic(
                                        flowInterfacesByCell,
                                        candidate.FirstCellIndex,
                                        candidate.InterfaceId,
                                        candidate.SecondCellIndex,
                                        candidateAccumulatedErrorDegrees);
                                rheologyCostContext.Rejected.Add(rejectedInterface.RheologyCost);
                                rejectedHighResidualInterfaces?.Add(
                                    BuildRejectedFlowCoherenceInterfaceDiagnostic(
                                        clusterId,
                                        rejectedInterface,
                                        candidateStats,
                                        candidateAccumulatedErrorDegrees,
                                        toleranceDegrees,
                                        rejectedByRheologyCost: true));
                            }

                            continue;
                        }
                    }

                    currentStats = candidateStats;
                    currentDirectionOnlyStats = directionOnlyCandidateStats;
                    assignedUnits[candidateUnitId] = true;
                    frontierUnits.Enqueue(candidateUnitId);
                    cells.AddRange(candidateUnit.CellIndices);
                    for (int cellIndex = 0; cellIndex < candidateUnit.CellIndices.Count; cellIndex++) {
                        cellSet.Add(candidateUnit.CellIndices[cellIndex]);
                    }

                    acceptedInterfaceCount += Math.Max(1, addedInterfaceCount);
                    rheologyCostContext?.Accepted.Add(
                        ResolveRheologyInterfaceCost(rheologyCostContext, candidate.InterfaceId));
                }
            }

            return new ProvisionalCluster {
                Id = clusterId,
                CellIndices = cells,
                AreaKm2 = cells.Count * Math.Max(0d, averageCellAreaKm2),
                Fit = EulerPoleFit.Invalid,
                FlowStats = currentStats
            };
        }

        private static FlowClusterStats BuildInitialUnitFlowStats(ClusterUnit seedUnit) {
            if (seedUnit == null || seedUnit.CellIndices.Count == 0) {
                return FlowClusterStats.Empty;
            }

            FlowClusterStats stats = FlowClusterStats.CreateSeed(seedUnit.CellIndices[0]);
            if (seedUnit.CellIndices.Count == 1) {
                return stats;
            }

            for (int index = 1; index < seedUnit.CellIndices.Count; index++) {
                stats.AddCell(
                    seedUnit.CellIndices[index],
                    seedUnit.InternalRmsErrorDegrees * seedUnit.InternalRmsErrorDegrees,
                    seedUnit.InternalMaxErrorDegrees);
            }

            return stats;
        }

        private static bool TryBuildCandidateUnitFlowStats(
            FlowClusterStats currentStats,
            ClusterUnit candidateUnit,
            HashSet<int> existingCells,
            IReadOnlyDictionary<int, List<FlowInterface>> flowInterfacesByCell,
            bool includeRheologyCost,
            out FlowClusterStats candidateStats,
            out double candidateAccumulatedErrorDegrees,
            out int addedInterfaceCount) {
            candidateStats = currentStats.Clone();
            candidateAccumulatedErrorDegrees = 0d;
            addedInterfaceCount = 0;
            if (candidateUnit == null || candidateUnit.CellIndices.Count == 0) {
                candidateStats = null;
                return false;
            }

            HashSet<int> candidateCells = new(candidateUnit.CellIndices);
            Dictionary<int, double> bestEnergyByCell = new();
            Dictionary<int, double> bestPathByCell = new();
            Queue<int> frontier = new();
            foreach (int candidateCell in candidateUnit.CellIndices) {
                if (!flowInterfacesByCell.TryGetValue(candidateCell, out List<FlowInterface> interfaces)) {
                    continue;
                }

                for (int index = 0; index < interfaces.Count; index++) {
                    FlowInterface flowInterface = interfaces[index];
                    int otherCell = flowInterface.OtherCell(candidateCell);
                    if (!existingCells.Contains(otherCell)) {
                        continue;
                    }

                    double connectionEnergy =
                        currentStats.GetAccumulatedEnergy(otherCell) +
                        (flowInterface.ResolveAngleDegrees(includeRheologyCost) *
                         flowInterface.ResolveAngleDegrees(includeRheologyCost));
                    double connectionPath =
                        currentStats.GetAccumulatedPathAngleDegrees(otherCell) +
                        flowInterface.ResolveAngleDegrees(includeRheologyCost);
                    if (TryRecordBetterFlowPath(
                            candidateCell,
                            connectionEnergy,
                            connectionPath,
                            bestEnergyByCell,
                            bestPathByCell)) {
                        frontier.Enqueue(candidateCell);
                    }

                    candidateStats.AddInternalInterface(flowInterface);
                    addedInterfaceCount++;
                }
            }

            if (frontier.Count == 0) {
                candidateStats = null;
                return false;
            }

            while (frontier.Count > 0) {
                int currentCell = frontier.Dequeue();
                if (!flowInterfacesByCell.TryGetValue(currentCell, out List<FlowInterface> interfaces)) {
                    continue;
                }

                for (int index = 0; index < interfaces.Count; index++) {
                    FlowInterface flowInterface = interfaces[index];
                    int neighbourCell = flowInterface.OtherCell(currentCell);
                    if (!candidateCells.Contains(neighbourCell)) {
                        continue;
                    }

                    double connectionEnergy =
                        bestEnergyByCell[currentCell] +
                        (flowInterface.ResolveAngleDegrees(includeRheologyCost) *
                         flowInterface.ResolveAngleDegrees(includeRheologyCost));
                    double connectionPath =
                        bestPathByCell[currentCell] +
                        flowInterface.ResolveAngleDegrees(includeRheologyCost);
                    if (TryRecordBetterFlowPath(
                            neighbourCell,
                            connectionEnergy,
                            connectionPath,
                            bestEnergyByCell,
                            bestPathByCell)) {
                        frontier.Enqueue(neighbourCell);
                    }

                    candidateStats.AddInternalInterface(flowInterface);
                }
            }

            double fallbackEnergy = 0d;
            double fallbackPath = 0d;
            foreach (double energy in bestEnergyByCell.Values) {
                fallbackEnergy = Math.Max(fallbackEnergy, energy);
            }

            foreach (double path in bestPathByCell.Values) {
                fallbackPath = Math.Max(fallbackPath, path);
            }

            for (int index = 0; index < candidateUnit.CellIndices.Count; index++) {
                int cellIndex = candidateUnit.CellIndices[index];
                double accumulatedEnergy = bestEnergyByCell.TryGetValue(cellIndex, out double energy)
                    ? energy
                    : fallbackEnergy + (candidateUnit.InternalRmsErrorDegrees * candidateUnit.InternalRmsErrorDegrees);
                double accumulatedPath = bestPathByCell.TryGetValue(cellIndex, out double path)
                    ? path
                    : fallbackPath + candidateUnit.InternalMaxErrorDegrees;
                candidateStats.AddCell(cellIndex, accumulatedEnergy, accumulatedPath);
                candidateAccumulatedErrorDegrees = Math.Max(candidateAccumulatedErrorDegrees, accumulatedPath);
            }

            return true;
        }

        private static bool TryRecordBetterFlowPath(
            int cellIndex,
            double energy,
            double path,
            Dictionary<int, double> energyByCell,
            Dictionary<int, double> pathByCell) {
            if (!pathByCell.TryGetValue(cellIndex, out double existingPath) ||
                path < existingPath ||
                (Math.Abs(path - existingPath) < 1e-9d &&
                 energy < energyByCell[cellIndex])) {
                energyByCell[cellIndex] = Math.Max(0d, energy);
                pathByCell[cellIndex] = Math.Max(0d, path);
                return true;
            }

            return false;
        }

        private static FlowInterface ResolveFlowInterfaceForDiagnostic(
            IReadOnlyDictionary<int, List<FlowInterface>> flowInterfacesByCell,
            int firstCellIndex,
            int interfaceId,
            int secondCellIndex,
            double fallbackAngleDegrees) {
            if (flowInterfacesByCell != null &&
                flowInterfacesByCell.TryGetValue(firstCellIndex, out List<FlowInterface> interfaces)) {
                for (int index = 0; index < interfaces.Count; index++) {
                    FlowInterface flowInterface = interfaces[index];
                    if (flowInterface.InterfaceId == interfaceId) {
                        return flowInterface;
                    }
                }
            }

            return new FlowInterface(
                interfaceId,
                firstCellIndex,
                secondCellIndex,
                fallbackAngleDegrees,
                fallbackAngleDegrees * fallbackAngleDegrees,
                RheologyInterfaceCost.Unavailable(interfaceId),
                0d);
        }

        private static List<ClusterUnit> BuildClusterUnits(
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            RigidDomainSeedPlan rigidDomainSeedPlan) {
            List<ClusterUnit> units = new();
            HashSet<int> seededCells = new();
            if (rigidDomainSeedPlan?.Seeds != null) {
                for (int index = 0; index < rigidDomainSeedPlan.Seeds.Count; index++) {
                    RigidDomainSeed seed = rigidDomainSeedPlan.Seeds[index];
                    ClusterUnit unit = ClusterUnit.FromRigidSeed(units.Count, seed);
                    units.Add(unit);
                    for (int cellIndex = 0; cellIndex < seed.CellIndices.Count; cellIndex++) {
                        seededCells.Add(seed.CellIndices[cellIndex]);
                    }
                }
            }

            List<int> singletonCells = new(cellReadoutByIndex.Keys);
            singletonCells.Sort();
            for (int index = 0; index < singletonCells.Count; index++) {
                int cellIndex = singletonCells[index];
                if (seededCells.Contains(cellIndex)) {
                    continue;
                }

                units.Add(ClusterUnit.FromSingleton(units.Count, cellIndex));
            }

            units.Sort((first, second) => {
                int cellComparison = first.MinimumCellIndex.CompareTo(second.MinimumCellIndex);
                return cellComparison != 0
                    ? cellComparison
                    : first.Id.CompareTo(second.Id);
            });

            for (int index = 0; index < units.Count; index++) {
                units[index].Id = index;
            }

            return units;
        }

        private static Dictionary<int, int> BuildUnitIdByCell(IReadOnlyList<ClusterUnit> units) {
            Dictionary<int, int> lookup = new();
            for (int unitIndex = 0; unitIndex < units.Count; unitIndex++) {
                ClusterUnit unit = units[unitIndex];
                for (int cellIndex = 0; cellIndex < unit.CellIndices.Count; cellIndex++) {
                    lookup[unit.CellIndices[cellIndex]] = unit.Id;
                }
            }

            return lookup;
        }

        private static Dictionary<int, List<CandidateInterface>> BuildUnitCandidateNeighbourLookup(
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities,
            IReadOnlyDictionary<int, int> unitIdByCell) {
            Dictionary<int, List<CandidateInterface>> lookup = new();
            if (affinities == null) {
                return lookup;
            }

            for (int index = 0; index < affinities.Count; index++) {
                SupercontinentBreakupClusterAffinityDiagnostic affinity = affinities[index];
                if (affinity == null ||
                    !affinity.HasTransmittedMotionSamples ||
                    !affinity.FirstCellHasTransmittedDirection ||
                    !affinity.SecondCellHasTransmittedDirection ||
                    !cellReadoutByIndex.ContainsKey(affinity.FirstCellIndex) ||
                    !cellReadoutByIndex.ContainsKey(affinity.SecondCellIndex) ||
                    !unitIdByCell.TryGetValue(affinity.FirstCellIndex, out int firstUnitId) ||
                    !unitIdByCell.TryGetValue(affinity.SecondCellIndex, out int secondUnitId) ||
                    firstUnitId == secondUnitId) {
                    continue;
                }

                AddUnitNeighbour(
                    lookup,
                    firstUnitId,
                    secondUnitId,
                    affinity.FirstCellIndex,
                    affinity.SecondCellIndex,
                    affinity.InterfaceId);
                AddUnitNeighbour(
                    lookup,
                    secondUnitId,
                    firstUnitId,
                    affinity.SecondCellIndex,
                    affinity.FirstCellIndex,
                    affinity.InterfaceId);
            }

            return lookup;
        }

        private static void AddUnitNeighbour(
            Dictionary<int, List<CandidateInterface>> lookup,
            int unitId,
            int neighbourUnitId,
            int sourceCellIndex,
            int neighbourCellIndex,
            int interfaceId) {
            if (!lookup.TryGetValue(unitId, out List<CandidateInterface> neighbours)) {
                neighbours = new List<CandidateInterface>();
                lookup[unitId] = neighbours;
            }

            neighbours.Add(new CandidateInterface(
                unitId,
                neighbourUnitId,
                interfaceId,
                sourceCellIndex,
                neighbourCellIndex));
        }

        /// <summary>
        /// Builds contiguous clusters by repeatedly refitting a direction-only Euler pole. A candidate
        /// neighbor can join only when the cluster's expected direction field, normalize(Omega x centre),
        /// keeps every member within the surfaced residual limit. Optional rheology cost tightens the
        /// effective residual budget at the candidate neighboring-cell interface without changing the
        /// transmitted-motion solve.
        /// </summary>
        private static List<ProvisionalCluster> BuildEulerPoleResidualClusters(
            Dual dual,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities,
            RheologyInterfaceCostContext rheologyCostContext,
            double maximumResidualDegrees,
            double averageCellAreaKm2,
            List<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejectedHighResidualInterfaces,
            out int acceptedResidualInterfaceCount) {
            Dictionary<int, List<CandidateInterface>> candidateNeighbours =
                BuildCandidateNeighbourLookup(cellReadoutByIndex, affinities);
            List<int> orderedCells = new(cellReadoutByIndex.Keys);
            orderedCells.Sort();

            HashSet<int> assigned = new();
            List<ProvisionalCluster> clusters = new();
            acceptedResidualInterfaceCount = 0;
            for (int index = 0; index < orderedCells.Count; index++) {
                int seedCell = orderedCells[index];
                if (assigned.Contains(seedCell)) {
                    continue;
                }

                ProvisionalCluster cluster = GrowEulerPoleResidualCluster(
                    dual,
                    clusters.Count,
                    seedCell,
                    cellReadoutByIndex,
                    candidateNeighbours,
                    assigned,
                    rheologyCostContext,
                    maximumResidualDegrees,
                    averageCellAreaKm2,
                    rejectedHighResidualInterfaces,
                    ref acceptedResidualInterfaceCount);
                cluster.CellIndices.Sort();
                clusters.Add(cluster);
            }

            return clusters;
        }

        private static Dictionary<int, List<CandidateInterface>> BuildCandidateNeighbourLookup(
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            IReadOnlyList<SupercontinentBreakupClusterAffinityDiagnostic> affinities) {
            Dictionary<int, List<CandidateInterface>> lookup = new();
            if (affinities == null) {
                return lookup;
            }

            for (int index = 0; index < affinities.Count; index++) {
                SupercontinentBreakupClusterAffinityDiagnostic affinity = affinities[index];
                if (affinity == null ||
                    !affinity.HasTransmittedMotionSamples ||
                    !affinity.FirstCellHasTransmittedDirection ||
                    !affinity.SecondCellHasTransmittedDirection ||
                    !cellReadoutByIndex.ContainsKey(affinity.FirstCellIndex) ||
                    !cellReadoutByIndex.ContainsKey(affinity.SecondCellIndex)) {
                    continue;
                }

                AddNeighbour(lookup, affinity.FirstCellIndex, affinity.SecondCellIndex, affinity.InterfaceId);
                AddNeighbour(lookup, affinity.SecondCellIndex, affinity.FirstCellIndex, affinity.InterfaceId);
            }

            return lookup;
        }

        private static ProvisionalCluster GrowEulerPoleResidualCluster(
            Dual dual,
            int clusterId,
            int seedCell,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            IReadOnlyDictionary<int, List<CandidateInterface>> candidateNeighbours,
            HashSet<int> assigned,
            RheologyInterfaceCostContext rheologyCostContext,
            double maximumResidualDegrees,
            double averageCellAreaKm2,
            List<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> rejectedHighResidualInterfaces,
            ref int acceptedResidualInterfaceCount) {
            List<int> cells = new();
            Queue<int> frontier = new();
            HashSet<int> recordedRejectedInterfaces = new();
            assigned.Add(seedCell);
            frontier.Enqueue(seedCell);
            cells.Add(seedCell);
            EulerPoleFit currentFit = FitEulerPoleResidualModel(dual, cells, cellReadoutByIndex);

            while (frontier.Count > 0) {
                int currentCell = frontier.Dequeue();
                if (!candidateNeighbours.TryGetValue(currentCell, out List<CandidateInterface> neighbours)) {
                    continue;
                }

                neighbours.Sort((first, second) => first.NeighbourCellIndex.CompareTo(second.NeighbourCellIndex));
                for (int index = 0; index < neighbours.Count; index++) {
                    CandidateInterface candidate = neighbours[index];
                    int candidateCell = candidate.NeighbourCellIndex;
                    if (assigned.Contains(candidateCell)) {
                        continue;
                    }

                    cells.Add(candidateCell);
                    EulerPoleFit candidateFit = FitEulerPoleResidualModel(dual, cells, cellReadoutByIndex);
                    double rheologyPenaltyDegrees = ResolveRheologyPenaltyDegrees(
                        rheologyCostContext,
                        candidate.InterfaceId,
                        maximumResidualDegrees);
                    if (!candidateFit.IsValid ||
                        candidateFit.MaxResidualDegrees > maximumResidualDegrees ||
                        candidateFit.MaxResidualDegrees + rheologyPenaltyDegrees > maximumResidualDegrees) {
                        cells.RemoveAt(cells.Count - 1);
                        if (recordedRejectedInterfaces.Add(candidate.InterfaceId)) {
                            bool rejectedByRheologyCost =
                                candidateFit.IsValid &&
                                candidateFit.MaxResidualDegrees <= maximumResidualDegrees &&
                                rheologyPenaltyDegrees > 0d;
                            if (rejectedByRheologyCost) {
                                rheologyCostContext?.Rejected.Add(
                                    ResolveRheologyInterfaceCost(rheologyCostContext, candidate.InterfaceId));
                            }

                            rejectedHighResidualInterfaces?.Add(
                                BuildRejectedHighResidualInterfaceDiagnostic(
                                    clusterId,
                                    candidate,
                                    candidateFit,
                                    maximumResidualDegrees,
                                    rejectedByRheologyCost,
                                    ResolveRheologyInterfaceCost(rheologyCostContext, candidate.InterfaceId),
                                    rheologyPenaltyDegrees));
                        }

                        continue;
                    }

                    currentFit = candidateFit;
                    assigned.Add(candidateCell);
                    frontier.Enqueue(candidateCell);
                    acceptedResidualInterfaceCount++;
                    rheologyCostContext?.Accepted.Add(
                        ResolveRheologyInterfaceCost(rheologyCostContext, candidate.InterfaceId));
                }
            }

            return new ProvisionalCluster {
                Id = clusterId,
                CellIndices = cells,
                AreaKm2 = cells.Count * Math.Max(0d, averageCellAreaKm2),
                Fit = currentFit
            };
        }

        private static EulerPoleFit FitEulerPoleResidualModel(
            Dual dual,
            IReadOnlyList<int> memberCells,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex) {
            if (dual?.Cells == null || memberCells == null || memberCells.Count == 0) {
                return EulerPoleFit.Invalid;
            }

            double a00 = EulerPoleFitRegularizer;
            double a01 = 0d;
            double a02 = 0d;
            double a11 = EulerPoleFitRegularizer;
            double a12 = 0d;
            double a22 = EulerPoleFitRegularizer;
            Double3 b = Double3.zero;
            for (int index = 0; index < memberCells.Count; index++) {
                int cellIndex = memberCells[index];
                if (!cellReadoutByIndex.TryGetValue(
                        cellIndex,
                        out SupercontinentBreakupPerCellReadout readout) ||
                    readout.TransmittedMotionDirection.sqrMagnitude <= Double3.kEpsilon) {
                    return EulerPoleFit.Invalid;
                }

                Double3 anchor = ResolveCellAnchor(dual, cellIndex, readout);
                Double3 direction = Rotation.ProjectOntoTangent(readout.TransmittedMotionDirection, anchor);
                if (direction.sqrMagnitude <= Double3.kEpsilon) {
                    return EulerPoleFit.Invalid;
                }

                direction = direction.normalized;
                Double3 linePoint = Double3.Cross(anchor, direction);
                // Each cell says the angular-velocity vector should lie on a line parallel to the cell
                // centre. Accumulating I - centre*centre^T keeps only the part of Omega that controls
                // the local tangent direction; the tiny diagonal term above only resolves rank-deficient
                // one-cell or nearly collinear clusters and does not encode a geological preference.
                a00 += 1d - (anchor.x * anchor.x);
                a01 += -(anchor.x * anchor.y);
                a02 += -(anchor.x * anchor.z);
                a11 += 1d - (anchor.y * anchor.y);
                a12 += -(anchor.y * anchor.z);
                a22 += 1d - (anchor.z * anchor.z);
                b += linePoint;
            }

            if (!LinearAlgebra.Solve3x3Symmetric(
                    a00,
                    a01,
                    a02,
                    a11,
                    a12,
                    a22,
                    b.x,
                    b.y,
                    b.z,
                    out Double3 omega) ||
                omega.sqrMagnitude <= Double3.kEpsilon) {
                return EulerPoleFit.Invalid;
            }

            Double3 pole = omega.normalized;
            double residualSum = 0d;
            double maxResidual = 0d;
            for (int index = 0; index < memberCells.Count; index++) {
                int cellIndex = memberCells[index];
                SupercontinentBreakupPerCellReadout readout = cellReadoutByIndex[cellIndex];
                Double3 anchor = ResolveCellAnchor(dual, cellIndex, readout);
                Double3 actualDirection =
                    Rotation.ProjectOntoTangent(readout.TransmittedMotionDirection, anchor).normalized;
                Double3 expectedDirection = Double3.Cross(pole, anchor);
                expectedDirection = Rotation.ProjectOntoTangent(expectedDirection, anchor);
                if (expectedDirection.sqrMagnitude <= Double3.kEpsilon) {
                    return EulerPoleFit.Invalid;
                }

                double residual = Rotation.TangentAngleDegrees(
                    actualDirection,
                    anchor,
                    expectedDirection.normalized,
                    anchor);
                residualSum += residual;
                maxResidual = Math.Max(maxResidual, residual);
            }

            return new EulerPoleFit(
                true,
                pole,
                residualSum / memberCells.Count,
                maxResidual);
        }

        private static SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic
            BuildRejectedHighResidualInterfaceDiagnostic(
                int clusterId,
                CandidateInterface candidate,
                EulerPoleFit candidateFit,
                double maximumResidualDegrees,
                bool rejectedByRheologyCost,
                RheologyInterfaceCost rheologyCost,
                double rheologyPenaltyDegrees) {
            return new SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic {
                InterfaceId = candidate.InterfaceId,
                AttemptedClusterId = clusterId,
                FirstCellIndex = candidate.FirstCellIndex,
                SecondCellIndex = candidate.SecondCellIndex,
                HasFittedEulerPole = candidateFit.IsValid,
                FittedEulerPoleDirection = candidateFit.PoleDirection,
                MeanDirectionResidualDegrees = candidateFit.MeanResidualDegrees,
                MaxDirectionResidualDegrees = candidateFit.MaxResidualDegrees,
                RejectedByRheologyCost = rejectedByRheologyCost,
                RheologyInterfaceCost = rheologyCost.HasCost ? rheologyCost.Cost : 0d,
                RheologyPenaltyDegrees = rheologyPenaltyDegrees,
                DiagnosticStatus = candidateFit.IsValid
                    ? rejectedByRheologyCost
                        ? $"Neighboring interface rejected by rheology-aware interface cost: refitting cluster {clusterId} kept the direction residual at {candidateFit.MaxResidualDegrees:F1} degrees, but the interface cost {rheologyCost.Cost:F2} added {rheologyPenaltyDegrees:F1} degrees against the {maximumResidualDegrees:F1} degree limit. The cost changes cluster membership only, not the transmitted-motion solve."
                        : $"Neighboring interface rejected by direction metric because refitting cluster {clusterId} would raise the maximum Euler-pole direction residual to {candidateFit.MaxResidualDegrees:F1} degrees, above the {maximumResidualDegrees:F1} degree limit."
                    : $"Neighboring interface rejected because cluster {clusterId} plus the candidate cell could not produce a usable direction-only Euler-pole fit."
            };
        }

        private static SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic
            BuildRejectedFlowCoherenceInterfaceDiagnostic(
                int clusterId,
                FlowInterface flowInterface,
                FlowClusterStats candidateStats,
                double candidateAccumulatedErrorDegrees,
                double toleranceDegrees,
                bool rejectedByRheologyCost) {
            return new SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic {
                InterfaceId = flowInterface.InterfaceId,
                AttemptedClusterId = clusterId,
                FirstCellIndex = flowInterface.FirstCellIndex,
                SecondCellIndex = flowInterface.SecondCellIndex,
                HasFittedEulerPole = false,
                FittedEulerPoleDirection = Double3.zero,
                MeanDirectionResidualDegrees = candidateStats.RmsErrorDegrees,
                MaxDirectionResidualDegrees = candidateStats.MaxErrorDegrees,
                RejectedByRheologyCost = rejectedByRheologyCost,
                RheologyInterfaceCost = flowInterface.RheologyCost.HasCost ? flowInterface.RheologyCost.Cost : 0d,
                RheologyPenaltyDegrees = flowInterface.RheologyPenaltyDegrees,
                DiagnosticStatus =
                    rejectedByRheologyCost
                        ? $"Neighboring interface rejected by rheology-aware interface cost: the local direction change is {flowInterface.AngleDegrees:F1} degrees after both stored directions are transported into the interface midpoint tangent plane, and interface cost {flowInterface.RheologyCost.Cost:F2} adds {flowInterface.RheologyPenaltyDegrees:F1} degrees. The cost-inflated candidate accumulated flow-coherence error is {candidateAccumulatedErrorDegrees:F1} degrees and cluster RMS is {candidateStats.RmsErrorDegrees:F1} degrees; both must stay within the {toleranceDegrees:F1} degree tolerance."
                        : $"Neighboring interface rejected by direction metric because adding the candidate cell would leave cluster {clusterId}'s RMS spherical flow-coherence error at {candidateStats.RmsErrorDegrees:F1} degrees and the candidate's accumulated flow-coherence error at {candidateAccumulatedErrorDegrees:F1} degrees; both must stay within the {toleranceDegrees:F1} degree tolerance. The local interface direction change is {flowInterface.AngleDegrees:F1} degrees after both stored directions are transported into the interface midpoint tangent plane."
            };
        }

        private static Double3 ResolveCellAnchor(
            Dual dual,
            int cellIndex,
            SupercontinentBreakupPerCellReadout readout) {
            if (readout?.CellCentreDirection.sqrMagnitude > Double3.kEpsilon) {
                return readout.CellCentreDirection.normalized;
            }

            return cellIndex >= 0 && dual?.Cells != null && cellIndex < dual.Cells.Length
                ? dual.Cells[cellIndex].Centre.normalized
                : Double3.forward;
        }

        private static void AddNeighbour(
            Dictionary<int, List<CandidateInterface>> lookup,
            int cellIndex,
            int neighbourCellIndex,
            int interfaceId) {
            if (!lookup.TryGetValue(cellIndex, out List<CandidateInterface> neighbours)) {
                neighbours = new List<CandidateInterface>();
                lookup[cellIndex] = neighbours;
            }

            neighbours.Add(new CandidateInterface(cellIndex, neighbourCellIndex, interfaceId));
        }

        private static Dictionary<int, int> BuildProvisionalClusterByCell(
            IReadOnlyList<ProvisionalCluster> clusters,
            int cellCapacity) {
            Dictionary<int, int> lookup = new();
            for (int clusterIndex = 0; clusterIndex < clusters.Count; clusterIndex++) {
                ProvisionalCluster cluster = clusters[clusterIndex];
                for (int cellIndex = 0; cellIndex < cluster.CellIndices.Count; cellIndex++) {
                    int cell = cluster.CellIndices[cellIndex];
                    if (cell >= 0 && cell < cellCapacity) {
                        lookup[cell] = cluster.Id;
                    }
                }
            }

            return lookup;
        }

        private static Dictionary<int, List<ProvisionalCluster>> BuildFinalGroups(
            IReadOnlyList<ProvisionalCluster> provisionalClusters,
            DisjointSet provisionalSets) {
            Dictionary<int, List<ProvisionalCluster>> groups = new();
            for (int index = 0; index < provisionalClusters.Count; index++) {
                ProvisionalCluster cluster = provisionalClusters[index];
                int root = provisionalSets.Find(cluster.Id);
                if (!groups.TryGetValue(root, out List<ProvisionalCluster> group)) {
                    group = new List<ProvisionalCluster>();
                    groups[root] = group;
                }

                group.Add(cluster);
            }

            return groups;
        }

        private static Dictionary<int, int> BuildFinalClusterIdLookup(
            Dictionary<int, List<ProvisionalCluster>> finalGroups) {
            List<FinalGroupOrder> ordered = new();
            foreach (KeyValuePair<int, List<ProvisionalCluster>> pair in finalGroups) {
                int minimumCellIndex = int.MaxValue;
                for (int index = 0; index < pair.Value.Count; index++) {
                    if (pair.Value[index].CellIndices.Count > 0) {
                        minimumCellIndex = Math.Min(minimumCellIndex, pair.Value[index].CellIndices[0]);
                    }
                }

                ordered.Add(new FinalGroupOrder(pair.Key, minimumCellIndex));
            }

            ordered.Sort((first, second) => {
                int cellComparison = first.MinimumCellIndex.CompareTo(second.MinimumCellIndex);
                return cellComparison != 0
                    ? cellComparison
                    : first.RootId.CompareTo(second.RootId);
            });

            Dictionary<int, int> lookup = new();
            for (int index = 0; index < ordered.Count; index++) {
                lookup[ordered[index].RootId] = index;
            }

            return lookup;
        }

        private static Dictionary<int, int> BuildFinalClusterIdByCell(
            Dictionary<int, List<ProvisionalCluster>> finalGroups,
            IReadOnlyDictionary<int, int> finalClusterIdByRoot) {
            Dictionary<int, int> lookup = new();
            foreach (KeyValuePair<int, List<ProvisionalCluster>> pair in finalGroups) {
                int finalClusterId = finalClusterIdByRoot[pair.Key];
                for (int clusterIndex = 0; clusterIndex < pair.Value.Count; clusterIndex++) {
                    ProvisionalCluster cluster = pair.Value[clusterIndex];
                    for (int cellIndex = 0; cellIndex < cluster.CellIndices.Count; cellIndex++) {
                        lookup[cluster.CellIndices[cellIndex]] = finalClusterId;
                    }
                }
            }

            return lookup;
        }

        private static List<SupercontinentBreakupInternalClusterBoundaryDiagnostic> BuildInternalClusterBoundaries(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts,
            IReadOnlyDictionary<int, SupercontinentBreakupClusterAffinityDiagnostic> affinityByInterfaceId,
            IReadOnlyDictionary<int, int> finalClusterIdByCell) {
            List<SupercontinentBreakupInternalClusterBoundaryDiagnostic> boundaries = new();
            if (perInterfaceReadouts == null) {
                return boundaries;
            }

            for (int index = 0; index < perInterfaceReadouts.Count; index++) {
                SupercontinentBreakupPerInterfaceReadout readout = perInterfaceReadouts[index];
                if (readout == null ||
                    !finalClusterIdByCell.TryGetValue(readout.FirstCellIndex, out int firstClusterId) ||
                    !finalClusterIdByCell.TryGetValue(readout.SecondCellIndex, out int secondClusterId) ||
                    firstClusterId == secondClusterId) {
                    continue;
                }

                affinityByInterfaceId.TryGetValue(readout.InterfaceId, out SupercontinentBreakupClusterAffinityDiagnostic affinity);
                boundaries.Add(new SupercontinentBreakupInternalClusterBoundaryDiagnostic {
                    InterfaceId = readout.InterfaceId,
                    FirstClusterId = firstClusterId,
                    SecondClusterId = secondClusterId,
                    FirstCellIndex = readout.FirstCellIndex,
                    SecondCellIndex = readout.SecondCellIndex,
                    RelativeMotionMagnitudeCmPerYear = readout.RelativeMotionMagnitudeCmPerYear,
                    OpeningComponentCmPerYear = readout.OpeningComponentCmPerYear,
                    ClosingComponentCmPerYear = readout.ClosingComponentCmPerYear,
                    ShearComponentCmPerYear = readout.ShearComponentCmPerYear,
                    DominantTendency = readout.DominantTendency,
                    HasMaterialRetention = affinity?.HasMaterialRetention == true,
                    MaterialRetention = affinity?.MaterialRetention ?? 0d,
                    CohesionScore = affinity?.CohesionScore ?? 0.5d,
                    DiagnosticStatus = affinity != null
                        ? $"Internal cluster boundary derived from direction-only final membership. Interface diagnostic: {affinity.DiagnosticStatus}"
                        : "Internal cluster boundary derived from direction-only final membership; no affinity diagnostic was available for this interface."
                });
            }

            boundaries.Sort((first, second) => first.InterfaceId.CompareTo(second.InterfaceId));
            return boundaries;
        }

        private static Dictionary<int, int> CountInternalBoundariesByCluster(
            IReadOnlyList<SupercontinentBreakupInternalClusterBoundaryDiagnostic> internalBoundaries) {
            Dictionary<int, int> counts = new();
            for (int index = 0; index < internalBoundaries.Count; index++) {
                Increment(counts, internalBoundaries[index].FirstClusterId);
                Increment(counts, internalBoundaries[index].SecondClusterId);
            }

            return counts;
        }

        private static List<SupercontinentBreakupClusterMembership> BuildMemberships(
            Dual dual,
            Dictionary<int, List<ProvisionalCluster>> finalGroups,
            IReadOnlyDictionary<int, int> finalClusterIdByRoot,
            IReadOnlyDictionary<int, int> internalBoundaryCountByCluster,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex,
            QueryContext planetQuery,
            bool hasPlanetMaterialData) {
            List<SupercontinentBreakupClusterMembership> memberships = new();
            foreach (KeyValuePair<int, List<ProvisionalCluster>> pair in finalGroups) {
                int finalClusterId = finalClusterIdByRoot[pair.Key];
                List<int> cells = new();
                List<int> sourceIds = new();
                double areaKm2 = 0d;

                for (int index = 0; index < pair.Value.Count; index++) {
                    ProvisionalCluster cluster = pair.Value[index];
                    sourceIds.Add(cluster.Id);
                    cells.AddRange(cluster.CellIndices);
                    areaKm2 += cluster.AreaKm2;
                }

                cells.Sort();
                sourceIds.Sort();
                ClusterMotionSummary motionSummary = ResolveClusterMotionSummary(dual, cells, cellReadoutByIndex);
                EulerPoleFit fit = ResolveMergedFit(pair.Value);
                FlowClusterStats flowStats = ResolveMergedFlowStats(pair.Value);
                ClusterMaterialMix materialMix =
                    ResolveMaterialMix(cells, planetQuery, hasPlanetMaterialData);
                memberships.Add(new SupercontinentBreakupClusterMembership {
                    ClusterId = finalClusterId,
                    CellIndices = cells,
                    SourceProvisionalClusterIds = sourceIds,
                    IsMicroCluster = false,
                    WasMergedMicroCluster = false,
                    AreaKm2 = areaKm2,
                    MeanTransmittedSpeedCmPerYear = motionSummary.MeanSpeedCmPerYear,
                    PeakTransmittedSpeedCmPerYear = motionSummary.PeakSpeedCmPerYear,
                    RepresentativeMotionCmPerYear = motionSummary.RepresentativeMotionCmPerYear,
                    RepresentativeMotionDirection = fit.IsValid
                        ? ResolveRepresentativeDirectionFromFit(dual, cells, fit)
                        : ResolveRepresentativeFlowDirection(dual, cells, cellReadoutByIndex),
                    HasFittedEulerPole = fit.IsValid,
                    FittedEulerPoleDirection = fit.PoleDirection,
                    MeanDirectionResidualDegrees = fit.MeanResidualDegrees,
                    MaxDirectionResidualDegrees = fit.MaxResidualDegrees,
                    RmsSphericalFlowCoherenceErrorDegrees = flowStats.RmsErrorDegrees,
                    MaxSphericalFlowCoherenceErrorDegrees = flowStats.MaxErrorDegrees,
                    SphericalFlowComparableInterfaceCount = flowStats.ComparableInterfaceCount,
                    SphericalFlowAcceptedInterfaceCount = flowStats.ComparableInterfaceCount,
                    OceanicCellCount = materialMix.OceanicCellCount,
                    ContinentalCellCount = materialMix.ContinentalCellCount,
                    CratonCellCount = materialMix.CratonCellCount,
                    OrogenCellCount = materialMix.OrogenCellCount,
                    MaterialUnknownCellCount = materialMix.MaterialUnknownCellCount,
                    DiagnosticStatus = BuildMembershipDiagnostic(
                        internalBoundaryCountByCluster.TryGetValue(finalClusterId, out int boundaryCount)
                            ? boundaryCount
                            : 0)
                });
            }

            memberships.Sort((first, second) => first.ClusterId.CompareTo(second.ClusterId));
            return memberships;
        }

        private static EulerPoleFit ResolveMergedFit(IReadOnlyList<ProvisionalCluster> clusters) {
            if (clusters == null || clusters.Count == 0) {
                return EulerPoleFit.Invalid;
            }

            // The current residual path does not merge provisional clusters, but the final-group shape is
            // retained for compatibility with older result plumbing. If a future cleanup step merges
            // clusters, it must refit the merged cells rather than averaging these pole diagnostics.
            return clusters.Count == 1
                ? clusters[0].Fit
                : EulerPoleFit.Invalid;
        }

        private static FlowClusterStats ResolveMergedFlowStats(IReadOnlyList<ProvisionalCluster> clusters) {
            if (clusters == null || clusters.Count == 0) {
                return FlowClusterStats.Empty;
            }

            FlowClusterStats stats = FlowClusterStats.Empty;
            for (int index = 0; index < clusters.Count; index++) {
                stats = stats.Merge(clusters[index].FlowStats);
            }

            return stats;
        }

        private static Double3 ResolveRepresentativeDirectionFromFit(
            Dual dual,
            IReadOnlyList<int> cells,
            EulerPoleFit fit) {
            if (!fit.IsValid || dual?.Cells == null || cells == null || cells.Count == 0) {
                return Double3.zero;
            }

            Double3 anchorSum = Double3.zero;
            int fallbackCell = -1;
            for (int index = 0; index < cells.Count; index++) {
                int cellIndex = cells[index];
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                anchorSum += dual.Cells[cellIndex].Centre.normalized;
                if (fallbackCell < 0) {
                    fallbackCell = cellIndex;
                }
            }

            if (fallbackCell < 0) {
                return Double3.zero;
            }

            Double3 anchor = anchorSum.sqrMagnitude > Double3.kEpsilon
                ? anchorSum.normalized
                : dual.Cells[fallbackCell].Centre.normalized;
            Double3 expectedDirection = Double3.Cross(fit.PoleDirection, anchor);
            expectedDirection = Rotation.ProjectOntoTangent(expectedDirection, anchor);
            return expectedDirection.sqrMagnitude > Double3.kEpsilon
                ? expectedDirection.normalized
                : Double3.zero;
        }

        /// <summary>
        /// Spherical Flow Coherence has no fitted global axis, so its cluster arrow uses the mean stored
        /// direction after transporting member directions into the representative anchor tangent plane.
        /// This keeps the arrow a direction-field readout instead of pretending the smooth patch is a
        /// rigid Euler-pole region.
        /// </summary>
        private static Double3 ResolveRepresentativeFlowDirection(
            Dual dual,
            IReadOnlyList<int> cells,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex) {
            if (cells == null || cells.Count == 0 || dual?.Cells == null) {
                return Double3.zero;
            }

            Double3 anchorSum = Double3.zero;
            int fallbackCell = -1;
            for (int index = 0; index < cells.Count; index++) {
                int cellIndex = cells[index];
                if (cellIndex < 0 || cellIndex >= dual.Cells.Length) {
                    continue;
                }

                anchorSum += dual.Cells[cellIndex].Centre.normalized;
                if (fallbackCell < 0) {
                    fallbackCell = cellIndex;
                }
            }

            if (fallbackCell < 0) {
                return Double3.zero;
            }

            Double3 anchor = anchorSum.sqrMagnitude > Double3.kEpsilon
                ? anchorSum.normalized
                : dual.Cells[fallbackCell].Centre.normalized;
            Double3 transportedDirectionSum = Double3.zero;
            int sampledDirections = 0;
            for (int index = 0; index < cells.Count; index++) {
                int cellIndex = cells[index];
                if (!cellReadoutByIndex.TryGetValue(cellIndex, out SupercontinentBreakupPerCellReadout readout) ||
                    readout.TransmittedMotionDirection.sqrMagnitude <= Double3.kEpsilon) {
                    continue;
                }

                Double3 cellAnchor = ResolveCellAnchor(dual, cellIndex, readout);
                Double3 transportedDirection = Rotation.TransportTangentVector(
                    readout.TransmittedMotionDirection,
                    cellAnchor,
                    anchor);
                transportedDirection = Rotation.ProjectOntoTangent(transportedDirection, anchor);
                if (transportedDirection.sqrMagnitude <= Double3.kEpsilon) {
                    continue;
                }

                transportedDirectionSum += transportedDirection.normalized;
                sampledDirections++;
            }

            Double3 representativeDirection = sampledDirections > 0
                ? Rotation.ProjectOntoTangent(transportedDirectionSum / sampledDirections, anchor)
                : Double3.zero;
            return representativeDirection.sqrMagnitude > Double3.kEpsilon
                ? representativeDirection.normalized
                : Double3.zero;
        }

        /// <summary>
        /// Computes speed diagnostics by transporting each cell's local tangent motion into a single
        /// cluster-centre tangent frame before averaging. Direction display comes from the fitted
        /// Euler-pole model, so this legacy motion summary is magnitude context only.
        /// </summary>
        private static ClusterMotionSummary ResolveClusterMotionSummary(
            Dual dual,
            IReadOnlyList<int> cells,
            IReadOnlyDictionary<int, SupercontinentBreakupPerCellReadout> cellReadoutByIndex) {
            if (cells.Count == 0 || dual?.Cells == null) {
                return new ClusterMotionSummary();
            }

            Double3 anchorSum = Double3.zero;
            for (int index = 0; index < cells.Count; index++) {
                anchorSum += dual.Cells[cells[index]].Centre.normalized;
            }

            Double3 clusterAnchor = anchorSum.sqrMagnitude > Double3.kEpsilon
                ? anchorSum.normalized
                : dual.Cells[cells[0]].Centre.normalized;
            Double3 transportedMotionSum = Double3.zero;
            double totalSpeed = 0d;
            double peakSpeed = 0d;
            int sampledCells = 0;
            for (int index = 0; index < cells.Count; index++) {
                int cellIndex = cells[index];
                if (!cellReadoutByIndex.TryGetValue(cellIndex, out SupercontinentBreakupPerCellReadout readout)) {
                    continue;
                }

                Double3 cellAnchor = readout.CellCentreDirection.sqrMagnitude > Double3.kEpsilon
                    ? readout.CellCentreDirection.normalized
                    : dual.Cells[cellIndex].Centre.normalized;
                Double3 transportedMotion = Rotation.TransportTangentVector(
                    readout.TransmittedMotionCmPerYear,
                    cellAnchor,
                    clusterAnchor);
                double cellMotionSpeedCmPerYear = readout.TransmittedMotionCmPerYear.magnitude;
                transportedMotionSum += Rotation.ProjectOntoTangent(transportedMotion, clusterAnchor);
                totalSpeed += Math.Max(0d, cellMotionSpeedCmPerYear);
                peakSpeed = Math.Max(peakSpeed, Math.Max(0d, cellMotionSpeedCmPerYear));
                sampledCells++;
            }

            Double3 meanMotion = sampledCells > 0
                ? Rotation.ProjectOntoTangent(transportedMotionSum / sampledCells, clusterAnchor)
                : Double3.zero;
            return new ClusterMotionSummary {
                MeanSpeedCmPerYear = sampledCells > 0 ? totalSpeed / sampledCells : 0d,
                PeakSpeedCmPerYear = peakSpeed,
                RepresentativeMotionCmPerYear = meanMotion
            };
        }

        private static ClusterMaterialMix ResolveMaterialMix(
            IReadOnlyList<int> cells,
            QueryContext planetQuery,
            bool hasPlanetMaterialData) {
            ClusterMaterialMix mix = new();
            for (int index = 0; index < cells.Count; index++) {
                if (!hasPlanetMaterialData || planetQuery == null) {
                    mix.MaterialUnknownCellCount++;
                    continue;
                }

                MaterialData material = planetQuery.GetCellData(cells[index]);
                if (!Enum.IsDefined(typeof(CrustalBasementType), material.CrustalBasement)) {
                    mix.MaterialUnknownCellCount++;
                    continue;
                }

                if (material.CrustalBasement == CrustalBasementType.Oceanic) {
                    mix.OceanicCellCount++;
                    continue;
                }

                mix.ContinentalCellCount++;
                if (!Enum.IsDefined(typeof(ContinentalKind), material.ContinentalKind)) {
                    continue;
                }

                if (material.ContinentalKind == ContinentalKind.Craton) {
                    mix.CratonCellCount++;
                } else if (material.ContinentalKind == ContinentalKind.Orogen) {
                    mix.OrogenCellCount++;
                }
            }

            return mix;
        }

        private static List<SupercontinentBreakupClusterSummary> BuildSummaries(
            IReadOnlyList<SupercontinentBreakupClusterMembership> memberships,
            IReadOnlyDictionary<int, int> internalBoundaryCountByCluster) {
            List<SupercontinentBreakupClusterSummary> summaries = new();
            for (int index = 0; index < memberships.Count; index++) {
                SupercontinentBreakupClusterMembership membership = memberships[index];
                summaries.Add(new SupercontinentBreakupClusterSummary {
                    ClusterId = membership.ClusterId,
                    CellCount = membership.CellIndices.Count,
                    AreaKm2 = membership.AreaKm2,
                    IsMicroCluster = membership.IsMicroCluster,
                    WasMergedMicroCluster = membership.WasMergedMicroCluster,
                    MeanTransmittedSpeedCmPerYear = membership.MeanTransmittedSpeedCmPerYear,
                    PeakTransmittedSpeedCmPerYear = membership.PeakTransmittedSpeedCmPerYear,
                    HasFittedEulerPole = membership.HasFittedEulerPole,
                    FittedEulerPoleDirection = membership.FittedEulerPoleDirection,
                    MeanDirectionResidualDegrees = membership.MeanDirectionResidualDegrees,
                    MaxDirectionResidualDegrees = membership.MaxDirectionResidualDegrees,
                    RmsSphericalFlowCoherenceErrorDegrees =
                        membership.RmsSphericalFlowCoherenceErrorDegrees,
                    MaxSphericalFlowCoherenceErrorDegrees =
                        membership.MaxSphericalFlowCoherenceErrorDegrees,
                    SphericalFlowComparableInterfaceCount =
                        membership.SphericalFlowComparableInterfaceCount,
                    SphericalFlowAcceptedInterfaceCount =
                        membership.SphericalFlowAcceptedInterfaceCount,
                    InternalClusterBoundaryCount =
                        internalBoundaryCountByCluster.TryGetValue(membership.ClusterId, out int boundaryCount)
                            ? boundaryCount
                            : 0,
                    OceanicCellCount = membership.OceanicCellCount,
                    ContinentalCellCount = membership.ContinentalCellCount,
                    CratonCellCount = membership.CratonCellCount,
                    OrogenCellCount = membership.OrogenCellCount,
                    MaterialUnknownCellCount = membership.MaterialUnknownCellCount,
                    DiagnosticStatus = membership.DiagnosticStatus
                });
            }

            return summaries;
        }

        private static string BuildMembershipDiagnostic(
            int internalBoundaryCount) {
            return $"Final cluster was derived from contiguous transmitted-motion directions explained by one fitted Euler pole. Representative direction follows Omega x anchor and should be read as a direction-only diagnostic, not a speed or magnitude readout. Internal cluster boundary count: {internalBoundaryCount}.";
        }

        private static double ResolveMinimumClusterAreaKm2(
            SupercontinentBreakupAnalysisSettings settings) {
            double minimumArea = settings?.MinimumClusterAreaKm2 ??
                SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterAreaKm2;
            return double.IsNaN(minimumArea) || double.IsInfinity(minimumArea)
                ? SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterAreaKm2
                : Math.Max(0d, minimumArea);
        }

        private static double ResolveMinimumClusterTransmittedSpeedCmPerYear(
            SupercontinentBreakupAnalysisSettings settings) {
            double threshold = settings?.MinimumClusterTransmittedSpeedCmPerYear ??
                SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterTransmittedSpeedCmPerYear;
            return double.IsNaN(threshold) || double.IsInfinity(threshold)
                ? SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterTransmittedSpeedCmPerYear
                : Math.Max(0d, threshold);
        }

        private static void Increment(Dictionary<int, int> counts, int clusterId) {
            if (clusterId < 0) {
                return;
            }

            counts.TryGetValue(clusterId, out int count);
            counts[clusterId] = count + 1;
        }

        private static void ResolveGlobalSphericalFlowStats(
            IReadOnlyList<SupercontinentBreakupClusterMembership> memberships,
            out double rmsErrorDegrees,
            out double maxErrorDegrees,
            out int comparableInterfaceCount,
            out int acceptedInterfaceCount) {
            double sumEnergy = 0d;
            maxErrorDegrees = 0d;
            comparableInterfaceCount = 0;
            acceptedInterfaceCount = 0;
            if (memberships != null) {
                for (int index = 0; index < memberships.Count; index++) {
                    SupercontinentBreakupClusterMembership membership = memberships[index];
                    if (membership == null ||
                        membership.SphericalFlowComparableInterfaceCount <= 0) {
                        continue;
                    }

                    double rms = Math.Max(0d, membership.RmsSphericalFlowCoherenceErrorDegrees);
                    int cellCount = membership.CellIndices?.Count ?? 0;
                    sumEnergy += rms * rms * Math.Max(0, cellCount);
                    comparableInterfaceCount += membership.SphericalFlowComparableInterfaceCount;
                    acceptedInterfaceCount += membership.SphericalFlowAcceptedInterfaceCount;
                    maxErrorDegrees = Math.Max(
                        maxErrorDegrees,
                        Math.Max(0d, membership.MaxSphericalFlowCoherenceErrorDegrees));
                }
            }

            int memberCellCount = 0;
            if (memberships != null) {
                for (int index = 0; index < memberships.Count; index++) {
                    memberCellCount += memberships[index]?.CellIndices?.Count ?? 0;
                }
            }

            rmsErrorDegrees = memberCellCount > 0
                ? Math.Sqrt(sumEnergy / memberCellCount)
                : 0d;
        }

        private sealed class ProvisionalCluster {
            public int Id { get; set; }

            public List<int> CellIndices { get; set; } = new();

            public double AreaKm2 { get; set; }

            public EulerPoleFit Fit { get; set; } = EulerPoleFit.Invalid;

            public FlowClusterStats FlowStats { get; set; } = FlowClusterStats.Empty;
        }

        private sealed class RheologyInterfaceCostContext {
            public static RheologyInterfaceCostContext Disabled { get; } = new(false);

            public RheologyInterfaceCostContext(bool enabled) {
                Enabled = enabled;
            }

            public bool Enabled { get; }

            public Dictionary<int, RheologyInterfaceCost> CostByInterfaceId { get; } = new();

            public RheologyInterfaceCostAccumulator Accepted { get; } = new();

            public RheologyInterfaceCostAccumulator Rejected { get; } = new();
        }

        private sealed class RheologyInterfaceCostAccumulator {
            private double _costSum;

            public int Count { get; private set; }

            public double MaxCost { get; private set; }

            public double MeanCost => Count > 0 ? _costSum / Count : 0d;

            public void Add(RheologyInterfaceCost cost) {
                if (!cost.HasCost) {
                    return;
                }

                Count++;
                _costSum += cost.Cost;
                MaxCost = Math.Max(MaxCost, cost.Cost);
            }
        }

        private readonly struct RheologyInterfaceCost {
            public RheologyInterfaceCost(
                int interfaceId,
                double cost,
                double materialRetention,
                string diagnosticStatus) {
                InterfaceId = interfaceId;
                Cost = Math.Clamp(cost, 0d, 1d);
                MaterialRetention = Math.Clamp(materialRetention, 0d, 1d);
                DiagnosticStatus = diagnosticStatus;
                HasCost = true;
            }

            private RheologyInterfaceCost(
                int interfaceId,
                bool hasCost,
                double cost,
                double materialRetention,
                string diagnosticStatus) {
                InterfaceId = interfaceId;
                HasCost = hasCost;
                Cost = Math.Clamp(cost, 0d, 1d);
                MaterialRetention = Math.Clamp(materialRetention, 0d, 1d);
                DiagnosticStatus = diagnosticStatus;
            }

            public int InterfaceId { get; }

            public bool HasCost { get; }

            public double Cost { get; }

            public double MaterialRetention { get; }

            public string DiagnosticStatus { get; }

            public static RheologyInterfaceCost Unavailable(int interfaceId) {
                return new RheologyInterfaceCost(
                    interfaceId,
                    false,
                    0d,
                    1d,
                    "No usable Level 3 rheology cost was available for this neighboring-cell interface.");
            }
        }

        private readonly struct FlowInterface {
            public FlowInterface(
                int interfaceId,
                int firstCellIndex,
                int secondCellIndex,
                double angleDegrees,
                double energyDegreesSquared,
                RheologyInterfaceCost rheologyCost,
                double rheologyPenaltyDegrees) {
                InterfaceId = interfaceId;
                FirstCellIndex = firstCellIndex;
                SecondCellIndex = secondCellIndex;
                AngleDegrees = Math.Max(0d, angleDegrees);
                EnergyDegreesSquared = Math.Max(0d, energyDegreesSquared);
                RheologyCost = rheologyCost;
                RheologyPenaltyDegrees = Math.Max(0d, rheologyPenaltyDegrees);
            }

            public int InterfaceId { get; }

            public int FirstCellIndex { get; }

            public int SecondCellIndex { get; }

            public double AngleDegrees { get; }

            public double EnergyDegreesSquared { get; }

            public RheologyInterfaceCost RheologyCost { get; }

            public double RheologyPenaltyDegrees { get; }

            public double ResolveAngleDegrees(bool includeRheologyCost) {
                return includeRheologyCost
                    ? AngleDegrees + RheologyPenaltyDegrees
                    : AngleDegrees;
            }

            public int OtherCell(int cellIndex) {
                if (cellIndex == FirstCellIndex) {
                    return SecondCellIndex;
                }

                return cellIndex == SecondCellIndex ? FirstCellIndex : -1;
            }
        }

        private sealed class FlowClusterStats {
            public static FlowClusterStats Empty => new();

            public static FlowClusterStats CreateSeed(int seedCellIndex) {
                FlowClusterStats stats = new();
                stats._cellEnergyByIndex[seedCellIndex] = 0d;
                stats._cellPathAngleByIndex[seedCellIndex] = 0d;
                return stats;
            }

            private readonly HashSet<int> _interfaceIds = new();
            private readonly Dictionary<int, double> _cellEnergyByIndex = new();
            private readonly Dictionary<int, double> _cellPathAngleByIndex = new();

            public double SumAccumulatedEnergyDegreesSquared { get; private set; }

            public double MaxErrorDegrees { get; private set; }

            public int ComparableInterfaceCount => _interfaceIds.Count;

            public int MemberCellCount => _cellEnergyByIndex.Count;

            public double RmsErrorDegrees =>
                MemberCellCount > 0
                    ? Math.Sqrt(SumAccumulatedEnergyDegreesSquared / MemberCellCount)
                    : 0d;

            public bool ContainsInterface(int interfaceId) {
                return _interfaceIds.Contains(interfaceId);
            }

            public double GetAccumulatedEnergy(int cellIndex) {
                return _cellEnergyByIndex.TryGetValue(cellIndex, out double energy)
                    ? energy
                    : double.PositiveInfinity;
            }

            public double GetAccumulatedPathAngleDegrees(int cellIndex) {
                return _cellPathAngleByIndex.TryGetValue(cellIndex, out double pathAngleDegrees)
                    ? pathAngleDegrees
                    : double.PositiveInfinity;
            }

            public void AddInternalInterface(FlowInterface flowInterface) {
                _interfaceIds.Add(flowInterface.InterfaceId);
            }

            public void AddCell(
                int cellIndex,
                double accumulatedEnergyDegreesSquared,
                double accumulatedPathAngleDegrees) {
                if (_cellEnergyByIndex.ContainsKey(cellIndex)) {
                    return;
                }

                double safeEnergy = Math.Max(0d, accumulatedEnergyDegreesSquared);
                double safePathAngle = Math.Max(0d, accumulatedPathAngleDegrees);
                _cellEnergyByIndex[cellIndex] = safeEnergy;
                _cellPathAngleByIndex[cellIndex] = safePathAngle;
                SumAccumulatedEnergyDegreesSquared += safeEnergy;
                MaxErrorDegrees = Math.Max(MaxErrorDegrees, safePathAngle);
            }

            public FlowClusterStats Clone() {
                FlowClusterStats clone = new() {
                    SumAccumulatedEnergyDegreesSquared = SumAccumulatedEnergyDegreesSquared,
                    MaxErrorDegrees = MaxErrorDegrees
                };
                foreach (int interfaceId in _interfaceIds) {
                    clone._interfaceIds.Add(interfaceId);
                }

                foreach (KeyValuePair<int, double> pair in _cellEnergyByIndex) {
                    clone._cellEnergyByIndex[pair.Key] = pair.Value;
                }

                foreach (KeyValuePair<int, double> pair in _cellPathAngleByIndex) {
                    clone._cellPathAngleByIndex[pair.Key] = pair.Value;
                }

                return clone;
            }

            public FlowClusterStats Merge(FlowClusterStats other) {
                FlowClusterStats merged = Clone();
                if (other == null) {
                    return merged;
                }

                foreach (int interfaceId in other._interfaceIds) {
                    merged._interfaceIds.Add(interfaceId);
                }

                foreach (KeyValuePair<int, double> pair in other._cellEnergyByIndex) {
                    if (merged._cellEnergyByIndex.ContainsKey(pair.Key)) {
                        continue;
                    }

                    merged._cellEnergyByIndex[pair.Key] = pair.Value;
                    if (other._cellPathAngleByIndex.TryGetValue(pair.Key, out double pathAngleDegrees)) {
                        merged._cellPathAngleByIndex[pair.Key] = pathAngleDegrees;
                    }

                    merged.SumAccumulatedEnergyDegreesSquared += pair.Value;
                }

                merged.MaxErrorDegrees = Math.Max(merged.MaxErrorDegrees, other.MaxErrorDegrees);
                return merged;
            }
        }

        private readonly struct CandidateInterface {
            public CandidateInterface(int sourceCellIndex, int neighbourCellIndex, int interfaceId) {
                SourceCellIndex = sourceCellIndex;
                NeighbourCellIndex = neighbourCellIndex;
                InterfaceId = interfaceId;
                FirstCellIndex = sourceCellIndex;
                SecondCellIndex = neighbourCellIndex;
            }

            public CandidateInterface(
                int sourceCellIndex,
                int neighbourCellIndex,
                int interfaceId,
                int firstCellIndex,
                int secondCellIndex) {
                SourceCellIndex = sourceCellIndex;
                NeighbourCellIndex = neighbourCellIndex;
                InterfaceId = interfaceId;
                FirstCellIndex = firstCellIndex;
                SecondCellIndex = secondCellIndex;
            }

            public int SourceCellIndex { get; }

            public int NeighbourCellIndex { get; }

            public int InterfaceId { get; }

            public int FirstCellIndex { get; }

            public int SecondCellIndex { get; }
        }

        private readonly struct EulerPoleFit {
            public static readonly EulerPoleFit Invalid = new(
                false,
                Double3.zero,
                0d,
                double.PositiveInfinity);

            public EulerPoleFit(
                bool isValid,
                Double3 poleDirection,
                double meanResidualDegrees,
                double maxResidualDegrees) {
                IsValid = isValid;
                PoleDirection = poleDirection.sqrMagnitude > Double3.kEpsilon
                    ? poleDirection.normalized
                    : Double3.zero;
                MeanResidualDegrees = isValid ? Math.Max(0d, meanResidualDegrees) : 0d;
                MaxResidualDegrees = isValid ? Math.Max(0d, maxResidualDegrees) : double.PositiveInfinity;
            }

            public bool IsValid { get; }

            public Double3 PoleDirection { get; }

            public double MeanResidualDegrees { get; }

            public double MaxResidualDegrees { get; }
        }

        private readonly struct FinalGroupOrder {
            public FinalGroupOrder(int rootId, int minimumCellIndex) {
                RootId = rootId;
                MinimumCellIndex = minimumCellIndex;
            }

            public int RootId { get; }

            public int MinimumCellIndex { get; }
        }

        private sealed class ClusterMotionSummary {
            public double MeanSpeedCmPerYear { get; set; }

            public double PeakSpeedCmPerYear { get; set; }

            public Double3 RepresentativeMotionCmPerYear { get; set; } = Double3.zero;
        }

        private sealed class ClusterMaterialMix {
            public int OceanicCellCount { get; set; }

            public int ContinentalCellCount { get; set; }

            public int CratonCellCount { get; set; }

            public int OrogenCellCount { get; set; }

            public int MaterialUnknownCellCount { get; set; }
        }

        private sealed class RigidDomainSeedPlan {
            public static RigidDomainSeedPlan Disabled { get; } = new(
                false,
                0,
                0,
                0,
                new List<RigidDomainSeed>(),
                new List<SupercontinentBreakupRigidDomainSeedDiagnostic>(),
                "Rigid-domain preclustering is disabled.");

            public RigidDomainSeedPlan(
                bool enabled,
                int candidateCellCount,
                int excludedMissingTransmittedSampleCellCount,
                int excludedDirectionlessTransmittedSampleCellCount,
                List<RigidDomainSeed> seeds,
                List<SupercontinentBreakupRigidDomainSeedDiagnostic> diagnostics,
                string diagnosticStatus) {
                Enabled = enabled;
                CandidateCellCount = Math.Max(0, candidateCellCount);
                ExcludedMissingTransmittedSampleCellCount =
                    Math.Max(0, excludedMissingTransmittedSampleCellCount);
                ExcludedDirectionlessTransmittedSampleCellCount =
                    Math.Max(0, excludedDirectionlessTransmittedSampleCellCount);
                Seeds = seeds ?? new List<RigidDomainSeed>();
                Diagnostics = diagnostics ?? new List<SupercontinentBreakupRigidDomainSeedDiagnostic>();
                DiagnosticStatus = diagnosticStatus;
            }

            public bool Enabled { get; }

            public int CandidateCellCount { get; }

            public int ExcludedMissingTransmittedSampleCellCount { get; }

            public int ExcludedDirectionlessTransmittedSampleCellCount { get; }

            public List<RigidDomainSeed> Seeds { get; }

            public List<SupercontinentBreakupRigidDomainSeedDiagnostic> Diagnostics { get; }

            public string DiagnosticStatus { get; }

            public static RigidDomainSeedPlan EnabledEmpty(string diagnosticStatus) {
                return new RigidDomainSeedPlan(
                    true,
                    0,
                    0,
                    0,
                    new List<RigidDomainSeed>(),
                    new List<SupercontinentBreakupRigidDomainSeedDiagnostic>(),
                    diagnosticStatus);
            }
        }

        private sealed class RigidDomainSeed {
            public RigidDomainSeed(
                int id,
                List<int> cellIndices,
                Double3 representativeAnchor,
                Double3 representativeDirection,
                double internalRmsErrorDegrees,
                double internalMaxErrorDegrees) {
                Id = id;
                CellIndices = cellIndices ?? new List<int>();
                RepresentativeAnchor = representativeAnchor.sqrMagnitude > Double3.kEpsilon
                    ? representativeAnchor.normalized
                    : Double3.forward;
                RepresentativeDirection = representativeDirection.sqrMagnitude > Double3.kEpsilon
                    ? representativeDirection.normalized
                    : Double3.zero;
                InternalRmsErrorDegrees = Math.Max(0d, internalRmsErrorDegrees);
                InternalMaxErrorDegrees = Math.Max(0d, internalMaxErrorDegrees);
            }

            public int Id { get; }

            public List<int> CellIndices { get; }

            public Double3 RepresentativeAnchor { get; }

            public Double3 RepresentativeDirection { get; }

            public double InternalRmsErrorDegrees { get; }

            public double InternalMaxErrorDegrees { get; }
        }

        private readonly struct RigidDomainDirectionStats {
            public static RigidDomainDirectionStats Empty { get; } = new(
                Double3.forward,
                Double3.zero,
                0d,
                0d);

            public RigidDomainDirectionStats(
                Double3 anchor,
                Double3 representativeDirection,
                double rmsErrorDegrees,
                double maxErrorDegrees) {
                Anchor = anchor.sqrMagnitude > Double3.kEpsilon ? anchor.normalized : Double3.forward;
                RepresentativeDirection = representativeDirection.sqrMagnitude > Double3.kEpsilon
                    ? representativeDirection.normalized
                    : Double3.zero;
                RmsErrorDegrees = Math.Max(0d, rmsErrorDegrees);
                MaxErrorDegrees = Math.Max(0d, maxErrorDegrees);
            }

            public Double3 Anchor { get; }

            public Double3 RepresentativeDirection { get; }

            public double RmsErrorDegrees { get; }

            public double MaxErrorDegrees { get; }
        }

        private sealed class ClusterUnit {
            private ClusterUnit(
                int id,
                List<int> cellIndices,
                bool isRigidDomainSeed,
                int rigidDomainSeedId,
                double internalRmsErrorDegrees,
                double internalMaxErrorDegrees) {
                Id = id;
                CellIndices = cellIndices ?? new List<int>();
                IsRigidDomainSeed = isRigidDomainSeed;
                RigidDomainSeedId = rigidDomainSeedId;
                InternalRmsErrorDegrees = Math.Max(0d, internalRmsErrorDegrees);
                InternalMaxErrorDegrees = Math.Max(0d, internalMaxErrorDegrees);
            }

            public int Id { get; set; }

            public List<int> CellIndices { get; }

            public bool IsRigidDomainSeed { get; }

            public int RigidDomainSeedId { get; }

            public double InternalRmsErrorDegrees { get; }

            public double InternalMaxErrorDegrees { get; }

            public int MinimumCellIndex => CellIndices.Count > 0 ? CellIndices[0] : int.MaxValue;

            public static ClusterUnit FromRigidSeed(int id, RigidDomainSeed seed) {
                return new ClusterUnit(
                    id,
                    new List<int>(seed.CellIndices),
                    true,
                    seed.Id,
                    seed.InternalRmsErrorDegrees,
                    seed.InternalMaxErrorDegrees);
            }

            public static ClusterUnit FromSingleton(int id, int cellIndex) {
                return new ClusterUnit(
                    id,
                    new List<int> { cellIndex },
                    false,
                    -1,
                    0d,
                    0d);
            }
        }

        private sealed class DisjointSet {
            private readonly int[] _parent;
            private readonly int[] _rank;

            public DisjointSet(int count) {
                _parent = new int[Math.Max(0, count)];
                _rank = new int[Math.Max(0, count)];
                for (int index = 0; index < _parent.Length; index++) {
                    _parent[index] = index;
                }
            }

            public int Find(int item) {
                if (item < 0 || item >= _parent.Length) {
                    return -1;
                }

                if (_parent[item] != item) {
                    _parent[item] = Find(_parent[item]);
                }

                return _parent[item];
            }

            public int Union(int first, int second) {
                int firstRoot = Find(first);
                int secondRoot = Find(second);
                if (firstRoot < 0) {
                    return secondRoot;
                }

                if (secondRoot < 0 || firstRoot == secondRoot) {
                    return firstRoot;
                }

                if (_rank[firstRoot] < _rank[secondRoot]) {
                    _parent[firstRoot] = secondRoot;
                    return secondRoot;
                }

                _parent[secondRoot] = firstRoot;
                if (_rank[firstRoot] == _rank[secondRoot]) {
                    _rank[firstRoot]++;
                }

                return firstRoot;
            }
        }
    }
}
