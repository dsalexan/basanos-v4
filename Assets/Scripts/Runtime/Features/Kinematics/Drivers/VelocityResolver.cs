using System;
using System.Collections.Generic;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Drivers {
    /// <summary>
    /// Computes per-cell surface velocities from a feature's forces.
    /// Accumulates contributions from all force types (point traction, trench, rotational)
    /// and applies mobility scaling with tangent plane projection.
    /// </summary>
    public class VelocityResolver {
        
        /// <summary>
        /// Computes per-cell surface velocities from the feature's forces.
        /// </summary>
        /// <param name="feature">The feature containing forces.</param>
        /// <param name="cellCollection">The cell collection defining the domain.</param>
        /// <param name="queryContext">Query context for cell data access.</param>
        /// <param name="velocityScale">Global scale factor for velocities.</param>
        /// <returns>Dictionary mapping cell indices to computed velocities.</returns>
        public Dictionary<int, Double3> ComputeCellVelocities(CellCollection cellCollection, Dictionary<int, MaterialData> materials, Dictionary<KinematicDriverType, List<BaseKinematicDriver>> drivers, double velocityScale = 1.0) {
            // Initialize all cells with zero velocity
            var velocities = new Dictionary<int, Double3>();
            foreach (int cellIndex in cellCollection.Set) velocities[cellIndex] = Double3.zero;
            
            // Accumulate velocity contributions from all drivers
            var driverTypes = Enum.GetValues(typeof(KinematicDriverType));
            foreach (KinematicDriverType driverType in driverTypes) {
                if (!drivers.TryGetValue(driverType, out var typeDrivers) || typeDrivers == null || typeDrivers.Count == 0) 
                    continue;

                Action<CellCollection, Dictionary<int, Double3>, BaseKinematicDriver, double> accumulator = driverType switch {
                    KinematicDriverType.RotationalAxisVelocity => AccumulateRotationalDriverVelocity,
                    KinematicDriverType.PointVelocity => AccumulatePointDriverVelocity,
                    KinematicDriverType.TrenchVelocity => AccumulateTrenchDriverVelocity,
                    _ => throw new ArgumentException($"Unsupported driver type: {driverType}")
                };
                
                foreach (var driver in typeDrivers) accumulator(cellCollection, velocities, driver, velocityScale);
            }
            
            // Apply mobility scaling and ensure tangent projection
            foreach (int cellIndex in cellCollection.Set) {
                var cell = cellCollection.Dual.GetCell(cellIndex);
                var material = materials[cell.Index];
                
                Double3 v = velocities[cellIndex];
                
                // Scale by mobility
                Double3 v1 = v * material.Mobility;
                v1 -= cell.Centre * Double3.Dot(v1, cell.Centre);  // Project to tangent plane (ensure no radial component)
                
                velocities[cellIndex] = v1;
            }
            
            return velocities;
        }

        private void AccumulateRotationalDriverVelocity(CellCollection cellCollection, Dictionary<int, Double3> velocities, BaseKinematicDriver _driver, double scale) {
            RotationalAxisVelocityDriver driver = (RotationalAxisVelocityDriver)_driver;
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

        private void AccumulatePointDriverVelocity(CellCollection cellCollection, Dictionary<int, Double3> velocities, BaseKinematicDriver _driver, double scale) {
            PointVelocityDriver driver = (PointVelocityDriver)_driver;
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

        private void AccumulateTrenchDriverVelocity(CellCollection cellCollection, Dictionary<int, Double3> velocities, BaseKinematicDriver _driver, double scale) {
            TrenchVelocityDriver driver = (TrenchVelocityDriver)_driver;
            if (Math.Abs(driver.Velocity) < Double3.kEpsilon) return;

            foreach (var cellIndex in cellCollection.Set) {
                var cell = cellCollection.Dual.GetCell(cellIndex);
                
                // Get traction direction from trench
                Double3 tractionDir = driver.GetTractionDirection(cell.Centre);
                if (tractionDir.sqrMagnitude < Double3.kEpsilon) continue;
                
                // Apply distance-based weighting
                double dist = driver.GetDistanceToTrench(cell.Centre);
                double weight = 1.0 / (1.0 + dist * dist * 10.0);
                
                Double3 v_tangent = tractionDir * driver.Velocity * weight * scale;
                velocities[cellIndex] += v_tangent;
            }
        }
    }
}



