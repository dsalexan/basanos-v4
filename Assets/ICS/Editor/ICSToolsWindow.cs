using System;
using Basanos.ICS.Editor.Overlay;
using Basanos.ICS.Editor.UI;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.Projection;
using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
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
            LoadPreferences();
            OverlayDrawer.SetEnabled(ICSEditorPreferences.EnableOverlay);
            OverlayDrawer.OnSphereClicked += HandleSphereClick;
            OverlayDrawer.OnPlaneClicked += HandlePlaneClick;
        }

        private void OnDisable() {
            SavePreferences();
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
                OverlayDrawer.SetEnabled(newOverlay);
            }
            
            // Central Meridian Offset slider (only for Mollweide mode)
            if (_probeData.MeshMode == ICSProbeData.MeshModeEnum.Mollweide) {
                EditorGUI.BeginChangeCheck();
                float newOffset = EditorGUILayout.Slider(
                    new GUIContent("Central Meridian Offset", "Rotates the planet around Y-axis before projection. Positive values rotate eastward."),
                    (float)_probeData.CentralMeridianOffset,
                    -180f,
                    180f
                );
                if (EditorGUI.EndChangeCheck()) {
                    _probeData.CentralMeridianOffset = newOffset;
                    SceneView.RepaintAll();
                    Repaint();
                }
            }
        }

        /// <summary>
        /// Draws the cell probe section.
        /// </summary>
        private void DrawCellProbeSection() {
            _probeData.MeshMode = ICSToolsWindowUI.DrawCellProbeHeader(_probeData.MeshMode);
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
        /// Loads preferences from EditorPrefs.
        /// </summary>
        private void LoadPreferences() {
            _probeData = new ICSProbeData {
                Resolution = ICSEditorPreferences.Resolution,
                Radius = ICSEditorPreferences.Radius,
                MeshMode = (ICSProbeData.MeshModeEnum)ICSEditorPreferences.MeshMode,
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
            ICSEditorPreferences.MeshMode = (int)_probeData.MeshMode;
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
        private void HandleSphereClick(Double3 worldPosition) {
            _probeController.SetProbeFromWorldPosition(worldPosition, false);
            Repaint();
        }

        /// <summary>
        /// Handles Mollweide 2D mesh clicks from the overlay drawer.
        /// Converts 2D projection coordinates back to 3D world position.
        /// </summary>
        private void HandlePlaneClick(Double3 planePosition) {
            // Convert from world space to normalized Mollweide coordinates
            double2 mollweideCoords = new double2(planePosition.x / _probeData.Radius, planePosition.y / _probeData.Radius);
            
            // Reverse project from Mollweide to lat/lon (approximate)
            // For now, we'll use a simple nearest-cell search approach
            // A more accurate approach would implement the inverse Mollweide projection
            
            // Use the coordinates to find the nearest cell by searching the dual mesh
            try {
                var dualMesh = Runtime.DualSubdividedIcosahedron.DualSubdividedIcosahedronBuilder.GetOrBuild(_probeData.Resolution);
                
                double minDistance = double.MaxValue;
                int closestVertexIndex = -1;
                
                for (int vertexIndex = 0; vertexIndex < dualMesh.Cells.Length; vertexIndex++) {
                    var cell = dualMesh.Cells[vertexIndex];
                    if (cell == null) continue;
                    
                    Vector2 cellProjection = MollweideProjection.Project(cell.Centre);
                    
                    double num1 = mollweideCoords.x - cellProjection.x;
                    double num2 = mollweideCoords.y - cellProjection.y;
                    double dist = Math.Sqrt((double) num1 * (double) num1 + (double) num2 * (double) num2);
                    if (dist < minDistance) {
                        minDistance = dist;
                        closestVertexIndex = vertexIndex;
                    }
                }
                
                if (closestVertexIndex != -1) {
                    // Look up the face coordinates for this vertex index
                    // We need to find any face that contains this vertex
                    bool found = false;
                    foreach (var kvp in dualMesh.Primal.VertexToCoordinates) {
                        if (kvp.Key.index == closestVertexIndex) {
                            _probeData.ProbeMode = ICSProbeData.ProbeModeEnum.Address;
                            _probeData.AddressFace = kvp.Key.face;
                            _probeData.AddressI = kvp.Value.i;
                            _probeData.AddressJ = kvp.Value.j;
                            
                            _probeController.UpdateProbe(false);
                            Repaint();
                            found = true;
                            break;
                        }
                    }
                    
                    if (!found) Debug.LogWarning($"ICS: Could not find face coordinates for vertex index {closestVertexIndex}");
                }
            } catch (System.Exception e) {
                Debug.LogError($"ICS: Failed to handle Mollweide click: {e.Message}");
            }
        }
    }
}
