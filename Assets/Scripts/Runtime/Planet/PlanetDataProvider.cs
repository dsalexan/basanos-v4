using System;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    #region PlanetDataProvider
    
    /// <summary>
    /// Unified service for accessing planetary cell data from the global PlanetDataStore.
    /// Handles resolution sampling automatically.
    /// </summary>
    public class PlanetDataProvider {
        #region Singleton
        
        private static PlanetDataProvider _instance;
        
        /// <summary>
        /// Gets the singleton instance of PlanetDataProvider.
        /// Creates a new instance with default settings if none exists.
        /// </summary>
        public static PlanetDataProvider Instance {
            get {
                if (_instance == null) {
                    _instance = new PlanetDataProvider();
                }
                return _instance;
            }
        }
        
        /// <summary>
        /// Sets the singleton instance. Useful for testing or custom initialization.
        /// </summary>
        public static void SetInstance(PlanetDataProvider provider) {
            _instance = provider;
        }
        
        /// <summary>
        /// Resets the singleton instance.
        /// </summary>
        public static void ResetInstance() {
            _instance = null;
        }
        
        #endregion
        
        #region Fields
        
        private PlanetDataStore _globalStore;
        
        #endregion
        
        #region Properties
        
        /// <summary>
        /// Gets the global planet data store.
        /// Throws if no store is configured.
        /// </summary>
        public PlanetDataStore GlobalStore {
            get {
                if (_globalStore == null) {
                    throw new InvalidOperationException(
                        "PlanetDataProvider: No global store configured. " +
                        "Call SetGlobalStore() or LoadFromCSV() before accessing data.");
                }
                return _globalStore;
            }
        }
        
        /// <summary>
        /// Gets the data resolution from the global store.
        /// Throws if no store is configured.
        /// </summary>
        public int DataResolution => GlobalStore.DataResolution;

        /// <summary>
        /// Returns true when a global store is configured and cell data can be queried safely.
        /// </summary>
        public bool HasGlobalStore => _globalStore != null;
        
        #endregion
        
        #region Constructors
        
        /// <summary>
        /// Creates a new PlanetDataProvider with no global store.
        /// A store must be set via SetGlobalStore() or LoadFromCSV() before use.
        /// </summary>
        public PlanetDataProvider() {
            _globalStore = null;
        }
        
        /// <summary>
        /// Creates a new PlanetDataProvider with the specified global store.
        /// </summary>
        /// <param name="globalStore">The global data store. Must not be null.</param>
        public PlanetDataProvider(PlanetDataStore globalStore) {
            _globalStore = globalStore ?? throw new ArgumentNullException(nameof(globalStore));
        }
        
        #endregion
        
        #region Data Access - Core Methods
        
        /// <summary>
        /// Gets cell data from the global store.
        /// This is the primary method for consumers to query cell data.
        /// </summary>
        /// <param name="cellIndex">Cell index at the query resolution.</param>
        /// <param name="queryResolution">The resolution of the cell index.</param>
        /// <returns>MaterialData from the global store.</returns>
        /// <exception cref="InvalidOperationException">Thrown if no global store is configured.</exception>
        public MaterialData GetCellData(int cellIndex, int queryResolution) {
            return GlobalStore.GetDataAtResolution(cellIndex, queryResolution);
        }

        /// <summary>
        /// Attempts to get cell data without throwing when no global store is configured.
        /// </summary>
        public bool TryGetCellData(int cellIndex, int queryResolution, out MaterialData data) {
            if (_globalStore == null) {
                data = default;
                return false;
            }

            data = _globalStore.GetDataAtResolution(cellIndex, queryResolution);
            return true;
        }
        
        /// <summary>
        /// Gets cell data at the global store's native resolution.
        /// No resolution sampling is performed.
        /// </summary>
        /// <param name="cellIndex">Cell index at the data resolution.</param>
        /// <returns>MaterialData from the global store.</returns>
        /// <exception cref="InvalidOperationException">Thrown if no global store is configured.</exception>
        public MaterialData GetCellDataAtNativeResolution(int cellIndex) {
            return GetCellData(cellIndex, GlobalStore.DataResolution);
        }
        
        #endregion
        
        #region Store Management
        
        /// <summary>
        /// Sets the global data store.
        /// </summary>
        /// <param name="store">The data store to use. Must not be null.</param>
        public void SetGlobalStore(PlanetDataStore store) {
            _globalStore = store ?? throw new ArgumentNullException(nameof(store));
        }
        
        /// <summary>
        /// Loads global data from a CSV file.
        /// </summary>
        /// <param name="filePath">Path to the CSV file.</param>
        /// <exception cref="InvalidOperationException">Thrown if loading fails.</exception>
        public void LoadFromCSV(string filePath) {
            var store = PlanetDataIO.LoadFromCSV(filePath);
            if (store == null) {
                throw new InvalidOperationException($"Failed to load planet data from: {filePath}");
            }
            _globalStore = store;
        }
        
        /// <summary>
        /// Saves global data to a CSV file.
        /// </summary>
        /// <param name="filePath">Path to the output CSV file.</param>
        /// <exception cref="InvalidOperationException">Thrown if no global store is configured.</exception>
        public void SaveToCSV(string filePath) {
            if (!PlanetDataIO.SaveToCSV(GlobalStore, filePath)) {
                throw new InvalidOperationException($"Failed to save planet data to: {filePath}");
            }
        }
        
        /// <summary>
        /// Initializes a new empty global store at the specified resolution.
        /// </summary>
        /// <param name="resolution">Mesh resolution.</param>
        public void InitializeNewStore(int resolution) {
            var store = ScriptableObject.CreateInstance<PlanetDataStore>();
            store.Initialize(resolution);
            _globalStore = store;
        }
        
        #endregion
        
        #region Query Context
        
        /// <summary>
        /// Creates a query context for efficient repeated queries with the same resolution.
        /// </summary>
        /// <param name="queryResolution">The resolution for all queries.</param>
        /// <returns>A query context for efficient repeated queries.</returns>
        public QueryContext CreateQueryContext(int queryResolution) {
            return new QueryContext(this, queryResolution);
        }

        /// <summary>
        /// Attempts to create a query context without throwing when no global store is configured.
        /// </summary>
        public bool TryCreateQueryContext(int queryResolution, out QueryContext context) {
            if (_globalStore == null) {
                context = null;
                return false;
            }

            context = new QueryContext(this, queryResolution);
            return true;
        }
        
        #endregion
    }
    
    #endregion
    
    #region QueryContext
    
    /// <summary>
    /// Cached query context for efficient repeated cell data queries.
    /// Pre-binds resolution for faster lookups.
    /// </summary>
    public class QueryContext {
        #region Fields
        
        private readonly PlanetDataProvider _provider;
        private readonly int _queryResolution;
        
        #endregion
        
        #region Properties
        
        /// <summary>
        /// Gets the query resolution for this context.
        /// </summary>
        public int QueryResolution => _queryResolution;
        
        #endregion
        
        #region Constructor
        
        /// <summary>
        /// Creates a new query context.
        /// </summary>
        internal QueryContext(PlanetDataProvider provider, int queryResolution) {
            _provider = provider;
            _queryResolution = queryResolution;
        }
        
        #endregion
        
        #region Query Methods
        
        /// <summary>
        /// Gets cell data using this context's settings.
        /// </summary>
        public MaterialData GetCellData(int cellIndex) {
            return _provider.GetCellData(cellIndex, _queryResolution);
        }
        
        #endregion
        
        #region Tectonic Query Methods
        
        /// <summary>
        /// Gets the tensile strength for a cell.
        /// </summary>
        public float GetTensileStrength(int cellIndex) {
            return GetCellData(cellIndex).OpeningTensileStrength;
        }
        
        /// <summary>
        /// Gets the cohesion for a cell.
        /// </summary>
        public float GetCohesion(int cellIndex) {
            return GetCellData(cellIndex).Cohesion;
        }
        
        /// <summary>
        /// Gets the friction coefficient for a cell.
        /// </summary>
        public float GetFrictionCoeff(int cellIndex) {
            return GetCellData(cellIndex).FrictionCoefficient;
        }
        
        /// <summary>
        /// Gets the compressive yield threshold for a cell.
        /// </summary>
        public float GetCompressYield(int cellIndex) {
            return GetCellData(cellIndex).CompressYieldThreshold;
        }
        
        /// <summary>
        /// Gets the temperature for a cell (°C).
        /// </summary>
        public float GetTemperature(int cellIndex) {
            return GetCellData(cellIndex).Temperature;
        }
        
        /// <summary>
        /// Gets the hydration for a cell (ppm H2O).
        /// </summary>
        public float GetHydration(int cellIndex) {
            return GetCellData(cellIndex).Hydration;
        }
        
        /// <summary>
        /// Gets the sediment thickness for a cell.
        /// </summary>
        public float GetSedimentThickness(int cellIndex) {
            return GetCellData(cellIndex).SedimentThickness;
        }
        
        #endregion
    }
    
    #endregion
}
