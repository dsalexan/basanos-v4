namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Classification of crustal basement type.
    /// </summary>
    public enum CrustalBasementType : byte {
        /// <summary>Oceanic crust - denser, thinner, younger.</summary>
        Oceanic = 0,
        /// <summary>Continental crust - lighter, thicker, older.</summary>
        Continental = 1
    }
    
    /// <summary>
    /// Sub-classification for continental crust types.
    /// Only meaningful when BasementType is Continental.
    /// </summary>
    public enum ContinentalKind : byte {
        /// <summary>Generic continental crust with moderate properties.</summary>
        Generic = 0,
        /// <summary>Cratonic crust - ancient, cold, strong, low mobility.</summary>
        Craton = 1,
        /// <summary>Orogenic crust - hot, weak, high mobility (mountain belts).</summary>
        Orogen = 2
    }
}
