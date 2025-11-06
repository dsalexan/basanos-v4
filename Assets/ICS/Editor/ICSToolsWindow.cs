using Basanos.ICS.Editor.UI;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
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
            LoadPreferences();
            ICSOverlayDrawer.SetEnabled(ICSEditorPreferences.EnableOverlay);
            ICSOverlayDrawer.OnSphereClicked += HandleSphereClick;
        }

        private void OnDisable() {
            SavePreferences();
            ICSOverlayDrawer.SetEnabled(false);
            ICSOverlayDrawer.OnSphereClicked -= HandleSphereClick;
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
            DrawProbedCellInfo();
            DrawErrorMessages();
            DrawIcosahedronSection();
            DrawCacheManagementSection();
        }

        /// <summary>
        /// Draws the grid settings section.
        /// </summary>
        private void DrawGridSettings() {
            var (resolution, radius) = ICSToolsWindowUI.DrawGridSettings(_probeData.Resolution, _probeData.Radius);
            _probeData.Resolution = resolution;
            _probeData.Radius = radius;
        }

        /// <summary>
        /// Draws the visualization settings section.
        /// </summary>
        private void DrawVisualizationSettings() {
            bool newOverlay = ICSToolsWindowUI.DrawVisualizationSettings(ICSEditorPreferences.EnableOverlay);
            if (newOverlay != ICSEditorPreferences.EnableOverlay) {
                ICSEditorPreferences.EnableOverlay = newOverlay;
                ICSOverlayDrawer.SetEnabled(newOverlay);
            }
        }

        /// <summary>
        /// Draws the cell probe section.
        /// </summary>
        private void DrawCellProbeSection() {
            _probeData.CellType = ICSToolsWindowUI.DrawCellProbeHeader(_probeData.CellType);
            _probeData.ProbeMode = ICSToolsWindowUI.DrawProbeModeSelector(_probeData.ProbeMode);
            DrawProbeModeInputs();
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
                    bool showSubIndex = _probeData.CellType == ICSProbeData.CellTypeEnum.Primal;
                    var (face, i, j, subIndex) = ICSToolsWindowUI.DrawAddressInputs(
                        _probeData.AddressFace,
                        _probeData.AddressI,
                        _probeData.AddressJ,
                        _probeData.AddressSubIndex,
                        showSubIndex,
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
        /// Draws the probe action buttons.
        /// </summary>
        private void DrawProbeButtons() {
            var (update, jump) = ICSToolsWindowUI.DrawProbeButtons();
            if (update) _probeController.UpdateProbe(false);
            if (jump) _probeController.UpdateProbe(true);
        }

        /// <summary>
        /// Draws the probed cell information.
        /// </summary>
        private void DrawProbedCellInfo() {
            if (!_probeData.HasValidProbe) return;

            if (_probeData.CellType == ICSProbeData.CellTypeEnum.Dual && _probeData.ProbedVertex.HasValue) {
                ICSDualCellRenderer.DrawVertexInfo(_probeData.ProbedVertex.Value, _probeData.Radius);
            } else if (_probeData.CellType == ICSProbeData.CellTypeEnum.Primal && _probeData.ProbedTriangle.HasValue) {
                // ICSPrimalTriangleRenderer.DrawTriangleInfo(_probeData.ProbedTriangle.Value, _probeData.Radius);
            }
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
        /// Loads preferences from EditorPrefs.
        /// </summary>
        private void LoadPreferences() {
            _probeData = new ICSProbeData {
                Resolution = ICSEditorPreferences.Resolution,
                Radius = ICSEditorPreferences.Radius,
                CellType = (ICSProbeData.CellTypeEnum)ICSEditorPreferences.CellType,
                ProbeMode = (ICSProbeData.ProbeModeEnum)ICSEditorPreferences.ProbeMode,
                ProbeLat = ICSEditorPreferences.ProbeLat,
                ProbeLon = ICSEditorPreferences.ProbeLon,
                PackedIndexInput = ICSEditorPreferences.PackedIndexInput,
                AddressFace = ICSEditorPreferences.AddressFace,
                AddressI = ICSEditorPreferences.AddressI,
                AddressJ = ICSEditorPreferences.AddressJ,
                AddressSubIndex = ICSEditorPreferences.AddressSubIndex
            };

            _probeController = new ICSProbeController(_probeData);
        }

        /// <summary>
        /// Saves preferences to EditorPrefs.
        /// </summary>
        private void SavePreferences() {
            if (_probeData == null) return;

            ICSEditorPreferences.Resolution = _probeData.Resolution;
            ICSEditorPreferences.Radius = _probeData.Radius;
            ICSEditorPreferences.CellType = (int)_probeData.CellType;
            ICSEditorPreferences.ProbeMode = (int)_probeData.ProbeMode;
            ICSEditorPreferences.ProbeLat = _probeData.ProbeLat;
            ICSEditorPreferences.ProbeLon = _probeData.ProbeLon;
            ICSEditorPreferences.PackedIndexInput = _probeData.PackedIndexInput;
            ICSEditorPreferences.AddressFace = _probeData.AddressFace;
            ICSEditorPreferences.AddressI = _probeData.AddressI;
            ICSEditorPreferences.AddressJ = _probeData.AddressJ;
            ICSEditorPreferences.AddressSubIndex = _probeData.AddressSubIndex;
        }

        /// <summary>
        /// Handles sphere clicks from the overlay drawer.
        /// </summary>
        private void HandleSphereClick(Vector3 worldPosition) {
            _probeController.SetProbeFromWorldPosition(worldPosition, false);
            Repaint();
        }
    }
}
