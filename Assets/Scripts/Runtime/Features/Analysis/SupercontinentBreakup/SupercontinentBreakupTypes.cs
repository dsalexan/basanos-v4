using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.AppliedMotion;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    public static class SupercontinentBreakupAnalysisDefaults {
        public const double MinimumCompositionInfluence = 0.0d;
        public const double MaximumCompositionInfluence = 8.0d;
        public const double DefaultCompositionInfluence = 1.0d;
        public const double CompositionInfluenceStep = 0.1d;
        public const double DefaultMinimumInterfaceRelativeMotionCmPerYear = 0.20d;
        public const double DefaultCompositionDeltaDirectionThresholdDegrees = 15.0d;
        public const double DefaultCompositionDeltaFillMinimumVectorDeltaCmPerYear = 0.05d;

        public static double NormalizeCompositionInfluence(double influence) {
            if (double.IsNaN(influence) || double.IsInfinity(influence)) {
                return DefaultCompositionInfluence;
            }

            double clamped = Math.Clamp(
                influence,
                MinimumCompositionInfluence,
                MaximumCompositionInfluence);
            return Math.Round(clamped / CompositionInfluenceStep) * CompositionInfluenceStep;
        }
    }

    public enum SupercontinentBreakupBreakupStyle {
        Weak = 0,
        Divergent = 1,
        Shearing = 2,
        Compressive = 3,
        MixedOblique = 4
    }

    [Serializable]
    public sealed class SupercontinentBreakupSubductionZoneConvergenceEntry {
        public string SourceId;

        public string SourceLabel;

        public double AuthoredConvergenceRateCmPerYear;

        public double ConfiguredConvergenceRateCmPerYear;

        public bool UsesAnalysisOverride =>
            Math.Abs(ConfiguredConvergenceRateCmPerYear - AuthoredConvergenceRateCmPerYear) > 1e-6d;
    }

    /// <summary>
    /// Whole-planet Supercontinent Breakup settings.
    /// This phase builds one transmitted field and exposes transmitted-field plus
    /// neighboring-cell interface diagnostics.
    /// </summary>
    public sealed class SupercontinentBreakupAnalysisSettings : IAnalysisSettings {
        private TransmittedAppliedMotionAnalysisLevel _transmissionAnalysisLevel =
            TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel;
        private double _transmissionCompositionInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence;
        private double _transmissionRheologyRetentionMinimum =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum;
        private double _transmissionRheologyRetentionMaximum =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum;
        public bool IncludeSourceSummaries { get; set; }

        public TransmittedAppliedMotionAnalysisLevel TransmissionAnalysisLevel {
            get => TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(_transmissionAnalysisLevel);
            set => _transmissionAnalysisLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(value);
        }

        public double TransmissionCompositionInfluence {
            get => SupercontinentBreakupAnalysisDefaults.NormalizeCompositionInfluence(_transmissionCompositionInfluence);
            set => _transmissionCompositionInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeCompositionInfluence(value);
        }

        public double TransmissionRheologyRetentionMinimum {
            get => TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMinimum(
                _transmissionRheologyRetentionMinimum,
                _transmissionRheologyRetentionMaximum);
            set => _transmissionRheologyRetentionMinimum = value;
        }

        public double TransmissionRheologyRetentionMaximum {
            get => TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMaximum(
                _transmissionRheologyRetentionMinimum,
                _transmissionRheologyRetentionMaximum);
            set => _transmissionRheologyRetentionMaximum = value;
        }

        public bool ConsiderMaterialCompositionInTransmission {
            get => TransmissionAnalysisLevel != TransmittedAppliedMotionAnalysisLevel.TopologyOnly &&
                   TransmissionCompositionInfluence > 0d;
            set {
                TransmissionAnalysisLevel = value
                    ? TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel
                    : TransmittedAppliedMotionAnalysisLevel.TopologyOnly;
                TransmissionCompositionInfluence = value
                    ? SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence
                    : SupercontinentBreakupAnalysisDefaults.MinimumCompositionInfluence;
            }
        }

        public double MinimumInterfaceRelativeMotionCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumInterfaceRelativeMotionCmPerYear;

        public bool RunCompositionDeltaDiagnostic { get; set; }

        public double CompositionDeltaDirectionThresholdDegrees { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaDirectionThresholdDegrees;

        public double CompositionDeltaFillMinimumVectorDeltaCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaFillMinimumVectorDeltaCmPerYear;

        public List<SupercontinentBreakupSubductionZoneConvergenceEntry> SubductionZoneConvergenceEntries { get; set; } =
            new();
    }

    public enum SupercontinentBreakupArrowLengthMode {
        Normalized = 0,
        ScaledToReferenceSpeed = 1
    }

    /// <summary>
    /// View-only options for Supercontinent Breakup surface and glyph overlays.
    /// </summary>
    public sealed class SupercontinentBreakupVisualizationOptions {
        public const double MinimumArrowCellPercentage = 20d;

        public const double MaximumArrowCellPercentage = 100d;

        public bool ShowCompositionDeltaFills { get; set; }

        public bool ShowPlanetTransmittedMotionArrows { get; set; } = true;

        public bool ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly { get; set; }

        public bool ShowZeroMagnitudeTransmittedMotionArrows { get; set; } = true;

        public SupercontinentBreakupArrowLengthMode ArrowLengthMode { get; set; } =
            SupercontinentBreakupArrowLengthMode.Normalized;

        public double ArrowReferenceSpeedCmPerYear { get; set; } = 5.0d;

        public double ArrowCellPercentage { get; set; } = MinimumArrowCellPercentage;

        public bool ShouldShowZeroMagnitudeTransmittedMotionArrows =>
            ShowZeroMagnitudeTransmittedMotionArrows &&
            ArrowLengthMode == SupercontinentBreakupArrowLengthMode.Normalized;

        public static double ClampArrowCellPercentage(double percentage) {
            return Math.Clamp(percentage, MinimumArrowCellPercentage, MaximumArrowCellPercentage);
        }

        public static int ResolveArrowCapCount(int eligibleCellCount, double arrowCellPercentage) {
            if (eligibleCellCount <= 0) {
                return 0;
            }

            double clampedPercentage = ClampArrowCellPercentage(arrowCellPercentage);
            return Math.Max(0, (int)Math.Ceiling(eligibleCellCount * clampedPercentage / 100d));
        }
    }

    public sealed class SupercontinentBreakupPerCellReadout {
        public int CellIndex { get; set; } = -1;

        public double CellAreaKm2 { get; set; }

        public Double3 CellCentreDirection { get; set; } = Double3.zero;

        public Double3 TransmittedMotionCmPerYear { get; set; } = Double3.zero;

        public double TransmittedMotionMagnitudeCmPerYear { get; set; }

        public Double3 TransmittedMotionDirection { get; set; } = Double3.zero;

        public bool IsOceanic { get; set; }

        public bool HasMaterialData { get; set; }

        public string DiagnosticStatus { get; set; }
    }

    public sealed class SupercontinentBreakupPerInterfaceReadout {
        public int InterfaceId { get; set; } = -1;

        public int FirstCellIndex { get; set; } = -1;

        public int FirstEdgeSlot { get; set; } = -1;

        public int SecondCellIndex { get; set; } = -1;

        public int SecondEdgeSlot { get; set; } = -1;

        public double InterfaceLengthKm { get; set; }

        public Double3 InterfaceMidpointDirection { get; set; } = Double3.zero;

        public Double3 RelativeMotionCmPerYear { get; set; } = Double3.zero;

        public double RelativeMotionMagnitudeCmPerYear { get; set; }

        public bool IsMeaningfulRelativeMotion { get; set; }

        public double SeparatingComponentCmPerYear { get; set; }

        public double ConvergingComponentCmPerYear { get; set; }

        public double ShearComponentCmPerYear { get; set; }

        public SupercontinentBreakupBreakupStyle DominantStyle { get; set; } =
            SupercontinentBreakupBreakupStyle.Weak;

        public bool HasMaterialData { get; set; }

        public bool IsOceanicInterface { get; set; }

        public string DiagnosticStatus { get; set; }
    }

    public sealed class SupercontinentBreakupCompositionDeltaDiagnostic {
        public bool Available { get; set; }

        public string DiagnosticStatus { get; set; }

        public TransmittedAppliedMotionAnalysisLevel BaselineAnalysisLevel { get; set; } =
            TransmittedAppliedMotionAnalysisLevel.TopologyOnly;

        public TransmittedAppliedMotionAnalysisLevel ComparedAnalysisLevel { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel;

        public double UniformCompositionInfluence { get; set; }

        public double ComparedCompositionInfluence { get; set; }

        public double BaselineRheologyRetentionMinimum { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum;

        public double BaselineRheologyRetentionMaximum { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum;

        public double ComparedRheologyRetentionMinimum { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum;

        public double ComparedRheologyRetentionMaximum { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum;

        public int ComparedCellCount { get; set; }

        public int DirectionComparableCellCount { get; set; }

        public double DirectionChangeThresholdDegrees { get; set; }

        public int DirectionChangedCellCount { get; set; }

        public double MeanVectorDeltaCmPerYear { get; set; }

        public double PeakVectorDeltaCmPerYear { get; set; }

        public double FillMinimumVectorDeltaCmPerYear { get; set; }

        public int FilledCellCount { get; set; }

        public List<int> FilledCellIndices { get; set; } = new();
    }

    public sealed class SupercontinentBreakupSummary {
        public int AnalyzedCellCount { get; set; }

        public int MaterialUnavailableCellCount { get; set; }

        public double AverageCellAreaKm2 { get; set; }

        public int PlanetMaterialCellCount { get; set; }

        public int PlanetOceanicCellCount { get; set; }

        public bool HasPlanetMaterialData { get; set; }

        public bool HasPlanetTransmittedField { get; set; }

        public int PlanetDirectSourceCount { get; set; }

        public int PlanetDirectSeedSampleCount { get; set; }

        public int PlanetTransmittedSampleCount { get; set; }

        public int PlanetTransmittedContributingSampleCount { get; set; }

        public double PlanetTransmittedMeanSpeedCmPerYear { get; set; }

        public double PlanetTransmittedPeakSpeedCmPerYear { get; set; }

        public int PlanetTransmittedPropagationCellCount { get; set; }

        public int PlanetTransmittedMissingMediumCellCount { get; set; }

        public int IdentifiedSubductionZoneCount { get; set; }

        public int ConfiguredSubductionZoneOverrideCount { get; set; }

        public double MinimumInterfaceRelativeMotionCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumInterfaceRelativeMotionCmPerYear;

        public bool PlanetTransmittedConsideredComposition { get; set; } = true;

        public TransmittedAppliedMotionAnalysisLevel PlanetTransmittedAnalysisLevel { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel;

        public double PlanetTransmittedCompositionInfluence { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence;

        public double PlanetTransmittedRheologyRetentionMinimum { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum;

        public double PlanetTransmittedRheologyRetentionMaximum { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum;

        public bool CompositionDeltaDiagnosticRequested { get; set; }

        public bool HasCompositionDeltaDiagnostic { get; set; }

        public string PlanetTransmittedFieldDiagnostic { get; set; }

        public double PlanetOceanicCellShare =>
            HasPlanetMaterialData && PlanetMaterialCellCount > 0
                ? PlanetOceanicCellCount / (double)PlanetMaterialCellCount
                : 0d;
    }

    /// <summary>
    /// Result envelope for the whole-planet Supercontinent Breakup shell.
    /// The planet transmitted field remains a run artifact, and neighboring-cell
    /// interface diagnostics are derived directly from that field.
    /// </summary>
    public sealed class SupercontinentBreakupAnalysisResult : IAnalysisResult {
        public bool Success { get; set; }

        public string ErrorMessage { get; set; }

        public SupercontinentBreakupSummary Summary { get; set; } = new();

        public List<SupercontinentBreakupPerCellReadout> PerCellReadouts { get; set; } = new();

        public List<SupercontinentBreakupPerInterfaceReadout> PerInterfaceReadouts { get; set; } = new();

        public List<SupercontinentBreakupSubductionZoneConvergenceEntry> ConfiguredSubductionZones { get; set; } =
            new();

        public SupercontinentBreakupCompositionDeltaDiagnostic CompositionDeltaDiagnostic { get; set; }

        public TransmittedAppliedMotionResult PlanetTransmittedMotionField { get; set; }
    }
}
