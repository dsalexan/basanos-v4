using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Visualization;
using UnityEngine;

namespace Basanos.Runtime.Features.Analysis {
    /// <summary>
    /// Shared scene/view context for analysis visualizers.
    /// This keeps rendering concerns out of analysis results while still making edit-mode and play-mode rendering use the same pipeline.
    /// </summary>
    public readonly struct AnalysisVisualizationContext {
        public AnalysisVisualizationContext(Feature targetFeature, int resolution, VisualizationContext visualization) {
            TargetFeature = targetFeature;
            Resolution = resolution;
            Visualization = visualization;
        }

        /// <summary>
        /// Feature-scoped target when the analysis has one, or <c>null</c> for whole-planet analyses.
        /// Visualizers must not assume this is always populated.
        /// </summary>
        public Feature TargetFeature { get; }

        public int Resolution { get; }

        public VisualizationContext Visualization { get; }

        public float SphereRadius => Visualization.SphereRadius;

        public bool IsMollweide => Visualization.IsMollweide;
    }

    public interface IAnalysisVisualizer {
        string AnalysisId { get; }

        void Clear();
    }

    public interface IAnalysisVisualizer<TSettings, TResult, TOptions> : IAnalysisVisualizer
        where TSettings : class, IAnalysisSettings
        where TResult : class, IAnalysisResult {
        void Render(AnalysisRun<TSettings, TResult> run, TOptions options, AnalysisVisualizationContext context);
    }

    /// <summary>
    /// ExecuteAlways host for per-analysis visualization components.
    /// The host owns the lifecycle so editor tooling and runtime tooling do not each need their own bespoke child-object management.
    /// </summary>
    [ExecuteAlways]
    public class AnalysisVisualizationHost : MonoBehaviour {
        private readonly Dictionary<string, MonoBehaviour> _visualizersByAnalysisId = new();

        public void Render<TVisualizer, TSettings, TResult, TOptions>(
            AnalysisRun<TSettings, TResult> run,
            TOptions options,
            AnalysisVisualizationContext context,
            string childName = null)
            where TVisualizer : MonoBehaviour, IAnalysisVisualizer<TSettings, TResult, TOptions>
            where TSettings : class, IAnalysisSettings
            where TResult : class, IAnalysisResult {
            if (run == null) {
                throw new ArgumentNullException(nameof(run));
            }

            string resolvedChildName = string.IsNullOrWhiteSpace(childName)
                ? typeof(TVisualizer).Name
                : childName;

            TVisualizer visualizer = GetOrCreateVisualizer<TVisualizer>(run.Metadata.Id, resolvedChildName);
            visualizer.Render(run, options, context);
        }

        public TVisualizer GetOrCreateVisualizer<TVisualizer>(string analysisId, string childName)
            where TVisualizer : MonoBehaviour, IAnalysisVisualizer {
            if (string.IsNullOrWhiteSpace(analysisId)) {
                throw new ArgumentException("Analysis id must be provided.", nameof(analysisId));
            }

            if (TryGetRegisteredVisualizer(analysisId, out MonoBehaviour existing)) {
                return RequireVisualizerType<TVisualizer>(analysisId, existing);
            }

            existing = FindAndRegisterExistingVisualizer(analysisId);
            if (existing != null) {
                return RequireVisualizerType<TVisualizer>(analysisId, existing);
            }

            TVisualizer visualizer = null;
            Transform child = transform.Find(childName);
            if (child != null) {
                visualizer = child.GetComponent<TVisualizer>();
            }

            if (visualizer == null) {
                var childObject = new GameObject(childName);
                childObject.transform.SetParent(transform, false);
                visualizer = childObject.AddComponent<TVisualizer>();
            }

            _visualizersByAnalysisId[analysisId] = visualizer;
            return visualizer;
        }

        public void Clear(string analysisId) {
            if (string.IsNullOrWhiteSpace(analysisId)) {
                return;
            }

            if (!TryGetRegisteredVisualizer(analysisId, out MonoBehaviour visualizer)) {
                visualizer = FindAndRegisterExistingVisualizer(analysisId);
            }

            if (visualizer == null) {
                return;
            }

            if (visualizer is IAnalysisVisualizer analysisVisualizer) {
                analysisVisualizer.Clear();
            }

            DestroyVisualizerObject(visualizer.gameObject);
            _visualizersByAnalysisId.Remove(analysisId);
        }

        public void ClearAll() {
            var analysisIds = new HashSet<string>(_visualizersByAnalysisId.Keys);
            foreach (MonoBehaviour behavior in GetComponentsInChildren<MonoBehaviour>(true)) {
                if (behavior is IAnalysisVisualizer visualizer && !string.IsNullOrWhiteSpace(visualizer.AnalysisId)) {
                    analysisIds.Add(visualizer.AnalysisId);
                }
            }

            foreach (string analysisId in analysisIds) {
                Clear(analysisId);
            }
        }

        private bool TryGetRegisteredVisualizer(string analysisId, out MonoBehaviour visualizer) {
            if (_visualizersByAnalysisId.TryGetValue(analysisId, out visualizer) && visualizer != null) {
                return true;
            }

            _visualizersByAnalysisId.Remove(analysisId);
            visualizer = null;
            return false;
        }

        private MonoBehaviour FindAndRegisterExistingVisualizer(string analysisId) {
            MonoBehaviour primary = null;
            List<GameObject> duplicates = null;

            foreach (MonoBehaviour behavior in GetComponentsInChildren<MonoBehaviour>(true)) {
                if (behavior is not IAnalysisVisualizer visualizer ||
                    !string.Equals(visualizer.AnalysisId, analysisId, StringComparison.Ordinal)) {
                    continue;
                }

                if (primary == null) {
                    primary = behavior;
                    continue;
                }

                duplicates ??= new List<GameObject>();
                duplicates.Add(behavior.gameObject);
            }

            if (duplicates != null) {
                foreach (GameObject duplicate in duplicates) {
                    DestroyVisualizerObject(duplicate);
                }
            }

            if (primary != null) {
                _visualizersByAnalysisId[analysisId] = primary;
            }

            return primary;
        }

        private static TVisualizer RequireVisualizerType<TVisualizer>(string analysisId, MonoBehaviour visualizer)
            where TVisualizer : MonoBehaviour, IAnalysisVisualizer {
            if (visualizer is TVisualizer typedVisualizer) {
                return typedVisualizer;
            }

            throw new InvalidOperationException(
                $"Analysis '{analysisId}' is already mapped to visualizer type '{visualizer.GetType().Name}', " +
                $"not '{typeof(TVisualizer).Name}'.");
        }

        private static void DestroyVisualizerObject(GameObject visualizerObject) {
            if (visualizerObject == null) {
                return;
            }

            if (Application.isPlaying) {
                Destroy(visualizerObject);
            } else {
                DestroyImmediate(visualizerObject);
            }
        }

        private void OnDestroy() {
            _visualizersByAnalysisId.Clear();
        }
    }
}
