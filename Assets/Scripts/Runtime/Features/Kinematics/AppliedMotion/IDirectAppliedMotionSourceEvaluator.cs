using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.AppliedMotion {
    /// <summary>
    /// Type-specific evaluator for one discovered direct applied-motion source.
    /// Evaluators return tangential velocity in cm/yr plus source-local diagnostics.
    /// </summary>
    public interface IDirectAppliedMotionSourceEvaluator {
        bool CanEvaluate(AppliedMotionSourceHandle sourceHandle);

        DirectAppliedMotionContribution EvaluateAtPoint(
            AppliedMotionSourceHandle sourceHandle,
            Double3 normalizedPosition,
            AppliedMotionTargetContext targetContext,
            AppliedMotionSamplingContext samplingContext,
            DirectAppliedMotionEvaluationContext evaluationContext);
    }
}
