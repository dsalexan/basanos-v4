using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.AppliedMotion;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class: edge feature inspector section for FeatureInspectorWindow.
    /// Shown when the selected feature has IsEdgeFeature == true.
    /// </summary>
    public partial class FeatureInspectorWindow {
        private const double ResolvedSubductionContextCacheMaxAgeSeconds = 0.75d;

        private readonly SubductionZoneResolvedContextResolver _resolvedSubductionContextResolver = new();
        private readonly CachedResolvedSubductionContext _resolvedSubductionContextCache = new();

        #region Edge Feature Inspector

        private sealed class CachedResolvedSubductionContext {
            public string FeatureId;
            public int Resolution = -1;
            public int Signature;
            public double EvaluatedAtEditorTime;
            public bool IsInitialized;
            public SubductionZoneResolvedContext Context;
            public string ErrorMessage;

            public void Clear() {
                FeatureId = null;
                Resolution = -1;
                Signature = 0;
                EvaluatedAtEditorTime = 0d;
                IsInitialized = false;
                Context = null;
                ErrorMessage = null;
            }
        }

        void InvalidateResolvedSubductionContextCache() {
            _resolvedSubductionContextCache.Clear();
        }

        void DrawEdgeFeatureInspectorSection(Feature feature) {
            if (feature == null || !feature.IsEdgeFeature || feature.EdgeData == null) return;

            var foldout = State.GetFoldout("i_edgeFeature", true);
            foldout = EditorGUILayout.Foldout(foldout, "Edge Feature", true, EditorStyles.foldoutHeader);
            State.SetFoldout("i_edgeFeature", foldout);
            if (!foldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            var manager = FeaturesManager.Instance;
            if (manager == null) {
                EditorGUILayout.HelpBox("FeaturesManager not found.", MessageType.Warning);
                EditorGUI.indentLevel--;
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField("General", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel($"ID: {feature.ID}", EditorStyles.miniLabel, GUILayout.Height(16));
            EditorGUI.BeginChangeCheck();
            Color newFillColor = EditorGUILayout.ColorField("Line Color", feature.FillColor);
            EditorGUILayout.Space(5);

            EditorGUILayout.LabelField("Temporal Range (My)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            double newStartTimestamp = EditorGUILayout.DoubleField("Start", feature.TemporalRange.StartTimestamp);
            double newEndTimestamp = EditorGUILayout.DoubleField("End", feature.TemporalRange.EndTimestamp);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(10);

            EditorGUILayout.LabelField("Polyline Geometry", EditorStyles.boldLabel);
            feature.EdgeData.EnsurePolylinePointData();
            List<Double3> corePoints = feature.EdgeData.GetCorePointCentres();
            int pointCount = corePoints.Count;
            List<int> invalidControlIndices = feature.EdgeData.GetInvalidControlPointIndices();
            EditorGUILayout.LabelField($"Points: {pointCount}");
            EditorGUILayout.LabelField($"Anchored Points: {feature.EdgeData.GetAnchoredPointCount()}");
            EditorGUILayout.LabelField($"Control Points: {feature.EdgeData.GetControlPointCount()}");
            if (invalidControlIndices.Count > 0) {
                EditorGUILayout.HelpBox(
                    feature.EdgeData.Closed
                        ? "Control-point warning: a closed polyline cannot be entirely control points. Invalid control points are ignored by curved-span resolution until you bracket them with non-control endpoints."
                        : "Control-point warning: open polylines cannot start or end with control points. Invalid control points are ignored by curved-span resolution until they are bracketed by non-control endpoints.",
                    MessageType.Warning);
            }

            double totalArcRad = 0.0;
            if (corePoints.Count >= 2) {
                int n = corePoints.Count;
                for (int i = 0; i < feature.EdgeData.SegmentCount; i++) {
                    Double3 a = corePoints[i];
                    Double3 b = corePoints[(i + 1) % n];
                    totalArcRad += Math.Acos(Math.Clamp(Double3.Dot(a, b), -1.0, 1.0));
                }
            }

            EditorGUILayout.LabelField($"Total Arc Length: {totalArcRad * Mathf.Rad2Deg:F2}°");
            bool newClosed = EditorGUILayout.Toggle("Closed Loop", feature.EdgeData.Closed);

            if (EditorGUI.EndChangeCheck()) {
                Undo.RecordObject(manager, "Edit Edge Feature");
                feature.FillColor = newFillColor;
                feature.TemporalRange.StartTimestamp = newStartTimestamp;
                feature.TemporalRange.EndTimestamp = newEndTimestamp;
                feature.EdgeData.Closed = newClosed;
                EditorUtility.SetDirty(manager);
                manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
                InvalidateResolvedSubductionContextCache();
                Repaint();
            }

            EditorGUILayout.Space(5);
            DrawSharedAnchorFeatureSection(feature, manager);
            EditorGUILayout.Space(5);
            DrawPolylineInlineEditorButton(feature);
            EditorGUILayout.Space(10);

            if (feature.Type == FeatureType.SubductionZone &&
                feature.EdgeData is SubductionZoneData subductionData) {
                DrawSubductionInspectorSection(feature, subductionData, manager);
            }

            EditorGUILayout.EndVertical();

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(5);
        }

        #endregion

        #region Edge Feature Helpers

        void DrawSharedAnchorFeatureSection(Feature feature, FeaturesManager manager) {
            EditorGUILayout.LabelField("Shared Anchor Feature", EditorStyles.boldLabel);
            var allGeo = GetAnchorEligibleFeatures(manager);
            string[] names = new string[allGeo.Count + 1];
            names[0] = "-- None --";
            int currentIdx = 0;
            for (int i = 0; i < allGeo.Count; i++) {
                var candidate = allGeo[i];
                names[i + 1] = $"{candidate.Type}: {candidate.ID.Substring(0, Math.Min(8, candidate.ID.Length))}...";
                if (candidate.ID == feature.EdgeData.AnchorFeatureID) currentIdx = i + 1;
            }

            EditorGUI.BeginChangeCheck();
            int newIdx = EditorGUILayout.Popup("Anchor Feature", currentIdx, names);
            if (EditorGUI.EndChangeCheck()) {
                Undo.RecordObject(manager, "Set Anchor Feature");
                string newId = newIdx > 0 ? allGeo[newIdx - 1].ID : string.Empty;
                if (newId != feature.EdgeData.AnchorFeatureID) {
                    List<Double3> preservedPoints = feature.EdgeData.GetCorePointCentres();
                    feature.EdgeData.AnchorFeatureID = newId;
                    for (int index = 0; index < feature.EdgeData.PolylinePoints.Count; index++) {
                        EdgePolylinePoint point = feature.EdgeData.PolylinePoints[index];
                        if (point.IsControl) {
                            feature.EdgeData.ResnapControlPoint(index, preservedPoints[index]);
                        } else {
                            feature.EdgeData.ResnapFreePoint(index, preservedPoints[index]);
                        }
                    }
                }

                EditorUtility.SetDirty(manager);
            }

            EditorGUI.BeginChangeCheck();
            double newMargin = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Margin (km)",
                    "Anchor-mode trench offset in kilometers. `0` means the trench follows the anchored boundary directly with no outward offset."),
                feature.EdgeData.AnchorMarginKm);
            if (EditorGUI.EndChangeCheck()) {
                Undo.RecordObject(manager, "Set Anchor Margin");
                feature.EdgeData.AnchorMarginKm = Math.Max(0d, newMargin);
                EditorUtility.SetDirty(manager);
                manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
            }

            if (feature.EdgeData is SubductionZoneData subductionData) {
                EditorGUI.BeginChangeCheck();
                int contourIdx = (int)subductionData.ContourMode;
                int newContourIdx = GUILayout.Toolbar(contourIdx, new[] { "Centre", "Inner", "Outer" });
                if (EditorGUI.EndChangeCheck() && newContourIdx != contourIdx) {
                    Undo.RecordObject(manager, "Set Subduction Contour Mode");
                    subductionData.ContourMode = (AnchorContourMode)newContourIdx;
                    EditorUtility.SetDirty(manager);
                    manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
                }

                EditorGUILayout.HelpBox(
                    "Centre, inner, and outer are subduction trench contour modes. They affect anchored linear spans and anchored endpoint support for mixed or curved spans. Free/control interior spans still resolve back onto cell-centre-supported topology.",
                    MessageType.None);
            }

            DrawSelectedAnchorPointMarginSection(feature, manager);

            if (GUILayout.Button("Clear Anchored Points") && feature.EdgeData.HasAnchoredPoints) {
                Undo.RecordObject(manager, "Clear Anchored Points");
                for (int index = 0; index < feature.EdgeData.PolylinePoints.Count; index++) {
                    EdgePolylinePoint point = feature.EdgeData.PolylinePoints[index];
                    if (point.IsAnchored) {
                        feature.EdgeData.ResnapFreePoint(index, point.CellCentre);
                    } else if (point.IsControl) {
                        feature.EdgeData.ResnapControlPoint(index, point.CellCentre);
                    }
                }

                State.ClearSelectedAnchorPoint();
                EditorUtility.SetDirty(manager);
                manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
            }
        }

        void DrawSelectedAnchorPointMarginSection(Feature feature, FeaturesManager manager) {
            if (feature?.EdgeData == null) return;
            if (State.SelectedAnchorPointFeatureID != feature.ID) return;

            int pointIndex = State.SelectedAnchorPointIndex;
            IReadOnlyList<EdgePolylinePoint> points = feature.EdgeData.GetPolylinePoints();
            if (pointIndex < 0 || pointIndex >= points.Count) {
                State.ClearSelectedAnchorPoint();
                return;
            }

            EdgePolylinePoint point = points[pointIndex];
            double effectiveMarginKm = feature.EdgeData.GetEffectiveAnchorPointMarginKm(pointIndex);

            EditorGUILayout.Space(4);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Selected Polyline Point", EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField("Point Index", pointIndex.ToString());
            EditorGUILayout.LabelField("Point Type", point.Kind.ToString());

            EditorGUI.BeginChangeCheck();
            EdgePolylinePointKind newPointKind = (EdgePolylinePointKind)EditorGUILayout.EnumPopup(
                new GUIContent(
                    "Point Kind",
                    "Free points lie on the realized path and snap to any cell centre. Anchored points lie on the selected shared anchor feature boundary. Control points snap like free points, but guide spherical curvature and are not guaranteed to lie on the final realized path."),
                point.Kind);
            if (EditorGUI.EndChangeCheck()) {
                Undo.RecordObject(manager, "Change Polyline Point Kind");
                if (newPointKind == EdgePolylinePointKind.Anchored) {
                    if (!string.IsNullOrEmpty(feature.EdgeData.AnchorFeatureID)) {
                        int resolution = PlanetSettings.GetInstance()?.GetResolution() ?? 3;
                        Dual dual = Builder.GetOrBuild(resolution);
                        List<int> boundaryCells = GetAnchorEligibleBoundaryCells(feature, resolution);
                        int boundaryCell = FindNearestBoundaryCell(point.CellCentre, boundaryCells, dual);
                        if (boundaryCell >= 0) {
                            feature.EdgeData.ResnapAnchoredPoint(pointIndex, boundaryCell, dual.Cells[boundaryCell].Centre);
                            feature.EdgeData.AnchorResolution = resolution;
                        }
                    }
                } else if (newPointKind == EdgePolylinePointKind.Control) {
                    feature.EdgeData.ResnapControlPoint(pointIndex, point.CellCentre);
                } else {
                    feature.EdgeData.ResnapFreePoint(pointIndex, point.CellCentre);
                }

                EditorUtility.SetDirty(manager);
                manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
            }

            if (point.IsAnchored) {
                EditorGUILayout.LabelField("Anchor Cell", point.AnchorCellIndex.ToString());
                EditorGUILayout.LabelField(
                    new GUIContent(
                        "Effective Margin (km)",
                        "The physical margin used at this anchored point. If local margin is off, this inherits the global anchor margin."),
                    effectiveMarginKm.ToString("F2"));
                EditorGUILayout.HelpBox(
                    "Local point margins are physical distances in km. Neighboring anchored points interpolate smoothly along the ordered perimeter, then convert to current-resolution cell rings for rendering and trench sampling. Mixed spans still obey their starting point: anchored starts stay on the perimeter first, while free starts approach by shortest cell path first.",
                    MessageType.None);

                EditorGUI.BeginChangeCheck();
                bool newUsesLocalMargin = EditorGUILayout.Toggle(
                    new GUIContent(
                        "Use Local Margin",
                        "Override the global anchor margin at this selected anchored point. Turn this off to inherit the global margin again."),
                    point.UseLocalMargin);
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(manager, "Toggle Anchor Point Margin Override");
                    feature.EdgeData.SetPointLocalMarginOverride(
                        pointIndex,
                        newUsesLocalMargin,
                        newUsesLocalMargin ? Math.Max(point.LocalMarginKm, feature.EdgeData.AnchorMarginKm) : 0d);
                    EditorUtility.SetDirty(manager);
                    manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
                }

                using (new EditorGUI.DisabledScope(!feature.EdgeData.GetPolylinePoints()[pointIndex].UseLocalMargin)) {
                    EditorGUI.BeginChangeCheck();
                    double newPointMargin = EditorGUILayout.DoubleField(
                        new GUIContent(
                            "Point Margin (km)",
                            "Local physical offset for this anchored point. The outgoing and incoming boundary walks interpolate toward neighboring anchored-point margins."),
                        feature.EdgeData.GetPolylinePoints()[pointIndex].LocalMarginKm);
                    if (EditorGUI.EndChangeCheck()) {
                        Undo.RecordObject(manager, "Set Anchor Point Margin");
                        feature.EdgeData.SetPointLocalMarginOverride(pointIndex, true, newPointMargin);
                        EditorUtility.SetDirty(manager);
                        manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
                    }
                }

                if (feature.EdgeData.GetPolylinePoints()[pointIndex].UseLocalMargin &&
                    GUILayout.Button("Clear Local Margin Override")) {
                    Undo.RecordObject(manager, "Clear Anchor Point Margin Override");
                    feature.EdgeData.SetPointLocalMarginOverride(pointIndex, false, 0d);
                    EditorUtility.SetDirty(manager);
                    manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
                }
            } else if (point.IsControl) {
                EditorGUILayout.HelpBox(
                    feature.EdgeData.IsControlPointPlacementValid(pointIndex)
                        ? "Control points guide spherical curvature only. The final realized span is sampled back onto grid topology, so the rendered path may not pass through this point exactly."
                        : "This control point is currently invalid because control runs must be bracketed by non-control endpoints. It is ignored by curved-span resolution until you move or retag it.",
                    point.Kind == EdgePolylinePointKind.Control && feature.EdgeData.IsControlPointPlacementValid(pointIndex)
                        ? MessageType.None
                        : MessageType.Warning);
            } else if (string.IsNullOrEmpty(feature.EdgeData.AnchorFeatureID)) {
                EditorGUILayout.HelpBox(
                    "Choose a shared anchor feature first if you want this point to become anchored. Control points do not need an anchor feature.",
                    MessageType.None);
            }

            EditorGUILayout.EndVertical();
        }

        void DrawSubductionInspectorSection(Feature feature, SubductionZoneData subdData, FeaturesManager manager) {
            EditorGUILayout.LabelField("Subduction Parameters", EditorStyles.boldLabel);
            DrawResolvedSubductionGeology(feature, subdData);
            EditorGUILayout.Space(5);
            DrawSubductionSceneLegend(feature);
            EditorGUILayout.Space(5);
            DrawSubductionAppendageControls(feature, subdData, manager);
            EditorGUILayout.Space(5);

            EditorGUILayout.LabelField("Role-Aware Motion Controls", EditorStyles.miniBoldLabel);
            EditorGUILayout.HelpBox(
                "These authored values define a trench-centered tangential surface-velocity field in cm/yr. They do not define a solved force law. Left and right are measured relative to the authored trench direction, and sampled arrows later show the resulting motion after these terms and falloff are evaluated.",
                MessageType.None);

            EditorGUI.BeginChangeCheck();
            bool newIsLeftSideSubducting = EditorGUILayout.Toggle(
                new GUIContent(
                    "Fallback Downgoing Side",
                    "Used only when resolved trench-side geology is unavailable or ambiguous. Enabled means the left trench side is treated as downgoing."),
                subdData.IsLeftSideSubducting);
            EditorGUILayout.HelpBox(
                newIsLeftSideSubducting
                    ? "Fallback polarity: if geology cannot resolve the trench, the left side is treated as downgoing and the right side as overriding."
                    : "Fallback polarity: if geology cannot resolve the trench, the right side is treated as downgoing and the left side as overriding.",
                MessageType.None);

            double newConvergenceRate = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Downgoing Convergence Toward Trench (cm/yr)",
                    "Trench-normal surface velocity prescribed on the downgoing side. This contributes to the resulting tangential motion field; it is not a literal force value."),
                subdData.ConvergenceRate);
            double newRollbackRate = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Overriding Rollback / Back-Arc Extension (cm/yr)",
                    "Positive values move the overriding side away from the trench, adding overriding-side rollback or back-arc extension to the resulting surface-motion field."),
                subdData.RollbackRate);
            double newTrenchParallelRate = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Trench-Parallel Shear (cm/yr)",
                    "Tangential surface velocity applied parallel to the trench on both sides."),
                subdData.TrenchParallelRate);
            double newOverridingCompressionCoupling = EditorGUILayout.Slider(
                new GUIContent(
                    "Overriding Compression Coupling",
                    "Fraction of downgoing trench-normal convergence reused as overriding-side trenchward velocity before rollback and trench-parallel shear are applied."),
                (float)subdData.OverridingCompressionCoupling,
                0f,
                1f);
            EditorGUILayout.HelpBox(
                $"The overriding side receives {newOverridingCompressionCoupling * 100d:F0}% of the downgoing convergence as trenchward surface velocity before rollback and trench-parallel shear are added.",
                MessageType.None);

            double newInfluenceWidth = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Gaussian Falloff Width (rad)",
                    "Angular width of the trench-centered direct applied-motion envelope. Smaller values keep the prescribed motion field closer to the trench."),
                subdData.InfluenceWidth);
            EditorGUILayout.LabelField($"Approx. {newInfluenceWidth * Mathf.Rad2Deg:F1}°", EditorStyles.miniLabel);

            double newMaxInfluence = EditorGUILayout.DoubleField(
                new GUIContent(
                    "Maximum Influence Distance (rad)",
                    "Hard angular cutoff beyond which the trench contributes no direct applied motion."),
                subdData.MaxInfluence);
            EditorGUILayout.LabelField($"Approx. {newMaxInfluence * Mathf.Rad2Deg:F1}°", EditorStyles.miniLabel);
            if (EditorGUI.EndChangeCheck()) {
                Undo.RecordObject(manager, "Edit Subduction Parameters");
                subdData.IsLeftSideSubducting = newIsLeftSideSubducting;
                subdData.ConvergenceRate = newConvergenceRate;
                subdData.RollbackRate = newRollbackRate;
                subdData.TrenchParallelRate = newTrenchParallelRate;
                subdData.OverridingCompressionCoupling = newOverridingCompressionCoupling;
                subdData.InfluenceWidth = newInfluenceWidth;
                subdData.MaxInfluence = newMaxInfluence;
                EditorUtility.SetDirty(manager);
                manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
                InvalidateResolvedSubductionContextCache();
                Repaint();
            }
        }

        void DrawResolvedSubductionGeology(Feature feature, SubductionZoneData subdData) {
            EditorGUILayout.LabelField("Resolved Trench-Side Geology", EditorStyles.miniBoldLabel);

            if (!TryResolveSubductionContext(feature, subdData, out SubductionZoneResolvedContext context, out string errorMessage)) {
                EditorGUILayout.HelpBox(errorMessage, MessageType.Warning);
                return;
            }

            string geometrySource = context.UsedAnchorGeometry
                ? "anchor-following trench geometry"
                : "authored trench geometry";
            EditorGUILayout.HelpBox(
                $"Samples nearby geology {context.SamplingDistanceKm:F0} km from the trench at mesh resolution {context.Resolution} using {geometrySource}.",
                MessageType.None);
            EditorGUILayout.HelpBox(
                "Left and right are measured while walking along the trench from its first point toward its last point. In anchor mode, the rendered trench follows anchor order and contour mode, but the left/right naming still uses that trench direction convention.",
                MessageType.None);

            DrawResolvedSideSummary(context.LeftSide);
            DrawResolvedSideSummary(context.RightSide);

            DrawInspectorReadoutRow(
                "Boundary Regime",
                FormatBoundaryRegime(context.BoundaryRegime),
                "Resolved trench behavior inferred from left-side and right-side geology.");
            DrawInspectorReadoutRow(
                "Inferred Downgoing Side",
                context.DowngoingSide.HasValue ? FormatTrenchSide(context.DowngoingSide.Value) : "Unresolved",
                "The trench side inferred to carry the descending slab from nearby geology.");
            DrawInspectorReadoutRow(
                "Inferred Overriding Side",
                context.OverridingSide.HasValue ? FormatTrenchSide(context.OverridingSide.Value) : "Unresolved",
                "The trench side inferred to remain buoyant relative to the downgoing slab.");

            MessageType inferenceMessageType = context.InferenceBasisKind == SubductionZoneInferenceBasisKind.MissingMaterialData ||
                                               context.InferenceBasisKind == SubductionZoneInferenceBasisKind.InsufficientTrenchGeometry ||
                                               context.InferenceBasisKind == SubductionZoneInferenceBasisKind.InsufficientSampling
                ? MessageType.Warning
                : context.BoundaryRegime == SubductionZoneBoundaryRegime.Subduction
                    ? MessageType.Info
                    : MessageType.None;
            EditorGUILayout.HelpBox(
                $"Inference basis: {context.InferenceBasis ?? "No inference basis available."}",
                inferenceMessageType);
        }

        void DrawResolvedSideSummary(SubductionZoneSideGeologySummary summary) {
            if (summary == null) {
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(FormatTrenchSide(summary.Side), EditorStyles.miniBoldLabel);
            DrawInspectorReadoutRow("Resolved Role", FormatResolvedRole(summary.Role));
            DrawInspectorReadoutRow("Dominant Basement", FormatDominantBasement(summary.DominantBasement));
            DrawInspectorReadoutRow("Sampled Cells", summary.SampleCellCount.ToString());
            DrawInspectorReadoutRow(
                "Material Mix",
                $"{summary.OceanicFraction:P0} oceanic, {summary.ContinentalFraction:P0} continental");
            DrawInspectorReadoutRow(
                "Craton / Orogen",
                $"{summary.CratonFraction:P0} craton, {summary.OrogenFraction:P0} orogen");
            DrawInspectorReadoutRow(
                "Mean Oceanic Age",
                summary.HasOceanicAge
                    ? $"{summary.MeanOceanicAge:F2} (current ocean-age units)"
                    : "Unavailable");
            EditorGUILayout.HelpBox(
                summary.DiagnosticMessage ?? "No trench-side diagnostic is available.",
                summary.HasMaterialData && summary.SampleCellCount > 0 ? MessageType.None : MessageType.Warning);
            EditorGUILayout.EndVertical();
        }

        void DrawSubductionSceneLegend(Feature feature) {
            EditorGUILayout.LabelField("Scene Legend And Trench Direction", EditorStyles.miniBoldLabel);
            EditorGUILayout.HelpBox(
                "Subduction teeth are always rendered on the overriding trench side. The legend below explains the permanent scene symbology and how trench direction still defines left versus right. Left and right are measured while walking from earlier trench points toward later trench points, even when geology later resolves the overriding side automatically.",
                MessageType.None);
            EditorGUILayout.HelpBox(
                "Triangle tooth spacing is a schematic display constant for readability. Teeth are placed roughly every 1500 km along the trench, and each triangle is sized so its side length matches the current resolution's average cell diameter. They do not represent motion magnitude, convergence rate, or influence width.",
                MessageType.None);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawLegendRow(
                feature != null ? feature.FillColor : Color.white,
                "Trench Polyline",
                "The main trench polyline uses the feature color. When selected, the trench line is brightened for emphasis.");
            DrawLegendRow(
                new Color(0.2f, 0.9f, 1.0f, 1f),
                "Appendage Segments",
                "Bright cyan segments show trench appendages that extend the resolved trench before the first point or after the last point.");
            DrawLegendRow(
                feature != null ? feature.FillColor : Color.white,
                "Overriding-Side Teeth",
                "Filled triangle teeth touch the trench line on the overriding side. The side comes from resolved trench-side geology when possible, and falls back to the authored left/right downgoing setting when geology is unavailable or ambiguous. Teeth are sampled at an approximately 1500 km cadence rather than at every boundary cell, and each triangle side length follows the active-resolution average cell diameter.");
            EditorGUILayout.EndVertical();
        }

        static void DrawLegendRow(Color color, string label, string description) {
            Rect rowRect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            Rect swatchRect = new Rect(rowRect.x, rowRect.y + 2f, 14f, rowRect.height - 4f);
            Rect labelRect = new Rect(rowRect.x + 20f, rowRect.y, rowRect.width - 20f, rowRect.height);

            EditorGUI.DrawRect(swatchRect, color);
            EditorGUI.LabelField(labelRect, label, EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(2f);
        }

        static void DrawInspectorReadoutRow(string label, string value, string tooltip = null) {
            EditorGUILayout.LabelField(
                new GUIContent(label, tooltip),
                new GUIContent(value ?? string.Empty));
        }

        void DrawSubductionAppendageControls(Feature feature, SubductionZoneData subdData, FeaturesManager manager) {
            EditorGUILayout.LabelField("Appendages", EditorStyles.miniBoldLabel);
            EditorGUILayout.HelpBox(
                "Appendages extend the resolved trench line beyond the core polyline when you need a lead-in or lead-out segment for sampling and motion.",
                MessageType.None);

            EditorGUI.BeginChangeCheck();
            bool useStartAppendage = EditorGUILayout.Toggle(
                new GUIContent(
                    "Start Appendage",
                    "Adds a leading control point before the first trench vertex so the resolved trench can continue past the authored start."),
                subdData.UseStartAppendage);
            if (EditorGUI.EndChangeCheck()) {
                Undo.RecordObject(manager, "Toggle Start Appendage");
                subdData.UseStartAppendage = useStartAppendage;
                if (useStartAppendage) subdData.StartAppendagePoint = GetSuggestedAppendagePoint(subdData, true);
                EditorUtility.SetDirty(manager);
                manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
            }

            EditorGUI.BeginChangeCheck();
            bool useEndAppendage = EditorGUILayout.Toggle(
                new GUIContent(
                    "End Appendage",
                    "Adds a trailing control point after the last trench vertex so the resolved trench can continue past the authored end."),
                subdData.UseEndAppendage);
            if (EditorGUI.EndChangeCheck()) {
                Undo.RecordObject(manager, "Toggle End Appendage");
                subdData.UseEndAppendage = useEndAppendage;
                if (useEndAppendage) subdData.EndAppendagePoint = GetSuggestedAppendagePoint(subdData, false);
                EditorUtility.SetDirty(manager);
                manager.GetEdgeFeatureObject(feature.ID)?.MarkDirty();
            }
        }

        bool TryResolveSubductionContext(
            Feature feature,
            SubductionZoneData subdData,
            out SubductionZoneResolvedContext context,
            out string errorMessage) {
            context = null;
            errorMessage = null;

            int resolution;
            try {
                _planetSettings ??= TryGetPlanetSettings();
                resolution = _planetSettings != null ? _planetSettings.GetResolution() : 0;
            } catch (Exception exception) {
                errorMessage = $"Resolved trench-side geology is unavailable because planet settings could not be read: {exception.Message}";
                return false;
            }

            PlanetDataProvider planetDataProvider = PlanetDataProvider.Instance;
            string featureId = feature?.ID ?? string.Empty;
            int signature = BuildResolvedSubductionContextSignature(featureId, subdData, resolution, planetDataProvider);
            if (CanReuseResolvedSubductionContext(featureId, resolution, signature)) {
                context = _resolvedSubductionContextCache.Context;
                errorMessage = _resolvedSubductionContextCache.ErrorMessage;
                return context != null;
            }

            try {
                context = _resolvedSubductionContextResolver.Resolve(
                    subdData,
                    resolution,
                    planetDataProvider);
                StoreResolvedSubductionContext(featureId, resolution, signature, context, null);
                return true;
            } catch (Exception exception) {
                errorMessage = $"Resolved trench-side geology could not be evaluated: {exception.Message}";
                StoreResolvedSubductionContext(featureId, resolution, signature, null, errorMessage);
                return false;
            }
        }

        bool CanReuseResolvedSubductionContext(string featureId, int resolution, int signature) {
            if (!_resolvedSubductionContextCache.IsInitialized) {
                return false;
            }

            if (_resolvedSubductionContextCache.FeatureId != featureId ||
                _resolvedSubductionContextCache.Resolution != resolution ||
                _resolvedSubductionContextCache.Signature != signature) {
                return false;
            }

            return EditorApplication.timeSinceStartup - _resolvedSubductionContextCache.EvaluatedAtEditorTime <=
                   ResolvedSubductionContextCacheMaxAgeSeconds;
        }

        void StoreResolvedSubductionContext(
            string featureId,
            int resolution,
            int signature,
            SubductionZoneResolvedContext context,
            string errorMessage) {
            _resolvedSubductionContextCache.FeatureId = featureId;
            _resolvedSubductionContextCache.Resolution = resolution;
            _resolvedSubductionContextCache.Signature = signature;
            _resolvedSubductionContextCache.EvaluatedAtEditorTime = EditorApplication.timeSinceStartup;
            _resolvedSubductionContextCache.IsInitialized = true;
            _resolvedSubductionContextCache.Context = context;
            _resolvedSubductionContextCache.ErrorMessage = errorMessage;
        }

        static int BuildResolvedSubductionContextSignature(
            string featureId,
            SubductionZoneData subdData,
            int resolution,
            PlanetDataProvider planetDataProvider) {
            int hash = 17;
            hash = AddHash(hash, featureId);
            hash = AddHash(hash, resolution);
            hash = AddHash(hash, planetDataProvider != null && planetDataProvider.HasGlobalStore);
            if (planetDataProvider != null && planetDataProvider.HasGlobalStore) {
                hash = AddHash(hash, planetDataProvider.DataResolution);
                hash = AddHash(hash, planetDataProvider.GlobalStore != null ? planetDataProvider.GlobalStore.GetInstanceID() : 0);
            }

            if (subdData == null) {
                return hash;
            }

            hash = AddHash(hash, subdData.Closed);
            hash = AddHash(hash, subdData.IsAnchorMode);
            hash = AddHash(hash, subdData.AnchorFeatureID);
            hash = AddHash(hash, subdData.AnchorMarginKm);
            hash = AddHash(hash, (int)subdData.ContourMode);
            hash = AddHash(hash, subdData.UseStartAppendage);
            hash = AddHash(hash, subdData.UseEndAppendage);
            hash = AddHash(hash, subdData.StartAppendagePoint);
            hash = AddHash(hash, subdData.EndAppendagePoint);
            hash = AddHash(hash, subdData.IsLeftSideSubducting);
            hash = AddHash(hash, subdData.ConvergenceRate);
            hash = AddHash(hash, subdData.RollbackRate);
            hash = AddHash(hash, subdData.TrenchParallelRate);
            hash = AddHash(hash, subdData.OverridingCompressionCoupling);
            hash = AddHash(hash, subdData.InfluenceWidth);
            hash = AddHash(hash, subdData.MaxInfluence);

            IReadOnlyList<EdgePolylinePoint> points = subdData.GetPolylinePoints();
            hash = AddHash(hash, points?.Count ?? 0);
            if (points == null) {
                return hash;
            }

            for (int index = 0; index < points.Count; index++) {
                EdgePolylinePoint point = points[index];
                hash = AddHash(hash, point.CellCentre);
                hash = AddHash(hash, (int)point.Kind);
                hash = AddHash(hash, point.AnchorCellIndex);
                hash = AddHash(hash, point.UseLocalMargin);
                hash = AddHash(hash, point.LocalMarginKm);
            }

            return hash;
        }

        static int AddHash(int current, string value) {
            return unchecked(current * 31 + (value?.GetHashCode() ?? 0));
        }

        static int AddHash(int current, bool value) {
            return unchecked(current * 31 + (value ? 1 : 0));
        }

        static int AddHash(int current, int value) {
            return unchecked(current * 31 + value);
        }

        static int AddHash(int current, double value) {
            return unchecked(current * 31 + BitConverter.DoubleToInt64Bits(value).GetHashCode());
        }

        static int AddHash(int current, Double3 value) {
            current = AddHash(current, value.x);
            current = AddHash(current, value.y);
            return AddHash(current, value.z);
        }

        static string FormatTrenchSide(SubductionZoneTrenchSide side) {
            return side == SubductionZoneTrenchSide.Left
                ? "Left Of Trench Direction"
                : "Right Of Trench Direction";
        }

        static string FormatBoundaryRegime(SubductionZoneBoundaryRegime regime) {
            return regime switch {
                SubductionZoneBoundaryRegime.Subduction => "Subduction",
                SubductionZoneBoundaryRegime.CollisionLike => "Collision-Like",
                _ => "Ambiguous"
            };
        }

        static string FormatResolvedRole(SubductionZoneResolvedRole role) {
            return role switch {
                SubductionZoneResolvedRole.Downgoing => "Downgoing",
                SubductionZoneResolvedRole.Overriding => "Overriding",
                SubductionZoneResolvedRole.CollisionLike => "Collision-Like",
                _ => "Ambiguous"
            };
        }

        static string FormatDominantBasement(SubductionZoneDominantBasement basement) {
            return basement switch {
                SubductionZoneDominantBasement.Oceanic => "Mostly Oceanic",
                SubductionZoneDominantBasement.Continental => "Mostly Continental",
                SubductionZoneDominantBasement.Mixed => "Mixed",
                _ => "Unknown"
            };
        }

        Double3 GetSuggestedAppendagePoint(SubductionZoneData data, bool isStart) {
            List<Double3> corePoints = data.GetCorePointCentres();
            if (corePoints == null || corePoints.Count == 0) return Double3.forward;
            if (corePoints.Count == 1) return corePoints[0];

            int anchorIndex = isStart ? 0 : corePoints.Count - 1;
            int neighborIndex = isStart ? 1 : corePoints.Count - 2;

            Double3 anchor = corePoints[anchorIndex];
            Double3 neighbor = corePoints[neighborIndex];
            Double3 tangent = anchor - neighbor * Double3.Dot(anchor, neighbor);
            if (tangent.sqrMagnitude < Double3.kEpsilon) tangent = anchor;

            return (anchor + tangent.normalized * 0.1).normalized;
        }

        List<Feature> GetAnchorEligibleFeatures(FeaturesManager manager) {
            var result = new List<Feature>();
            if (manager == null) return result;

            foreach (var root in manager.Features) {
                CollectAnchorEligibleFeatures(root, result);
            }

            return result;
        }

        void CollectAnchorEligibleFeatures(Feature feature, List<Feature> results) {
            if (feature == null) return;

            if (feature.HasGeometry || HasGeometryDescendants(feature)) {
                results.Add(feature);
            }

            if (feature.Children == null) return;
            foreach (var child in feature.Children) {
                CollectAnchorEligibleFeatures(child, results);
            }
        }

        bool HasGeometryDescendants(Feature feature) {
            if (feature?.Children == null) return false;
            foreach (var child in feature.GetAllDescendants()) {
                if (child.HasGeometry) return true;
            }

            return false;
        }

        List<int> GetAnchorEligibleBoundaryCells(Feature feature, int resolution) {
            if (feature?.EdgeData == null || string.IsNullOrEmpty(feature.EdgeData.AnchorFeatureID)) {
                return new List<int>();
            }

            FeaturesManager manager = FeaturesManager.Instance;
            Feature anchorFeature = manager?.FindFeatureById(feature.EdgeData.AnchorFeatureID);
            if (anchorFeature == null) {
                return new List<int>();
            }

            return FeatureDataCache.GetPrimaryBoundaryLoopForFeatureOrDescendants(anchorFeature, resolution) ?? new List<int>();
        }

        #endregion
    }
}
