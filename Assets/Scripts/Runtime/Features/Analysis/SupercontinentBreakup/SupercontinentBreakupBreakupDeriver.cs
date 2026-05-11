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

            result.PerInterfaceReadouts.AddRange(BuildGlobalInterfaceReadouts(
                dual,
                context.Resolution,
                planetQuery,
                hasPlanetMaterialData,
                transmittedMotionByCell,
                ResolveMinimumInterfaceRelativeMotionCmPerYear(settings)));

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
                    IsOceanic = hasMaterial && cellMaterial.IsOceanic,
                    HasMaterialData = hasMaterial,
                    DiagnosticStatus = transmittedMotionByCell.ContainsKey(cellIndex)
                        ? "Transmitted sample available"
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
            double minimumInterfaceRelativeMotionCmPerYear) {
            List<SupercontinentBreakupPerInterfaceReadout> interfaces = new();
            if (dual?.Cells == null || dual.Neighbourhood == null) {
                return interfaces;
            }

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

                    Double3 midpoint = (dual.Cells[firstCellIndex].Centre + dual.Cells[secondCellIndex].Centre).normalized;
                    Double3 firstMotion = transmittedMotionByCell.TryGetValue(firstCellIndex, out MotionSample fMotion)
                        ? Rotation.TransportTangentVector(
                            fMotion.MotionCmPerYear,
                            fMotion.Anchor,
                            midpoint)
                        : Double3.zero;
                    Double3 secondMotion = transmittedMotionByCell.TryGetValue(secondCellIndex, out MotionSample sMotion)
                        ? Rotation.TransportTangentVector(
                            sMotion.MotionCmPerYear,
                            sMotion.Anchor,
                            midpoint)
                        : Double3.zero;
                    Double3 relativeMotion = secondMotion - firstMotion;

                    Double3 connectionDirection = ResolveConnectionDirection(
                        dual.Cells[firstCellIndex].Centre.normalized,
                        dual.Cells[secondCellIndex].Centre.normalized,
                        midpoint);
                    Double3 relativeTangential = Rotation.ProjectOntoTangent(relativeMotion, midpoint);
                    double normalComponent = Double3.Dot(relativeTangential, connectionDirection);
                    double separating = Math.Max(0d, normalComponent);
                    double converging = Math.Max(0d, -normalComponent);
                    Double3 shearVector = relativeTangential - (connectionDirection * normalComponent);
                    double shear = shearVector.magnitude;
                    double relativeMotionMagnitudeCmPerYear = relativeTangential.magnitude;
                    bool isMeaningfulRelativeMotion =
                        relativeMotionMagnitudeCmPerYear >= minimumInterfaceRelativeMotionCmPerYear;
                    SupercontinentBreakupBreakupStyle style = ResolveBreakupStyle(
                        separating,
                        converging,
                        shear,
                        relativeMotionMagnitudeCmPerYear,
                        minimumInterfaceRelativeMotionCmPerYear);
                    bool firstHasMaterial = TryGetMaterial(planetQuery, hasPlanetMaterialData, firstCellIndex, out MaterialData firstMaterial);
                    bool secondHasMaterial = TryGetMaterial(planetQuery, hasPlanetMaterialData, secondCellIndex, out MaterialData secondMaterial);
                    bool hasMaterialData = firstHasMaterial && secondHasMaterial;
                    interfaces.Add(new SupercontinentBreakupPerInterfaceReadout {
                        InterfaceId = interfaces.Count,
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
                        SeparatingComponentCmPerYear = separating,
                        ConvergingComponentCmPerYear = converging,
                        ShearComponentCmPerYear = shear,
                        DominantStyle = style,
                        HasMaterialData = hasMaterialData,
                        IsOceanicInterface = firstHasMaterial && secondHasMaterial &&
                                             firstMaterial.IsOceanic && secondMaterial.IsOceanic,
                        DiagnosticStatus = !isMeaningfulRelativeMotion
                            ? $"Weak relative transmitted motion below {minimumInterfaceRelativeMotionCmPerYear:F2} cm/yr threshold"
                            : relativeTangential.magnitude > WeakSignalEpsilonCmPerYear
                                ? "Relative transmitted motion resolved"
                                : "Weak relative transmitted motion"
                    });
                }
            }

            return interfaces;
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

        private static SupercontinentBreakupBreakupStyle ResolveBreakupStyle(
            double separating,
            double converging,
            double shear,
            double relativeMotionMagnitudeCmPerYear,
            double minimumInterfaceRelativeMotionCmPerYear) {
            double strongest = Math.Max(Math.Max(separating, converging), shear);
            if (relativeMotionMagnitudeCmPerYear < minimumInterfaceRelativeMotionCmPerYear ||
                strongest <= WeakSignalEpsilonCmPerYear) {
                return SupercontinentBreakupBreakupStyle.Weak;
            }

            bool divergent = separating >= strongest * 0.65d;
            bool compressive = converging >= strongest * 0.65d;
            bool shearing = shear >= strongest * 0.65d;
            if ((divergent ? 1 : 0) + (compressive ? 1 : 0) + (shearing ? 1 : 0) > 1) {
                return SupercontinentBreakupBreakupStyle.MixedOblique;
            }

            if (divergent) {
                return SupercontinentBreakupBreakupStyle.Divergent;
            }

            if (compressive) {
                return SupercontinentBreakupBreakupStyle.Compressive;
            }

            return shearing
                ? SupercontinentBreakupBreakupStyle.Shearing
                : SupercontinentBreakupBreakupStyle.MixedOblique;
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
                return Rotation.ProjectOntoTangent(secondDirection - firstDirection, midpoint).normalized;
            }

            Double3 tangent = Double3.Cross(connectingPlaneNormal.normalized, midpoint);
            return tangent.sqrMagnitude > Double3.kEpsilon
                ? tangent.normalized
                : Rotation.ProjectOntoTangent(secondDirection - firstDirection, midpoint).normalized;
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
