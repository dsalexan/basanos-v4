using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using Basanos.ICS.Runtime;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.Runtime;

namespace Basanos.Editor {
    /// <summary>
    /// Scene view overlay that draws ICS grid cell boundaries on the planet surface.
    /// Integrated with Planet Tools window.
    /// </summary>
    [InitializeOnLoad]
    public static class PlanetGridOverlayDrawer {
        const string SETTINGS_PATH = "Assets/Settings/PlanetMeshSettings.asset";

        static PlanetMeshSettings _cachedSettings;
        static int _debugFrameCounter;

        static PlanetGridOverlayDrawer() {
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.projectChanged += OnProjectChanged;
        }

        static void OnProjectChanged() {
            _cachedSettings = null;
        }

        /// <summary>
        /// Scene GUI callback for drawing ICS grid overlay.
        /// Note: Currently disabled. Enable manually if needed for debugging.
        /// </summary>
        static void OnSceneGUI(SceneView sceneView) {
            // ICS overlay is currently disabled
            // To enable, uncomment the following lines and implement toggle mechanism
            // var settings = GetSettings();
            // if (settings == null) return;
            // DrawICSOverlay(settings);
        }

        /// <summary>
        /// Draws the ICS grid overlay.
        /// </summary>
        static void DrawICSOverlay(PlanetMeshSettings settings) {
            // Only draw during repaint to prevent flickering
            if (Event.current.type != EventType.Repaint) return;

            try {
                var renderer = PlanetToolsState.GetPlanetRenderer();
                if (renderer == null) return;

                float radius = PlanetToolsState.GetSphereRadius(settings);
                var transform = renderer.transform;

                // Add offset to prevent z-fighting (1% of radius or minimum 1 unit)
                float overlayRadius = radius + Mathf.Max(radius * 0.01f, 1f);

                // Ensure resolution is built
                int resolution = Mathf.Clamp(settings.Subdivisions, 0, 12);
                DualSubdividedIcosahedron.EnsureResolution(resolution);

                // Get origin cell from lat/lon
                // var originCell = Basanos.ICS.Runtime.HexasphereOperations.LatLonToCell(settings.GridSampleLatDeg, settings.GridSampleLonDeg, resolution);
                //
                // // Get disk of cells (center + 1 ring around origin)
                // var cells = new List<CellID>();
                // Basanos.ICS.Runtime.HexasphereOperations.GridDisk(originCell, 1, cells);
                //
                // // Debug: Print all cells (only once every 60 frames to avoid spam)
                // _debugFrameCounter++;
                // if (_debugFrameCounter >= 60) {
                //     _debugFrameCounter = 0;
                //     Debug.Log($"[ICS Overlay] Origin: {originCell}, Disk cells count: {cells.Count}");
                //     for (int i = 0; i < cells.Count; i++) {
                //         Debug.Log($"  Cell {i}: {cells[i]}");
                //     }
                // }
                //
                // // Disable depth test so overlay is always visible on top
                // Handles.zTest = CompareFunction.Always;
                //
                // // Draw black outline first for contrast
                // Handles.color = new Color(0f, 0f, 0f, 1f);
                // foreach (var cell in cells) DrawCellBoundary(cell, overlayRadius, transform, 6f);
                //
                // // Draw bright cyan overlay
                // Handles.color = new Color(0f, 1f, 1f, 1f);
                // foreach (var cell in cells) DrawCellBoundary(cell, overlayRadius, transform, 3f);
            } catch (System.Exception ex) {
                Debug.LogWarning($"ICS Overlay error: {ex.Message}");
            }
        }

        /// <summary>
        /// Draws the boundary of a single ICS cell.
        /// </summary>
        static void DrawCellBoundary(CellID cell, float radius, Transform planetTransform, float lineWidth = 3f) {
            // var boundary = Basanos.ICS.Runtime.HexasphereOperations.CellToBoundary(cell, radius);
            // if (boundary.Count == 0) return;
            //
            // var worldPoints = new Vector3[boundary.Count + 1];
            //
            // for (int i = 0; i < boundary.Count; i++) {
            //     worldPoints[i] = planetTransform.TransformPoint(boundary[i]);
            // }
            //
            // // Close the loop
            // worldPoints[boundary.Count] = worldPoints[0];
            //
            // Handles.DrawAAPolyLine(lineWidth, worldPoints);
        }

        /// <summary>
        /// Gets the current planet mesh settings asset with caching.
        /// </summary>
        static PlanetMeshSettings GetSettings() {
            if (_cachedSettings == null) _cachedSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(SETTINGS_PATH);
            if (_cachedSettings == null) {
                // Try to find it anywhere in the project
                string[] guids = AssetDatabase.FindAssets("t:PlanetMeshSettings");
                if (guids.Length > 0) {
                    string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    _cachedSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(path);
                }
            }
            return _cachedSettings;
        }
    }
}

