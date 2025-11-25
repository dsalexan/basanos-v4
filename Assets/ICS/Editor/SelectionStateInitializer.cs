using Basanos.Runtime;
using Basanos.Runtime.Selection;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Initializes SelectionState on editor load by loading the SelectionSettings asset.
    /// Also ensures planet mesh colors are computed after domain reload.
    /// </summary>
    [InitializeOnLoad]
    public static class SelectionStateInitializer {
        private static bool _initialized = false;

        static SelectionStateInitializer() {
            // Delay initialization until after domain reload is complete
            EditorApplication.delayCall += Initialize;
        }

        /// <summary>
        /// Ensures SelectionState is initialized with SelectionSettings.
        /// Can be called multiple times safely.
        /// </summary>
        public static void EnsureInitialized() {
            if (_initialized) return;
            Initialize();
        }

        /// <summary>
        /// Initializes SelectionState with the SelectionSettings asset and refreshes mesh colors.
        /// </summary>
        private static void Initialize() {
            if (_initialized) return;

            var settings = SelectionSettings.GetInstance();
            if (settings != null) {
                SelectionState.Initialize(settings);
                _initialized = true;
                
                // Refresh mesh colors after initialization
                RefreshPlanetMeshColors();
            }
        }

        /// <summary>
        /// Refreshes planet mesh colors to ensure they're computed after domain reload.
        /// </summary>
        private static void RefreshPlanetMeshColors() {
            var renderer = PlanetToolsState.GetPlanetRenderer();
            if (renderer == null) return;

            try {
                int resolution = SelectionState.Resolution;
                if (resolution <= 0) {
                    // Fallback to PlanetMeshSettings
                    var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>("Assets/Settings/PlanetMeshSettings.asset");
                    if (meshSettings != null) resolution = meshSettings.Resolution;
                    else resolution = 3;
                }

                // Compute and apply cell colors (with current selection if any)
                var selection = SelectionState.GetCurrentSelection();
                var colors = renderer.ComputeCellsColors(resolution, selection);
                renderer.UpdateCellColors(colors);
                
                // Debug.Log($"[SelectionStateInitializer] Refreshed planet mesh colors for resolution {resolution}");
            } catch (System.Exception e) {
                Debug.LogWarning($"[SelectionStateInitializer] Failed to refresh mesh colors: {e.Message}");
            }
        }
    }
}
