using System;
using UnityEngine;

namespace Basanos.Runtime.Planet.Generation
{
    /// <summary>
    /// Configuration for the SupercontinentGeneratorV2.
    /// Uses a land-likelihood field + best-first frontier expansion for the land mask,
    /// followed by CA smoothing, fractal-coast detail, and a craton placement pipeline.
    ///
    /// Pipeline stages controlled by this config:
    ///   Stage 1 — Land seeding and frontier expansion
    ///   Stage 2 — CA smoothing + fractal-coast detail + quota correction
    ///   Stage 3 — (Distance-to-coast; no config needed)
    ///   Stage 4 — Craton seed placement (Poisson-disk)
    ///   Stage 5 — Craton region growth
    ///   Stage 6 — Cleanup invariants
    ///   Stage 7 — MaterialData population
    /// </summary>
    [Serializable]
    public struct SupercontinentGeneratorV2Config
    {
        // ── Seed ─────────────────────────────────────────────────────────────
        #region Seed

        /// <summary>Global seed for all RNG. Same seed always yields the same planet.</summary>
        public uint Seed;

        #endregion

        // ── Stage 1 — Continental Coverage & Shape ────────────────────────────
        #region Continental Coverage

        /// <summary>
        /// Target fraction of planet surface covered by continental crust.
        /// 0.30 = Earth-like (~30% exposed land). Includes submerged continental shelves.
        /// Range: 0.10–0.70. Default 0.30.
        /// </summary>
        [Range(0.10f, 0.70f)]
        public float ContinentalCoverage;

        /// <summary>
        /// Number of independent continent seed cells.
        /// 1 = single Pangea-like supercontinent. 2–5 = multiple distinct landmasses.
        /// When > 1, KeepLargestLandComponent is NOT called; all blobs are preserved.
        /// Range: 1–5. Default 1.
        /// </summary>
        [Range(1, 5)]
        public int SupercontinentCount;

        /// <summary>
        /// Frequency of the low-frequency noise used in the land-likelihood field.
        /// Lower = broader organic lobes; higher = smaller-scale indentations.
        /// Range: 0.5–3.0. Default 1.5.
        /// </summary>
        [Range(0.5f, 3.0f)]
        public float ShapeNoiseFrequency;

        /// <summary>
        /// Weight of coherent noise vs. distance-from-seed in the land-likelihood field.
        /// 0.0 = perfectly circular blob; 1.0 = entirely noise-driven (disconnection risk).
        /// Range: 0.0–0.8. Default 0.4.
        /// </summary>
        [Range(0.0f, 0.8f)]
        public float ShapeNoiseWeight;

        #endregion

        // ── Stage 2a — CA Smoothing ───────────────────────────────────────────
        #region CA Smoothing

        /// <summary>Enable cellular-automata coastline smoothing. Default true.</summary>
        public bool UseCellularAutomataSmoothing;

        /// <summary>
        /// Number of CA smoothing passes.
        /// More passes = smoother coastlines; fewer = retains more frontier noise.
        /// Range: 1–10. Default 5.
        /// </summary>
        [Range(1, 10)]
        public int CAIterations;

        #endregion

        // ── Stage 2b — Fractal Coast ──────────────────────────────────────────
        #region Fractal Coast

        /// <summary>Enable noise-based fractal coastal perturbation. Default true.</summary>
        public bool UseFractalCoast;

        /// <summary>
        /// Noise frequency for fractal coastal erosion / accretion.
        /// Higher = smaller coastal features (fjords, promontories).
        /// Range: 1.0–8.0. Default 4.0.
        /// </summary>
        [Range(1.0f, 8.0f)]
        public float FractalCoastFrequency;

        /// <summary>
        /// Noise threshold for coastal erosion. A coastal land cell with noise below
        /// this threshold is eroded; a coastal ocean cell with noise above (1 - threshold)
        /// is accreted. Higher = less overall change.
        /// Range: 0.05–0.50. Default 0.25.
        /// </summary>
        [Range(0.05f, 0.50f)]
        public float FractalCoastThreshold;

        #endregion

        // ── Stage 2c — Quota & Cleanup ────────────────────────────────────────
        #region Quota and Cleanup

        /// <summary>
        /// Minimum area in km² for an inland sea (lake) to be preserved.
        /// Seas smaller than this are filled with continental crust.
        /// Does not affect the main ocean.
        /// Range: 0–500 000 km². Default 100 000 km².
        /// </summary>
        [Range(0f, 500000f)]
        public float MinimumInlandSeaAreaKm2;

        /// <summary>
        /// Enable final quota correction pass to match ContinentalCoverage exactly.
        /// Erodes or accretes coastal cells until the target fraction is met.
        /// Default true.
        /// </summary>
        public bool AdjustToQuota;

        #endregion

        // ── Stages 4–6 — Craton Generation ────────────────────────────────────
        #region Craton Generation

        /// <summary>Enable craton placement within the continental landmass. Default true.</summary>
        public bool GenerateCratons;

        /// <summary>
        /// Number of craton seeds to place (each seed grows into a craton patch).
        /// Based on TectonicReference.MajorCratonCount (~30–35 globally, fewer in a supercontinent).
        /// Range: 1–40. Default 10.
        /// </summary>
        [Range(1, 40)]
        public int CratonCount;

        /// <summary>
        /// Target fraction of continental cells covered by cratons.
        /// Earth reference: ~60% of continental lithosphere is Archean/Proterozoic.
        /// Range: 0.10–0.90. Default 0.333.
        /// </summary>
        [Range(0.10f, 0.90f)]
        public float CratonCoverageTarget;

        /// <summary>
        /// Minimum distance from any coastline for a craton seed to be placed (km).
        /// Ensures cratons occupy the stable interior of the continent.
        /// Range: 0–500 km. Default 300 km.
        /// </summary>
        [Range(0f, 500f)]
        public float CratonCoastMarginKm;

        /// <summary>
        /// Minimum centre-to-centre spacing between craton seeds (km).
        /// Controls density via Poisson-disk sampling.
        /// If too large for the interior, falls back to farthest-point sampling.
        /// Range: 0–2000 km. Default 600 km.
        /// </summary>
        [Range(0f, 2000f)]
        public float CratonMinSpacingKm;

        /// <summary>
        /// Controls disparity in craton patch sizes (exponential vigor distribution).
        /// 0 = all cratons grow at the same rate; 1 = high size variance.
        /// Range: 0–1. Default 0.5.
        /// </summary>
        [Range(0f, 1f)]
        public float CratonSizeVariance;

        /// <summary>
        /// CA smoothing iterations applied to craton boundaries after growth.
        /// Fills holes and removes jagged edges within each craton patch.
        /// Range: 0–5. Default 2.
        /// </summary>
        [Range(0, 5)]
        public int CratonSmoothIterations;

        /// <summary>
        /// Width of the exclusion zone maintained around each isolated craton's boundary (km).
        /// Isolated cratons BFS-mark cells within this distance as their gap zone; no other
        /// craton may grow into that zone. Set to 0 to disable gap zone expansion (isolated
        /// cratons still apply a 1-cell adjacency avoidance check).
        /// Range: 0–500 km. Default 150 km.
        /// </summary>
        [Range(0f, 500f)]
        public float CratonBoundaryGapKm;

        /// <summary>
        /// Fraction of craton seeds randomly designated as "isolated."
        /// Isolated cratons enforce a boundary gap (see CratonBoundaryGapKm) and will not
        /// grow adjacent to any foreign craton. Non-isolated cratons can touch freely.
        /// 0.0 = no isolation (all cratons may touch — V2.0 behavior).
        /// 1.0 = all cratons isolated (all maintain gaps from each other).
        /// Range: 0.0–1.0. Default 0.5.
        /// </summary>
        [Range(0f, 1f)]
        public float CratonIsolationFraction;

        /// <summary>
        /// Erosion depth applied to each craton's outer boundary after smoothing (km).
        /// Cells within this many hops of the craton's outer edge are eligible for erasure,
        /// restoring them to unclaimed continental land. 0 = disabled (no shrinkage).
        /// Craton seed cells are never eroded regardless of this value.
        /// Range: 0–300 km. Default 0 km (disabled).
        /// </summary>
        [Range(0f, 300f)]
        public float CratonShrinkKm;

        /// <summary>
        /// Controls how much Simplex noise modulates the erosion boundary.
        /// 0.0 = uniform peel — every cell within the erosion zone is eroded deterministically.
        /// 1.0 = fully noise-driven — the boundary retreats irregularly, leaving organic
        ///       lobes and tongues of craton material. Cells near the outer edge are more
        ///       likely to be eroded; cells deeper in the zone are eroded only in noise troughs.
        /// Range: 0.0–1.0. Default 0.4.
        /// </summary>
        [Range(0f, 1f)]
        public float CratonShrinkRandomness;

        /// <summary>
        /// Spatial frequency of the noise used for shrinkage when CratonShrinkRandomness > 0.
        /// Higher = more intricate, fine-scale boundary variation (smaller lobes/notches).
        /// Lower = broader undulations in the eroded boundary.
        /// Range: 1.0–8.0. Default 4.0.
        /// </summary>
        [Range(1.0f, 8.0f)]
        public float CratonShrinkNoiseFrequency;

        #endregion

        // ── Default Factory ───────────────────────────────────────────────────
        #region Defaults

        /// <summary>Earth-like default configuration.</summary>
        public static SupercontinentGeneratorV2Config Default => new SupercontinentGeneratorV2Config
        {
            Seed                    = 42,
            // Stage 1
            ContinentalCoverage     = 0.30f,
            SupercontinentCount     = 1,
            ShapeNoiseFrequency     = 1.5f,
            ShapeNoiseWeight        = 0.40f,
            // Stage 2a
            UseCellularAutomataSmoothing = true,
            CAIterations            = 5,
            // Stage 2b
            UseFractalCoast         = true,
            FractalCoastFrequency   = 4.0f,
            FractalCoastThreshold   = 0.25f,
            // Stage 2c
            MinimumInlandSeaAreaKm2 = 100000f,
            AdjustToQuota           = true,
            // Stages 4-6
            GenerateCratons         = true,
            CratonCount             = 10,
            CratonCoverageTarget    = 0.333f,
            CratonCoastMarginKm     = 300f,
            CratonMinSpacingKm      = 600f,
            CratonSizeVariance      = 0.5f,
            CratonSmoothIterations  = 2,
            CratonBoundaryGapKm     = 150f,
            CratonIsolationFraction = 0.5f,
            CratonShrinkKm          = 0f,
            CratonShrinkRandomness  = 0.4f,
            CratonShrinkNoiseFrequency = 4.0f,
        };

        #endregion
    }
}
