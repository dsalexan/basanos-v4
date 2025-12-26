using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Analysis;
using Basanos.Runtime.Planet;
using UnityEditor.Experimental.GraphView;
using Edge = Basanos.Topology.Runtime.DualSubdividedIcosahedron.Edge;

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

        // public static double MotionPreviewTimeMy = 10.0;
        /// <summary>Time scale applied to the analysis. This basically multiplies the MotionPreviewTimeMy of 10 million years</summary>
        public double TimeScale { get; set; } = 1.0;
        public double ObliqueThreshold { get; set; } = 0.3;
    }
    
    /// <summary>
    /// Results from edge failure analysis.
    /// </summary>
    public class EdgeFailureAnalysisResult : IAnalysisResult {
        public bool Success;
        public string ErrorMessage;
        public RigidMotionFitResult RigidFit;

        public List<Edge> Edges; // lists all canonical edges
        public List<EdgeAnalysisRecord> EdgeAnalysisRecords; // indexes all edge analysis records by edge (index)
        public Dictionary<(int cell, int neighbourIndex), int> HalfEdges; // maps half-edge -> edge (index)
        public List<int> FailedEdges;
    }
}
