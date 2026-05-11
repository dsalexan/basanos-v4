using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Planet.Coloring;
using Basanos.Runtime.Visualization;
using Basanos.Utilities.Projection;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor {
    /// <summary>
    /// Authoritative editor window for shared visualization state.
    /// </summary>
    public class VisualizationWindow : EditorWindow {
        private const double CentralMeridianPreviewDebounceSeconds = 0.15d;

        private VisualizationSettings _settings;
        private SerializedObject _serializedSettings;
        private Vector2 _scrollPosition;
        private bool _featureVisualizationControlsInitialized;
        private FeatureBorderContourMode _featureBorderContourMode = FeatureBorderContourMode.Inner;
        private float _featurePerimeterRibbonWidth = 0.2f;
        private bool _showBorders = true;
        private bool _showFills = true;
        private float _centralMeridianPreviewDegrees;
        private bool _centralMeridianPreviewInitialized;
        private bool _hasPendingCentralMeridianChange;
        private bool _hasUnpersistedCentralMeridianChange;
        private bool _isCentralMeridianDragging;
        private double _lastCentralMeridianInputTime;
        private float _equatorOffsetPreviewDegrees;
        private bool _equatorOffsetPreviewInitialized;
        private bool _hasPendingEquatorOffsetChange;
        private bool _hasUnpersistedEquatorOffsetChange;
        private bool _isEquatorOffsetDragging;
        private double _lastEquatorOffsetInputTime;

        [MenuItem("Tools/Planet/Visualization")]
        public static void OpenWindow() {
            VisualizationWindow window = GetWindow<VisualizationWindow>("Visualization");
            window.minSize = new Vector2(360f, 420f);
            window.Show();
        }

        private void OnEnable() {
            LoadSettings();
            EditorApplication.update -= HandleEditorUpdate;
            EditorApplication.update += HandleEditorUpdate;
        }

        private void OnDisable() {
            FlushPendingCentralMeridianChange();
            FlushPendingEquatorOffsetChange();
            EditorApplication.update -= HandleEditorUpdate;
        }

        private void OnGUI() {
            if (!LoadSettings()) {
                EditorGUILayout.HelpBox(
                    "Visualization settings could not be loaded. The authoritative asset should live at Assets/Resources/Visualization/VisualizationSettings.asset.",
                    MessageType.Error);
                return;
            }

            _serializedSettings.Update();
            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Visualization", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Projection, central meridian, and projection equator are shared product-level visualization state. Changing them updates all projection-aware tooling.",
                EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space(10f);
            DrawProjectionSection();
            EditorGUILayout.Space(10f);
            DrawOverlaySection();
            EditorGUILayout.Space(10f);
            DrawSharedGridColoringSection();
            EditorGUILayout.Space(10f);
            DrawFeatureVisualizationSection();
            EditorGUILayout.Space(10f);
            DrawAssumptionsSection();
            EditorGUILayout.Space(10f);
            DrawDiagnosticsSection();

            EditorGUILayout.EndScrollView();
        }

        private void DrawProjectionSection() {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                EditorGUILayout.LabelField("Projection", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Choose how the spherical planet is visualized. Orthographic 3D keeps the globe on the sphere; Mollweide flattens it into an equal-area map.",
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(4f);

                SerializedProperty projectionType = _serializedSettings.FindProperty(nameof(VisualizationSettings.ProjectionType));
                SphereProjectionType projectionBeforeEdit = _settings.ProjectionType;

                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(
                    projectionType,
                    new GUIContent("Projection Type", "Shared projection used by planet rendering, interaction, overlays, and other projection-aware systems."));
                bool projectionChanged = EditorGUI.EndChangeCheck();

                SphereProjectionType currentProjection = (SphereProjectionType)projectionType.enumValueIndex;
                if (projectionBeforeEdit == SphereProjectionType.Mollweide &&
                    currentProjection != SphereProjectionType.Mollweide) {
                    FlushPendingCentralMeridianChange();
                    FlushPendingEquatorOffsetChange();
                }

                if (currentProjection == SphereProjectionType.Mollweide) {
                    SyncCentralMeridianPreviewFromSettings();
                    SyncEquatorOffsetPreviewFromSettings();
                    EditorGUI.BeginChangeCheck();
                    float nextCentralMeridian = EditorGUILayout.Slider(
                        new GUIContent("Central Meridian (deg)", "Longitude placed at the center of the Mollweide map. Positive values rotate the map eastward."),
                        _centralMeridianPreviewDegrees,
                        -180f,
                        180f);
                    if (EditorGUI.EndChangeCheck()) {
                        HandleCentralMeridianSliderInput(nextCentralMeridian);
                    }

                    EditorGUI.BeginChangeCheck();
                    float nextEquatorOffset = EditorGUILayout.Slider(
                        new GUIContent("Projection Equator (deg)", "Latitude treated as the horizontal centerline of the Mollweide map. Positive values recenter the map toward the north pole; negative values recenter it toward the south pole."),
                        _equatorOffsetPreviewDegrees,
                        -90f,
                        90f);
                    if (EditorGUI.EndChangeCheck()) {
                        HandleEquatorOffsetSliderInput(nextEquatorOffset);
                    }

                    EditorGUILayout.HelpBox(
                        "Projection Equator is visualization-only latitude recentering. It rotates spherical truth before projection so polar regions can be inspected away from the top and bottom of the Mollweide ellipse.",
                        MessageType.None);
                } else {
                    _isCentralMeridianDragging = false;
                    _isEquatorOffsetDragging = false;
                    EditorGUILayout.HelpBox(
                        "Central meridian and projection equator matter only in Mollweide because Orthographic 3D keeps the globe on the sphere.",
                        MessageType.None);
                }

                if (_isCentralMeridianDragging && IsCentralMeridianReleaseEvent()) {
                    FlushPendingCentralMeridianChange();
                }

                if (_isEquatorOffsetDragging && IsCentralMeridianReleaseEvent()) {
                    FlushPendingEquatorOffsetChange();
                }

                if (projectionChanged) {
                    ApplyImmediateSettingsChanges(triggerOverlayRefresh: false);
                }
            }
        }

        private void DrawOverlaySection() {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                EditorGUILayout.LabelField("Shared Overlays", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "These are shared visualization toggles, not geology. They explain the active map orientation and should follow the same projection in edit mode and play mode.",
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(4f);

                EditorGUI.BeginChangeCheck();
                DrawOverlayToggle(nameof(VisualizationSettings.ShowEquatorOverlay), "Equator", "Readability overlay for 0 deg latitude. It marks the planet's rotational midpoint and does not indicate tectonic activity.");
                DrawOverlayToggle(nameof(VisualizationSettings.ShowPrimeMeridianOverlay), "Prime Meridian", "Readability overlay for 0 deg longitude in the active visualization.");
                DrawOverlayToggle(nameof(VisualizationSettings.ShowAntimeridianOverlay), "Antimeridian", "Readability overlay for the 180 deg seam opposite the prime meridian.");
                DrawOverlayToggle(nameof(VisualizationSettings.Show45DegreeMeridians), "+/-45 deg Meridians", "Readability overlay for the +/-45 deg longitudes.");
                DrawOverlayToggle(nameof(VisualizationSettings.Show90DegreeMeridians), "+/-90 deg Meridians", "Readability overlay for the +/-90 deg longitudes.");
                DrawOverlayToggle(nameof(VisualizationSettings.Show135DegreeMeridians), "+/-135 deg Meridians", "Readability overlay for the +/-135 deg longitudes.");

                if (EditorGUI.EndChangeCheck()) {
                    ApplyImmediateSettingsChanges(triggerOverlayRefresh: true);
                }
            }
        }

        private void DrawSharedGridColoringSection() {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                EditorGUILayout.LabelField("Shared Grid Coloring", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "These controls own the shared internal directed edge bands used by the hex-grid coloring surface. They are display/readability settings relative to current cell size, not physical geologic thicknesses.",
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(4f);

                SerializedProperty sharedBandCount = _serializedSettings.FindProperty(nameof(VisualizationSettings.SharedGridEdgeBandCount));
                SerializedProperty sharedBandWidth = _serializedSettings.FindProperty(nameof(VisualizationSettings.SharedGridEdgeBandWidthFraction));

                EditorGUI.BeginChangeCheck();
                EditorGUILayout.IntSlider(
                    sharedBandCount,
                    1,
                    8,
                    new GUIContent(
                        "Band Count",
                        "How many internal directed edge bands each cell side emits on the shared grid-coloring surface. Larger counts add more nested strips and more geometry."));
                EditorGUILayout.Slider(
                    sharedBandWidth,
                    0.01f,
                    1f,
                    new GUIContent(
                        "Per-Band Width",
                        "Display/readability width of each internal directed edge band relative to current cell size. Larger values widen each band; smaller values keep more fill visible toward the cell centre."));
                if (EditorGUI.EndChangeCheck()) {
                    ApplyImmediateSettingsChanges(triggerOverlayRefresh: false);
                }

                VisualizationContext context = VisualizationService.GetCurrentContext();
                float resolvedPerBandWidth = PlanetMeshSurfaceMetadata.ResolveBorderBandWidthFraction(
                    context.SharedGridEdgeBandCount,
                    context.SharedGridEdgeBandWidthFraction);
                float resolvedTotalWidth = resolvedPerBandWidth * context.SharedGridEdgeBandCount;

                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(
                    $"Current resolved internal edge corridor: {context.SharedGridEdgeBandCount} band(s) x {resolvedPerBandWidth:0.###} per band = {resolvedTotalWidth:0.###} of cell radius. A shared display/readability cap keeps total internal band coverage at or below {PlanetMeshSurfaceMetadata.MaxTotalBorderWidthFraction:0.##} so fill remains visible.",
                    MessageType.None);

                if (resolvedPerBandWidth + 0.0001f < context.SharedGridEdgeBandWidthFraction) {
                    EditorGUILayout.HelpBox(
                        "The requested per-band width is currently being clamped by the shared total-width readability cap. Reduce band count or lower per-band width if you want more visible fill.",
                        MessageType.Info);
                }
            }
        }

        private void DrawFeatureVisualizationSection() {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                EditorGUILayout.LabelField("Feature Visualization", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "These controls batch-edit stored feature display settings across all geometry features. Perimeter ribbon width remains feature-authored here; shared internal band geometry lives above in Shared Grid Coloring.",
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(4f);

                FeaturesManager manager = ResolveFeaturesManager();
                List<Feature> geometryFeatures = GetGeometryFeatures(manager);
                EnsureFeatureVisualizationControlDefaults(geometryFeatures);

                using (new EditorGUI.DisabledScope(manager == null)) {
                    if (GUILayout.Button("Redraw Active Features", GUILayout.Height(24f))) {
                        manager.RefreshAllFeatures();
                        SceneView.RepaintAll();
                        Repaint();
                    }
                }

                if (geometryFeatures.Count == 0) {
                    EditorGUILayout.HelpBox(
                        "No geometry features are available. Batch contour, fill, and border actions only target geometry features.",
                        MessageType.Info);
                    return;
                }

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField(
                    "Targets",
                    $"All geometry features ({geometryFeatures.Count})");

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Border Contour Mode", EditorStyles.boldLabel);
                _featureBorderContourMode = (FeatureBorderContourMode)EditorGUILayout.EnumPopup(
                    new GUIContent(
                        "Contour Mode",
                        "Batch-applies which band of the resolved boundary corridor each geometry feature renders: Inner, Centre, or Outer."),
                    _featureBorderContourMode);
                if (GUILayout.Button("Apply Border Contour Mode")) {
                    ApplyFeatureVisualizationBatch(
                        "Batch Change Feature Border Contour",
                        feature => {
                            if (feature.BorderContourMode == _featureBorderContourMode) {
                                return false;
                            }

                            feature.BorderContourMode = _featureBorderContourMode;
                            return true;
                        });
                }

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Perimeter Ribbon Width", EditorStyles.boldLabel);
                _featurePerimeterRibbonWidth = EditorGUILayout.Slider(
                    new GUIContent(
                        "Ribbon Width",
                        "Batch-applies the stored per-feature perimeter ribbon width. This is a display/readability width relative to current cell size, not a physical geologic thickness."),
                    _featurePerimeterRibbonWidth,
                    0.01f,
                    0.5f);
                EditorGUILayout.HelpBox(
                    "This batch action edits only the authored perimeter ribbon width around each feature footprint. It does not change the shared internal edge-band width controlled in the Visualization window.",
                    MessageType.None);
                if (GUILayout.Button("Apply Perimeter Ribbon Width")) {
                    ApplyFeatureVisualizationBatch(
                        "Batch Change Feature Perimeter Ribbon Width",
                        feature => {
                            if (Mathf.Approximately(feature.PerimeterRibbonWidthFraction, _featurePerimeterRibbonWidth)) {
                                return false;
                            }

                            feature.PerimeterRibbonWidthFraction = _featurePerimeterRibbonWidth;
                            return true;
                        });
                }

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Border Visibility", EditorStyles.boldLabel);
                _showBorders = EditorGUILayout.Toggle(
                    new GUIContent(
                        "Show Borders",
                        "Batch-applies whether geometry features render their border band. This toggles the stored per-feature border visibility setting."),
                    _showBorders);
                if (GUILayout.Button("Apply Border Visibility")) {
                    ApplyFeatureVisualizationBatch(
                        "Batch Toggle Feature Borders",
                        feature => {
                            if (feature.UseBorderColor == _showBorders) {
                                return false;
                            }

                            feature.UseBorderColor = _showBorders;
                            return true;
                        });
                }

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Fill Visibility", EditorStyles.boldLabel);
                _showFills = EditorGUILayout.Toggle(
                    new GUIContent(
                        "Show Fills",
                        "Batch-applies whether geometry features render their fill. This toggles the stored per-feature fill visibility setting."),
                    _showFills);
                if (GUILayout.Button("Apply Fill Visibility")) {
                    ApplyFeatureVisualizationBatch(
                        "Batch Toggle Feature Fills",
                        feature => {
                            if (feature.UseFillColor == _showFills) {
                                return false;
                            }

                            feature.UseFillColor = _showFills;
                            return true;
                        },
                        invalidateFeatureColors: true);
                }
            }
        }

        private void DrawAssumptionsSection() {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                EditorGUILayout.LabelField("Assumptions", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "These are display/readability constants that separate layers visually. Larger values increase separation; smaller values increase z-fighting risk.",
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(4f);

                VisualizationContext context = VisualizationService.GetCurrentContext();
                float resolvedPerBandWidth = PlanetMeshSurfaceMetadata.ResolveBorderBandWidthFraction(
                    context.SharedGridEdgeBandCount,
                    context.SharedGridEdgeBandWidthFraction);
                float resolvedTotalWidth = resolvedPerBandWidth * context.SharedGridEdgeBandCount;
                EditorGUILayout.LabelField(
                    new GUIContent("Sphere Layer Step", "Display/readability constant used in Orthographic 3D. Each higher visualization layer renders at radius * (1 + step * layer order)."),
                    new GUIContent($"{context.SphereLayerScaleStep:0.####} (display/readability constant)"));
                EditorGUILayout.LabelField(
                    new GUIContent("Map Layer Step", "Display/readability magnitude used in Mollweide. Higher shared layers render at more negative Z so the projected map behaves as though it is viewed from -Z."),
                    new GUIContent($"{context.MapLayerDepthStep:0.#####} (display/readability constant)"));
                EditorGUILayout.LabelField(
                    new GUIContent("Internal Band Width Cap", "Display/readability cap that keeps some fill visible by limiting the combined shared internal band corridor."),
                    new GUIContent($"{PlanetMeshSurfaceMetadata.MaxTotalBorderWidthFraction:0.##} total cell-radius fraction (resolved now as {resolvedTotalWidth:0.###})"));
            }
        }

        private void DrawDiagnosticsSection() {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                EditorGUILayout.LabelField("Diagnostics", EditorStyles.boldLabel);

                VisualizationContext context = VisualizationService.GetCurrentContext();
                string assetPath = AssetDatabase.GetAssetPath(_settings);
                GridColorSurfaceState activeSurfaceState = GridColorRefreshService.ActiveSurfaceState;
                float resolvedPerBandWidth = PlanetMeshSurfaceMetadata.ResolveBorderBandWidthFraction(
                    context.SharedGridEdgeBandCount,
                    context.SharedGridEdgeBandWidthFraction);

                DrawDiagnosticRow("Resolved Projection", VisualizationReadoutGUI.GetProjectionLabel(context));
                DrawDiagnosticRow("Central Meridian", $"{context.CentralMeridianOffsetDegrees:F1} deg");
                DrawDiagnosticRow(
                    "Projection Equator",
                    $"{context.EquatorOffsetDegrees:F1} deg latitude",
                    "Latitude treated as the Mollweide map centerline. Positive values recenter toward the north pole; negative values recenter toward the south pole.");
                DrawDiagnosticRow(
                    "Active Base Color Mode",
                    activeSurfaceState != null
                        ? ObjectNames.NicifyVariableName(activeSurfaceState.EffectiveColorMode.ToString())
                        : "(no cached shared surface)",
                    "Resolved authored base mode that the shared planet surface is currently using before transient overlays are applied.");
                DrawDiagnosticRow(
                    "Requested Authored Mode",
                    activeSurfaceState != null
                        ? ObjectNames.NicifyVariableName(activeSurfaceState.RequestedColorMode.ToString())
                        : "(no cached shared surface)",
                    "Raw requested shared mode before fallback or analysis-base resolution.");
                DrawDiagnosticRow(
                    "Active Overlay Owner",
                    activeSurfaceState != null
                        ? ObjectNames.NicifyVariableName(activeSurfaceState.GetHighestActiveOverlayLayer().ToString())
                        : "None",
                    "Highest-priority transient overlay currently owning any visible part of the cached shared planet surface.");
                DrawDiagnosticRow("Shared Band Count", context.SharedGridEdgeBandCount.ToString());
                DrawDiagnosticRow("Requested Per-Band Width", $"{context.SharedGridEdgeBandWidthFraction:0.###}");
                DrawDiagnosticRow("Resolved Per-Band Width", $"{resolvedPerBandWidth:0.###}");
                DrawDiagnosticRow(
                    "Last Refresh Reason",
                    ObjectNames.NicifyVariableName(GridColorRefreshService.LastRefreshReason.ToString()),
                    "Most recent reason that rebuilt the shared planet color surface.");
                DrawDiagnosticRow(
                    "Last Refresh Status",
                    GridColorRefreshService.LastRefreshStatus,
                    "Whether the most recent shared planet color refresh succeeded and what happened.");
                DrawDiagnosticRow("Planet Settings", context.PlanetSettings != null ? context.PlanetSettings.name : "(none)");
                DrawDiagnosticRow("Settings Asset", string.IsNullOrEmpty(assetPath) ? "(unknown)" : assetPath);
                DrawDiagnosticRow("Mode", EditorApplication.isPlaying ? "Play Mode" : "Edit Mode");
                DrawDiagnosticRow("Adapter", context.IsMollweide ? "MollweideProjectionAdapter" : "OrthographicProjectionAdapter");

                EditorGUILayout.Space(4f);
                if (activeSurfaceState != null) {
                    EditorGUILayout.HelpBox(activeSurfaceState.DescribeActiveOverlayOwner(), MessageType.None);
                }

                List<string> warnings = new(GridColorRefreshService.DiagnosticWarnings);
                warnings.Add(
                    "PlanetMeshSettings still retains hidden Resolution and ColorMode fields only as compatibility baggage for old assets. Live shared recolor authority reads PlanetSettings plus GridColorRefreshService.");
                if (activeSurfaceState == null) {
                    warnings.Add("No cached shared planet color surface is active yet. Trigger a redraw or refresh reason to repopulate the diagnostics.");
                }

                foreach (string warning in warnings) {
                    EditorGUILayout.HelpBox(warning, MessageType.Warning);
                }
            }
        }

        private static void DrawDiagnosticRow(string label, string value, string tooltip = null) {
            EditorGUILayout.LabelField(
                new GUIContent(label, tooltip),
                new GUIContent(value ?? string.Empty));
        }

        private bool LoadSettings() {
            try {
                _settings = VisualizationSettings.GetInstance();
                _serializedSettings = _settings != null ? new SerializedObject(_settings) : null;

                if (_settings != null &&
                    (!_centralMeridianPreviewInitialized ||
                     (!_hasPendingCentralMeridianChange &&
                      !_hasUnpersistedCentralMeridianChange &&
                      !_isCentralMeridianDragging))) {
                    _centralMeridianPreviewDegrees = (float)NormalizeDegrees(_settings.CentralMeridianOffsetDegrees);
                    _centralMeridianPreviewInitialized = true;
                }

                if (_settings != null &&
                    (!_equatorOffsetPreviewInitialized ||
                     (!_hasPendingEquatorOffsetChange &&
                      !_hasUnpersistedEquatorOffsetChange &&
                      !_isEquatorOffsetDragging))) {
                    _equatorOffsetPreviewDegrees = NormalizeEquatorOffsetDegrees(_settings.EquatorOffsetDegrees);
                    _equatorOffsetPreviewInitialized = true;
                }

                return _settings != null && _serializedSettings != null;
            } catch {
                _settings = null;
                _serializedSettings = null;
                return false;
            }
        }

        private void DrawOverlayToggle(string propertyName, string label, string tooltip) {
            EditorGUILayout.PropertyField(
                _serializedSettings.FindProperty(propertyName),
                new GUIContent(label, tooltip));
        }

        private FeaturesManager ResolveFeaturesManager() {
            return FeaturesManager.Instance;
        }

        private List<Feature> GetGeometryFeatures(FeaturesManager manager) {
            return manager != null ? manager.GetAllGeometryFeatures() : new List<Feature>();
        }

        private void EnsureFeatureVisualizationControlDefaults(List<Feature> geometryFeatures) {
            if (_featureVisualizationControlsInitialized || geometryFeatures == null || geometryFeatures.Count == 0) {
                return;
            }

            Feature seedFeature = geometryFeatures[0];
            _featureBorderContourMode = seedFeature.BorderContourMode;
            _featurePerimeterRibbonWidth = seedFeature.PerimeterRibbonWidthFraction;
            _showBorders = seedFeature.UseBorderColor;
            _showFills = seedFeature.UseFillColor;
            _featureVisualizationControlsInitialized = true;
        }

        private void ApplyFeatureVisualizationBatch(
            string undoName,
            Func<Feature, bool> mutate,
            bool invalidateFeatureColors = false) {
            FeaturesManager manager = ResolveFeaturesManager();
            List<Feature> geometryFeatures = GetGeometryFeatures(manager);
            if (manager == null || geometryFeatures.Count == 0) {
                return;
            }

            Undo.RecordObject(manager, undoName);

            bool anyChanged = false;
            foreach (Feature feature in geometryFeatures) {
                anyChanged |= mutate(feature);
            }

            if (!anyChanged) {
                return;
            }

            EditorUtility.SetDirty(manager);
            manager.RefreshAllFeatures();
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.FeatureAuthoringChanged);
            SceneView.RepaintAll();
            Repaint();
        }

        private void ApplyImmediateSettingsChanges(bool triggerOverlayRefresh) {
            _serializedSettings.ApplyModifiedProperties();
            EditorUtility.SetDirty(_settings);

            if (triggerOverlayRefresh) {
                _settings.NotifyOverlaySettingsChanged();
            } else {
                _settings.NotifyVisualizationChanged();
                RefreshFeatureMeshesForVisualizationChange();
            }

            AssetDatabase.SaveAssets();
            PlanetMeshAutoRedraw.RedrawDeferred();
            SceneView.RepaintAll();
            Repaint();
        }

        private void HandleEditorUpdate() {
            if (!_hasPendingCentralMeridianChange && !_hasPendingEquatorOffsetChange) {
                return;
            }

            if (_hasPendingEquatorOffsetChange &&
                EditorApplication.timeSinceStartup - _lastEquatorOffsetInputTime >= CentralMeridianPreviewDebounceSeconds) {
                CommitEquatorOffsetPreview(finalCommit: false);
            }

            if (_hasPendingCentralMeridianChange &&
                EditorApplication.timeSinceStartup - _lastCentralMeridianInputTime >= CentralMeridianPreviewDebounceSeconds) {
                CommitCentralMeridianPreview(finalCommit: false);
            }
        }

        private void SyncCentralMeridianPreviewFromSettings() {
            if (_settings == null) {
                return;
            }

            if (_centralMeridianPreviewInitialized &&
                (_hasPendingCentralMeridianChange || _hasUnpersistedCentralMeridianChange || _isCentralMeridianDragging)) {
                return;
            }

            _centralMeridianPreviewDegrees = (float)NormalizeDegrees(_settings.CentralMeridianOffsetDegrees);
            _centralMeridianPreviewInitialized = true;
        }

        private void SyncEquatorOffsetPreviewFromSettings() {
            if (_settings == null) {
                return;
            }

            if (_equatorOffsetPreviewInitialized &&
                (_hasPendingEquatorOffsetChange || _hasUnpersistedEquatorOffsetChange || _isEquatorOffsetDragging)) {
                return;
            }

            _equatorOffsetPreviewDegrees = NormalizeEquatorOffsetDegrees(_settings.EquatorOffsetDegrees);
            _equatorOffsetPreviewInitialized = true;
        }

        private void HandleCentralMeridianSliderInput(float degrees) {
            float normalizedDegrees = (float)NormalizeDegrees(degrees);
            if (_centralMeridianPreviewInitialized &&
                Mathf.Approximately(_centralMeridianPreviewDegrees, normalizedDegrees)) {
                return;
            }

            _centralMeridianPreviewDegrees = normalizedDegrees;
            _centralMeridianPreviewInitialized = true;
            _hasPendingCentralMeridianChange = true;
            _hasUnpersistedCentralMeridianChange = true;
            _isCentralMeridianDragging = true;
            _lastCentralMeridianInputTime = EditorApplication.timeSinceStartup;
            Repaint();
        }

        private void HandleEquatorOffsetSliderInput(float degrees) {
            float normalizedDegrees = NormalizeEquatorOffsetDegrees(degrees);
            if (_equatorOffsetPreviewInitialized &&
                Mathf.Approximately(_equatorOffsetPreviewDegrees, normalizedDegrees)) {
                return;
            }

            _equatorOffsetPreviewDegrees = normalizedDegrees;
            _equatorOffsetPreviewInitialized = true;
            _hasPendingEquatorOffsetChange = true;
            _hasUnpersistedEquatorOffsetChange = true;
            _isEquatorOffsetDragging = true;
            _lastEquatorOffsetInputTime = EditorApplication.timeSinceStartup;
            Repaint();
        }

        private void FlushPendingCentralMeridianChange() {
            if (!_hasPendingCentralMeridianChange && !_hasUnpersistedCentralMeridianChange) {
                _isCentralMeridianDragging = false;
                return;
            }

            CommitCentralMeridianPreview(finalCommit: true);
        }

        private void FlushPendingEquatorOffsetChange() {
            if (!_hasPendingEquatorOffsetChange && !_hasUnpersistedEquatorOffsetChange) {
                _isEquatorOffsetDragging = false;
                return;
            }

            CommitEquatorOffsetPreview(finalCommit: true);
        }

        private void CommitCentralMeridianPreview(bool finalCommit) {
            if (_settings == null || !_centralMeridianPreviewInitialized) {
                _hasPendingCentralMeridianChange = false;
                if (finalCommit) {
                    _hasUnpersistedCentralMeridianChange = false;
                    _isCentralMeridianDragging = false;
                }
                return;
            }

            float normalizedDegrees = (float)NormalizeDegrees(_centralMeridianPreviewDegrees);
            bool valueChanged = !Mathf.Approximately(_settings.CentralMeridianOffsetDegrees, normalizedDegrees);
            bool shouldBroadcast = valueChanged || finalCommit || _hasPendingCentralMeridianChange || _hasUnpersistedCentralMeridianChange;

            _settings.CentralMeridianOffsetDegrees = normalizedDegrees;
            _centralMeridianPreviewDegrees = normalizedDegrees;
            _hasPendingCentralMeridianChange = false;

            if (!shouldBroadcast) {
                return;
            }

            EditorUtility.SetDirty(_settings);
            _settings.NotifyVisualizationChanged();
            RefreshFeatureMeshesForVisualizationChange();

            PlanetMeshAutoRedraw.RedrawDeferred();
            SceneView.RepaintAll();
            Repaint();

            if (!finalCommit) {
                _hasUnpersistedCentralMeridianChange = true;
                return;
            }

            AssetDatabase.SaveAssets();
            _hasUnpersistedCentralMeridianChange = false;
            _isCentralMeridianDragging = false;
        }

        private void CommitEquatorOffsetPreview(bool finalCommit) {
            if (_settings == null || !_equatorOffsetPreviewInitialized) {
                _hasPendingEquatorOffsetChange = false;
                if (finalCommit) {
                    _hasUnpersistedEquatorOffsetChange = false;
                    _isEquatorOffsetDragging = false;
                }
                return;
            }

            float normalizedDegrees = NormalizeEquatorOffsetDegrees(_equatorOffsetPreviewDegrees);
            bool valueChanged = !Mathf.Approximately(_settings.EquatorOffsetDegrees, normalizedDegrees);
            bool shouldBroadcast = valueChanged || finalCommit || _hasPendingEquatorOffsetChange || _hasUnpersistedEquatorOffsetChange;

            _settings.EquatorOffsetDegrees = normalizedDegrees;
            _equatorOffsetPreviewDegrees = normalizedDegrees;
            _hasPendingEquatorOffsetChange = false;

            if (!shouldBroadcast) {
                return;
            }

            EditorUtility.SetDirty(_settings);
            _settings.NotifyVisualizationChanged();
            RefreshFeatureMeshesForVisualizationChange();

            PlanetMeshAutoRedraw.RedrawDeferred();
            SceneView.RepaintAll();
            Repaint();

            if (!finalCommit) {
                _hasUnpersistedEquatorOffsetChange = true;
                return;
            }

            AssetDatabase.SaveAssets();
            _hasUnpersistedEquatorOffsetChange = false;
            _isEquatorOffsetDragging = false;
        }

        private static bool IsCentralMeridianReleaseEvent() {
            Event currentEvent = Event.current;
            if (currentEvent == null) {
                return GUIUtility.hotControl == 0;
            }

            return currentEvent.rawType == EventType.MouseUp || GUIUtility.hotControl == 0;
        }

        private static void RefreshFeatureMeshesForVisualizationChange() {
            if (Application.isPlaying) {
                return;
            }

            FeaturesManager[] managers = UnityEngine.Object.FindObjectsByType<FeaturesManager>(FindObjectsSortMode.None);
            foreach (FeaturesManager manager in managers) {
                manager.RefreshForVisualizationChange();
            }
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
    }
}
