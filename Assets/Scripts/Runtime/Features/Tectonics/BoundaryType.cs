namespace Basanos.Runtime.Features.Tectonics {
    /// <summary>
    /// Classification of plate boundary types based on relative motion.
    /// </summary>
    public enum BoundaryType {
        /// <summary>Convergent boundary where one plate subducts under another.</summary>
        Subduction,
        /// <summary>Convergent boundary between two continental plates (no subduction).</summary>
        Collision,
        /// <summary>Divergent boundary where new oceanic crust forms.</summary>
        Ridge,
        /// <summary>Transform boundary with predominantly lateral motion.</summary>
        Transform
    }
}
