using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics {
    #region StressCalculator
    
    /// <summary>
    /// Calculates stress distribution for a feature based on force propagation.
    /// Forces are applied at boundary cells facing each anchor point and propagate through the cell network.
    /// </summary>
    public static class StressCalculator {
        #region Data Structures

        /// <summary>
        /// Represents the stress state at a single cell.
        /// </summary>
        public struct CellStress {
            /// <summary>Total magnitude of all forces passing through this cell.</summary>
            public double Magnitude;
            
            /// <summary>
            /// Opposition metric (0-1): how much forces fight each other.
            /// 0 = all forces aligned, 1 = forces completely cancel.
            /// </summary>
            public double Opposition;
            
            /// <summary>Net force direction after vector sum.</summary>
            public Double3 NetDirection;
            
            /// <summary>Number of forces affecting this cell.</summary>
            public int ForceCount;
        }

        /// <summary>
        /// Internal structure for accumulating force vectors at each cell.
        /// </summary>
        struct CellForceAccumulator {
            public List<Double3> ForceVectors;
            public double TotalMagnitude;
            
            public void AddForce(Double3 forceVector) {
                ForceVectors ??= new List<Double3>();
                ForceVectors.Add(forceVector);
                TotalMagnitude += forceVector.magnitude;
            }
        }

        #endregion

        #region Public API

        /// <summary>
        /// Calculates stress for each cell in a feature based on force propagation.
        /// </summary>
        /// <param name="forces">List of forces applied to the feature.</param>
        /// <param name="cellCollection">The cell collection representing the feature.</param>
        /// <param name="featureCentroid">The centroid of the feature (for force direction calculation).</param>
        /// <returns>Dictionary mapping cell index to stress data.</returns>
        public static Dictionary<int, CellStress> CalculateStress(
            List<PointTractionForce> forces,
            CellCollection cellCollection,
            Double3 featureCentroid) {
            
            var result = new Dictionary<int, CellStress>();
            
            if (forces == null || forces.Count == 0 || cellCollection == null || cellCollection.Set.Count == 0) {
                return result;
            }
            
            var dual = cellCollection.Dual;
            var accumulators = new Dictionary<int, CellForceAccumulator>();
            
            // Initialize accumulators for all cells
            foreach (var cellIndex in cellCollection.Set) {
                accumulators[cellIndex] = new CellForceAccumulator();
            }
            
            // For each force, propagate it through the cell network
            foreach (var force in forces) {
                if (Math.Abs(force.Velocity) < 0.0001) continue;
                
                PropagateForce(force, cellCollection, dual, featureCentroid, accumulators);
            }
            
            // Calculate stress metrics from accumulated forces
            foreach (var kvp in accumulators) {
                int cellIndex = kvp.Key;
                var accumulator = kvp.Value;
                
                result[cellIndex] = CalculateCellStress(accumulator);
            }
            
            return result;
        }

        #endregion

        #region Force Propagation

        /// <summary>
        /// Propagates a single force through the cell network.
        /// </summary>
        static void PropagateForce(
            PointTractionForce force,
            CellCollection cellCollection,
            Dual dual,
            Double3 featureCentroid,
            Dictionary<int, CellForceAccumulator> accumulators) {
            
            // Calculate the direction from feature centroid toward anchor
            Double3 forceDirection = (force.AnchorPoint - featureCentroid).normalized;
            if (force.Velocity < 0) forceDirection = -forceDirection; // Away from anchor
            
            // Find boundary cells facing the anchor
            var boundaryCells = GetBoundaryCellsFacingAnchor(cellCollection, dual, force.AnchorPoint);
            
            if (boundaryCells.Count == 0) {
                // No boundary cells face the anchor, apply to all boundary cells
                boundaryCells = new HashSet<int>(cellCollection.TraceBoundary());
            }
            
            // TODO: Implement distance-based force magnitude in the future
            // For now, use uniform force magnitude based on velocity
            double forceMagnitude = Math.Abs(force.Velocity);
            
            // Initialize force at boundary cells
            var visitedCells = new HashSet<int>();
            var frontierCells = new Queue<int>();
            var cellDistances = new Dictionary<int, int>(); // Distance from boundary
            
            foreach (var cellIndex in boundaryCells) {
                frontierCells.Enqueue(cellIndex);
                visitedCells.Add(cellIndex);
                cellDistances[cellIndex] = 0;
                
                // Apply full force at boundary
                var cell = dual.GetCell(cellIndex);
                if (cell != null) {
                    Double3 cellCenter = cell.Centre.normalized;
                    // Force vector tangent to sphere, pointing in force direction
                    Double3 tangentForce = ProjectToTangentPlane(forceDirection, cellCenter) * forceMagnitude;
                    
                    var accumulator = accumulators[cellIndex];
                    accumulator.AddForce(tangentForce);
                    accumulators[cellIndex] = accumulator;
                }
            }
            
            // Propagate force through adjacency (BFS with attenuation)
            int maxDistance = (int)Math.Sqrt(cellCollection.Set.Count); // Rough propagation limit
            
            while (frontierCells.Count > 0) {
                int currentCell = frontierCells.Dequeue();
                int currentDistance = cellDistances[currentCell];
                
                if (currentDistance >= maxDistance) continue;
                
                var neighbours = dual.Neighbourhood[currentCell];
                foreach (var neighbourIndex in neighbours) {
                    // Only propagate to cells within the feature
                    if (!cellCollection.Set.Contains(neighbourIndex)) continue;
                    if (visitedCells.Contains(neighbourIndex)) continue;
                    
                    visitedCells.Add(neighbourIndex);
                    frontierCells.Enqueue(neighbourIndex);
                    cellDistances[neighbourIndex] = currentDistance + 1;
                    
                    // Attenuate force based on distance (linear falloff)
                    double attenuation = 1.0 - ((double)(currentDistance + 1) / (maxDistance + 1));
                    attenuation = Math.Max(0.1, attenuation); // Minimum 10% force
                    
                    var cell = dual.GetCell(neighbourIndex);
                    if (cell != null) {
                        Double3 cellCenter = cell.Centre.normalized;
                        Double3 tangentForce = ProjectToTangentPlane(forceDirection, cellCenter) * forceMagnitude * attenuation;
                        
                        var accumulator = accumulators[neighbourIndex];
                        accumulator.AddForce(tangentForce);
                        accumulators[neighbourIndex] = accumulator;
                    }
                }
            }
        }

        /// <summary>
        /// Gets boundary cells that face toward the anchor point.
        /// </summary>
        static HashSet<int> GetBoundaryCellsFacingAnchor(CellCollection cellCollection, Dual dual, Double3 anchorPoint) {
            var result = new HashSet<int>();
            var boundary = cellCollection.TraceBoundary();
            
            foreach (var cellIndex in boundary) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                
                // Calculate outward normal (away from feature centroid)
                Double3 featureCentroid = CalculateCentroid(cellCollection, dual);
                Double3 outwardNormal = (cellCenter - featureCentroid).normalized;
                
                // Direction from cell to anchor
                Double3 toAnchor = (anchorPoint - cellCenter).normalized;
                
                // Cell faces anchor if outward normal points toward anchor
                double dot = Double3.Dot(outwardNormal, toAnchor);
                if (dot > 0) {
                    result.Add(cellIndex);
                }
            }
            
            return result;
        }

        /// <summary>
        /// Projects a vector onto the tangent plane at a point on the sphere.
        /// </summary>
        static Double3 ProjectToTangentPlane(Double3 vector, Double3 surfaceNormal) {
            // Remove the component parallel to the surface normal
            double dot = Double3.Dot(vector, surfaceNormal);
            Double3 projected = vector - surfaceNormal * dot;
            return projected.sqrMagnitude > Double3.kEpsilon ? projected.normalized : Double3.zero;
        }

        /// <summary>
        /// Calculates the centroid of a cell collection.
        /// </summary>
        static Double3 CalculateCentroid(CellCollection cellCollection, Dual dual) {
            Double3 sum = Double3.zero;
            int count = 0;
            
            foreach (var cellIndex in cellCollection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell != null) {
                    sum += cell.Centre;
                    count++;
                }
            }
            
            return count > 0 ? (sum / count).normalized : Double3.up;
        }

        #endregion

        #region Stress Calculation

        /// <summary>
        /// Calculates stress metrics from accumulated force vectors.
        /// </summary>
        static CellStress CalculateCellStress(CellForceAccumulator accumulator) {
            var stress = new CellStress();
            
            if (accumulator.ForceVectors == null || accumulator.ForceVectors.Count == 0) {
                return stress;
            }
            
            stress.ForceCount = accumulator.ForceVectors.Count;
            stress.Magnitude = accumulator.TotalMagnitude;
            
            // Calculate net force (vector sum)
            Double3 netForce = Double3.zero;
            foreach (var forceVector in accumulator.ForceVectors) {
                netForce += forceVector;
            }
            
            double netMagnitude = netForce.magnitude;
            stress.NetDirection = netMagnitude > Double3.kEpsilon ? netForce.normalized : Double3.zero;
            
            // Calculate opposition: (sum of magnitudes - magnitude of sum) / sum of magnitudes
            // This is 0 when all forces align, approaches 1 when forces cancel
            if (accumulator.TotalMagnitude > Double3.kEpsilon) {
                stress.Opposition = (accumulator.TotalMagnitude - netMagnitude) / accumulator.TotalMagnitude;
                stress.Opposition = Math.Clamp(stress.Opposition, 0.0, 1.0);
            }
            
            return stress;
        }

        #endregion
    }
    
    #endregion
}
