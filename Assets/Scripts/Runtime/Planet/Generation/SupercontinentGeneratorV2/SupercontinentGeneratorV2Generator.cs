using System;
using System.Collections.Generic;

using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Planet;

using Unity.Mathematics;

using UnityEngine;
namespace Basanos.Runtime.Planet.Generation {
    public static class SupercontinentGeneratorV2Generator {
        #region Pipeline Orchestration
        /// <summary>
        ///     Runs Stages 1–2: seeding → likelihood field → frontier expansion →
        ///     CA smoothing → fractal-coast detail → quota correction.
        ///     Returns the final land mask and a debug color array.
        /// </summary>
        private static bool[] GenerateLandMask(
            Dual dual,
            SupercontinentGeneratorV2Config config,
            double edgeKm,
            double cellAreaKm2,
            out Color[] debugColors) {
            int cellCount = dual.Cells.Length;
            debugColors = new Color[cellCount];

            // Stage 1 — Seeding + land-likelihood field + frontier expansion
            int[] seeds = PickContinentSeeds(dual, config);
            float[] likelihood = ComputeLandLikelihood(dual, seeds, config);
            bool[] land = FrontierExpansion(dual, likelihood, config.ContinentalCoverage);

            PopulateDebugColors_LandMask(ref debugColors, land);

            // Stage 2a — CA smoothing
            if (config.UseCellularAutomataSmoothing) SmoothCoastCA(dual, land, config.CAIterations);

            // Stage 2b — Fractal-coast detail
            if (config.UseFractalCoast) FractalCoastDetail(dual, land, config.FractalCoastFrequency, config.FractalCoastThreshold, config.Seed ^ 0xBEEFCAFE);

            // For single-continent mode: guarantee connectivity
            if (config.SupercontinentCount == 1) KeepLargestLandComponent(dual, land);

            // Stage 2c — Fill small inland seas
            if (config.MinimumInlandSeaAreaKm2 > 0f) FillSmallInlandSeas(dual, land, config.MinimumInlandSeaAreaKm2, cellAreaKm2);

            // Stage 2c — Quota correction
            if (config.AdjustToQuota) AdjustLandToQuota(dual, land, config.ContinentalCoverage);

            return land;
        }
        #endregion

        #region Stage 1 — Seeding
        /// <summary>
        ///     Picks N continent seed cells uniformly spaced on the sphere via farthest-point sampling.
        ///     The first seed is always cell index 0 (for reproducibility with Seed alone).
        ///     Uses seed XOR constant 0xA1B2C3D4.
        /// </summary>
        private static int[] PickContinentSeeds(Dual dual, SupercontinentGeneratorV2Config config) {
            System.Random rng = new((int)(config.Seed ^ 0xA1B2C3D4));
            int N = dual.Cells.Length;
            int count = Math.Max(1, config.SupercontinentCount);
            int[] seeds = new int[count];

            // Start from a random cell
            seeds[0] = rng.Next(0, N);

            // Track distance to closest seed (1 - dot product as angular proxy)
            double[] best = new double[N];
            for (int i = 0; i < N; i++) {
                best[i] = 1.0 - Double3.Dot(dual.Cells[i].Centre, dual.Cells[seeds[0]].Centre);
            }

            for (int s = 1; s < count; s++) {
                // Farthest point from all existing seeds
                int farIdx = 0;
                double farVal = best[0];
                for (int i = 1; i < N; i++) {
                    if (best[i] > farVal) {
                        farVal = best[i];
                        farIdx = i;
                    }
                }
                seeds[s] = farIdx;

                // Update distances
                Double3 dir = dual.Cells[farIdx].Centre;
                for (int i = 0; i < N; i++) {
                    double d = 1.0 - Double3.Dot(dual.Cells[i].Centre, dir);
                    if (d < best[i]) {
                        best[i] = d;
                    }
                }
            }

            return seeds;
        }
        #endregion

        #region Stage 1 — Land-Likelihood Field
        /// <summary>
        ///     Computes L(cell) = blend of distance-from-nearest-seed and coherent noise.
        ///     L(cell) = (1 - ShapeNoiseWeight) * distanceFactor + ShapeNoiseWeight * noiseFactor
        ///     distanceFactor: 1 - normalised angular distance to nearest seed (high near seeds)
        ///     noiseFactor: normalized snoise at ShapeNoiseFrequency (organic blob shape)
        ///     Uses seed XOR constant 0x5E6F7A8B.
        /// </summary>
        private static float[] ComputeLandLikelihood(Dual dual, int[] seeds, SupercontinentGeneratorV2Config config) {
            int N = dual.Cells.Length;
            float[] likelihood = new float[N];

            // Precompute seed directions
            Double3[] seedDirs = new Double3[seeds.Length];
            for (int s = 0; s < seeds.Length; s++) {
                seedDirs[s] = dual.Cells[seeds[s]].Centre;
            }

            // Max angular distance across the sphere ≈ π ≈ 3.14159  (1 - cos(π) = 2)
            const double maxAngDist = 2.0; // 1 - dot(opposite poles) = 1 - (-1) = 2

            float seedOffset = (config.Seed ^ 0x5E6F7A8B) * 0.0001f;

            for (int i = 0; i < N; i++) {
                Double3 centre = dual.Cells[i].Centre;

                // Distance factor: closest seed
                double minAngDist = maxAngDist;
                for (int s = 0; s < seedDirs.Length; s++) {
                    double d = 1.0 - Double3.Dot(centre, seedDirs[s]);
                    if (d < minAngDist) {
                        minAngDist = d;
                    }
                }
                float distFactor = 1f - (float)(minAngDist / maxAngDist);

                // Noise factor: coherent spatial noise at ShapeNoiseFrequency
                float3 pos = new((float)centre.x, (float)centre.y, (float)centre.z);
                float noiseFactor = (noise.snoise((pos * config.ShapeNoiseFrequency) + seedOffset) + 1f) * 0.5f;

                likelihood[i] = ((1f - config.ShapeNoiseWeight) * distFactor)
                    + (config.ShapeNoiseWeight * noiseFactor);
            }

            return likelihood;
        }
        #endregion

        #region Stage 2a — CA Smoothing
        /// <summary>
        ///     Cellular-automata coastline smoothing.
        ///     Operates only on coastal cells (cells with mixed-type neighbours) for performance.
        ///     Rules (for a hex cell with 6 neighbours; pentagon cells have 5):
        ///     Land cell with ≤ 1 land neighbours  → becomes ocean (removes spikes)
        ///     Ocean cell with ≥ 4 land neighbours → becomes land (fills tight bays/holes)
        /// </summary>
        private static void SmoothCoastCA(Dual dual, bool[] land, int iterations) {
            int N = land.Length;
            bool[] tmp = new bool[N];

            for (int it = 0; it < iterations; it++) {
                Array.Copy(land, tmp, N);

                for (int i = 0; i < N; i++) {
                    int[] nb = dual.Neighbourhood[i];

                    // Check if coastal
                    bool hasLand = false, hasOcean = false;
                    for (int k = 0; k < nb.Length; k++) {
                        if (land[nb[k]]) {
                            hasLand = true;
                        } else {
                            hasOcean = true;
                        }
                        if (hasLand && hasOcean) {
                            break;
                        }
                    }
                    if (!hasLand || !hasOcean) {
                        continue; // interior or pure-ocean cell
                    }

                    int landNbs = 0;
                    for (int k = 0; k < nb.Length; k++) {
                        if (land[nb[k]]) {
                            landNbs++;
                        }
                    }

                    if (land[i]) {
                        if (landNbs <= 1) {
                            tmp[i] = false;
                        }
                    } else {
                        if (landNbs >= 4) {
                            tmp[i] = true;
                        }
                    }
                }

                Array.Copy(tmp, land, N);
            }
        }
        #endregion

        #region Stage 2b — Fractal Coast Detail
        /// <summary>
        ///     Uses coherent noise to erode/accrete cells at the coastline.
        ///     Coastal land cells where noise
        ///     < threshold are eroded.
        ///         Coastal ocean cells where noise>
        ///         (1 - threshold) are accreted.
        ///         Uses seed XOR constant 0xBEEFCAFE (caller passes this value).
        /// </summary>
        private static void FractalCoastDetail(
            Dual dual, bool[] land,
            float frequency, float threshold, uint randomSeed) {
            int N = land.Length;
            float seedOffset = randomSeed * 0.0001f;

            List<int> coastalLand = new(N / 8);
            List<int> coastalOcean = new(N / 8);

            for (int i = 0; i < N; i++) {
                int[] nb = dual.Neighbourhood[i];
                bool hasL = false, hasO = false;
                for (int k = 0; k < nb.Length; k++) {
                    if (land[nb[k]]) {
                        hasL = true;
                    } else {
                        hasO = true;
                    }
                }
                if (land[i] && hasO) {
                    coastalLand.Add(i);
                } else if (!land[i] && hasL) {
                    coastalOcean.Add(i);
                }
            }

            foreach (int i in coastalLand) {
                float3 p = (new float3(
                    (float)dual.Cells[i].Centre.x,
                    (float)dual.Cells[i].Centre.y,
                    (float)dual.Cells[i].Centre.z) * frequency) + seedOffset;
                float nv = (noise.snoise(p) + 1f) * 0.5f;
                if (nv < threshold) {
                    land[i] = false;
                }
            }

            foreach (int i in coastalOcean) {
                float3 p = (new float3(
                    (float)dual.Cells[i].Centre.x,
                    (float)dual.Cells[i].Centre.y,
                    (float)dual.Cells[i].Centre.z) * frequency) + seedOffset;
                float nv = (noise.snoise(p) + 1f) * 0.5f;
                if (nv > 1f - threshold) {
                    land[i] = true;
                }
            }
        }
        #endregion

        #region Stage 2c — Keep Largest Component
        /// <summary>
        ///     Retains only the largest connected land component; all other cells become ocean.
        ///     Call only when SupercontinentCount == 1.
        /// </summary>
        private static void KeepLargestLandComponent(Dual dual, bool[] land) {
            int N = land.Length;
            bool[] visited = new bool[N];
            List<int> best = new(N / 2);
            Queue<int> q = new(256);

            for (int i = 0; i < N; i++) {
                if (!land[i] || visited[i]) {
                    continue;
                }

                List<int> comp = new(256);
                visited[i] = true;
                q.Enqueue(i);

                while (q.Count > 0) {
                    int a = q.Dequeue();
                    comp.Add(a);
                    int[] nb = dual.Neighbourhood[a];
                    for (int k = 0; k < nb.Length; k++) {
                        int b = nb[k];
                        if (land[b] && !visited[b]) {
                            visited[b] = true;
                            q.Enqueue(b);
                        }
                    }
                }

                if (comp.Count > best.Count) {
                    best = comp;
                }
            }

            Array.Fill(land, false);
            foreach (int c in best) {
                land[c] = true;
            }
        }
        #endregion

        #region Stage 2c — Fill Inland Seas
        /// <summary>
        ///     Fills any ocean-water component (inland sea / lake) that is smaller than
        ///     minAreaKm2. The main ocean (largest water component) is always preserved.
        /// </summary>
        private static void FillSmallInlandSeas(Dual dual, bool[] land, float minAreaKm2, double cellAreaKm2) {
            int N = land.Length;
            double minCells = minAreaKm2 / cellAreaKm2;
            if (minCells <= 0.5) {
                return;
            }

            bool[] visited = new bool[N];
            List<List<int>> components = new();
            Queue<int> q = new(256);

            for (int i = 0; i < N; i++) {
                if (land[i] || visited[i]) {
                    continue;
                }

                List<int> comp = new(64);
                visited[i] = true;
                q.Enqueue(i);
                comp.Add(i);

                while (q.Count > 0) {
                    int cur = q.Dequeue();
                    int[] nb = dual.Neighbourhood[cur];
                    for (int k = 0; k < nb.Length; k++) {
                        int next = nb[k];
                        if (!land[next] && !visited[next]) {
                            visited[next] = true;
                            comp.Add(next);
                            q.Enqueue(next);
                        }
                    }
                }
                components.Add(comp);
            }

            if (components.Count <= 1) {
                return;
            }

            // Identify main ocean (largest)
            int mainIdx = 0;
            for (int k = 1; k < components.Count; k++) {
                if (components[k].Count > components[mainIdx].Count) {
                    mainIdx = k;
                }
            }

            // Fill smaller seas
            for (int k = 0; k < components.Count; k++) {
                if (k == mainIdx) {
                    continue;
                }
                if (components[k].Count < minCells) {
                    foreach (int cell in components[k]) {
                        land[cell] = true;
                    }
                }
            }
        }
        #endregion

        #region Stage 2c — Quota Adjustment
        /// <summary>
        ///     Erodes or accretes coastal cells until the land fraction matches targetFraction.
        ///     Erosion order: cells with fewest land neighbours first (most exposed spikes).
        ///     Accretion order: cells with most land neighbours first (fill tightest bays).
        /// </summary>
        private static void AdjustLandToQuota(Dual dual, bool[] land, float targetFraction) {
            int N = land.Length;
            int targetCount = (int)Math.Round(N * Math.Clamp(targetFraction, 0.01f, 0.99f));
            int current = 0;
            for (int i = 0; i < N; i++) {
                if (land[i]) {
                    current++;
                }
            }
            if (current == targetCount) {
                return;
            }

            List<int> coastalLand = new(N / 8);
            List<int> coastalOcean = new(N / 8);

            for (int i = 0; i < N; i++) {
                int[] nb = dual.Neighbourhood[i];
                bool hasL = false, hasO = false;
                for (int k = 0; k < nb.Length; k++) {
                    if (land[nb[k]]) {
                        hasL = true;
                    } else {
                        hasO = true;
                    }
                }
                if (land[i] && hasO) {
                    coastalLand.Add(i);
                }
                if (!land[i] && hasL) {
                    coastalOcean.Add(i);
                }
            }

            if (current > targetCount) {
                // Erode — remove cells with fewest land neighbours
                coastalLand.Sort((a, b) => {
                    int ca = 0, cb = 0;
                    foreach (int nb in dual.Neighbourhood[a]) {
                        if (land[nb]) {
                            ca++;
                        }
                    }
                    foreach (int nb in dual.Neighbourhood[b]) {
                        if (land[nb]) {
                            cb++;
                        }
                    }
                    return ca.CompareTo(cb);
                });
                int toRemove = Math.Min(current - targetCount, coastalLand.Count);
                for (int i = 0; i < toRemove; i++) {
                    land[coastalLand[i]] = false;
                }
            } else {
                // Accrete — add cells with most land neighbours
                coastalOcean.Sort((a, b) => {
                    int ca = 0, cb = 0;
                    foreach (int nb in dual.Neighbourhood[a]) {
                        if (land[nb]) {
                            ca++;
                        }
                    }
                    foreach (int nb in dual.Neighbourhood[b]) {
                        if (land[nb]) {
                            cb++;
                        }
                    }
                    return cb.CompareTo(ca);
                });
                int toAdd = Math.Min(targetCount - current, coastalOcean.Count);
                for (int i = 0; i < toAdd; i++) {
                    land[coastalOcean[i]] = true;
                }
            }
        }
        #endregion

        #region Stage 3 — Distance From Coast
        /// <summary>
        ///     BFS distance from the nearest coastline for every cell.
        ///     Ocean cells initialise to 0.
        ///     Coastal ocean cells (adjacent to any land) enqueue at distance 0.
        ///     Land cells receive distance = hops from the nearest coastal-ocean cell.
        ///     Result: dist[land cell] = how many hops into the interior that cell is.
        ///     dist[ocean cell] = 0 (ocean cells are "at the coast or beyond").
        /// </summary>
        private static int[] ComputeDistanceFromCoast(Dual dual, bool[] land) {
            int N = land.Length;
            int[] d = new int[N];
            for (int i = 0; i < N; i++) {
                d[i] = land[i] ? int.MaxValue : 0;
            }

            Queue<int> q = new(N / 4);

            // Seed: ocean cells adjacent to land (distance 0)
            for (int i = 0; i < N; i++) {
                if (land[i]) {
                    continue;
                }
                int[] nb = dual.Neighbourhood[i];
                for (int k = 0; k < nb.Length; k++) {
                    if (land[nb[k]]) {
                        d[i] = 0;
                        q.Enqueue(i);
                        break;
                    }
                }
            }

            // BFS into land
            while (q.Count > 0) {
                int a = q.Dequeue();
                int da = d[a];
                int[] nb = dual.Neighbourhood[a];
                for (int k = 0; k < nb.Length; k++) {
                    int b = nb[k];
                    if (d[b] > da + 1) {
                        d[b] = da + 1;
                        q.Enqueue(b);
                    }
                }
            }

            return d;
        }
        #endregion

        #region Stages 4–6 — Craton Generation
        /// <summary>
        ///     Main craton sub-pipeline: collect candidates → place seeds → grow → smooth.
        /// </summary>
        private static void GenerateCratons(
            Dual dual,
            bool[] land,
            int[] cratonId,
            int[] distFromCoast,
            SupercontinentGeneratorV2Config config,
            double edgeKm,
            ref Color[] debugColors) {
            int N = land.Length;
            System.Random rng = new((int)(config.Seed ^ 0xC8A70001));

            // Count land cells
            int landCount = 0;
            for (int i = 0; i < N; i++) {
                if (land[i]) {
                    landCount++;
                }
            }
            if (landCount == 0) {
                return;
            }

            // Convert km thresholds to cell hops
            int marginHops  = (int)Math.Ceiling(config.CratonCoastMarginKm / edgeKm);
            int spacingHops = (int)Math.Ceiling(config.CratonMinSpacingKm  / edgeKm);
            int gapHops     = (int)Math.Ceiling(config.CratonBoundaryGapKm / edgeKm);

            // Stage 4a: collect interior candidates
            List<int> candidates = CollectCratonCandidates(land, distFromCoast, marginHops);

            PopulateDebugColors_CratonCandidates(ref debugColors, land, distFromCoast, marginHops);

            if (candidates.Count == 0) {
                return;
            }

            // Stage 4b: seed placement with Poisson-disk spacing
            List<int> seeds = PickCratonSeeds(dual, candidates, config.CratonCount, spacingHops, rng);
            int K = seeds.Count;
            for (int s = 0; s < K; s++) {
                cratonId[seeds[s]] = s + 1;
            }

            // Assign isolation flags per craton (seeded from same rng for determinism)
            bool[] isIsolated = new bool[K];
            int isolationCount = (int)Math.Round(K * Math.Clamp(config.CratonIsolationFraction, 0f, 1f));
            if (isolationCount > 0) {
                List<int> perm = new List<int>(K);
                for (int i = 0; i < K; i++) perm.Add(i);
                ShuffleFisherYates(perm, rng);
                for (int i = 0; i < isolationCount; i++) isIsolated[perm[i]] = true;
            }

            // Stage 5: grow craton regions (returns gap zone for smoothing)
            int[] gapZone = GrowCratons(
                dual, land, cratonId, distFromCoast, seeds,
                landCount, config.CratonCoverageTarget, marginHops,
                config.CratonSizeVariance, isIsolated, gapHops, rng);

            // Stage 6: smooth craton boundaries (gap zone cells are protected)
            if (config.CratonSmoothIterations > 0) {
                SmoothCratons(dual, land, cratonId, distFromCoast, marginHops, config.CratonSmoothIterations, gapZone);
            }

            // Stage 6b: shrink craton boundaries (erode outer rings)
            int shrinkHops = (int)Math.Ceiling(config.CratonShrinkKm / edgeKm);
            if (shrinkHops > 0) {
                int[] innerDist = ComputeInwardCratonDistance(dual, cratonId);
                ShrinkCratons(dual, cratonId, seeds, innerDist, shrinkHops,
                              config.CratonShrinkRandomness, config.CratonShrinkNoiseFrequency,
                              config.Seed ^ 0xABCD1234u);
            }

            PopulateDebugColors_GrownCratons(ref debugColors, cratonId, seeds);
        }
        #endregion

        #region Stage 4a — Craton Candidate Collection
        /// <summary>
        ///     Returns land cells whose distance from coast exceeds marginHops.
        ///     If no such cells exist (very narrow continent), falls back to all land cells.
        /// </summary>
        private static List<int> CollectCratonCandidates(bool[] land, int[] distFromCoast, int marginHops) {
            int N = land.Length;
            List<int> candidates = new(N / 4);

            for (int i = 0; i < N; i++) {
                if (land[i] && distFromCoast[i] > marginHops) {
                    candidates.Add(i);
                }
            }

            if (candidates.Count == 0) {
                for (int i = 0; i < N; i++) {
                    if (land[i]) {
                        candidates.Add(i);
                    }
                }
            }

            return candidates;
        }
        #endregion

        #region Stage 5 — Craton Growth
        /// <summary>
        ///     Grows craton patches from seeds until the total craton area reaches
        ///     landCount * coverageTarget. Uses vigor-weighted selection so that
        ///     cratons with higher vigor grow faster (controlled by CratonSizeVariance).
        ///     Uses seed XOR constant 0xF1A2B3C4.
        /// </summary>
        private static int[] GrowCratons(
            Dual dual, bool[] land, int[] cratonId, int[] distFromCoast,
            List<int> seeds, int landCount, float coverageTarget,
            int marginHops, float sizeVariance,
            bool[] isIsolated, int gapHops, System.Random rng) {
            int N = land.Length;
            int[] gapZone = new int[N]; // 0 = free; >0 = isolated craton ID that owns this zone
            int target = (int)Math.Round(landCount * Math.Clamp(coverageTarget, 0.05f, 0.95f));
            int cratonCells = seeds.Count;
            int K = seeds.Count;

            // Per-craton frontiers
            List<List<int>> frontiers = new(K);
            for (int c = 0; c < K; c++) {
                frontiers.Add(new List<int>());
            }

            // Per-craton vigor (exponential distribution for size variance)
            double[] vigor = new double[K];
            double totalV = 0;
            for (int c = 0; c < K; c++) {
                double r = rng.NextDouble();
                vigor[c] = Math.Exp(sizeVariance * 6.0 * (r - 0.5));
                totalV += vigor[c];
            }

            // Initialise frontiers from seed neighbours
            for (int s = 0; s < K; s++) {
                int[] nb = dual.Neighbourhood[seeds[s]];
                for (int k = 0; k < nb.Length; k++) {
                    int nb_ = nb[k];
                    if (land[nb_] && cratonId[nb_] == 0 && distFromCoast[nb_] > marginHops) {
                        frontiers[s].Add(nb_);
                    }
                }
            }

            // Growth loop
            while (cratonCells < target) {
                // Active vigor sum (only cratons with non-empty frontiers)
                double activeV = 0;
                for (int c = 0; c < K; c++) {
                    if (frontiers[c].Count > 0) {
                        activeV += vigor[c];
                    }
                }
                if (activeV <= 0) {
                    break;
                }

                // Weighted-random craton selection
                double r = rng.NextDouble() * activeV;
                double cum = 0;
                int cIdx = 0;
                for (int c = 0; c < K; c++) {
                    if (frontiers[c].Count == 0) {
                        continue;
                    }
                    cum += vigor[c];
                    cIdx = c;
                    if (r < cum) {
                        break;
                    }
                }

                List<int> frontier = frontiers[cIdx];
                if (frontier.Count == 0) {
                    continue;
                }

                // Pop random frontier cell
                int fIdx = rng.Next(0, frontier.Count);
                int cell = frontier[fIdx];
                frontier[fIdx] = frontier[frontier.Count - 1];
                frontier.RemoveAt(frontier.Count - 1);

                if (cratonId[cell] != 0 || !land[cell] || distFromCoast[cell] <= marginHops) {
                    continue;
                }

                // Guard 1: gap zone — another isolated craton has reserved this cell
                if (gapZone[cell] != 0 && gapZone[cell] != cIdx + 1) {
                    continue;
                }

                // Guard 2: isolated craton adjacency — don't grow adjacent to any foreign craton
                if (isIsolated[cIdx]) {
                    bool adjacentToForeign = false;
                    int[] nbCheck = dual.Neighbourhood[cell];
                    for (int k = 0; k < nbCheck.Length; k++) {
                        int nbId = cratonId[nbCheck[k]];
                        if (nbId > 0 && nbId != cIdx + 1) {
                            adjacentToForeign = true;
                            break;
                        }
                    }
                    if (adjacentToForeign) {
                        continue;
                    }
                }

                // Claim
                cratonId[cell] = cIdx + 1;
                cratonCells++;

                // Mark exclusion zone for isolated cratons
                if (isIsolated[cIdx] && gapHops > 0) {
                    MarkGapZone(dual, gapZone, land, cratonId, cell, cIdx + 1, gapHops);
                }

                // Expand frontier
                int[] nb2 = dual.Neighbourhood[cell];
                for (int k = 0; k < nb2.Length; k++) {
                    int n = nb2[k];
                    if (land[n] && cratonId[n] == 0 && distFromCoast[n] > marginHops) {
                        frontier.Add(n);
                    }
                }
            }

            return gapZone;
        }
        #endregion

        #region Stage 5 — Gap Zone Helper
        /// <summary>
        ///     BFS from <paramref name="fromCell"/> up to <paramref name="gapHops"/> hops.
        ///     Marks unclaimed land cells (cratonId == 0) in <paramref name="gapZone"/> with
        ///     <paramref name="ownerId"/> if they are not already marked.
        ///     Called after an isolated craton claims a cell, so that other cratons cannot
        ///     grow into the exclusion zone around the isolated craton's boundary.
        /// </summary>
        private static void MarkGapZone(
            Dual dual, int[] gapZone, bool[] land, int[] cratonId,
            int fromCell, int ownerId, int gapHops) {
            Queue<int> q = new Queue<int>(gapHops * 6);
            Dictionary<int, int> visited = new Dictionary<int, int>() { [fromCell] = 0 };
            q.Enqueue(fromCell);

            while (q.Count > 0) {
                int cur = q.Dequeue();
                int d = visited[cur];
                if (d >= gapHops) {
                    continue;
                }

                int[] nb = dual.Neighbourhood[cur];
                for (int k = 0; k < nb.Length; k++) {
                    int next = nb[k];
                    if (visited.ContainsKey(next)) {
                        continue;
                    }
                    visited[next] = d + 1;
                    q.Enqueue(next);

                    // Mark unclaimed land cells that haven't been reserved yet
                    if (land[next] && cratonId[next] == 0 && gapZone[next] == 0) {
                        gapZone[next] = ownerId;
                    }
                }
            }
        }
        #endregion

        #region Stage 6 — Craton Smoothing
        /// <summary>
        ///     CA majority-vote smoothing of craton boundaries.
        ///     For each land cell beyond the coast margin:
        ///     - If it has no craton ID but a majority of its neighbours share the same craton,
        ///     it adopts that craton ID.
        ///     - If it is completely surrounded by craton cells of a single craton,
        ///     it adopts that ID (fills interior holes).
        ///     Does NOT cross the coast margin.
        /// </summary>
        private static void SmoothCratons(
            Dual dual, bool[] land, int[] cratonId, int[] distFromCoast,
            int marginHops, int iterations, int[] gapZone) {
            int N = land.Length;
            int[] tempId = new int[N];

            for (int iter = 0; iter < iterations; iter++) {
                Array.Copy(cratonId, tempId, N);

                for (int i = 0; i < N; i++) {
                    if (!land[i] || distFromCoast[i] <= marginHops) {
                        continue;
                    }
                    if (gapZone[i] != 0) {
                        continue; // preserve gap zone — do not smooth into it
                    }

                    int[] nb = dual.Neighbourhood[i];

                    // Count neighbours per craton ID
                    Dictionary<int, int> counts = new(8);
                    int cratonNbs = 0;

                    for (int k = 0; k < nb.Length; k++) {
                        int nId = tempId[nb[k]];
                        if (nId <= 0) {
                            continue;
                        }
                        cratonNbs++;
                        counts.TryGetValue(nId, out int prev);
                        counts[nId] = prev + 1;
                    }

                    if (cratonId[i] != 0) {
                        continue; // already a craton cell
                    }

                    // Majority: more than half of neighbours share a craton
                    int threshold = nb.Length / 2;
                    if (cratonNbs > threshold) {
                        int bestId = 0, bestCount = 0;
                        foreach (KeyValuePair<int, int> kv in counts) {
                            if (kv.Value > bestCount) {
                                bestCount = kv.Value;
                                bestId = kv.Key;
                            }
                        }
                        if (bestCount > threshold) {
                            cratonId[i] = bestId;
                        }
                    }

                    // Hole fill: surrounded entirely by craton cells
                    if (cratonId[i] == 0 && cratonNbs == nb.Length) {
                        int bestId = 0, bestCount = 0;
                        foreach (KeyValuePair<int, int> kv in counts) {
                            if (kv.Value > bestCount) {
                                bestCount = kv.Value;
                                bestId = kv.Key;
                            }
                        }
                        cratonId[i] = bestId;
                    }
                }
            }
        }
        #endregion

        #region Stage 6b — Inward Craton Distance
        /// <summary>
        ///     BFS inward distance from the nearest non-craton cell for every craton cell.
        ///     Seeds the BFS from craton boundary cells (cells adjacent to any non-craton cell).
        ///     Result:
        ///       innerDist[craton cell] = 0  →  cell is on the craton boundary (outer ring)
        ///       innerDist[craton cell] = N  →  cell is N hops inside the craton interior
        ///       innerDist[non-craton cell] = 0  (initialised to 0, unused by ShrinkCratons)
        ///     Used by ShrinkCratons to determine which cells are in the erosion zone.
        /// </summary>
        private static int[] ComputeInwardCratonDistance(Dual dual, int[] cratonId) {
            int N = cratonId.Length;
            int[] dist = new int[N];
            for (int i = 0; i < N; i++) {
                dist[i] = cratonId[i] > 0 ? int.MaxValue : 0;
            }

            Queue<int> q = new Queue<int>(N / 4);

            // Seed: craton cells with at least one non-craton neighbour (distance 0 = outer edge)
            for (int i = 0; i < N; i++) {
                if (cratonId[i] == 0) {
                    continue;
                }
                int[] nb = dual.Neighbourhood[i];
                for (int k = 0; k < nb.Length; k++) {
                    if (cratonId[nb[k]] == 0) {
                        dist[i] = 0;
                        q.Enqueue(i);
                        break;
                    }
                }
            }

            // BFS inward through craton cells only
            while (q.Count > 0) {
                int a = q.Dequeue();
                int da = dist[a];
                int[] nb = dual.Neighbourhood[a];
                for (int k = 0; k < nb.Length; k++) {
                    int b = nb[k];
                    if (cratonId[b] > 0 && dist[b] > da + 1) {
                        dist[b] = da + 1;
                        q.Enqueue(b);
                    }
                }
            }

            return dist;
        }
        #endregion

        #region Stage 6b — Craton Shrinkage
        /// <summary>
        ///     Erodes the outer boundary of every craton by up to <paramref name="shrinkHops"/> rings.
        ///
        ///     Algorithm per craton cell i:
        ///       normalizedDepth = innerDist[i] / shrinkHops   (0 = outer edge, → 1 = deepest eligible)
        ///       noiseVal        = snoise(pos * noiseFreq) normalised to [0,1]
        ///       erodeProb       = lerp(1.0, noiseVal, randomness)
        ///       Erode if: erodeProb > normalizedDepth
        ///
        ///     At randomness = 0: erodeProb = 1.0; every cell with innerDist &lt; shrinkHops is eroded
        ///       (uniform peel of exactly shrinkHops rings).
        ///     At randomness = 1: erodeProb = noiseVal; outer cells eroded more often than inner,
        ///       producing an organic irregular boundary.
        ///
        ///     Seed cells are never eroded.
        ///     Uses seed XOR constant 0xABCD1234.
        /// </summary>
        private static void ShrinkCratons(
            Dual dual, int[] cratonId, List<int> seeds,
            int[] innerDist, int shrinkHops,
            float randomness, float noiseFrequency, uint noiseSeed) {
            if (shrinkHops <= 0) {
                return;
            }

            HashSet<int> seedSet = new HashSet<int>(seeds);
            float seedOffset = noiseSeed * 0.0001f;

            for (int i = 0; i < cratonId.Length; i++) {
                if (cratonId[i] == 0) {
                    continue; // not a craton cell
                }
                if (seedSet.Contains(i)) {
                    continue; // protect seed — never erode the nucleus
                }
                if (innerDist[i] == int.MaxValue || innerDist[i] >= shrinkHops) {
                    continue; // outside the erosion zone
                }

                // normalizedDepth in [0, 1): 0 = outer edge, approaches 1 = deepest eligible cell
                float normalizedDepth = (float)innerDist[i] / shrinkHops;

                // Noise value in [0, 1]
                float3 pos = new float3(
                    (float)dual.Cells[i].Centre.x,
                    (float)dual.Cells[i].Centre.y,
                    (float)dual.Cells[i].Centre.z);
                float noiseVal = (noise.snoise((pos * noiseFrequency) + seedOffset) + 1f) * 0.5f;

                // Blend between deterministic (erodeProb=1) and noise-driven
                float erodeProb = math.lerp(1.0f, noiseVal, randomness);

                if (erodeProb > normalizedDepth) {
                    cratonId[i] = 0; // erode — cell becomes unclaimed continental land
                }
            }
        }
        #endregion

        #region Stage 7 — Material Data Population
        /// <summary>
        ///     Populates a MaterialData instance for a single cell using noise-modulated
        ///     values drawn from TectonicReference (Tectonics class).
        ///     Pipeline per cell:
        ///     1. Determine basement type and continental kind.
        ///     2. Fetch baseline from the appropriate MaterialData factory method.
        ///     3. Apply three decorrelated noise channels (thickness, thermal, hydration)
        ///     to vary properties spatially.
        ///     4. Scale strength parameters proportionally to thickness variance.
        ///     Noise decorrelation: each channel uses a different frequency multiplier
        ///     and a different additive seed offset so adjacent cells vary smoothly
        ///     but the three channels are uncorrelated.
        /// </summary>
        public static MaterialData PopulateMaterialData(bool isLand, bool isCraton, int cellIndex, Dual dual, uint seed) {
            CrustalBasementType basement = isLand ? CrustalBasementType.Continental : CrustalBasementType.Oceanic;
            ContinentalKind kind = isCraton ? ContinentalKind.Craton : ContinentalKind.Generic;
            MaterialData data = MaterialData.CreateDefault(basement, kind);

            float3 pos = new(
                (float)dual.Cells[cellIndex].Centre.x,
                (float)dual.Cells[cellIndex].Centre.y,
                (float)dual.Cells[cellIndex].Centre.z);
            float seedOffset = seed * 0.001f;

            // Three decorrelated noise channels (different frequency + phase offsets)
            float noiseThickness = (noise.snoise((pos * 2.0f) + seedOffset) + 1f) * 0.5f; // [0,1]
            float noiseThermal = (noise.snoise((pos * 4.0f) + seedOffset + 17.3f) + 1f) * 0.5f;
            float noiseHydration = (noise.snoise((pos * 3.0f) + seedOffset + 31.7f) + 1f) * 0.5f;

            if (basement == CrustalBasementType.Continental && kind == ContinentalKind.Craton) {
                // ── Craton ───────────────────────────────────────────────────────────
                data.CrustThickness = math.lerp(
                    Tectonics.ShieldCrustThickness.Min,
                    Tectonics.ShieldCrustThickness.Max,
                    noiseThickness);

                float lithoTotal = math.lerp(
                    Tectonics.CratonLithosphereThickness.Min,
                    Tectonics.CratonLithosphereThickness.Max,
                    noiseThickness);
                data.RigidUpperMantleThickness = lithoTotal - data.CrustThickness;

                data.Temperature = math.lerp(
                    Tectonics.CratonMohoTemperature.Min,
                    Tectonics.CratonMohoTemperature.Max,
                    noiseThermal);

                data.Hydration = math.lerp(
                    Tectonics.DryLithosphereHydration.Min + 10f,
                    Tectonics.DryLithosphereHydration.Max,
                    noiseHydration);

                data.GeothermalGradient = math.lerp(
                    Tectonics.GeothermalGradientCraton.Min,
                    Tectonics.GeothermalGradientCraton.Max,
                    noiseThermal);

                data.PorePressureRatio = math.lerp(0.20f, 0.35f, noiseHydration);
            } else if (basement == CrustalBasementType.Continental) {
                // ── Generic continental ───────────────────────────────────────────────
                data.CrustThickness = math.lerp(30f, 50f, noiseThickness);

                float lithoTotal = math.lerp(
                    Tectonics.PhanerozoicLithosphereThickness.Min,
                    Tectonics.PhanerozoicLithosphereThickness.Max,
                    noiseThickness);
                data.RigidUpperMantleThickness = lithoTotal - data.CrustThickness;

                data.Temperature = math.lerp(
                    Tectonics.ContinentalMohoTemperature.Min,
                    Tectonics.ContinentalMohoTemperature.Max,
                    noiseThermal);

                data.Hydration = math.lerp(
                    Tectonics.MORBSourceHydration.Min,
                    Tectonics.MORBSourceHydration.Max,
                    noiseHydration);

                data.GeothermalGradient = math.lerp(
                    Tectonics.GeothermalGradientContinental.Min,
                    Tectonics.GeothermalGradientContinental.Max,
                    noiseThermal);

                data.PorePressureRatio = math.lerp(0.35f, 0.50f, noiseHydration);
            } else {
                // ── Oceanic ──────────────────────────────────────────────────────────
                data.CrustThickness = math.lerp(
                    Tectonics.OceanicCrustRange.Min,
                    Tectonics.OceanicCrustRange.Max,
                    noiseThickness);

                float oceanLitho = math.lerp(20f, 100f, noiseThickness);
                data.RigidUpperMantleThickness = math.max(0f, oceanLitho - data.CrustThickness);

                data.Temperature = math.lerp(500f, 700f, noiseThermal);
                data.Hydration = math.lerp(100f, 200f, noiseHydration);

                data.GeothermalGradient = math.lerp(
                    Tectonics.GeothermalGradientOceanic.Min,
                    Tectonics.GeothermalGradientOceanic.Max,
                    noiseThermal);

                data.PorePressureRatio = math.lerp(0.40f, 0.55f, noiseHydration);
                data.OceanAge = -1;
            }

            // Scale strength parameters proportionally with thickness
            // Thicker = stronger; clamp ratio to avoid extreme outliers
            MaterialData baseline = MaterialData.CreateDefault(basement, kind);
            float thickRatio = math.clamp(data.CrustThickness / baseline.CrustThickness, 0.7f, 1.4f);

            data.OpeningTensileStrength *= thickRatio;
            data.Cohesion *= thickRatio;
            data.NormalStiffness *= thickRatio;
            data.TangentialStiffness *= thickRatio;

            return data;
        }
        #endregion

        #region Stage 4b — Craton Seed Placement
        /// <summary>
        ///     Places up to `count` craton seeds using a Poisson-disk-inspired approach:
        ///     1. Shuffle candidates randomly.
        ///     2. Accept a candidate if it is farther than `spacingHops` from all already-accepted seeds.
        ///     3. If spacing rejects too many and the accepted count is below `count`,
        ///     fall back to farthest-point sampling from the remaining candidates.
        ///     Seeds are interior-biased because candidates already exclude coastal margins
        ///     (see CollectCratonCandidates).
        ///     Uses seed XOR constant 0xDEF01234.
        /// </summary>
        private static List<int> PickCratonSeeds(
            Dual dual,
            List<int> candidates,
            int count,
            int spacingHops,
            System.Random rng) {
            count = Math.Min(count, candidates.Count);
            List<int> seeds = new(count);

            if (spacingHops <= 0) {
                // No spacing constraint — farthest-point sampling on candidates
                return PickCratonSeeds_FarthestPoint(dual, candidates, count, rng);
            }

            // Poisson-disk pass: BFS distance matrix would be expensive;
            // approximate with 1-dot angular distance (monotonic proxy on unit sphere).
            // Minimum acceptance distance in angular terms: spacingHops * edgeAngular
            // We don't have edgeAngular here, so use pre-seeded farthest-point
            // but skip candidates closer than spacingHops by BFS check on the first few.
            // Practical approach for typical cell counts:
            //   • Shuffle candidates.
            //   • Accept candidate if min BFS dist from any seed > spacingHops.
            //   • BFS is bounded to spacingHops depth — fast.

            List<int> shuffled = new(candidates);
            ShuffleFisherYates(shuffled, rng);

            foreach (int cell in shuffled) {
                if (seeds.Count >= count) {
                    break;
                }

                // Check BFS distance from all existing seeds to this cell
                bool tooClose = false;
                foreach (int seed in seeds) {
                    if (BFSDistanceBounded(dual, seed, cell, spacingHops) <= spacingHops) {
                        tooClose = true;
                        break;
                    }
                }

                if (!tooClose) {
                    seeds.Add(cell);
                }
            }

            // Fallback: if Poisson-disk didn't place enough seeds, supplement with farthest-point
            if (seeds.Count < count) {
                List<int> remaining = new(candidates);
                foreach (int s in seeds) {
                    remaining.Remove(s);
                }
                List<int> extra = PickCratonSeeds_FarthestPoint(dual, remaining, count - seeds.Count, rng);
                seeds.AddRange(extra);
            }

            return seeds;
        }

        /// <summary>
        ///     Farthest-point sampling on a candidate list.
        ///     Each subsequent seed maximises minimum angular distance from existing seeds.
        /// </summary>
        private static List<int> PickCratonSeeds_FarthestPoint(Dual dual, List<int> candidates, int count, System.Random rng) {
            count = Math.Min(count, candidates.Count);
            List<int> seeds = new(count);
            double[] distBest = new double[candidates.Count];
            for (int i = 0; i < distBest.Length; i++) {
                distBest[i] = double.MaxValue;
            }

            // Random start
            int firstIdx = rng.Next(0, candidates.Count);
            seeds.Add(candidates[firstIdx]);

            Double3 firstDir = dual.Cells[candidates[firstIdx]].Centre;
            for (int i = 0; i < candidates.Count; i++) {
                distBest[i] = 1.0 - Double3.Dot(dual.Cells[candidates[i]].Centre, firstDir);
            }
            distBest[firstIdx] = -1;

            for (int s = 1; s < count; s++) {
                int best = -1;
                double bestD = -1;
                for (int i = 0; i < candidates.Count; i++) {
                    if (distBest[i] > bestD) {
                        bestD = distBest[i];
                        best = i;
                    }
                }
                if (best < 0) {
                    break;
                }

                seeds.Add(candidates[best]);
                distBest[best] = -1;

                Double3 dir = dual.Cells[candidates[best]].Centre;
                for (int i = 0; i < candidates.Count; i++) {
                    if (distBest[i] < 0) {
                        continue;
                    }
                    double d = 1.0 - Double3.Dot(dual.Cells[candidates[i]].Centre, dir);
                    if (d < distBest[i]) {
                        distBest[i] = d;
                    }
                }
            }

            return seeds;
        }

        /// <summary>
        ///     Fisher-Yates in-place shuffle.
        /// </summary>
        private static void ShuffleFisherYates(List<int> list, System.Random rng) {
            for (int i = list.Count - 1; i > 0; i--) {
                int j = rng.Next(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>
        ///     BFS distance between two cells, bounded at maxDist.
        ///     Returns maxDist+1 if the distance exceeds maxDist (early-exit for Poisson check).
        /// </summary>
        private static int BFSDistanceBounded(Dual dual, int from, int to, int maxDist) {
            if (from == to) {
                return 0;
            }

            Dictionary<int, int> dist = new() { [from] = 0 };
            Queue<int> q = new();
            q.Enqueue(from);

            while (q.Count > 0) {
                int cur = q.Dequeue();
                int d = dist[cur];
                if (d >= maxDist) {
                    continue;
                }

                int[] nb = dual.Neighbourhood[cur];
                for (int k = 0; k < nb.Length; k++) {
                    int next = nb[k];
                    if (dist.ContainsKey(next)) {
                        continue;
                    }
                    dist[next] = d + 1;
                    if (next == to) {
                        return d + 1;
                    }
                    q.Enqueue(next);
                }
            }

            return maxDist + 1; // Not reached within maxDist hops
        }
        #endregion

        #region Debug Colors
        /// <summary>
        ///     Populates debug colors for the land mask:
        ///     Land → warm tan
        ///     Ocean → cool blue-gray
        /// </summary>
        private static void PopulateDebugColors_LandMask(ref Color[] debugColors, bool[] land) {
            Color landColor = new(0.78f, 0.67f, 0.45f); // sandy tan
            Color oceanColor = new(0.25f, 0.42f, 0.68f); // mid-blue
            for (int i = 0; i < debugColors.Length; i++) {
                debugColors[i] = land[i] ? landColor : oceanColor;
            }
        }

        /// <summary>
        ///     Colors cells to show craton candidate eligibility:
        ///     Ocean → blue-gray
        ///     Land within coast margin → pale yellow (ineligible)
        ///     Land beyond margin (candidates) → warm tan
        /// </summary>
        private static void PopulateDebugColors_CratonCandidates(
            ref Color[] debugColors, bool[] land, int[] distFromCoast, int marginHops) {
            Color oceanColor = new(0.25f, 0.42f, 0.68f);
            Color marginColor = new(0.98f, 0.96f, 0.60f);
            Color validColor = new(0.78f, 0.67f, 0.45f);

            for (int i = 0; i < debugColors.Length; i++) {
                if (!land[i]) {
                    debugColors[i] = oceanColor;
                } else if (distFromCoast[i] <= marginHops) {
                    debugColors[i] = marginColor;
                } else {
                    debugColors[i] = validColor;
                }
            }
        }

        /// <summary>
        ///     Colors grown craton patches by unique hues (1 per craton).
        ///     Ocean and non-craton land use neutral colours.
        /// </summary>
        private static void PopulateDebugColors_GrownCratons(
            ref Color[] debugColors, int[] cratonId, List<int> seeds) {
            int K = seeds.Count;
            HashSet<int> seedSet = new(seeds);

            for (int i = 0; i < cratonId.Length; i++) {
                int id = cratonId[i];
                if (id <= 0) {
                    continue;
                }
                float hue = (float)(id - 1) / K;
                float value = seedSet.Contains(i) ? 0.50f : 0.95f;
                debugColors[i] = Color.HSVToRGB(hue, 0.80f, value);
            }
        }

        /// <summary>
        ///     Renders the land-likelihood field as a heat map.
        ///     High likelihood → hot orange/red; low likelihood → cool blue.
        ///     Useful for inspecting the Stage 1 likelihood field before expansion.
        ///     Call this from GenerateLandMask before FrontierExpansion if you want to
        ///     visualise the field directly (add a config toggle if needed).
        /// </summary>
        private static void PopulateDebugColors_LandLikelihood(ref Color[] debugColors, float[] likelihood) {
            for (int i = 0; i < debugColors.Length; i++) {
                float t = likelihood[i]; // already in [0, 1] after normalisation
                debugColors[i] = Color.Lerp(new Color(0.1f, 0.2f, 0.6f), new Color(0.9f, 0.3f, 0.05f), t);
            }
        }

        /// <summary>
        ///     Renders BFS distance-to-coast as a gradient.
        ///     Coast (dist 0) → blue; deep interior (high dist) → white/bright.
        ///     Ocean cells are blue-gray.
        /// </summary>
        private static void PopulateDebugColors_DistanceToCoast(
            ref Color[] debugColors, bool[] land, int[] distFromCoast) {
            // Find max interior distance for normalisation
            int maxDist = 0;
            for (int i = 0; i < distFromCoast.Length; i++) {
                if (land[i] && distFromCoast[i] != int.MaxValue && distFromCoast[i] > maxDist) {
                    maxDist = distFromCoast[i];
                }
            }
            if (maxDist == 0) {
                maxDist = 1;
            }

            Color oceanColor = new(0.25f, 0.42f, 0.68f);
            Color coastColor = new(0.40f, 0.70f, 0.55f);
            Color interiorColor = new(0.95f, 0.92f, 0.85f);

            for (int i = 0; i < debugColors.Length; i++) {
                if (!land[i]) {
                    debugColors[i] = oceanColor;
                    continue;
                }
                int d = distFromCoast[i] == int.MaxValue ? maxDist : distFromCoast[i];
                float t = (float)d / maxDist;
                debugColors[i] = Color.Lerp(coastColor, interiorColor, t);
            }
        }
        #endregion

        #region Public API
        /// <summary>Quick entry-point with minimal parameters.</summary>
        public static void Generate(Dual dual, PlanetDataStore dataStore, int seed) {
            SupercontinentGeneratorV2Config config = SupercontinentGeneratorV2Config.Default;
            config.Seed = (uint)seed;
            Generate(dual, dataStore, config);
        }

        /// <summary>Full entry-point with explicit configuration.</summary>
        public static void Generate(Dual dual, PlanetDataStore dataStore, SupercontinentGeneratorV2Config config) {
            int cellCount = dual.Cells.Length;
            if (!dataStore.HasData || dataStore.CellCount != cellCount) {
                dataStore.Initialize(dual.Resolution);
            }

            // ── Stage 0: Resolution-aware metrics ──────────────────────────────
            double edgeKm = Dual.ApproximateEdgeLength(dual.Resolution) * Earth.RadiusKm;
            double cellAreaKm2 = Earth.SurfaceAreaKm2 / cellCount;

            // ── Stages 1–2: Land mask ───────────────────────────────────────────
            bool[] land = GenerateLandMask(dual, config, edgeKm, cellAreaKm2, out Color[] debugColors);

            // ── Stage 3: Distance-from-coast field ─────────────────────────────
            int[] distFromCoast = ComputeDistanceFromCoast(dual, land);

            // ── Stages 4–6: Craton generation ──────────────────────────────────
            int[] cratonId = new int[cellCount]; // 0 = not craton, >0 = craton ID (1-indexed)
            if (config.GenerateCratons) {
                GenerateCratons(dual, land, cratonId, distFromCoast, config, edgeKm, ref debugColors);
            }

            // ── Stage 7: Material population ───────────────────────────────────
            for (int i = 0; i < cellCount; i++) {
                bool isCraton = cratonId[i] > 0;
                MaterialData data = PopulateMaterialData(land[i], isCraton, i, dual, config.Seed);
                data.Color = debugColors[i];
                dataStore.SetData(i, data);
            }
        }
        #endregion

        #region Stage 1 — Frontier Expansion
        /// <summary>
        ///     Best-first frontier expansion: greedily expands from the seed cells,
        ///     always consuming the frontier cell with the highest likelihood score,
        ///     until the target land fraction is reached.
        ///     Guarantees a connected landmass for each seed group because only
        ///     cells adjacent to already-land cells enter the frontier.
        /// </summary>
        private static bool[] FrontierExpansion(Dual dual, float[] likelihood, float targetFraction) {
            int N = dual.Cells.Length;
            int targetCells = (int)Math.Round(N * Math.Clamp(targetFraction, 0.01f, 0.99f));
            bool[] land = new bool[N];

            // Priority queue: (score, cellIndex) — max-heap using SortedSet trick
            // Unity doesn't ship System.Collections.Generic.PriorityQueue until .NET 6,
            // so we use a sorted list with a (negated score, index) key for min-heap on -score.
            SortedList<(float negScore, int idx), int> frontier = new(
                Comparer<(float negScore, int idx)>.Create((a, b) => {
                    int c = a.negScore.CompareTo(b.negScore);
                    return c != 0 ? c : a.idx.CompareTo(b.idx);
                })
            );

            bool[] inFrontier = new bool[N];

            // Seed all starting cells
            foreach (int seedCell in FindSeedCells(dual, likelihood)) {

                land[seedCell] = true;
                foreach (int nb in dual.Neighbourhood[seedCell]) {
                    if (!land[nb] && !inFrontier[nb]) {
                        frontier.Add((-likelihood[nb], nb), nb);
                        inFrontier[nb] = true;
                    }
                }
            }

            // Note: Array.Count(true) is not available; use manual count
            int landCount = 0;
            for (int i = 0; i < N; i++) {
                if (land[i]) {
                    landCount++;
                }
            }

            while (landCount < targetCells && frontier.Count > 0) {
                // Pop best cell
                (float negScore, int idx) firstKey = frontier.Keys[0];
                int cell = frontier.Values[0];
                frontier.RemoveAt(0);
                inFrontier[cell] = false;

                if (land[cell]) {
                    continue;
                }

                land[cell] = true;
                landCount++;

                // Expand neighbours
                int[] nb = dual.Neighbourhood[cell];
                for (int k = 0; k < nb.Length; k++) {
                    int nbCell = nb[k];
                    if (!land[nbCell] && !inFrontier[nbCell]) {
                        frontier.Add((-likelihood[nbCell], nbCell), nbCell);
                        inFrontier[nbCell] = true;
                    }
                }
            }

            return land;
        }

        /// <summary>
        ///     Returns all cells that should be treated as initial seeds for frontier expansion.
        ///     For SupercontinentCount = 1, returns the single highest-likelihood cell.
        ///     For N > 1, returns the N cells that were chosen as seed centres by PickContinentSeeds.
        ///     This helper finds those cells by picking the top-N by likelihood score.
        /// </summary>
        private static IEnumerable<int> FindSeedCells(Dual dual, float[] likelihood) {
            // Return the single highest-likelihood cell as the expansion origin.
            // For multi-seed support the frontier is expanded from multiple origins simultaneously.
            int best = 0;
            for (int i = 1; i < likelihood.Length; i++) {
                if (likelihood[i] > likelihood[best]) {
                    best = i;
                }
            }
            yield return best;
        }
        #endregion
    }
}