using System;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.Analysis.TectonicFailure {
    #region FailureMode Enum
    
    /// <summary>
    /// Classification of tectonic failure modes at cell edges.
    /// Extended to include oblique modes (combined normal + shear).
    /// </summary>
    public enum FailureMode : byte {
        /// <summary>No failure - edge is intact.</summary>
        None = 0,
        /// <summary>Rift failure - tensile opening exceeds strength, causes splitting.</summary>
        Rift = 1,
        /// <summary>Thrust failure - compressive shortening, accumulates strain but doesn't split.</summary>
        Thrust = 2,
        /// <summary>Transform failure - shear exceeds strength, causes splitting.</summary>
        Transform = 3,
        /// <summary>Transtension - combined rifting + strike-slip (oblique divergent).</summary>
        Transtension = 4,
        /// <summary>Transpression - combined thrusting + strike-slip (oblique convergent).</summary>
        Transpression = 5
    }
    
    #endregion
    
    #region EdgeAnalysisRecord
    
    /// <summary>
    /// Complete analysis record for a single edge between two cells.
    /// Contains edge geometry, residual kinematics, failure ratios, and multi-band visualization weights.
    /// All kinematic values are based on RESIDUAL velocities (after subtracting rigid motion).
    /// </summary>
    [Serializable]
    public struct EdgeAnalysisRecord {
        #region Edge Identification
        
        /// <summary>Canonical key identifying this edge.</summary>
        public CanonicalEdgeKey Key;
        
        #endregion
        
        #region Edge Geometry
        
        /// <summary>
        /// Midpoint of the edge on the unit sphere.
        /// Computed as normalized average of cell centers.
        /// </summary>
        public Double3 Midpoint;
        
        /// <summary>
        /// Normal direction perpendicular to edge in tangent plane at midpoint.
        /// Points from ACell toward BCell (approximately).
        /// Positive DvNormal = opening/divergence.
        /// </summary>
        public Double3 Normal;
        
        /// <summary>
        /// Tangent direction along the edge in tangent plane at midpoint.
        /// Used for computing shear component.
        /// </summary>
        public Double3 Tangent;
        
        /// <summary>
        /// Arc length between cell centers (great circle distance).
        /// </summary>
        public double ArcLength;
        
        #endregion
        
        #region Residual Kinematics
        
        /// <summary>
        /// Normal component of RESIDUAL relative velocity (vRes[B] - vRes[A]) · Normal.
        /// Positive = opening/divergence (tension).
        /// Negative = closing/convergence (compression).
        /// </summary>
        public double DvNormal;
        
        /// <summary>
        /// Tangential component of RESIDUAL relative velocity (vRes[B] - vRes[A]) · Tangent.
        /// Non-zero = shear/strike-slip motion.
        /// </summary>
        public double DvTangent;
        
        /// <summary>
        /// Normal strain rate: DvNormal / ArcLength.
        /// </summary>
        public double StrainRateN;
        
        /// <summary>
        /// Tangential strain rate: DvTangent / ArcLength.
        /// </summary>
        public double StrainRateT;
        
        #endregion
        
        #region Failure Ratios
        
        /// <summary>
        /// Rift (tensile) failure ratio: opening stress proxy / tensile strength.
        /// Only positive when edge is opening.
        /// </summary>
        public double RiftRatio;
        
        /// <summary>
        /// Thrust (compressive) failure ratio: closing stress proxy / compressive yield.
        /// Only positive when edge is closing.
        /// </summary>
        public double ThrustRatio;
        
        /// <summary>
        /// Shear (transform) failure ratio: shear stress proxy / shear strength.
        /// Based on Mohr-Coulomb criterion with compression as confining pressure.
        /// </summary>
        public double ShearRatio;
        
        /// <summary>
        /// Maximum of all failure ratios: max(RiftRatio, ThrustRatio, ShearRatio).
        /// </summary>
        public double MaxRatio;
        
        /// <summary>
        /// The dominant failure mode at this edge (highest ratio).
        /// </summary>
        public FailureMode DominantMode;
        
        #endregion
        
        #region Status Flags
        
        /// <summary>
        /// Whether the edge would fail right now (MaxRatio >= 1).
        /// </summary>
        public bool WouldFailNow;
        
        /// <summary>
        /// Whether this edge is a hotspot (high ratio but not yet failed).
        /// Set based on percentile/threshold configuration.
        /// </summary>
        public bool IsHotspot;
        
        #endregion
        
        #region Multi-Band Visualization Weights
        
        /// <summary>
        /// Normalized weight for rift contribution (0-1).
        /// Used for multi-band visualization.
        /// </summary>
        public float WeightRift;
        
        /// <summary>
        /// Normalized weight for thrust contribution (0-1).
        /// Used for multi-band visualization.
        /// </summary>
        public float WeightThrust;
        
        /// <summary>
        /// Normalized weight for shear contribution (0-1).
        /// Used for multi-band visualization.
        /// </summary>
        public float WeightShear;
        
        #endregion
        
        #region Properties
        
        /// <summary>
        /// Gets whether this edge is under tension (positive normal component).
        /// </summary>
        public bool IsUnderTension => DvNormal > 0;
        
        /// <summary>
        /// Gets whether this edge is under compression (negative normal component).
        /// </summary>
        public bool IsUnderCompression => DvNormal < 0;
        
        /// <summary>
        /// Gets whether this failure causes feature splitting.
        /// Rift, Transform, and Transtension failures split; Thrust and Transpression do not.
        /// </summary>
        public bool CausesSplit => WouldFailNow && 
            (DominantMode == FailureMode.Rift || DominantMode == FailureMode.Transform || DominantMode == FailureMode.Transtension);
        
        /// <summary>
        /// Gets whether this edge has significant oblique motion (both normal and shear).
        /// </summary>
        public bool IsOblique => DominantMode == FailureMode.Transtension || DominantMode == FailureMode.Transpression;
        
        #endregion
        
        #region Static Helpers
        
        /// <summary>
        /// Computes edge geometry at the midpoint of two cell centers.
        /// </summary>
        /// <param name="posA">Center of cell A (normalized).</param>
        /// <param name="posB">Center of cell B (normalized).</param>
        /// <param name="midpoint">Output: midpoint on sphere.</param>
        /// <param name="normal">Output: normal perpendicular to edge (from A toward B).</param>
        /// <param name="tangent">Output: tangent along edge.</param>
        public static void ComputeEdgeGeometry(Double3 posA, Double3 posB,
            out Double3 midpoint, out Double3 normal, out Double3 tangent) {
            
            // Midpoint on sphere
            Double3 upA = posA.normalized;
            Double3 upB = posB.normalized;
            midpoint = (upA + upB).normalized;
            
            // Chord direction projected to tangent plane at midpoint
            Double3 chord = posB - posA;
            tangent = chord - midpoint * Double3.Dot(chord, midpoint);
            double tangentMag = tangent.magnitude;
            if (tangentMag > Double3.kEpsilon)
                tangent = tangent / tangentMag;
            else
                tangent = Double3.zero;
            
            // Normal perpendicular to tangent, in tangent plane at midpoint
            normal = Double3.Cross(midpoint, tangent);
            double normalMag = normal.magnitude;
            if (normalMag > Double3.kEpsilon) {
                normal = normal / normalMag;
                
                // Ensure normal points from A toward B
                Double3 aToB = posB - posA;
                if (Double3.Dot(normal, aToB) < 0)
                    normal = -normal;
            } else {
                normal = Double3.zero;
            }
        }
        
        /// <summary>
        /// Determines the dominant failure mode from individual ratios.
        /// Includes oblique mode detection (transtension/transpression).
        /// </summary>
        public static FailureMode DetermineDominantMode(
            double riftRatio, double thrustRatio, double shearRatio,
            double obliqueThreshold = 0.3) {
            
            double maxRatio = Math.Max(Math.Max(riftRatio, thrustRatio), shearRatio);
            
            if (maxRatio < Double3.kEpsilon)
                return FailureMode.None;
            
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
            if (riftRatio >= thrustRatio && riftRatio >= shearRatio)
                return FailureMode.Rift;
            if (thrustRatio >= riftRatio && thrustRatio >= shearRatio)
                return FailureMode.Thrust;
            return FailureMode.Transform;
        }
        
        /// <summary>
        /// Computes normalized weights for multi-band visualization.
        /// </summary>
        public static void ComputeBandWeights(double riftRatio, double thrustRatio, double shearRatio,
            out float wRift, out float wThrust, out float wShear) {
            
            double sum = riftRatio + thrustRatio + shearRatio;
            if (sum < Double3.kEpsilon) {
                wRift = wThrust = wShear = 0f;
                return;
            }
            
            wRift = (float)(riftRatio / sum);
            wThrust = (float)(thrustRatio / sum);
            wShear = (float)(shearRatio / sum);
        }
        
        #endregion
    }
    
    #endregion
}

