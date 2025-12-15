using System.Collections.Generic;
using Basanos.Topology.DualSubdividedIcosahedron;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Runtime component for planet mesh rendering. Executes in both editor and play mode.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PlanetRenderer : MonoBehaviour {
        MeshFilter _meshFilter;
        MeshRenderer _meshRenderer;
        ComputeBuffer _cellColorBuffer;
        ComputeBuffer _cellIndexBuffer;
        Color[] _cellColors;
        int[] _cellIndices;

        /// <summary>
        /// Gets the current sphere radius based on mesh bounds or a default value.
        /// </summary>
        public float SphereRadius {
            get {
                EnsureComponents();
                if (_meshFilter.sharedMesh != null) {
                    var bounds = _meshFilter.sharedMesh.bounds;
                    return Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z);
                }
                return 1000f;
            }
        }

        void OnEnable() {
            EnsureComponents();
            UpdateMaterialBuffer();
        }

        void OnDisable() {
            CleanupBuffer();
        }

        void OnDestroy() {
            CleanupBuffer();
        }

        /// <summary>
        /// Applies a mesh and optional material to this planet renderer.
        /// </summary>
        /// <param name="mesh">The mesh to apply.</param>
        /// <param name="material">Optional material to apply. If null, existing material is retained.</param>
        /// <param name="cellIndices">Optional cell index array mapping vertex index to cell index.</param>
        public void ApplyMesh(Mesh mesh, Material material = null, int[] cellIndices = null) {
            EnsureComponents();
            _meshFilter.sharedMesh = mesh;
            if (material != null) _meshRenderer.sharedMaterial = material;
            if (cellIndices != null) UpdateCellIndices(cellIndices);
        }

        /// <summary>
        /// Updates the cell index buffer mapping vertex index to cell index.
        /// </summary>
        /// <param name="cellIndices">Array mapping vertex index to cell index.</param>
        public void UpdateCellIndices(int[] cellIndices) {
            if (cellIndices == null || cellIndices.Length == 0) return;

            _cellIndices = cellIndices;

            // Recreate buffer if size changed
            if (_cellIndexBuffer == null || _cellIndexBuffer.count != cellIndices.Length) {
                if (_cellIndexBuffer != null) {
                    _cellIndexBuffer.Release();
                    _cellIndexBuffer = null;
                }
                _cellIndexBuffer = new ComputeBuffer(cellIndices.Length, sizeof(int));
            }

            _cellIndexBuffer.SetData(cellIndices);
            UpdateMaterialBuffer();
        }

        /// <summary>
        /// Computes the color of each cell based on the specified color mode.
        /// </summary>
        /// <param name="resolution">Grid resolution level.</param>
        /// <param name="colorMode">The color mode to use for cell coloring.</param>
        /// <param name="selectedRegion">Optional set of selected cell indices (used for SelectedRegion mode).</param>
        /// <returns>Array of colors indexed by cell index.</returns>
        public Color[] ComputeCellsColors(int resolution, PlanetMeshSettings.CellColorMode colorMode, HashSet<int> selectedRegion = null) {
            var dualMesh = Basanos.Topology.DualSubdividedIcosahedron.Builder.GetOrBuild(resolution);
                
            // Build cell color array based on mode
            var colors = new Color[dualMesh.Cells.Length];

            // Build color for each cell
            for (int cellIndex = 0; cellIndex < dualMesh.Cells.Length; cellIndex++) {
                colors[cellIndex] = CellColor.Compute(dualMesh, cellIndex, new CellColor.ComputeOptions {
                    IsSelected = selectedRegion == null ? null : selectedRegion.Contains,
                    ColorMode = colorMode,
                    Resolution = resolution
                });
            }

            return colors;
        }

        /// <summary>
        /// Computes the color of each cell based on cell index (legacy method).
        /// </summary>
        /// <param name="resolution">Grid resolution level.</param>
        /// <param name="selectedRegion">Optional set of selected cell indices.</param>
        /// <returns>Array of colors indexed by cell index.</returns>
        public Color[] ComputeCellsColors(int resolution, HashSet<int> selectedRegion) {
            return ComputeCellsColors(resolution, PlanetMeshSettings.CellColorMode.CellIndex, selectedRegion);
        }

        /// <summary>
        /// Updates the cell color buffer used by hexagonal cell shaders.
        /// </summary>
        /// <param name="cellColors">Array of colors indexed by cell index.</param>
        public void UpdateCellColors(Color[] cellColors) {
            if (cellColors == null || cellColors.Length == 0) return;

            _cellColors = cellColors;

            // Recreate buffer if size changed
            if (_cellColorBuffer == null || _cellColorBuffer.count != cellColors.Length) {
                if (_cellColorBuffer != null) {
                    _cellColorBuffer.Release();
                    _cellColorBuffer = null;
                }
                _cellColorBuffer = new ComputeBuffer(cellColors.Length, sizeof(float) * 4);
            }

            // Upload color data (convert Color to Vector4 for shader)
            Vector4[] colorData = new Vector4[cellColors.Length];
            for (int i = 0; i < cellColors.Length; i++) {
                colorData[i] = new Vector4(cellColors[i].r, cellColors[i].g, cellColors[i].b, cellColors[i].a);
            }
            _cellColorBuffer.SetData(colorData);

            UpdateMaterialBuffer();
        }

        /// <summary>
        /// Updates the material with the current buffers.
        /// </summary>
        void UpdateMaterialBuffer() {
            if (_meshRenderer == null || _meshRenderer.sharedMaterial == null) return;

            if (_cellIndexBuffer != null) _meshRenderer.sharedMaterial.SetBuffer("_CellIndices", _cellIndexBuffer);
            
            if (_cellColorBuffer != null) {
                _meshRenderer.sharedMaterial.SetBuffer("_CellColors", _cellColorBuffer);
                _meshRenderer.sharedMaterial.SetInt("_CellCount", _cellColors != null ? _cellColors.Length : 0);
            }
        }

        /// <summary>
        /// Cleans up the compute buffers.
        /// </summary>
        void CleanupBuffer() {
            if (_cellColorBuffer != null) {
                _cellColorBuffer.Release();
                _cellColorBuffer = null;
            }
            if (_cellIndexBuffer != null) {
                _cellIndexBuffer.Release();
                _cellIndexBuffer = null;
            }
        }

        /// <summary>
        /// Ensures required components are present and cached.
        /// </summary>
        void EnsureComponents() {
            if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();
            if (_meshFilter == null) _meshFilter = gameObject.AddComponent<MeshFilter>();
            if (_meshRenderer == null) _meshRenderer = gameObject.AddComponent<MeshRenderer>();
        }
    }
}

