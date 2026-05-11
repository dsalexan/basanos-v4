using System;
using System.Collections.Generic;
using Basanos.Runtime.Planet.Coloring;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using UnityEngine;
using UnityObject = UnityEngine.Object;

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
        ComputeBuffer _cellHatchBuffer;
        ComputeBuffer _borderColorBuffer;
        Color[] _cellColors;
        int[] _cellIndices;
        bool _analysisSurfaceEnabled;
        bool _borderSurfaceEnabled;
        float _borderVisibleDepthFraction = 1f;
        int _borderBandCount = 1;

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
            GridColorRefreshService.EnsureInitialized();
            UpdateMaterialBuffer();
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.ManualRecoveryRebuild);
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
            GridColorRefreshService.ReportCompatibilityShimUsage(
                "Legacy PlanetRenderer.ComputeCellsColors(...) compatibility path was used. Shared recolor callers should request GridColorRefreshService instead of reading raw color arrays.");
            GridColorSurfaceState surfaceState = GridColorResolver.BuildSurfaceState(resolution, colorMode, selectedRegion);
            return surfaceState?.CellFillColors ?? Array.Empty<Color>();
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
            GridColorRefreshService.ReportCompatibilityShimUsage(
                "Legacy PlanetRenderer.UpdateCellColors(...) compatibility path was used. Shared recolor callers should upload full GridColorSurfaceState results through GridColorRefreshService instead.");
            UploadCellColors(cellColors);
            ReleaseSurfaceBuffers();
            UpdateMaterialBuffer();
        }

        public void ApplySurfaceState(GridColorSurfaceState surfaceState) {
            if (surfaceState == null) {
                return;
            }

            UploadCellColors(surfaceState.CellFillColors);
            UpdateSurfaceBuffers(surfaceState);
            UpdateMaterialBuffer();
        }

        void UploadCellColors(Color[] cellColors) {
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
        }

        void UpdateSurfaceBuffers(GridColorSurfaceState surfaceState) {
            if (surfaceState == null || surfaceState.CellCount <= 0) {
                ReleaseSurfaceBuffers();
                return;
            }

            Color[] borderColors = surfaceState.DirectedEdgeBandColors;
            int expectedBorderColorCount =
                surfaceState.CellCount * surfaceState.MaxEdgeSlotsPerCell * surfaceState.EdgeBandCount;
            if (borderColors == null || borderColors.Length != expectedBorderColorCount) {
                ReleaseSurfaceBuffers();
                return;
            }

            if (_borderColorBuffer == null || _borderColorBuffer.count != borderColors.Length) {
                if (_borderColorBuffer != null) {
                    _borderColorBuffer.Release();
                }

                _borderColorBuffer = new ComputeBuffer(borderColors.Length, sizeof(float) * 4);
            }

            Vector4[] borderData = new Vector4[borderColors.Length];
            for (int i = 0; i < borderColors.Length; i++) {
                borderData[i] = new Vector4(borderColors[i].r, borderColors[i].g, borderColors[i].b, borderColors[i].a);
            }

            _borderColorBuffer.SetData(borderData);
            _borderSurfaceEnabled = true;
            _borderVisibleDepthFraction = surfaceState.AnalysisSurfaceEnabled
                ? surfaceState.ActiveBorderBandThickness
                : 1f;
            _borderBandCount = Mathf.Max(1, surfaceState.EdgeBandCount);

            float[] hatchFlags = surfaceState.BuildCellHatchFlags();
            bool analysisSurfaceActive = surfaceState.AnalysisSurfaceEnabled &&
                                         hatchFlags != null &&
                                         hatchFlags.Length == surfaceState.CellCount;
            if (analysisSurfaceActive) {
                if (_cellHatchBuffer == null || _cellHatchBuffer.count != hatchFlags.Length) {
                    if (_cellHatchBuffer != null) {
                        _cellHatchBuffer.Release();
                    }

                    _cellHatchBuffer = new ComputeBuffer(hatchFlags.Length, sizeof(float));
                }

                _cellHatchBuffer.SetData(hatchFlags);
                _analysisSurfaceEnabled = true;
            } else {
                ReleaseCellHatchBuffer();
                _analysisSurfaceEnabled = false;
            }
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

            bool borderSurfaceActive =
                _borderSurfaceEnabled &&
                _borderColorBuffer != null;
            _meshRenderer.sharedMaterial.SetInt("_BorderSurfaceEnabled", borderSurfaceActive ? 1 : 0);
            _meshRenderer.sharedMaterial.SetFloat(
                "_BorderVisibleDepthFraction",
                _borderVisibleDepthFraction);
            _meshRenderer.sharedMaterial.SetInt(
                "_BorderBandCount",
                _borderBandCount);
            _meshRenderer.sharedMaterial.SetInt(
                "_BorderMaxEdgeSlots",
                PlanetMeshSurfaceMetadata.MaxEdgeSlotsPerCell);
            _meshRenderer.sharedMaterial.SetInt(
                "_AnalysisSurfaceEnabled",
                _analysisSurfaceEnabled && _cellHatchBuffer != null ? 1 : 0);

            if (borderSurfaceActive) {
                _meshRenderer.sharedMaterial.SetBuffer("_BorderColors", _borderColorBuffer);
            }

            if (_analysisSurfaceEnabled && _cellHatchBuffer != null) {
                _meshRenderer.sharedMaterial.SetBuffer("_CellHatchFlags", _cellHatchBuffer);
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
            ReleaseSurfaceBuffers();
        }

        void ReleaseSurfaceBuffers() {
            if (_borderColorBuffer != null) {
                _borderColorBuffer.Release();
                _borderColorBuffer = null;
            }

            ReleaseCellHatchBuffer();
            _analysisSurfaceEnabled = false;
            _borderSurfaceEnabled = false;
            _borderVisibleDepthFraction = 1f;
            _borderBandCount = 1;
        }

        void ReleaseCellHatchBuffer() {
            if (_cellHatchBuffer != null) {
                _cellHatchBuffer.Release();
                _cellHatchBuffer = null;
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

        public static void RefreshActivePlanetRenderer() {
            GridColorRefreshService.ReportCompatibilityShimUsage(
                "Legacy PlanetRenderer.RefreshActivePlanetRenderer() compatibility path was used. Shared planet recolor ownership lives on GridColorRefreshService.");
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.ManualRecoveryRebuild);
        }
    }
}
