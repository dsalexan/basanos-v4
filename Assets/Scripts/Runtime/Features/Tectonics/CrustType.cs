namespace Basanos.Runtime.Features.Tectonics {
    /// <summary>
    /// Type of crustal material for a cell.
    /// </summary>
    public enum CrustType {
        /// <summary>Ancient, stable continental core. Thickest and strongest.</summary>
        Craton,
        /// <summary>Continental crust. Moderate thickness, lower strength than craton.</summary>
        Continental,
        /// <summary>Oceanic crust. Thinnest, lowest strength, has age from spreading ridges.</summary>
        Oceanic
    }
}
