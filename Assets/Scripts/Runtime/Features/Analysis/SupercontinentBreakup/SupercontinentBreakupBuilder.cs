using Basanos.Runtime.Planet;
using Basanos.Runtime.Planet.Coloring;
using Basanos.Utilities.Utilities.Unity;

using UnityEngine;

namespace Basanos.Runtime.Features.Analysis.SupercontinentBreakup {
    /// <summary>
    /// Scene-visualization builder for Supercontinent Breakup.
    /// It drives the shared grid overlay plus optional transmitted-motion glyphs.
    /// </summary>
        public sealed class SupercontinentBreakupBuilder
        : MonoBehaviour,
            IAnalysisVisualizer<
                SupercontinentBreakupAnalysisSettings,
                SupercontinentBreakupAnalysisResult,
                SupercontinentBreakupVisualizationOptions> {
        private SupercontinentBreakupArrowGlyphRenderer _planetArrowGlyphRenderer;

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

            PlanetMeshSettings.CellColorMode baseColorMode = PlanetMeshSettings.CellColorMode.CellIndex;
            try {
                baseColorMode = PlanetSettings.GetInstance().GetColorMode();
            } catch {
            }

            bool showAnalysisSurface = options.ShowCompositionDeltaFills;
            bool colorModeChanged = showAnalysisSurface
                ? AnalysisVisualizationColorModeState.Activate(
                    AnalysisId,
                    PlanetMeshSettings.CellColorMode.SupercontinentBreakup,
                    baseColorMode)
                : AnalysisVisualizationColorModeState.Clear(AnalysisId);
            bool surfaceChanged = showAnalysisSurface
                ? SupercontinentBreakupSurfaceState.Activate(run, options)
                : ClearSurfaceOverlayState();
            RenderPlanetArrowGlyphs(run, options, context);
            if (colorModeChanged || surfaceChanged) {
                GridColorRefreshService.RequestRefresh(GridColorRefreshReason.AnalysisActivationChanged);
            }
        }

        public void Clear() {
            AnalysisVisualizationColorModeState.Clear(AnalysisId);
            SupercontinentBreakupSurfaceState.Clear();
            ClearPlanetArrowGlyphs();
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.AnalysisActivationChanged);
        }

        private static bool ClearSurfaceOverlayState() {
            bool wasActive = SupercontinentBreakupSurfaceState.IsActive;
            SupercontinentBreakupSurfaceState.Clear();
            return wasActive;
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

    }
}
