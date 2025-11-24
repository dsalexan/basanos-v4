using System;
using Basanos.ICS.Editor.Overlay;
using Basanos.ICS.Editor.UI;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Projection;
using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.Runtime;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Editor window for ICS tools and visualization.
    /// Provides probing tools for both dual (hexagonal) and primal (triangular) grids.
    /// </summary>
    public class ICSToolsWindow : EditorWindow {
        private ICSProbeData _probeData;
        private ICSProbeController _probeController;
        private Vector2 _scrollPos;

        [MenuItem("Tools/Basanos/ICS Tools")]
        public static void ShowWindow() {
            var window = GetWindow<ICSToolsWindow>("ICS Tools");
            window.minSize = new Vector2(350, 500);
            window.Show();
        }

        private void OnEnable() {
            _probeData = new ICSProbeData();
            _probeController = new ICSProbeController(_probeData);
            SyncResolutionWithPlanetSettings();
            OverlayDrawer.SetEnabled(ICSEditorPreferences.EnableOverlay);
            OverlayDrawer.OnSphereClicked += HandleSphereClick;
            OverlayDrawer.OnPlaneClicked += HandlePlaneClick;
        }

        private void OnDisable() {
            OverlayDrawer.SetEnabled(false);
            OverlayDrawer.OnSphereClicked -= HandleSphereClick;
            OverlayDrawer.OnPlaneClicked -= HandlePlaneClick;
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
            DrawGridSettings();
            DrawVisualizationSettings();
            DrawCellProbeSection();
            DrawErrorMessages();
            DrawIcosahedronSection();
            DrawCacheManagementSection();
        }

        /// <summary>
        /// Draws the grid settings section.
        /// </summary>
        private void DrawGridSettings() {
            var (resolution, radius) = ICSToolsWindowUI.DrawGridSettings(_probeData.Resolution, _probeData.Radius);
            bool resolutionChanged = resolution != _probeData.Resolution;
            _probeData.Resolution = resolution;
            _probeData.Radius = radius;
            
            // Sync resolution changes back to PlanetMeshSettings
            if (resolutionChanged) SyncResolutionToPlanetSettings(resolution);
        }

        /// <summary>
        /// Draws the visualization settings section.
        /// </summary>
        private void DrawVisualizationSettings() {
            bool newOverlay = ICSToolsWindowUI.DrawVisualizationSettings(ICSEditorPreferences.EnableOverlay);
            if (newOverlay != ICSEditorPreferences.EnableOverlay) {
                ICSEditorPreferences.EnableOverlay = newOverlay;
                OverlayDrawer.SetEnabled(newOverlay);
            }
        }

        /// <summary>
        /// Draws the cell probe section.
        /// </summary>
        private void DrawCellProbeSection() {
            var previousMeshMode = _probeData.MeshMode;
            _probeData.MeshMode = ICSToolsWindowUI.DrawCellProbeHeader(_probeData.MeshMode);
            
            // If mesh mode changed and we have a valid probe, update the probe and mesh colors
            if (previousMeshMode != _probeData.MeshMode && _probeData.HasValidProbe) _probeController.UpdateProbe(false);
            
            _probeData.ProbeMode = ICSToolsWindowUI.DrawProbeModeSelector(_probeData.ProbeMode);
            DrawProbeModeInputs();
            DrawGrowthSettings();
            DrawBrushSettings();
            DrawProbeButtons();
        }

        /// <summary>
        /// Draws the probe mode specific inputs.
        /// </summary>
        private void DrawProbeModeInputs() {
            switch (_probeData.ProbeMode) {
                case ICSProbeData.ProbeModeEnum.LatLon:
                    var (lat, lon) = ICSToolsWindowUI.DrawLatLonInputs(_probeData.ProbeLat, _probeData.ProbeLon);
                    _probeData.ProbeLat = lat;
                    _probeData.ProbeLon = lon;
                    break;

                case ICSProbeData.ProbeModeEnum.PackedIndex:
                    _probeData.PackedIndexInput = ICSToolsWindowUI.DrawPackedIndexInput(_probeData.PackedIndexInput);
                    break;

                case ICSProbeData.ProbeModeEnum.Address:
                    var (face, i, j, subIndex) = ICSToolsWindowUI.DrawAddressInputs(
                        _probeData.AddressFace,
                        _probeData.AddressI,
                        _probeData.AddressJ,
                        _probeData.AddressSubIndex,
                        _probeData.Resolution
                    );
                    _probeData.AddressFace = face;
                    _probeData.AddressI = i;
                    _probeData.AddressJ = j;
                    _probeData.AddressSubIndex = subIndex;
                    break;
            }
        }

        /// <summary>
        /// Draws the growth settings sliders.
        /// </summary>
        private void DrawGrowthSettings() {
            var (randomness, radius) = ICSToolsWindowUI.DrawGrowthSettings(_probeData.GrowthRandomness, _probeData.GrowthRadius);
            _probeData.GrowthRandomness = randomness;
            _probeData.GrowthRadius = radius;
        }

        /// <summary>
        /// Draws the brush settings.
        /// </summary>
        private void DrawBrushSettings() {
            var (showBrush, brushRadius) = ICSToolsWindowUI.DrawBrushSettings(_probeData.ShowBrush, _probeData.BrushRadius);
            bool brushChanged = showBrush != _probeData.ShowBrush || brushRadius != _probeData.BrushRadius;
            _probeData.ShowBrush = showBrush;
            _probeData.BrushRadius = brushRadius;
            
            // Update overlay drawer with new brush settings
            if (brushChanged) {
                OverlayDrawer.SetBrushSettings(showBrush, brushRadius, _probeData.Resolution, _probeData.Radius, _probeData.CentralMeridianOffset, _probeData.MeshMode);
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
                
                SubdividedIcosahedron.EnsureResolution(_probeData.Resolution);
                Runtime.DualSubdividedIcosahedron.DualSubdividedIcosahedron.EnsureResolution(_probeData.Resolution);
                
                Debug.Log($"ICS: Cache rebuilt for resolution {_probeData.Resolution}");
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
            var vertex = MollweideProjection.FromPlanePosition(DualSubdividedIcosahedronBuilder.GetOrBuild(_probeData.Resolution), planePosition, _probeData.Radius);
            if (!vertex.HasValue) Debug.LogWarning($"ICS: Could not find vertex at position {planePosition} for mollweide");
            else {
                _probeData.ProbeMode = ICSProbeData.ProbeModeEnum.Address;
                _probeData.AddressFace = vertex.Value.Face;
                _probeData.AddressI = vertex.Value.i;
                _probeData.AddressJ = vertex.Value.j;
                
                _probeController.UpdateProbe(false);
                Repaint();
            }
        }

        /// <summary>
        /// Synchronizes resolution from PlanetMeshSettings to ICS preferences.
        /// </summary>
        private void SyncResolutionWithPlanetSettings() {
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>("Assets/Settings/PlanetMeshSettings.asset");
            if (meshSettings != null && _probeData.Resolution != meshSettings.Subdivisions) {
                _probeData.Resolution = meshSettings.Subdivisions;
                ICSEditorPreferences.Resolution = meshSettings.Subdivisions;
            }
        }

        /// <summary>
        /// Synchronizes resolution changes back to PlanetMeshSettings.
        /// </summary>
        private void SyncResolutionToPlanetSettings(int resolution) {
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>("Assets/Settings/PlanetMeshSettings.asset");
            if (meshSettings != null && meshSettings.Subdivisions != resolution) {
                meshSettings.Subdivisions = resolution;
                EditorUtility.SetDirty(meshSettings);
            }
        }
    }
}
