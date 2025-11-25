using Basanos.ICS.Runtime.Projection;
using Basanos.Runtime.Selection;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Editor.UI {
    /// <summary>
    /// Static UI rendering methods for ICS Tools Window.
    /// Handles all GUI layout and drawing.
    /// </summary>
    public static class ICSToolsWindowUI {
        /// <summary>
        /// Draws the window header.
        /// </summary>
        public static void DrawHeader() {
            GUILayout.Label("ICS Cell Selection", EditorStyles.boldLabel);
            EditorGUILayout.Space();
        }

        /// <summary>
        /// Draws the enable selection checkbox.
        /// </summary>
        public static bool DrawEnableSelectionCheckbox(bool isEnabled) {
            bool newEnabled = EditorGUILayout.Toggle("Enable Selection", isEnabled);
            if (!newEnabled) {
                EditorGUILayout.HelpBox("Selection is disabled. Click events and selection data will be ignored.", MessageType.Warning);
            }
            EditorGUILayout.Space();
            return newEnabled;
        }

        /// <summary>
        /// Draws the view mode selector.
        /// </summary>
        public static ProjectionType DrawViewModeSelector(ProjectionType projectionType) {
            var newViewMode = (ProjectionType)EditorGUILayout.EnumPopup("View Mode", projectionType);
            return newViewMode;
        }

        /// <summary>
        /// Draws the cell type selector.
        /// </summary>
        public static EntityType DrawCellTypeSelector(EntityType entityType) {
            var newCellType = (EntityType)EditorGUILayout.EnumPopup("Cell Type", entityType);
            DrawCellTypeHelpBox(newCellType);
            return newCellType;
        }

        /// <summary>
        /// Draws the collection type selector (Single or Growth).
        /// </summary>
        public static bool DrawCollectionTypeSelector(bool isSingle) {
            string[] options = { "Single Cell", "Growth Collection" };
            int selected = isSingle ? 0 : 1;
            int newSelected = EditorGUILayout.Popup("Collection Type", selected, options);
            return newSelected == 0;
        }

        /// <summary>
        /// Draws the grid settings section.
        /// </summary>
        public static (int resolution, float radius) DrawGridSettings(int resolution, float radius) {
            EditorGUILayout.LabelField("Grid Settings", EditorStyles.boldLabel);
            int newResolution = EditorGUILayout.IntSlider("Resolution", resolution, 0, 8);
            float newRadius = EditorGUILayout.FloatField("Radius", radius);
            EditorGUILayout.Space();
            return (newResolution, newRadius);
        }

        /// <summary>
        /// Draws the visualization settings section.
        /// </summary>
        public static bool DrawVisualizationSettings(bool enableOverlay) {
            EditorGUILayout.LabelField("Visualization", EditorStyles.boldLabel);
            bool newOverlay = EditorGUILayout.Toggle("Enable ICS Overlay", enableOverlay);
            EditorGUILayout.Space();
            return newOverlay;
        }

        /// <summary>
        /// Draws the cell probe section header.
        /// </summary>
        public static void DrawCellProbeHeader() {
            EditorGUILayout.LabelField("Cell Probe", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);
        }

        /// <summary>
        /// Draws the probe mode selector.
        /// </summary>
        public static ICSProbeController.ProbeModeEnum DrawProbeModeSelector(ICSProbeController.ProbeModeEnum probeMode) {
            var newProbeMode = (ICSProbeController.ProbeModeEnum)EditorGUILayout.EnumPopup("Probe Mode", probeMode);
            EditorGUILayout.Space(5);
            return newProbeMode;
        }

        /// <summary>
        /// Draws lat/lon input fields.
        /// </summary>
        public static (double lat, double lon) DrawLatLonInputs(double lat, double lon) {
            double newLat = EditorGUILayout.DoubleField("Latitude (deg)", lat);
            double newLon = EditorGUILayout.DoubleField("Longitude (deg)", lon);
            EditorGUILayout.HelpBox("Enter geographic coordinates to find the cell.", MessageType.Info);
            return (newLat, newLon);
        }

        /// <summary>
        /// Draws packed index input field.
        /// </summary>
        public static string DrawPackedIndexInput(string packedIndex) {
            string newPackedIndex = EditorGUILayout.TextField("Packed Index (hex)", packedIndex);
            EditorGUILayout.HelpBox("Enter the 64-bit cell ID in hexadecimal (e.g., 0x1A2B3C4D5E6F7890).", MessageType.Info);
            return newPackedIndex;
        }

        /// <summary>
        /// Draws address input fields.
        /// </summary>
        public static (int face, int i, int j, byte subIndex) DrawAddressInputs(int face, int i, int j, byte subIndex, int resolution) {
            int newFace = EditorGUILayout.IntSlider("Face", face, 0, 19);
            int newI = EditorGUILayout.IntField("I Coordinate", i);
            int newJ = EditorGUILayout.IntField("J Coordinate", j);
            
            EditorGUILayout.HelpBox("Enter face-local coordinates directly. Uses resolution from Grid Settings above.", MessageType.Info);
            return (newFace, newI, newJ, subIndex);
        }

        /// <summary>
        /// Draws probe action buttons.
        /// </summary>
        public static (bool update, bool jump) DrawProbeButtons() {
            EditorGUILayout.Space(5);
            bool update = GUILayout.Button("Update Probe");
            bool jump = GUILayout.Button("Jump To Cell");
            return (update, jump);
        }

        /// <summary>
        /// Draws growth parameter sliders.
        /// </summary>
        public static (double randomness, int radius) DrawGrowthSettings(double randomness, int radius) {
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Probed Growth", EditorStyles.boldLabel);
            double newRandomness = EditorGUILayout.Slider("Randomness", (float)randomness, 0f, 1f);
            int newRadius = EditorGUILayout.IntSlider("Radius", radius, 0, 100);
            return (newRandomness, newRadius);
        }

        /// <summary>
        /// Draws brush settings.
        /// </summary>
        public static (bool showBrush, int brushRadius) DrawBrushSettings(bool showBrush, int brushRadius) {
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Brush Preview", EditorStyles.boldLabel);
            bool newShowBrush = EditorGUILayout.Toggle("Show Brush", showBrush);
            int newBrushRadius = EditorGUILayout.IntSlider("Brush Radius", brushRadius, 1, 50);
            EditorGUILayout.HelpBox("Hover over the mesh to preview the brush area", MessageType.Info);
            return (newShowBrush, newBrushRadius);
        }

        /// <summary>
        /// Draws error messages.
        /// </summary>
        public static void DrawErrorMessage(string errorMessage) {
            if (!string.IsNullOrEmpty(errorMessage)) {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(errorMessage, MessageType.Error);
            }
        }

        /// <summary>
        /// Draws the icosahedron initialization section.
        /// </summary>
        public static bool DrawIcosahedronSection() {
            EditorGUILayout.Space();
            return GUILayout.Button("Initialize Icosahedron");
        }

        /// <summary>
        /// Draws the cache management section.
        /// </summary>
        public static (bool rebuild, bool clear) DrawCacheManagementSection() {
            EditorGUILayout.LabelField("Cache Management", EditorStyles.boldLabel);
            bool rebuild = GUILayout.Button("Rebuild Cache");
            bool clear = GUILayout.Button("Clear All Caches");
            return (rebuild, clear);
        }

        /// <summary>
        /// Draws the help box explaining cell types.
        /// </summary>
        private static void DrawCellTypeHelpBox(EntityType entityType) {
            if (entityType == EntityType.Triangle) {
                EditorGUILayout.HelpBox("Triangular: Primal triangular faces of the icosphere", MessageType.None);
            } else if (entityType == EntityType.Hexagon) {
                EditorGUILayout.HelpBox("Hexagonal: Hexagonal/pentagonal dual cells (vertices of icosphere)", MessageType.None);
            }
        }
    }
}

