using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Planet;
using UnityEngine;
using UnityEngine.Serialization;

namespace Basanos.Runtime.Features.Data {

    public enum FeatureBorderContourMode {
        Inner,
        Centre,
        Outer
    }
    
    /// <summary>
    /// Represents a geological feature on the planet surface.
    /// Features can be hierarchical with parent-child relationships.
    /// Types include geometry features, container features, and kinematic driver features.
    /// </summary>
    [Serializable]
    public class Feature : ISerializationCallbackReceiver {
        #region Fields
        
        /// <summary>
        /// Unique identifier for this feature.
        /// </summary>
        public string ID;
        
        /// <summary>
        /// Parent feature ID, or null/empty for root features.
        /// </summary>
        public string ParentID;

        /// <summary>
        /// Visual color for rendering this feature's fill area.
        /// </summary>
        [FormerlySerializedAs("VisualColor")]
        public Color FillColor;
        public bool UseFillColor = true;
        public Color BorderColor = Color.black;
        public bool UseBorderColor = true;
        public FeatureBorderContourMode BorderContourMode = FeatureBorderContourMode.Inner;

        /// <summary>
        /// The type of feature (geometry, container, or driver).
        /// </summary>
        public FeatureType Type;

        /// <summary>
        /// All polygons defining the feature's boundary.
        /// Only used for geometry features (Craton, ContinentalCrust, OceanicCrust).
        /// Stored as normalized cartesian direction vectors.
        /// </summary>
        public List<List<Double3>> SphericalPolygons = new();

        public TemporalRange TemporalRange;
        
        /// <summary>
        /// Seed cell index used for initial plate growth (only for Plate features).
        /// </summary>
        public int SeedCell = -1;

        #endregion

        #region Coloring Settings

        /// <summary>
        /// When enabled, uses the color mode from PlanetSettings instead of the local setting.
        /// </summary>
        public bool UsePlanetSettings = false;

        /// <summary>
        /// Method for determining cell colors when not using planet settings.
        /// </summary>
        public PlanetMeshSettings.CellColorMode CellColorMode = PlanetMeshSettings.CellColorMode.Features;

        /// <summary>
        /// Method for determining edge colors between cells.
        /// </summary>
        public PlanetMeshSettings.EdgeColorMode EdgeColorMode = PlanetMeshSettings.EdgeColorMode.SameAsCell;

        /// <summary>
        /// Display/readability width of the feature perimeter ribbon as a fraction of current cell size.
        /// </summary>
        [Range(0.01f, 0.5f)]
        public float PerimeterRibbonWidthFraction = 0.2f;

        // Temporary migration shim for older serialized assets and runtime JSON that still
        // carry the pre-phase-5 EdgeInsetPercentage field name.
        [FormerlySerializedAs("EdgeInsetPercentage")]
        [SerializeField, HideInInspector]
        private float _legacyPerimeterRibbonWidthFraction = -1f;

        #endregion
        
        #region Hierarchy
        
        /// <summary>
        /// Child features. Serialized via _serializedChildren.
        /// </summary>
        [NonSerialized]
        public List<Feature> Children = new();
        
        /// <summary>
        /// Serializable list of children for Unity serialization.
        /// </summary>
        [SerializeField]
        private List<Feature> _serializedChildren = new();

        [SerializeField, HideInInspector]
        private List<Double3> _serializedPolygonVertices = new();
        [SerializeField, HideInInspector]
        private List<int> _serializedPolygonLengths = new();
        
        /// <summary>
        /// Adds a child feature.
        /// </summary>
        public void AddChild(Feature child) {
            if (child == null) return;
            child.ParentID = ID;
            Children ??= new List<Feature>();
            if (!Children.Contains(child)) Children.Add(child);
        }
        
        /// <summary>
        /// Removes a child feature by ID.
        /// </summary>
        public bool RemoveChild(string childID) {
            if (Children == null) return false;
            return Children.RemoveAll(c => c.ID == childID) > 0;
        }
        
        /// <summary>
        /// Gets a child feature by ID.
        /// </summary>
        public Feature GetChild(string childID) {
            return Children?.Find(c => c.ID == childID);
        }
        
        /// <summary>
        /// True if this feature type is a kinematic driver.
        /// </summary>
        public bool IsDriver => Type.IsDriver();
        
        /// <summary>
        /// True if this feature has geometry (cells).
        /// </summary>
        public bool HasGeometry => Type.HasGeometry();
        
        /// <summary>
        /// True if this feature has any driver children.
        /// </summary>
        public bool HasDriverChildren => Children != null && Children.Exists(c => c.IsDriver);
        
        /// <summary>
        /// True if this feature is a container.
        /// </summary>
        public bool IsContainer => Type.IsContainer();
        
        /// <summary>
        /// Gets all driver-type children.
        /// </summary>
        public List<Feature> GetDriverChildren() {
            var result = new List<Feature>();
            if (Children == null) return result;
            foreach (var child in Children) {
                if (child.IsDriver) result.Add(child);
            }
            return result;
        }
        
        /// <summary>
        /// Gets all geometry-type children.
        /// </summary>
        public List<Feature> GetGeometryChildren() {
            var result = new List<Feature>();
            if (Children == null) return result;
            foreach (var child in Children) {
                if (child.HasGeometry) result.Add(child);
            }
            return result;
        }
        
        /// <summary>
        /// Recursively collects all descendants (children, grandchildren, etc.).
        /// </summary>
        public List<Feature> GetAllDescendants() {
            var result = new List<Feature>();
            CollectDescendants(this, result);
            return result;
        }
        
        private static void CollectDescendants(Feature feature, List<Feature> result) {
            if (feature.Children == null) return;
            foreach (var child in feature.Children) {
                result.Add(child);
                CollectDescendants(child, result);
            }
        }
        
        /// <summary>
        /// Recursively collects all driver features in this subtree (including this feature if it's a driver).
        /// </summary>
        public List<Feature> GetAllDriversInSubtree() {
            var result = new List<Feature>();
            CollectDrivers(this, result);
            return result;
        }
        
        private static void CollectDrivers(Feature feature, List<Feature> result) {
            if (feature.IsDriver) result.Add(feature);
            if (feature.Children == null) return;
            foreach (var child in feature.Children) {
                CollectDrivers(child, result);
            }
        }
        
        #endregion
        
        #region Driver Data
        
        /// <summary>
        /// Driver-specific data. Only used when Type is a driver type.
        /// </summary>
        [SerializeReference]
        public DriverData DriverData;
        
        /// <summary>
        /// Gets whether this feature has valid driver data.
        /// </summary>
        public bool HasDriverData => DriverData != null && IsDriver;
        
        #endregion

        #region Edge Feature Data
        
        /// <summary>
        /// Edge feature data. Only used when Type is an edge feature type (RiftZone, SubductionZone, TransformFault).
        /// </summary>
        [SerializeReference]
        public EdgeFeatureData EdgeData;
        
        /// <summary>Gets whether this feature has valid edge data.</summary>
        public bool HasEdgeData => EdgeData != null && Type.IsEdgeFeature();
        
        /// <summary>Gets whether this is an edge feature type.</summary>
        public bool IsEdgeFeature => Type.IsEdgeFeature();
        
        /// <summary>Gets whether this edge feature also drives kinematics.</summary>
        public bool IsKinematicEdgeFeature => Type.IsKinematicEdgeFeature();
        
        #endregion

        #region Constructors

        /// <summary>
        /// Creates a new feature with default values.
        /// </summary>
        public Feature() {
            ID = Guid.NewGuid().ToString();
            ParentID = null;
            Type = FeatureType.Craton;
            FillColor = Color.gray;
            SphericalPolygons = new List<List<Double3>>();
            TemporalRange = new();
            Children = new List<Feature>();
        }

        /// <summary>
        /// Creates a new geometry feature with specified parameters.
        /// </summary>
        public Feature(string id, FeatureType type, List<Double3> sphericalPolygon, TemporalRange temporalRange, Color color) {
            ID = id;
            ParentID = null;
            Type = type;
            FillColor = color;
            SphericalPolygons = new List<List<Double3>> { sphericalPolygon };
            TemporalRange = new TemporalRange() {
                StartTimestamp = temporalRange.StartTimestamp,
                EndTimestamp = temporalRange.EndTimestamp
            };
            Children = new List<Feature>();
        }

        /// <summary>
        /// Creates a new driver feature.
        /// </summary>
        public Feature(string id, FeatureType driverType, DriverData driverData, TemporalRange temporalRange) {
            if (!driverType.IsDriver()) throw new ArgumentException("driverType must be a driver type");
            
            ID = id;
            ParentID = null;
            Type = driverType;
            FillColor = driverData?.Color ?? Color.white;
            SphericalPolygons = new List<List<Double3>>();
            TemporalRange = temporalRange;
            DriverData = driverData;
            Children = new List<Feature>();
        }
        
        /// <summary>
        /// Creates a new container feature.
        /// </summary>
        public Feature(string id, string name, TemporalRange temporalRange, Color color) {
            ID = id;
            ParentID = null;
            Type = FeatureType.Plate;
            FillColor = color;
            SphericalPolygons = new List<List<Double3>>();
            TemporalRange = temporalRange;
            Children = new List<Feature>();
        }

        #endregion

        #region Serialization

        public void OnBeforeSerialize() {
            _serializedChildren = Children ?? new List<Feature>();

            // Flatten polygons for serialization
            _serializedPolygonVertices = new List<Double3>();
            _serializedPolygonLengths = new List<int>();

            if (SphericalPolygons != null) {
                foreach (var poly in SphericalPolygons) {
                    if (poly != null) {
                        _serializedPolygonVertices.AddRange(poly);
                        _serializedPolygonLengths.Add(poly.Count);
                    } else {
                        _serializedPolygonLengths.Add(0);
                    }
                }
            }
        }

        public void OnAfterDeserialize() {
            Children = _serializedChildren ?? new List<Feature>();

            // Reconstruct polygons
            SphericalPolygons = new List<List<Double3>>();
            if (_serializedPolygonLengths != null && _serializedPolygonVertices != null) {
                int offset = 0;
                foreach (int length in _serializedPolygonLengths) {
                    if (length > 0 && offset + length <= _serializedPolygonVertices.Count) {
                        var poly = _serializedPolygonVertices.GetRange(offset, length);
                        SphericalPolygons.Add(poly);
                        offset += length;
                    } else {
                        SphericalPolygons.Add(new List<Double3>());
                    }
                }
            }
            
            // Ensure child ParentIDs are set correctly
            foreach (var child in Children) {
                child.ParentID = ID;
            }

            MigrateLegacyPerimeterRibbonWidth();
        }

        private void MigrateLegacyPerimeterRibbonWidth() {
            if (_legacyPerimeterRibbonWidthFraction < 0.01f) {
                return;
            }

            PerimeterRibbonWidthFraction = Mathf.Clamp(_legacyPerimeterRibbonWidthFraction, 0.01f, 0.5f);
            _legacyPerimeterRibbonWidthFraction = -1f;
        }

        #endregion

        #region Cells

        // public CellCollection BuildCellCollection(int resolution) {
        //     if (!HasGeometry) return new CellCollection(resolution);
        //     if (SphericalPolygons.Count == 0) return new CellCollection(resolution);
        //     
        //     var combined = new CellCollection(resolution);
        //     foreach (var polygon in SphericalPolygons) {
        //         var partial = CellCollection.FromPolygon(resolution, polygon);
        //         if (partial != null) combined.Set.UnionWith(partial.Set);
        //     }
        //     combined.Boundary = combined.TraceBoundary();
        //     return combined;
        // }
        //
        // public int GetCellCount(int resolution) => BuildCellCollection(resolution).Set.Count;
        //
        // /// <summary>
        // /// Calculates approximate area in km² assuming Earth radius.
        // /// </summary>
        // public double GetAreaKm2(int resolution) => GetCellCount(resolution) * (Earth.SurfaceAreaKm2 / Dual.NumberOfCells(resolution));

        // public Dictionary<int, MaterialData> BuildMaterialMap(CellCollection cellCollection) {
        //     var map = new Dictionary<int, MaterialData>();
        //
        //     foreach (var cellIndex in cellCollection.Set) {
        //         map[cellIndex] = Type switch {
        //             FeatureType.Craton => MaterialData.CreateDefault(CrustalBasementType.Continental, ContinentalKind.Craton),
        //             FeatureType.ContinentalCrust => MaterialData.CreateDefault(CrustalBasementType.Continental, ContinentalKind.Generic),
        //             FeatureType.OceanicCrust => MaterialData.CreateDefault(CrustalBasementType.Oceanic),
        //             _ => throw new Exception($"Cannot build material map for non-geometry feature type: {Type}")
        //         };
        //     }
        //
        //     return map;
        // }
        
        #endregion
        
    }
}
