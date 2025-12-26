using System;
using System.Collections.Generic;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
namespace Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure {
    /// <summary>
    /// Complete analysis record for a single edge between two cells.
    /// Contains edge geometry, residual kinematics, failure ratios, and multi-band visualization weights.
    /// All kinematic values are based on RESIDUAL velocities (after subtracting rigid motion).
    /// </summary>
    [Serializable]
    public struct EdgeAnalysisRecord {
        public Edge Edge;

        // Edge Geometry
        public Double3 Midpoint;
        public Double3 Normal; // perpendicular to edge in tangent plane at midpoint. Points from ACell toward BCell (approximately).
        public Double3 Tangent; // Tangent direction along the edge in tangent plane at midpoint.
        public double ArcLength; // Arc length between cell centers (great circle distance).
        
        // Edge Kinematics
        public double ΔResidualVelocityNormal;
        public double ΔResidualVelocityTangent;
        public double StrainRateNormal; // Positive = opening, Negative = closing
        public double StrainRateTangent; // Sliding velocity
        
        // FailureRatios
        public double RiftRatio;
        public double ThrustRatio;
        public double TransformRatio;
        public double MaximumRatio; // Maximum of all failure ratios: max(RiftRatio, ThrustRatio, ShearRatio)
        public FailureMode DominantMode;
        public bool WouldFailNow;

        /// <summary>
        /// Computes edge geometry at the midpoint of two cell centers.
        /// </summary>
        /// <param name="posA">Center of cell A (normalized).</param>
        /// <param name="posB">Center of cell B (normalized).</param>
        public void ComputeEdgeGeometry(Double3 posA, Double3 posB) {
            // Normalize input positions
            Double3 upA = posA.normalized;
            Double3 upB = posB.normalized;
            
            // Midpoint on sphere (normalized average of A and B)
            Midpoint = (upA + upB).normalized;
            
            // Normal: direction from A toward B, projected to tangent plane at midpoint.
            // This is perpendicular to the Voronoi edge, pointing across the cell boundary.
            Double3 aToB = upB - upA;
            Double3 normalProj = aToB - Midpoint * Double3.Dot(aToB, Midpoint);
            double normalMag = normalProj.magnitude;
            if (normalMag > Double3.kEpsilon) Normal = normalProj / normalMag;
            else Normal = Double3.zero; // A and B are coincident or antipodal
            
            // Tangent: perpendicular to Normal, in tangent plane (along the edge).
            // Cross(Midpoint, Normal) is perpendicular to both, hence in tangent plane and along edge.
            Tangent = Double3.Cross(Midpoint, Normal).normalized;
            // Tangent is unit length since Midpoint and Normal are unit and perpendicular
            
            // Arc length between cell centers (great circle distance in radians)
            double dot = Double3.Dot(upA, upB);
            dot = Math.Clamp(dot, -1.0, 1.0);
            ArcLength = Math.Acos(dot);
        }

        public void ComputeEdgeKinematics(Dictionary<int, Double3> residuals) {
            double L = Math.Max(ArcLength, Double3.kEpsilon);
            
            // Retrieve the internal deformation velocities (residuals from the rigid motion fit).
            // These are the "leftover" velocities not explained by the plate's bulk rotation.
            Double3 vrA = residuals.TryGetValue(Edge.ACell, out var va) ? va : Double3.zero;
            Double3 vrB = residuals.TryGetValue(Edge.BCell, out var vb) ? vb : Double3.zero;
            
            // Compute relative velocity: how is cell B moving as seen from cell A?
            Double3 Δvr = vrB - vrA;
            
            // Project deltaV onto the edge's local basis:
            // - Normal: perpendicular to the edge, pointing from A towards B.
            //   Positive DvNormal => B is moving away from A (extension/rifting).
            //   Negative DvNormal => B is moving toward A (compression/thrusting).
            // - Tangent: parallel to the edge.
            //   Non-zero DvTangent => B is sliding along the edge (shear/strike-slip).
            ΔResidualVelocityNormal = Double3.Dot(Δvr, Normal);
            ΔResidualVelocityTangent = Double3.Dot(Δvr, Tangent);
            
            // Convert velocity difference to strain rate by dividing by the edge's arc length.
            // This gives a normalized rate of deformation (e.g., per My or per second).
            StrainRateNormal = ΔResidualVelocityNormal / L;
            StrainRateTangent = ΔResidualVelocityTangent / L;
        }
        
        
        /// <summary>
        /// Determines the dominant failure mode from individual ratios.
        /// Includes oblique mode detection (transtension/transpression).
        /// </summary>
        public static FailureMode DetermineDominantMode(double riftRatio, double thrustRatio, double shearRatio, double obliqueThreshold = 0.3) {
            double maxRatio = Math.Max(Math.Max(riftRatio, thrustRatio), shearRatio);
            
            if (maxRatio < Double3.kEpsilon) return FailureMode.None;
            
            // Check for oblique modes (significant both normal and shear)
            bool hasSignificantShear = shearRatio >= obliqueThreshold * maxRatio;
            bool hasSignificantRift = riftRatio >= obliqueThreshold * maxRatio;
            bool hasSignificantThrust = thrustRatio >= obliqueThreshold * maxRatio;
            
            // Transtension: significant rift + shear
            if (hasSignificantRift && hasSignificantShear && riftRatio > thrustRatio)
                return FailureMode.Transtension;
            
            // Transpression: significant thrust + shear
            if (hasSignificantThrust && hasSignificantShear && thrustRatio > riftRatio)
                return FailureMode.Transpression;
            
            // Pure modes - pick the maximum
            if (riftRatio >= thrustRatio && riftRatio >= shearRatio) return FailureMode.Rift;
            if (thrustRatio >= riftRatio && thrustRatio >= shearRatio) return FailureMode.Thrust;
            return FailureMode.Transform;
        }
    }
}
