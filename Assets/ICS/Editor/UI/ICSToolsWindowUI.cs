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
            GUILayout.Label("Icosphere Cell System", EditorStyles.boldLabel);
            EditorGUILayout.Space();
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
        /// Draws the cell probe section header and type selector.
        /// </summary>
        public static ICSProbeData.CellTypeEnum DrawCellProbeHeader(ICSProbeData.CellTypeEnum cellType) {
            EditorGUILayout.LabelField("Cell Probe", EditorStyles.boldLabel);
            var newCellType = (ICSProbeData.CellTypeEnum)EditorGUILayout.EnumPopup("Cell Type", cellType);
            DrawCellTypeHelpBox(newCellType);
            EditorGUILayout.Space(5);
            return newCellType;
        }

        /// <summary>
        /// Draws the probe mode selector.
        /// </summary>
        public static ICSProbeData.ProbeModeEnum DrawProbeModeSelector(ICSProbeData.ProbeModeEnum probeMode) {
            var newProbeMode = (ICSProbeData.ProbeModeEnum)EditorGUILayout.EnumPopup("Probe Mode", probeMode);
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
        public static (int face, int i, int j, byte subIndex) DrawAddressInputs(int face, int i, int j, byte subIndex, bool showSubIndex, int resolution) {
            int newFace = EditorGUILayout.IntSlider("Face", face, 0, 19);
            int newI = EditorGUILayout.IntField("I Coordinate", i);
            int newJ = EditorGUILayout.IntField("J Coordinate", j);
            byte newSubIndex = subIndex;

            if (showSubIndex) newSubIndex = (byte)EditorGUILayout.IntField("Sub-Triangle Index", (int)subIndex);

            EditorGUILayout.HelpBox("Enter face-local coordinates directly. Uses resolution from Grid Settings above.", MessageType.Info);
            return (newFace, newI, newJ, newSubIndex);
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
        private static void DrawCellTypeHelpBox(ICSProbeData.CellTypeEnum cellType) {
            if (cellType == ICSProbeData.CellTypeEnum.Dual) {
                EditorGUILayout.HelpBox("Dual: Hexagonal/pentagonal cells (vertices of icosphere)", MessageType.None);
            } else {
                EditorGUILayout.HelpBox("Primal: Triangular faces of the icosphere", MessageType.None);
            }
        }
    }
}

