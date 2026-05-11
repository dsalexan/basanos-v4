using System;
using System.Collections.Generic;

using Basanos.Runtime.Planet;
using UnityEngine;

using FeatureTimeline = Basanos.Runtime.Features.Timeline.Timeline;

namespace Basanos.Runtime.Features.Kinematics.AppliedMotion {
    /// <summary>
    /// Explicit sampling inputs shared by direct and transmitted applied-motion services.
    /// Time is expressed in Ma and any derived display duration is expressed in Myr.
    /// Support width is author-facing and expressed in km.
    /// </summary>
    public sealed class AppliedMotionSamplingContext {
        // Shared conservative near-margin heuristic until the project documents
        // a stronger research-backed default support width for discovery.
        public const double DefaultSupportWidthKm = 750d;

        /// <summary>
        /// Mesh resolution used for any cell-based sampling or anchor-resolution conversion.
        /// </summary>
        public int Resolution { get; set; }

        /// <summary>
        /// Geological time in Ma. When omitted, callers may fall back to the live Timeline singleton.
        /// </summary>
        public double? TimeMa { get; set; }

        /// <summary>
        /// Optional presentation duration in Myr for derived displacement previews.
        /// Applied-motion outputs remain velocities in cm/yr.
        /// </summary>
        public double DurationMyr { get; set; }

        /// <summary>
        /// Physical neighborhood around the target that may participate in discovery or transmission.
        /// Expressed in km, not in cells.
        /// </summary>
        public double SupportWidthKm { get; set; }

        /// <summary>
        /// Optional FeaturesManager override for edit-mode or test contexts.
        /// </summary>
        public FeaturesManager FeaturesManager { get; set; }

        /// <summary>
        /// Optional analysis-local subduction convergence overrides in cm/yr, keyed by source feature ID.
        /// When present, these override only trench-normal convergence for this sampling request.
        /// Rollback and trench-parallel shear still come from the authored source feature.
        /// </summary>
        public IReadOnlyDictionary<string, double> SubductionConvergenceRateOverridesCmPerYear { get; set; }

        public static AppliedMotionSamplingContext Ensure(AppliedMotionSamplingContext context) {
            context ??= new AppliedMotionSamplingContext();
            if (context.SupportWidthKm <= 0d) {
                context.SupportWidthKm = DefaultSupportWidthKm;
            }

            return context;
        }

        /// <summary>
        /// Resolves the active geological time, using Timeline only as a fallback.
        /// </summary>
        public double ResolveTimeMa() {
            if (TimeMa.HasValue) {
                return TimeMa.Value;
            }

            FeatureTimeline timeline = UnityEngine.Object.FindFirstObjectByType<FeatureTimeline>();
            return timeline != null ? timeline.CurrentTime : 0d;
        }

        /// <summary>
        /// Resolves the active FeaturesManager without forcing callers into hidden global state.
        /// </summary>
        public FeaturesManager ResolveFeaturesManager() {
            if (FeaturesManager != null) {
                return FeaturesManager;
            }

            return UnityEngine.Object.FindFirstObjectByType<FeaturesManager>();
        }

        public bool TryGetSubductionConvergenceRateOverride(
            string sourceId,
            out double convergenceRateCmPerYear) {
            convergenceRateCmPerYear = 0d;
            if (string.IsNullOrEmpty(sourceId) ||
                SubductionConvergenceRateOverridesCmPerYear == null ||
                !SubductionConvergenceRateOverridesCmPerYear.TryGetValue(
                    sourceId,
                    out double configuredRateCmPerYear)) {
                return false;
            }

            convergenceRateCmPerYear = Math.Max(0d, configuredRateCmPerYear);
            return true;
        }

        public int GetSubductionConvergenceRateOverrideHash() {
            HashCode hash = new();
            if (SubductionConvergenceRateOverridesCmPerYear == null ||
                SubductionConvergenceRateOverridesCmPerYear.Count == 0) {
                return hash.ToHashCode();
            }

            List<string> sourceIds = new(SubductionConvergenceRateOverridesCmPerYear.Keys);
            sourceIds.Sort(StringComparer.Ordinal);
            hash.Add(sourceIds.Count);
            for (int index = 0; index < sourceIds.Count; index++) {
                string sourceId = sourceIds[index];
                hash.Add(sourceId, StringComparer.Ordinal);
                hash.Add(
                    BitConverter.DoubleToInt64Bits(
                        Math.Max(0d, SubductionConvergenceRateOverridesCmPerYear[sourceId])));
            }

            return hash.ToHashCode();
        }
    }
}
