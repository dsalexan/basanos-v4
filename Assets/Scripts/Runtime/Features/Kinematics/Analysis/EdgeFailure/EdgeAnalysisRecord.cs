using System;
using System.Collections.Generic;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure {
    /// <summary>
    /// Complete analysis record for a single directed half-edge (FromCell -> ToCell).
    /// Contains geometry, residual kinematics, failure ratios based on the FromCell's material properties.
    /// All kinematic values are based on RESIDUAL velocities (after subtracting rigid motion).
    /// </summary>
    [Serializable]
    public struct HalfEdgeAnalysisRecord {
        #region Half-Edge Identity

        public HalfEdge From;
        public HalfEdge To;
        
        // /// <summary>The source cell of this directed half-edge.</summary>
        // public int FromCell;
        //
        // /// <summary>The destination cell of this directed half-edge.</summary>
        // public int ToCell;
        //
        // /// <summary>Index into Dual.Neighbourhood[FromCell] pointing to ToCell.</summary>
        // public int FromNeighbourIndex;
        //
        // /// <summary>Index into Dual.Neighbourhood[ToCell] pointing back to FromCell (reciprocal).</summary>
        // public int ToNeighbourIndex;
        
        #endregion

        #region Geometry
        
        /// <summary>Midpoint on sphere between FromCell and ToCell centers.</summary>
        public Double3 Midpoint;
        
        /// <summary>Normal perpendicular to edge in tangent plane at midpoint. Points from FromCell toward ToCell.</summary>
        public Double3 Normal;
        
        /// <summary>Tangent direction along the edge in tangent plane at midpoint.</summary>
        public Double3 Tangent;
        
        /// <summary>Arc length between cell centers (great circle distance).</summary>
        public double ArcLength;
        
        #endregion
        
        #region Kinematics
        
        /// <summary>Relative residual velocity in the normal direction.</summary>
        public double ΔResidualVelocityNormal;
        
        /// <summary>Relative residual velocity in the tangent direction.</summary>
        public double ΔResidualVelocityTangent;
        
        /// <summary>Strain rate normal to edge. Positive = opening, Negative = closing.</summary>
        public double StrainRateNormal;
        
        /// <summary>Strain rate tangent to edge. Sliding velocity.</summary>
        public double StrainRateTangent;
        
        #endregion
        
        #region Failure Ratios
        
        /// <summary>Rift (tensile) failure ratio.</summary>
        public double RiftRatio;
        
        /// <summary>Thrust (compressive) failure ratio.</summary>
        public double ThrustRatio;
        
        /// <summary>Transform (shear) failure ratio.</summary>
        public double TransformRatio;
        
        /// <summary>Maximum of all failure ratios: max(RiftRatio, ThrustRatio, TransformRatio).</summary>
        public double MaximumRatio;
        
        /// <summary>The dominant failure mode for this half-edge.</summary>
        public FailureMode DominantMode;
        
        /// <summary>True if MaximumRatio >= 1.0 (failure threshold reached).</summary>
        public bool WouldFailNow;
        
        #endregion

        #region Geometry Computation
        
        /// <summary>
        /// Computes half-edge geometry at the midpoint of two cell centers.
        /// Normal points from posFrom toward posTo.
        /// </summary>
        /// <param name="posFrom">Center of the from-cell (normalized).</param>
        /// <param name="posTo">Center of the to-cell (normalized).</param>
        public void ComputeEdgeGeometry(Double3 posFrom, Double3 posTo) {
            // Normalize input positions
            Double3 upFrom = posFrom.normalized;
            Double3 upTo = posTo.normalized;
            
            // Midpoint on sphere (normalized average of From and To)
            Midpoint = (upFrom + upTo).normalized;
            
            // Normal: direction from From toward To, projected to tangent plane at midpoint.
            // This is perpendicular to the Voronoi edge, pointing across the cell boundary.
            Double3 fromToTo = upTo - upFrom;
            Double3 normalProj = fromToTo - Midpoint * Double3.Dot(fromToTo, Midpoint);
            double normalMag = normalProj.magnitude;
            if (normalMag > Double3.kEpsilon) Normal = normalProj / normalMag;
            else Normal = Double3.zero; // From and To are coincident or antipodal
            
            // Tangent: perpendicular to Normal, in tangent plane (along the edge).
            // Cross(Midpoint, Normal) is perpendicular to both, hence in tangent plane and along edge.
            Tangent = Double3.Cross(Midpoint, Normal).normalized;
            
            // Arc length between cell centers (great circle distance in radians)
            double dot = Double3.Dot(upFrom, upTo);
            dot = Math.Clamp(dot, -1.0, 1.0);
            ArcLength = Math.Acos(dot);
        }
        
        #endregion
        
        #region Kinematics Computation

        /// <summary>
        /// Computes kinematics from residual velocities.
        /// Relative motion is (ToCell - FromCell), so positive normal = opening from FromCell's perspective.
        /// </summary>
        public void ComputeEdgeKinematics(Dictionary<int, Double3> residuals) {
            double L = Math.Max(ArcLength, Double3.kEpsilon);
            
            // Retrieve the internal deformation velocities (residuals from the rigid motion fit).
            Double3 vrFrom = residuals.TryGetValue(From.Cell, out var vf) ? vf : Double3.zero;
            Double3 vrTo = residuals.TryGetValue(To.Cell, out var vt) ? vt : Double3.zero;
            
            // Compute relative velocity: how is ToCell moving as seen from FromCell?
            Double3 Δvr = vrTo - vrFrom;
            
            // Project deltaV onto the half-edge's local basis:
            // - Normal: perpendicular to the edge, pointing from From towards To.
            //   Positive DvNormal => To is moving away from From (extension/rifting).
            //   Negative DvNormal => To is moving toward From (compression/thrusting).
            // - Tangent: parallel to the edge.
            //   Non-zero DvTangent => To is sliding along the edge (shear/strike-slip).
            ΔResidualVelocityNormal = Double3.Dot(Δvr, Normal);
            ΔResidualVelocityTangent = Double3.Dot(Δvr, Tangent);
            
            // Convert velocity difference to strain rate by dividing by the edge's arc length.
            StrainRateNormal = ΔResidualVelocityNormal / L;
            StrainRateTangent = ΔResidualVelocityTangent / L;
        }
        
        #endregion
        
        #region Failure Mode Determination
        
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
        
        #endregion
    }
}
