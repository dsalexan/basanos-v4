using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Editor.UI {
    /// <summary>
    /// Renders primal triangle information in the ICS Tools Window.
    /// </summary>
    public static class ICSPrimalTriangleRenderer {
        /// <summary>
        /// Renders information about a probed triangle (primal cell).
        /// </summary>
        public static void DrawTriangleInfo(Triangle triangle, float radius) {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Probed Primal Triangle Info:", EditorStyles.boldLabel);

            // Triangle coordinates
            EditorGUILayout.LabelField($"Resolution: {triangle.Resolution}");
            EditorGUILayout.LabelField($"Face: {triangle.Face}");
            EditorGUILayout.LabelField($"Coordinates: ({triangle.i}, {triangle.j})");
            EditorGUILayout.LabelField($"SubIndex: {triangle.r}");

            // Triangle vertices
            Double3[] worldVerts = SubdividedIcosahedron.GetVertices(triangle, radius);
            Vertex[] vertCoords = triangle.GetVertices();
            Double3 centroid = SubdividedIcosahedron.GetCentroid(triangle, radius);

            EditorGUILayout.LabelField($"Centroid: ({centroid.x:F2}, {centroid.y:F2}, {centroid.z:F2})");
            EditorGUILayout.LabelField($"V0: [{vertCoords[0].i}, {vertCoords[0].j}] ({worldVerts[0].x:F2}, {worldVerts[0].y:F2}, {worldVerts[0].z:F2})");
            EditorGUILayout.LabelField($"V1: [{vertCoords[1].i}, {vertCoords[1].j}] ({worldVerts[1].x:F2}, {worldVerts[1].y:F2}, {worldVerts[1].z:F2})");
            EditorGUILayout.LabelField($"V2: [{vertCoords[2].i}, {vertCoords[2].j}] ({worldVerts[2].x:F2}, {worldVerts[2].y:F2}, {worldVerts[2].z:F2})");

            // Neighbors
            var neighbors = SubdividedIcosahedron.GetNeighbourhood(triangle);
            EditorGUILayout.LabelField($"Neighbors: {neighbors.Count}");
        }
    }
}

