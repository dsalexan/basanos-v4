using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;

namespace Basanos.Runtime.Features.Tectonics {
    /// <summary>
    /// Output state from tectonics generation.
    /// Contains plate features, boundary classifications, and cell-to-plate mappings.
    /// Per-cell MaterialData is stored in PlanetDataStore, not here.
    /// </summary>
    [Serializable]
    public class TectonicsState {
        
        #region Core Data
        
        /// <summary>The seed used to generate this state.</summary>
        public int Seed;
        
        /// <summary>Grid resolution used for generation.</summary>
        public int Resolution;
        
        /// <summary>Total number of cells at this resolution.</summary>
        public int CellCount;
        
        /// <summary>Plate features generated during tectonics generation.</summary>
        public List<Feature> Plates = new();
        
        /// <summary>All boundary half-edges between different plates.</summary>
        public PlateBoundaryHalfEdge[] Boundaries;
        
        /// <summary>
        /// Cell-to-plate mapping. Index is cell ID, value is plate feature ID.
        /// Null/empty means cell is unassigned.
        /// </summary>
        public string[] CellPlateMapping;
        
        #endregion
        
        #region Statistics
        
        /// <summary>Total number of craton cells.</summary>
        public int CratonCellCount;
        
        /// <summary>Total number of continental cells (including cratons).</summary>
        public int ContinentalCellCount;
        
        /// <summary>Total number of oceanic cells.</summary>
        public int OceanicCellCount;
        
        /// <summary>Number of ridge boundary half-edges.</summary>
        public int RidgeCount;
        
        /// <summary>Number of subduction boundary half-edges.</summary>
        public int SubductionCount;
        
        /// <summary>Number of collision boundary half-edges.</summary>
        public int CollisionCount;
        
        /// <summary>Number of transform boundary half-edges.</summary>
        public int TransformCount;
        
        #endregion
        
        #region Helpers
        
        /// <summary>
        /// Gets the plate feature ID for a given cell.
        /// </summary>
        public string GetCellPlateId(int cellId) {
            if (CellPlateMapping == null || cellId < 0 || cellId >= CellPlateMapping.Length) {
                return null;
            }
            return CellPlateMapping[cellId];
        }
        
        /// <summary>
        /// Gets a plate feature by its ID.
        /// </summary>
        public Feature GetPlateFeature(string plateFeatureId) {
            return Plates.Find(p => p.ID == plateFeatureId);
        }
        
        /// <summary>
        /// Gets the land fraction (continental + craton cells / total cells).
        /// </summary>
        public float GetLandFraction() {
            if (CellCount == 0) return 0f;
            return (float)ContinentalCellCount / CellCount;
        }
        
        #endregion
    }
}
