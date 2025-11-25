using System;
using Basanos.ICS.Editor.Overlay;
using Basanos.ICS.Editor.UI;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Projection;
using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.Runtime;
using Basanos.Runtime.Selection;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Editor window for ICS tools and visualization.
    /// Provides probing tools for both dual (hexagonal) and primal (triangular) grids.
    /// </summary>
    public class ICSToolsWindow : EditorWindow {
        private ICSProbeController _probeController;
        private Vector2 _scrollPos;

        [MenuItem("Tools/Basanos/ICS Tools")]
        public static void ShowWindow() {
            var window = GetWindow<ICSToolsWindow>("ICS Tools");
            window.minSize = new Vector2(350, 500);
            window.Show();
        }

        private void OnEnable() {
            _probeController = new ICSProbeController();
            SelectionStateInitializer.EnsureInitialized();
            SyncResolutionWithPlanetSettings();
            SelectionOverlayDrawer.SetEnabled(ICSEditorPreferences.EnableOverlay);
            SelectionOverlayDrawer.OnSphereClicked += HandleSphereClick;
            SelectionOverlayDrawer.OnPlaneClicked += HandlePlaneClick;
        }

        private void OnDisable() {
            SelectionOverlayDrawer.SetEnabled(false);
            SelectionOverlayDrawer.OnSphereClicked -= HandleSphereClick;
            SelectionOverlayDrawer.OnPlaneClicked -= HandlePlaneClick;
        }

        private void OnGUI() {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawAllSections();

            EditorGUILayout.EndScrollView();
        }

        /// <summary>
        /// Draws all UI sections.
        /// </summary>
        private void DrawAllSections() {
            ICSToolsWindowUI.DrawHeader();
            DrawEnableSelectionSection();
            DrawViewSettings();
            DrawSelectionTypeSection();
            DrawCellProbeSection();
            DrawErrorMessages();
            DrawVisualizationSettings();
            DrawIcosahedronSection();
            DrawCacheManagementSection();
        }

        /// <summary>
        /// Draws the enable selection checkbox section.
        /// </summary>
        private void DrawEnableSelectionSection() {
            bool newEnabled = ICSToolsWindowUI.DrawEnableSelectionCheckbox(SelectionState.IsEnabled);
            if (newEnabled != SelectionState.IsEnabled) {
                SelectionState.SetEnabled(newEnabled);
                SceneView.RepaintAll();
            }
        }

        /// <summary>
        /// Draws the view settings section (ViewMode, CellType, Resolution, Radius).
        /// </summary>
        private void DrawViewSettings() {
            EditorGUILayout.LabelField("View Settings", EditorStyles.boldLabel);
            
            var newViewMode = ICSToolsWindowUI.DrawViewModeSelector(SelectionState.ProjectionType);
            if (newViewMode != SelectionState.ProjectionType) {
                SelectionState.ProjectionType = newViewMode;
            }
            
            var newCellType = ICSToolsWindowUI.DrawCellTypeSelector(SelectionState.EntityType);
            bool cellTypeChanged = newCellType != SelectionState.EntityType;
            if (cellTypeChanged) {
                SelectionState.EntityType = newCellType;
                
                // If cell type changed and we have a valid probe, update the probe
                if (_probeController.HasValidProbe) _probeController.UpdateProbe(false);
            }
            
            EditorGUILayout.Space(5);
            
            var (resolution, radius) = ICSToolsWindowUI.DrawGridSettings(SelectionState.Resolution, SelectionState.Radius);
            bool resolutionChanged = resolution != SelectionState.Resolution;
            SelectionState.Resolution = resolution;
            SelectionState.Radius = radius;
            
            // Sync resolution changes back to PlanetMeshSettings
            if (resolutionChanged) SyncResolutionToPlanetSettings(resolution);
            
            // Show central meridian offset only for Projection view mode
            if (SelectionState.ProjectionType == ProjectionType.Mollweide) {
                double newOffset = EditorGUILayout.DoubleField("Central Meridian Offset", SelectionState.CentralMeridianOffset);
                if (newOffset != SelectionState.CentralMeridianOffset) {
                    SelectionState.CentralMeridianOffset = newOffset;
                }
            }
            
            EditorGUILayout.Space();
        }

        /// <summary>
        /// Draws the selection type section (Single or Growth).
        /// </summary>
        private void DrawSelectionTypeSection() {
            EditorGUILayout.LabelField("Selection Type", EditorStyles.boldLabel);
            
            bool newIsSingle = ICSToolsWindowUI.DrawCollectionTypeSelector(SelectionState.IsSingleCollection);
            SelectionState.IsSingleCollection = newIsSingle;
            
            // If Growth mode, show growth parameters
            if (!newIsSingle) {
                var (randomness, radius) = ICSToolsWindowUI.DrawGrowthSettings(SelectionState.GrowthRandomness, SelectionState.GrowthRadius);
                SelectionState.GrowthRandomness = randomness;
                SelectionState.GrowthRadius = radius;
            }
            
            EditorGUILayout.Space();
        }

        /// <summary>
        /// Draws the visualization settings section.
        /// </summary>
        private void DrawVisualizationSettings() {
            bool newOverlay = ICSToolsWindowUI.DrawVisualizationSettings(ICSEditorPreferences.EnableOverlay);
            if (newOverlay != ICSEditorPreferences.EnableOverlay) {
                ICSEditorPreferences.EnableOverlay = newOverlay;
                SelectionOverlayDrawer.SetEnabled(newOverlay);
            }
            
            DrawBrushSettings();
        }

        /// <summary>
        /// Draws the cell probe section.
        /// </summary>
        private void DrawCellProbeSection() {
            ICSToolsWindowUI.DrawCellProbeHeader();
            
            var probeMode = (ICSProbeController.ProbeModeEnum)ICSEditorPreferences.ProbeMode;
            var newProbeMode = ICSToolsWindowUI.DrawProbeModeSelector(probeMode);
            ICSEditorPreferences.ProbeMode = (int)newProbeMode;
            
            DrawProbeModeInputs();
            DrawProbeButtons();
        }

        /// <summary>
        /// Draws the probe mode specific inputs.
        /// </summary>
        private void DrawProbeModeInputs() {
            var probeMode = (ICSProbeController.ProbeModeEnum)ICSEditorPreferences.ProbeMode;
            switch (probeMode) {
                case ICSProbeController.ProbeModeEnum.LatLon:
                    var (lat, lon) = ICSToolsWindowUI.DrawLatLonInputs(ICSEditorPreferences.ProbeLat, ICSEditorPreferences.ProbeLon);
                    ICSEditorPreferences.ProbeLat = lat;
                    ICSEditorPreferences.ProbeLon = lon;
                    break;

                case ICSProbeController.ProbeModeEnum.PackedIndex:
                    ICSEditorPreferences.PackedIndexInput = ICSToolsWindowUI.DrawPackedIndexInput(ICSEditorPreferences.PackedIndexInput);
                    break;

                case ICSProbeController.ProbeModeEnum.Address:
                    var (face, i, j, subIndex) = ICSToolsWindowUI.DrawAddressInputs(
                        ICSEditorPreferences.AddressFace,
                        ICSEditorPreferences.AddressI,
                        ICSEditorPreferences.AddressJ,
                        ICSEditorPreferences.AddressSubIndex,
                        SelectionState.Resolution
                    );
                    ICSEditorPreferences.AddressFace = face;
                    ICSEditorPreferences.AddressI = i;
                    ICSEditorPreferences.AddressJ = j;
                    ICSEditorPreferences.AddressSubIndex = subIndex;
                    break;
            }
        }

        /// <summary>
        /// Draws the brush settings.
        /// </summary>
        private void DrawBrushSettings() {
            var (showBrush, brushRadius) = ICSToolsWindowUI.DrawBrushSettings(ICSEditorPreferences.ShowBrush, ICSEditorPreferences.BrushRadius);
            bool brushChanged = showBrush != ICSEditorPreferences.ShowBrush || brushRadius != ICSEditorPreferences.BrushRadius;
            ICSEditorPreferences.ShowBrush = showBrush;
            ICSEditorPreferences.BrushRadius = brushRadius;
            
            // Update overlay drawer with new brush settings
            if (brushChanged) {
                SelectionOverlayDrawer.SetBrushSettings(showBrush, brushRadius);
            }
        }

        /// <summary>
        /// Draws the probe action buttons.
        /// </summary>
        private void DrawProbeButtons() {
            var (update, jump) = ICSToolsWindowUI.DrawProbeButtons();
            if (update) _probeController.UpdateProbe(false);
            if (jump) _probeController.UpdateProbe(true);
        }

        /// <summary>
        /// Draws error messages.
        /// </summary>
        private void DrawErrorMessages() {
            if (_probeController.HasError()) {
                ICSToolsWindowUI.DrawErrorMessage(_probeController.GetLastError());
            }
        }

        /// <summary>
        /// Draws the icosahedron initialization section.
        /// </summary>
        private void DrawIcosahedronSection() {
            if (ICSToolsWindowUI.DrawIcosahedronSection()) {
                Icosahedron.Initialize();
                Debug.Log("ICS: Icosahedron initialized");
            }
        }

        /// <summary>
        /// Draws the cache management section.
        /// </summary>
        private void DrawCacheManagementSection() {
            var (rebuild, clear) = ICSToolsWindowUI.DrawCacheManagementSection();
            if (rebuild) RebuildCache();
            if (clear) ClearAllCaches();
        }

        /// <summary>
        /// Rebuilds the cache for the current resolution.
        /// </summary>
        private void RebuildCache() {
            try {
                SubdividedIcosahedronBuilder.ClearCaches();
                Runtime.DualSubdividedIcosahedron.DualSubdividedIcosahedronBuilder.ClearCaches();
                
                SubdividedIcosahedron.EnsureResolution(SelectionState.Resolution);
                Runtime.DualSubdividedIcosahedron.DualSubdividedIcosahedron.EnsureResolution(SelectionState.Resolution);
                
                Debug.Log($"ICS: Cache rebuilt for resolution {SelectionState.Resolution}");
            } catch (System.Exception e) {
                Debug.LogError($"ICS: Failed to rebuild cache: {e.Message}");
            }
        }

        /// <summary>
        /// Clears all cached resolution data.
        /// </summary>
        private void ClearAllCaches() {
            SubdividedIcosahedronBuilder.ClearCaches();
            Runtime.DualSubdividedIcosahedron.DualSubdividedIcosahedronBuilder.ClearCaches();
            Debug.Log("ICS: All caches cleared");
        }

        /// <summary>
        /// Handles sphere clicks from the overlay drawer.
        /// </summary>
        private void HandleSphereClick(Double3 worldPosition) {
            _probeController.SetProbeFromWorldPosition(worldPosition, false);
            Repaint();
        }

        /// <summary>
        /// Handles Mollweide 2D mesh clicks from the overlay drawer.
        /// Converts 2D projection coordinates back to 3D world position.
        /// </summary>
        private void HandlePlaneClick(Double3 planePosition) {
            var vertex = MollweideProjection.FromPlanePosition(DualSubdividedIcosahedronBuilder.GetOrBuild(SelectionState.Resolution), planePosition, SelectionState.Radius);
            if (!vertex.HasValue) Debug.LogWarning($"ICS: Could not find vertex at position {planePosition} for mollweide");
            else {
                ICSEditorPreferences.ProbeMode = (int)ICSProbeController.ProbeModeEnum.Address;
                ICSEditorPreferences.AddressFace = vertex.Value.Face;
                ICSEditorPreferences.AddressI = vertex.Value.i;
                ICSEditorPreferences.AddressJ = vertex.Value.j;
                
                _probeController.UpdateProbe(false);
                Repaint();
            }
        }

        /// <summary>
        /// Synchronizes resolution from PlanetMeshSettings to SelectionState.
        /// </summary>
        private void SyncResolutionWithPlanetSettings() {
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>("Assets/Settings/PlanetMeshSettings.asset");
            if (meshSettings != null && SelectionState.Resolution != meshSettings.Resolution) {
                SelectionState.Resolution = meshSettings.Resolution;
            }
        }

        /// <summary>
        /// Synchronizes resolution changes back to PlanetMeshSettings.
        /// </summary>
        private void SyncResolutionToPlanetSettings(int resolution) {
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>("Assets/Settings/PlanetMeshSettings.asset");
            if (meshSettings != null && meshSettings.Resolution != resolution) {
                meshSettings.Resolution = resolution;
                EditorUtility.SetDirty(meshSettings);
            }
        }
    }
}
