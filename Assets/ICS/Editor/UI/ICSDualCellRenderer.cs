using Basanos.ICS.Runtime;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Editor.UI {
    /// <summary>
    /// Renders dual cell (Vertex) information in the ICS Tools Window.
    /// </summary>
    public static class ICSDualCellRenderer {
        /// <summary>
        /// Renders information about a probed vertex (dual cell).
        /// </summary>
        public static void DrawVertexInfo(Vertex vertex, float radius) {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Probed Dual Cell Info:", EditorStyles.boldLabel);

            // Vertex coordinates
            EditorGUILayout.LabelField($"Resolution: {vertex.Resolution}");
            EditorGUILayout.LabelField($"Face: {vertex.Face}");
            EditorGUILayout.LabelField($"Coordinates: ({vertex.i}, {vertex.j})");
            EditorGUILayout.LabelField($"Frequency: {vertex.Frequency}");

            // Check if pentagon
            var neighbors = DualSubdividedIcosahedron.GetNeighbourhood(vertex);
            bool isPentagon = neighbors.Count == 5;
            EditorGUILayout.LabelField($"Pentagon: {isPentagon}");

            // Cell index (convert to CellID for display)
            CellID cellID = CellID.Pack(vertex.Resolution, vertex.Face, vertex.i, vertex.j, isPentagon);
            string cellIndexHex = cellID.ToHexString();
            
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"Cell Index: {cellIndexHex}");
            if (GUILayout.Button("Copy", GUILayout.Width(50))) {
                EditorGUIUtility.systemCopyBuffer = cellIndexHex;
                Debug.Log($"Copied cell index: {cellIndexHex}");
            }
            EditorGUILayout.EndHorizontal();

            // World position
            Vector3 center = (SubdividedIcosahedron.GetCartesianSafe(vertex) * radius).ToVector3();
            EditorGUILayout.LabelField($"Center: ({center.x:F2}, {center.y:F2}, {center.z:F2})");

            // Neighbors
            EditorGUILayout.LabelField($"Neighbors: {neighbors.Count}");
        }
    }
}

