using System.Collections.Generic;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;

namespace Basanos.Runtime.Features.Kinematics.AppliedMotion {
    /// <summary>
    /// Readout-scoped inputs shared by applied-motion services.
    /// This context identifies the selected readout region plus any larger helper feature used
    /// for source discovery or propagation support. It does not claim the selected feature is
    /// the full scientific subject of the analysis.
    /// Resolution-specific caches, when supplied, should match the sampling context resolution.
    /// </summary>
    public sealed class AppliedMotionTargetContext {
        public Feature TargetFeature { get; set; }

        public Feature SourceRootFeature { get; set; }

        public Feature PropagationFeature { get; set; }

        public CellCollection TargetCells { get; set; }

        public IReadOnlyList<int> BoundaryCellIndices { get; set; }

        public CellCollection PropagationCells { get; set; }

        public IReadOnlyList<int> PropagationBoundaryCellIndices { get; set; }

        public IReadOnlyDictionary<int, MaterialData> MaterialMap { get; set; }

        public Feature ReadoutFeature => TargetFeature;

        public CellCollection ReadoutCells => TargetCells;

        public IReadOnlyList<int> ReadoutBoundaryCellIndices => BoundaryCellIndices;

        public Feature ResolveSourceRoot() => SourceRootFeature ?? TargetFeature;

        public Feature ResolvePropagationFeature() => PropagationFeature ?? TargetFeature;

        public CellCollection ResolvePropagationCells() => PropagationCells ?? TargetCells;

        public IReadOnlyList<int> ResolvePropagationBoundaryCellIndices() =>
            PropagationBoundaryCellIndices ?? BoundaryCellIndices;

        public CellCollection ResolveSupportCells() => ResolvePropagationCells();

        public IReadOnlyList<int> ResolveSupportBoundaryCellIndices() =>
            ResolvePropagationBoundaryCellIndices();
    }
}
