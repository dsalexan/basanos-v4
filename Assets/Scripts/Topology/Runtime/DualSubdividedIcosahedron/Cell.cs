using System;
using System.Collections.Generic;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
namespace Basanos.Topology.Runtime.DualSubdividedIcosahedron {
    #region Cell
    
    /// <summary>
    /// Cached information for a cell in the dual of a subdivided icosahedron (colloquially a hexasphere).
    /// </summary>
    public sealed class Cell {
        #region Fields
        
        public int Index;
        public Vertex Vertex;
        public Double3 Centre;
        public List<Double3> Boundary;
        public List<Vertex> Neighbourhood;
        public bool IsPentagon;
        
        /// <summary>First tangent basis vector (perpendicular to Centre).</summary>
        public Double3 E1;
        
        /// <summary>Second tangent basis vector (perpendicular to Centre and E1).</summary>
        public Double3 E2;
        
        #endregion
        
        #region Constructor
        
        public Cell() {
            Boundary = new List<Double3>();
            Neighbourhood = new List<Vertex>();
        }
        
        #endregion
        
        #region Tangent Operations
        
        /// <summary>
        /// Projects a 3D vector onto the tangent plane at this cell.
        /// </summary>
        public Double3 ProjectToTangent(Double3 v) {
            double radialComponent = Double3.Dot(v, Centre);
            return v - Centre * radialComponent;
        }
        
        /// <summary>
        /// Converts a 3D tangent vector to 2D local coordinates (E1, E2).
        /// </summary>
        public (double, double) ToLocal(Double3 v) {
            Double3 tangent = ProjectToTangent(v);
            return (Double3.Dot(tangent, E1), Double3.Dot(tangent, E2));
        }
        
        /// <summary>
        /// Converts 2D local coordinates to 3D tangent vector.
        /// </summary>
        public Double3 FromLocal(double q0, double q1) {
            return E1 * q0 + E2 * q1;
        }
        
        #endregion
        
        #region Static Tangent Helpers
        
        /// <summary>
        /// Computes orthonormal tangent basis for a point on the unit sphere.
        /// Returns (e1, e2) perpendicular to the center.
        /// </summary>
        public static (Double3 e1, Double3 e2) ComputeOrthonormalBasis(Double3 center) {
            // Choose a reference vector not parallel to center
            Double3 reference = Math.Abs(center.y) < 0.9 
                ? Double3.up 
                : Double3.right;
            
            // First tangent vector: perpendicular to both center and reference
            Double3 e1 = Double3.Cross(reference, center);
            if (e1.sqrMagnitude < Double3.kEpsilon) {
                // Fallback if parallel
                e1 = Double3.Cross(Double3.forward, center);
            }
            e1 = e1.normalized;
            
            // Second tangent vector: perpendicular to both center and e1
            Double3 e2 = Double3.Cross(center, e1).normalized;
            
            return (e1, e2);
        }
        
        /// <summary>
        /// Computes the unit edge direction in the tangent plane at the midpoint.
        /// Used for axial spring calculations.
        /// </summary>
        public static Double3 ComputeEdgeTangent(Double3 xi, Double3 xj) {
            // Midpoint on sphere
            Double3 m = (xi + xj).normalized;
            
            // Edge vector projected to tangent plane at midpoint
            Double3 edge = xj - xi;
            Double3 tangentEdge = edge - m * Double3.Dot(edge, m);
            
            if (tangentEdge.sqrMagnitude < Double3.kEpsilon) {
                // Cells are at same location or antipodal - use fallback
                return Double3.zero;
            }
            
            return tangentEdge.normalized;
        }
        
        /// <summary>
        /// Computes the arc length (angular distance) between two cell centers.
        /// </summary>
        public static double ComputeArcLength(Double3 xi, Double3 xj) {
            double dot = Double3.Dot(xi, xj);
            dot = Math.Clamp(dot, -1.0, 1.0);
            return Math.Acos(dot); // Returns radians
        }
        
        #endregion
    }
    
    #endregion
}
