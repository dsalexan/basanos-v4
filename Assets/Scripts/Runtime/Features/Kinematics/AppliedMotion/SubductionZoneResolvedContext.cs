using System;
using System.Collections.Generic;

using Basanos.Runtime.Features;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Planet;

namespace Basanos.Runtime.Features.Kinematics.AppliedMotion {
    /// <summary>
    /// Side of the trench, measured relative to the authored trench direction.
    /// </summary>
    public enum SubductionZoneTrenchSide {
        Left = 0,
        Right = 1
    }

    /// <summary>
    /// High-level resolved regime for the sampled trench neighborhood.
    /// </summary>
    public enum SubductionZoneBoundaryRegime {
        Subduction = 0,
        CollisionLike = 1,
        Ambiguous = 2
    }

    /// <summary>
    /// Resolved role assigned to one trench side after sampling nearby geology.
    /// </summary>
    public enum SubductionZoneResolvedRole {
        Downgoing = 0,
        Overriding = 1,
        CollisionLike = 2,
        Ambiguous = 3
    }

    /// <summary>
    /// Dominant crustal basement signal seen in one sampled trench-side neighborhood.
    /// </summary>
    public enum SubductionZoneDominantBasement {
        Unknown = 0,
        Oceanic = 1,
        Continental = 2,
        Mixed = 3
    }

    /// <summary>
    /// The main basis used to infer trench-side roles from local geology.
    /// </summary>
    public enum SubductionZoneInferenceBasisKind {
        None = 0,
        OceanicAgainstContinental = 1,
        OlderOceanicLithosphere = 2,
        ContinentalCollision = 3,
        MixedEvidence = 4,
        MissingMaterialData = 5,
        InsufficientTrenchGeometry = 6,
        InsufficientSampling = 7
    }

    /// <summary>
    /// Summary of the geology sampled on one side of the trench.
    /// Oceanic age uses the repository's current stored ocean-age units, not absolute Ma.
    /// </summary>
    public sealed class SubductionZoneSideGeologySummary {
        public SubductionZoneTrenchSide Side { get; set; }

        public SubductionZoneResolvedRole Role { get; set; } = SubductionZoneResolvedRole.Ambiguous;

        public List<int> CellIndices { get; } = new();

        public int SampleCellCount => CellIndices.Count;

        public int OceanicCellCount { get; set; }

        public int ContinentalCellCount { get; set; }

        public int CratonCellCount { get; set; }

        public int OrogenCellCount { get; set; }

        public double OceanicFraction { get; set; }

        public double ContinentalFraction { get; set; }

        public double CratonFraction { get; set; }

        public double OrogenFraction { get; set; }

        public double MeanOceanicAge { get; set; }

        public bool HasOceanicAge { get; set; }

        public bool HasMaterialData { get; set; }

        public SubductionZoneDominantBasement DominantBasement { get; set; } = SubductionZoneDominantBasement.Unknown;

        public string DiagnosticMessage { get; set; }
    }

    /// <summary>
    /// Shared runtime answer for trench geometry, side summaries, and inferred polarity.
    /// </summary>
    public sealed class SubductionZoneResolvedContext {
        public int Resolution { get; set; }

        public double SamplingDistanceKm { get; set; }

        public bool UsedAnchorGeometry { get; set; }

        public bool MaterialDataAvailable { get; set; }

        public SubductionZoneBoundaryRegime BoundaryRegime { get; set; } = SubductionZoneBoundaryRegime.Ambiguous;

        public SubductionZoneInferenceBasisKind InferenceBasisKind { get; set; } = SubductionZoneInferenceBasisKind.None;

        public string InferenceBasis { get; set; }

        public List<Double3> TrenchPolylinePoints { get; } = new();

        public List<int> TrenchCellIndices { get; } = new();

        public SubductionZoneSideGeologySummary LeftSide { get; } = new() { Side = SubductionZoneTrenchSide.Left };

        public SubductionZoneSideGeologySummary RightSide { get; } = new() { Side = SubductionZoneTrenchSide.Right };

        public bool HasResolvedDowngoingSide =>
            LeftSide.Role == SubductionZoneResolvedRole.Downgoing ||
            RightSide.Role == SubductionZoneResolvedRole.Downgoing;

        public SubductionZoneTrenchSide? DowngoingSide =>
            LeftSide.Role == SubductionZoneResolvedRole.Downgoing
                ? SubductionZoneTrenchSide.Left
                : RightSide.Role == SubductionZoneResolvedRole.Downgoing
                    ? SubductionZoneTrenchSide.Right
                    : (SubductionZoneTrenchSide?)null;

        public SubductionZoneTrenchSide? OverridingSide =>
            LeftSide.Role == SubductionZoneResolvedRole.Overriding
                ? SubductionZoneTrenchSide.Left
                : RightSide.Role == SubductionZoneResolvedRole.Overriding
                    ? SubductionZoneTrenchSide.Right
                    : (SubductionZoneTrenchSide?)null;

        public SubductionZoneSideGeologySummary GetSideSummary(SubductionZoneTrenchSide side) =>
            side == SubductionZoneTrenchSide.Left ? LeftSide : RightSide;
    }

    /// <summary>
    /// Resolves trench-side geology from subduction geometry plus planet material data.
    /// The default 150 km sample width is a conservative heuristic for the immediate
    /// trench/forearc neighborhood; the repository does not yet provide a stronger
    /// literature-backed constant for this seam.
    /// </summary>
    public sealed partial class SubductionZoneResolvedContextResolver {
        public const double DefaultSamplingDistanceKm = 150d;

        private const double DominantFractionThreshold = 0.60d;
        private const double SideSignEpsilon = 1e-8;
        private const float OceanicAgeTieTolerance = 1f;
        private const double AverageCellSpacingRadiansFactor = 1.051d;

        public SubductionZoneResolvedContext Resolve(
            SubductionZoneData data,
            int resolution,
            PlanetDataProvider planetDataProvider = null,
            double samplingDistanceKm = DefaultSamplingDistanceKm) {
            SubductionZoneResolvedContext context = new() {
                Resolution = resolution,
                SamplingDistanceKm = Math.Max(0d, samplingDistanceKm)
            };

            if (data == null || resolution <= 0) {
                context.InferenceBasisKind = SubductionZoneInferenceBasisKind.InsufficientTrenchGeometry;
                context.InferenceBasis = "Resolved trench-side geology requires a subduction zone and a valid mesh resolution.";
                return context;
            }

            List<Double3> trenchPoints = BuildEffectiveTrenchPolylinePoints(data, resolution, out bool usedAnchorGeometry);
            context.UsedAnchorGeometry = usedAnchorGeometry;
            context.TrenchPolylinePoints.AddRange(trenchPoints);

            if (trenchPoints.Count < 2) {
                context.InferenceBasisKind = SubductionZoneInferenceBasisKind.InsufficientTrenchGeometry;
                context.InferenceBasis = "Resolved trench-side geology requires at least two trench points after anchor/render resolution.";
                context.LeftSide.DiagnosticMessage = context.InferenceBasis;
                context.RightSide.DiagnosticMessage = context.InferenceBasis;
                return context;
            }

            Dual dual = Builder.GetOrBuild(resolution);
            HashSet<int> trenchCells = BuildTrenchCellSet(trenchPoints, dual, data.Closed);
            context.TrenchCellIndices.AddRange(trenchCells);

            if (trenchCells.Count == 0) {
                context.InferenceBasisKind = SubductionZoneInferenceBasisKind.InsufficientSampling;
                context.InferenceBasis = "Resolved trench-side geology could not trace trench-adjacent cells at this resolution.";
                context.LeftSide.DiagnosticMessage = context.InferenceBasis;
                context.RightSide.DiagnosticMessage = context.InferenceBasis;
                return context;
            }

            double sampleDistanceRadians = context.SamplingDistanceKm / Earth.RadiusKm;
            int sampleRingCount = EstimateRingCount(context.SamplingDistanceKm, resolution);
            HashSet<int> candidateCells = BuildCandidateSampleCells(trenchCells, dual, sampleRingCount);

            PopulateSideCellSets(
                data,
                trenchPoints,
                dual,
                candidateCells,
                sampleDistanceRadians,
                context.LeftSide.CellIndices,
                context.RightSide.CellIndices);

            PlanetDataProvider provider = planetDataProvider ?? PlanetDataProvider.Instance;
            QueryContext planetQuery = null;
            bool hasPlanetData = provider != null && provider.TryCreateQueryContext(resolution, out planetQuery);
            context.MaterialDataAvailable = hasPlanetData;

            PopulateSideSummary(context.LeftSide, planetQuery, hasPlanetData);
            PopulateSideSummary(context.RightSide, planetQuery, hasPlanetData);
            InferRoles(context);
            return context;
        }

        private static void PopulateSideSummary(
            SubductionZoneSideGeologySummary summary,
            QueryContext planetQuery,
            bool hasPlanetData) {
            summary.HasMaterialData = hasPlanetData;

            if (summary.SampleCellCount == 0) {
                summary.DominantBasement = SubductionZoneDominantBasement.Unknown;
                summary.DiagnosticMessage = "No cells were sampled on this trench side.";
                return;
            }

            if (!hasPlanetData || planetQuery == null) {
                summary.DominantBasement = SubductionZoneDominantBasement.Unknown;
                summary.DiagnosticMessage = "Planet material data is unavailable, so geology could not be summarized.";
                return;
            }

            double oceanicAgeSum = 0d;
            int oceanicAgeSampleCount = 0;
            foreach (int cellIndex in summary.CellIndices) {
                MaterialData material = planetQuery.GetCellData(cellIndex);
                if (material.IsOceanic) {
                    summary.OceanicCellCount++;
                } else if (material.IsContinental) {
                    summary.ContinentalCellCount++;
                }

                if (material.IsCraton) {
                    summary.CratonCellCount++;
                }

                if (material.IsOrogen) {
                    summary.OrogenCellCount++;
                }

                if (material.HasOceanicAge) {
                    oceanicAgeSum += material.OceanAge;
                    oceanicAgeSampleCount++;
                }
            }

            summary.OceanicFraction = (double)summary.OceanicCellCount / summary.SampleCellCount;
            summary.ContinentalFraction = (double)summary.ContinentalCellCount / summary.SampleCellCount;
            summary.CratonFraction = (double)summary.CratonCellCount / summary.SampleCellCount;
            summary.OrogenFraction = (double)summary.OrogenCellCount / summary.SampleCellCount;
            summary.HasOceanicAge = oceanicAgeSampleCount > 0;
            summary.MeanOceanicAge = summary.HasOceanicAge
                ? oceanicAgeSum / Math.Max(1, oceanicAgeSampleCount)
                : 0d;
            summary.DominantBasement = ResolveDominantBasement(summary);
            summary.DiagnosticMessage = BuildSummaryDiagnostic(summary);
        }

        private static void InferRoles(SubductionZoneResolvedContext context) {
            if (!context.MaterialDataAvailable) {
                context.BoundaryRegime = SubductionZoneBoundaryRegime.Ambiguous;
                context.InferenceBasisKind = SubductionZoneInferenceBasisKind.MissingMaterialData;
                context.InferenceBasis = "Planet material data is unavailable, so trench-side polarity cannot be inferred.";
                context.LeftSide.Role = SubductionZoneResolvedRole.Ambiguous;
                context.RightSide.Role = SubductionZoneResolvedRole.Ambiguous;
                return;
            }

            if (context.LeftSide.SampleCellCount == 0 || context.RightSide.SampleCellCount == 0) {
                context.BoundaryRegime = SubductionZoneBoundaryRegime.Ambiguous;
                context.InferenceBasisKind = SubductionZoneInferenceBasisKind.InsufficientSampling;
                context.InferenceBasis = "Both trench sides need sampled cells before downgoing and overriding roles can be inferred.";
                context.LeftSide.Role = SubductionZoneResolvedRole.Ambiguous;
                context.RightSide.Role = SubductionZoneResolvedRole.Ambiguous;
                return;
            }

            SubductionZoneDominantBasement leftDominant = context.LeftSide.DominantBasement;
            SubductionZoneDominantBasement rightDominant = context.RightSide.DominantBasement;

            if (leftDominant == SubductionZoneDominantBasement.Oceanic &&
                rightDominant == SubductionZoneDominantBasement.Continental) {
                AssignSubductionRoles(
                    context,
                    SubductionZoneTrenchSide.Left,
                    SubductionZoneInferenceBasisKind.OceanicAgainstContinental,
                    string.Format(
                        "Left side resolves as downgoing because it is mostly oceanic ({0:P0}) while the right side is mostly continental ({1:P0}).",
                        context.LeftSide.OceanicFraction,
                        context.RightSide.ContinentalFraction));
                return;
            }

            if (leftDominant == SubductionZoneDominantBasement.Continental &&
                rightDominant == SubductionZoneDominantBasement.Oceanic) {
                AssignSubductionRoles(
                    context,
                    SubductionZoneTrenchSide.Right,
                    SubductionZoneInferenceBasisKind.OceanicAgainstContinental,
                    string.Format(
                        "Right side resolves as downgoing because it is mostly oceanic ({0:P0}) while the left side is mostly continental ({1:P0}).",
                        context.RightSide.OceanicFraction,
                        context.LeftSide.ContinentalFraction));
                return;
            }

            if (leftDominant == SubductionZoneDominantBasement.Continental &&
                rightDominant == SubductionZoneDominantBasement.Continental) {
                context.BoundaryRegime = SubductionZoneBoundaryRegime.CollisionLike;
                context.InferenceBasisKind = SubductionZoneInferenceBasisKind.ContinentalCollision;
                context.InferenceBasis = string.Format(
                    "Both trench sides resolve as mostly continental ({0:P0} left, {1:P0} right), so this seam is collision-like rather than a confident subduction polarity.",
                    context.LeftSide.ContinentalFraction,
                    context.RightSide.ContinentalFraction);
                context.LeftSide.Role = SubductionZoneResolvedRole.CollisionLike;
                context.RightSide.Role = SubductionZoneResolvedRole.CollisionLike;
                return;
            }

            if (leftDominant == SubductionZoneDominantBasement.Oceanic &&
                rightDominant == SubductionZoneDominantBasement.Oceanic) {
                if (!context.LeftSide.HasOceanicAge || !context.RightSide.HasOceanicAge) {
                    context.BoundaryRegime = SubductionZoneBoundaryRegime.Ambiguous;
                    context.InferenceBasisKind = SubductionZoneInferenceBasisKind.MixedEvidence;
                    context.InferenceBasis = "Both sides are mostly oceanic, but oceanic-age evidence is unavailable on one side, so polarity remains ambiguous.";
                    context.LeftSide.Role = SubductionZoneResolvedRole.Ambiguous;
                    context.RightSide.Role = SubductionZoneResolvedRole.Ambiguous;
                    return;
                }

                double ageDifference = context.LeftSide.MeanOceanicAge - context.RightSide.MeanOceanicAge;
                if (Math.Abs(ageDifference) <= OceanicAgeTieTolerance) {
                    context.BoundaryRegime = SubductionZoneBoundaryRegime.Ambiguous;
                    context.InferenceBasisKind = SubductionZoneInferenceBasisKind.MixedEvidence;
                    context.InferenceBasis = string.Format(
                        "Both sides are mostly oceanic, but their mean oceanic ages are too similar to separate confidently ({0:F2} vs {1:F2} in current ocean-age units).",
                        context.LeftSide.MeanOceanicAge,
                        context.RightSide.MeanOceanicAge);
                    context.LeftSide.Role = SubductionZoneResolvedRole.Ambiguous;
                    context.RightSide.Role = SubductionZoneResolvedRole.Ambiguous;
                    return;
                }

                SubductionZoneTrenchSide downgoingSide =
                    ageDifference > 0d ? SubductionZoneTrenchSide.Left : SubductionZoneTrenchSide.Right;
                AssignSubductionRoles(
                    context,
                    downgoingSide,
                    SubductionZoneInferenceBasisKind.OlderOceanicLithosphere,
                    string.Format(
                        "{0} side resolves as downgoing because both sides are mostly oceanic, and it carries the older mean oceanic lithosphere ({1:F2} vs {2:F2} in current ocean-age units).",
                        downgoingSide == SubductionZoneTrenchSide.Left ? "Left" : "Right",
                        downgoingSide == SubductionZoneTrenchSide.Left ? context.LeftSide.MeanOceanicAge : context.RightSide.MeanOceanicAge,
                        downgoingSide == SubductionZoneTrenchSide.Left ? context.RightSide.MeanOceanicAge : context.LeftSide.MeanOceanicAge));
                return;
            }

            context.BoundaryRegime = SubductionZoneBoundaryRegime.Ambiguous;
            context.InferenceBasisKind = SubductionZoneInferenceBasisKind.MixedEvidence;
            context.InferenceBasis = string.Format(
                "Trench-side geology is mixed or weakly expressed (left: {0}; right: {1}), so polarity remains ambiguous.",
                context.LeftSide.DiagnosticMessage,
                context.RightSide.DiagnosticMessage);
            context.LeftSide.Role = SubductionZoneResolvedRole.Ambiguous;
            context.RightSide.Role = SubductionZoneResolvedRole.Ambiguous;
        }

        private static void AssignSubductionRoles(
            SubductionZoneResolvedContext context,
            SubductionZoneTrenchSide downgoingSide,
            SubductionZoneInferenceBasisKind basisKind,
            string inferenceBasis) {
            context.BoundaryRegime = SubductionZoneBoundaryRegime.Subduction;
            context.InferenceBasisKind = basisKind;
            context.InferenceBasis = inferenceBasis;
            context.LeftSide.Role = downgoingSide == SubductionZoneTrenchSide.Left
                ? SubductionZoneResolvedRole.Downgoing
                : SubductionZoneResolvedRole.Overriding;
            context.RightSide.Role = downgoingSide == SubductionZoneTrenchSide.Right
                ? SubductionZoneResolvedRole.Downgoing
                : SubductionZoneResolvedRole.Overriding;
        }

        private static SubductionZoneDominantBasement ResolveDominantBasement(SubductionZoneSideGeologySummary summary) {
            if (!summary.HasMaterialData || summary.SampleCellCount == 0) {
                return SubductionZoneDominantBasement.Unknown;
            }

            if (summary.OceanicFraction >= DominantFractionThreshold &&
                summary.OceanicFraction > summary.ContinentalFraction) {
                return SubductionZoneDominantBasement.Oceanic;
            }

            if (summary.ContinentalFraction >= DominantFractionThreshold &&
                summary.ContinentalFraction > summary.OceanicFraction) {
                return SubductionZoneDominantBasement.Continental;
            }

            return SubductionZoneDominantBasement.Mixed;
        }

        private static string BuildSummaryDiagnostic(SubductionZoneSideGeologySummary summary) {
            string basementLabel = summary.DominantBasement switch {
                SubductionZoneDominantBasement.Oceanic => "mostly oceanic",
                SubductionZoneDominantBasement.Continental => "mostly continental",
                SubductionZoneDominantBasement.Mixed => "mixed oceanic/continental",
                _ => "geologically unresolved"
            };

            if (!summary.HasMaterialData) {
                return "Material data unavailable for this trench side.";
            }

            string ageLabel = summary.HasOceanicAge
                ? string.Format(", mean oceanic age {0:F2}", summary.MeanOceanicAge)
                : string.Empty;

            return string.Format(
                "{0} across {1} sampled cells ({2:P0} oceanic, {3:P0} continental, {4:P0} cratonic, {5:P0} orogenic{6}).",
                basementLabel,
                summary.SampleCellCount,
                summary.OceanicFraction,
                summary.ContinentalFraction,
                summary.CratonFraction,
                summary.OrogenFraction,
                ageLabel);
        }

        private static HashSet<int> BuildCandidateSampleCells(HashSet<int> trenchCells, Dual dual, int sampleRingCount) {
            CellCollection trenchCollection = new(dual, trenchCells);
            return sampleRingCount <= 0
                ? new HashSet<int>(trenchCells)
                : trenchCollection.Grow(sampleRingCount);
        }

        private static void PopulateSideCellSets(
            SubductionZoneData data,
            IReadOnlyList<Double3> trenchPoints,
            Dual dual,
            IEnumerable<int> candidateCells,
            double sampleDistanceRadians,
            ICollection<int> leftCells,
            ICollection<int> rightCells) {
            foreach (int cellIndex in candidateCells) {
                Double3 cellCentre = dual.Cells[cellIndex].Centre;
                Double3 closestPoint = GetClosestPointOnTrench(data, trenchPoints, cellCentre);
                double dot = Double3.Dot(cellCentre, closestPoint);
                double angularDistance = Math.Acos(Math.Clamp(dot, -1d, 1d));
                if (angularDistance > sampleDistanceRadians) {
                    continue;
                }

                (Double3 trenchPoint, _, Double3 normal) = GetTrenchFrame(data, trenchPoints, cellCentre);
                Double3 projected = cellCentre - trenchPoint * Double3.Dot(cellCentre, trenchPoint);
                double sideSign = Double3.Dot(projected, normal);

                if (sideSign > SideSignEpsilon) {
                    leftCells.Add(cellIndex);
                } else if (sideSign < -SideSignEpsilon) {
                    rightCells.Add(cellIndex);
                }
            }
        }

        private static int EstimateRingCount(double sampleDistanceKm, int resolution) {
            if (sampleDistanceKm <= 0d || resolution < 0) {
                return 0;
            }

            double averageCellEdgeLengthKm = Earth.RadiusKm * AverageCellSpacingRadiansFactor / (1 << resolution);
            return Math.Max(1, (int)Math.Ceiling(sampleDistanceKm / averageCellEdgeLengthKm) + 1);
        }
    }

    public sealed partial class SubductionZoneResolvedContextResolver {
        private static HashSet<int> BuildTrenchCellSet(IReadOnlyList<Double3> trenchPoints, Dual dual, bool closed) {
            HashSet<int> trenchCells = new();
            if (trenchPoints == null || trenchPoints.Count == 0 || dual == null) {
                return trenchCells;
            }

            if (trenchPoints.Count == 1) {
                trenchCells.Add(dual.GetClosestCell(trenchPoints[0]).Index);
                return trenchCells;
            }

            int[] snappedCells = new int[trenchPoints.Count];
            for (int index = 0; index < trenchPoints.Count; index++) {
                snappedCells[index] = dual.GetClosestCell(trenchPoints[index]).Index;
            }

            int segmentCount = closed ? trenchPoints.Count : trenchPoints.Count - 1;
            for (int segmentIndex = 0; segmentIndex < segmentCount; segmentIndex++) {
                int startCell = snappedCells[segmentIndex];
                int endCell = snappedCells[(segmentIndex + 1) % snappedCells.Length];
                foreach (int cellIndex in AStarCellPath(dual, startCell, endCell)) {
                    trenchCells.Add(cellIndex);
                }
            }

            return trenchCells;
        }

        private static List<Double3> BuildEffectiveTrenchPolylinePoints(
            SubductionZoneData data,
            int resolution,
            out bool usedAnchorGeometry) {
            if (AnchorPolylineResolver.TryResolve(data, resolution, out _)) {
                return AnchorPolylineResolver.BuildEffectivePolylinePoints(data, resolution, out usedAnchorGeometry);
            }

            usedAnchorGeometry = false;

            if (data == null) {
                return new List<Double3>();
            }

            if ((!data.IsAnchorMode && !data.HasControlPoints) || data.GetPolylinePoints().Count < 2 || resolution <= 0) {
                return data.GetEffectivePoints();
            }

            List<Double3> polylinePoints = new();
            FeaturesManager manager = FeaturesManager.Instance;
            Feature anchorFeature = manager?.FindFeatureById(data.AnchorFeatureID);
            if (anchorFeature == null) {
                return data.GetEffectivePoints();
            }

            Dual dual = Builder.GetOrBuild(resolution);
            CellCollection anchorCollection = FeatureDataCache.GetCellCollectionForFeatureOrDescendants(anchorFeature, resolution);
            if (anchorCollection?.Set == null || anchorCollection.Set.Count == 0) {
                return data.GetEffectivePoints();
            }

            usedAnchorGeometry = true;

            bool hasMargin = data.AnchorMarginKm > 0d;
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
                return data.GetEffectivePoints();
            }

            Dictionary<int, int> boundaryPositionByCell = new(orderedBoundary.Count);
            for (int index = 0; index < orderedBoundary.Count; index++) {
                boundaryPositionByCell[orderedBoundary[index]] = index;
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
                    List<int> boundarySegment = GetBoundarySegment(orderedBoundary, boundaryPositionByCell, fromCell, toCell);
                    AppendCellPathCenters(polylinePoints, boundarySegment, dual);
                }
            } else if (contourMode == AnchorContourMode.Inner) {
                List<(Double3 Position, int Cell, Double3 Vector)> contour = BuildInnerBoundaryContour(orderedBoundary, traceSet, dual);
                List<ContourRun> contourRuns = BuildContourRuns(contour);

                for (int segmentIndex = 0; segmentIndex < segmentCount; segmentIndex++) {
                    int fromCell = mappedAnchors[segmentIndex];
                    int toCell = mappedAnchors[(segmentIndex + 1) % anchorCount];
                    List<int> boundarySegment = GetBoundarySegment(orderedBoundary, boundaryPositionByCell, fromCell, toCell);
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

            return polylinePoints.Count >= 2 ? polylinePoints : data.GetEffectivePoints();
        }

        private static (Double3 point, Double3 tangent, Double3 normal) GetTrenchFrame(
            SubductionZoneData data,
            IReadOnlyList<Double3> trenchPoints,
            Double3 position) {
            if (trenchPoints == null || trenchPoints.Count < 2) {
                return (Double3.forward, Double3.right, Double3.up);
            }

            Double3 pos = position.normalized;
            Double3 closestPoint = Double3.forward;
            int closestSegment = 0;
            double closestDistanceSquared = double.MaxValue;

            int segmentCount = data.Closed ? trenchPoints.Count : Math.Max(0, trenchPoints.Count - 1);
            for (int index = 0; index < segmentCount; index++) {
                Double3 segStart = trenchPoints[index];
                Double3 segEnd = trenchPoints[(index + 1) % trenchPoints.Count];
                Double3 candidate = GetClosestPointOnSegment(pos, segStart, segEnd);
                double distanceSquared = (candidate - pos).sqrMagnitude;
                if (distanceSquared < closestDistanceSquared) {
                    closestDistanceSquared = distanceSquared;
                    closestPoint = candidate;
                    closestSegment = index;
                }
            }

            Double3 segmentB = trenchPoints[(closestSegment + 1) % trenchPoints.Count];
            Double3 toB = segmentB - closestPoint * Double3.Dot(segmentB, closestPoint);
            Double3 tangent = toB.sqrMagnitude > Double3.kEpsilon
                ? toB.normalized
                : Double3.Cross(closestPoint, Double3.up).normalized;
            Double3 normal = Double3.Cross(closestPoint, tangent).normalized;
            return (closestPoint, tangent, normal);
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

    public sealed partial class SubductionZoneResolvedContextResolver {
        private static int MarginKmToRings(double marginKm, int resolution) {
            int frequency = 1 << resolution;
            double cellSpacingKm = Earth.RadiusKm * AverageCellSpacingRadiansFactor / frequency;
            return Math.Max(0, (int)Math.Round(Math.Max(0d, marginKm) / cellSpacingKm));
        }

        private static int FindNearestInList(Double3 position, IReadOnlyList<int> cellIndices, Dual dual) {
            int nearest = cellIndices[0];
            double maxDot = -2d;
            for (int index = 0; index < cellIndices.Count; index++) {
                double dot = Double3.Dot(position, dual.Cells[cellIndices[index]].Centre);
                if (dot > maxDot) {
                    maxDot = dot;
                    nearest = cellIndices[index];
                }
            }

            return nearest;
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

            output.Add(position.normalized);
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

            int forwardDistance = (toIndex - fromIndex + count) % count;
            int backwardDistance = (fromIndex - toIndex + count) % count;
            bool forward = forwardDistance <= backwardDistance;
            int stepCount = forward ? forwardDistance : backwardDistance;
            List<Double3> segment = new();

            for (int step = 0; step <= stepCount; step++) {
                int sampleIndex = forward
                    ? (fromIndex + step) % count
                    : (fromIndex - step + count) % count;
                AppendPosition(segment, contourSamples[sampleIndex].Position);
            }

            return segment;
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

        private static List<Double3> GetContourSegment(
            IReadOnlyList<(Double3 Position, int Cell, Double3 Vector)> contour,
            IReadOnlyList<ContourRun> contourRuns,
            IReadOnlyList<int> boundarySegment) {
            if (contour.Count == 0 || contourRuns.Count == 0 || boundarySegment == null || boundarySegment.Count == 0) {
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
            ICollection<Double3> output,
            IReadOnlyList<(Double3 Position, int Cell, Double3 Vector)> contour,
            ContourRun run,
            bool forward) {
            if (forward) {
                for (int index = run.StartIndex; index <= run.EndIndex; index++) {
                    AppendPosition(output, contour[index].Position);
                }
            } else {
                for (int index = run.EndIndex; index >= run.StartIndex; index--) {
                    AppendPosition(output, contour[index].Position);
                }
            }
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
            double h0 = 1d - Double3.Dot(dual.Cells[startIdx].Centre, targetCentre);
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

                    double heuristic = 1d - Double3.Dot(dual.Cells[neighbour].Centre, targetCentre);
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
}
