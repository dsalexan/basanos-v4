using Basanos.Runtime.Features.Kinematics.Analysis;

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
    }
    
    /// <summary>
    /// Results from edge failure analysis.
    /// </summary>
    public class EdgeFailureAnalysisResult : IAnalysisResult {
    }
}
