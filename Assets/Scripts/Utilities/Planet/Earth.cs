namespace Basanos.Utilities.Planet {
    public static class Earth {
        /// <summary>
        /// Earth radius in kilometers.
        /// </summary>
        public const double RadiusKm = 6371.0;
        public const double RadiusKm2 = RadiusKm * RadiusKm;

        /// <summary>
        /// Earth radius in meters.
        /// </summary>
        public const double RadiusM = RadiusKm * 1000.0;

        /// <summary>
        /// Earth radius in centimeters.
        /// </summary>
        public const double RadiusCm = RadiusM * 100.0;

        /// <summary>
        /// Earth surface area in square kilometers.
        /// </summary>
        public const double SurfaceAreaKm2 = 510.1e6;

        /// <summary>
        /// Earth surface area in square meters.
        /// </summary>
        public const double SurfaceAreaM2 = SurfaceAreaKm2 * 1e6;
    }
}
