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
        public bool RunCompositionDeltaDiagnostic;
        public double CompositionDeltaDirectionThresholdDegrees =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaDirectionThresholdDegrees;
        public double CompositionDeltaFillMinimumVectorDeltaCmPerYear =
            SupercontinentBreakupAnalysisDefaults.DefaultCompositionDeltaFillMinimumVectorDeltaCmPerYear;
        public List<SupercontinentBreakupSubductionZoneConvergenceEntry> SubductionZoneConvergenceEntries = new();
        public bool ShowCompositionDeltaFills;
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
            SessionState.SetBool(SessionKeyPrefix + "RunCompositionDeltaDiagnostic", RunCompositionDeltaDiagnostic);
            SessionState.SetFloat(
                SessionKeyPrefix + "CompositionDeltaDirectionThresholdDegrees",
                (float)CompositionDeltaDirectionThresholdDegrees);
            SessionState.SetFloat(
                SessionKeyPrefix + "CompositionDeltaFillMinimumVectorDeltaCmPerYear",
                (float)CompositionDeltaFillMinimumVectorDeltaCmPerYear);
            SessionState.SetString(
                SessionKeyPrefix + "SubductionZoneConvergenceEntries",
                JsonUtility.ToJson(new SerializableSupercontinentBreakupSubductionZoneConvergenceEntryList {
                    Items = SubductionZoneConvergenceEntries ?? new List<SupercontinentBreakupSubductionZoneConvergenceEntry>()
                }));
            SessionState.SetBool(SessionKeyPrefix + "ShowCompositionDeltaFills", ShowCompositionDeltaFills);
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
