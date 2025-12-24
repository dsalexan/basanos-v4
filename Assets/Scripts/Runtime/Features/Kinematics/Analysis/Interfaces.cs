using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;

namespace Basanos.Runtime.Features.Kinematics.Analysis {
    public interface IAnalysisSettings {
    }

    public interface IAnalysisResult {
        
    }
    
    public interface IAnalysis {
        public IAnalysisResult Analyze(CellCollection cells, Dictionary<int, MaterialData> materials, IAnalysisSettings settings);
    }
}
