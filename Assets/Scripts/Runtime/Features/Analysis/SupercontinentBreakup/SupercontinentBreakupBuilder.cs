using Basanos.Runtime.Planet.Coloring;
using Basanos.Utilities.Utilities.Unity;

using UnityEngine;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
        /// <summary>
        /// Scene-visualization builder for Supercontinent Breakup.
        /// It drives the shared grid overlay, transmitted-motion glyphs, and cluster annotations through
        /// the runtime analysis host, so edit mode and play mode share the same visualization owner.
        /// Cluster identity/context and deformation-potential surface layers are kept as separate channels:
        /// cluster fills/bands/labels/arrows never become a proxy for deformation intensity.
        /// </summary>
    public sealed class SupercontinentBreakupBuilder
        : MonoBehaviour,
            IAnalysisVisualizer<
                SupercontinentBreakupAnalysisSettings,
                SupercontinentBreakupAnalysisResult,
                SupercontinentBreakupVisualizationOptions> {
        private SupercontinentBreakupArrowGlyphRenderer _planetArrowGlyphRenderer;
        private SupercontinentBreakupClusterLabelRenderer _clusterAnnotationRenderer;

        public string AnalysisId => SupercontinentBreakupAnalysis.Id;

        public void Render(
            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> run,
            SupercontinentBreakupVisualizationOptions options,
            AnalysisVisualizationContext context) {
            options ??= new SupercontinentBreakupVisualizationOptions();
            _ = context;

            if (run?.Result == null || !run.Result.Success) {
                Clear();
                return;
            }

            bool showAnalysisSurface = ShouldShowAnalysisSurface(run.Result, options);
            bool surfaceChanged;
            bool providerChanged;
            if (showAnalysisSurface) {
                // Rebuild the analysis-owned topology cache before registering the generic provider.
                // Same-provider option/result updates therefore replace cell fills and border bands in
                // place instead of clearing the provider and briefly exposing stale or empty surface paint.
                surfaceChanged = SupercontinentBreakupSurfaceState.Activate(run, options);
                providerChanged = SupercontinentBreakupSurfaceState.HasVisibleOverlayContent
                    ? GridColorOverlayProviderRegistry.SetActiveProvider(
                        SupercontinentBreakupGridColorOverlayProvider.Instance)
                    : ClearRegisteredSurfaceOverlay();
                if (!SupercontinentBreakupSurfaceState.HasVisibleOverlayContent) {
                    surfaceChanged = surfaceChanged || providerChanged || ClearSurfaceOverlayState();
                }
            } else {
                providerChanged = ClearRegisteredSurfaceOverlay();
                surfaceChanged = providerChanged || ClearSurfaceOverlayState();
            }

            RenderPlanetArrowGlyphs(run, options, context);
            RenderClusterAnnotations(run, options, context);
            if (surfaceChanged || providerChanged) {
                GridColorRefreshService.RequestRefresh(GridColorRefreshReason.AnalysisActivationChanged);
            }
        }

        public void Clear() {
            bool providerChanged = ClearRegisteredSurfaceOverlay();
            bool surfaceChanged = providerChanged || ClearSurfaceOverlayState();
            ClearPlanetArrowGlyphs();
            ClearClusterAnnotations();
            if (providerChanged || surfaceChanged) {
                GridColorRefreshService.RequestRefresh(GridColorRefreshReason.AnalysisActivationChanged);
            }
        }

        private static bool ClearSurfaceOverlayState() {
            bool wasActive = SupercontinentBreakupSurfaceState.IsActive;
            SupercontinentBreakupSurfaceState.Clear();
            return wasActive;
        }

        private static bool ClearRegisteredSurfaceOverlay() {
            return GridColorOverlayProviderRegistry.ClearActiveProvider(
                SupercontinentBreakupAnalysis.Id,
                GridColorOverlayClearReason.VisualizationCleared);
        }

        private static bool ShouldShowAnalysisSurface(
            SupercontinentBreakupAnalysisResult result,
            SupercontinentBreakupVisualizationOptions options) {
            if (result == null || options == null) {
                return false;
            }

            bool hasCompositionDeltaSurface =
                options.ShowCompositionDeltaFills &&
                result.CompositionDeltaDiagnostic?.Available == true;
            bool hasClusterSurface =
                (options.ShowClusterFills || options.ShowInternalClusterBoundaryBorderBands) &&
                HasAvailableClusterResult(result.ClusterResult);
            bool hasDeformationPotentialSurface = options.HasVisibleDeformationPotential(result.PerInterfaceReadouts);
            // Field-only, skipped, unavailable, and cleared runs deliberately leave this false so old
            // cluster fills, internal cluster boundary border bands, or deformation-potential border bands
            // cannot survive behind a new result.
            return hasCompositionDeltaSurface || hasClusterSurface || hasDeformationPotentialSurface;
        }

        private static bool HasAvailableClusterResult(SupercontinentBreakupClusterResult clusterResult) {
            if (clusterResult?.Memberships == null || clusterResult.Memberships.Count == 0) {
                return false;
            }

            return clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.Derived ||
                   clusterResult.Status == SupercontinentBreakupClusterDerivationStatus.DerivedFromCachedField;
        }

        private void ClearPlanetArrowGlyphs() {
            if (_planetArrowGlyphRenderer == null) {
                Transform existing = transform.Find("PlanetTransmittedMotionArrows");
                _planetArrowGlyphRenderer = existing != null
                    ? existing.GetComponent<SupercontinentBreakupArrowGlyphRenderer>()
                    : null;
            }

            if (_planetArrowGlyphRenderer == null) {
                return;
            }

            GameObject arrowObject = _planetArrowGlyphRenderer.gameObject;
            _planetArrowGlyphRenderer.Clear();
            if (Application.isPlaying) {
                Destroy(arrowObject);
            } else {
                DestroyImmediate(arrowObject);
            }

            _planetArrowGlyphRenderer = null;
        }

        private void ClearClusterAnnotations() {
            if (_clusterAnnotationRenderer == null) {
                Transform existing = transform.Find("ClusterAnnotations");
                if (existing == null) {
                    existing = transform.Find("ClusterNumberLabels");
                }

                _clusterAnnotationRenderer = existing != null
                    ? existing.GetComponent<SupercontinentBreakupClusterLabelRenderer>()
                    : null;
            }

            if (_clusterAnnotationRenderer == null) {
                return;
            }

            GameObject labelObject = _clusterAnnotationRenderer.gameObject;
            _clusterAnnotationRenderer.Clear();
            if (Application.isPlaying) {
                Destroy(labelObject);
            } else {
                DestroyImmediate(labelObject);
            }

            _clusterAnnotationRenderer = null;
        }

        private void RenderPlanetArrowGlyphs(
            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> run,
            SupercontinentBreakupVisualizationOptions options,
            AnalysisVisualizationContext context) {
            if (options?.ShowPlanetTransmittedMotionArrows != true) {
                ClearPlanetArrowGlyphs();
                return;
            }

            if (_planetArrowGlyphRenderer == null) {
                Transform existing = transform.Find("PlanetTransmittedMotionArrows");
                if (existing != null) {
                    _planetArrowGlyphRenderer = existing.GetComponent<SupercontinentBreakupArrowGlyphRenderer>();
                }

                if (_planetArrowGlyphRenderer == null) {
                    GameObject arrowObject = GameObjectUtils.CreateChild(transform, "PlanetTransmittedMotionArrows");
                    _planetArrowGlyphRenderer = arrowObject.AddComponent<SupercontinentBreakupArrowGlyphRenderer>();
                }
            }

            _planetArrowGlyphRenderer.Render(run, options, context);
        }

        private void RenderClusterAnnotations(
            AnalysisRun<SupercontinentBreakupAnalysisSettings, SupercontinentBreakupAnalysisResult> run,
            SupercontinentBreakupVisualizationOptions options,
            AnalysisVisualizationContext context) {
            if ((options?.ShowClusterNumberLabels != true &&
                 options?.ShowClusterDirectionArrows != true) ||
                !HasAvailableClusterResult(run?.Result?.ClusterResult)) {
                ClearClusterAnnotations();
                return;
            }

            if (_clusterAnnotationRenderer == null) {
                Transform existing = transform.Find("ClusterAnnotations");
                if (existing == null) {
                    existing = transform.Find("ClusterNumberLabels");
                }

                if (existing != null) {
                    existing.name = "ClusterAnnotations";
                    _clusterAnnotationRenderer = existing.GetComponent<SupercontinentBreakupClusterLabelRenderer>();
                }

                if (_clusterAnnotationRenderer == null) {
                    GameObject labelObject = GameObjectUtils.CreateChild(transform, "ClusterAnnotations");
                    _clusterAnnotationRenderer = labelObject.AddComponent<SupercontinentBreakupClusterLabelRenderer>();
                }
            }

            _clusterAnnotationRenderer.Render(run, options, context);
        }

    }
}
