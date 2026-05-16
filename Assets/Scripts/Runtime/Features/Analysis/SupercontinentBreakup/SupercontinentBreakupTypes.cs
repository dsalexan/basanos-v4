using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.AppliedMotion;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    /// <summary>
    /// Product-level defaults for the whole-planet breakup readout. Values are kept in physical units so
    /// the analysis preserves geological meaning as grid resolution changes.
    /// </summary>
    public static class SupercontinentBreakupAnalysisDefaults {
        public const double MinimumCompositionInfluence = 0.0d;
        public const double MaximumCompositionInfluence = 8.0d;
        public const double DefaultCompositionInfluence = 1.0d;
        public const double CompositionInfluenceStep = 0.1d;
        public const double DefaultMinimumInterfaceRelativeMotionCmPerYear = 0.20d;
        public const double DefaultMinimumClusterRelativeMotionCmPerYear = 0.50d;
        public const double DefaultMinimumSourceContributionSpeedCmPerYear = 0.50d;
        public const double DefaultMinimumSourceDivergenceAngleDegrees = 25.0d;
        public const double DefaultMinimumResidualTensionCmPerYear = 0.50d;
        public const double DefaultCompositionDeltaDirectionThresholdDegrees = 15.0d;
        public const double DefaultCompositionDeltaFillMinimumVectorDeltaCmPerYear = 0.05d;

        /// <summary>
        /// Legacy serialized cluster setting. Direction-only clusterisation no longer uses vector
        /// magnitude tolerance, but the value stays in the settings/result contract so older sessions and
        /// cached runs deserialize without losing their surrounding analysis state.
        /// </summary>
        public const double DefaultClusterCoMotionToleranceCmPerYear =
            DefaultMinimumInterfaceRelativeMotionCmPerYear;

        /// <summary>
        /// Maximum fitted Euler-pole residual in degrees for cluster membership. This is a heuristic
        /// diagnostic threshold, not a calibrated plate-kinematic law.
        /// </summary>
        public const double DefaultMaximumClusterDirectionResidualDegrees =
            DefaultCompositionDeltaDirectionThresholdDegrees;

        /// <summary>
        /// Default accumulated direction-field change allowed inside a Spherical Flow Coherence
        /// cluster. The same degree tolerance gates candidate path drift and cluster RMS energy so
        /// small interface turns cannot percolate into one global oceanic patch.
        /// </summary>
        public const double DefaultSphericalFlowCoherenceToleranceDegrees =
            DefaultCompositionDeltaDirectionThresholdDegrees;

        /// <summary>
        /// Legacy serialized name for the active maximum cluster direction residual. Kept as an alias so
        /// older editor sessions and cached run envelopes keep their surrounding analysis state.
        /// </summary>
        public const double DefaultClusterDirectionToleranceDegrees =
            DefaultMaximumClusterDirectionResidualDegrees;

        /// <summary>
        /// Legacy serialized cluster setting. Direction-only clusterisation ignores scalar speed
        /// magnitude; this value remains only for compatibility with previous run envelopes.
        /// </summary>
        public const double DefaultClusterSpeedToleranceCmPerYear =
            DefaultMinimumInterfaceRelativeMotionCmPerYear;

        /// <summary>
        /// Legacy serialized cluster setting. Direction-only clusterisation no longer applies a speed
        /// floor because zero-magnitude transmitted samples are expected to keep a solved direction.
        /// </summary>
        public const double DefaultMinimumClusterTransmittedSpeedCmPerYear =
            DefaultMinimumInterfaceRelativeMotionCmPerYear;
        public const bool DefaultConsiderClusterSpeedMagnitude = true;
        public const double MinimumClusterCohesionInfluence = 0.0d;
        public const double MaximumClusterCohesionInfluence = 8.0d;
        public const double DefaultClusterCohesionInfluence = 1.0d;
        public const double ClusterCohesionInfluenceStep = 0.1d;

        /// <summary>
        /// Dimensionless influence range for geological susceptibility terms. These multipliers weight
        /// candidate interpretation only; they never change cm/yr relative motion, accumulated km
        /// deformation, transmitted-motion solving, or co-moving cluster membership.
        /// </summary>
        public const double MinimumSusceptibilityInfluence = 0.0d;
        public const double MaximumSusceptibilityInfluence = 4.0d;
        public const double SusceptibilityInfluenceStep = 0.1d;
        public const bool DefaultUseGeologicalSusceptibilityWeighting = true;
        public const double DefaultRheologySusceptibilityInfluence = 1.0d;
        public const double DefaultMaterialContrastSusceptibilityInfluence = 0.8d;
        public const double DefaultWeakZoneSusceptibilityInfluence = 0.8d;
        public const double DefaultClusterSeparationSusceptibilityInfluence = 0.5d;

        /// <summary>
        /// Display/readout floor for deformation-potential colors and counts. The score itself is dimensionless and
        /// clamped to 0..1; values below this floor are kept in readouts but not treated as visible
        /// deformation potential.
        /// </summary>
        public const double MinimumVisibleDeformationCandidateScore = 0.10d;
        public const double MinimumVisibleDeformationPotentialScore = MinimumVisibleDeformationCandidateScore;
        public const double IntraClusterEvidenceMultiplier = 0.75d;
        public const double CratonInteriorSuppressionMultiplier = 0.50d;
        public const double WeakZoneThresholdRelief = 0.25d;
        public const double MaterialContrastBoost = 1.25d;
        public const double OneRingSmoothingInfluence = 0.35d;
        public const double MixedClassNearTieRatio = 0.75d;

        /// <summary>
        /// Candidate components at or above this share of total interface-relative motion are treated as
        /// significant for mixed deformation. It keeps tiny oblique numerical components from creating a
        /// mixed candidate while still preserving real opening-plus-shear or closing-plus-shear cases.
        /// </summary>
        public const double MixedCandidateComponentShareThreshold = 0.35d;

        /// <summary>
        /// Maximum interpretation multiplier before final score clamping. This is a heuristic display
        /// envelope: susceptibility can intensify a candidate but cannot make a zero-motion interface
        /// become a candidate by itself.
        /// </summary>
        public const double MaximumSusceptibilityMultiplier = 3.0d;

        /// <summary>
        /// Minimum enabled-weighting multiplier. Even strongly suppressed craton interiors retain a faint
        /// score when the physical interface diagnostic is strong; the suppression is priority, not a
        /// hard deletion of measured relative motion.
        /// </summary>
        public const double MinimumSusceptibilityMultiplier = 0.15d;

        /// <summary>
        /// Categorical suppression applied to craton-to-craton interiors. Cratons are treated as strong,
        /// coherent lithosphere, so interior opening potential is down-weighted unless driving
        /// evidence remains strong enough to survive the final score clamp.
        /// </summary>
        public const double CratonInteriorSuppression = 0.75d;

        /// <summary>
        /// Direction-only cluster context boost for interfaces between different final co-moving
        /// clusters. It is not deformation evidence by itself; it only weights an already-computed
        /// opening, closing, shear, or mixed interface diagnostic.
        /// </summary>
        public const double ClusterSeparationBoost = 0.45d;

        /// <summary>
        /// Direction-only cluster context suppression for interfaces inside one final co-moving cluster.
        /// Internal cluster interiors should be lower priority than interfaces separating coherent
        /// regions, while still allowing strong physical diagnostics to remain visible.
        /// </summary>
        public const double InternalClusterInteriorSuppression = 0.25d;

        /// <summary>
        /// Legacy material-cohesion envelope retained for serialized compatibility. The simplified
        /// cluster interpretation ignores material retention when building membership.
        /// </summary>
        public const double DefaultClusterCohesionToleranceMinimumMultiplier = 0.50d;
        public const double DefaultClusterCohesionToleranceMaximumMultiplier = 1.50d;

        /// <summary>
        /// Legacy physical area floor retained for compatibility. Direction-only clusterisation does not
        /// merge or suppress micro-clusters by area.
        /// </summary>
        public const double DefaultMinimumClusterAreaKm2 = 300000.0d;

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

        /// <summary>
        /// Resolves the legacy cluster cohesion influence to a finite, stepped multiplier. The value is
        /// retained for serialized compatibility but is ignored by direction-only clusterisation.
        /// </summary>
        public static double NormalizeClusterCohesionInfluence(double influence) {
            if (double.IsNaN(influence) || double.IsInfinity(influence)) {
                return DefaultClusterCohesionInfluence;
            }

            double clamped = Math.Clamp(
                influence,
                MinimumClusterCohesionInfluence,
                MaximumClusterCohesionInfluence);
            return Math.Round(clamped / ClusterCohesionInfluenceStep) * ClusterCohesionInfluenceStep;
        }

        /// <summary>
        /// Resolves susceptibility influence controls to a finite stepped dimensionless multiplier.
        /// </summary>
        public static double NormalizeSusceptibilityInfluence(double influence, double fallback) {
            if (double.IsNaN(influence) || double.IsInfinity(influence)) {
                influence = fallback;
            }

            double clamped = Math.Clamp(
                influence,
                MinimumSusceptibilityInfluence,
                MaximumSusceptibilityInfluence);
            return Math.Round(clamped / SusceptibilityInfluenceStep) * SusceptibilityInfluenceStep;
        }
    }

    /// <summary>
    /// Controls whether the analysis only materializes the transmitted field or also runs the
    /// co-moving cluster derivation that interprets that field into breakup-scale regions.
    /// </summary>
    public enum SupercontinentBreakupClusterRunMode {
        FieldWithClusters = 0,
        FieldOnly = 1
    }

    /// <summary>
    /// Selects the direction-only metric used to turn the transmitted tangent direction field into
    /// contiguous clusters. Both options intentionally ignore magnitude, material composition, speed
    /// floors, cohesion, and area cleanup.
    /// </summary>
    public enum SupercontinentBreakupClusterMetric {
        /// <summary>
        /// Current default behavior: every member direction must remain explainable by one fitted
        /// spherical angular-velocity axis / Euler pole.
        /// </summary>
        FittedPoleDirectionResidual = 0,

        /// <summary>
        /// Clusters smooth tangent direction-field patches by accumulating local covariant direction
        /// change across neighboring-cell interfaces after parallel transport to each interface midpoint.
        /// </summary>
        SphericalFlowCoherence = 1
    }

    /// <summary>
    /// Current kinematic tendency resolved at one neighboring-cell interface from the already computed
    /// transmitted-motion field. These are snapshot diagnostics, not deformation predictions or new
    /// plate-boundary identities.
    /// </summary>
    public enum SupercontinentBreakupInterfaceDeformationTendency {
        None = 0,
        Weak = 0,
        Opening = 1,
        Shearing = 2,
        Closing = 3,
        Mixed = 4
    }

    /// <summary>
    /// Legacy tendency names retained for cached result compatibility. New code should prefer
    /// <see cref="SupercontinentBreakupInterfaceDeformationTendency"/> so editor and runtime language
    /// stays aligned with current-opening/current-closing/current-shear diagnostics rather than future
    /// breakup predictions.
    /// </summary>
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
    /// Whole-planet Supercontinent Breakup settings. Values that shape interpretation are stored in
    /// geological units, while the analysis converts them to cell-level behavior at the execution edge.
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
        private SupercontinentBreakupClusterRunMode _clusterRunMode =
            SupercontinentBreakupClusterRunMode.FieldWithClusters;
        private SupercontinentBreakupClusterMetric _clusterMetric =
            SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual;
        private double _clusterCoMotionToleranceCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCoMotionToleranceCmPerYear;
        private double _clusterDirectionToleranceDegrees =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterDirectionToleranceDegrees;
        private double _sphericalFlowCoherenceToleranceDegrees =
            SupercontinentBreakupAnalysisDefaults.DefaultSphericalFlowCoherenceToleranceDegrees;
        private double _clusterSpeedToleranceCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterSpeedToleranceCmPerYear;
        private double _minimumClusterTransmittedSpeedCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterTransmittedSpeedCmPerYear;
        private double _clusterCohesionInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionInfluence;
        private double _minimumClusterAreaKm2 =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterAreaKm2;
        private double _minimumClusterRelativeMotionCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterRelativeMotionCmPerYear;
        private double _minimumSourceContributionSpeedCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumSourceContributionSpeedCmPerYear;
        private double _minimumSourceDivergenceAngleDegrees =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumSourceDivergenceAngleDegrees;
        private double _minimumResidualTensionCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumResidualTensionCmPerYear;
        private double _minimumVisibleDeformationPotentialScore =
            SupercontinentBreakupAnalysisDefaults.MinimumVisibleDeformationPotentialScore;
        private double _rheologySusceptibilityInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultRheologySusceptibilityInfluence;
        private double _materialContrastSusceptibilityInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultMaterialContrastSusceptibilityInfluence;
        private double _weakZoneSusceptibilityInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultWeakZoneSusceptibilityInfluence;
        private double _clusterSeparationSusceptibilityInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterSeparationSusceptibilityInfluence;
        public bool IncludeSourceSummaries { get; set; }

        /// <summary>
        /// Optional cluster-assembly policy that keeps each connected craton / rigid-domain footprint
        /// indivisible after transmitted-motion directions are available. This does not alter the
        /// transmitted-motion solve, Level 3 retention, per-cell readouts, or neighboring-cell interface
        /// readouts; it only changes how eligible cells enter final co-moving cluster membership.
        /// </summary>
        public bool ApplyRigidDomainPreclustering { get; set; }

        /// <summary>
        /// Optional cluster-only interface penalty. When disabled, clustering uses the legacy
        /// direction-only metrics exactly; when enabled, candidate joins across neighboring-cell
        /// interfaces also pay a Level 3 rheology-derived degree penalty. The penalty affects cluster
        /// membership only and never feeds back into the transmitted-motion solve or readouts.
        /// </summary>
        public bool UseRheologyAwareInterfaceCost { get; set; }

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

        /// <summary>
        /// Optional current-opening/current-closing/current-shear diagnostic pass. Disabling this keeps
        /// the transmitted field and optional co-moving cluster derivation available, but skips the
        /// interface-owned deformation classification and its summary counts for this run.
        /// </summary>
        public bool RunInterfaceDeformationDiagnostics { get; set; } = true;

        /// <summary>
        /// Product-facing deformation-potential request. The legacy property above remains as a
        /// serialized alias so older editor sessions load, but new scoring requires clusters and source /
        /// residual evidence instead of falling back to local interface-relative motion candidates.
        /// </summary>
        public bool RunDeformationPotential {
            get => RunInterfaceDeformationDiagnostics;
            set => RunInterfaceDeformationDiagnostics = value;
        }

        /// <summary>
        /// Allows scoring where neighboring cells belong to different final co-moving clusters.
        /// Inter-cluster potential may be driven by cluster-relative motion or source competition.
        /// </summary>
        public bool IncludeInterClusterDeformationPotential { get; set; } = true;

        /// <summary>
        /// Allows scoring inside one final co-moving cluster. This path requires source competition or
        /// cluster residual tension so weak rheology alone cannot create deformation potential.
        /// </summary>
        public bool IncludeIntraClusterDeformationPotential { get; set; } = true;

        /// <summary>
        /// Smooths opening, closing, and shearing evidence scores across adjacent interfaces sharing a
        /// cell. Labels are assigned after smoothing so class names are never averaged directly.
        /// </summary>
        public bool UseOneRingDeformationPotentialSmoothing { get; set; } = true;

        public double MinimumClusterRelativeMotionCmPerYear {
            get => ResolveNonNegativeFinite(
                _minimumClusterRelativeMotionCmPerYear,
                SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterRelativeMotionCmPerYear);
            set => _minimumClusterRelativeMotionCmPerYear = value;
        }

        public double MinimumSourceContributionSpeedCmPerYear {
            get => ResolveNonNegativeFinite(
                _minimumSourceContributionSpeedCmPerYear,
                SupercontinentBreakupAnalysisDefaults.DefaultMinimumSourceContributionSpeedCmPerYear);
            set => _minimumSourceContributionSpeedCmPerYear = value;
        }

        public double MinimumSourceDivergenceAngleDegrees {
            get => ResolveNonNegativeFinite(
                _minimumSourceDivergenceAngleDegrees,
                SupercontinentBreakupAnalysisDefaults.DefaultMinimumSourceDivergenceAngleDegrees);
            set => _minimumSourceDivergenceAngleDegrees = value;
        }

        public double MinimumResidualTensionCmPerYear {
            get => ResolveNonNegativeFinite(
                _minimumResidualTensionCmPerYear,
                SupercontinentBreakupAnalysisDefaults.DefaultMinimumResidualTensionCmPerYear);
            set => _minimumResidualTensionCmPerYear = value;
        }

        public double MinimumVisibleDeformationPotentialScore {
            get => Math.Clamp(
                ResolveNonNegativeFinite(
                    _minimumVisibleDeformationPotentialScore,
                    SupercontinentBreakupAnalysisDefaults.MinimumVisibleDeformationPotentialScore),
                0d,
                1d);
            set => _minimumVisibleDeformationPotentialScore = value;
        }

        /// <summary>
        /// Legacy serialized compatibility toggle. Deformation potential no longer exposes a standalone
        /// susceptibility weighting pass; rheology and material context are folded into the gated
        /// potential model after cluster membership exists.
        /// </summary>
        public bool UseGeologicalSusceptibilityWeighting { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultUseGeologicalSusceptibilityWeighting;

        /// <summary>
        /// Dimensionless influence for low-retention Level 3 rheology evidence. Low retention raises
        /// susceptibility; high retention lowers it by leaving little weakness signal.
        /// </summary>
        public double RheologySusceptibilityInfluence {
            get => SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                _rheologySusceptibilityInfluence,
                SupercontinentBreakupAnalysisDefaults.DefaultRheologySusceptibilityInfluence);
            set => _rheologySusceptibilityInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                    value,
                    SupercontinentBreakupAnalysisDefaults.DefaultRheologySusceptibilityInfluence);
        }

        /// <summary>
        /// Dimensionless influence for material contrast across a neighboring-cell interface, such as
        /// continent/ocean or craton/orogen contacts.
        /// </summary>
        public double MaterialContrastSusceptibilityInfluence {
            get => SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                _materialContrastSusceptibilityInfluence,
                SupercontinentBreakupAnalysisDefaults.DefaultMaterialContrastSusceptibilityInfluence);
            set => _materialContrastSusceptibilityInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                    value,
                    SupercontinentBreakupAnalysisDefaults.DefaultMaterialContrastSusceptibilityInfluence);
        }

        /// <summary>
        /// Dimensionless influence for represented weak-zone evidence. Current data exposes orogenic /
        /// mobile-belt style material; failed rifts, aulacogens, sutures, hotspots, and LIP markers are
        /// not yet represented as explicit feature inputs.
        /// </summary>
        public double WeakZoneSusceptibilityInfluence {
            get => SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                _weakZoneSusceptibilityInfluence,
                SupercontinentBreakupAnalysisDefaults.DefaultWeakZoneSusceptibilityInfluence);
            set => _weakZoneSusceptibilityInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                    value,
                    SupercontinentBreakupAnalysisDefaults.DefaultWeakZoneSusceptibilityInfluence);
        }

        /// <summary>
        /// Dimensionless influence for final co-moving cluster context. Interfaces between different
        /// clusters can receive a boost, while interiors of one cluster receive a mild suppression; the
        /// context cannot create deformation without an existing interface diagnostic.
        /// </summary>
        public double ClusterSeparationSusceptibilityInfluence {
            get => SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                _clusterSeparationSusceptibilityInfluence,
                SupercontinentBreakupAnalysisDefaults.DefaultClusterSeparationSusceptibilityInfluence);
            set => _clusterSeparationSusceptibilityInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                    value,
                    SupercontinentBreakupAnalysisDefaults.DefaultClusterSeparationSusceptibilityInfluence);
        }

        public bool RunCompositionDeltaDiagnostic { get; set; }

        public double CompositionDeltaDirectionThresholdDegrees { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaDirectionThresholdDegrees;

        public double CompositionDeltaFillMinimumVectorDeltaCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaFillMinimumVectorDeltaCmPerYear;

        /// <summary>
        /// Selects whether cluster interpretation should run after the transmitted field is available.
        /// Invalid serialized values fall back to the full field-with-clusters path.
        /// </summary>
        public SupercontinentBreakupClusterRunMode ClusterRunMode {
            get => Enum.IsDefined(typeof(SupercontinentBreakupClusterRunMode), _clusterRunMode)
                ? _clusterRunMode
                : SupercontinentBreakupClusterRunMode.FieldWithClusters;
            set => _clusterRunMode = Enum.IsDefined(typeof(SupercontinentBreakupClusterRunMode), value)
                ? value
                : SupercontinentBreakupClusterRunMode.FieldWithClusters;
        }

        /// <summary>
        /// Chooses the cluster membership metric before derivation. Invalid serialized values fall back
        /// to the current fitted-pole residual path so older sessions keep their established behavior.
        /// </summary>
        public SupercontinentBreakupClusterMetric ClusterMetric {
            get => Enum.IsDefined(typeof(SupercontinentBreakupClusterMetric), _clusterMetric)
                ? _clusterMetric
                : SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual;
            set => _clusterMetric = Enum.IsDefined(typeof(SupercontinentBreakupClusterMetric), value)
                ? value
                : SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual;
        }

        /// <summary>
        /// Legacy compatibility setting. The active cluster graph ignores vector magnitude and uses only
        /// neighboring transmitted-motion direction in the interface midpoint tangent plane.
        /// </summary>
        public double ClusterCoMotionToleranceCmPerYear {
            get => ResolveNonNegativeFinite(
                _clusterCoMotionToleranceCmPerYear,
                SupercontinentBreakupAnalysisDefaults.DefaultClusterCoMotionToleranceCmPerYear);
            set => _clusterCoMotionToleranceCmPerYear = value;
        }

        /// <summary>
        /// Maximum angular residual, in degrees, between a member's stored transmitted-motion direction
        /// and the direction predicted by the fitted cluster Euler pole at that cell centre.
        /// </summary>
        public double MaximumClusterDirectionResidualDegrees {
            get => ResolveNonNegativeFinite(
                _clusterDirectionToleranceDegrees,
                SupercontinentBreakupAnalysisDefaults.DefaultMaximumClusterDirectionResidualDegrees);
            set => _clusterDirectionToleranceDegrees = value;
        }

        /// <summary>
        /// Legacy serialized alias for <see cref="MaximumClusterDirectionResidualDegrees"/>. The active
        /// cluster derivation no longer uses pairwise direction tolerance.
        /// </summary>
        public double ClusterDirectionToleranceDegrees {
            get => MaximumClusterDirectionResidualDegrees;
            set => MaximumClusterDirectionResidualDegrees = value;
        }

        /// <summary>
        /// Accumulated covariant direction change, in degrees, allowed inside a Spherical Flow
        /// Coherence cluster. The implementation compares neighboring stored directions only after
        /// transporting them into the shared interface midpoint tangent plane, then accumulates local
        /// angle along accepted paths while retaining squared-degree energy for RMS diagnostics.
        /// Candidate cells must keep their own accumulated path drift and the cluster RMS inside
        /// this tolerance, so a large cluster cannot average away a far-field direction change.
        /// </summary>
        public double SphericalFlowCoherenceToleranceDegrees {
            get => ResolveNonNegativeFinite(
                _sphericalFlowCoherenceToleranceDegrees,
                SupercontinentBreakupAnalysisDefaults.DefaultSphericalFlowCoherenceToleranceDegrees);
            set => _sphericalFlowCoherenceToleranceDegrees = value;
        }

        /// <summary>
        /// Legacy compatibility setting. Scalar speed magnitude no longer gates cluster membership.
        /// </summary>
        public double ClusterSpeedToleranceCmPerYear {
            get => ResolveNonNegativeFinite(
                _clusterSpeedToleranceCmPerYear,
                SupercontinentBreakupAnalysisDefaults.DefaultClusterSpeedToleranceCmPerYear);
            set => _clusterSpeedToleranceCmPerYear = value;
        }

        /// <summary>
        /// Legacy compatibility setting. Cluster eligibility is now based on transmitted sample and
        /// direction availability, not speed magnitude.
        /// </summary>
        public double MinimumClusterTransmittedSpeedCmPerYear {
            get => ResolveNonNegativeFinite(
                _minimumClusterTransmittedSpeedCmPerYear,
                SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterTransmittedSpeedCmPerYear);
            set => _minimumClusterTransmittedSpeedCmPerYear = value;
        }

        /// <summary>
        /// Legacy compatibility setting. Direction-only clusterisation never uses scalar speed magnitude
        /// as a link gate.
        /// </summary>
        public bool ConsiderClusterSpeedMagnitude { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultConsiderClusterSpeedMagnitude;

        /// <summary>
        /// Legacy compatibility setting. Material retention no longer adjusts cluster compatibility.
        /// </summary>
        public double ClusterCohesionInfluence {
            get => SupercontinentBreakupAnalysisDefaults.NormalizeClusterCohesionInfluence(
                _clusterCohesionInfluence);
            set => _clusterCohesionInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeClusterCohesionInfluence(value);
        }

        /// <summary>
        /// Legacy compatibility setting. Direction-only clusterisation keeps all direction-derived
        /// memberships and does not run area-based micro-cluster cleanup.
        /// </summary>
        public double MinimumClusterAreaKm2 {
            get => ResolveNonNegativeFinite(
                _minimumClusterAreaKm2,
                SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterAreaKm2);
            set => _minimumClusterAreaKm2 = value;
        }

        public List<SupercontinentBreakupSubductionZoneConvergenceEntry> SubductionZoneConvergenceEntries { get; set; } =
            new();

        private static double ResolveNonNegativeFinite(double value, double fallback) {
            return double.IsNaN(value) || double.IsInfinity(value)
                ? fallback
                : Math.Max(0d, value);
        }
    }

    public enum SupercontinentBreakupArrowLengthMode {
        Normalized = 0,
        ScaledToReferenceSpeed = 1
    }

    /// <summary>
    /// View-only options for Supercontinent Breakup surface and glyph overlays. These values do not
    /// recompute the transmitted field or cluster membership; they only decide which runtime-owned
    /// visualization channels are written into the shared planet surface or glyph mesh. Cluster
    /// channels stay categorical identity/context only, while deformation options below filter a
    /// separate neighboring-cell interface candidate layer.
    /// </summary>
    public sealed class SupercontinentBreakupVisualizationOptions {
        private bool _showDeformationPotentialBorderBands = true;
        private bool _showAdjacentCellDeformationPotentialFills;
        private double _minimumVisibleDeformationPotentialScore =
            SupercontinentBreakupAnalysisDefaults.MinimumVisibleDeformationPotentialScore;
        private bool _showOpeningPotential = true;
        private bool _showClosingPotential = true;
        private bool _showShearingPotential = true;
        private bool _showMixedPotential = true;

        /// <summary>
        /// Minimum requested transmitted-motion arrow coverage. This is a display/readability cap, not
        /// a geological threshold; it controls sampling density for scene glyphs only.
        /// </summary>
        public const double MinimumArrowCellPercentage = 20d;

        /// <summary>
        /// Maximum requested transmitted-motion arrow coverage. At 100%, every eligible cell is
        /// considered for a display glyph, subject to zero-magnitude and missing-sample filters.
        /// </summary>
        public const double MaximumArrowCellPercentage = 100d;

        /// <summary>
        /// Diagnostic cell fills for active-level versus Level 1 transmitted-motion vector differences.
        /// When cluster fills are also visible, cluster identity owns the shared cell fill so the same
        /// cell interior does not claim two meanings at once.
        /// </summary>
        public bool ShowCompositionDeltaFills { get; set; }

        /// <summary>
        /// Cluster identity cell fills. Colors are stable display categories derived from cluster id and
        /// are not normalized magnitudes, speeds, or material properties.
        /// </summary>
        public bool ShowClusterFills { get; set; } = true;

        /// <summary>
        /// Painted border bands along interfaces where neighboring cells belong to different final
        /// clusters. The bands identify internal cluster boundaries; they do not encode boundary motion
        /// magnitude in this phase.
        /// </summary>
        public bool ShowInternalClusterBoundaryBorderBands { get; set; } = true;

        /// <summary>
        /// Painted border bands along neighboring-cell interfaces whose deformation-potential score
        /// passes the current visualization filter. Colors encode opening, closing, shearing, or mixed
        /// potential; intensity encodes the dimensionless final potential score.
        /// </summary>
        public bool ShowDeformationPotentialBorderBands {
            get => _showDeformationPotentialBorderBands;
            set => _showDeformationPotentialBorderBands = value;
        }

        /// <summary>
        /// Legacy visualization alias retained so old editor SessionState and cached callers can load.
        /// New code should use <see cref="ShowDeformationPotentialBorderBands"/> because this surface is
        /// evidence-scored deformation potential, not the retired local relative-motion candidate layer.
        /// </summary>
        public bool ShowDeformationCandidateBorderBands {
            get => ShowDeformationPotentialBorderBands;
            set => ShowDeformationPotentialBorderBands = value;
        }

        /// <summary>
        /// Optional adjacent-cell aggregation of interface potential scores. These cell fills show
        /// nearby interface deformation potential around the cell, not deformation inside the cell
        /// centre. When enabled together with cluster fills, this becomes a deliberate hatched
        /// inspection mode that temporarily replaces cluster identity color at potential-adjacent cells.
        /// </summary>
        public bool ShowAdjacentCellDeformationPotentialFills {
            get => _showAdjacentCellDeformationPotentialFills;
            set => _showAdjacentCellDeformationPotentialFills = value;
        }

        /// <summary>
        /// Legacy visualization alias for <see cref="ShowAdjacentCellDeformationPotentialFills"/>.
        /// </summary>
        public bool ShowAdjacentCellDeformationCandidateFills {
            get => ShowAdjacentCellDeformationPotentialFills;
            set => ShowAdjacentCellDeformationPotentialFills = value;
        }

        /// <summary>
        /// Minimum dimensionless potential score required for deformation-potential border bands or
        /// deformation-potential cell fill. This is a visualization filter only; it does not change
        /// physical gates, transmitted-motion solving, or cluster membership.
        /// </summary>
        public double MinimumVisibleDeformationPotentialScore {
            get => _minimumVisibleDeformationPotentialScore;
            set => _minimumVisibleDeformationPotentialScore = value;
        }

        /// <summary>
        /// Legacy visualization alias for <see cref="MinimumVisibleDeformationPotentialScore"/>.
        /// </summary>
        public double MinimumDeformationCandidateScore {
            get => MinimumVisibleDeformationPotentialScore;
            set => MinimumVisibleDeformationPotentialScore = value;
        }

        /// <summary>
        /// Filter for opening/divergence candidates, interpreted as possible rift tendency.
        /// </summary>
        public bool ShowOpeningPotential {
            get => _showOpeningPotential;
            set => _showOpeningPotential = value;
        }

        /// <summary>Legacy class-filter alias for <see cref="ShowOpeningPotential"/>.</summary>
        public bool ShowOpeningCandidates {
            get => ShowOpeningPotential;
            set => ShowOpeningPotential = value;
        }

        /// <summary>
        /// Filter for closing/convergence candidates, interpreted as possible collision, shortening,
        /// or subduction tendency.
        /// </summary>
        public bool ShowClosingPotential {
            get => _showClosingPotential;
            set => _showClosingPotential = value;
        }

        /// <summary>Legacy class-filter alias for <see cref="ShowClosingPotential"/>.</summary>
        public bool ShowClosingCandidates {
            get => ShowClosingPotential;
            set => ShowClosingPotential = value;
        }

        /// <summary>
        /// Filter for shear candidates, interpreted as possible transform or distributed shear-zone
        /// tendency.
        /// </summary>
        public bool ShowShearingPotential {
            get => _showShearingPotential;
            set => _showShearingPotential = value;
        }

        /// <summary>Legacy class-filter alias for <see cref="ShowShearingPotential"/>.</summary>
        public bool ShowShearCandidates {
            get => ShowShearingPotential;
            set => ShowShearingPotential = value;
        }

        /// <summary>
        /// Filter for mixed candidates where more than one deformation component remains significant.
        /// </summary>
        public bool ShowMixedPotential {
            get => _showMixedPotential;
            set => _showMixedPotential = value;
        }

        /// <summary>Legacy class-filter alias for <see cref="ShowMixedPotential"/>.</summary>
        public bool ShowMixedCandidates {
            get => ShowMixedPotential;
            set => ShowMixedPotential = value;
        }

        /// <summary>
        /// Display-only numeric labels for final co-moving cluster ids. Labels are representative
        /// annotations, not an additional analysis layer, and do not change membership or summaries.
        /// </summary>
        public bool ShowClusterNumberLabels { get; set; } = true;

        /// <summary>
        /// Display-only black arrows that mark each cluster's metric-specific representative direction
        /// at the label anchor. Fitted-pole clusters sample normalize(Omega x anchor); Spherical Flow
        /// Coherence clusters use the transported mean stored direction. The arrow does not encode
        /// magnitude, speed, area, or material composition.
        /// </summary>
        public bool ShowClusterDirectionArrows { get; set; } = true;

        /// <summary>
        /// Display-only transmitted-motion arrows for the planet field. Direction is tangential surface
        /// motion and length is controlled by the selected display mode below.
        /// </summary>
        public bool ShowPlanetTransmittedMotionArrows { get; set; } = true;

        /// <summary>
        /// Display filter for glyph density. It does not change transmitted-motion samples or cluster
        /// membership.
        /// </summary>
        public bool ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly { get; set; }

        /// <summary>
        /// Normalized-mode glyph policy for zero-speed samples that still preserve a direction. In
        /// reference-speed mode the physical length would be zero, so those glyphs remain hidden.
        /// </summary>
        public bool ShowZeroMagnitudeTransmittedMotionArrows { get; set; } = true;

        public SupercontinentBreakupArrowLengthMode ArrowLengthMode { get; set; } =
            SupercontinentBreakupArrowLengthMode.Normalized;

        public double ArrowReferenceSpeedCmPerYear { get; set; } = 5.0d;

        public double ArrowCellPercentage { get; set; } = MinimumArrowCellPercentage;

        public bool ShouldShowZeroMagnitudeTransmittedMotionArrows =>
            ShowZeroMagnitudeTransmittedMotionArrows &&
            ArrowLengthMode == SupercontinentBreakupArrowLengthMode.Normalized;

        public bool HasAnyEnabledDeformationPotentialClass =>
            ShowOpeningPotential ||
            ShowClosingPotential ||
            ShowShearingPotential ||
            ShowMixedPotential;

        /// <summary>
        /// Legacy class-filter alias for <see cref="HasAnyEnabledDeformationPotentialClass"/>.
        /// </summary>
        public bool HasAnyEnabledDeformationCandidateClass => HasAnyEnabledDeformationPotentialClass;

        public double ResolvedMinimumVisibleDeformationPotentialScore =>
            ClampDeformationPotentialScore(MinimumVisibleDeformationPotentialScore);

        /// <summary>
        /// Legacy score-filter alias for <see cref="ResolvedMinimumVisibleDeformationPotentialScore"/>.
        /// </summary>
        public double ResolvedMinimumDeformationCandidateScore =>
            ResolvedMinimumVisibleDeformationPotentialScore;

        public static double ClampArrowCellPercentage(double percentage) {
            return Math.Clamp(percentage, MinimumArrowCellPercentage, MaximumArrowCellPercentage);
        }

        public static double ClampDeformationPotentialScore(double score) {
            if (double.IsNaN(score) || double.IsInfinity(score)) {
                return SupercontinentBreakupAnalysisDefaults.MinimumVisibleDeformationPotentialScore;
            }

            return Math.Clamp(score, 0d, 1d);
        }

        /// <summary>
        /// Legacy clamp alias for <see cref="ClampDeformationPotentialScore"/>.
        /// </summary>
        public static double ClampDeformationCandidateScore(double score) =>
            ClampDeformationPotentialScore(score);

        public bool AllowsDeformationPotentialClass(
            SupercontinentBreakupInterfaceDeformationTendency tendency) {
            return tendency switch {
                SupercontinentBreakupInterfaceDeformationTendency.Opening => ShowOpeningPotential,
                SupercontinentBreakupInterfaceDeformationTendency.Closing => ShowClosingPotential,
                SupercontinentBreakupInterfaceDeformationTendency.Shearing => ShowShearingPotential,
                SupercontinentBreakupInterfaceDeformationTendency.Mixed => ShowMixedPotential,
                _ => false
            };
        }

        /// <summary>
        /// Legacy class-filter alias for <see cref="AllowsDeformationPotentialClass"/>.
        /// </summary>
        public bool AllowsDeformationCandidateTendency(
            SupercontinentBreakupInterfaceDeformationTendency tendency) =>
            AllowsDeformationPotentialClass(tendency);

        public bool MatchesVisibleDeformationPotential(
            SupercontinentBreakupPerInterfaceReadout readout,
            out double score,
            out SupercontinentBreakupInterfaceDeformationTendency tendency) {
            score = 0d;
            tendency = SupercontinentBreakupInterfaceDeformationTendency.Weak;
            if (readout?.HasDeformationDiagnostic != true || !HasAnyEnabledDeformationPotentialClass) {
                return false;
            }

            score = readout.DeformationPotentialScore;
            tendency = readout.DeformationPotentialClass;
            return tendency != SupercontinentBreakupInterfaceDeformationTendency.Weak &&
                   score >= ResolvedMinimumVisibleDeformationPotentialScore &&
                   AllowsDeformationPotentialClass(tendency);
        }

        /// <summary>
        /// Legacy visibility alias for <see cref="MatchesVisibleDeformationPotential"/>.
        /// </summary>
        public bool MatchesVisibleDeformationCandidate(
            SupercontinentBreakupPerInterfaceReadout readout,
            out double score,
            out SupercontinentBreakupInterfaceDeformationTendency tendency) =>
            MatchesVisibleDeformationPotential(readout, out score, out tendency);

        public bool HasVisibleDeformationPotential(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts) {
            if (perInterfaceReadouts == null ||
                (!ShowDeformationPotentialBorderBands && !ShowAdjacentCellDeformationPotentialFills) ||
                !HasAnyEnabledDeformationPotentialClass) {
                return false;
            }

            for (int index = 0; index < perInterfaceReadouts.Count; index++) {
                if (MatchesVisibleDeformationPotential(
                        perInterfaceReadouts[index],
                        out _,
                        out _)) {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Legacy visibility alias for <see cref="HasVisibleDeformationPotential"/>.
        /// </summary>
        public bool HasVisibleDeformationCandidate(
            IReadOnlyList<SupercontinentBreakupPerInterfaceReadout> perInterfaceReadouts) =>
            HasVisibleDeformationPotential(perInterfaceReadouts);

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

        /// <summary>
        /// True when the planet transmitted field supplied a sample for this cell. Direction-only
        /// clusterisation uses this as the membership candidate source, independent of speed magnitude.
        /// </summary>
        public bool HasTransmittedMotionSample { get; set; }

        /// <summary>
        /// True when the transmitted sample kept a usable tangent direction. Zero-magnitude samples are
        /// expected to set this when the transmitted-motion service solved a direction field.
        /// </summary>
        public bool HasTransmittedMotionDirection { get; set; }

        public bool IsOceanic { get; set; }

        public bool HasMaterialData { get; set; }

        /// <summary>
        /// Maximum deformation-potential score among neighboring-cell
        /// interfaces adjacent to this cell. Dimensionless 0..1 interpretation value; it aggregates
        /// interface potential for visualization and is not motion inside the cell centre.
        /// </summary>
        public double NearbyInterfaceDeformationPotentialScore { get; set; }

        /// <summary>
        /// Legacy adjacent-fill alias for <see cref="NearbyInterfaceDeformationPotentialScore"/>.
        /// </summary>
        public double NearbyInterfaceDeformationCandidateScore {
            get => NearbyInterfaceDeformationPotentialScore;
            set => NearbyInterfaceDeformationPotentialScore = value;
        }

        /// <summary>
        /// Potential class associated with <see cref="NearbyInterfaceDeformationPotentialScore"/>. This
        /// mirrors the strongest adjacent interface potential and does not replace cell material class,
        /// cluster membership, or transmitted-motion readouts.
        /// </summary>
        public SupercontinentBreakupInterfaceDeformationTendency NearbyInterfaceDeformationTendency { get; set; } =
            SupercontinentBreakupInterfaceDeformationTendency.Weak;

        public string DiagnosticStatus { get; set; }
    }

    /// <summary>
    /// Interface-owned deformation diagnostic derived from the current transmitted-motion result. The
    /// relative vector and all components are owned by the interface midpoint tangent plane: each side's
    /// transmitted motion is parallel-transported into that shared tangent frame before subtraction.
    /// Opening, closing, and shear are current kinematic tendencies in cm/yr, not future deformation
    /// guarantees. Optional cluster ids are added only as interpretation context after cluster
    /// membership exists; they do not change the relative-motion calculation.
    /// </summary>
    public sealed class SupercontinentBreakupPerInterfaceReadout {
        private double _openingComponentCmPerYear;
        private double _closingComponentCmPerYear;
        private SupercontinentBreakupInterfaceDeformationTendency _dominantTendency =
            SupercontinentBreakupInterfaceDeformationTendency.Weak;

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

        /// <summary>
        /// True when this interface readout includes the optional opening / closing / shear diagnostic.
        /// Cluster-only runs may still carry interface topology so internal cluster boundary border bands
        /// can render without running the deformation classification.
        /// </summary>
        public bool HasDeformationDiagnostic { get; set; }

        /// <summary>Opening/divergent component of the interface-owned relative motion in cm/yr.</summary>
        public double OpeningComponentCmPerYear {
            get => _openingComponentCmPerYear;
            set => _openingComponentCmPerYear = value;
        }

        /// <summary>
        /// Legacy alias for <see cref="OpeningComponentCmPerYear"/>. Prefer opening/divergent wording in
        /// new diagnostics so the value reads as a current tendency rather than a boundary type.
        /// </summary>
        public double SeparatingComponentCmPerYear {
            get => _openingComponentCmPerYear;
            set => _openingComponentCmPerYear = value;
        }

        /// <summary>Closing/convergent component of the interface-owned relative motion in cm/yr.</summary>
        public double ClosingComponentCmPerYear {
            get => _closingComponentCmPerYear;
            set => _closingComponentCmPerYear = value;
        }

        /// <summary>
        /// Legacy alias for <see cref="ClosingComponentCmPerYear"/>. Prefer closing/convergent wording in
        /// new diagnostics so the value reads as a current tendency rather than a boundary type.
        /// </summary>
        public double ConvergingComponentCmPerYear {
            get => _closingComponentCmPerYear;
            set => _closingComponentCmPerYear = value;
        }

        public double ShearComponentCmPerYear { get; set; }

        public SupercontinentBreakupInterfaceDeformationTendency DominantTendency {
            get => _dominantTendency;
            set => _dominantTendency = value;
        }

        /// <summary>Legacy tendency alias retained for older cluster-boundary diagnostics.</summary>
        public SupercontinentBreakupBreakupStyle DominantStyle {
            get => ToLegacyBreakupStyle(_dominantTendency);
            set => _dominantTendency = FromLegacyBreakupStyle(value);
        }

        public bool HasClusterMembershipContext { get; set; }

        public int FirstClusterId { get; set; } = -1;

        public int SecondClusterId { get; set; } = -1;

        public bool HasMaterialData { get; set; }

        public bool IsOceanicInterface { get; set; }

        /// <summary>
        /// True when a material-retention helper could evaluate this neighboring-cell interface.
        /// Retention is diagnostic context for susceptibility here; it does not alter the transmitted
        /// field already used to compute cm/yr relative motion.
        /// </summary>
        public bool HasMaterialRetention { get; set; }

        /// <summary>
        /// Dimensionless material retention in 0..1, where lower values imply weaker or more
        /// contrasting rheology. Susceptibility uses the weakness complement; raw motion remains in
        /// <see cref="RelativeMotionCmPerYear"/>.
        /// </summary>
        public double MaterialRetention { get; set; } =
            TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention;

        /// <summary>
        /// Normalized 0..1 weakness evidence from Level 3 retention, using 1 - retention. It is
        /// heuristic susceptibility evidence, not a measured physical property.
        /// </summary>
        public double RheologyWeaknessSusceptibilityScore { get; set; }

        /// <summary>
        /// Normalized 0..1 categorical contrast evidence, with continent/ocean and craton/orogen style
        /// contacts boosted because Apple Pie VA-style supercontinent breakup commonly exploits weak or
        /// high-contrast inherited structures.
        /// </summary>
        public double MaterialContrastSusceptibilityScore { get; set; }

        /// <summary>
        /// Normalized 0..1 evidence from represented weak-zone material. Current MaterialData exposes
        /// orogens/mobile-belt style weakness; failed rifts, aulacogens, sutures, hotspots, and LIP
        /// markers require future explicit data before they can contribute.
        /// </summary>
        public double WeakZoneSusceptibilityScore { get; set; }

        /// <summary>
        /// Normalized 0..1 suppression for craton-to-craton interiors. Craton margins can still score
        /// through contrast or weakness evidence, but craton interiors are down-weighted because strong
        /// rigid domains should generally resist rifting.
        /// </summary>
        public double CratonInteriorSuppressionScore { get; set; }

        /// <summary>
        /// Signed cluster context used after final co-moving cluster membership exists. Positive values
        /// mean neighboring cells belong to different clusters; negative values mean the interface lies
        /// inside one cluster. This context never creates deformation without the raw interface
        /// diagnostic.
        /// </summary>
        public double ClusterContextSusceptibilityScore { get; set; }

        /// <summary>
        /// Dimensionless susceptibility multiplier applied to candidate component scores. This is
        /// heuristic weighting only; it is intentionally separate from cm/yr physical readouts.
        /// </summary>
        public double GeologicalSusceptibilityMultiplier { get; set; } = 1.0d;

        public double OpeningCandidateBaseScore { get; set; }

        public double ClosingCandidateBaseScore { get; set; }

        public double ShearCandidateBaseScore { get; set; }

        public double MixedCandidateBaseScore { get; set; }

        public double WeightedOpeningCandidateScore { get; set; }

        public double WeightedClosingCandidateScore { get; set; }

        public double WeightedShearCandidateScore { get; set; }

        public double WeightedMixedCandidateScore { get; set; }

        public double DominantWeightedCandidateScore { get; set; }

        public SupercontinentBreakupInterfaceDeformationTendency DominantWeightedCandidateTendency { get; set; } =
            SupercontinentBreakupInterfaceDeformationTendency.None;

        public string DeformationPotentialStrongestEvidenceChannel { get; set; }

        public string DeformationPotentialMaterialContextTag { get; set; }

        public string DeformationPotentialPrimarySourceId { get; set; }

        public string DeformationPotentialSecondarySourceId { get; set; }

        public bool IsInterClusterDeformationPotential { get; set; }

        public bool CratonInteriorOpeningSuppressed { get; set; }

        public double DeformationPotentialScore {
            get => DominantWeightedCandidateScore;
            set => DominantWeightedCandidateScore = value;
        }

        public SupercontinentBreakupInterfaceDeformationTendency DeformationPotentialClass {
            get => DominantWeightedCandidateTendency;
            set => DominantWeightedCandidateTendency = value;
        }

        public string DiagnosticStatus { get; set; }

        private static SupercontinentBreakupBreakupStyle ToLegacyBreakupStyle(
            SupercontinentBreakupInterfaceDeformationTendency tendency) {
            return tendency switch {
                SupercontinentBreakupInterfaceDeformationTendency.Opening =>
                    SupercontinentBreakupBreakupStyle.Divergent,
                SupercontinentBreakupInterfaceDeformationTendency.Closing =>
                    SupercontinentBreakupBreakupStyle.Compressive,
                SupercontinentBreakupInterfaceDeformationTendency.Shearing =>
                    SupercontinentBreakupBreakupStyle.Shearing,
                SupercontinentBreakupInterfaceDeformationTendency.Mixed =>
                    SupercontinentBreakupBreakupStyle.MixedOblique,
                _ => SupercontinentBreakupBreakupStyle.Weak
            };
        }

        private static SupercontinentBreakupInterfaceDeformationTendency FromLegacyBreakupStyle(
            SupercontinentBreakupBreakupStyle style) {
            return style switch {
                SupercontinentBreakupBreakupStyle.Divergent =>
                    SupercontinentBreakupInterfaceDeformationTendency.Opening,
                SupercontinentBreakupBreakupStyle.Compressive =>
                    SupercontinentBreakupInterfaceDeformationTendency.Closing,
                SupercontinentBreakupBreakupStyle.Shearing =>
                    SupercontinentBreakupInterfaceDeformationTendency.Shearing,
                SupercontinentBreakupBreakupStyle.MixedOblique =>
                    SupercontinentBreakupInterfaceDeformationTendency.Mixed,
                _ => SupercontinentBreakupInterfaceDeformationTendency.Weak
            };
        }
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

    /// <summary>
    /// Records how far the co-moving cluster derivation advanced for a run so editor and runtime readouts
    /// can distinguish disabled, unavailable, pending, and completed interpretations.
    /// </summary>
    public enum SupercontinentBreakupClusterDerivationStatus {
        /// <summary>Cluster derivation was intentionally skipped by the editor derivation checkbox.</summary>
        NotRequested = 0,

        /// <summary>The transmitted field exists, but this phase has not yet derived cluster memberships.</summary>
        NotYetDerived = 1,

        /// <summary>Cluster derivation was requested but the transmitted field or required payload was missing.</summary>
        Unavailable = 2,

        /// <summary>Cluster memberships were derived from the current transmitted field.</summary>
        Derived = 3,

        /// <summary>Cluster memberships were reused from a previously materialized compatible field.</summary>
        DerivedFromCachedField = 4
    }

    /// <summary>
    /// Per-interface compatibility readout used by the future cluster derivation to explain why two
    /// neighboring cells did or did not belong to the same co-moving cluster. Motion values are evaluated
    /// in the neighboring-cell interface midpoint tangent plane, so the reported differences are not raw
    /// cross-surface vector comparisons.
    /// </summary>
    public sealed class SupercontinentBreakupClusterAffinityDiagnostic {
        public int InterfaceId { get; set; } = -1;

        public int FirstCellIndex { get; set; } = -1;

        public int SecondCellIndex { get; set; } = -1;

        public double BaseCoMotionToleranceCmPerYear { get; set; }

        public double BaseSpeedToleranceCmPerYear { get; set; }

        public double MaximumClusterDirectionResidualDegrees { get; set; }

        /// <summary>
        /// Legacy per-interface direction-difference threshold name. Euler-pole residual clusterisation
        /// keeps this populated for older diagnostic readers, but it is not the membership metric.
        /// </summary>
        public double DirectionToleranceDegrees {
            get => MaximumClusterDirectionResidualDegrees;
            set => MaximumClusterDirectionResidualDegrees = value;
        }

        public bool HasMaterialRetention { get; set; }

        /// <summary>
        /// Material transmission retention retained as readout context only. Direction-only
        /// clusterisation does not use material composition as a membership gate.
        /// </summary>
        public double MaterialRetention { get; set; } =
            TransmittedAppliedMotionMediumDefaults.Level1NeutralInterfaceRetention;

        /// <summary>
        /// Legacy material-cohesion readout retained for compatibility. Direction-only clusterisation
        /// keeps material context diagnostic-only and does not widen or narrow membership tolerance.
        /// </summary>
        public double CohesionScore { get; set; } = 0.5d;

        /// <summary>
        /// Legacy compatibility readout. Direction-only clusterisation keeps this at neutral and does not
        /// apply material-derived tolerance multipliers.
        /// </summary>
        public double CohesionToleranceMultiplier { get; set; } = 1.0d;

        public double EffectiveCoMotionToleranceCmPerYear { get; set; }

        public double EffectiveSpeedToleranceCmPerYear { get; set; }

        public double DirectionDifferenceDegrees { get; set; }

        public double SpeedDifferenceCmPerYear { get; set; }

        public bool IsSpeedMagnitudeConsidered { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultConsiderClusterSpeedMagnitude;

        /// <summary>
        /// Legacy speed-floor readout retained for compatibility. Direction-only clusterisation ignores
        /// speed magnitude and uses stored direction availability instead.
        /// </summary>
        public double MinimumClusterTransmittedSpeedCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterTransmittedSpeedCmPerYear;

        public bool HasTransmittedMotionSamples { get; set; }

        /// <summary>Whether the first neighboring cell has a usable stored transmitted-motion direction.</summary>
        public bool FirstCellHasTransmittedDirection { get; set; }

        /// <summary>Whether the second neighboring cell has a usable stored transmitted-motion direction.</summary>
        public bool SecondCellHasTransmittedDirection { get; set; }

        /// <summary>Legacy compatibility flag; true when the first neighboring cell has a sample.</summary>
        public bool FirstCellMeetsClusterSpeedFloor { get; set; }

        /// <summary>Legacy compatibility flag; true when the second neighboring cell has a sample.</summary>
        public bool SecondCellMeetsClusterSpeedFloor { get; set; }

        /// <summary>Legacy compatibility flag; true when both neighboring cells have transmitted samples.</summary>
        public bool MeetsClusterSpeedFloor { get; set; }

        public bool IsRelativeMotionCompatible { get; set; }

        public bool IsSpeedCompatible { get; set; }

        public bool DirectionCompatibilityAvailable { get; set; }

        public bool IsDirectionCompatible { get; set; }

        /// <summary>
        /// Direction-availability adjacency decision. A true value means both neighboring cells have
        /// transmitted samples and usable stored directions; the selected cluster metric makes the final
        /// membership decision.
        /// </summary>
        public bool IsClusterLinkCandidate { get; set; }

        public bool IsCoMotionCompatible { get; set; }

        public string DiagnosticStatus { get; set; }
    }

    /// <summary>
    /// Cell-level cluster membership. Representative motions remain in the local surface interpretation
    /// used by the derivation; consumers should not treat them as free-floating Euclidean vectors.
    /// </summary>
    public sealed class SupercontinentBreakupClusterMembership {
        public int ClusterId { get; set; } = -1;

        public List<int> CellIndices { get; set; } = new();

        public List<int> SourceProvisionalClusterIds { get; set; } = new();

        public bool IsMicroCluster { get; set; }

        public bool WasMergedMicroCluster { get; set; }

        public double AreaKm2 { get; set; }

        public double MeanTransmittedSpeedCmPerYear { get; set; }

        public double PeakTransmittedSpeedCmPerYear { get; set; }

        public Double3 RepresentativeMotionCmPerYear { get; set; } = Double3.zero;

        public Double3 RepresentativeMotionDirection { get; set; } = Double3.zero;

        /// <summary>
        /// True when the cluster has a valid direction-only angular-velocity fit. The axis direction is
        /// dimensionless because membership ignores speed and uses only the direction of Omega x centre.
        /// </summary>
        public bool HasFittedEulerPole { get; set; }

        public Double3 FittedEulerPoleDirection { get; set; } = Double3.zero;

        public double MeanDirectionResidualDegrees { get; set; }

        public double MaxDirectionResidualDegrees { get; set; }

        public double RmsSphericalFlowCoherenceErrorDegrees { get; set; }

        public double MaxSphericalFlowCoherenceErrorDegrees { get; set; }

        public int SphericalFlowComparableInterfaceCount { get; set; }

        public int SphericalFlowAcceptedInterfaceCount { get; set; }

        public int OceanicCellCount { get; set; }

        public int ContinentalCellCount { get; set; }

        public int CratonCellCount { get; set; }

        public int OrogenCellCount { get; set; }

        public int MaterialUnknownCellCount { get; set; }

        public string DiagnosticStatus { get; set; }
    }

    /// <summary>
    /// Compact per-cluster readout intended for summaries, legends, and overview panels that do not need
    /// every member cell.
    /// </summary>
    public sealed class SupercontinentBreakupClusterSummary {
        public int ClusterId { get; set; } = -1;

        public int CellCount { get; set; }

        public double AreaKm2 { get; set; }

        public bool IsMicroCluster { get; set; }

        public bool WasMergedMicroCluster { get; set; }

        public double MeanTransmittedSpeedCmPerYear { get; set; }

        public double PeakTransmittedSpeedCmPerYear { get; set; }

        public bool HasFittedEulerPole { get; set; }

        public Double3 FittedEulerPoleDirection { get; set; } = Double3.zero;

        public double MeanDirectionResidualDegrees { get; set; }

        public double MaxDirectionResidualDegrees { get; set; }

        public double RmsSphericalFlowCoherenceErrorDegrees { get; set; }

        public double MaxSphericalFlowCoherenceErrorDegrees { get; set; }

        public int SphericalFlowComparableInterfaceCount { get; set; }

        public int SphericalFlowAcceptedInterfaceCount { get; set; }

        public int InternalClusterBoundaryCount { get; set; }

        public int OceanicCellCount { get; set; }

        public int ContinentalCellCount { get; set; }

        public int CratonCellCount { get; set; }

        public int OrogenCellCount { get; set; }

        public int MaterialUnknownCellCount { get; set; }

        public string DiagnosticStatus { get; set; }
    }

    /// <summary>
    /// Legacy diagnostic envelope for prior area-based cleanup. Direction-only clusterisation no longer
    /// creates these records, but the type remains so older cached result envelopes deserialize.
    /// </summary>
    public sealed class SupercontinentBreakupMicroClusterMergeDiagnostic {
        public int ProvisionalClusterId { get; set; } = -1;

        public int MergedIntoProvisionalClusterId { get; set; } = -1;

        public int FinalClusterId { get; set; } = -1;

        public int CellCount { get; set; }

        public double AreaKm2 { get; set; }

        public bool WasMerged { get; set; }

        public bool RemainedUnmerged { get; set; }

        public int SharedInterfaceCount { get; set; }

        public int BestInterfaceId { get; set; } = -1;

        public double BestAffinityScore { get; set; }

        public string DiagnosticStatus { get; set; }
    }

    /// <summary>
    /// Diagnostic for an interface between two derived clusters. Relative motion components are reported
    /// in cm/yr so breakup style remains meaningful across mesh resolutions.
    /// </summary>
    public sealed class SupercontinentBreakupInternalClusterBoundaryDiagnostic {
        private double _openingComponentCmPerYear;
        private double _closingComponentCmPerYear;
        private SupercontinentBreakupInterfaceDeformationTendency _dominantTendency =
            SupercontinentBreakupInterfaceDeformationTendency.Weak;

        public int InterfaceId { get; set; } = -1;

        public int FirstClusterId { get; set; } = -1;

        public int SecondClusterId { get; set; } = -1;

        public int FirstCellIndex { get; set; } = -1;

        public int SecondCellIndex { get; set; } = -1;

        public double RelativeMotionMagnitudeCmPerYear { get; set; }

        public double OpeningComponentCmPerYear {
            get => _openingComponentCmPerYear;
            set => _openingComponentCmPerYear = value;
        }

        public double SeparatingComponentCmPerYear {
            get => _openingComponentCmPerYear;
            set => _openingComponentCmPerYear = value;
        }

        public double ClosingComponentCmPerYear {
            get => _closingComponentCmPerYear;
            set => _closingComponentCmPerYear = value;
        }

        public double ConvergingComponentCmPerYear {
            get => _closingComponentCmPerYear;
            set => _closingComponentCmPerYear = value;
        }

        public double ShearComponentCmPerYear { get; set; }

        public SupercontinentBreakupInterfaceDeformationTendency DominantTendency {
            get => _dominantTendency;
            set => _dominantTendency = value;
        }

        public SupercontinentBreakupBreakupStyle DominantStyle {
            get => _dominantTendency switch {
                SupercontinentBreakupInterfaceDeformationTendency.Opening =>
                    SupercontinentBreakupBreakupStyle.Divergent,
                SupercontinentBreakupInterfaceDeformationTendency.Closing =>
                    SupercontinentBreakupBreakupStyle.Compressive,
                SupercontinentBreakupInterfaceDeformationTendency.Shearing =>
                    SupercontinentBreakupBreakupStyle.Shearing,
                SupercontinentBreakupInterfaceDeformationTendency.Mixed =>
                    SupercontinentBreakupBreakupStyle.MixedOblique,
                _ => SupercontinentBreakupBreakupStyle.Weak
            };
            set => _dominantTendency = value switch {
                SupercontinentBreakupBreakupStyle.Divergent =>
                    SupercontinentBreakupInterfaceDeformationTendency.Opening,
                SupercontinentBreakupBreakupStyle.Compressive =>
                    SupercontinentBreakupInterfaceDeformationTendency.Closing,
                SupercontinentBreakupBreakupStyle.Shearing =>
                    SupercontinentBreakupInterfaceDeformationTendency.Shearing,
                SupercontinentBreakupBreakupStyle.MixedOblique =>
                    SupercontinentBreakupInterfaceDeformationTendency.Mixed,
                _ => SupercontinentBreakupInterfaceDeformationTendency.Weak
            };
        }

        public bool HasMaterialRetention { get; set; }

        public double MaterialRetention { get; set; }

        public double CohesionScore { get; set; }

        public string DiagnosticStatus { get; set; }
    }

    /// <summary>
    /// Diagnostic for a neighboring-cell interface that could not join a growing cluster because the
    /// refitted Euler pole would leave at least one member above the surfaced angular residual limit.
    /// </summary>
    public sealed class SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic {
        public int InterfaceId { get; set; } = -1;

        public int AttemptedClusterId { get; set; } = -1;

        public int FirstCellIndex { get; set; } = -1;

        public int SecondCellIndex { get; set; } = -1;

        public bool HasFittedEulerPole { get; set; }

        public Double3 FittedEulerPoleDirection { get; set; } = Double3.zero;

        public double MeanDirectionResidualDegrees { get; set; }

        public double MaxDirectionResidualDegrees { get; set; }

        public bool RejectedByRheologyCost { get; set; }

        public double RheologyInterfaceCost { get; set; }

        public double RheologyPenaltyDegrees { get; set; }

        public string DiagnosticStatus { get; set; }
    }

    /// <summary>
    /// Full cluster interpretation envelope for a supercontinent breakup run. Phase one populates the
    /// requested settings and derivation status; later phases fill memberships, summaries, and internal
    /// cluster boundary diagnostics from the same transmitted field contract.
    /// </summary>
    public sealed class SupercontinentBreakupClusterResult {
        public SupercontinentBreakupClusterDerivationStatus Status { get; set; } =
            SupercontinentBreakupClusterDerivationStatus.NotYetDerived;

        public SupercontinentBreakupClusterRunMode RunMode { get; set; } =
            SupercontinentBreakupClusterRunMode.FieldWithClusters;

        public SupercontinentBreakupClusterMetric Metric { get; set; } =
            SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual;

        public string DiagnosticStatus { get; set; }

        /// <summary>
        /// Legacy compatibility readout. Direction-only clusterisation ignores vector magnitude.
        /// </summary>
        public double CoMotionToleranceCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCoMotionToleranceCmPerYear;

        /// <summary>
        /// Active maximum angular residual in degrees for the fitted Euler-pole cluster model.
        /// </summary>
        public double MaximumClusterDirectionResidualDegrees { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMaximumClusterDirectionResidualDegrees;

        public double SphericalFlowCoherenceToleranceDegrees { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultSphericalFlowCoherenceToleranceDegrees;

        /// <summary>
        /// Legacy result alias for <see cref="MaximumClusterDirectionResidualDegrees"/>. The active
        /// membership metric is fitted-pole residual, not pairwise direction tolerance.
        /// </summary>
        public double DirectionToleranceDegrees {
            get => MaximumClusterDirectionResidualDegrees;
            set => MaximumClusterDirectionResidualDegrees = value;
        }

        /// <summary>
        /// Legacy compatibility readout. Direction-only clusterisation ignores scalar speed magnitude.
        /// </summary>
        public double SpeedToleranceCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterSpeedToleranceCmPerYear;

        /// <summary>
        /// Legacy compatibility readout. The active cluster result never gates by scalar speed magnitude.
        /// </summary>
        public bool ConsiderSpeedMagnitude { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultConsiderClusterSpeedMagnitude;

        /// <summary>
        /// Legacy compatibility readout. The active cluster result does not apply a speed floor.
        /// </summary>
        public double MinimumTransmittedSpeedCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterTransmittedSpeedCmPerYear;

        /// <summary>
        /// Legacy compatibility readout. Direction-only clusterisation does not use material cohesion.
        /// </summary>
        public double CohesionInfluence { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionInfluence;

        public double CohesionToleranceMinimumMultiplier { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMinimumMultiplier;

        public double CohesionToleranceMaximumMultiplier { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMaximumMultiplier;

        /// <summary>
        /// Legacy compatibility readout. Direction-only clusterisation does not merge or hide clusters by
        /// area.
        /// </summary>
        public double MinimumClusterAreaKm2 { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterAreaKm2;

        public double AverageCellAreaKm2 { get; set; }

        public int ClusterCount { get; set; }

        public int MicroClusterCount { get; set; }

        public int MergedMicroClusterCount { get; set; }

        public int UnmergedMicroClusterCount { get; set; }

        public int InternalClusterBoundaryCount { get; set; }

        public int DirectionClusterCandidateCellCount { get; set; }

        public int MissingTransmittedSampleCellCount { get; set; }

        public int DirectionlessTransmittedSampleCellCount { get; set; }

        public int DirectionComparableInterfaceCount { get; set; }

        public int AcceptedDirectionInterfaceCount { get; set; }

        public int RejectedHighResidualInterfaceCount { get; set; }

        public double RmsSphericalFlowCoherenceErrorDegrees { get; set; }

        public double MaxSphericalFlowCoherenceErrorDegrees { get; set; }

        public int SphericalFlowComparableInterfaceCount { get; set; }

        public int SphericalFlowAcceptedInterfaceCount { get; set; }

        public bool RigidDomainPreclusteringEnabled { get; set; }

        public bool RheologyAwareInterfaceCostEnabled { get; set; }

        public int RheologyCostComparableInterfaceCount { get; set; }

        public int RheologyCostAcceptedJoinCount { get; set; }

        public int RheologyCostRejectedJoinCount { get; set; }

        public double AcceptedRheologyInterfaceCostMean { get; set; }

        public double AcceptedRheologyInterfaceCostMax { get; set; }

        public double RejectedRheologyInterfaceCostMean { get; set; }

        public double RejectedRheologyInterfaceCostMax { get; set; }

        public int RigidDomainSeedCount { get; set; }

        public int RigidDomainCandidateCellCount { get; set; }

        public int RigidDomainMissingTransmittedSampleCellCount { get; set; }

        public int RigidDomainDirectionlessTransmittedSampleCellCount { get; set; }

        public List<SupercontinentBreakupClusterMembership> Memberships { get; set; } = new();

        public List<SupercontinentBreakupClusterSummary> ClusterSummaries { get; set; } = new();

        public List<SupercontinentBreakupMicroClusterMergeDiagnostic> MicroClusterMergeDiagnostics { get; set; } =
            new();

        public List<SupercontinentBreakupInternalClusterBoundaryDiagnostic> InternalClusterBoundaries { get; set; } =
            new();

        public List<SupercontinentBreakupClusterAffinityDiagnostic> InterfaceAffinities { get; set; } = new();

        public List<SupercontinentBreakupRejectedHighResidualInterfaceDiagnostic> RejectedHighResidualInterfaces { get; set; } =
            new();

        public List<SupercontinentBreakupRigidDomainSeedDiagnostic> RigidDomainSeedDiagnostics { get; set; } =
            new();
    }

    /// <summary>
    /// Per-seed diagnostic for optional rigid-domain preclustering. The member cells are craton /
    /// rigid-domain cells that had both transmitted samples and stored transmitted-motion directions;
    /// missing or directionless cells are counted at result level and are intentionally excluded.
    /// </summary>
    public sealed class SupercontinentBreakupRigidDomainSeedDiagnostic {
        public int SeedId { get; set; } = -1;

        public int MemberCellCount { get; set; }

        public int ComponentCandidateCellCount { get; set; }

        public int ExcludedMissingTransmittedSampleCellCount { get; set; }

        public int ExcludedDirectionlessTransmittedSampleCellCount { get; set; }

        public double InternalDirectionRmsErrorDegrees { get; set; }

        public double InternalDirectionMaxErrorDegrees { get; set; }

        public string DiagnosticStatus { get; set; }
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

        public bool InterfaceDeformationDiagnosticRequested { get; set; } = true;

        public bool HasInterfaceDeformationDiagnostics { get; set; }

        public bool IncludeInterClusterDeformationPotential { get; set; } = true;

        public bool IncludeIntraClusterDeformationPotential { get; set; } = true;

        public bool UseOneRingDeformationPotentialSmoothing { get; set; } = true;

        public double MinimumClusterRelativeMotionCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterRelativeMotionCmPerYear;

        public double MinimumSourceContributionSpeedCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumSourceContributionSpeedCmPerYear;

        public double MinimumSourceDivergenceAngleDegrees { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumSourceDivergenceAngleDegrees;

        public double MinimumResidualTensionCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumResidualTensionCmPerYear;

        public int InterfaceComparableCount { get; set; }

        public int InterfaceWeakCount { get; set; }

        public int InterfaceOpeningDominantCount { get; set; }

        public int InterfaceClosingDominantCount { get; set; }

        public int InterfaceShearDominantCount { get; set; }

        public int InterfaceMixedCount { get; set; }

        /// <summary>
        /// Comparable deformation diagnostics whose two cells belong to different final clusters. This
        /// count is populated only when cluster membership context exists; it is cluster context, not an
        /// input to the interface-owned opening/closing/shear calculation.
        /// </summary>
        public int InternalClusterBoundaryComparableInterfaceCount { get; set; }

        public bool UseGeologicalSusceptibilityWeighting { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultUseGeologicalSusceptibilityWeighting;

        public double RheologySusceptibilityInfluence { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultRheologySusceptibilityInfluence;

        public double MaterialContrastSusceptibilityInfluence { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMaterialContrastSusceptibilityInfluence;

        public double WeakZoneSusceptibilityInfluence { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultWeakZoneSusceptibilityInfluence;

        public double ClusterSeparationSusceptibilityInfluence { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterSeparationSusceptibilityInfluence;

        public int DeformationPotentialInterfaceCount { get; set; }

        public int OpeningPotentialInterfaceCount { get; set; }

        public int ClosingPotentialInterfaceCount { get; set; }

        public int ShearingPotentialInterfaceCount { get; set; }

        public int MixedPotentialInterfaceCount { get; set; }

        public double PeakDeformationPotentialScore { get; set; }

        public double MeanDeformationPotentialScore { get; set; }

        /// <summary>
        /// Legacy summary aliases retained for cached result compatibility. Deformation potential now
        /// owns these counts and scores; "weighted candidate" refers to the retired product wording.
        /// </summary>
        public int WeightedDeformationCandidateInterfaceCount {
            get => DeformationPotentialInterfaceCount;
            set => DeformationPotentialInterfaceCount = value;
        }

        public int WeightedOpeningCandidateInterfaceCount {
            get => OpeningPotentialInterfaceCount;
            set => OpeningPotentialInterfaceCount = value;
        }

        public int WeightedClosingCandidateInterfaceCount {
            get => ClosingPotentialInterfaceCount;
            set => ClosingPotentialInterfaceCount = value;
        }

        public int WeightedShearCandidateInterfaceCount {
            get => ShearingPotentialInterfaceCount;
            set => ShearingPotentialInterfaceCount = value;
        }

        public int WeightedMixedCandidateInterfaceCount {
            get => MixedPotentialInterfaceCount;
            set => MixedPotentialInterfaceCount = value;
        }

        public double PeakWeightedDeformationCandidateScore {
            get => PeakDeformationPotentialScore;
            set => PeakDeformationPotentialScore = value;
        }

        public double MeanWeightedDeformationCandidateScore {
            get => MeanDeformationPotentialScore;
            set => MeanDeformationPotentialScore = value;
        }

        public bool PlanetTransmittedConsideredComposition { get; set; } = true;

        public TransmittedAppliedMotionAnalysisLevel PlanetTransmittedAnalysisLevel { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel;

        public double PlanetTransmittedCompositionInfluence { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence;

        public double PlanetTransmittedRheologyRetentionMinimum { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum;

        public double PlanetTransmittedRheologyRetentionMaximum { get; set; } =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum;

        public SupercontinentBreakupClusterRunMode ClusterRunMode { get; set; } =
            SupercontinentBreakupClusterRunMode.FieldWithClusters;

        public SupercontinentBreakupClusterMetric ClusterMetric { get; set; } =
            SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual;

        public bool ApplyRigidDomainPreclustering { get; set; }

        public bool UseRheologyAwareInterfaceCost { get; set; }

        public double ClusterCoMotionToleranceCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCoMotionToleranceCmPerYear;

        public double ClusterDirectionToleranceDegrees { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterDirectionToleranceDegrees;

        public double MaximumClusterDirectionResidualDegrees {
            get => ClusterDirectionToleranceDegrees;
            set => ClusterDirectionToleranceDegrees = value;
        }

        public double SphericalFlowCoherenceToleranceDegrees { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultSphericalFlowCoherenceToleranceDegrees;

        public double ClusterSpeedToleranceCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterSpeedToleranceCmPerYear;

        public bool ClusterConsiderSpeedMagnitude { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultConsiderClusterSpeedMagnitude;

        /// <summary>
        /// Legacy compatibility readout. The active cluster result does not apply a speed floor.
        /// </summary>
        public double MinimumClusterTransmittedSpeedCmPerYear { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterTransmittedSpeedCmPerYear;

        public double ClusterCohesionInfluence { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionInfluence;

        /// <summary>
        /// Legacy compatibility readout. Direction-only clusterisation ignores material-cohesion
        /// tolerance envelopes.
        /// </summary>
        public double ClusterCohesionToleranceMinimumMultiplier { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMinimumMultiplier;

        /// <summary>
        /// Legacy compatibility readout. Direction-only clusterisation ignores material-cohesion
        /// tolerance envelopes.
        /// </summary>
        public double ClusterCohesionToleranceMaximumMultiplier { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionToleranceMaximumMultiplier;

        public double MinimumClusterAreaKm2 { get; set; } =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterAreaKm2;

        public SupercontinentBreakupClusterDerivationStatus ClusterDerivationStatus { get; set; } =
            SupercontinentBreakupClusterDerivationStatus.NotYetDerived;

        public int ClusterCandidateCellCount { get; set; }

        public int ClusterMissingTransmittedSampleCellCount { get; set; }

        public int ClusterDirectionlessTransmittedSampleCellCount { get; set; }

        public int ClusterDirectionComparableInterfaceCount { get; set; }

        public int ClusterAcceptedDirectionInterfaceCount { get; set; }

        public int ClusterRejectedHighResidualInterfaceCount { get; set; }

        public double ClusterRmsSphericalFlowCoherenceErrorDegrees { get; set; }

        public double ClusterMaxSphericalFlowCoherenceErrorDegrees { get; set; }

        public int ClusterSphericalFlowComparableInterfaceCount { get; set; }

        public int ClusterSphericalFlowAcceptedInterfaceCount { get; set; }

        public int ClusterRigidDomainSeedCount { get; set; }

        public int ClusterRigidDomainCandidateCellCount { get; set; }

        public int ClusterRigidDomainMissingTransmittedSampleCellCount { get; set; }

        public int ClusterRigidDomainDirectionlessTransmittedSampleCellCount { get; set; }

        public int ClusterRheologyCostComparableInterfaceCount { get; set; }

        public int ClusterRheologyCostAcceptedJoinCount { get; set; }

        public int ClusterRheologyCostRejectedJoinCount { get; set; }

        public double ClusterAcceptedRheologyInterfaceCostMean { get; set; }

        public double ClusterAcceptedRheologyInterfaceCostMax { get; set; }

        public double ClusterRejectedRheologyInterfaceCostMean { get; set; }

        public double ClusterRejectedRheologyInterfaceCostMax { get; set; }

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

        public SupercontinentBreakupClusterResult ClusterResult { get; set; } = new();

        public TransmittedAppliedMotionResult PlanetTransmittedMotionField { get; set; }

        public SupercontinentBreakupSourceResolvedMotionSet SourceResolvedTransmittedMotionFields { get; set; }
    }
}
