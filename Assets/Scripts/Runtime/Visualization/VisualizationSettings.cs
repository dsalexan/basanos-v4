using System;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Projection;
using UnityEngine;

namespace Basanos.Runtime.Visualization {
    /// <summary>
    /// Authoritative build-safe visualization state and event source.
    /// </summary>
    [CreateAssetMenu(fileName = "VisualizationSettings", menuName = "Basanos/Visualization Settings")]
    public class VisualizationSettings : ScriptableObject {
        private const string ResourcePath = "Visualization/VisualizationSettings";
        public const int DefaultSharedGridEdgeBandCount = 3;
        public const float DefaultSharedGridEdgeBandWidthFraction = 0.12f;
#if UNITY_EDITOR
        private const string EditorAssetPath = "Assets/Resources/Visualization/VisualizationSettings.asset";
#endif

        [Header("Dependencies")]
        [Tooltip("Build-safe root reference to the active PlanetSettings asset. VisualizationContext reads radius, resolution, and display mode from this asset in both edit mode and play mode.")]
        public PlanetSettings PlanetSettings;

        [Header("Projection")]
        [Tooltip("Authoritative shared visualization projection for projection-aware rendering and hit-testing.")]
        public SphereProjectionType ProjectionType = SphereProjectionType.Orthographic3D;

        [Tooltip("Shared central meridian in degrees. Positive values rotate the map eastward.")]
        [Range(-180f, 180f)]
        public float CentralMeridianOffsetDegrees = 0f;

        [Tooltip("Latitude treated as the horizontal centerline of the Mollweide map, in degrees. Positive values recenter the map toward the north pole; negative values recenter it toward the south pole.")]
        [Range(-90f, 90f)]
        public float EquatorOffsetDegrees = 0f;

        [Header("Shared Overlays")]
        [Tooltip("Shared overlay toggle for the equator line.")]
        public bool ShowEquatorOverlay = false;

        [Tooltip("Shared overlay toggle for the antimeridian line.")]
        public bool ShowAntimeridianOverlay = true;

        [Tooltip("Shared overlay toggle for the prime meridian line.")]
        public bool ShowPrimeMeridianOverlay = false;

        [Tooltip("Shared overlay toggle for +/-45 degree meridians.")]
        public bool Show45DegreeMeridians = false;

        [Tooltip("Shared overlay toggle for +/-90 degree meridians.")]
        public bool Show90DegreeMeridians = false;

        [Tooltip("Shared overlay toggle for +/-135 degree meridians.")]
        public bool Show135DegreeMeridians = false;

        [Header("Layering Assumptions")]
        [Tooltip("Display/readability constant for Orthographic3D layering. Each higher visualization layer renders at radius * (1 + step * layer order). Larger values separate overlays more clearly; smaller values increase z-fighting risk.")]
        [Min(0f)]
        public float SphereLayerScaleStep = 0.002f;

        [Tooltip("Display/readability magnitude for Mollweide map layering. Higher shared layers render at more negative Z so the projected map behaves as though it is viewed from -Z. Larger magnitudes separate overlays more clearly; smaller magnitudes increase z-fighting risk.")]
        [Min(0f)]
        public float MapLayerDepthStep = 0.00125f;

        [Header("Shared Grid Coloring")]
        [Tooltip("Display/readability setting for how many directed edge bands the shared planet surface emits per cell side. Larger counts add more nested strips and more geometry; smaller counts keep the shared edge surface simpler.")]
        [Min(1)]
        public int SharedGridEdgeBandCount = DefaultSharedGridEdgeBandCount;

        [Tooltip("Display/readability width of each shared directed edge band relative to current cell size. Larger values widen every band and reduce how much fill remains visible toward the cell centre; smaller values keep the edge corridor narrower.")]
        [Min(0.01f)]
        public float SharedGridEdgeBandWidthFraction = DefaultSharedGridEdgeBandWidthFraction;

        public event Action<VisualizationContext> OnVisualizationChanged;
        public event Action<SphereProjectionType> OnProjectionChanged;
        public event Action<double> OnCentralMeridianChanged;
        public event Action<double> OnEquatorOffsetChanged;
        public event Action OnSharedGridColoringChanged;
        public event Action OnOverlaySettingsChanged;

        private SphereProjectionType _previousProjectionType;
        private float _previousCentralMeridianOffsetDegrees;
        private float _previousEquatorOffsetDegrees;
        private bool _previousShowEquatorOverlay;
        private bool _previousShowAntimeridianOverlay;
        private bool _previousShowPrimeMeridianOverlay;
        private bool _previousShow45DegreeMeridians;
        private bool _previousShow90DegreeMeridians;
        private bool _previousShow135DegreeMeridians;
        private int _previousSharedGridEdgeBandCount;
        private float _previousSharedGridEdgeBandWidthFraction;
        private bool _initialized;

        public static VisualizationSettings GetInstance() {
            VisualizationSettings settings = Resources.Load<VisualizationSettings>(ResourcePath);
            if (settings != null) {
                return settings;
            }

#if UNITY_EDITOR
            settings = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualizationSettings>(EditorAssetPath);
            if (settings != null) {
                return settings;
            }

            throw new InvalidOperationException(
                $"VisualizationSettings asset not found. Expected Resources asset at '{EditorAssetPath}'.");
#else
            throw new InvalidOperationException(
                $"VisualizationSettings asset not found in Resources at '{ResourcePath}'.");
#endif
        }

        public VisualizationContext ResolveContext() {
            PlanetSettings resolvedPlanetSettings = ResolvePlanetSettings();
            float radius = resolvedPlanetSettings != null ? resolvedPlanetSettings.GetRadius() : 100f;
            int resolution = resolvedPlanetSettings != null ? resolvedPlanetSettings.GetResolution() : 0;
            PlanetMeshSettings.DisplayMode displayMode = resolvedPlanetSettings != null
                ? resolvedPlanetSettings.GetDisplayMode()
                : PlanetMeshSettings.DisplayMode.MeshOnly;

            return new VisualizationContext(
                resolvedPlanetSettings,
                radius,
                resolution,
                displayMode,
                ProjectionType,
                NormalizeDegrees(CentralMeridianOffsetDegrees),
                NormalizeEquatorOffsetDegrees(EquatorOffsetDegrees),
                Mathf.Max(0f, SphereLayerScaleStep),
                Mathf.Max(0f, MapLayerDepthStep),
                NormalizeSharedGridEdgeBandCount(SharedGridEdgeBandCount),
                NormalizeSharedGridEdgeBandWidthFraction(SharedGridEdgeBandWidthFraction));
        }

        public void NotifyVisualizationChanged() {
            VisualizationContext context = ResolveContext();
            OnVisualizationChanged?.Invoke(context);
            OnProjectionChanged?.Invoke(context.ProjectionType);
            OnCentralMeridianChanged?.Invoke(context.CentralMeridianOffsetDegrees);
            OnEquatorOffsetChanged?.Invoke(context.EquatorOffsetDegrees);
            if (DidSharedGridColoringChange()) {
                OnSharedGridColoringChanged?.Invoke();
            }
            CachePreviousValues(context);
        }

        public void NotifyOverlaySettingsChanged() {
            VisualizationContext context = ResolveContext();
            OnOverlaySettingsChanged?.Invoke();
            OnVisualizationChanged?.Invoke(context);
            CachePreviousValues(context);
        }

        private void OnEnable() {
            EnsureInitialized();
        }

        private void OnValidate() {
            EnsureInitialized();

            CentralMeridianOffsetDegrees = (float)NormalizeDegrees(CentralMeridianOffsetDegrees);
            EquatorOffsetDegrees = NormalizeEquatorOffsetDegrees(EquatorOffsetDegrees);
            SphereLayerScaleStep = Mathf.Max(0f, SphereLayerScaleStep);
            MapLayerDepthStep = Mathf.Max(0f, MapLayerDepthStep);
            SharedGridEdgeBandCount = NormalizeSharedGridEdgeBandCount(SharedGridEdgeBandCount);
            SharedGridEdgeBandWidthFraction = NormalizeSharedGridEdgeBandWidthFraction(SharedGridEdgeBandWidthFraction);

            VisualizationContext context = ResolveContext();

            if (_previousProjectionType != context.ProjectionType) {
                OnProjectionChanged?.Invoke(context.ProjectionType);
            }

            if (!Mathf.Approximately(_previousCentralMeridianOffsetDegrees, (float)context.CentralMeridianOffsetDegrees)) {
                OnCentralMeridianChanged?.Invoke(context.CentralMeridianOffsetDegrees);
            }

            if (!Mathf.Approximately(_previousEquatorOffsetDegrees, (float)context.EquatorOffsetDegrees)) {
                OnEquatorOffsetChanged?.Invoke(context.EquatorOffsetDegrees);
            }

            if (DidSharedGridColoringChange()) {
                OnSharedGridColoringChanged?.Invoke();
            }

            if (DidOverlaySettingsChange()) {
                OnOverlaySettingsChanged?.Invoke();
            }

            OnVisualizationChanged?.Invoke(context);
            CachePreviousValues(context);
        }

        private void EnsureInitialized() {
            if (_initialized) {
                return;
            }

            CachePreviousValues(ResolveContext());
            _initialized = true;
        }

        private PlanetSettings ResolvePlanetSettings() {
            if (PlanetSettings != null) {
                return PlanetSettings;
            }

            try {
                return Planet.PlanetSettings.GetInstance();
            } catch {
                return null;
            }
        }

        public bool SetProjectionType(SphereProjectionType projectionType) {
            if (ProjectionType == projectionType) {
                return false;
            }

            ProjectionType = projectionType;
            NotifyVisualizationChanged();
            return true;
        }

        public bool SetCentralMeridianOffsetDegrees(float degrees) {
            float normalized = (float)NormalizeDegrees(degrees);
            if (Mathf.Approximately(CentralMeridianOffsetDegrees, normalized)) {
                return false;
            }

            CentralMeridianOffsetDegrees = normalized;
            NotifyVisualizationChanged();
            return true;
        }

        public bool SetEquatorOffsetDegrees(float degrees) {
            float normalized = NormalizeEquatorOffsetDegrees(degrees);
            if (Mathf.Approximately(EquatorOffsetDegrees, normalized)) {
                return false;
            }

            EquatorOffsetDegrees = normalized;
            NotifyVisualizationChanged();
            return true;
        }

        public bool SetProjectionState(SphereProjectionType projectionType, float centralMeridianOffsetDegrees) {
            return SetProjectionState(projectionType, centralMeridianOffsetDegrees, EquatorOffsetDegrees);
        }

        public bool SetProjectionState(SphereProjectionType projectionType, float centralMeridianOffsetDegrees, float equatorOffsetDegrees) {
            float normalizedMeridian = (float)NormalizeDegrees(centralMeridianOffsetDegrees);
            float normalizedEquator = NormalizeEquatorOffsetDegrees(equatorOffsetDegrees);
            bool changed = ProjectionType != projectionType ||
                           !Mathf.Approximately(CentralMeridianOffsetDegrees, normalizedMeridian) ||
                           !Mathf.Approximately(EquatorOffsetDegrees, normalizedEquator);
            if (!changed) {
                return false;
            }

            ProjectionType = projectionType;
            CentralMeridianOffsetDegrees = normalizedMeridian;
            EquatorOffsetDegrees = normalizedEquator;
            NotifyVisualizationChanged();
            return true;
        }

        private bool DidOverlaySettingsChange() {
            return _previousShowEquatorOverlay != ShowEquatorOverlay ||
                   _previousShowAntimeridianOverlay != ShowAntimeridianOverlay ||
                   _previousShowPrimeMeridianOverlay != ShowPrimeMeridianOverlay ||
                   _previousShow45DegreeMeridians != Show45DegreeMeridians ||
                   _previousShow90DegreeMeridians != Show90DegreeMeridians ||
                   _previousShow135DegreeMeridians != Show135DegreeMeridians;
        }

        private bool DidSharedGridColoringChange() {
            return _previousSharedGridEdgeBandCount != SharedGridEdgeBandCount ||
                   !Mathf.Approximately(_previousSharedGridEdgeBandWidthFraction, SharedGridEdgeBandWidthFraction);
        }

        private void CachePreviousValues(VisualizationContext context) {
            _previousProjectionType = context.ProjectionType;
            _previousCentralMeridianOffsetDegrees = (float)context.CentralMeridianOffsetDegrees;
            _previousEquatorOffsetDegrees = (float)context.EquatorOffsetDegrees;
            _previousShowEquatorOverlay = ShowEquatorOverlay;
            _previousShowAntimeridianOverlay = ShowAntimeridianOverlay;
            _previousShowPrimeMeridianOverlay = ShowPrimeMeridianOverlay;
            _previousShow45DegreeMeridians = Show45DegreeMeridians;
            _previousShow90DegreeMeridians = Show90DegreeMeridians;
            _previousShow135DegreeMeridians = Show135DegreeMeridians;
            _previousSharedGridEdgeBandCount = context.SharedGridEdgeBandCount;
            _previousSharedGridEdgeBandWidthFraction = context.SharedGridEdgeBandWidthFraction;
        }

        private static double NormalizeDegrees(double degrees) {
            double normalized = degrees % 360d;
            if (normalized > 180d) {
                normalized -= 360d;
            } else if (normalized < -180d) {
                normalized += 360d;
            }

            return normalized;
        }

        private static float NormalizeEquatorOffsetDegrees(float degrees) {
            return Mathf.Clamp(degrees, -90f, 90f);
        }

        private static int NormalizeSharedGridEdgeBandCount(int bandCount) {
            return Mathf.Max(1, bandCount <= 0 ? DefaultSharedGridEdgeBandCount : bandCount);
        }

        private static float NormalizeSharedGridEdgeBandWidthFraction(float bandWidthFraction) {
            float fallbackWidth = bandWidthFraction <= 0f
                ? DefaultSharedGridEdgeBandWidthFraction
                : bandWidthFraction;
            return Mathf.Clamp(fallbackWidth, 0.01f, 1f);
        }
    }
}
