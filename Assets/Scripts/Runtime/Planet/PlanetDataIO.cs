using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Basanos.Topology.DualSubdividedIcosahedron;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Static utility class for importing and exporting planetary cell data to/from CSV files.
    /// Handles resolution metadata and data parsing.
    /// </summary>
    public static class PlanetDataIO {
        #region Constants
        
        /// <summary>Resolution metadata prefix in CSV files.</summary>
        public const string ResolutionPrefix = "#RESOLUTION=";
        
        /// <summary>CSV header line (extended with tectonic parameters).</summary>
        public const string HeaderLine = "CellIndex,Stiffness,Thickness,Basement,ContinentalKind,SedimentThickness,OceanicAge,TensileStrength,Cohesion,FrictionCoeff,CompressYield,Mobility,DensityProxy";
        
        /// <summary>Legacy header for backward compatibility (basic columns only).</summary>
        public const string LegacyHeaderLine = "CellIndex,Stiffness,Thickness";
        
        /// <summary>Default file extension.</summary>
        public const string FileExtension = ".csv";
        
        #endregion
        
        #region Import Methods
        
        /// <summary>
        /// Loads planetary data from a CSV file into a PlanetDataStore.
        /// </summary>
        /// <param name="filePath">Path to the CSV file.</param>
        /// <param name="store">The PlanetDataStore to populate. If null, a new one is created.</param>
        /// <returns>The populated PlanetDataStore, or null if loading failed.</returns>
        public static PlanetDataStore LoadFromCSV(string filePath, PlanetDataStore store = null) {
            if (!File.Exists(filePath)) {
                Debug.LogError($"PlanetDataIO: File not found: {filePath}");
                return null;
            }
            
            try {
                var lines = File.ReadAllLines(filePath);
                return ParseCSVLines(lines, store);
            }
            catch (Exception ex) {
                Debug.LogError($"PlanetDataIO: Failed to load CSV: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// Loads planetary data from CSV content string.
        /// </summary>
        /// <param name="csvContent">The CSV content as a string.</param>
        /// <param name="store">The PlanetDataStore to populate. If null, a new one is created.</param>
        /// <returns>The populated PlanetDataStore, or null if parsing failed.</returns>
        public static PlanetDataStore LoadFromCSVString(string csvContent, PlanetDataStore store = null) {
            if (string.IsNullOrWhiteSpace(csvContent)) {
                Debug.LogError("PlanetDataIO: CSV content is empty.");
                return null;
            }
            
            try {
                var lines = csvContent.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                return ParseCSVLines(lines, store);
            }
            catch (Exception ex) {
                Debug.LogError($"PlanetDataIO: Failed to parse CSV: {ex.Message}");
                return null;
            }
        }
        
        /// <summary>
        /// Parses CSV lines into a PlanetDataStore.
        /// </summary>
        private static PlanetDataStore ParseCSVLines(string[] lines, PlanetDataStore store) {
            if (lines.Length < 2) {
                Debug.LogError("PlanetDataIO: CSV file is too short (needs resolution + header + data).");
                return null;
            }
            
            int resolution = -1;
            int dataStartIndex = 0;
            
            // Parse metadata and find data start
            for (int i = 0; i < lines.Length; i++) {
                string line = lines[i].Trim();
                
                // Skip empty lines
                if (string.IsNullOrWhiteSpace(line)) continue;
                
                // Parse resolution metadata
                if (line.StartsWith(ResolutionPrefix)) {
                    string resStr = line.Substring(ResolutionPrefix.Length).Trim();
                    if (!int.TryParse(resStr, out resolution)) {
                        Debug.LogError($"PlanetDataIO: Invalid resolution value: {resStr}");
                        return null;
                    }
                    continue;
                }
                
                // Skip comments
                if (line.StartsWith("#")) continue;
                
                // Check for header line
                if (line.StartsWith("CellIndex", StringComparison.OrdinalIgnoreCase)) {
                    dataStartIndex = i + 1;
                    break;
                }
            }
            
            if (resolution < 0) {
                Debug.LogError("PlanetDataIO: No resolution metadata found in CSV. Expected line: #RESOLUTION=N");
                return null;
            }
            
            // Create or prepare store
            if (store == null) {
                store = ScriptableObject.CreateInstance<PlanetDataStore>();
            }
            store.Clear();
            
            // Parse data lines
            var cellIndices = new List<int>();
            var cellData = new List<PlanetCellData>();
            
            for (int i = dataStartIndex; i < lines.Length; i++) {
                string line = lines[i].Trim();
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                
                if (TryParseDataLine(line, out int cellIndex, out PlanetCellData data)) {
                    cellIndices.Add(cellIndex);
                    cellData.Add(data);
                }
            }
            
            if (cellIndices.Count == 0) {
                Debug.LogWarning("PlanetDataIO: No valid data lines found in CSV.");
            }
            
            store.ImportFromArrays(resolution, cellIndices.ToArray(), cellData.ToArray());
            
            Debug.Log($"PlanetDataIO: Loaded {cellIndices.Count} cells at resolution {resolution}");
            return store;
        }
        
        /// <summary>
        /// Parses a single data line from the CSV.
        /// Supports both legacy (3 columns) and extended (13 columns) formats.
        /// </summary>
        private static bool TryParseDataLine(string line, out int cellIndex, out PlanetCellData data) {
            cellIndex = -1;
            data = default;
            
            var parts = line.Split(',');
            if (parts.Length < 3) {
                Debug.LogWarning($"PlanetDataIO: Skipping malformed line: {line}");
                return false;
            }
            
            try {
                // Parse CellIndex
                if (!int.TryParse(parts[0].Trim(), out cellIndex)) return false;
                
                // Parse Stiffness
                if (!double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double stiffness)) {
                    stiffness = PlanetCellData.DefaultContinentalStiffness;
                }
                
                // Parse Thickness
                if (!double.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double thickness)) {
                    thickness = 1.0;
                }
                
                // Check if this is extended format (13+ columns)
                if (parts.Length >= 13) {
                    // Parse extended tectonic parameters
                    CrustalBasementType crustalBasement = CrustalBasementType.Oceanic;
                    if (int.TryParse(parts[3].Trim(), out int basementInt)) {
                        crustalBasement = (CrustalBasementType)basementInt;
                    } else if (Enum.TryParse<CrustalBasementType>(parts[3].Trim(), true, out var basementEnum)) {
                        crustalBasement = basementEnum;
                    }
                    
                    ContinentalKind continentalKind = ContinentalKind.Generic;
                    if (int.TryParse(parts[4].Trim(), out int kindInt)) {
                        continentalKind = (ContinentalKind)kindInt;
                    } else if (Enum.TryParse<ContinentalKind>(parts[4].Trim(), true, out var kindEnum)) {
                        continentalKind = kindEnum;
                    }
                    
                    float.TryParse(parts[5].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float sedimentThickness);
                    float.TryParse(parts[6].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float oceanicAge);
                    
                    if (!float.TryParse(parts[7].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float tensileStrength))
                        tensileStrength = PlanetCellData.DefaultOceanicTensileStrength;
                    if (!float.TryParse(parts[8].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float cohesion))
                        cohesion = PlanetCellData.DefaultOceanicCohesion;
                    if (!float.TryParse(parts[9].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float frictionCoeff))
                        frictionCoeff = PlanetCellData.DefaultFrictionCoeff;
                    if (!float.TryParse(parts[10].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float compressYield))
                        compressYield = PlanetCellData.DefaultCompressYield;
                    if (!float.TryParse(parts[11].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float mobility))
                        mobility = PlanetCellData.DefaultOceanicMobility;
                    if (!float.TryParse(parts[12].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float densityProxy))
                        densityProxy = PlanetCellData.DefaultOceanicDensity;
                    
                    data = new PlanetCellData(
                        stiffness, thickness,
                        crustalBasement, continentalKind,
                        sedimentThickness, oceanicAge,
                        tensileStrength, cohesion, frictionCoeff, compressYield,
                        mobility, densityProxy);
                } else {
                    // Legacy format - use defaults for tectonic parameters
                    data = new PlanetCellData(stiffness, thickness);
                }
                
                return true;
            }
            catch (Exception ex) {
                Debug.LogWarning($"PlanetDataIO: Error parsing line '{line}': {ex.Message}");
                return false;
            }
        }
        
        #endregion
        
        #region Export Methods
        
        /// <summary>
        /// Saves a PlanetDataStore to a CSV file.
        /// </summary>
        /// <param name="store">The data store to save.</param>
        /// <param name="filePath">Path to the output CSV file.</param>
        /// <returns>True if save was successful.</returns>
        public static bool SaveToCSV(PlanetDataStore store, string filePath) {
            if (store == null) {
                Debug.LogError("PlanetDataIO: Cannot save null store.");
                return false;
            }
            
            try {
                string csvContent = GenerateCSVContent(store);
                
                // Ensure directory exists
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) {
                    Directory.CreateDirectory(directory);
                }
                
                File.WriteAllText(filePath, csvContent);
                Debug.Log($"PlanetDataIO: Saved {store.CellCount} cells to {filePath}");
                return true;
            }
            catch (Exception ex) {
                Debug.LogError($"PlanetDataIO: Failed to save CSV: {ex.Message}");
                return false;
            }
        }
        
        /// <summary>
        /// Generates CSV content from a PlanetDataStore.
        /// </summary>
        /// <param name="store">The data store to convert.</param>
        /// <returns>CSV content as a string.</returns>
        public static string GenerateCSVContent(PlanetDataStore store) {
            var sb = new StringBuilder();
            
            // Write resolution metadata
            sb.AppendLine($"{ResolutionPrefix}{store.DataResolution}");
            
            // Write header
            sb.AppendLine(HeaderLine);
            
            // Write data
            store.ExportToArrays(out int[] indices, out PlanetCellData[] data);
            
            for (int i = 0; i < indices.Length; i++) {
                sb.AppendLine(FormatDataLine(indices[i], data[i]));
            }
            
            return sb.ToString();
        }
        
        /// <summary>
        /// Formats a single data line for CSV output (extended format with all tectonic parameters).
        /// </summary>
        private static string FormatDataLine(int cellIndex, PlanetCellData data) {
            return string.Format(CultureInfo.InvariantCulture,
                "{0},{1:F6},{2:F6},{3},{4},{5:F4},{6:F4},{7:F4},{8:F4},{9:F4},{10:F4},{11:F4},{12:F4}",
                cellIndex,
                data.Stiffness,
                data.Thickness,
                (int)data.crustalBasement,
                (int)data.ContinentalKind,
                data.SedimentThickness,
                data.OceanicAge,
                data.TensileStrength,
                data.Cohesion,
                data.FrictionCoeff,
                data.CompressYield,
                data.Mobility,
                data.DensityProxy);
        }
        
        #endregion
        
        #region Template Generation
        
        /// <summary>
        /// Creates a template CSV file with all cell indices for a given resolution.
        /// All cells are initialized with default values.
        /// </summary>
        /// <param name="resolution">The mesh resolution.</param>
        /// <param name="filePath">Path to the output CSV file.</param>
        /// <param name="defaultStiffness">Default stiffness value for all cells.</param>
        /// <param name="defaultThickness">Default thickness value for all cells.</param>
        /// <returns>True if creation was successful.</returns>
        public static bool ExportTemplate(int resolution, string filePath, 
            double defaultStiffness = PlanetCellData.DefaultOceanicStiffness,
            double defaultThickness = 1.0) {
            
            try {
                var dual = Builder.GetOrBuild(resolution);
                int cellCount = dual.Cells.Length;
                var defaultData = new PlanetCellData(defaultStiffness, defaultThickness);
                
                var sb = new StringBuilder();
                
                // Write metadata
                sb.AppendLine($"{ResolutionPrefix}{resolution}");
                sb.AppendLine($"# Template generated for {cellCount} cells at resolution {resolution}");
                
                // Write header
                sb.AppendLine(HeaderLine);
                
                // Write default data for all cells
                for (int i = 0; i < cellCount; i++) {
                    sb.AppendLine(FormatDataLine(i, defaultData));
                }
                
                // Ensure directory exists
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) {
                    Directory.CreateDirectory(directory);
                }
                
                File.WriteAllText(filePath, sb.ToString());
                Debug.Log($"PlanetDataIO: Exported template with {cellCount} cells at resolution {resolution} to {filePath}");
                return true;
            }
            catch (Exception ex) {
                Debug.LogError($"PlanetDataIO: Failed to export template: {ex.Message}");
                return false;
            }
        }
        
        /// <summary>
        /// Creates a template with randomized stiffness values.
        /// Useful for generating test data.
        /// </summary>
        /// <param name="resolution">The mesh resolution.</param>
        /// <param name="filePath">Path to the output CSV file.</param>
        /// <param name="oceanicRatio">Ratio of cells that should have oceanic stiffness (0-1).</param>
        /// <param name="seed">Random seed for reproducible results.</param>
        public static bool ExportRandomizedTemplate(int resolution, string filePath, 
            float oceanicRatio = 0.7f, int seed = 42) {
            
            try {
                var dual = Builder.GetOrBuild(resolution);
                int cellCount = dual.Cells.Length;
                var random = new System.Random(seed);
                
                var sb = new StringBuilder();
                
                // Write metadata
                sb.AppendLine($"{ResolutionPrefix}{resolution}");
                sb.AppendLine($"# Randomized template for {cellCount} cells (oceanic ratio: {oceanicRatio})");
                
                // Write header
                sb.AppendLine(HeaderLine);
                
                // Write randomized data for all cells
                for (int i = 0; i < cellCount; i++) {
                    double stiffness;
                    if (random.NextDouble() < oceanicRatio) {
                        stiffness = PlanetCellData.DefaultOceanicStiffness;
                    } else {
                        // Split remaining between continental and cratonic
                        stiffness = random.NextDouble() < 0.8 
                            ? PlanetCellData.DefaultContinentalStiffness 
                            : PlanetCellData.DefaultCratonStiffness;
                    }
                    
                    var data = new PlanetCellData(stiffness, 1.0);
                    sb.AppendLine(FormatDataLine(i, data));
                }
                
                // Ensure directory exists
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) {
                    Directory.CreateDirectory(directory);
                }
                
                File.WriteAllText(filePath, sb.ToString());
                Debug.Log($"PlanetDataIO: Exported randomized template to {filePath}");
                return true;
            }
            catch (Exception ex) {
                Debug.LogError($"PlanetDataIO: Failed to export randomized template: {ex.Message}");
                return false;
            }
        }
        
        #endregion
        
        #region Validation
        
        /// <summary>
        /// Validates a CSV file without fully loading it.
        /// Checks for required metadata and basic structure.
        /// </summary>
        /// <param name="filePath">Path to the CSV file.</param>
        /// <param name="errorMessage">Error message if validation fails.</param>
        /// <returns>True if the file appears valid.</returns>
        public static bool ValidateCSV(string filePath, out string errorMessage) {
            errorMessage = null;
            
            if (!File.Exists(filePath)) {
                errorMessage = $"File not found: {filePath}";
                return false;
            }
            
            try {
                var lines = File.ReadAllLines(filePath);
                
                bool hasResolution = false;
                bool hasHeader = false;
                int dataLineCount = 0;
                
                foreach (var line in lines) {
                    string trimmed = line.Trim();
                    if (string.IsNullOrWhiteSpace(trimmed)) continue;
                    
                    if (trimmed.StartsWith(ResolutionPrefix)) {
                        hasResolution = true;
                    } else if (trimmed.StartsWith("CellIndex", StringComparison.OrdinalIgnoreCase)) {
                        hasHeader = true;
                    } else if (!trimmed.StartsWith("#") && hasHeader) {
                        dataLineCount++;
                    }
                }
                
                if (!hasResolution) {
                    errorMessage = "Missing resolution metadata (expected: #RESOLUTION=N)";
                    return false;
                }
                
                if (!hasHeader) {
                    errorMessage = "Missing CSV header line";
                    return false;
                }
                
                if (dataLineCount == 0) {
                    errorMessage = "No data rows found";
                    return false;
                }
                
                return true;
            }
            catch (Exception ex) {
                errorMessage = $"Error reading file: {ex.Message}";
                return false;
            }
        }
        
        #endregion
    }
}
