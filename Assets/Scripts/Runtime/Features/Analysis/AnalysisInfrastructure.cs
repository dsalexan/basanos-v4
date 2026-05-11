using System;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using UnityEngine;

namespace Basanos.Runtime.Features.Analysis {
    /// <summary>
    /// High-level scope for an analysis target.
    /// This lets future analyses distinguish feature-scoped runs from whole-planet runs.
    /// </summary>
    public enum AnalysisSubjectKind : byte {
        Feature = 0,
        Planet = 1
    }

    /// <summary>
    /// Stable descriptor for an analysis type.
    /// Keep IDs stable so future editor tooling, persistence, and visualization routing can depend on them.
    /// </summary>
    public readonly struct AnalysisMetadata {
        public AnalysisMetadata(string id, string displayName, AnalysisSubjectKind subjectKind) {
            if (string.IsNullOrWhiteSpace(id)) {
                throw new ArgumentException("Analysis id must be provided.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(displayName)) {
                throw new ArgumentException("Analysis display name must be provided.", nameof(displayName));
            }

            Id = id;
            DisplayName = displayName;
            SubjectKind = subjectKind;
        }

        public string Id { get; }

        public string DisplayName { get; }

        public AnalysisSubjectKind SubjectKind { get; }
    }

    /// <summary>
    /// Immutable execution context for an analysis run.
    /// Keep runtime/environment details here so settings can stay focused on geological meaning.
    /// </summary>
    public readonly struct AnalysisContext {
        public AnalysisContext(int resolution, bool isPlayMode, double? timelineTimeMa = null) {
            Resolution = resolution;
            IsPlayMode = isPlayMode;
            TimelineTimeMa = timelineTimeMa;
        }

        public int Resolution { get; }

        public bool IsPlayMode { get; }

        public double? TimelineTimeMa { get; }
    }

    /// <summary>
    /// Marker interface for analysis-specific settings.
    /// Execution environment such as mesh resolution belongs in <see cref="AnalysisContext"/>,
    /// while geological or workflow semantics stay on the concrete settings type.
    /// </summary>
    public interface IAnalysisSettings {
    }

    public interface IAnalysisResult {
        bool Success { get; }

        string ErrorMessage { get; }
    }

    public interface IAnalysisDefinition {
        AnalysisMetadata Metadata { get; }
    }

    /// <summary>
    /// Feature-scoped analysis contract.
    /// Future planet-wide analyses can add sibling contracts without disturbing feature tooling.
    /// </summary>
    public interface IFeatureAnalysis<in TSettings, out TResult> : IAnalysisDefinition
        where TSettings : class, IAnalysisSettings
        where TResult : class, IAnalysisResult {
        TResult Analyze(AnalysisContext context, Feature feature, TSettings settings);
    }

    /// <summary>
    /// Whole-planet analysis contract.
    /// These analyses reason over the planetary state directly and do not require a selected feature target.
    /// </summary>
    public interface IPlanetAnalysis<in TSettings, out TResult> : IAnalysisDefinition
        where TSettings : class, IAnalysisSettings
        where TResult : class, IAnalysisResult {
        TResult Analyze(AnalysisContext context, TSettings settings);
    }

    /// <summary>
    /// Base record for a completed analysis run.
    /// Stores both the target and the execution envelope so downstream visualization and tooling stay decoupled
    /// from the analysis implementation.
    /// </summary>
    public abstract class AnalysisRun {
        protected AnalysisRun(
            AnalysisMetadata metadata,
            AnalysisContext context,
            Feature targetFeature,
            IAnalysisSettings settings,
            IAnalysisResult result) {
            Metadata = metadata;
            Context = context;
            TargetFeature = targetFeature;
            Settings = settings;
            Result = result;
            ExecutedAtUtc = DateTimeOffset.UtcNow;
        }

        public AnalysisMetadata Metadata { get; }

        public AnalysisContext Context { get; }

        /// <summary>
        /// Explicit selected target for feature-scoped analyses, or <c>null</c> for whole-planet analyses.
        /// </summary>
        public Feature TargetFeature { get; }

        public IAnalysisSettings Settings { get; }

        public IAnalysisResult Result { get; }

        public DateTimeOffset ExecutedAtUtc { get; }
    }

    public sealed class AnalysisRun<TSettings, TResult> : AnalysisRun
        where TSettings : class, IAnalysisSettings
        where TResult : class, IAnalysisResult {
        public AnalysisRun(
            AnalysisMetadata metadata,
            AnalysisContext context,
            Feature targetFeature,
            TSettings settings,
            TResult result) : base(metadata, context, targetFeature, settings, result) {
            Settings = settings;
            Result = result;
        }

        public new TSettings Settings { get; }

        public new TResult Result { get; }
    }

    /// <summary>
    /// Shared runner helpers for analysis execution.
    /// Centralizing this now keeps future editor/runtime callers from each inventing their own execution envelope.
    /// </summary>
    public static class AnalysisRunner {
        public static AnalysisContext CreateCurrentContext(double? timelineTimeMa = null, PlanetSettings planetSettings = null) {
            planetSettings ??= PlanetSettings.GetInstance();
            int resolution = planetSettings != null ? planetSettings.GetResolution() : 0;
            return new AnalysisContext(resolution, Application.isPlaying, timelineTimeMa);
        }

        public static AnalysisRun<TSettings, TResult> Run<TSettings, TResult>(
            IFeatureAnalysis<TSettings, TResult> analysis,
            Feature feature,
            TSettings settings,
            AnalysisContext? context = null)
            where TSettings : class, IAnalysisSettings
            where TResult : class, IAnalysisResult {
            if (analysis == null) {
                throw new ArgumentNullException(nameof(analysis));
            }

            if (feature == null) {
                throw new ArgumentNullException(nameof(feature));
            }

            if (settings == null) {
                throw new ArgumentNullException(nameof(settings));
            }

            AnalysisContext resolvedContext = context ?? CreateCurrentContext();
            TResult result = analysis.Analyze(resolvedContext, feature, settings);
            return new AnalysisRun<TSettings, TResult>(analysis.Metadata, resolvedContext, feature, settings, result);
        }

        public static AnalysisRun<TSettings, TResult> Run<TSettings, TResult>(
            IPlanetAnalysis<TSettings, TResult> analysis,
            TSettings settings,
            AnalysisContext? context = null)
            where TSettings : class, IAnalysisSettings
            where TResult : class, IAnalysisResult {
            if (analysis == null) {
                throw new ArgumentNullException(nameof(analysis));
            }

            if (settings == null) {
                throw new ArgumentNullException(nameof(settings));
            }

            AnalysisContext resolvedContext = context ?? CreateCurrentContext();
            TResult result = analysis.Analyze(resolvedContext, settings);
            return new AnalysisRun<TSettings, TResult>(analysis.Metadata, resolvedContext, null, settings, result);
        }
    }
}
