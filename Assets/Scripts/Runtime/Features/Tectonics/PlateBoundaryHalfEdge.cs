using System;
using UnityEngine;

namespace Basanos.Runtime.Features.Tectonics {
    /// <summary>
    /// Directed half-edge at a plate boundary with classification and velocity data.
    /// Each undirected boundary edge is represented by two half-edges pointing in opposite directions.
    /// </summary>
    [Serializable]
    public struct PlateBoundaryHalfEdge {
        /// <summary>Source cell index.</summary>
        public int FromCell;
        
        /// <summary>Destination cell index.</summary>
        public int ToCell;
        
        /// <summary>Plate feature ID of the source cell.</summary>
        public string FromPlateId;
        
        /// <summary>Plate feature ID of the destination cell.</summary>
        public string ToPlateId;
        
        /// <summary>
        /// Unit vector in tangent plane pointing from source cell center toward destination.
        /// Used for approach velocity calculation.
        /// </summary>
        public Vector3 NormalDir;
        
        /// <summary>
        /// Unit vector perpendicular to NormalDir in the tangent plane.
        /// Used for shear velocity calculation.
        /// </summary>
        public Vector3 TangentDir;
        
        /// <summary>
        /// Approach component of relative velocity (positive = converging).
        /// approach = dot(vRel, normalDir)
        /// </summary>
        public float Approach;
        
        /// <summary>
        /// Shear component of relative velocity.
        /// shear = dot(vRel, tangentDir)
        /// </summary>
        public float Shear;
        
        /// <summary>Classification of this boundary segment.</summary>
        public BoundaryType Type;
        
        /// <summary>
        /// True if the FromPlate subducts under ToPlate.
        /// Only meaningful when Type == Subduction.
        /// </summary>
        public bool FromSubducts;
    }
}
