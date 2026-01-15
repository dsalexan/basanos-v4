using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Planet;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Drivers {
    /// <summary>
    /// Computes per-cell surface velocities from driver features in the hierarchy.
    /// Supports configurable force propagation directions (upwards, downwards, sideways).
    /// </summary>
    public class VelocityResolver {
        
        #region Main API
        
        /// <summary>
        /// Computes per-cell surface velocities for a target feature based on all affecting drivers in the hierarchy.
        /// </summary>
        /// <param name="targetFeature">The geometry feature to compute velocities for.</param>
        /// <param name="rootFeature">The root of the hierarchy (to find all drivers).</param>
        /// <param name="cellCollection">The cell collection for the target feature.</param>
        /// <param name="materials">Material data for mobility scaling.</param>
        /// <param name="velocityScale">Global scale factor for velocities.</param>
        /// <returns>Dictionary mapping cell indices to computed velocities.</returns>
        public Dictionary<int, Double3> ComputeCellVelocities(
            Feature targetFeature,
            Feature rootFeature,
            CellCollection cellCollection,
            Dictionary<int, MaterialData> materials,
            double velocityScale = 1.0) {
            
            // Initialize all cells with zero velocity
            var velocities = new Dictionary<int, Double3>();
            foreach (int cellIndex in cellCollection.Set) velocities[cellIndex] = Double3.zero;
            
            // Collect all drivers in the hierarchy
            var allDrivers = rootFeature.GetAllDriversInSubtree();
            
            // Accumulate velocity contributions from all drivers that affect this target
            foreach (var driverFeature in allDrivers) {
                if (!DoesDriverAffect(driverFeature, targetFeature, rootFeature)) continue;
                
                AccumulateDriverVelocity(driverFeature, cellCollection, velocities, velocityScale);
            }
            
            // Apply mobility scaling and ensure tangent projection
            foreach (int cellIndex in cellCollection.Set) {
                var cell = cellCollection.Dual.GetCell(cellIndex);
                if (!materials.TryGetValue(cell.Index, out var material)) continue;
                
                Double3 v = velocities[cellIndex];
                Double3 v1 = v * material.Mobility;
                v1 -= cell.Centre * Double3.Dot(v1, cell.Centre);  // Project to tangent plane
                
                velocities[cellIndex] = v1;
            }
            
            return velocities;
        }
        
        /// <summary>
        /// Computes the velocity at a single point on the sphere from a feature's drivers.
        /// This is a lightweight method for boundary classification and similar use cases.
        /// </summary>
        /// <param name="position">Position on the sphere (will be normalized).</param>
        /// <param name="feature">The feature whose drivers should be considered.</param>
        /// <returns>Velocity vector tangent to the sphere at the given position.</returns>
        public Double3 ComputeVelocityAtPoint(Double3 position, Feature feature) {
            position = position.normalized;
            Double3 velocity = Double3.zero;
            
            if (feature == null) return velocity;
            
            // Accumulate from all driver children
            foreach (var driverFeature in feature.GetDriverChildren()) {
                if (!driverFeature.HasDriverData) continue;
                velocity += ComputeDriverVelocityAtPoint(position, driverFeature);
            }
            
            // Project to tangent plane
            velocity -= position * Double3.Dot(velocity, position);
            return velocity;
        }
        
        /// <summary>
        /// Computes the effective angular velocity vector (omega) for a plate-like feature.
        /// Sums contributions from all RotationalAxisDriver children.
        /// For non-rotational drivers, approximates the effect at the feature's center.
        /// </summary>
        /// <param name="feature">The feature to compute omega for.</param>
        /// <returns>Angular velocity vector (rad/time unit).</returns>
        public Double3 ComputeAngularVelocity(Feature feature) {
            if (feature == null) return Double3.zero;
            
            Double3 omega = Double3.zero;
            
            foreach (var driverFeature in feature.GetDriverChildren()) {
                if (!driverFeature.HasDriverData) continue;
                
                if (driverFeature.DriverData is RotationalAxisDriverData rotational) {
                    // Direct conversion from cm/y to angular velocity
                    // omega = v / r, where r = Earth radius in cm (6371 * 100 = 637100 cm)
                    double angularSpeed = rotational.Velocity / (Earth.RadiusCm);
                    omega += rotational.Axis * angularSpeed;
                }
                // For Point and Trench drivers, they're position-dependent
                // and don't contribute to a single whole-plate omega
            }
            
            return omega;
        }
        
        /// <summary>
        /// Computes velocity contribution from a single driver at a point.
        /// </summary>
        private Double3 ComputeDriverVelocityAtPoint(Double3 position, Feature driverFeature) {
            var driverData = driverFeature.DriverData;
            
            switch (driverFeature.Type) {
                case FeatureType.RotationalAxisDriver: {
                    var driver = (RotationalAxisDriverData)driverData;
                    if (Math.Abs(driver.Velocity) < Double3.kEpsilon) return Double3.zero;
                    
                    // omega = v / r (convert cm/y to angular velocity)
                    double angularVelocity = driver.Velocity / (Earth.RadiusCm);
                    return Double3.Cross(driver.Axis * angularVelocity, position);
                }
                
                case FeatureType.PointVelocityDriver: {
                    var driver = (PointDriverData)driverData;
                    if (Math.Abs(driver.Velocity) < Double3.kEpsilon) return Double3.zero;
                    
                    Double3 axis = driver.GetRotationAxis(position);
                    double angularVelocity = driver.Velocity / (Earth.RadiusCm);
                    return Double3.Cross(axis * angularVelocity, position);
                }
                
                case FeatureType.TrenchVelocityDriver: {
                    var driver = (TrenchDriverData)driverData;
                    if (Math.Abs(driver.Velocity) < Double3.kEpsilon) return Double3.zero;
                    
                    Double3 tractionDir = driver.GetTractionDirection(position);
                    if (tractionDir.sqrMagnitude < Double3.kEpsilon) return Double3.zero;
                    
                    double dist = driver.GetDistanceToTrench(position);
                    double weight = 1.0 / (1.0 + dist * dist * 10.0);
                    
                    // Scale from cm/y to consistent units
                    return tractionDir * driver.Velocity * weight / (Earth.RadiusCm);
                }
                
                case FeatureType.SubductionZoneDriver: {
                    var driver = (SubductionZoneDriverData)driverData;
                    Double3 velocity = driver.GetVelocityAtPoint(position);
                    // Scale from cm/y to consistent units
                    return velocity / (Earth.RadiusCm);
                }
                
                default:
                    return Double3.zero;
            }
        }
        
        #endregion
        
        #region Propagation Logic
        
        /// <summary>
        /// Determines if a driver affects a target feature based on propagation direction.
        /// </summary>
        public bool DoesDriverAffect(Feature driver, Feature target, Feature root) {
            if (driver == target) return false;
            if (!driver.HasDriverData) return false;
            
            var direction = driver.DriverData.PropagationDirection;
            if (direction == ForcePropagationDirection.None) return false;
            
            // Sideways: same parent
            if (direction.HasFlag(ForcePropagationDirection.Sideways)) {
                if (AreSiblings(driver, target)) return true;
            }
            
            // Upwards: is target an ancestor of driver?
            if (direction.HasFlag(ForcePropagationDirection.Upwards)) {
                if (IsAncestor(target, driver, root)) return true;
            }
            
            // Downwards: is target a descendant of driver's parent (excluding driver's subtree)?
            if (direction.HasFlag(ForcePropagationDirection.Downwards)) {
                if (IsAffectedByDownwardsPropagation(driver, target, root)) return true;
            }
            
            return false;
        }
        
        /// <summary>
        /// Returns true if a and b share the same parent.
        /// </summary>
        private bool AreSiblings(Feature a, Feature b) {
            if (a == null || b == null) return false;
            if (string.IsNullOrEmpty(a.ParentID) && string.IsNullOrEmpty(b.ParentID)) return true; // both roots
            return a.ParentID == b.ParentID;
        }
        
        /// <summary>
        /// Returns true if potentialAncestor is an ancestor of feature.
        /// </summary>
        private bool IsAncestor(Feature potentialAncestor, Feature feature, Feature root) {
            if (potentialAncestor == null || feature == null) return false;
            
            // Walk up from feature to root
            Feature current = FindParent(feature, root);
            while (current != null) {
                if (current.ID == potentialAncestor.ID) return true;
                current = FindParent(current, root);
            }
            
            return false;
        }
        
        /// <summary>
        /// Returns true if target is affected by driver's downwards propagation.
        /// Downwards means: target is a descendant of any of driver's siblings.
        /// </summary>
        private bool IsAffectedByDownwardsPropagation(Feature driver, Feature target, Feature root) {
            // Find driver's parent
            Feature driverParent = FindParent(driver, root);
            if (driverParent == null) return false;
            
            // Check if target is a descendant of any sibling of driver
            foreach (var sibling in driverParent.Children) {
                if (sibling.ID == driver.ID) continue; // skip driver itself
                if (sibling.ID == target.ID) return true; // direct sibling
                if (IsDescendantOf(target, sibling)) return true;
            }
            
            return false;
        }
        
        /// <summary>
        /// Returns true if target is a descendant of ancestor.
        /// </summary>
        private bool IsDescendantOf(Feature target, Feature ancestor) {
            if (ancestor.Children == null) return false;
            
            foreach (var child in ancestor.Children) {
                if (child.ID == target.ID) return true;
                if (IsDescendantOf(target, child)) return true;
            }
            
            return false;
        }
        
        /// <summary>
        /// Finds the parent of a feature within the hierarchy rooted at root.
        /// </summary>
        private Feature FindParent(Feature feature, Feature root) {
            if (feature == null || root == null) return null;
            if (string.IsNullOrEmpty(feature.ParentID)) return null;
            
            return FindFeatureById(root, feature.ParentID);
        }
        
        /// <summary>
        /// Recursively finds a feature by ID in the subtree.
        /// </summary>
        private Feature FindFeatureById(Feature root, string id) {
            if (root.ID == id) return root;
            
            if (root.Children == null) return null;
            foreach (var child in root.Children) {
                var found = FindFeatureById(child, id);
                if (found != null) return found;
            }
            
            return null;
        }
        
        #endregion
        
        #region Velocity Accumulation
        
        private void AccumulateDriverVelocity(Feature driverFeature, CellCollection cellCollection, Dictionary<int, Double3> velocities, double scale) {
            if (!driverFeature.HasDriverData) return;
            
            var driverData = driverFeature.DriverData;
            
            switch (driverFeature.Type) {
                case FeatureType.RotationalAxisDriver:
                    AccumulateRotationalDriverVelocity(cellCollection, velocities, (RotationalAxisDriverData)driverData, scale);
                    break;
                case FeatureType.PointVelocityDriver:
                    AccumulatePointDriverVelocity(cellCollection, velocities, (PointDriverData)driverData, scale);
                    break;
                case FeatureType.TrenchVelocityDriver:
                    AccumulateTrenchDriverVelocity(cellCollection, velocities, (TrenchDriverData)driverData, scale);
                    break;
                case FeatureType.SubductionZoneDriver:
                    AccumulateSubductionZoneDriverVelocity(cellCollection, velocities, (SubductionZoneDriverData)driverData, scale);
                    break;
            }
        }
        
        private void AccumulateRotationalDriverVelocity(CellCollection cellCollection, Dictionary<int, Double3> velocities, RotationalAxisDriverData driver, double scale) {
            if (Math.Abs(driver.Velocity) < Double3.kEpsilon) return;
            
            Double3 axis = driver.GetRotationAxis(cellCollection.GetCentre());
            double angularVelocityAroundAxis = driver.Velocity * Rotation.CmPerYToRadPerMy * scale;

            foreach (var cellIndex in cellCollection.Set) {
                var cell = cellCollection.Dual.GetCell(cellIndex);
                
                Double3 velocity = Double3.Cross(axis * angularVelocityAroundAxis, cell.Centre);
                velocity -= cell.Centre * Double3.Dot(velocity, cell.Centre);
                
                velocities[cellIndex] += velocity;
            }
        }

        private void AccumulatePointDriverVelocity(CellCollection cellCollection, Dictionary<int, Double3> velocities, PointDriverData driver, double scale) {
            if (Math.Abs(driver.Velocity) < Double3.kEpsilon) return;
            
            Double3 axis = driver.GetRotationAxis(cellCollection.GetCentre());
            double angularVelocityAroundAxis = driver.Velocity * Rotation.CmPerYToRadPerMy * scale;

            foreach (var cellIndex in cellCollection.Set) {
                var cell = cellCollection.Dual.GetCell(cellIndex);
                
                Double3 velocity = Double3.Cross(axis * angularVelocityAroundAxis, cell.Centre);
                velocity -= cell.Centre * Double3.Dot(velocity, cell.Centre);
                
                velocities[cellIndex] += velocity;
            }
        }

        private void AccumulateTrenchDriverVelocity(CellCollection cellCollection, Dictionary<int, Double3> velocities, TrenchDriverData driver, double scale) {
            if (Math.Abs(driver.Velocity) < Double3.kEpsilon) return;

            foreach (var cellIndex in cellCollection.Set) {
                var cell = cellCollection.Dual.GetCell(cellIndex);
                
                Double3 tractionDir = driver.GetTractionDirection(cell.Centre);
                if (tractionDir.sqrMagnitude < Double3.kEpsilon) continue;
                
                double dist = driver.GetDistanceToTrench(cell.Centre);
                double weight = 1.0 / (1.0 + dist * dist * 10.0);
                
                Double3 v_tangent = tractionDir * driver.Velocity * weight * scale;
                velocities[cellIndex] += v_tangent;
            }
        }
        
        private void AccumulateSubductionZoneDriverVelocity(CellCollection cellCollection, Dictionary<int, Double3> velocities, SubductionZoneDriverData driver, double scale) {
            if (Math.Abs(driver.ConvergenceRate) < Double3.kEpsilon && 
                Math.Abs(driver.RollbackRate) < Double3.kEpsilon && 
                Math.Abs(driver.TrenchParallelRate) < Double3.kEpsilon) return;

            foreach (var cellIndex in cellCollection.Set) {
                var cell = cellCollection.Dual.GetCell(cellIndex);
                
                Double3 velocity = driver.GetVelocityAtPoint(cell.Centre);
                if (velocity.sqrMagnitude < Double3.kEpsilon) continue;
                
                // Ensure velocity is tangent to sphere
                velocity -= cell.Centre * Double3.Dot(velocity, cell.Centre);
                velocities[cellIndex] += velocity * scale;
            }
        }
        
        #endregion
    }
}
