using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;

namespace Basanos.Runtime.Features.Kinematics.Analysis {
    public interface IAnalysisSettings {
        public int Resolution { get; }
        
        public double TimeScale { get; }
    }

    public interface IAnalysisResult {
        
    }
    
    public interface IAnalysis {
        public IAnalysisResult Analyze(Feature feature, IAnalysisSettings settings);
    }
}
