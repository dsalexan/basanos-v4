using System;

using Basanos.Runtime.Planet;
using Basanos.Utilities.Planet;

namespace Basanos.Runtime.Features.Kinematics.AppliedMotion {
    /// <summary>
    /// Names the policy layer that supplied an interface retention value so propagation and readouts can
    /// report whether an interface was neutral, subtype-weighted, or rheology-weighted.
    /// </summary>
    public enum TransmittedAppliedMotionMaterialRetentionBasis {
        /// <summary>No material distinction was applied; the interface uses neutral topology-only retention.</summary>
        NeutralTopology = 0,

        /// <summary>Retention came from Level 2 material subtype pairing such as craton/craton or oceanic/oceanic.</summary>
        Level2Subtype = 1,

        /// <summary>One or both cells lacked a recognized material class, so the policy fell back safely.</summary>
        UnknownMaterialClass = 2,

        /// <summary>Retention came from Level 3 paired rheology properties and contrast penalties.</summary>
        Level3Rheology = 3,

        /// <summary>Level 3 was requested, but usable rheology data was missing and the Level 2 baseline was used.</summary>
        Level3SubtypeFallback = 4
    }

    /// <summary>
    /// Immutable result of evaluating material transmission across one neighboring-cell interface.
    /// Retention is the geological/material modifier; topological weight remains the graph conductance.
    /// </summary>
    public readonly struct TransmittedAppliedMotionMaterialRetention {
        public TransmittedAppliedMotionMaterialRetention(
            TransmittedAppliedMotionAnalysisLevel analysisLevel,
            TransmittedAppliedMotionMaterialRetentionBasis basis,
            double topologicalWeight,
            double materialRetention,
            double materialCompositionInfluence,
            double rheologyRetentionMinimum,
            double rheologyRetentionMaximum,
            bool hasKnownMaterialClass,
            bool hasUsableRheologyData,
            string diagnosticStatus) {
            AnalysisLevel = TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(analysisLevel);
            Basis = basis;
            TopologicalWeight = Math.Max(0d, topologicalWeight);
            MaterialRetention = Math.Clamp(materialRetention, 0d, 1d);
            MaterialCompositionInfluence =
                TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                    AnalysisLevel,
                    materialCompositionInfluence);
            RheologyRetentionMinimum =
                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMinimum(
                    rheologyRetentionMinimum,
                    rheologyRetentionMaximum);
            RheologyRetentionMaximum =
                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMaximum(
                    rheologyRetentionMinimum,
                    rheologyRetentionMaximum);
            HasKnownMaterialClass = hasKnownMaterialClass;
            HasUsableRheologyData = hasUsableRheologyData;
            DiagnosticStatus = diagnosticStatus;
        }

        /// <summary>Resolved analysis level after execution-profile fallback and validation.</summary>
        public TransmittedAppliedMotionAnalysisLevel AnalysisLevel { get; }

        /// <summary>Policy layer that supplied the retention value.</summary>
        public TransmittedAppliedMotionMaterialRetentionBasis Basis { get; }

        /// <summary>Topology conductance across the interface before material retention is applied.</summary>
        public double TopologicalWeight { get; }

        /// <summary>Material retention in the range 0..1; higher values preserve more transmitted motion.</summary>
        public double MaterialRetention { get; }

        /// <summary>Combined pairwise coupling used by consumers that need a single conductance-like value.</summary>
        public double EffectivePairwiseCoupling => TopologicalWeight * MaterialRetention;

        /// <summary>Resolved material-composition influence after analysis-level gating.</summary>
        public double MaterialCompositionInfluence { get; }

        /// <summary>Resolved minimum clamp for Level 3 rheology retention.</summary>
        public double RheologyRetentionMinimum { get; }

        /// <summary>Resolved maximum clamp for Level 3 rheology retention.</summary>
        public double RheologyRetentionMaximum { get; }

        /// <summary>True when both sides have recognized crustal/material classification.</summary>
        public bool HasKnownMaterialClass { get; }

        /// <summary>True when both sides provide the rheology fields required for Level 3 weighting.</summary>
        public bool HasUsableRheologyData { get; }

        /// <summary>Human-readable explanation suitable for diagnostics and analysis readouts.</summary>
        public string DiagnosticStatus { get; }

        /// <summary>
        /// Builds the neutral retention result used when topology-only analysis is selected or material
        /// composition influence is disabled.
        /// </summary>
        public static TransmittedAppliedMotionMaterialRetention Neutral(
            TransmittedAppliedMotionAnalysisLevel analysisLevel,
            double materialCompositionInfluence,
            double rheologyRetentionMinimum,
            double rheologyRetentionMaximum,
            string diagnosticStatus = null) {
            return new TransmittedAppliedMotionMaterialRetention(
                analysisLevel,
                TransmittedAppliedMotionMaterialRetentionBasis.NeutralTopology,
                TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance,
                TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention,
                materialCompositionInfluence,
                rheologyRetentionMinimum,
                rheologyRetentionMaximum,
                hasKnownMaterialClass: true,
                hasUsableRheologyData: false,
                diagnosticStatus ?? "Neutral topology-only interface retention.");
        }
    }

    /// <summary>
    /// Shared material-retention policy for transmitted applied motion. Propagation uses the numeric
    /// retention, while diagnostics and higher-level analyses use the basis/status fields to explain it.
    /// </summary>
    public static class TransmittedAppliedMotionMaterialRetentionHelper {
        /// <summary>
        /// Evaluates retention using a normalized execution profile so direct callers inherit the same
        /// defaults and clamps as the propagation service.
        /// </summary>
        public static TransmittedAppliedMotionMaterialRetention Evaluate(
            MaterialData left,
            MaterialData right,
            TransmittedAppliedMotionExecutionProfile executionProfile) {
            TransmittedAppliedMotionExecutionProfile normalized =
                TransmittedAppliedMotionExecutionProfile.CreateNormalizedForExecution(executionProfile);
            return Evaluate(
                left,
                right,
                normalized.AnalysisLevel,
                normalized.MaterialCompositionInfluence,
                normalized.RheologyRetentionMinimum,
                normalized.RheologyRetentionMaximum);
        }

        /// <summary>
        /// Evaluates the material-retention contract for one interface. The method preserves the existing
        /// Level 1/2/3 execution semantics while returning enough diagnostic state for readouts.
        /// </summary>
        public static TransmittedAppliedMotionMaterialRetention Evaluate(
            MaterialData left,
            MaterialData right,
            TransmittedAppliedMotionAnalysisLevel analysisLevel,
            double materialCompositionInfluence,
            double rheologyRetentionMinimum,
            double rheologyRetentionMaximum) {
            TransmittedAppliedMotionAnalysisLevel resolvedAnalysisLevel =
                TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(analysisLevel);
            double effectiveInfluence =
                TransmittedAppliedMotionExecutionProfile.ResolveEffectiveMaterialCompositionInfluence(
                    resolvedAnalysisLevel,
                    materialCompositionInfluence);
            double resolvedRheologyMinimum =
                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMinimum(
                    rheologyRetentionMinimum,
                    rheologyRetentionMaximum);
            double resolvedRheologyMaximum =
                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMaximum(
                    rheologyRetentionMinimum,
                    rheologyRetentionMaximum);

            if (resolvedAnalysisLevel == TransmittedAppliedMotionAnalysisLevel.TopologyOnly ||
                effectiveInfluence <= 0d) {
                return TransmittedAppliedMotionMaterialRetention.Neutral(
                    resolvedAnalysisLevel,
                    effectiveInfluence,
                    resolvedRheologyMinimum,
                    resolvedRheologyMaximum,
                    "Level 1 neutral topology-only interface retention.");
            }

            bool hasKnownMaterialClass = HasKnownMaterialClass(left) && HasKnownMaterialClass(right);
            if (resolvedAnalysisLevel == TransmittedAppliedMotionAnalysisLevel.SimpleCompositionRetention) {
                double subtypeRetention = ResolveLevel2SubtypeRetention(left, right);
                double retention = ScaleCompositionValue(
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention,
                    subtypeRetention,
                    effectiveInfluence,
                    TransmittedAppliedMotionMediumDefaults.Level2MinimumRetention,
                    TransmittedAppliedMotionMediumDefaults.Level2MaximumRetention);
                return new TransmittedAppliedMotionMaterialRetention(
                    resolvedAnalysisLevel,
                    hasKnownMaterialClass
                        ? TransmittedAppliedMotionMaterialRetentionBasis.Level2Subtype
                        : TransmittedAppliedMotionMaterialRetentionBasis.UnknownMaterialClass,
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance,
                    retention,
                    effectiveInfluence,
                    resolvedRheologyMinimum,
                    resolvedRheologyMaximum,
                    hasKnownMaterialClass,
                    hasUsableRheologyData: false,
                    hasKnownMaterialClass
                        ? "Level 2 subtype material retention."
                        : "Unknown material class; retention falls back to the neutral Level 1 value.");
            }

            return EvaluateLevel3RheologyRetention(
                left,
                right,
                effectiveInfluence,
                resolvedRheologyMinimum,
                resolvedRheologyMaximum,
                hasKnownMaterialClass);
        }

        /// <summary>
        /// Maps paired material classes to the Level 2 retention baseline before composition influence is
        /// applied. Unknown classes intentionally return the neutral-safe fallback.
        /// </summary>
        public static double ResolveLevel2SubtypeRetention(MaterialData left, MaterialData right) {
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

        /// <summary>
        /// Checks only the categorical material fields required by the Level 2 subtype table.
        /// </summary>
        public static bool HasKnownMaterialClass(MaterialData material) {
            if (!Enum.IsDefined(typeof(CrustalBasementType), material.CrustalBasement)) {
                return false;
            }

            return material.CrustalBasement != CrustalBasementType.Continental ||
                   Enum.IsDefined(typeof(ContinentalKind), material.ContinentalKind);
        }

        /// <summary>
        /// Checks the numeric rheology fields required for Level 3 weighting. Missing or zero-valued
        /// properties force an explicit Level 2 fallback rather than fabricating precision.
        /// </summary>
        public static bool HasUsableRheologyData(MaterialData material) {
            return material.CrustThickness > 0f &&
                material.RigidUpperMantleThickness > 0f &&
                material.Temperature > 0f &&
                material.OpeningTensileStrength > 0f &&
                material.Cohesion > 0f &&
                material.NormalStiffness > 0f &&
                material.TangentialStiffness > 0f;
        }

        /// <summary>
        /// Builds Level 3 retention by starting from the Level 2 material baseline, then adjusting it by
        /// paired preservation and cross-interface rheology contrast when both sides have usable data.
        /// </summary>
        private static TransmittedAppliedMotionMaterialRetention EvaluateLevel3RheologyRetention(
            MaterialData left,
            MaterialData right,
            double materialCompositionInfluence,
            double rheologyRetentionMinimum,
            double rheologyRetentionMaximum,
            bool hasKnownMaterialClass) {
            double level2Baseline = ResolveLevel2SubtypeRetention(left, right);
            if (IsCratonStableContinentalTransition(left, right)) {
                level2Baseline = Math.Max(
                    level2Baseline,
                    TransmittedAppliedMotionMediumDefaults.Level3CratonStableContinentalTransitionRetention);
            }

            bool hasUsableRheologyData = HasUsableRheologyData(left) && HasUsableRheologyData(right);
            if (!hasUsableRheologyData) {
                double fallbackRetention = ScaleCompositionValue(
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention,
                    level2Baseline,
                    materialCompositionInfluence,
                    rheologyRetentionMinimum,
                    rheologyRetentionMaximum);
                return new TransmittedAppliedMotionMaterialRetention(
                    TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention,
                    hasKnownMaterialClass
                        ? TransmittedAppliedMotionMaterialRetentionBasis.Level3SubtypeFallback
                        : TransmittedAppliedMotionMaterialRetentionBasis.UnknownMaterialClass,
                    TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance,
                    fallbackRetention,
                    materialCompositionInfluence,
                    rheologyRetentionMinimum,
                    rheologyRetentionMaximum,
                    hasKnownMaterialClass,
                    hasUsableRheologyData,
                    hasKnownMaterialClass
                        ? "Level 3 lacked usable paired rheology properties; retention falls back to the Level 2 subtype baseline."
                        : "Unknown material class; Level 3 retention falls back to the neutral Level 1 value.");
            }

            RheologyRetentionProfile leftProfile = ResolveRheologyRetentionProfile(left);
            RheologyRetentionProfile rightProfile = ResolveRheologyRetentionProfile(right);
            double pairedPreservation = Math.Sqrt(leftProfile.Preservation * rightProfile.Preservation);
            double contrastPenalty = 1d - (
                ComputeRheologyContrast(leftProfile, rightProfile) *
                TransmittedAppliedMotionMediumDefaults.Level3InterfaceContrastPenaltyWeight);
            double rheologyRetention = ResolveLevel3PropertyRetention(level2Baseline, pairedPreservation);
            rheologyRetention *= Math.Clamp(contrastPenalty, 0d, 1d);
            if (pairedPreservation >= TransmittedAppliedMotionMediumDefaults.Level3NeutralPreservationReference) {
                rheologyRetention = Math.Max(rheologyRetention, level2Baseline);
            }

            double retention = ScaleCompositionValue(
                TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention,
                rheologyRetention,
                materialCompositionInfluence,
                rheologyRetentionMinimum,
                rheologyRetentionMaximum);
            return new TransmittedAppliedMotionMaterialRetention(
                TransmittedAppliedMotionAnalysisLevel.RheologyWeightedRetention,
                TransmittedAppliedMotionMaterialRetentionBasis.Level3Rheology,
                TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceConductance,
                retention,
                materialCompositionInfluence,
                rheologyRetentionMinimum,
                rheologyRetentionMaximum,
                hasKnownMaterialClass,
                hasUsableRheologyData,
                "Level 3 rheology-weighted material retention.");
        }

        /// <summary>
        /// Blends a material-specific value away from neutral according to the composition influence, then
        /// clamps it to the active analysis level's physical retention range.
        /// </summary>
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

        /// <summary>
        /// Converts paired preservation into a retention adjustment. Stronger-than-reference material can
        /// recover toward neutral retention; weaker material attenuates below the Level 2 baseline.
        /// </summary>
        private static double ResolveLevel3PropertyRetention(
            double level2Baseline,
            double pairedPreservation) {
            double reference = TransmittedAppliedMotionMediumDefaults.Level3NeutralPreservationReference;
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

        /// <summary>
        /// Normalizes rheology properties into a 0..1 preservation profile. The ranges are heuristic
        /// interpretation ranges, not mesh-relative values, so they remain stable across resolutions.
        /// </summary>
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
            double lowMobilityPreservation = 1d - NormalizeLogRange(material.Mobility, 0.01d, 3d);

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

        /// <summary>
        /// Measures average normalized rheology mismatch across the properties that shape preservation.
        /// The result is a 0..1 penalty factor, not a physical unit.
        /// </summary>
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

        /// <summary>
        /// Identifies craton-to-stable-continental interfaces that should preserve at least the special
        /// Level 3 transition baseline before paired rheology is considered.
        /// </summary>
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

        /// <summary>
        /// Linearly normalizes a finite value into 0..1, returning 0 for unusable ranges or invalid input.
        /// </summary>
        private static double NormalizeRange(double value, double minimum, double maximum) {
            if (double.IsNaN(value) || double.IsInfinity(value) || maximum <= minimum) {
                return 0d;
            }

            return Math.Clamp((value - minimum) / (maximum - minimum), 0d, 1d);
        }

        /// <summary>
        /// Log-normalizes positive rheology properties whose meaningful differences are multiplicative.
        /// </summary>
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

        /// <summary>
        /// Normalized Level 3 rheology components for one cell. Preservation is the weighted aggregate;
        /// the individual components are retained so cross-interface contrast can be computed explicitly.
        /// </summary>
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
    }
}
