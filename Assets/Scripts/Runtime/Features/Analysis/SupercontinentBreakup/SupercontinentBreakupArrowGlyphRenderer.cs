using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Kinematics.AppliedMotion;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;
using Basanos.Runtime.Visualization.Projection;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Planet;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Unity;

using UnityEngine;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    /// <summary>
    /// Builds display-only glyphs for the planet-wide transmitted surface-motion field.
    /// Arrows encode tangential motion direction in cm/yr; length may be normalized for readability.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class SupercontinentBreakupArrowGlyphRenderer : MeshBuilder {
        private static readonly Color ArrowMaterialTint = Color.white;
        private const float ArrowAlpha = 0.92f;

        private const double MaximumScaledArrowLengthMultiplier = 1.6d;
        private const float MinimumLineWidthFraction = 0.0006f;
        private const float MaximumLineWidthFraction = 0.0080f;
        private const float ShaftWidthFractionOfArrowLength = 0.12f;
        private const float ArrowHeadLengthFractionOfArrowLength = 0.28f;
        private const float ArrowHeadWidthFractionOfArrowLength = 0.22f;
        private const int PathSegmentCount = 5;
        private const int MollweideMinimumPathSegmentCount = 16;
        private const double MollweideMaxSegmentAngleRadians = Math.PI / 90d;
        private const float MollweideProjectedJumpLimitFraction = 0.45f;

        public static ArrowSelectionStats ResolveSelectionStats(
            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> run,
            SupercontinentBreakupVisualizationOptions options,
            int resolution) {
            return BuildSelection(run, options, resolution, includeDrawableSamples: false).Stats;
        }

        public void Render(
            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> run,
            SupercontinentBreakupVisualizationOptions options,
            AnalysisVisualizationContext context) {
            Clear();

            options ??= new SupercontinentBreakupVisualizationOptions();
            if (!options.ShowPlanetTransmittedMotionArrows ||
                run?.Result?.PlanetTransmittedMotionField?.ReadoutSamples == null ||
                run.Result.PlanetTransmittedMotionField.ReadoutSamples.Count == 0) {
                return;
            }

            ArrowSelection selection = BuildSelection(run, options, context.Resolution, includeDrawableSamples: true);
            if (selection.DrawableSamples.Count == 0 ||
                !TryEnsureRenderComponents(out MeshFilter meshFilter, out MeshRenderer meshRenderer)) {
                return;
            }

            Mesh mesh = CreateMesh("SupercontinentBreakupTransmittedMotionArrows_Mesh");
            MeshIndices indices = new() {
                Vertices = new List<Vector3>(),
                Triangles = new List<int>(),
                Normals = new List<Vector3>()
            };
            List<Color> colors = new();

            VisualizationContext visualization = context.Visualization;
            for (int index = 0; index < selection.DrawableSamples.Count; index++) {
                BuildArrow(indices, colors, visualization, selection.DrawableSamples[index], options, context.Resolution);
            }

            mesh.Clear();
            if (indices.Vertices.Count > ushort.MaxValue) {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            mesh.SetVertices(indices.Vertices);
            mesh.SetTriangles(indices.Triangles, 0);
            mesh.SetNormals(indices.Normals);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();
            meshFilter.sharedMesh = mesh;

            Material material = CreateMaterial(
                "SupercontinentBreakupTransmittedMotionArrows_Material",
                MaterialUtils.GetSpriteMaterial());
            material.color = ArrowMaterialTint;
            MaterialUtils.EnableTransparency(material);
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.enabled = true;
        }

        private bool TryEnsureRenderComponents(out MeshFilter meshFilter, out MeshRenderer meshRenderer) {
            meshFilter = null;
            meshRenderer = null;

            if (this == null || gameObject == null) {
                return false;
            }

            try {
                if (!TryGetComponent(out meshFilter) || meshFilter == null) {
                    meshFilter = gameObject.AddComponent<MeshFilter>();
                }

                if (!TryGetComponent(out meshRenderer) || meshRenderer == null) {
                    meshRenderer = gameObject.AddComponent<MeshRenderer>();
                }
            } catch (MissingComponentException) {
                return false;
            }

            return meshFilter != null && meshRenderer != null;
        }

        private static ArrowSelection BuildSelection(
            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> run,
            SupercontinentBreakupVisualizationOptions options,
            int resolution,
            bool includeDrawableSamples) {
            options ??= new SupercontinentBreakupVisualizationOptions();
            int totalCellCount = resolution > 0 ? Dual.NumberOfCells(resolution) : 0;
            bool showZeroMagnitudeArrows = options.ShouldShowZeroMagnitudeTransmittedMotionArrows;
            bool[] eligibleCells = BuildEligibleCellMask(
                options,
                resolution,
                totalCellCount,
                out bool hasPlanetMaterialData,
                out int materialEligibleCellCount);
            int requestedCount = SupercontinentBreakupVisualizationOptions.ResolveArrowCapCount(
                materialEligibleCellCount,
                options.ArrowCellPercentage);

            ArrowSelectionStats emptyStats = new(
                totalCellCount,
                materialEligibleCellCount,
                requestedCount,
                requestedCount,
                0,
                0,
                0,
                requestedCount,
                false,
                options.ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly,
                hasPlanetMaterialData);

            TransmittedAppliedMotionResult field = run?.Result?.PlanetTransmittedMotionField;
            if (totalCellCount == 0 ||
                materialEligibleCellCount == 0 ||
                requestedCount == 0 ||
                field?.ReadoutSamples == null ||
                field.ReadoutSamples.Count == 0) {
                return new ArrowSelection(new List<ArrowGlyphSample>(), emptyStats);
            }

            Dual dual = Builder.GetOrBuild(resolution);
            if (dual?.Cells == null || dual.Cells.Length == 0) {
                return new ArrowSelection(new List<ArrowGlyphSample>(), emptyStats);
            }

            Dictionary<int, TransmittedAppliedMotionSample> sampleByCell = BuildTransmittedSampleLookup(
                field.ReadoutSamples,
                dual);
            double[] directSubductionInfluenceByCell = BuildDirectSubductionInfluenceByCell(
                field.ReadoutDirectField?.Samples,
                dual,
                totalCellCount);
            CellOrderingData orderingData = BuildCellOrderingData(
                field,
                directSubductionInfluenceByCell,
                dual,
                totalCellCount);
            List<int> orderedCells = BuildOrderedCellPrefix(
                orderingData.DistanceFromSubductionSeeds,
                directSubductionInfluenceByCell,
                totalCellCount);
            List<int> eligibleOrderedCells = FilterOrderedCellsByEligibility(orderedCells, eligibleCells);

            int selectedCount = Math.Min(requestedCount, eligibleOrderedCells.Count);
            List<ArrowGlyphSample> drawableSamples = includeDrawableSamples
                ? new List<ArrowGlyphSample>(selectedCount)
                : new List<ArrowGlyphSample>();
            int drawableCount = 0;
            int hiddenZeroMagnitudeCount = 0;
            int directionlessZeroMagnitudeCount = 0;
            int missingSampleCount = 0;

            for (int selectedIndex = 0; selectedIndex < selectedCount; selectedIndex++) {
                int cellIndex = eligibleOrderedCells[selectedIndex];
                if (!sampleByCell.TryGetValue(cellIndex, out TransmittedAppliedMotionSample sample) || sample == null) {
                    missingSampleCount++;
                    continue;
                }

                Double3 anchor = ResolveAnchor(cellIndex, sample, dual);
                bool isZeroMagnitude = sample.AppliedMotionMagnitudeCmPerYear <= Double3.kEpsilon;
                if (!TryResolveTangentDirection(anchor, sample, out Double3 tangentDirection)) {
                    if (isZeroMagnitude) {
                        directionlessZeroMagnitudeCount++;
                    }

                    continue;
                }

                if (isZeroMagnitude && !showZeroMagnitudeArrows) {
                    hiddenZeroMagnitudeCount++;
                    continue;
                }

                drawableCount++;
                if (includeDrawableSamples) {
                    drawableSamples.Add(new ArrowGlyphSample(
                        anchor,
                        tangentDirection.normalized,
                        sample.AppliedMotionMagnitudeCmPerYear,
                        isZeroMagnitude,
                        ResolveAngleColor(anchor, tangentDirection)));
                }
            }

            ArrowSelectionStats stats = new(
                totalCellCount,
                materialEligibleCellCount,
                requestedCount,
                selectedCount,
                drawableCount,
                hiddenZeroMagnitudeCount,
                directionlessZeroMagnitudeCount,
                missingSampleCount,
                orderingData.UsedSubductionSeedCells,
                options.ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly,
                hasPlanetMaterialData);
            return new ArrowSelection(drawableSamples, stats);
        }

        private static bool[] BuildEligibleCellMask(
            SupercontinentBreakupVisualizationOptions options,
            int resolution,
            int totalCellCount,
            out bool hasPlanetMaterialData,
            out int eligibleCellCount) {
            bool[] eligibleCells = new bool[Math.Max(0, totalCellCount)];
            hasPlanetMaterialData = false;
            eligibleCellCount = 0;

            if (eligibleCells.Length == 0) {
                return eligibleCells;
            }

            if (!options.ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly) {
                for (int cellIndex = 0; cellIndex < eligibleCells.Length; cellIndex++) {
                    eligibleCells[cellIndex] = true;
                }

                eligibleCellCount = eligibleCells.Length;
                return eligibleCells;
            }

            QueryContext planetQuery = null;
            hasPlanetMaterialData = PlanetDataProvider.Instance != null &&
                                     PlanetDataProvider.Instance.TryCreateQueryContext(resolution, out planetQuery);
            if (!hasPlanetMaterialData) {
                return eligibleCells;
            }

            for (int cellIndex = 0; cellIndex < eligibleCells.Length; cellIndex++) {
                if (!planetQuery.GetCellData(cellIndex).IsOceanic) {
                    continue;
                }

                eligibleCells[cellIndex] = true;
                eligibleCellCount++;
            }

            return eligibleCells;
        }

        private static List<int> FilterOrderedCellsByEligibility(
            IReadOnlyList<int> orderedCells,
            IReadOnlyList<bool> eligibleCells) {
            List<int> filtered = new();
            if (orderedCells == null || eligibleCells == null) {
                return filtered;
            }

            for (int index = 0; index < orderedCells.Count; index++) {
                int cellIndex = orderedCells[index];
                if (cellIndex < 0 || cellIndex >= eligibleCells.Count || !eligibleCells[cellIndex]) {
                    continue;
                }

                filtered.Add(cellIndex);
            }

            return filtered;
        }

        private static bool TryResolveTangentDirection(
            Double3 anchor,
            TransmittedAppliedMotionSample sample,
            out Double3 tangentDirection) {
            tangentDirection = Double3.zero;
            if (sample == null) {
                return false;
            }

            Double3 direction = sample.AppliedMotionDirection.sqrMagnitude > Double3.kEpsilon
                ? sample.AppliedMotionDirection
                : sample.AppliedMotionCmPerYear;
            if (direction.sqrMagnitude <= Double3.kEpsilon) {
                return false;
            }

            Double3 tangent = Rotation.ProjectOntoTangent(direction, anchor);
            if (tangent.sqrMagnitude <= Double3.kEpsilon) {
                return false;
            }

            tangentDirection = tangent.normalized;
            return true;
        }

        private static Dictionary<int, TransmittedAppliedMotionSample> BuildTransmittedSampleLookup(
            IReadOnlyList<TransmittedAppliedMotionSample> samples,
            Dual dual) {
            Dictionary<int, TransmittedAppliedMotionSample> lookup = new();
            if (samples == null || dual?.Cells == null) {
                return lookup;
            }

            for (int sampleIndex = 0; sampleIndex < samples.Count; sampleIndex++) {
                TransmittedAppliedMotionSample sample = samples[sampleIndex];
                int cellIndex = ResolveSampleCellIndex(sample, dual);
                if (cellIndex < 0) {
                    continue;
                }

                lookup[cellIndex] = sample;
            }

            return lookup;
        }

        private static double[] BuildDirectSubductionInfluenceByCell(
            IReadOnlyList<DirectAppliedMotionSample> samples,
            Dual dual,
            int totalCellCount) {
            double[] influenceByCell = new double[Math.Max(0, totalCellCount)];
            if (samples == null || dual?.Cells == null || influenceByCell.Length == 0) {
                return influenceByCell;
            }

            for (int sampleIndex = 0; sampleIndex < samples.Count; sampleIndex++) {
                DirectAppliedMotionSample sample = samples[sampleIndex];
                int cellIndex = ResolveSampleCellIndex(sample, dual);
                if (cellIndex < 0 || cellIndex >= influenceByCell.Length || sample?.Contributions == null) {
                    continue;
                }

                double influence = 0d;
                for (int contributionIndex = 0; contributionIndex < sample.Contributions.Count; contributionIndex++) {
                    DirectAppliedMotionContribution contribution = sample.Contributions[contributionIndex];
                    if (contribution?.Source?.IsSubductionSource != true ||
                        contribution.Status != AppliedMotionContributionStatus.Contributed ||
                        contribution.AppliedMotionCmPerYear.sqrMagnitude <= Double3.kEpsilon) {
                        continue;
                    }

                    influence += contribution.AppliedMotionCmPerYear.magnitude;
                }

                influenceByCell[cellIndex] = Math.Max(influenceByCell[cellIndex], influence);
            }

            return influenceByCell;
        }

        private static CellOrderingData BuildCellOrderingData(
            TransmittedAppliedMotionResult field,
            IReadOnlyList<double> directSubductionInfluenceByCell,
            Dual dual,
            int totalCellCount) {
            bool[] seedCells = new bool[Math.Max(0, totalCellCount)];
            AddResolvedSubductionTrenchSeedCells(field?.DiscoveredSources, seedCells);
            bool usedSubductionSeedCells = HasAnySeed(seedCells);

            if (!usedSubductionSeedCells) {
                AddDirectSubductionInfluenceSeedCells(directSubductionInfluenceByCell, seedCells);
                usedSubductionSeedCells = HasAnySeed(seedCells);
            }

            if (!usedSubductionSeedCells) {
                for (int cellIndex = 0; cellIndex < seedCells.Length; cellIndex++) {
                    seedCells[cellIndex] = true;
                }
            }

            return new CellOrderingData(
                ComputeCellGraphDistances(seedCells, dual, totalCellCount),
                usedSubductionSeedCells);
        }

        private static void AddResolvedSubductionTrenchSeedCells(
            IReadOnlyList<AppliedMotionSourceHandle> sources,
            bool[] seedCells) {
            if (sources == null || seedCells == null || seedCells.Length == 0) {
                return;
            }

            for (int sourceIndex = 0; sourceIndex < sources.Count; sourceIndex++) {
                AppliedMotionSourceHandle source = sources[sourceIndex];
                IReadOnlyList<int> trenchCellIndices = source?.IsSubductionSource == true
                    ? source.ResolvedSubductionContext?.TrenchCellIndices
                    : null;
                if (trenchCellIndices == null) {
                    continue;
                }

                for (int trenchIndex = 0; trenchIndex < trenchCellIndices.Count; trenchIndex++) {
                    int cellIndex = trenchCellIndices[trenchIndex];
                    if (cellIndex >= 0 && cellIndex < seedCells.Length) {
                        seedCells[cellIndex] = true;
                    }
                }
            }
        }

        private static void AddDirectSubductionInfluenceSeedCells(
            IReadOnlyList<double> directSubductionInfluenceByCell,
            bool[] seedCells) {
            if (directSubductionInfluenceByCell == null || seedCells == null) {
                return;
            }

            int count = Math.Min(directSubductionInfluenceByCell.Count, seedCells.Length);
            for (int cellIndex = 0; cellIndex < count; cellIndex++) {
                if (directSubductionInfluenceByCell[cellIndex] > Double3.kEpsilon) {
                    seedCells[cellIndex] = true;
                }
            }
        }

        private static bool HasAnySeed(IReadOnlyList<bool> seedCells) {
            if (seedCells == null) {
                return false;
            }

            for (int cellIndex = 0; cellIndex < seedCells.Count; cellIndex++) {
                if (seedCells[cellIndex]) {
                    return true;
                }
            }

            return false;
        }

        private static int[] ComputeCellGraphDistances(
            IReadOnlyList<bool> seedCells,
            Dual dual,
            int totalCellCount) {
            int[] distances = new int[Math.Max(0, totalCellCount)];
            for (int cellIndex = 0; cellIndex < distances.Length; cellIndex++) {
                distances[cellIndex] = int.MaxValue;
            }

            if (seedCells == null || dual?.Neighbourhood == null) {
                for (int cellIndex = 0; cellIndex < distances.Length; cellIndex++) {
                    distances[cellIndex] = 0;
                }

                return distances;
            }

            Queue<int> frontier = new();
            int seedCount = Math.Min(seedCells.Count, distances.Length);
            for (int cellIndex = 0; cellIndex < seedCount; cellIndex++) {
                if (!seedCells[cellIndex]) {
                    continue;
                }

                distances[cellIndex] = 0;
                frontier.Enqueue(cellIndex);
            }

            while (frontier.Count > 0) {
                int cellIndex = frontier.Dequeue();
                int[] neighbours = cellIndex >= 0 && cellIndex < dual.Neighbourhood.Length
                    ? dual.Neighbourhood[cellIndex]
                    : null;
                if (neighbours == null) {
                    continue;
                }

                int nextDistance = distances[cellIndex] + 1;
                for (int neighbourIndex = 0; neighbourIndex < neighbours.Length; neighbourIndex++) {
                    int neighbour = neighbours[neighbourIndex];
                    if (neighbour < 0 || neighbour >= distances.Length || distances[neighbour] <= nextDistance) {
                        continue;
                    }

                    distances[neighbour] = nextDistance;
                    frontier.Enqueue(neighbour);
                }
            }

            for (int cellIndex = 0; cellIndex < distances.Length; cellIndex++) {
                if (distances[cellIndex] == int.MaxValue) {
                    distances[cellIndex] = int.MaxValue - 1;
                }
            }

            return distances;
        }

        private static List<int> BuildOrderedCellPrefix(
            IReadOnlyList<int> distanceFromSubductionSeeds,
            IReadOnlyList<double> directSubductionInfluenceByCell,
            int totalCellCount) {
            List<int> orderedCells = new(Math.Max(0, totalCellCount));
            for (int cellIndex = 0; cellIndex < totalCellCount; cellIndex++) {
                orderedCells.Add(cellIndex);
            }

            orderedCells.Sort((left, right) => {
                int leftDistance = left < distanceFromSubductionSeeds.Count
                    ? distanceFromSubductionSeeds[left]
                    : int.MaxValue;
                int rightDistance = right < distanceFromSubductionSeeds.Count
                    ? distanceFromSubductionSeeds[right]
                    : int.MaxValue;
                int distanceComparison = leftDistance.CompareTo(rightDistance);
                if (distanceComparison != 0) {
                    return distanceComparison;
                }

                double leftInfluence = left < directSubductionInfluenceByCell.Count
                    ? directSubductionInfluenceByCell[left]
                    : 0d;
                double rightInfluence = right < directSubductionInfluenceByCell.Count
                    ? directSubductionInfluenceByCell[right]
                    : 0d;
                int influenceComparison = rightInfluence.CompareTo(leftInfluence);
                return influenceComparison != 0 ? influenceComparison : left.CompareTo(right);
            });

            return orderedCells;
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

        private static int ResolveSampleCellIndex(DirectAppliedMotionSample sample, Dual dual) {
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

        private static Double3 ResolveAnchor(int cellIndex, TransmittedAppliedMotionSample sample, Dual dual) {
            if (dual?.Cells != null &&
                cellIndex >= 0 &&
                cellIndex < dual.Cells.Length) {
                return dual.Cells[cellIndex].Centre.normalized;
            }

            Double3 position = sample?.Position ?? Double3.forward;
            return position.sqrMagnitude > Double3.kEpsilon
                ? position.normalized
                : Double3.forward;
        }

        private static Color ResolveAngleColor(Double3 anchor, Double3 tangentDirection) {
            Double3 safeAnchor = anchor.sqrMagnitude > Double3.kEpsilon
                ? anchor.normalized
                : Double3.forward;
            Double3 safeTangent = tangentDirection.sqrMagnitude > Double3.kEpsilon
                ? tangentDirection.normalized
                : Double3.right;

            Double3 north = Double3.up - (safeAnchor * Double3.Dot(Double3.up, safeAnchor));
            if (north.sqrMagnitude <= Double3.kEpsilon) {
                Double3 fallbackPole = Double3.forward - (safeAnchor * Double3.Dot(Double3.forward, safeAnchor));
                north = fallbackPole.sqrMagnitude > Double3.kEpsilon
                    ? fallbackPole
                    : Double3.right - (safeAnchor * Double3.Dot(Double3.right, safeAnchor));
            }

            north = north.normalized;
            Double3 east = Double3.Cross(safeAnchor, north);
            if (east.sqrMagnitude <= Double3.kEpsilon) {
                var (longitude, latitude) = Sphere.ToGeographic(safeAnchor);
                Double3 nudgedAnchor = Sphere.FromGeographic(latitude, longitude + 0.1d);
                east = nudgedAnchor - (safeAnchor * Double3.Dot(nudgedAnchor, safeAnchor));
            }

            east = east.normalized;
            double bearingRadians = Math.Atan2(
                Double3.Dot(safeTangent, east),
                Double3.Dot(safeTangent, north));
            if (bearingRadians < 0d) {
                bearingRadians += Math.PI * 2d;
            }

            float hue = (float)(bearingRadians / (Math.PI * 2d));
            Color color = Color.HSVToRGB(hue, 0.82f, 1f);
            color.a = ArrowAlpha;
            return color;
        }

        /// <summary>
        /// Appends a projected tangential surface arrow into an existing mesh buffer. Cluster direction
        /// markers and dense transmitted-motion field glyphs share this path so both obey the same
        /// sphere/Mollweide polyline splitting, map-side convention, and double-sided ribbon winding.
        /// The supplied direction must be a tangent vector owned by the supplied anchor's tangent plane.
        /// </summary>
        public static void AppendSurfaceArrow(
            MeshIndices indices,
            List<Color> colors,
            VisualizationContext visualization,
            Double3 anchor,
            Double3 tangentDirection,
            double displayAngleRadians,
            float lineWidth,
            Color color) {
            if (indices.Vertices == null ||
                indices.Triangles == null ||
                indices.Normals == null ||
                colors == null ||
                displayAngleRadians <= 1e-9d ||
                lineWidth <= Mathf.Epsilon) {
                return;
            }

            Double3 safeAnchor = anchor.sqrMagnitude > Double3.kEpsilon
                ? anchor.normalized
                : Double3.forward;
            Double3 safeDirection = Rotation.ProjectOntoTangent(tangentDirection, safeAnchor);
            if (safeDirection.sqrMagnitude <= Double3.kEpsilon) {
                return;
            }

            safeDirection = safeDirection.normalized;
            Double3 axis = Double3.Cross(safeAnchor, safeDirection);
            if (displayAngleRadians <= 1e-9d) {
                return;
            }

            if (axis.sqrMagnitude <= Double3.kEpsilon) {
                return;
            }

            axis = axis.normalized;
            int pathSegmentCount = ResolvePathSegmentCount(displayAngleRadians, visualization.IsMollweide);
            List<Double3> path = BuildArrowPath(safeAnchor, axis, displayAngleRadians, pathSegmentCount);
            ProjectedPolyline projected = VisualizationService.ProjectPolyline(
                visualization,
                path,
                new ProjectedShapeOptions(VisualizationLayer.Analysis));

            float arrowWorldLength = (float)(displayAngleRadians * visualization.SphereRadius);
            bool hasLastDrawnSegment = false;
            Vector3 lastDrawnStart = default;
            Vector3 lastDrawnEnd = default;
            for (int pieceIndex = 0; pieceIndex < projected.Pieces.Count; pieceIndex++) {
                IReadOnlyList<Vector3> vertices = projected.Pieces[pieceIndex].WorldVertices;
                for (int vertexIndex = 1; vertexIndex < vertices.Count; vertexIndex++) {
                    Vector3 start = vertices[vertexIndex - 1];
                    Vector3 end = vertices[vertexIndex];
                    if (!ShouldDrawProjectedSegment(start, end, visualization)) {
                        continue;
                    }

                    BuildRibbonSegment(indices, colors, start, end, lineWidth, visualization.IsMollweide, color);
                    hasLastDrawnSegment = true;
                    lastDrawnStart = start;
                    lastDrawnEnd = end;
                }
            }

            if (hasLastDrawnSegment) {
                BuildArrowHead(
                    indices,
                    colors,
                    lastDrawnStart,
                    lastDrawnEnd,
                    lineWidth,
                    visualization.IsMollweide,
                    color,
                    arrowWorldLength);
            }
        }

        private static void BuildArrow(
            MeshIndices indices,
            List<Color> colors,
            VisualizationContext visualization,
            ArrowGlyphSample sample,
            SupercontinentBreakupVisualizationOptions options,
            int resolution) {
            double displayScale = ResolveDisplayScale(
                sample.SpeedCmPerYear,
                sample.UseNormalizedDisplayLength,
                options);
            double displayAngleRadians = ResolveDisplayAngleRadians(options, displayScale, resolution);
            float arrowWorldLength = (float)(displayAngleRadians * visualization.SphereRadius);
            float lineWidth = ResolveLineWidth(visualization.SphereRadius, arrowWorldLength);
            AppendSurfaceArrow(
                indices,
                colors,
                visualization,
                sample.Anchor,
                sample.TangentDirection,
                displayAngleRadians,
                lineWidth,
                sample.Color);
        }

        private static bool ShouldDrawProjectedSegment(Vector3 start, Vector3 end, VisualizationContext visualization) {
            if (!IsFinite(start) || !IsFinite(end)) {
                return false;
            }

            if (!visualization.IsMollweide) {
                return true;
            }

            float jumpLimit = visualization.SphereRadius * MollweideProjectedJumpLimitFraction;
            return Vector3.Distance(start, end) <= jumpLimit;
        }

        private static bool IsFinite(Vector3 point) {
            return !(float.IsNaN(point.x) ||
                     float.IsNaN(point.y) ||
                     float.IsNaN(point.z) ||
                     float.IsInfinity(point.x) ||
                     float.IsInfinity(point.y) ||
                     float.IsInfinity(point.z));
        }

        private static double ResolveDisplayScale(
            double speedCmPerYear,
            bool useNormalizedDisplayLength,
            SupercontinentBreakupVisualizationOptions options) {
            if (useNormalizedDisplayLength) {
                return 1d;
            }

            if (options.ArrowLengthMode == SupercontinentBreakupArrowLengthMode.ScaledToReferenceSpeed) {
                double referenceSpeed = Math.Max(1e-6d, options.ArrowReferenceSpeedCmPerYear);
                return Math.Max(0d, Math.Min(speedCmPerYear / referenceSpeed, MaximumScaledArrowLengthMultiplier));
            }

            return 1d;
        }

        private static double ResolveDisplayAngleRadians(
            SupercontinentBreakupVisualizationOptions options,
            double displayScale,
            int resolution) {
            double normalizedLengthKm = ResolveAverageCellDiameterKm(resolution);
            return normalizedLengthKm * Math.Max(0d, displayScale) / Earth.RadiusKm;
        }

        private static double ResolveAverageCellDiameterKm(int resolution) {
            if (resolution <= 0) {
                return 0d;
            }

            int totalCellCount = Dual.NumberOfCells(resolution);
            if (totalCellCount <= 0) {
                return 0d;
            }

            // Use an equal-area-circle diameter so normalized arrows preserve one
            // resolution-safe average cell diameter as the mesh changes.
            double averageCellAreaKm2 = Earth.SurfaceAreaKm2 / totalCellCount;
            return 2d * Math.Sqrt(averageCellAreaKm2 / Math.PI);
        }

        private static float ResolveLineWidth(float sphereRadius, float arrowWorldLength) {
            float minimumWidth = sphereRadius * MinimumLineWidthFraction;
            float maximumWidth = sphereRadius * MaximumLineWidthFraction;
            return Mathf.Clamp(arrowWorldLength * ShaftWidthFractionOfArrowLength, minimumWidth, maximumWidth);
        }

        private static int ResolvePathSegmentCount(double displayAngleRadians, bool isMollweide) {
            if (!isMollweide) {
                return PathSegmentCount;
            }

            return Math.Max(
                MollweideMinimumPathSegmentCount,
                (int)Math.Ceiling(displayAngleRadians / MollweideMaxSegmentAngleRadians));
        }

        private static List<Double3> BuildArrowPath(
            Double3 anchor,
            Double3 axis,
            double displayAngleRadians,
            int pathSegmentCount) {
            int segmentCount = Math.Max(1, pathSegmentCount);
            List<Double3> path = new(segmentCount + 1);
            for (int segment = 0; segment <= segmentCount; segment++) {
                double t = segment / (double)segmentCount;
                path.Add(RotateAroundAxis(anchor, axis, displayAngleRadians * t));
            }

            return path;
        }

        private static Double3 RotateAroundAxis(Double3 point, Double3 axis, double radians) {
            double cos = Math.Cos(radians);
            double sin = Math.Sin(radians);
            return ((point * cos) +
                    (Double3.Cross(axis, point) * sin) +
                    (axis * Double3.Dot(axis, point) * (1d - cos))).normalized;
        }

        private static void BuildRibbonSegment(
            MeshIndices indices,
            List<Color> colors,
            Vector3 start,
            Vector3 end,
            float lineWidth,
            bool isMollweide,
            Color color) {
            Vector3 delta = end - start;
            if (delta.sqrMagnitude <= Mathf.Epsilon) {
                return;
            }

            Vector3 direction = delta.normalized;
            Vector3 normal = isMollweide
                ? Vector3.back
                : ((start + end) * 0.5f).normalized;
            Vector3 widthDirection = isMollweide
                ? new Vector3(-direction.y, direction.x, 0f).normalized
                : Vector3.Cross(normal, direction).normalized;
            if (widthDirection.sqrMagnitude <= Mathf.Epsilon) {
                return;
            }

            Vector3 offset = widthDirection * (lineWidth * 0.5f);
            AddDoubleSidedQuad(indices, colors, start + offset, start - offset, end + offset, end - offset, normal, color);
        }

        private static void BuildArrowHead(
            MeshIndices indices,
            List<Color> colors,
            IReadOnlyList<Vector3> vertices,
            float lineWidth,
            bool isMollweide,
            Color color,
            float arrowWorldLength) {
            if (vertices == null || vertices.Count < 2) {
                return;
            }

            Vector3 tip = vertices[vertices.Count - 1];
            Vector3 previous = vertices[vertices.Count - 2];
            BuildArrowHead(indices, colors, previous, tip, lineWidth, isMollweide, color, arrowWorldLength);
        }

        private static void BuildArrowHead(
            MeshIndices indices,
            List<Color> colors,
            Vector3 previous,
            Vector3 tip,
            float lineWidth,
            bool isMollweide,
            Color color,
            float arrowWorldLength) {
            Vector3 direction = tip - previous;
            if (direction.sqrMagnitude <= Mathf.Epsilon) {
                return;
            }

            direction.Normalize();
            Vector3 normal = isMollweide
                ? Vector3.back
                : tip.normalized;
            Vector3 widthDirection = isMollweide
                ? new Vector3(-direction.y, direction.x, 0f).normalized
                : Vector3.Cross(normal, direction).normalized;
            if (widthDirection.sqrMagnitude <= Mathf.Epsilon) {
                return;
            }

            float headLength = Mathf.Min(
                Mathf.Max(lineWidth * 2f, arrowWorldLength * ArrowHeadLengthFractionOfArrowLength),
                arrowWorldLength * 0.45f);
            float headWidth = Mathf.Max(lineWidth * 1.8f, arrowWorldLength * ArrowHeadWidthFractionOfArrowLength);
            if (headLength <= Mathf.Epsilon || headWidth <= Mathf.Epsilon) {
                return;
            }

            Vector3 baseCenter = tip - direction * headLength;
            Vector3 baseLeft = baseCenter + widthDirection * headWidth * 0.5f;
            Vector3 baseRight = baseCenter - widthDirection * headWidth * 0.5f;
            if (!isMollweide) {
                float tipRadius = tip.magnitude;
                baseLeft = baseLeft.normalized * tipRadius;
                baseRight = baseRight.normalized * tipRadius;
            }

            AddDoubleSidedTriangle(indices, colors, tip, baseRight, baseLeft, normal, color);
        }

        private static void AddDoubleSidedQuad(
            MeshIndices indices,
            List<Color> colors,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 d,
            Vector3 normal,
            Color color) {
            int baseIndex = indices.Vertices.Count;
            indices.Vertices.Add(a);
            indices.Vertices.Add(b);
            indices.Vertices.Add(c);
            indices.Vertices.Add(d);
            for (int index = 0; index < 4; index++) {
                indices.Normals.Add(normal);
                colors.Add(color);
            }

            indices.Triangles.Add(baseIndex);
            indices.Triangles.Add(baseIndex + 2);
            indices.Triangles.Add(baseIndex + 1);
            indices.Triangles.Add(baseIndex + 1);
            indices.Triangles.Add(baseIndex + 2);
            indices.Triangles.Add(baseIndex + 3);
            indices.Triangles.Add(baseIndex);
            indices.Triangles.Add(baseIndex + 1);
            indices.Triangles.Add(baseIndex + 2);
            indices.Triangles.Add(baseIndex + 1);
            indices.Triangles.Add(baseIndex + 3);
            indices.Triangles.Add(baseIndex + 2);
        }

        private static void AddDoubleSidedTriangle(
            MeshIndices indices,
            List<Color> colors,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 normal,
            Color color) {
            int baseIndex = indices.Vertices.Count;
            indices.Vertices.Add(a);
            indices.Vertices.Add(b);
            indices.Vertices.Add(c);
            indices.Normals.Add(normal);
            indices.Normals.Add(normal);
            indices.Normals.Add(normal);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            indices.Triangles.Add(baseIndex);
            indices.Triangles.Add(baseIndex + 2);
            indices.Triangles.Add(baseIndex + 1);
            indices.Triangles.Add(baseIndex);
            indices.Triangles.Add(baseIndex + 1);
            indices.Triangles.Add(baseIndex + 2);
        }

        private readonly struct ArrowGlyphSample {
            public ArrowGlyphSample(
                Double3 anchor,
                Double3 tangentDirection,
                double speedCmPerYear,
                bool useNormalizedDisplayLength,
                Color color) {
                Anchor = anchor;
                TangentDirection = tangentDirection;
                SpeedCmPerYear = speedCmPerYear;
                UseNormalizedDisplayLength = useNormalizedDisplayLength;
                Color = color;
            }

            public Double3 Anchor { get; }

            public Double3 TangentDirection { get; }

            public double SpeedCmPerYear { get; }

            public bool UseNormalizedDisplayLength { get; }

            public Color Color { get; }
        }

        private readonly struct ArrowSelection {
            public ArrowSelection(List<ArrowGlyphSample> drawableSamples, ArrowSelectionStats stats) {
                DrawableSamples = drawableSamples ?? new List<ArrowGlyphSample>();
                Stats = stats;
            }

            public List<ArrowGlyphSample> DrawableSamples { get; }

            public ArrowSelectionStats Stats { get; }
        }

        private readonly struct CellOrderingData {
            public CellOrderingData(int[] distanceFromSubductionSeeds, bool usedSubductionSeedCells) {
                DistanceFromSubductionSeeds = distanceFromSubductionSeeds ?? Array.Empty<int>();
                UsedSubductionSeedCells = usedSubductionSeedCells;
            }

            public int[] DistanceFromSubductionSeeds { get; }

            public bool UsedSubductionSeedCells { get; }
        }

        public readonly struct ArrowSelectionStats {
            public ArrowSelectionStats(
                int totalCellCount,
                int eligibleCellCount,
                int requestedCellCount,
                int selectedCellCount,
                int drawableArrowCount,
                int hiddenZeroMagnitudeCellCount,
                int directionlessZeroMagnitudeCellCount,
                int missingSampleCellCount,
                bool usedSubductionSeedCells,
                bool restrictedToOceanicCrust,
                bool hasPlanetMaterialData) {
                TotalCellCount = totalCellCount;
                EligibleCellCount = eligibleCellCount;
                RequestedCellCount = requestedCellCount;
                SelectedCellCount = selectedCellCount;
                DrawableArrowCount = drawableArrowCount;
                HiddenZeroMagnitudeCellCount = hiddenZeroMagnitudeCellCount;
                DirectionlessZeroMagnitudeCellCount = directionlessZeroMagnitudeCellCount;
                MissingSampleCellCount = missingSampleCellCount;
                UsedSubductionSeedCells = usedSubductionSeedCells;
                RestrictedToOceanicCrust = restrictedToOceanicCrust;
                HasPlanetMaterialData = hasPlanetMaterialData;
            }

            public int TotalCellCount { get; }

            public int EligibleCellCount { get; }

            public int RequestedCellCount { get; }

            public int SelectedCellCount { get; }

            public int DrawableArrowCount { get; }

            public int HiddenZeroMagnitudeCellCount { get; }

            public int DirectionlessZeroMagnitudeCellCount { get; }

            public int MissingSampleCellCount { get; }

            public bool UsedSubductionSeedCells { get; }

            public bool RestrictedToOceanicCrust { get; }

            public bool HasPlanetMaterialData { get; }
        }
    }
}
