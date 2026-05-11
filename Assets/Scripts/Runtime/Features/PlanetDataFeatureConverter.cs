using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Timeline;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Converts planet data from PlanetDataStore into Feature objects.
    /// Creates separate Craton and ContinentalCrust features from connected components.
    /// </summary>
    public static class PlanetDataFeatureConverter {
        
        /// <summary>
        /// Result of a conversion operation.
        /// </summary>
        public struct ConversionResult {
            public int TotalFeaturesCreated;
            public int CratonFeaturesCreated;
            public int ContinentalFeaturesCreated;
            public int CratonCellCount;
            public int ContinentalCellCount;
            public int OceanicCellCount;
            public List<Feature> CreatedFeatures;
        }
        
        /// <summary>
        /// Options for feature conversion.
        /// </summary>
        public struct ConversionOptions {
            /// <summary>Timeline start value for created features.</summary>
            public double TimelineStart;
            /// <summary>Timeline duration for created features.</summary>
            public double TimelineDuration;
            
            public static ConversionOptions Default => new ConversionOptions {
                TimelineStart = 0,
                TimelineDuration = 1000
            };
        }
        
        /// <summary>
        /// Gets the default color for a feature type.
        /// </summary>
        public static Color GetDefaultColorForType(FeatureType type) {
            return type switch {
                FeatureType.Craton => new Color(0.6f, 0.4f, 0.2f),
                FeatureType.ContinentalCrust => new Color(0.4f, 0.6f, 0.3f),
                FeatureType.OceanicCrust => new Color(0.2f, 0.4f, 0.7f),
                FeatureType.Plate => new Color(0.5f, 0.5f, 0.5f),
                FeatureType.RotationalAxisDriver => new Color(0.8f, 0.3f, 0.3f),
                FeatureType.PointVelocityDriver => new Color(0.3f, 0.3f, 0.8f),
                FeatureType.TrenchVelocityDriver => new Color(0.3f, 0.8f, 0.8f),
                _ => Color.gray
            };
        }
        
        /// <summary>
        /// Creates Craton and ContinentalCrust features from planet data store.
        /// Cratons are extracted first as separate features, then remaining continental cells become ContinentalCrust.
        /// </summary>
        /// <param name="dataStore">The planet data store to read from.</param>
        /// <param name="options">Conversion options.</param>
        /// <returns>Result containing created features and statistics.</returns>
        public static ConversionResult CreateFeaturesFromPlanetData(
            PlanetDataStore dataStore, 
            ConversionOptions options) {
            
            var result = new ConversionResult {
                CreatedFeatures = new List<Feature>()
            };
            
            if (dataStore == null || !dataStore.HasData) {
                Debug.LogWarning("PlanetDataFeatureConverter: No data store or data is empty.");
                return result;
            }
            
            int resolution = dataStore.DataResolution;
            var dual = Builder.GetOrBuild(resolution);
            var allData = dataStore.GetAllData();
            
            // Collect all continental cells AND separate craton subset
            // Cratons are a SUBSET of continental - continental features include all continental cells including cratons
            var allContinentalCells = new HashSet<int>();
            var cratonCells = new HashSet<int>();
            
            foreach (var kvp in allData) {
                int cellIndex = kvp.Key;
                var data = kvp.Value;
                
                if (data.CrustalBasement == CrustalBasementType.Continental) {
                    allContinentalCells.Add(cellIndex);
                    if (data.IsCraton) {
                        cratonCells.Add(cellIndex);
                    }
                }
            }
            
            // Store cell counts
            result.CratonCellCount = cratonCells.Count;
            result.ContinentalCellCount = allContinentalCells.Count;
            result.OceanicCellCount = allData.Count - allContinentalCells.Count;
            
            // Create Craton features first
            if (cratonCells.Count > 0) {
                var cratonCollection = new CellCollection(dual, cratonCells);
                var cratonComponents = cratonCollection.GetConnectedComponents();
                Color cratonColor = GetDefaultColorForType(FeatureType.Craton);
                
                foreach (var component in cratonComponents) {
                    var subCollection = new CellCollection(dual, component);
                    subCollection.Boundary = subCollection.TraceBoundary();
                    var polygon = subCollection.ToPolygon();
                    
                    if (polygon.Count < 3) continue;
                    
                    var feature = new Feature {
                        Type = FeatureType.Craton,
                        TemporalRange = new TemporalRange(options.TimelineStart, options.TimelineStart + options.TimelineDuration),
                        FillColor = cratonColor,
                        UseFillColor = true,
                        SphericalPolygons = new List<List<Double3>> { polygon }
                    };
                    
                    result.CreatedFeatures.Add(feature);
                    result.CratonFeaturesCreated++;
                    result.TotalFeaturesCreated++;
                }
            }
            
            // Create ContinentalCrust features from ALL continental cells (including cratons)
            if (allContinentalCells.Count > 0) {
                var continentalCollection = new CellCollection(dual, allContinentalCells);
                var continentalComponents = continentalCollection.GetConnectedComponents();
                Color continentalColor = GetDefaultColorForType(FeatureType.ContinentalCrust);
                
                foreach (var component in continentalComponents) {
                    var subCollection = new CellCollection(dual, component);
                    subCollection.Boundary = subCollection.TraceBoundary();
                    var polygon = subCollection.ToPolygon();
                    
                    if (polygon.Count < 3) continue;
                    
                    var feature = new Feature {
                        Type = FeatureType.ContinentalCrust,
                        TemporalRange = new TemporalRange(options.TimelineStart, options.TimelineStart + options.TimelineDuration),
                        FillColor = continentalColor,
                        UseFillColor = true,
                        SphericalPolygons = new List<List<Double3>> { polygon }
                    };
                    
                    result.CreatedFeatures.Add(feature);
                    result.ContinentalFeaturesCreated++;
                    result.TotalFeaturesCreated++;
                }
            }
            
            Debug.Log($"PlanetDataFeatureConverter: Created {result.CratonFeaturesCreated} craton + {result.ContinentalFeaturesCreated} continental features " +
                      $"({result.CratonCellCount} craton cells, {result.ContinentalCellCount} continental cells).");
            
            return result;
        }
    }
}
