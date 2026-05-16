using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Analysis.SupercontinentBreakup;
using Basanos.Runtime.Features.Kinematics.AppliedMotion;

using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    [Serializable]
    internal sealed class SerializableSupercontinentBreakupSubductionZoneConvergenceEntryList {
        public List<SupercontinentBreakupSubductionZoneConvergenceEntry> Items = new();
    }

    /// <summary>
    /// SessionState-backed editor state for the Supercontinent Breakup analysis shell.
    /// Transmission fields control the cached field itself; cluster fields below are intentionally
    /// separate so the window can allow cached-field rederivation when only cluster interpretation changes.
    /// Defaults are sourced from runtime product constants so a domain reload, window reopen, or first
    /// launch presents the same scientific assumptions that analysis execution will use.
    /// </summary>
    [Serializable]
    public sealed class SupercontinentBreakupAnalysisWindowState : AnalysisWindowState {
        public bool AnalysisSectionFoldout = true;
        public bool SubductionSettingsFoldout = true;
        public bool AssumptionsFoldout = true;
        public bool SummaryFoldout = true;
        public bool IncludeSourceSummaries;
        public TransmittedAppliedMotionAnalysisLevel TransmissionAnalysisLevel =
            TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel;
        public double TransmissionCompositionInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence;
        public double TransmissionRheologyRetentionMinimum =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum;
        public double TransmissionRheologyRetentionMaximum =
            TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum;
        public double MinimumInterfaceRelativeMotionCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumInterfaceRelativeMotionCmPerYear;
        public bool RunInterfaceDeformationDiagnostics = true;
        public bool IncludeInterClusterDeformationPotential = true;
        public bool IncludeIntraClusterDeformationPotential = true;
        public bool UseOneRingDeformationPotentialSmoothing = true;
        public double MinimumClusterRelativeMotionCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterRelativeMotionCmPerYear;
        public double MinimumSourceContributionSpeedCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumSourceContributionSpeedCmPerYear;
        public double MinimumSourceDivergenceAngleDegrees =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumSourceDivergenceAngleDegrees;
        public double MinimumResidualTensionCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumResidualTensionCmPerYear;
        public bool UseGeologicalSusceptibilityWeighting =
            SupercontinentBreakupAnalysisDefaults.DefaultUseGeologicalSusceptibilityWeighting;
        public double RheologySusceptibilityInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultRheologySusceptibilityInfluence;
        public double MaterialContrastSusceptibilityInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultMaterialContrastSusceptibilityInfluence;
        public double WeakZoneSusceptibilityInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultWeakZoneSusceptibilityInfluence;
        public double ClusterSeparationSusceptibilityInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterSeparationSusceptibilityInfluence;
        public bool RunCompositionDeltaDiagnostic;
        public double CompositionDeltaDirectionThresholdDegrees =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaDirectionThresholdDegrees;
        public double CompositionDeltaFillMinimumVectorDeltaCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaFillMinimumVectorDeltaCmPerYear;
        // Cluster controls are pre-run interpretation settings, not persisted result data. SessionState
        // remembers the user's latest thresholds across editor domain reloads, while each analysis result
        // records its own copied values so stale-setting warnings can compare pending UI against the run.
        public SupercontinentBreakupClusterRunMode ClusterRunMode =
            SupercontinentBreakupClusterRunMode.FieldWithClusters;
        public SupercontinentBreakupClusterMetric ClusterMetric =
            SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual;
        public bool ApplyRigidDomainPreclustering;
        public bool UseRheologyAwareInterfaceCost;
        public double ClusterCoMotionToleranceCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCoMotionToleranceCmPerYear;
        public double ClusterDirectionToleranceDegrees =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterDirectionToleranceDegrees;
        public double SphericalFlowCoherenceToleranceDegrees =
            SupercontinentBreakupAnalysisDefaults.DefaultSphericalFlowCoherenceToleranceDegrees;
        public double ClusterSpeedToleranceCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterSpeedToleranceCmPerYear;
        public double MinimumClusterTransmittedSpeedCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterTransmittedSpeedCmPerYear;
        public bool ConsiderClusterSpeedMagnitude =
            SupercontinentBreakupAnalysisDefaults.DefaultConsiderClusterSpeedMagnitude;
        public double ClusterCohesionInfluence =
            SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionInfluence;
        public double MinimumClusterAreaKm2 =
            SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterAreaKm2;
        public List<SupercontinentBreakupSubductionZoneConvergenceEntry> SubductionZoneConvergenceEntries = new();
        // Visualization toggles are persisted as user display preferences. The runtime builder still
        // gates cluster surfaces on an actually derived cluster result so runs with cluster derivation
        // disabled cannot show stale cluster fills or internal cluster boundary border bands.
        public bool ShowCompositionDeltaFills;
        public bool ShowClusterFills = true;
        public bool ShowInternalClusterBoundaryBorderBands = true;
        public bool ShowDeformationCandidateBorderBands = true;
        public bool ShowAdjacentCellDeformationCandidateFills;
        public double MinimumDeformationCandidateScore =
            SupercontinentBreakupAnalysisDefaults.MinimumVisibleDeformationCandidateScore;
        public bool ShowOpeningCandidates = true;
        public bool ShowClosingCandidates = true;
        public bool ShowShearCandidates = true;
        public bool ShowMixedCandidates = true;
        public bool ShowClusterNumberLabels = true;
        public bool ShowClusterDirectionArrows = true;
        public bool ShowPlanetTransmittedMotionArrows = true;
        public bool ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly;
        public bool ShowZeroMagnitudeTransmittedMotionArrows = true;
        public SupercontinentBreakupArrowLengthMode ArrowLengthMode = SupercontinentBreakupArrowLengthMode.Normalized;
        public double ArrowReferenceSpeedCmPerYear = 5.0d;
        public double ArrowCellPercentage = SupercontinentBreakupVisualizationOptions.MinimumArrowCellPercentage;

        protected override string SessionKeyPrefix => "SupercontinentBreakupAnalysisWindow_";

        protected override void SaveAdditionalSessionState() {
            SessionState.SetBool(SessionKeyPrefix + "AnalysisSectionFoldout", AnalysisSectionFoldout);
            SessionState.SetBool(SessionKeyPrefix + "SubductionSettingsFoldout", SubductionSettingsFoldout);
            SessionState.SetBool(SessionKeyPrefix + "AssumptionsFoldout", AssumptionsFoldout);
            SessionState.SetBool(SessionKeyPrefix + "SummaryFoldout", SummaryFoldout);
            SessionState.SetBool(SessionKeyPrefix + "IncludeSourceSummaries", IncludeSourceSummaries);
            SessionState.SetInt(SessionKeyPrefix + "TransmissionAnalysisLevel", (int)TransmissionAnalysisLevel);
            SessionState.SetFloat(
                SessionKeyPrefix + "TransmissionCompositionInfluence",
                (float)TransmissionCompositionInfluence);
            SessionState.SetFloat(
                SessionKeyPrefix + "TransmissionRheologyRetentionMinimum",
                (float)TransmissionRheologyRetentionMinimum);
            SessionState.SetFloat(
                SessionKeyPrefix + "TransmissionRheologyRetentionMaximum",
                (float)TransmissionRheologyRetentionMaximum);
            SessionState.SetFloat(
                SessionKeyPrefix + "MinimumInterfaceRelativeMotionCmPerYear",
                (float)MinimumInterfaceRelativeMotionCmPerYear);
            SessionState.SetBool(
                SessionKeyPrefix + "RunInterfaceDeformationDiagnostics",
                RunInterfaceDeformationDiagnostics);
            SessionState.SetBool(
                SessionKeyPrefix + "IncludeInterClusterDeformationPotential",
                IncludeInterClusterDeformationPotential);
            SessionState.SetBool(
                SessionKeyPrefix + "IncludeIntraClusterDeformationPotential",
                IncludeIntraClusterDeformationPotential);
            SessionState.SetBool(
                SessionKeyPrefix + "UseOneRingDeformationPotentialSmoothing",
                UseOneRingDeformationPotentialSmoothing);
            SessionState.SetFloat(
                SessionKeyPrefix + "MinimumClusterRelativeMotionCmPerYear",
                (float)MinimumClusterRelativeMotionCmPerYear);
            SessionState.SetFloat(
                SessionKeyPrefix + "MinimumSourceContributionSpeedCmPerYear",
                (float)MinimumSourceContributionSpeedCmPerYear);
            SessionState.SetFloat(
                SessionKeyPrefix + "MinimumSourceDivergenceAngleDegrees",
                (float)MinimumSourceDivergenceAngleDegrees);
            SessionState.SetFloat(
                SessionKeyPrefix + "MinimumResidualTensionCmPerYear",
                (float)MinimumResidualTensionCmPerYear);
            SessionState.SetBool(
                SessionKeyPrefix + "UseGeologicalSusceptibilityWeighting",
                UseGeologicalSusceptibilityWeighting);
            SessionState.SetFloat(
                SessionKeyPrefix + "RheologySusceptibilityInfluence",
                (float)RheologySusceptibilityInfluence);
            SessionState.SetFloat(
                SessionKeyPrefix + "MaterialContrastSusceptibilityInfluence",
                (float)MaterialContrastSusceptibilityInfluence);
            SessionState.SetFloat(
                SessionKeyPrefix + "WeakZoneSusceptibilityInfluence",
                (float)WeakZoneSusceptibilityInfluence);
            SessionState.SetFloat(
                SessionKeyPrefix + "ClusterSeparationSusceptibilityInfluence",
                (float)ClusterSeparationSusceptibilityInfluence);
            SessionState.SetBool(SessionKeyPrefix + "RunCompositionDeltaDiagnostic", RunCompositionDeltaDiagnostic);
            SessionState.SetFloat(
                SessionKeyPrefix + "CompositionDeltaDirectionThresholdDegrees",
                (float)CompositionDeltaDirectionThresholdDegrees);
            SessionState.SetFloat(
                SessionKeyPrefix + "CompositionDeltaFillMinimumVectorDeltaCmPerYear",
                (float)CompositionDeltaFillMinimumVectorDeltaCmPerYear);
            SessionState.SetInt(SessionKeyPrefix + "ClusterRunMode", (int)ClusterRunMode);
            SessionState.SetInt(SessionKeyPrefix + "ClusterMetric", (int)ClusterMetric);
            SessionState.SetBool(
                SessionKeyPrefix + "ApplyRigidDomainPreclustering",
                ApplyRigidDomainPreclustering);
            SessionState.SetBool(
                SessionKeyPrefix + "UseRheologyAwareInterfaceCost",
                UseRheologyAwareInterfaceCost);
            SessionState.SetFloat(
                SessionKeyPrefix + "ClusterCoMotionToleranceCmPerYear",
                (float)ClusterCoMotionToleranceCmPerYear);
            SessionState.SetFloat(
                SessionKeyPrefix + "ClusterDirectionToleranceDegrees",
                (float)ClusterDirectionToleranceDegrees);
            SessionState.SetFloat(
                SessionKeyPrefix + "SphericalFlowCoherenceToleranceDegrees",
                (float)SphericalFlowCoherenceToleranceDegrees);
            SessionState.SetFloat(
                SessionKeyPrefix + "ClusterSpeedToleranceCmPerYear",
                (float)ClusterSpeedToleranceCmPerYear);
            SessionState.SetFloat(
                SessionKeyPrefix + "MinimumClusterTransmittedSpeedCmPerYear",
                (float)MinimumClusterTransmittedSpeedCmPerYear);
            SessionState.SetBool(
                SessionKeyPrefix + "ConsiderClusterSpeedMagnitude",
                ConsiderClusterSpeedMagnitude);
            SessionState.SetFloat(
                SessionKeyPrefix + "ClusterCohesionInfluence",
                (float)ClusterCohesionInfluence);
            SessionState.SetFloat(
                SessionKeyPrefix + "MinimumClusterAreaKm2",
                (float)MinimumClusterAreaKm2);
            SessionState.SetString(
                SessionKeyPrefix + "SubductionZoneConvergenceEntries",
                JsonUtility.ToJson(new SerializableSupercontinentBreakupSubductionZoneConvergenceEntryList {
                    Items = SubductionZoneConvergenceEntries ?? new List<SupercontinentBreakupSubductionZoneConvergenceEntry>()
                }));
            SessionState.SetBool(SessionKeyPrefix + "ShowCompositionDeltaFills", ShowCompositionDeltaFills);
            SessionState.SetBool(SessionKeyPrefix + "ShowClusterFills", ShowClusterFills);
            SessionState.SetBool(
                SessionKeyPrefix + "ShowInternalClusterBoundaryBorderBands",
                ShowInternalClusterBoundaryBorderBands);
            SessionState.SetBool(
                SessionKeyPrefix + "ShowDeformationCandidateBorderBands",
                ShowDeformationCandidateBorderBands);
            SessionState.SetBool(
                SessionKeyPrefix + "ShowAdjacentCellDeformationCandidateFills",
                ShowAdjacentCellDeformationCandidateFills);
            SessionState.SetFloat(
                SessionKeyPrefix + "MinimumDeformationCandidateScore",
                (float)MinimumDeformationCandidateScore);
            SessionState.SetBool(SessionKeyPrefix + "ShowOpeningCandidates", ShowOpeningCandidates);
            SessionState.SetBool(SessionKeyPrefix + "ShowClosingCandidates", ShowClosingCandidates);
            SessionState.SetBool(SessionKeyPrefix + "ShowShearCandidates", ShowShearCandidates);
            SessionState.SetBool(SessionKeyPrefix + "ShowMixedCandidates", ShowMixedCandidates);
            SessionState.SetBool(SessionKeyPrefix + "ShowClusterNumberLabels", ShowClusterNumberLabels);
            SessionState.SetBool(SessionKeyPrefix + "ShowClusterDirectionArrows", ShowClusterDirectionArrows);
            SessionState.SetBool(
                SessionKeyPrefix + "ShowPlanetTransmittedMotionArrows",
                ShowPlanetTransmittedMotionArrows);
            SessionState.SetBool(
                SessionKeyPrefix + "ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly",
                ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly);
            SessionState.SetBool(
                SessionKeyPrefix + "ShowZeroMagnitudeTransmittedMotionArrows",
                ShowZeroMagnitudeTransmittedMotionArrows);
            SessionState.SetInt(SessionKeyPrefix + "ArrowLengthMode", (int)ArrowLengthMode);
            SessionState.SetFloat(SessionKeyPrefix + "ArrowReferenceSpeedCmPerYear", (float)ArrowReferenceSpeedCmPerYear);
            SessionState.SetFloat(SessionKeyPrefix + "ArrowCellPercentage", (float)ArrowCellPercentage);
        }

        protected override void LoadAdditionalSessionState() {
            AnalysisSectionFoldout = SessionState.GetBool(SessionKeyPrefix + "AnalysisSectionFoldout", true);
            SubductionSettingsFoldout = SessionState.GetBool(SessionKeyPrefix + "SubductionSettingsFoldout", true);
            AssumptionsFoldout = SessionState.GetBool(SessionKeyPrefix + "AssumptionsFoldout", true);
            SummaryFoldout = SessionState.GetBool(SessionKeyPrefix + "SummaryFoldout", true);
            bool sourceSummaryOptInDefaultMigrated = SessionState.GetBool(
                SessionKeyPrefix + "IncludeSourceSummariesOptInDefaultMigrated",
                false);
            if (!sourceSummaryOptInDefaultMigrated) {
                IncludeSourceSummaries = false;
                SessionState.SetBool(SessionKeyPrefix + "IncludeSourceSummaries", false);
                SessionState.SetBool(SessionKeyPrefix + "IncludeSourceSummariesOptInDefaultMigrated", true);
            } else {
                IncludeSourceSummaries = SessionState.GetBool(SessionKeyPrefix + "IncludeSourceSummaries", false);
            }
            int savedTransmissionAnalysisLevel = SessionState.GetInt(
                SessionKeyPrefix + "TransmissionAnalysisLevel",
                int.MinValue);
            TransmissionAnalysisLevel = Enum.IsDefined(
                    typeof(TransmittedAppliedMotionAnalysisLevel),
                    savedTransmissionAnalysisLevel)
                ? TransmittedAppliedMotionExecutionProfile.ResolveAnalysisLevel(
                    (TransmittedAppliedMotionAnalysisLevel)savedTransmissionAnalysisLevel)
                : (SessionState.GetBool(
                    SessionKeyPrefix + "ConsiderMaterialCompositionInTransmission",
                    true)
                    ? TransmittedAppliedMotionExecutionProfile.DefaultAnalysisLevel
                    : TransmittedAppliedMotionAnalysisLevel.TopologyOnly);
            float savedTransmissionCompositionInfluence = SessionState.GetFloat(
                SessionKeyPrefix + "TransmissionCompositionInfluence",
                -1f);
            TransmissionCompositionInfluence = savedTransmissionCompositionInfluence >= 0f
                ? SupercontinentBreakupAnalysisDefaults.NormalizeCompositionInfluence(savedTransmissionCompositionInfluence)
                : (SessionState.GetBool(
                    SessionKeyPrefix + "ConsiderMaterialCompositionInTransmission",
                    true)
                    ? SupercontinentBreakupAnalysisDefaults.DefaultCompositionInfluence
                    : SupercontinentBreakupAnalysisDefaults.MinimumCompositionInfluence);
            double savedTransmissionRheologyMinimum = SessionState.GetFloat(
                SessionKeyPrefix + "TransmissionRheologyRetentionMinimum",
                (float)TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMinimum);
            double savedTransmissionRheologyMaximum = SessionState.GetFloat(
                SessionKeyPrefix + "TransmissionRheologyRetentionMaximum",
                (float)TransmittedAppliedMotionExecutionProfile.DefaultRheologyRetentionMaximum);
            TransmissionRheologyRetentionMinimum =
                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMinimum(
                    savedTransmissionRheologyMinimum,
                    savedTransmissionRheologyMaximum);
            TransmissionRheologyRetentionMaximum =
                TransmittedAppliedMotionExecutionProfile.ResolveRheologyRetentionMaximum(
                    savedTransmissionRheologyMinimum,
                    savedTransmissionRheologyMaximum);
            MinimumInterfaceRelativeMotionCmPerYear = Math.Max(
                0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "MinimumInterfaceRelativeMotionCmPerYear",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultMinimumInterfaceRelativeMotionCmPerYear));
            RunInterfaceDeformationDiagnostics = SessionState.GetBool(
                SessionKeyPrefix + "RunInterfaceDeformationDiagnostics",
                true);
            IncludeInterClusterDeformationPotential = SessionState.GetBool(
                SessionKeyPrefix + "IncludeInterClusterDeformationPotential",
                true);
            IncludeIntraClusterDeformationPotential = SessionState.GetBool(
                SessionKeyPrefix + "IncludeIntraClusterDeformationPotential",
                true);
            UseOneRingDeformationPotentialSmoothing = SessionState.GetBool(
                SessionKeyPrefix + "UseOneRingDeformationPotentialSmoothing",
                true);
            MinimumClusterRelativeMotionCmPerYear = Math.Max(
                0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "MinimumClusterRelativeMotionCmPerYear",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterRelativeMotionCmPerYear));
            MinimumSourceContributionSpeedCmPerYear = Math.Max(
                0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "MinimumSourceContributionSpeedCmPerYear",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultMinimumSourceContributionSpeedCmPerYear));
            MinimumSourceDivergenceAngleDegrees = Math.Max(
                0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "MinimumSourceDivergenceAngleDegrees",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultMinimumSourceDivergenceAngleDegrees));
            MinimumResidualTensionCmPerYear = Math.Max(
                0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "MinimumResidualTensionCmPerYear",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultMinimumResidualTensionCmPerYear));
            UseGeologicalSusceptibilityWeighting = SessionState.GetBool(
                SessionKeyPrefix + "UseGeologicalSusceptibilityWeighting",
                SupercontinentBreakupAnalysisDefaults.DefaultUseGeologicalSusceptibilityWeighting);
            RheologySusceptibilityInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                    SessionState.GetFloat(
                        SessionKeyPrefix + "RheologySusceptibilityInfluence",
                        (float)SupercontinentBreakupAnalysisDefaults.DefaultRheologySusceptibilityInfluence),
                    SupercontinentBreakupAnalysisDefaults.DefaultRheologySusceptibilityInfluence);
            MaterialContrastSusceptibilityInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                    SessionState.GetFloat(
                        SessionKeyPrefix + "MaterialContrastSusceptibilityInfluence",
                        (float)SupercontinentBreakupAnalysisDefaults.DefaultMaterialContrastSusceptibilityInfluence),
                    SupercontinentBreakupAnalysisDefaults.DefaultMaterialContrastSusceptibilityInfluence);
            WeakZoneSusceptibilityInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                    SessionState.GetFloat(
                        SessionKeyPrefix + "WeakZoneSusceptibilityInfluence",
                        (float)SupercontinentBreakupAnalysisDefaults.DefaultWeakZoneSusceptibilityInfluence),
                    SupercontinentBreakupAnalysisDefaults.DefaultWeakZoneSusceptibilityInfluence);
            ClusterSeparationSusceptibilityInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeSusceptibilityInfluence(
                    SessionState.GetFloat(
                        SessionKeyPrefix + "ClusterSeparationSusceptibilityInfluence",
                        (float)SupercontinentBreakupAnalysisDefaults.DefaultClusterSeparationSusceptibilityInfluence),
                    SupercontinentBreakupAnalysisDefaults.DefaultClusterSeparationSusceptibilityInfluence);
            RunCompositionDeltaDiagnostic =
                SessionState.GetBool(SessionKeyPrefix + "RunCompositionDeltaDiagnostic", false);
            CompositionDeltaDirectionThresholdDegrees = Math.Max(
                0.0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "CompositionDeltaDirectionThresholdDegrees",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaDirectionThresholdDegrees));
            CompositionDeltaFillMinimumVectorDeltaCmPerYear = Math.Max(
                0.0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "CompositionDeltaFillMinimumVectorDeltaCmPerYear",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaFillMinimumVectorDeltaCmPerYear));
            int storedClusterRunMode = SessionState.GetInt(
                SessionKeyPrefix + "ClusterRunMode",
                (int)SupercontinentBreakupClusterRunMode.FieldWithClusters);
            ClusterRunMode = Enum.IsDefined(typeof(SupercontinentBreakupClusterRunMode), storedClusterRunMode)
                ? (SupercontinentBreakupClusterRunMode)storedClusterRunMode
                : SupercontinentBreakupClusterRunMode.FieldWithClusters;
            int storedClusterMetric = SessionState.GetInt(
                SessionKeyPrefix + "ClusterMetric",
                (int)SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual);
            ClusterMetric = Enum.IsDefined(typeof(SupercontinentBreakupClusterMetric), storedClusterMetric)
                ? (SupercontinentBreakupClusterMetric)storedClusterMetric
                : SupercontinentBreakupClusterMetric.FittedPoleDirectionResidual;
            ApplyRigidDomainPreclustering =
                SessionState.GetBool(SessionKeyPrefix + "ApplyRigidDomainPreclustering", false);
            UseRheologyAwareInterfaceCost =
                SessionState.GetBool(SessionKeyPrefix + "UseRheologyAwareInterfaceCost", false);
            ClusterCoMotionToleranceCmPerYear = Math.Max(
                0.0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "ClusterCoMotionToleranceCmPerYear",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultClusterCoMotionToleranceCmPerYear));
            ClusterDirectionToleranceDegrees = Math.Max(
                0.0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "ClusterDirectionToleranceDegrees",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultClusterDirectionToleranceDegrees));
            SphericalFlowCoherenceToleranceDegrees = Math.Max(
                0.0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "SphericalFlowCoherenceToleranceDegrees",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultSphericalFlowCoherenceToleranceDegrees));
            ClusterSpeedToleranceCmPerYear = Math.Max(
                0.0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "ClusterSpeedToleranceCmPerYear",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultClusterSpeedToleranceCmPerYear));
            MinimumClusterTransmittedSpeedCmPerYear = Math.Max(
                0.0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "MinimumClusterTransmittedSpeedCmPerYear",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterTransmittedSpeedCmPerYear));
            ConsiderClusterSpeedMagnitude = SessionState.GetBool(
                SessionKeyPrefix + "ConsiderClusterSpeedMagnitude",
                SupercontinentBreakupAnalysisDefaults.DefaultConsiderClusterSpeedMagnitude);
            ClusterCohesionInfluence =
                SupercontinentBreakupAnalysisDefaults.NormalizeClusterCohesionInfluence(
                    SessionState.GetFloat(
                        SessionKeyPrefix + "ClusterCohesionInfluence",
                        (float)SupercontinentBreakupAnalysisDefaults.DefaultClusterCohesionInfluence));
            MinimumClusterAreaKm2 = Math.Max(
                0.0d,
                SessionState.GetFloat(
                    SessionKeyPrefix + "MinimumClusterAreaKm2",
                    (float)SupercontinentBreakupAnalysisDefaults.DefaultMinimumClusterAreaKm2));
            string subductionEntriesJson =
                SessionState.GetString(SessionKeyPrefix + "SubductionZoneConvergenceEntries", string.Empty);
            if (!string.IsNullOrWhiteSpace(subductionEntriesJson)) {
                SerializableSupercontinentBreakupSubductionZoneConvergenceEntryList entries =
                    JsonUtility.FromJson<SerializableSupercontinentBreakupSubductionZoneConvergenceEntryList>(
                        subductionEntriesJson);
                SubductionZoneConvergenceEntries = entries?.Items ??
                    new List<SupercontinentBreakupSubductionZoneConvergenceEntry>();
            } else {
                SubductionZoneConvergenceEntries = new List<SupercontinentBreakupSubductionZoneConvergenceEntry>();
            }
            ShowCompositionDeltaFills =
                SessionState.GetBool(SessionKeyPrefix + "ShowCompositionDeltaFills", false);
            ShowClusterFills =
                SessionState.GetBool(SessionKeyPrefix + "ShowClusterFills", true);
            ShowInternalClusterBoundaryBorderBands =
                SessionState.GetBool(SessionKeyPrefix + "ShowInternalClusterBoundaryBorderBands", true);
            ShowDeformationCandidateBorderBands =
                SessionState.GetBool(SessionKeyPrefix + "ShowDeformationCandidateBorderBands", true);
            ShowAdjacentCellDeformationCandidateFills =
                SessionState.GetBool(SessionKeyPrefix + "ShowAdjacentCellDeformationCandidateFills", false);
            MinimumDeformationCandidateScore =
                SupercontinentBreakupVisualizationOptions.ClampDeformationCandidateScore(
                    SessionState.GetFloat(
                        SessionKeyPrefix + "MinimumDeformationCandidateScore",
                        (float)SupercontinentBreakupAnalysisDefaults.MinimumVisibleDeformationCandidateScore));
            ShowOpeningCandidates =
                SessionState.GetBool(SessionKeyPrefix + "ShowOpeningCandidates", true);
            ShowClosingCandidates =
                SessionState.GetBool(SessionKeyPrefix + "ShowClosingCandidates", true);
            ShowShearCandidates =
                SessionState.GetBool(SessionKeyPrefix + "ShowShearCandidates", true);
            ShowMixedCandidates =
                SessionState.GetBool(SessionKeyPrefix + "ShowMixedCandidates", true);
            ShowClusterNumberLabels =
                SessionState.GetBool(SessionKeyPrefix + "ShowClusterNumberLabels", true);
            ShowClusterDirectionArrows =
                SessionState.GetBool(SessionKeyPrefix + "ShowClusterDirectionArrows", true);
            ShowPlanetTransmittedMotionArrows =
                SessionState.GetBool(SessionKeyPrefix + "ShowPlanetTransmittedMotionArrows", true);
            ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly =
                SessionState.GetBool(SessionKeyPrefix + "ShowPlanetTransmittedMotionArrowsForOceanicCrustOnly", false);
            ShowZeroMagnitudeTransmittedMotionArrows =
                SessionState.GetBool(SessionKeyPrefix + "ShowZeroMagnitudeTransmittedMotionArrows", true);
            int storedArrowLengthMode = SessionState.GetInt(
                SessionKeyPrefix + "ArrowLengthMode",
                (int)SupercontinentBreakupArrowLengthMode.Normalized);
            ArrowLengthMode = Enum.IsDefined(
                    typeof(SupercontinentBreakupArrowLengthMode),
                    storedArrowLengthMode)
                ? (SupercontinentBreakupArrowLengthMode)storedArrowLengthMode
                : SupercontinentBreakupArrowLengthMode.Normalized;
            ArrowReferenceSpeedCmPerYear =
                SessionState.GetFloat(SessionKeyPrefix + "ArrowReferenceSpeedCmPerYear", 5.0f);
            ArrowCellPercentage = SupercontinentBreakupVisualizationOptions.ClampArrowCellPercentage(
                SessionState.GetFloat(
                    SessionKeyPrefix + "ArrowCellPercentage",
                    (float)SupercontinentBreakupVisualizationOptions.MinimumArrowCellPercentage));
        }
    }
}
