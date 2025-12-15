using System;
using System.Collections.Generic;
using Basanos.Topology.DualSubdividedIcosahedron;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    #region PlanetDataStore
    
    /// <summary>
    /// Central source-of-truth for global planetary cell data.
    /// Stores per-cell data at a specific resolution and provides access methods
    /// with automatic resolution sampling when needed.
    /// </summary>
    [CreateAssetMenu(fileName = "PlanetDataStore", menuName = "Basanos/Planet Data Store")]
    public class PlanetDataStore : ScriptableObject {
        #region Serialized Fields
        
        [Header("Data Resolution")]
        [Tooltip("The resolution at which this data was imported/created.")]
        [SerializeField]
        private int _dataResolution = 3;
        
        [Header("Cell Data")]
        [Tooltip("Per-cell planetary data array.")]
        [SerializeField]
        private List<PlanetCellDataEntry> _cellDataEntries = new();
        
        #endregion
        
        #region Runtime Cache
        
        // Runtime dictionary for fast lookup
        [NonSerialized]
        private Dictionary<int, PlanetCellData> _cellDataCache;
        
        [NonSerialized]
        private bool _cacheBuilt = false;
        
        #endregion
        
        #region Properties
        
        /// <summary>
        /// Gets the resolution at which this data was created.
        /// </summary>
        public int DataResolution => _dataResolution;
        
        /// <summary>
        /// Gets the number of cells in this data store.
        /// </summary>
        public int CellCount => _cellDataEntries.Count;
        
        /// <summary>
        /// Gets whether the store has any data.
        /// </summary>
        public bool HasData => _cellDataEntries.Count > 0;
        
        #endregion
        
        #region Initialization
        
        /// <summary>
        /// Initializes an empty store for a given resolution.
        /// Creates entries for all cells with default values.
        /// </summary>
        /// <param name="resolution">The mesh resolution to initialize for.</param>
        public void Initialize(int resolution) {
            _dataResolution = resolution;
            _cellDataEntries.Clear();
            _cacheBuilt = false;
            
            var dual = Builder.GetOrBuild(resolution);
            int cellCount = dual.Cells.Length;
            
            for (int i = 0; i < cellCount; i++) {
                _cellDataEntries.Add(new PlanetCellDataEntry {
                    CellIndex = i,
                    Data = new () {
                        Stiffness = PlanetCellData.DefaultOceanicStiffness,
                        Thickness = 1
                    }
                });
            }
            
            BuildCacheIfNeeded();
        }
        
        /// <summary>
        /// Clears all data from the store.
        /// </summary>
        public void Clear() {
            _cellDataEntries.Clear();
            _cellDataCache?.Clear();
            _cacheBuilt = false;
        }
        
        #endregion
        
        #region Data Access
        
        /// <summary>
        /// Gets cell data at the native data resolution.
        /// </summary>
        /// <param name="cellIndex">Cell index at the data resolution.</param>
        /// <returns>The cell data, or default if not found.</returns>
        public PlanetCellData GetData(int cellIndex) {
            BuildCacheIfNeeded();
            
            if (_cellDataCache.TryGetValue(cellIndex, out var data)) {
                return data;
            }
            
            throw new ArgumentException($"Cell {cellIndex} not found in data store.");
        }
        
        /// <summary>
        /// Gets cell data with automatic resolution sampling.
        /// If the target resolution differs from data resolution, finds the corresponding cell.
        /// </summary>
        /// <param name="cellIndex">Cell index at the target resolution.</param>
        /// <param name="targetResolution">The resolution of the cell index.</param>
        /// <returns>The cell data (sampled if necessary).</returns>
        public PlanetCellData GetDataAtResolution(int cellIndex, int targetResolution) {
            if (targetResolution == _dataResolution) {
                return GetData(cellIndex);
            }
            
            // Map the cell index from target resolution to data resolution
            int dataCellIndex = ResolutionSampler.MapCellIndex(cellIndex, targetResolution, _dataResolution);
            return GetData(dataCellIndex);
        }
        
        /// <summary>
        /// Sets cell data at the native data resolution.
        /// </summary>
        /// <param name="cellIndex">Cell index at the data resolution.</param>
        /// <param name="data">The data to set.</param>
        public void SetData(int cellIndex, PlanetCellData data) {
            BuildCacheIfNeeded();
            
            _cellDataCache[cellIndex] = data;
            
            // Update serialized list
            int existingIndex = _cellDataEntries.FindIndex(e => e.CellIndex == cellIndex);
            var entry = new PlanetCellDataEntry { CellIndex = cellIndex, Data = data };
            
            if (existingIndex >= 0) {
                _cellDataEntries[existingIndex] = entry;
            } else {
                _cellDataEntries.Add(entry);
            }
        }
        
        /// <summary>
        /// Sets cell data with automatic resolution mapping.
        /// </summary>
        /// <param name="cellIndex">Cell index at the target resolution.</param>
        /// <param name="targetResolution">The resolution of the cell index.</param>
        /// <param name="data">The data to set.</param>
        public void SetDataAtResolution(int cellIndex, int targetResolution, PlanetCellData data) {
            if (targetResolution == _dataResolution) {
                SetData(cellIndex, data);
                return;
            }
            
            // Map the cell index from target resolution to data resolution
            int dataCellIndex = ResolutionSampler.MapCellIndex(cellIndex, targetResolution, _dataResolution);
            SetData(dataCellIndex, data);
        }
        
        /// <summary>
        /// Checks if data exists for a specific cell.
        /// </summary>
        public bool HasDataForCell(int cellIndex) {
            BuildCacheIfNeeded();
            return _cellDataCache.ContainsKey(cellIndex);
        }
        
        /// <summary>
        /// Gets all cell data as a read-only dictionary.
        /// </summary>
        public IReadOnlyDictionary<int, PlanetCellData> GetAllData() {
            BuildCacheIfNeeded();
            return _cellDataCache;
        }
        
        #endregion
        
        #region Bulk Operations
        
        /// <summary>
        /// Sets data for multiple cells at once.
        /// </summary>
        /// <param name="cellData">Dictionary of cell index to data.</param>
        public void SetBulkData(Dictionary<int, PlanetCellData> cellData) {
            BuildCacheIfNeeded();
            
            foreach (var kvp in cellData) {
                SetData(kvp.Key, kvp.Value);
            }
        }
        
        /// <summary>
        /// Imports data from arrays (useful for CSV import).
        /// </summary>
        /// <param name="resolution">The resolution of the data.</param>
        /// <param name="cellIndices">Array of cell indices.</param>
        /// <param name="cellData">Array of corresponding cell data.</param>
        public void ImportFromArrays(int resolution, int[] cellIndices, PlanetCellData[] cellData) {
            if (cellIndices.Length != cellData.Length) {
                throw new ArgumentException("Cell indices and data arrays must have the same length.");
            }
            
            _dataResolution = resolution;
            _cellDataEntries.Clear();
            _cacheBuilt = false;
            
            for (int i = 0; i < cellIndices.Length; i++) {
                _cellDataEntries.Add(new PlanetCellDataEntry {
                    CellIndex = cellIndices[i],
                    Data = cellData[i]
                });
            }
            
            BuildCacheIfNeeded();
        }
        
        /// <summary>
        /// Exports data to arrays (useful for CSV export).
        /// </summary>
        /// <param name="cellIndices">Output array of cell indices.</param>
        /// <param name="cellData">Output array of cell data.</param>
        public void ExportToArrays(out int[] cellIndices, out PlanetCellData[] cellData) {
            cellIndices = new int[_cellDataEntries.Count];
            cellData = new PlanetCellData[_cellDataEntries.Count];
            
            for (int i = 0; i < _cellDataEntries.Count; i++) {
                cellIndices[i] = _cellDataEntries[i].CellIndex;
                cellData[i] = _cellDataEntries[i].Data;
            }
        }
        
        #endregion
        
        #region Cache Management
        
        private void BuildCacheIfNeeded() {
            if (_cacheBuilt && _cellDataCache != null) return;
            
            _cellDataCache = new Dictionary<int, PlanetCellData>();
            
            foreach (var entry in _cellDataEntries) {
                _cellDataCache[entry.CellIndex] = entry.Data;
            }
            
            _cacheBuilt = true;
        }
        
        /// <summary>
        /// Invalidates the runtime cache. Call after deserialization.
        /// </summary>
        public void InvalidateCache() {
            _cacheBuilt = false;
            _cellDataCache = null;
        }
        
        private void OnEnable() {
            InvalidateCache();
        }
        
        #endregion
    }
    
    #endregion
    
    #region PlanetCellDataEntry
    
    /// <summary>
    /// Serializable entry for storing cell data with its index.
    /// Used for Unity serialization since dictionaries aren't directly serializable.
    /// </summary>
    [Serializable]
    public struct PlanetCellDataEntry {
        /// <summary>
        /// Cell index in the dual mesh.
        /// </summary>
        public int CellIndex;
        
        /// <summary>
        /// The planetary data for this cell.
        /// </summary>
        public PlanetCellData Data;
    }
    
    #endregion
}
