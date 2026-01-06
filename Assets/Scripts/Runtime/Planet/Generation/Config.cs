namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Configuration for supercontinent generation using Voronoi regions + CA + DLA pipeline.
    /// 
    /// Pipeline:
    /// 1. Voronoi: Partition sphere into regions via farthest-point seeds
    /// 2. Merge: Expand regions from a core to reach target land fraction
    /// 3. CA: Smooth coastlines with cellular automata
    /// 4. DLA: Roughen coastlines with diffusion-limited aggregation
    /// </summary>
    public struct SupercontinentConfig {
        #region Target

        public uint Seed;
        
        /// <summary>Force cap center to north pole (0,0,-1) for reproducible results. Default true.</summary>
        public bool ForceCenteredSupercontinent;
        
        /// <summary>Target land fraction (0-1). Default 0.30 for Earth-like.</summary>
        public float LandSurface;
        
        #endregion
        
        #region Voronoi Parameters
        
        /// <summary>
        /// Number of Voronoi region seeds. More = finer macro-shape when merged.
        /// Range: 48-160. Default 96.
        /// </summary>
        public int RegionSeedCount;
        
        /// <summary>
        /// Domain warp strength for organic region borders.
        /// Higher = more jagged borders. Range: 0.01-0.08. Default 0.035.
        /// </summary>
        public float VoronoiWarpStrength;
        
        /// <summary>
        /// Warp noise frequency. Higher = smaller warp features.
        /// Range: 1-5. Default 3.0.
        /// </summary>
        public float VoronoiWarpFreq;
        
        #endregion
        
        #region CA Smoothing
        
        /// <summary>Enable CA smoothing phase. Default true.</summary>
        public bool UseCellularAutomataSmoothing;
        
        /// <summary>
        /// Number of CA smoothing iterations. More = smoother coastlines.
        /// Range: 3-8. Default 5.
        /// </summary>
        public int CAIterations;
        
        #endregion
        
        #region DLA Accretion
        
        /// <summary>Enable DLA accretion phase for coastline roughening. Default true.</summary>
        public bool UseDiffusionLimitedAggregation;
        
        /// <summary>
        /// Number of random walkers for coastline roughening.
        /// Range: 1000-8000. Default 2500.
        /// </summary>
        public int DLAWalkers;
        
        /// <summary>
        /// Maximum steps per walker before giving up.
        /// Range: 40-120. Default 80.
        /// </summary>
        public int DLAMaxSteps;
        
        /// <summary>
        /// Width of the ocean band where walkers operate (in cell hops).
        /// Range: 4-10. Default 6.
        /// </summary>
        public int DLABandRadius;
        
        /// <summary>
        /// Probability of accreting when adjacent to land.
        /// Range: 0.08-0.30. Default 0.18.
        /// </summary>
        public float DLAStickProbability;
        
        #endregion
        
        #region Quota Correction
        
        /// <summary>
        /// Minimum area in km2 for an inland sea (lake) to be preserved.
        /// Any inland sea smaller than this area will be filled with land.
        /// Does not affect the main ocean.
        /// Range: 0-10000 km2. Default 200 km2.
        /// </summary>
        public float MinimumInnerSeaArea;
        
        /// <summary>Enable final quota correction to match target land percentage. Default true.</summary>
        public bool AdjustToQuota;
        
        #endregion
        
        #region Fractal Coast
        
        /// <summary>Enable fractal noise erosion for more natural coastlines. Default true.</summary>
        public bool UseFractalCoast;
        
        /// <summary>
        /// Fractal noise frequency for coast erosion. Higher = smaller features.
        /// Range: 2-8. Default 4.0.
        /// </summary>
        public float FractalCoastFreq;
        
        /// <summary>
        /// Threshold for noise-based coastal erosion. Higher = less erosion.
        /// Range: 0.1-0.5. Default 0.25.
        /// </summary>
        public float FractalCoastThreshold;
        
        #endregion
        
        #region Craton Generation
        
        /// <summary>Enable craton generation within the supercontinent. Default true.</summary>
        public bool GenerateCratons;
        
        /// <summary>
        /// Number of craton seeds to place. Based on TectonicReference.MajorCratonCount (30-35),
        /// scaled for a single supercontinent.
        /// Range: 5-20. Default 10.
        /// </summary>
        public int CratonCount;
        
        /// <summary>
        /// Target fraction of continental cells to be covered by cratons.
        /// Based on TectonicReference.CratonContinentalCoveragePercent (~60%).
        /// Range: 0.3-0.8. Default 0.5.
        /// </summary>
        public float CratonCoverageTarget;
        
        /// <summary>
        /// Margin distance in km that cratons cannot grow towards coastlines.
        /// Ensures cratons remain in continental interior.
        /// Range: 0-500 km. Default 100 km.
        /// </summary>
        public float CratonCoastMarginKm;
        
        /// <summary>
        /// Jitter amount for craton seed placement.
        /// 0 = uniform farthest-point sampling, 1 = fully random.
        /// Range: 0-1. Default 0.3.
        /// </summary>
        public float CratonSeedJitter;
        
        /// <summary>
        /// Variance in craton growth rates.
        /// 0 = all cratons grow equally, 1 = high disparity in sizes.
        /// Each craton gets a random "vigor" that affects selection probability.
        /// Range: 0-1. Default 0.5.
        /// </summary>
        public float CratonSizeVariance;
        
        /// <summary>
        /// Number of smoothing iterations for cratons after growth.
        /// Fills holes inside cratons and smooths edges.
        /// Range: 0-5. Default 2.
        /// </summary>
        public int CratonSmoothIterations;
        
        #endregion
        
        #region Defaults
        
        public static SupercontinentConfig Default => new() {
            ForceCenteredSupercontinent = true,
            LandSurface = 0.30f,
            //
            RegionSeedCount = 96,
            VoronoiWarpStrength = 0.035f,
            VoronoiWarpFreq = 3.0f,
            //
            UseCellularAutomataSmoothing = true,
            CAIterations = 5,
            //
            UseDiffusionLimitedAggregation = true,
            DLAWalkers = 2500,
            DLAMaxSteps = 80,
            DLABandRadius = 6,
            DLAStickProbability = 0.18f,
            //
            // Quota Correction
            MinimumInnerSeaArea = 100000f, // in km² (filters lakes ~10 cells at typical resolution)
            AdjustToQuota = true,
            //
            UseFractalCoast = true,
            FractalCoastFreq = 4.0f,
            FractalCoastThreshold = 0.25f,
            //
            GenerateCratons = true,
            CratonCount = 10,
            CratonCoverageTarget = 0.333f,
            CratonCoastMarginKm = 300f,
            CratonSeedJitter = 0f,
            CratonSizeVariance = 0.666f,
            CratonSmoothIterations = 2
        };
        
        #endregion
    }
}
