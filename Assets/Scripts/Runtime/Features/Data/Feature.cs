using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;
namespace Basanos.Runtime.Features.Data {
    #region Feature
    
    /// <summary>
    /// Represents a geological feature on the planet surface.
    /// Features exist within a specific time range and have a spherical polygon geometry.
    /// </summary>
    /// <summary>
    /// Serializable entry for a kinematic driver with its type.
    /// Required because Unity cannot serialize dictionaries directly.
    /// </summary>
    [Serializable]
    public class SerializableDriverEntry {
        public KinematicDriverType DriverType;
        [SerializeReference] public BaseKinematicDriver Driver;
        
        public SerializableDriverEntry() { }
        public SerializableDriverEntry(KinematicDriverType type, BaseKinematicDriver driver) {
            DriverType = type;
            Driver = driver;
        }
    }
    
    [Serializable]
    public class Feature : ISerializationCallbackReceiver {
        #region Fields
        
        /// <summary>
        /// Unique identifier for this feature.
        /// </summary>
        public string ID;

        /// <summary>
        /// Visual color for rendering this feature.
        /// </summary>
        public Color VisualColor;

        /// <summary>
        /// The type of geological feature.
        /// </summary>
        public FeatureType Type;

        /// <summary>
        /// All polygons defining the feature's boundary.
        /// Supports multiple unconnected regions.
        /// Stored as normalized cartesian direction vectors.
        /// </summary>
        public List<List<Double3>> SphericalPolygons = new();

        public TemporalRange TemporalRange;
        
        #endregion
        
        #region Forces
        
        /// <summary>
        /// Serializable list of driver entries for Unity serialization.
        /// </summary>
        [SerializeField]
        private List<SerializableDriverEntry> _serializedDrivers = new();
        
        /// <summary>
        /// Runtime dictionary of forces by type. Reconstructed from _serializedDrivers.
        /// </summary>
        [NonSerialized]
        public Dictionary<KinematicDriverType, List<BaseKinematicDriver>> Forces = new();

        public int ForceCount() {
            int count = 0;
            
            if (Forces == null || Forces.Count == 0) return count;
            foreach (var list in Forces.Values)
                if (list is { Count: > 0 })
                    count += list.Count;
            
            return count;
        }
        
        /// <summary>
        /// Gets whether this feature has any forces defined (of any type).
        /// </summary>
        public bool HasForces() {
            if (Forces == null || Forces.Count == 0) return false;
            foreach (var list in Forces.Values) if (list != null && list.Count > 0) return true;
            return false;
        }

        public int ForceCount(KinematicDriverType type) => Forces.ContainsKey(type) ? Forces[type].Count : 0;

        /// <summary>
        /// Gets whether this feature has any forces of the specified type.
        /// </summary>
        /// <param name="type">The type of kinematic driver to check for.</param>
        public bool HasForce(KinematicDriverType type) => Forces.ContainsKey(type) && Forces[type] != null && Forces[type].Count > 0;

        public void AddForce(KinematicDriverType type, BaseKinematicDriver kinematicDriver) {
            if (!Forces.ContainsKey(type)) Forces[type] = new List<BaseKinematicDriver>();
            Forces[type].Add(kinematicDriver);
        }

        #endregion

        // #region Kinematics
        //
        // /// <summary>
        // /// List of point forces applied to this feature.
        // /// Forces are converted to rotations and composed using quaternion multiplication.
        // /// </summary>
        // public List<PointTractionForce> PointForces = new();
        //
        // /// <summary>
        // /// Gets whether this feature has any point forces defined.
        // /// </summary>
        // public bool HasPointForces => PointForces != null && PointForces.Count > 0;
        //
        // /// <summary>
        // /// List of trench forces applied to this feature.
        // /// Trench forces apply traction along a line segment (great circle arc).
        // /// </summary>
        // public List<TrenchTractionForce> TrenchForces = new();
        //
        // /// <summary>
        // /// Gets whether this feature has any trench forces defined.
        // /// </summary>
        // public bool HasTrenchForces => TrenchForces != null && TrenchForces.Count > 0;
        //
        // /// <summary>
        // /// List of rotational axis forces applied to this feature.
        // /// Rotational forces define an Euler pole and angular velocity for plate rotation.
        // /// </summary>
        // public List<RotationalAxisForce> RotationalForces = new();
        //
        // /// <summary>
        // /// Gets whether this feature has any rotational axis forces defined.
        // /// </summary>
        // public bool HasRotationalForces => RotationalForces != null && RotationalForces.Count > 0;
        //
        // #endregion

        // #region Stress Analysis
        //
        // /// <summary>
        // /// List of nested craton feature IDs that should be treated as rigid blocks.
        // /// These features will use rigid body DOFs (rotation only) in stress analysis.
        // /// </summary>
        // public List<string> NestedCratonIDs = new();
        //
        // /// <summary>
        // /// Gets whether this feature has any nested cratons defined.
        // /// </summary>
        // public bool HasNestedCratons => NestedCratonIDs != null && NestedCratonIDs.Count > 0;
        //
        // #endregion

        #region Constructors

        /// <summary>
        /// Creates a new feature with default values.
        /// </summary>
        public Feature() {
            ID = Guid.NewGuid().ToString();
            Type = FeatureType.Craton;
            VisualColor = Color.gray;
            //
            SphericalPolygons = new List<List<Double3>>();
            //
            TemporalRange = new ();
            //
            Forces = new Dictionary<KinematicDriverType, List<BaseKinematicDriver>>();
        }

        /// <summary>
        /// Creates a new feature with specified parameters.
        /// </summary>
        public Feature(string id, FeatureType type, List<Double3> sphericalPolygon, TemporalRange temporalRange, Color color) {
            ID = id;
            Type = type;
            VisualColor = color;
            //
            SphericalPolygons = new List<List<Double3>> { sphericalPolygon };
            //
            TemporalRange = new TemporalRange() {
                StartTimestamp = temporalRange.StartTimestamp,
                EndTimestamp = temporalRange.EndTimestamp
            };
            //
            Forces = new Dictionary<KinematicDriverType, List<BaseKinematicDriver>>();
        }

        /// <summary>
        /// Creates a new feature with specified parameters including kinematics.
        /// </summary>
        public Feature(string id, FeatureType type, List<Double3> sphericalPolygon, TemporalRange temporalRange, Color color, Dictionary<KinematicDriverType, List<BaseKinematicDriver>> forces) {
            ID = id;
            Type = type;
            VisualColor = color;
            //
            SphericalPolygons = new List<List<Double3>> { sphericalPolygon };
            //
            TemporalRange = temporalRange;
            //
            Forces = forces ?? new Dictionary<KinematicDriverType, List<BaseKinematicDriver>>();
        }

        #endregion

        #region Serialization

        /// <summary>
        /// Called before Unity serializes this object.
        /// Converts the Forces dictionary to the serializable list format.
        /// </summary>
        public void OnBeforeSerialize() {
            _serializedDrivers.Clear();
            if (Forces == null) return;
            
            foreach (var kvp in Forces) {
                if (kvp.Value == null) continue;
                foreach (var driver in kvp.Value) {
                    if (driver != null) {
                        _serializedDrivers.Add(new SerializableDriverEntry(kvp.Key, driver));
                    }
                }
            }
        }

        /// <summary>
        /// Called after Unity deserializes this object.
        /// Reconstructs the Forces dictionary from the serializable list.
        /// </summary>
        public void OnAfterDeserialize() {
            Forces = new Dictionary<KinematicDriverType, List<BaseKinematicDriver>>();
            if (_serializedDrivers == null) return;
            
            foreach (var entry in _serializedDrivers) {
                if (entry?.Driver == null) continue;
                
                if (!Forces.TryGetValue(entry.DriverType, out var list)) {
                    list = new List<BaseKinematicDriver>();
                    Forces[entry.DriverType] = list;
                }
                list.Add(entry.Driver);
            }
        }

        #endregion

        #region Cells

        public CellCollection BuildCellCollection(int resolution) {
            if (SphericalPolygons.Count == 0) return new CellCollection(resolution);
            
            var combined = new CellCollection(resolution);
            foreach (var polygon in SphericalPolygons) {
                var partial = CellCollection.FromPolygon(resolution, polygon);
                if (partial != null) combined.Set.UnionWith(partial.Set);
            }
            combined.Boundary = combined.TraceBoundary();
            return combined;
        }
        
        public int GetCellCount(int resolution) => BuildCellCollection(resolution).Set.Count;
        
        /// <summary>
        /// Calculates approximate area in km² assuming Earth radius.
        /// </summary>
        public double GetAreaKm2(int resolution) {
            const double EarthSurfaceAreaKm2 = 510.1e6;
            int totalCells = (10 * (1 << (2 * resolution))) + 2; // Icosahedron cell count formula
            double cellAreaKm2 = EarthSurfaceAreaKm2 / totalCells;
            return GetCellCount(resolution) * cellAreaKm2;
        }

        public Dictionary<int, MaterialData> BuildMaterialMap(CellCollection cellCollection) {
            var map = new Dictionary<int, MaterialData>();

            foreach (var cellIndex in cellCollection.Set) {
                map[cellIndex] = Type switch {
                    FeatureType.Craton => MaterialData.CreateDefault(CrustalBasementType.Continental, ContinentalKind.Craton),
                    FeatureType.ContinentalCrust => MaterialData.CreateDefault(CrustalBasementType.Continental, ContinentalKind.Generic),
                    FeatureType.OceanicCrust => MaterialData.CreateDefault(CrustalBasementType.Oceanic),
                    _ => throw new Exception($"Unknown feature type: {Type}")
                };
            }

            return map;
        }
        
        
        #endregion
        
    }
    
    #endregion
}
