namespace Basanos.Runtime.Features.Kinematics.AppliedMotion {
    /// <summary>
    /// Execution seam for through-medium applied-motion evaluation.
    /// The transmitted service assembles the direct sampling field and propagation-domain medium;
    /// models evaluate what motion actually reaches the sampled targets.
    /// </summary>
    public interface ITransmittedAppliedMotionModel {
        TransmittedAppliedMotionResult Evaluate(TransmittedAppliedMotionModelContext context);
    }
}
