using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Analysis;
using Basanos.Runtime.Planet;

namespace Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure {    
    public enum EdgeFailureMode {
        Rift,
        Thrust,
        Transform
    }
    
    /// <summary>
    /// Configuration settings for edge failure analysis.
    /// </summary>
    public class EdgeFailureAnalysisSettings : IAnalysisSettings {
        public int Resolution => PlanetSettings.GetInstance().GetResolution();

        /// <summary>Time scale applied to the analysis. This basically multiplies the MotionPreviewTimeMy of 10 million years</summary>
        public double TimeScale { get; set; } = 1.0;
        public double ObliqueThreshold { get; set; } = 0.3;
        
        /// <summary>
        /// Threshold for cell clustering (0-1). Adjacent cells with residual velocity difference
        /// less than threshold * meanVelocityMagnitude are merged into the same cluster.
        /// </summary>
        public double ClusteringThreshold { get; set; } = 0.3;
        
        /// <summary>
        /// Maximum allowed difference in residual/rigid velocity ratio between adjacent cells for clustering.
        /// Cells where |residual|/|rigid| differs by more than this won't cluster together.
        /// This helps identify cells "snapping away" from the rigid motion.
        /// </summary>
        public double MagnitudeRatioThreshold { get; set; } = 0.5;
    }
    
    /// <summary>
    /// Results from half-edge failure analysis.
    /// Each directed half-edge (cell -> neighbour) is analyzed independently using the from-cell's material properties.
    /// </summary>
    public class EdgeFailureAnalysisResult : IAnalysisResult {
        public bool Success;
        public string ErrorMessage;
        public RigidMotionFitResult RigidFit;
        
        /// <summary>Cell clustering results based on residual velocity similarity.</summary>
        public CellClusteringResult Clustering;

        /// <summary>All half-edge analysis records.</summary>
        public List<HalfEdgeAnalysisRecord> HalfEdgeRecords;
        
        /// <summary>Maps (fromCell, fromNeighbourIndex) -> record index in HalfEdgeRecords.</summary>
        public Dictionary<(int cell, int neighbourIndex), int> HalfEdgeIndexByKey;
        
        /// <summary>Indices of half-edges where WouldFailNow == true.</summary>
        public HashSet<int> FailedHalfEdges;
    }
}
