using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing geometry feature inspector and editing controls.
    /// Handles Craton, ContinentalCrust, and OceanicCrust features.
    /// </summary>
    public partial class FeatureInspectorWindow {

        #region Selected Feature Section

        /// <summary>
        /// Draws the selected feature inspector section.
        /// </summary>
        void DrawSelectedFeatureSection() {
            if (SelectedFeature == null && !State.HasSelection) return;

            var selectedFeatureFoldout = State.GetFoldout("i_selectedFeature", true);
            string headerText = State.IsMultiSelection ? "Selected Features" : "Selected Feature";
            selectedFeatureFoldout = EditorGUILayout.Foldout(selectedFeatureFoldout, headerText, true, EditorStyles.foldoutHeader);
            State.SetFoldout("i_selectedFeature", selectedFeatureFoldout);
            if (!selectedFeatureFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            if (State.IsMultiSelection) {
                DrawMultiSelectionSection();
                EditorGUI.indentLevel--;
                return;
            }

            if (SelectedFeature == null) {
                EditorGUI.indentLevel--;
                return;
            }

            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                EditorGUILayout.HelpBox("FeaturesManager not found in scene.", MessageType.Warning);
                if (GUILayout.Button("Create FeaturesManager")) {
                    var go = new GameObject("FeaturesManager");
                    go.AddComponent<FeaturesManager>();
                    Undo.RegisterCreatedObjectUndo(go, "Create FeaturesManager");
                }
                EditorGUI.indentLevel--;
                return;
            }

            if (SelectedFeature == null) {
                EditorGUILayout.HelpBox("No feature selected. Select a feature from the list below or create a new one.", MessageType.Info);

                DrawCreateFeatureSection();
            } else {
                // Route edge features to their own inspector
                if (SelectedFeature.IsEdgeFeature) {
                    DrawEdgeFeatureInspectorSection(SelectedFeature);
                    EditorGUI.indentLevel--;
                    return;
                }

                DrawFeatureInspector(SelectedFeature);
                DrawHierarchySection(SelectedFeature);

                EditorGUILayout.Space(5);

                // Only show geometry operations for geometry features (not drivers)
                bool isGeometry = IsGeometryFeature(SelectedFeature);
                bool isDriver = IsDriverFeature(SelectedFeature);
                bool canSeedSubduction = CanSeedSubductionZones(SelectedFeature);

                if (isDriver) {
                    // Show driver-specific controls when a driver feature is selected
                    EditorGUILayout.Space(10);
                    DrawSelectedDriverControls();
                } else if (isGeometry) {
                    DrawFeatureMoveControls(SelectedFeature);

                    EditorGUILayout.Space(10);

                    // Growth controls
                    State.GrowthRandomness = EditorGUILayout.Slider(
                        new GUIContent(
                            "Growth Randomness",
                            "Controls how much the ring-based grow/shrink operations wander along the current cell footprint. 0 follows the most regular ring; 1 allows a random walk across eligible cell rings."),
                        State.GrowthRandomness,
                        0f,
                        1f);

                    EditorGUILayout.Space(10);

                    // Boundary Operations
                    EditorGUILayout.LabelField("Boundary Operations", EditorStyles.boldLabel);
                    State.BoundaryRadius = EditorGUILayout.IntSlider(
                        new GUIContent(
                            "Radius (cell rings)",
                            "Adds or removes this many rings around the selected feature's current cell footprint. This pass keeps the existing ring-based behavior; it does not move authored polygon vertices directly."),
                        State.BoundaryRadius,
                        1,
                        25);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button(new GUIContent("Shrink", "Remove eligible cell rings from the selected direct geometry feature and rebuild its normalized spherical polygon footprint."), GUILayout.ExpandWidth(true))) {
                        if (FeatureOperations.ShrinkFeatureRing(SelectedFeature, State.BoundaryRadius, State.GrowthRandomness, _planetSettings)) {
                            State.StatsCache.MarkDirty();
                            ApplyChangesIfAuto();
                            SceneView.RepaintAll();
                        }
                    }
                    if (GUILayout.Button(new GUIContent("Grow", "Add eligible cell rings to the selected direct geometry feature and rebuild its normalized spherical polygon footprint."), GUILayout.ExpandWidth(true))) {
                        if (FeatureOperations.GrowFeatureRing(SelectedFeature, State.BoundaryRadius, State.GrowthRandomness, _planetSettings)) {
                            State.StatsCache.MarkDirty();
                            ApplyChangesIfAuto();
                            SceneView.RepaintAll();
                        }
                    }
                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.Space(5);

                    // Selection Operations
                    EditorGUILayout.LabelField("Selection Operations", EditorStyles.boldLabel);
                    bool hasSelection = _currentSelectionCells != null && _currentSelectionCells.Count > 0;
                    EditorGUI.BeginDisabledGroup(!hasSelection);
                    State.SelectionRadius = EditorGUILayout.IntSlider(
                        new GUIContent(
                            "Radius (cell rings)",
                            "Adds or removes the current selected-region cells plus this many neighboring rings from the selected feature footprint."),
                        State.SelectionRadius,
                        1,
                        25);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button(new GUIContent("Shrink", "Remove the selected-region cells and neighboring rings from the selected feature footprint."), GUILayout.ExpandWidth(true))) {
                        if (FeatureOperations.ShrinkFromSelection(SelectedFeature, _currentSelectionCells, State.SelectionRadius, State.GrowthRandomness, _planetSettings)) {
                            State.StatsCache.MarkDirty();
                            ApplyChangesIfAuto();
                            SceneView.RepaintAll();
                        }
                    }
                    if (GUILayout.Button(new GUIContent("Grow", "Add the selected-region cells and neighboring rings to the selected feature footprint."), GUILayout.ExpandWidth(true))) {
                        if (FeatureOperations.GrowFromSelection(SelectedFeature, _currentSelectionCells, State.SelectionRadius, State.GrowthRandomness, _planetSettings)) {
                            State.StatsCache.MarkDirty();
                            ApplyChangesIfAuto();
                            SceneView.RepaintAll();
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                    EditorGUI.EndDisabledGroup();
                    if (!hasSelection) {
                        EditorGUILayout.LabelField("(Select cells using Interaction tools)", EditorStyles.miniLabel);
                    }

                    EditorGUILayout.Space(5);
                }

                if (!isDriver && canSeedSubduction) {
                    EditorGUILayout.Space(10);
                    DrawSeedSubductionZonesSection(SelectedFeature);
                }

                EditorGUILayout.Space();

                State.ApplyChangesAutomatically = EditorGUILayout.Toggle(
                    new GUIContent("Apply Changes Automatically", "When enabled, any change to the feature automatically applies changes."),
                    State.ApplyChangesAutomatically);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Apply Changes")) {
                    ApplyChangesToFeature(SelectedFeature, "Apply Feature Changes");
                }
                if (GUILayout.Button("Delete Feature")) {
                    if (EditorUtility.DisplayDialog("Delete Feature", $"Are you sure you want to delete feature {SelectedFeature.ID}?", "Delete", "Cancel")) {
                        Undo.RecordObject(featuresManager, "Delete Feature");
                        featuresManager.RemoveFeature(SelectedFeature);
                        _interactionController?.ClearSelectedFeature();
                        EditorUtility.SetDirty(featuresManager);
                        SceneView.RepaintAll();
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// Checks if the feature is a geometry feature that has cells/polygons.
        /// </summary>
        bool IsGeometryFeature(Feature feature) {
            if (feature == null) return false;
            return feature.Type.HasGeometry();
        }

        bool CanSeedSubductionZones(Feature feature) {
            if (feature == null) return false;

            int resolution = _planetSettings?.GetResolution() ?? PlanetSettings.GetInstance()?.GetResolution() ?? 3;
            var cells = FeatureDataCache.GetCellCollectionForFeatureOrDescendants(feature, resolution);
            return cells?.Set != null && cells.Set.Count > 0;
        }

        void DrawSeedSubductionZonesSection(Feature feature) {
            EditorGUILayout.LabelField("Boundary Seeding", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Create a few anchored subduction-zone segments around this feature's resolved perimeter. Plates use the union of geometry descendants.",
                MessageType.None);

            State.SeedSubductionCoverage = EditorGUILayout.Slider(
                new GUIContent("Coverage", "Approximate fraction of the perimeter to cover with seeded subduction segments."),
                State.SeedSubductionCoverage, 0.1f, 0.9f);
            State.SeedSubductionProvinceCount = EditorGUILayout.IntSlider(
                new GUIContent("Provinces", "How many separate subduction provinces to distribute around the perimeter."),
                State.SeedSubductionProvinceCount, 1, 8);
            State.SeedSubductionMarginKm = EditorGUILayout.Slider(
                new GUIContent("Margin Offset (km)", "Positive offsets the trench outward from the anchor boundary."),
                State.SeedSubductionMarginKm, -300f, 300f);

            if (GUILayout.Button("Seed Subduction Zones", GUILayout.Height(26))) {
                int created = FeatureOperations.SeedSubductionZonesAroundFeature(
                    feature,
                    new FeatureOperations.SeedSubductionSettings(
                        State.SeedSubductionCoverage,
                        State.SeedSubductionProvinceCount,
                        State.SeedSubductionMarginKm),
                    _planetSettings);

                if (created > 0) {
                    State.StatsCache.MarkDirty();
                    Debug.Log($"Seeded {created} subduction zone(s) around feature {feature.ID}.");
                }
            }
        }

        #endregion

        #region Feature Inspector

        /// <summary>
        /// Draws the inspector for a specific feature.
        /// </summary>
        void DrawFeatureInspector(Feature feature) {
            EditorGUILayout.LabelField("ID:", feature.ID);

            EditorGUI.BeginChangeCheck();
            feature.Type = (FeatureType)EditorGUILayout.EnumPopup("Type", feature.Type);
            feature.TemporalRange.StartTimestamp = EditorGUILayout.DoubleField("Start Time (Ma)", feature.TemporalRange.StartTimestamp);
            feature.TemporalRange.EndTimestamp = EditorGUILayout.DoubleField("End Time (Ma)", feature.TemporalRange.EndTimestamp);

            if (EditorGUI.EndChangeCheck()) {
                EditorUtility.SetDirty(FeaturesManager.Instance);
                ApplyChangesIfAuto();
            }

            if (feature.Type.HasGeometry()) {
                // ── Fill Color ────────────────────────────────────────────────────
                EditorGUI.BeginChangeCheck();
                bool newUseFill = EditorGUILayout.ToggleLeft("Fill Color", feature.UseFillColor, EditorStyles.boldLabel);
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, "Toggle Feature Fill Color");
                    feature.UseFillColor = newUseFill;
                    ApplyChangesIfAuto();
                }

                if (feature.UseFillColor) {
                    EditorGUI.indentLevel++;
                    EditorGUI.BeginChangeCheck();
                    var newFillColor = EditorGUILayout.ColorField(GUIContent.none, feature.FillColor);
                    if (EditorGUI.EndChangeCheck()) {
                        Undo.RecordObject(FeaturesManager.Instance, "Change Feature Fill Color");
                        feature.FillColor = newFillColor;
                        ApplyChangesIfAuto();
                    }
                    EditorGUI.indentLevel--;
                } else {
                    using (new EditorGUI.DisabledScope(true)) {
                        EditorGUI.indentLevel++;
                        EditorGUILayout.LabelField("(None — fill hidden)");
                        EditorGUI.indentLevel--;
                    }
                }

                // ── Border Color ──────────────────────────────────────────────────
                EditorGUI.BeginChangeCheck();
                bool newUseBorder = EditorGUILayout.ToggleLeft("Border Color", feature.UseBorderColor, EditorStyles.boldLabel);
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(FeaturesManager.Instance, "Toggle Feature Border Color");
                    feature.UseBorderColor = newUseBorder;
                    ApplyChangesIfAuto();
                }

                if (feature.UseBorderColor) {
                    EditorGUI.indentLevel++;
                    EditorGUI.BeginChangeCheck();
                    var newBorderColor = EditorGUILayout.ColorField(GUIContent.none, feature.BorderColor);
                    if (EditorGUI.EndChangeCheck()) {
                        Undo.RecordObject(FeaturesManager.Instance, "Change Feature Border Color");
                        feature.BorderColor = newBorderColor;
                        ApplyChangesIfAuto();
                    }

                    EditorGUI.BeginChangeCheck();
                    var newBorderContourMode = (FeatureBorderContourMode)EditorGUILayout.EnumPopup(
                        new GUIContent(
                            "Border Contour",
                            "Chooses which band of the resolved boundary corridor is rendered. Inner uses the inward half, Centre spans the full corridor, and Outer uses the outward half while still following the same hex-grid perimeter."),
                        feature.BorderContourMode);
                    if (EditorGUI.EndChangeCheck()) {
                        Undo.RecordObject(FeaturesManager.Instance, "Change Feature Border Contour");
                        feature.BorderContourMode = newBorderContourMode;
                        ApplyChangesIfAuto();
                    }

                    EditorGUILayout.HelpBox(
                        "Inner uses the inward half of the boundary corridor, Centre spans the full corridor, and Outer uses the outward half. All modes follow the same hex-grid contour path.",
                        MessageType.None);
                    EditorGUI.indentLevel--;
                } else {
                    using (new EditorGUI.DisabledScope(true)) {
                        EditorGUI.indentLevel++;
                        EditorGUILayout.LabelField("(None — border hidden)");
                        EditorGUI.indentLevel--;
                    }
                }
            }

            EditorGUILayout.Space(5);

            // Feature Info section - show dirty indicator if stats are stale
            string infoLabel = State.StatsCache.IsDirty ? "Feature Info (outdated)" : "Feature Info";
            EditorGUILayout.LabelField(infoLabel, EditorStyles.boldLabel);

            // Refresh cache if needed (different feature or first time)
            if (State.StatsCache.CachedFeatureId != feature.ID) {
                RefreshFeatureStats(feature);
            }

            // Cells row with refresh button
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Cells:", State.StatsCache.CellCount.ToString("N0"));
            if (GUILayout.Button(State.StatsCache.IsDirty ? "↻*" : "↻", GUILayout.Width(30))) RefreshFeatureStats(feature);
            EditorGUILayout.EndHorizontal();

            // Area row with refresh button
            double earthPercent = State.StatsCache.AreaKm2 / 510.1e6 * 100;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Area:", $"{State.StatsCache.AreaKm2:N0} km² ({earthPercent:F2}% of Earth)");
            if (GUILayout.Button(State.StatsCache.IsDirty ? "↻*" : "↻", GUILayout.Width(30))) RefreshFeatureStats(feature);
            EditorGUILayout.EndHorizontal();

            // Polygons row with refresh button
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Polygons:", State.StatsCache.PolygonCount.ToString());
            if (GUILayout.Button(State.StatsCache.IsDirty ? "↻*" : "↻", GUILayout.Width(30))) RefreshFeatureStats(feature);
            EditorGUILayout.EndHorizontal();

            bool isActive = feature.TemporalRange.IsActiveAtTime(State.TimelineValue);
            EditorGUILayout.LabelField("Status:", isActive ? "Active" : "Inactive");

            // Draw FeatureObject-specific settings if available
            DrawFeatureObjectSettings(feature);
        }

        /// <summary>
        /// Refreshes cached feature statistics.
        /// </summary>
        void RefreshFeatureStats(Feature feature) {
            int resolution = _planetSettings?.GetResolution() ?? 4;
            State.StatsCache.Update(feature, resolution);
        }

        /// <summary>
        /// Draws the FeatureObject visualization settings for a feature.
        /// </summary>
        void DrawFeatureObjectSettings(Feature feature) {
            var featureObject = GetFeatureObject(feature.ID);
            if (featureObject == null) {
                EditorGUILayout.HelpBox("FeatureObject not active. Feature may not be visible at current time.", MessageType.Info);
                return;
            }

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Visualization Settings", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();

            feature.UsePlanetSettings = EditorGUILayout.Toggle(new GUIContent("Use Planet Settings", "When enabled, uses the color mode from PlanetSettings instead of the local setting."), feature.UsePlanetSettings);

            var serializedObject = new SerializedObject(featureObject);
            serializedObject.Update();
            var meshModeProp = serializedObject.FindProperty("_meshMode");
            EditorGUILayout.PropertyField(meshModeProp, new GUIContent("Mesh Mode", "How the mesh is generated. Cells draws directed edge bands plus the feature perimeter ribbon. RawPolygons keeps the same canonical fill and perimeter ribbon colors but omits the internal cell-edge bands."));
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.HelpBox(
                "Cells mode shows directed edge bands plus the perimeter ribbon. RawPolygons keeps the same fill and perimeter ribbon semantics, but omits the internal cell-edge bands as a visualization simplification.",
                MessageType.None);

            // Only show color mode dropdown if not using planet settings
            using (new EditorGUI.DisabledGroupScope(feature.UsePlanetSettings)) {
                feature.CellColorMode = GridColorModeEditorGUI.DrawSelectablePopup(
                    new GUIContent(
                        "Cell Color Mode",
                        "Method for determining cell colors when not using planet settings. Placeholder legacy modes are hidden because they no longer have a canonical authored implementation."),
                    feature.CellColorMode);
            }

            feature.EdgeColorMode = (PlanetMeshSettings.EdgeColorMode)EditorGUILayout.EnumPopup(new GUIContent("Edge Color Mode", "Method for determining edge colors between cells."), feature.EdgeColorMode);
            feature.PerimeterRibbonWidthFraction = EditorGUILayout.Slider(
                new GUIContent(
                    "Perimeter Ribbon Width",
                    "Display/readability width for the authored perimeter ribbon around this feature footprint, expressed as a fraction of current cell size. Shared internal cell-edge band width is controlled globally in the Visualization window."),
                feature.PerimeterRibbonWidthFraction,
                0.01f,
                0.5f);
            EditorGUILayout.HelpBox(
                "Perimeter Ribbon Width changes only this feature's outer ribbon. Shared internal directed edge bands use the Visualization window's shared band count and per-band width.",
                MessageType.None);

            if (EditorGUI.EndChangeCheck()) {
                FeaturesManager featuresManager = FeaturesManager.Instance;
                EditorUtility.SetDirty(featuresManager);
                EditorUtility.SetDirty(featureObject);

                // Route inspector visualization rebuilds through FeaturesManager so edit mode
                // and play mode share the same feature refresh ownership after the border cutover.
                if (featuresManager != null) {
                    featuresManager.UpdateFeatureVisualization(feature.ID);
                    SceneView.RepaintAll();
                }
            }
        }

        #endregion

        /// <summary>
        /// Applies changes to the feature, handling undo, dirty flags, and visualization updates.
        /// </summary>
        void ApplyChangesToFeature(Feature feature, string undoName) {
            if (feature == null) return;

            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;

            Undo.RecordObject(featuresManager, undoName);

            // Also record undo for the FeatureObject to capture visualization settings
            var featureObject = GetFeatureObject(feature.ID);
            if (featureObject != null) {
                Undo.RecordObject(featureObject, undoName);
                EditorUtility.SetDirty(featureObject);
            }

            featuresManager.NotifyFeatureModified(feature.ID);
            EditorUtility.SetDirty(featuresManager);
            SceneView.RepaintAll();

            // Only log if explicit (not auto)
            if (undoName == "Apply Feature Changes") {
                 Debug.Log($"Applied changes to feature {feature.ID}");
            }
        }

        #region Apply Changes Helper

        /// <summary>
        /// Applies changes if auto-apply is enabled.
        /// </summary>
        void ApplyChangesIfAuto() {
            if (!State.ApplyChangesAutomatically || SelectedFeature == null) return;
            ApplyChangesToFeature(SelectedFeature, "Auto Apply Feature Changes");
        }

        #endregion

        #region Create Feature Section
        
        /// <summary>
        /// Draws the categorized feature creation section.
        /// </summary>
        void DrawCreateFeatureSection() {
            var createFeatureFoldout = State.GetFoldout("i_createFeature", true);
            createFeatureFoldout = EditorGUILayout.Foldout(createFeatureFoldout, "Create Feature", true, EditorStyles.foldoutHeader);
            State.SetFoldout("i_createFeature", createFeatureFoldout);
            if (!createFeatureFoldout) return;
            
            EditorGUI.indentLevel++;
            EditorGUILayout.Space(3);
            
            // Geometry Features
            EditorGUILayout.LabelField("Geometry", EditorStyles.miniBoldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Craton", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.Craton);
            if (GUILayout.Button("Continental", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.ContinentalCrust);
            if (GUILayout.Button("Oceanic", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.OceanicCrust);
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(3);
            
            // Container Features
            EditorGUILayout.LabelField("Container", EditorStyles.miniBoldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Plate", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.Plate);
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(3);
            
            // Driver Features
            EditorGUILayout.LabelField("Drivers", EditorStyles.miniBoldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Rotation", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.RotationalAxisDriver);
            if (GUILayout.Button("Point", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.PointVelocityDriver);
            if (GUILayout.Button("Trench", GUILayout.Height(24))) CreateFeatureOfType(FeatureType.TrenchVelocityDriver);
            EditorGUILayout.EndHorizontal();
            
            EditorGUI.indentLevel--;
        }
        
        /// <summary>
        /// Creates a feature of a specific type.
        /// </summary>
        void CreateFeatureOfType(FeatureType type) {
            var newFeature = FeatureOperations.CreateNewFeature(type, State.TimelineValue, _interactionController, _planetSettings);
            if (newFeature != null) {
                _interactionController?.SetSelectedFeature(newFeature);
                State.SetFoldout("i_selectedFeature", true);
                SceneView.RepaintAll();
            }
        }
        
        #endregion

        #region Hierarchy Section
        
        /// <summary>
        /// Draws the hierarchy management section for a feature.
        /// </summary>
        void DrawHierarchySection(Feature feature) {
            var hierarchyFoldout = State.GetFoldout("i_hierarchy", true);
            hierarchyFoldout = EditorGUILayout.Foldout(hierarchyFoldout, "Hierarchy", true, EditorStyles.foldoutHeader);
            State.SetFoldout("i_hierarchy", hierarchyFoldout);
            if (!hierarchyFoldout) return;
            
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;
            
            EditorGUI.indentLevel++;
            EditorGUILayout.Space(3);
            
            // Show current parent
            var currentParent = featuresManager.GetParent(feature);
            EditorGUILayout.LabelField("Parent:", currentParent != null ? $"{currentParent.Type} ({currentParent.ID.Substring(0, 8)}...)" : "(Root)");
            
            // Build list of potential parents (all features except this one and its descendants)
            var allFeatures = new List<Feature>();
            foreach (var root in featuresManager.Features) {
                FeatureWindowHelpers.CollectAllFeatures(root, allFeatures);
            }
            
            // Filter out self and descendants
            var descendants = feature.GetAllDescendants();
            var potentialParents = allFeatures.Where(f => f.ID != feature.ID && !descendants.Contains(f)).ToList();
            
            // Create dropdown options
            var options = new List<string> { "(None - Make Root)" };
            options.AddRange(potentialParents.Select(f => $"{f.Type}: {f.ID.Substring(0, 8)}..."));
            
            // Find current selection index
            int currentIndex = 0;
            if (currentParent != null) {
                var parentIdx = potentialParents.FindIndex(f => f.ID == currentParent.ID);
                if (parentIdx >= 0) currentIndex = parentIdx + 1; // +1 for "(None)" option
            }
            
            EditorGUI.BeginChangeCheck();
            int newIndex = EditorGUILayout.Popup("Set Parent", currentIndex, options.ToArray());
            if (EditorGUI.EndChangeCheck() && newIndex != currentIndex) {
                Undo.RecordObject(featuresManager, "Change Feature Parent");
                Feature newParent = newIndex == 0 ? null : potentialParents[newIndex - 1];
                featuresManager.SetParent(feature, newParent);
                EditorUtility.SetDirty(featuresManager);
                SceneView.RepaintAll();
            }
            
            // Quick buttons for parent
            EditorGUILayout.BeginHorizontal();
            
            // Move to Grandparent (unnest one level)
            var grandparent = currentParent != null ? featuresManager.GetParent(currentParent) : null;
            EditorGUI.BeginDisabledGroup(currentParent == null);
            if (GUILayout.Button("↑ To Grandparent")) {
                Undo.RecordObject(featuresManager, "Move Feature to Grandparent");
                featuresManager.SetParent(feature, grandparent); // grandparent can be null (makes it root)
                EditorUtility.SetDirty(featuresManager);
                SceneView.RepaintAll();
            }
            
            if (GUILayout.Button("Make Root")) {
                Undo.RecordObject(featuresManager, "Make Feature Root");
                featuresManager.SetParent(feature, null);
                EditorUtility.SetDirty(featuresManager);
                SceneView.RepaintAll();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            
            EditorGUILayout.Space(5);

            // Sibling Order controls
            EditorGUILayout.LabelField("Order", EditorStyles.boldLabel);
            
            // Get siblings list and current position
            var siblings = FeatureWindowHelpers.GetSiblingsList(feature, currentParent, featuresManager);
            int siblingIndex = siblings.IndexOf(feature);
            int siblingCount = siblings.Count;
            
            EditorGUILayout.LabelField($"Position: {siblingIndex + 1} of {siblingCount}");
            
            EditorGUILayout.BeginHorizontal();
            
            // Move to First
            EditorGUI.BeginDisabledGroup(siblingIndex <= 0);
            if (GUILayout.Button("⇤", GUILayout.Width(30), GUILayout.Height(22))) {
                Undo.RecordObject(featuresManager, "Move Feature to First");
                FeatureWindowHelpers.MoveFeatureToPosition(feature, currentParent, 0, featuresManager);
                EditorUtility.SetDirty(featuresManager);
                SceneView.RepaintAll();
            }
            EditorGUI.EndDisabledGroup();
            
            // Move Up
            EditorGUI.BeginDisabledGroup(siblingIndex <= 0);
            if (GUILayout.Button("↑ Up", GUILayout.Height(22))) {
                Undo.RecordObject(featuresManager, "Move Feature Up");
                FeatureWindowHelpers.MoveFeatureToPosition(feature, currentParent, siblingIndex - 1, featuresManager);
                EditorUtility.SetDirty(featuresManager);
                SceneView.RepaintAll();
            }
            EditorGUI.EndDisabledGroup();
            
            // Move Down
            EditorGUI.BeginDisabledGroup(siblingIndex >= siblingCount - 1);
            if (GUILayout.Button("↓ Down", GUILayout.Height(22))) {
                Undo.RecordObject(featuresManager, "Move Feature Down");
                FeatureWindowHelpers.MoveFeatureToPosition(feature, currentParent, siblingIndex + 1, featuresManager);
                EditorUtility.SetDirty(featuresManager);
                SceneView.RepaintAll();
            }
            EditorGUI.EndDisabledGroup();
            
            // Move to Last
            EditorGUI.BeginDisabledGroup(siblingIndex >= siblingCount - 1);
            if (GUILayout.Button("⇥", GUILayout.Width(30), GUILayout.Height(22))) {
                Undo.RecordObject(featuresManager, "Move Feature to Last");
                FeatureWindowHelpers.MoveFeatureToPosition(feature, currentParent, siblingCount - 1, featuresManager);
                EditorUtility.SetDirty(featuresManager);
                SceneView.RepaintAll();
            }
            EditorGUI.EndDisabledGroup();
            
            EditorGUILayout.EndHorizontal();
            
            // Show children count
            if (feature.Children != null && feature.Children.Count > 0) {
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Children:", feature.Children.Count.ToString());
            }
            
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(5);
        }

        #endregion
    }
}
