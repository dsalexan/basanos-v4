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
    
    #region EdgeFailureResult
    
    /// <summary>
    /// Result of tectonic failure analysis for a single edge between two cells.
    /// Contains edge geometry, residual kinematics, and failure state.
    /// All kinematic values are based on RESIDUAL velocities (after subtracting rigid motion).
    /// </summary>
    [Serializable]
    public struct EdgeFailureResult {
        #region Edge Identification
        
        /// <summary>Index of the first cell.</summary>
        public int CellA;
        
        /// <summary>Index of the second cell.</summary>
        public int CellB;
        
        #endregion
        
        #region Edge Geometry
        
        /// <summary>
        /// Midpoint of the edge on the unit sphere.
        /// Computed as normalized average of cell centers.
        /// </summary>
        public Double3 EdgeMidpoint;
        
        /// <summary>
        /// Normal direction perpendicular to edge in tangent plane at midpoint.
        /// Points from CellA toward CellB (approximately).
        /// Positive DeltaV_Normal = opening/divergence.
        /// </summary>
        public Double3 EdgeNormal;
        
        /// <summary>
        /// Tangent direction along the edge in tangent plane at midpoint.
        /// Used for computing shear component.
        /// </summary>
        public Double3 EdgeTangent;
        
        /// <summary>
        /// Arc length (angular distance in radians) between cell centers.
        /// </summary>
        public double ArcLength;
        
        #endregion
        
        #region Residual Kinematics
        
        /// <summary>
        /// Normal component of RESIDUAL relative velocity (v_res_B - v_res_A) · EdgeNormal.
        /// Positive = opening/divergence (tension).
        /// Negative = closing/convergence (compression).
        /// </summary>
        public double ResidualDeltaV_Normal;
        
        /// <summary>
        /// Tangential component of RESIDUAL relative velocity (v_res_B - v_res_A) · EdgeTangent.
        /// Non-zero = shear/strike-slip motion.
        /// </summary>
        public double ResidualDeltaV_Tangent;
        
        #endregion
        
        #region Individual Failure Ratios
        
        /// <summary>
        /// Rift (tensile) failure ratio: opening rate / tensile strength.
        /// Only positive when edge is opening.
        /// </summary>
        public double RiftRatio;
        
        /// <summary>
        /// Thrust (compressive) failure ratio: closing rate / compressive yield.
        /// Only positive when edge is closing.
        /// </summary>
        public double ThrustRatio;
        
        /// <summary>
        /// Shear (transform) failure ratio: shear rate / shear strength.
        /// Based on Mohr-Coulomb criterion with residual compression as confining pressure.
        /// </summary>
        public double ShearRatio;
        
        #endregion
        
        #region Failure State
        
        /// <summary>
        /// The dominant failure mode at this edge.
        /// </summary>
        public FailureMode Mode;
        
        /// <summary>
        /// Maximum of all failure ratios: max(RiftRatio, ThrustRatio, ShearRatio).
        /// </summary>
        public double MaxFailureRatio;
        
        /// <summary>
        /// Whether the edge would fail right now (MaxFailureRatio >= 1).
        /// </summary>
        public bool WouldFailNow;
        
        /// <summary>
        /// Whether this edge is a future hotspot (high ratio but not yet failed).
        /// Set by the analysis based on percentile/threshold configuration.
        /// </summary>
        public bool IsFutureHotspot;
        
        #endregion
        
        #region Legacy Compatibility (computed from residuals)
        
        /// <summary>
        /// Alias for ResidualDeltaV_Normal for legacy code compatibility.
        /// </summary>
        public double DeltaV_Normal {
            get => ResidualDeltaV_Normal;
            set => ResidualDeltaV_Normal = value;
        }
        
        /// <summary>
        /// Alias for ResidualDeltaV_Tangent for legacy code compatibility.
        /// </summary>
        public double DeltaV_Tangent {
            get => ResidualDeltaV_Tangent;
            set => ResidualDeltaV_Tangent = value;
        }
        
        /// <summary>
        /// Alias for MaxFailureRatio for legacy code compatibility.
        /// </summary>
        public double FailureRatio {
            get => MaxFailureRatio;
            set => MaxFailureRatio = value;
        }
        
        /// <summary>
        /// Alias for WouldFailNow for legacy code compatibility.
        /// </summary>
        public bool HasFailed {
            get => WouldFailNow;
            set => WouldFailNow = value;
        }
        
        #endregion
        
        #region Properties
        
        /// <summary>
        /// Gets whether this edge is under tension (positive normal component).
        /// </summary>
        public bool IsUnderTension => ResidualDeltaV_Normal > 0;
        
        /// <summary>
        /// Gets whether this edge is under compression (negative normal component).
        /// </summary>
        public bool IsUnderCompression => ResidualDeltaV_Normal < 0;
        
        /// <summary>
        /// Gets whether this failure causes feature splitting.
        /// Rift, Transform, and Transtension failures split; Thrust and Transpression do not.
        /// </summary>
        public bool CausesSplit => WouldFailNow && 
            (Mode == FailureMode.Rift || Mode == FailureMode.Transform || Mode == FailureMode.Transtension);
        
        /// <summary>
        /// Gets a canonical edge key (smaller index first) for deduplication.
        /// </summary>
        public (int, int) CanonicalKey => CellA < CellB ? (CellA, CellB) : (CellB, CellA);
        
        /// <summary>
        /// Gets whether this edge has significant oblique motion (both normal and shear).
        /// </summary>
        public bool IsOblique => Mode == FailureMode.Transtension || Mode == FailureMode.Transpression;
        
        #endregion
        
        #region Constructors
        
        /// <summary>
        /// Creates an EdgeFailureResult with cell indices.
        /// Other fields must be populated separately.
        /// </summary>
        public EdgeFailureResult(int cellA, int cellB) {
            CellA = cellA;
            CellB = cellB;
            EdgeMidpoint = Double3.zero;
            EdgeNormal = Double3.zero;
            EdgeTangent = Double3.zero;
            ArcLength = 0;
            ResidualDeltaV_Normal = 0;
            ResidualDeltaV_Tangent = 0;
            RiftRatio = 0;
            ThrustRatio = 0;
            ShearRatio = 0;
            Mode = FailureMode.None;
            MaxFailureRatio = 0;
            WouldFailNow = false;
            IsFutureHotspot = false;
        }
        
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
            midpoint = (posA + posB).normalized;
            
            // Edge tangent direction (along the edge in tangent plane at midpoint)
            Double3 edge = posB - posA;
            tangent = edge - midpoint * Double3.Dot(edge, midpoint);
            double tangentMag = tangent.magnitude;
            if (tangentMag > Double3.kEpsilon) {
                tangent = tangent / tangentMag;
            } else {
                tangent = Double3.zero;
            }
            
            // Edge normal (perpendicular to tangent, in tangent plane)
            // Points roughly from A toward B
            normal = Double3.Cross(midpoint, tangent);
            double normalMag = normal.magnitude;
            if (normalMag > Double3.kEpsilon) {
                normal = normal / normalMag;
                
                // Ensure normal points from A toward B
                Double3 aToB = posB - posA;
                if (Double3.Dot(normal, aToB) < 0) {
                    normal = -normal;
                }
            } else {
                normal = Double3.zero;
            }
        }
        
        /// <summary>
        /// Determines the dominant failure mode from individual ratios.
        /// Includes oblique mode detection (transtension/transpression).
        /// </summary>
        /// <param name="riftRatio">Rift failure ratio.</param>
        /// <param name="thrustRatio">Thrust failure ratio.</param>
        /// <param name="shearRatio">Shear failure ratio.</param>
        /// <param name="obliqueThreshold">Threshold for considering oblique motion (default 0.3).</param>
        /// <returns>The dominant failure mode.</returns>
        public static FailureMode DetermineDominantMode(
            double riftRatio, double thrustRatio, double shearRatio,
            double obliqueThreshold = 0.3) {
            
            double maxRatio = Math.Max(Math.Max(riftRatio, thrustRatio), shearRatio);
            
            if (maxRatio < Double3.kEpsilon) {
                return FailureMode.None;
            }
            
            // Check for oblique modes (significant both normal and shear)
            bool hasSignificantShear = shearRatio >= obliqueThreshold * maxRatio;
            bool hasSignificantRift = riftRatio >= obliqueThreshold * maxRatio;
            bool hasSignificantThrust = thrustRatio >= obliqueThreshold * maxRatio;
            
            // Transtension: significant rift + shear
            if (hasSignificantRift && hasSignificantShear && riftRatio > thrustRatio) {
                return FailureMode.Transtension;
            }
            
            // Transpression: significant thrust + shear
            if (hasSignificantThrust && hasSignificantShear && thrustRatio > riftRatio) {
                return FailureMode.Transpression;
            }
            
            // Pure modes - pick the maximum
            if (riftRatio >= thrustRatio && riftRatio >= shearRatio) {
                return FailureMode.Rift;
            }
            if (thrustRatio >= riftRatio && thrustRatio >= shearRatio) {
                return FailureMode.Thrust;
            }
            return FailureMode.Transform;
        }
        
        #endregion
    }
    
    #endregion
}
