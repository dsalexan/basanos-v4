using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Projection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Basanos.Runtime {
    /// <summary>
    /// Builds hexagonal mesh from dual subdivided icosahedron using ICS.
    /// </summary>
    public static class HexagonalMeshBuilder {
        /// <summary>
        /// Builds a hexagonal mesh with the specified radius and resolution.
        /// Returns mesh and cell index array for use with structured buffer in shader.
        /// </summary>
        /// <param name="radius">Radius of the sphere in Unity units.</param>
        /// <param name="resolution">Resolution level (0-15). Higher values produce more detailed geometry.</param>
        /// <param name="cellIndices">Output array mapping vertex index to cell index.</param>
        /// <returns>A new Mesh instance representing the hexagonal sphere.</returns>
        public static Mesh BuildHexagonalMesh(float radius, int resolution, out int[] cellIndices) {
            var dualMesh = DualSubdividedIcosahedronBuilder.GetOrBuild(resolution);

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var normals = new List<Vector3>();
            var cellIndexList = new List<int>();

            // Iterate through all cells and create polygon faces
            for (int cellIndex = 0; cellIndex < dualMesh.Cells.Length; cellIndex++) {
                var cell = dualMesh.Cells[cellIndex];
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;

                // Invert boundary from CCW to CW for correct triangle winding
                var sortedBoundary = cell.Boundary.AsEnumerable().Reverse().ToList();

                // Add center vertex
                int centerIndex = vertices.Count;
                vertices.Add((cell.Centre * radius).ToVector3());
                normals.Add(cell.Centre.ToVector3());
                cellIndexList.Add(cellIndex);

                // Add boundary vertices
                int boundaryStart = vertices.Count;
                foreach (var boundaryPoint in sortedBoundary) {
                    vertices.Add((boundaryPoint * radius).ToVector3());
                    normals.Add(cell.Centre.ToVector3());
                    cellIndexList.Add(cellIndex);
                }

                // Create triangles using fan triangulation with CW winding
                int boundaryCount = sortedBoundary.Count;
                for (int i = 0; i < boundaryCount; i++) {
                    int current = boundaryStart + i;
                    int next = boundaryStart + ((i + 1) % boundaryCount);

                    // Triangle: center -> current -> next (CW when viewed from outside)
                    triangles.Add(centerIndex);
                    triangles.Add(current);
                    triangles.Add(next);
                }
            }

            // Create Unity mesh
            var mesh = new Mesh();
            mesh.name = $"HexagonalMesh_R{resolution}";

            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();

            cellIndices = cellIndexList.ToArray();
            return mesh;
        }
    }
}

