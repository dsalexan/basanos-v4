using System;
using System.Collections.Generic;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.Forces {
    /// <summary>
    /// Computes per-cell surface velocities from a feature's forces.
    /// Accumulates contributions from all force types (point traction, trench, rotational)
    /// and applies mobility scaling with tangent plane projection.
    /// </summary>
    public class FeatureVelocityComputer {
        #region Fields
        
        private Feature _feature;
        private CellCollection _cellCollection;
        private Dual _dual;
        private QueryContext _queryContext;
        
        #endregion
        
        #region Main API
        
        /// <summary>
        /// Computes per-cell surface velocities from the feature's forces.
        /// </summary>
        /// <param name="feature">The feature containing forces.</param>
        /// <param name="cellCollection">The cell collection defining the domain.</param>
        /// <param name="queryContext">Query context for cell data access.</param>
        /// <param name="velocityScale">Global scale factor for velocities.</param>
        /// <returns>Dictionary mapping cell indices to computed velocities.</returns>
        public Dictionary<int, Double3> ComputeCellVelocities(
            Feature feature, 
            CellCollection cellCollection, 
            QueryContext queryContext,
            double velocityScale = 1.0) {
            
            _feature = feature;
            _cellCollection = cellCollection;
            _dual = cellCollection.Dual;
            _queryContext = queryContext;
            
            var velocities = new Dictionary<int, Double3>();
            
            // Initialize all cells with zero velocity
            foreach (int cellIndex in _cellCollection.Set) {
                velocities[cellIndex] = Double3.zero;
            }
            
            // Accumulate velocity contributions from all force types
            if (_feature.HasPointForces) {
                foreach (var force in _feature.PointForces) {
                    AccumulatePointForceVelocity(velocities, force, velocityScale);
                }
            }
            
            if (_feature.HasTrenchForces) {
                foreach (var trench in _feature.TrenchForces) {
                    AccumulateTrenchForceVelocity(velocities, trench, velocityScale);
                }
            }
            
            if (_feature.HasRotationalForces) {
                foreach (var rotForce in _feature.RotationalForces) {
                    AccumulateRotationalForceVelocity(velocities, rotForce, velocityScale);
                }
            }
            
            // Apply mobility scaling and ensure tangent projection
            foreach (int cellIndex in _cellCollection.Set) {
                var cellData = _queryContext.GetCellData(cellIndex);
                var cell = _dual.GetCell(cellIndex);
                Double3 v = velocities[cellIndex];
                
                // Scale by mobility
                v = v * cellData.Mobility;
                
                // Project to tangent plane (ensure no radial component)
                v = v - cell.Centre * Double3.Dot(v, cell.Centre);
                
                velocities[cellIndex] = v;
            }
            
            return velocities;
        }
        
        #endregion
        
        #region Point Traction Force
        
        /// <summary>
        /// Accumulates velocity from a point traction force.
        /// </summary>
        private void AccumulatePointForceVelocity(Dictionary<int, Double3> velocities, 
            PointTractionForce force, double scale) {
            
            if (Math.Abs(force.Velocity) < Double3.kEpsilon) return;
            
            foreach (int cellIndex in _cellCollection.Set) {
                var cell = _dual.GetCell(cellIndex);
                
                // Direction toward anchor
                Double3 toAnchor = (force.AnchorPoint - cell.Centre).normalized;
                
                // Project to tangent plane
                Double3 v_tangent = toAnchor - cell.Centre * Double3.Dot(toAnchor, cell.Centre);
                if (v_tangent.sqrMagnitude < Double3.kEpsilon) continue;
                
                v_tangent = v_tangent.normalized * force.Velocity * scale;
                velocities[cellIndex] = velocities[cellIndex] + v_tangent;
            }
        }
        
        #endregion
        
        #region Trench Traction Force
        
        /// <summary>
        /// Accumulates velocity from a trench traction force.
        /// </summary>
        private void AccumulateTrenchForceVelocity(Dictionary<int, Double3> velocities,
            TrenchTractionForce trench, double scale) {
            
            if (Math.Abs(trench.Velocity) < Double3.kEpsilon) return;
            
            foreach (int cellIndex in _cellCollection.Set) {
                var cell = _dual.GetCell(cellIndex);
                
                // Get traction direction from trench
                Double3 tractionDir = trench.GetTractionDirection(cell.Centre);
                if (tractionDir.sqrMagnitude < Double3.kEpsilon) continue;
                
                // Apply distance-based weighting
                double dist = trench.GetDistanceToTrench(cell.Centre);
                double weight = 1.0 / (1.0 + dist * dist * 10.0);
                
                Double3 v_tangent = tractionDir * trench.Velocity * weight * scale;
                velocities[cellIndex] = velocities[cellIndex] + v_tangent;
            }
        }
        
        #endregion
        
        #region Rotational Axis Force
        
        /// <summary>
        /// Accumulates velocity from a rotational axis force.
        /// </summary>
        private void AccumulateRotationalForceVelocity(Dictionary<int, Double3> velocities,
            RotationalAxisForce rotForce, double scale) {
            
            if (Math.Abs(rotForce.Velocity) < Double3.kEpsilon) return;
            
            Double3 axis = rotForce.Axis;
            double omega = rotForce.Velocity * Double3.Deg2Rad; // Convert to radians
            
            foreach (int cellIndex in _cellCollection.Set) {
                var cell = _dual.GetCell(cellIndex);
                
                // Velocity from rotation: v = omega × r
                Double3 velocity = Double3.Cross(axis * omega, cell.Centre) * scale;
                
                // Already tangent for pure rotation, but ensure
                velocity = velocity - cell.Centre * Double3.Dot(velocity, cell.Centre);
                
                velocities[cellIndex] = velocities[cellIndex] + velocity;
            }
        }
        
        #endregion
    }
}



