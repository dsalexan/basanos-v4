using System.Collections.Generic;
using System.Linq;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Builds hexagonal mesh from dual subdivided icosahedron.
    /// </summary>
    public static class HexagonalMeshBuilder {
        /// <summary>
        /// Builds a hexagonal mesh with the specified radius and resolution.
        /// Returns mesh and cell index array for use with structured buffer in shader.
        /// </summary>
        /// <param name="radius">Radius of the sphere in Unity units.</param>
        /// <param name="resolution">Resolution level (0-15). Higher values produce more detailed geometry.</param>
        /// <param name="edgeBandCount">Shared directed edge-band count.</param>
        /// <param name="edgeBandWidthFraction">Display/readability width of each band relative to cell size.</param>
        /// <param name="cellIndices">Output array mapping vertex index to cell index.</param>
        /// <returns>A new Mesh instance representing the hexagonal sphere.</returns>
        public static Mesh BuildHexagonalMesh(
            float radius,
            int resolution,
            int edgeBandCount,
            float edgeBandWidthFraction,
            out int[] cellIndices) {
            var dualMesh = Builder.GetOrBuild(resolution);
            int resolvedEdgeBandCount = Mathf.Max(1, edgeBandCount);
            float resolvedEdgeBandWidth = PlanetMeshSurfaceMetadata.ResolveBorderBandWidthFraction(
                resolvedEdgeBandCount,
                edgeBandWidthFraction);

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var normals = new List<Vector3>();
            var cellIndexList = new List<int>();
            var surfaceMetadata = new List<Vector4>();

            // Iterate through all cells and create polygon faces
            for (int cellIndex = 0; cellIndex < dualMesh.Cells.Length; cellIndex++) {
                var cell = dualMesh.Cells[cellIndex];
                if (cell == null || cell.Boundary == null || cell.Boundary.Count < 3) continue;
                var sourceBoundary = cell.Boundary;

                // Invert boundary from CCW to CW for correct triangle winding
                var sortedBoundary = sourceBoundary.AsEnumerable().Reverse().ToList();

                // Add center vertex
                int centerIndex = vertices.Count;
                vertices.Add((cell.Centre * radius).ToVector3());
                normals.Add(cell.Centre.ToVector3());
                cellIndexList.Add(cellIndex);
                surfaceMetadata.Add(PlanetMeshSurfaceMetadata.CreateFillMetadata());

                // Add boundary vertices
                int boundaryStart = vertices.Count;
                foreach (var boundaryPoint in sortedBoundary) {
                    vertices.Add((boundaryPoint * radius).ToVector3());
                    normals.Add(cell.Centre.ToVector3());
                    cellIndexList.Add(cellIndex);
                    surfaceMetadata.Add(PlanetMeshSurfaceMetadata.CreateFillMetadata());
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

                float borderLift = radius * PlanetMeshSurfaceMetadata.SphereBorderLiftFraction;
                for (int boundaryIndex = 0; boundaryIndex < boundaryCount; boundaryIndex++) {
                    int nextBoundaryIndex = (boundaryIndex + 1) % boundaryCount;
                    int edgeSlot = nextBoundaryIndex;
                    Double3 outer0Direction = sourceBoundary[boundaryIndex].normalized;
                    Double3 outer1Direction = sourceBoundary[nextBoundaryIndex].normalized;
                    for (int bandIndex = 0; bandIndex < resolvedEdgeBandCount; bandIndex++) {
                        float outerInset = bandIndex * resolvedEdgeBandWidth;
                        float innerInset = (bandIndex + 1) * resolvedEdgeBandWidth;
                        float outerDepth = bandIndex / (float)resolvedEdgeBandCount;
                        float innerDepth = (bandIndex + 1) / (float)resolvedEdgeBandCount;

                        Double3 bandOuter0Direction = Double3.Lerp(
                            outer0Direction,
                            cell.Centre.normalized,
                            outerInset).normalized;
                        Double3 bandOuter1Direction = Double3.Lerp(
                            outer1Direction,
                            cell.Centre.normalized,
                            outerInset).normalized;
                        Double3 bandInner0Direction = Double3.Lerp(
                            outer0Direction,
                            cell.Centre.normalized,
                            innerInset).normalized;
                        Double3 bandInner1Direction = Double3.Lerp(
                            outer1Direction,
                            cell.Centre.normalized,
                            innerInset).normalized;

                        int borderStart = vertices.Count;
                        vertices.Add((bandOuter0Direction * (radius + borderLift)).ToVector3());
                        vertices.Add((bandOuter1Direction * (radius + borderLift)).ToVector3());
                        vertices.Add((bandInner1Direction * (radius + borderLift)).ToVector3());
                        vertices.Add((bandInner0Direction * (radius + borderLift)).ToVector3());

                        normals.Add(bandOuter0Direction.ToVector3());
                        normals.Add(bandOuter1Direction.ToVector3());
                        normals.Add(bandInner1Direction.ToVector3());
                        normals.Add(bandInner0Direction.ToVector3());

                        cellIndexList.Add(cellIndex);
                        cellIndexList.Add(cellIndex);
                        cellIndexList.Add(cellIndex);
                        cellIndexList.Add(cellIndex);

                        surfaceMetadata.Add(PlanetMeshSurfaceMetadata.CreateBorderMetadata(edgeSlot, bandIndex, outerDepth));
                        surfaceMetadata.Add(PlanetMeshSurfaceMetadata.CreateBorderMetadata(edgeSlot, bandIndex, outerDepth));
                        surfaceMetadata.Add(PlanetMeshSurfaceMetadata.CreateBorderMetadata(edgeSlot, bandIndex, innerDepth));
                        surfaceMetadata.Add(PlanetMeshSurfaceMetadata.CreateBorderMetadata(edgeSlot, bandIndex, innerDepth));

                        triangles.Add(borderStart);
                        triangles.Add(borderStart + 2);
                        triangles.Add(borderStart + 1);

                        triangles.Add(borderStart);
                        triangles.Add(borderStart + 3);
                        triangles.Add(borderStart + 2);
                    }
                }
            }

            // Create Unity mesh
            var mesh = new Mesh();
            mesh.name = $"HexagonalMesh_R{resolution}";

            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, surfaceMetadata);
            mesh.RecalculateBounds();

            cellIndices = cellIndexList.ToArray();
            return mesh;
        }
    }
}
