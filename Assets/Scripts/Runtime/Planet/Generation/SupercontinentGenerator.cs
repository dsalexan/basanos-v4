using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Unity.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Planet.Generation {
    /// <summary>
    /// Generates Earth-like supercontinents on a hex sphere using Voronoi + CA + DLA pipeline.
    /// 
    /// Pipeline:
    /// 1. Voronoi: Partition sphere into regions via farthest-point seeds
    /// 2. Merge: Expand regions from a core to reach target land fraction
    /// 3. CA: Smooth coastlines with cellular automata
    /// 4. DLA: Roughen coastlines with diffusion-limited aggregation
    /// 5. Cleanup: Ensure single connected landmass
    /// </summary>
    public static class SupercontinentGenerator {
        
        #region Public API
        
        /// <summary>
        /// Generates a supercontinent with default configuration.
        /// </summary>
        public static void Generate(Dual dual, PlanetDataStore dataStore, float oceanicRatio, int seed) {
            var config = SupercontinentConfig.Default;
            config.Seed = (uint)seed;
            config.LandSurface = 1f - oceanicRatio;
            Generate(dual, dataStore, config);
        }
        
        /// <summary>
        /// Generates a supercontinent with custom configuration.
        /// </summary>
        public static void Generate(Dual dual, PlanetDataStore dataStore, SupercontinentConfig config, float planetRadiusKm = 6371f) {
            int cellCount = dual.Cells.Length;

            if (!dataStore.HasData || dataStore.CellCount != cellCount) dataStore.Initialize(dual.Resolution); // Initialize data store if needed
            
            var neighbors = dual.Neighbourhood;
            
            // Generate land mask using the pipeline
            bool[] land = GenerateSupercontinentMask(dual, config, planetRadiusKm, out Color[] debugColors);

            // Generate cratons within the landmass
            int[] cratonId = new int[cellCount]; // 0 = not craton, >0 = craton seed index
            if (config.GenerateCratons) GenerateCratons(dual, land, cratonId, ref debugColors, config, planetRadiusKm);
            
            // Apply mask, material properties, and debug colors to data store
            for (int i = 0; i < cellCount; i++) {
                bool isCraton = cratonId[i] > 0;
                bool isLand = land[i];
                
                // Populate all material properties based on basement/kind with coherent noise variance
                var data = PopulateMaterialData(isLand, isCraton, i, dual, config.Seed);
                data.Color = debugColors[i];
                dataStore.SetData(i, data);
            }
        }
        
        #endregion
        
        #region Pipeline Orchestration
        
        /// <summary>
        /// Main pipeline: Voronoi → Merge → CA → DLA → Cleanup
        /// </summary>
        static bool[] GenerateSupercontinentMask(Dual dual, SupercontinentConfig config, float planetRadiusKm, out Color[] debugColors) {
            debugColors = new Color[dual.Cells.Length];
            int regionCount = config.RegionSeedCount;
            
            // 1) Voronoi regions
            int[] seeds = PickSeedsFarthestPoint(dual, regionCount, config.ForceCenteredSupercontinent, config.Seed);
            int[] regionOfCell = AssignVoronoiRegions(dual, seeds, config.VoronoiWarpStrength, config.VoronoiWarpFreq, config.Seed ^ 0x1234ABCD);

            // PopulateDebugColors_Seeds(ref debugColors, seeds);
            PopulateDebugColors_Regions(ref debugColors, seeds, regionOfCell);
            
            // 2) Merge regions into one continent
            bool[] land = new bool[dual.Cells.Length];
            
            BuildRegionGraph(dual, regionOfCell, regionCount, out int[] regionSize, out List<int>[] regionNeighbors);
            bool[] isLandRegion = PickSupercontinentRegions(regionCount, regionSize, regionNeighbors, config.LandSurface, config.ForceCenteredSupercontinent, config.Seed ^ 0xDEADBEEF);
            for (int i = 0; i < dual.Cells.Length; i++) land[i] = isLandRegion[regionOfCell[i]];
            
            // 3) Smooth with CA (optional)
            if (config.UseCellularAutomataSmoothing) SmoothCoastCA(dual, land, config.CAIterations);
            
            // 4) Roughen coast with local DLA accretion (optional)
            if (config.UseDiffusionLimitedAggregation) {
                CoastAccretionDLA(dual, land, config.Seed ^ 0xCAFEBABE, 
                    config.DLAWalkers, config.DLAMaxSteps, 
                    config.DLABandRadius, config.DLAStickProbability);
            }
            
            // 5) Fractal coast erosion for natural-looking coastlines
            if (config.UseFractalCoast) {
                FractalCoastErosion(dual, land, config.FractalCoastFreq, config.FractalCoastThreshold, config.Seed ^ 0xBEEFCAFE);
            }
            
            // 6) Final polish: CA once more (if enabled) + ensure single connected mass
            if (config.UseCellularAutomataSmoothing) SmoothCoastCA(dual, land, 2);
            KeepLargestLandComponent(dual, land);
            
            // 7) Fill small inner seas (lakes)
            if (config.MinimumInnerSeaArea > 0) FillSmallInnerSeas(dual, land, config.MinimumInnerSeaArea, planetRadiusKm);
            
            // 8) Quota correction: adjust land to match target percentage
            if (config.AdjustToQuota) AdjustLandToQuota(dual, land, config.LandSurface);
            
            return land;
        }
        
        #endregion
        
        #region Material Property Population
        
        /// <summary>
        /// Populates a MaterialData struct based on crustal basement and kind with coherent noise-based variance.
        /// Uses 3D simplex noise for spatial coherence so neighboring cells have similar properties.
        /// All value ranges are sourced from TectonicReference (scientific literature).
        /// </summary>
        static MaterialData PopulateMaterialData(bool isLand, bool isCraton, int cellIndex, Dual dual, uint seed) {
            // Determine basement type and kind
            CrustalBasementType basement = isLand ? CrustalBasementType.Continental : CrustalBasementType.Oceanic;
            ContinentalKind kind = isCraton ? ContinentalKind.Craton : ContinentalKind.Generic;
            
            // Get baseline values from factory
            var data = MaterialData.CreateDefault(basement, kind);
            
            // Cell position for coherent noise (already normalized)
            float3 pos = new float3(
                (float)dual.Cells[cellIndex].Centre.x,
                (float)dual.Cells[cellIndex].Centre.y,
                (float)dual.Cells[cellIndex].Centre.z
            );
            
            // Generate noise samples at different frequencies for different properties
            // Use seed offsets to decorrelate the noise fields
            float seedOffset = seed * 0.001f;
            
            // Low frequency noise for regional variation (crust/lithosphere thickness)
            float noiseThickness = (noise.snoise(pos * 2f + seedOffset) + 1f) * 0.5f; // 0-1
            
            // Medium frequency noise for thermal properties
            float noiseThermal = (noise.snoise(pos * 4f + seedOffset + 17.3f) + 1f) * 0.5f;
            
            // Different noise channel for hydration
            float noiseHydration = (noise.snoise(pos * 3f + seedOffset + 31.7f) + 1f) * 0.5f;
            
            // Apply variance based on basement type and kind
            if (basement == CrustalBasementType.Continental && kind == ContinentalKind.Craton) {
                // Craton thickness: ShieldCrustThickness 30-45 km
                data.CrustThickness = math.lerp(
                        TectonicReference.ShieldCrustThickness.Min,
                        TectonicReference.ShieldCrustThickness.Max,
                        noiseThickness
                    );
                    
                    // Craton lithosphere: 150-250 km total
                    float cratonLithoTotal = math.lerp(
                        TectonicReference.CratonLithosphereThickness.Min,
                        TectonicReference.CratonLithosphereThickness.Max,
                        noiseThickness
                    );
                    data.RigidUpperMantleThickness = cratonLithoTotal - data.CrustThickness;
                    
                    // Craton Moho temperature: 300-500°C (cold, stable)
                    data.Temperature = math.lerp(
                        TectonicReference.CratonMohoTemperature.Min,
                        TectonicReference.CratonMohoTemperature.Max,
                        noiseThermal
                    );
                    
                    // Craton hydration: very dry, minimal variance (10-30 ppm)
                    data.Hydration = math.lerp(
                        TectonicReference.DryLithosphereHydration.Min + 10f,
                        TectonicReference.DryLithosphereHydration.Max,
                        noiseHydration
                    );
                    
                    // Craton geothermal gradient: 15-20 °C/km
                    data.GeothermalGradient = math.lerp(
                        TectonicReference.GeothermalGradientCraton.Min,
                        TectonicReference.GeothermalGradientCraton.Max,
                        noiseThermal
                    );
                    
                // Craton pore pressure: low (dry, stable) 0.2-0.35
                data.PorePressureRatio = math.lerp(0.2f, 0.35f, noiseHydration);
            } else if (basement == CrustalBasementType.Continental) {
                // Continental (non-craton)
                // Continental thickness: 35-40 km average, allow 30-50 for variance
                    data.CrustThickness = math.lerp(30f, 50f, noiseThickness);
                    
                    // Continental lithosphere: 100-140 km (Phanerozoic)
                    float contLithoTotal = math.lerp(
                        TectonicReference.PhanerozoicLithosphereThickness.Min,
                        TectonicReference.PhanerozoicLithosphereThickness.Max,
                        noiseThickness
                    );
                    data.RigidUpperMantleThickness = contLithoTotal - data.CrustThickness;
                    
                    // Continental Moho temperature: 500-700°C
                    data.Temperature = math.lerp(
                        TectonicReference.ContinentalMohoTemperature.Min,
                        TectonicReference.ContinentalMohoTemperature.Max,
                        noiseThermal
                    );
                    
                    // Continental hydration: 50-200 ppm (MORB-source typical)
                    data.Hydration = math.lerp(
                        TectonicReference.MORBSourceHydration.Min,
                        TectonicReference.MORBSourceHydration.Max,
                        noiseHydration
                    );
                    
                    // Continental geothermal gradient: 20-25 °C/km
                    data.GeothermalGradient = math.lerp(
                        TectonicReference.GeothermalGradientContinental.Min,
                        TectonicReference.GeothermalGradientContinental.Max,
                        noiseThermal
                    );
                    
                // Continental pore pressure: hydrostatic range 0.35-0.5
                data.PorePressureRatio = math.lerp(0.35f, 0.5f, noiseHydration);
            } else {
                // Oceanic
                // Oceanic crust thickness: 5-10 km
                    data.CrustThickness = math.lerp(
                        TectonicReference.OceanicCrustRange.Min,
                        TectonicReference.OceanicCrustRange.Max,
                        noiseThickness
                    );
                    
                    // Oceanic lithosphere: 7-120 km (age-dependent, but no age yet so use range)
                    // Young oceanic ~20-40 km, older ~80-120 km
                    float oceanLithoTotal = math.lerp(20f, 100f, noiseThickness);
                    data.RigidUpperMantleThickness = math.max(0, oceanLithoTotal - data.CrustThickness);
                    
                    // Oceanic temperature: 500-700°C (moderately warm, young)
                    data.Temperature = math.lerp(500f, 700f, noiseThermal);
                    
                    // Oceanic hydration: 100-200 ppm (MORB-source)
                    data.Hydration = math.lerp(100f, 200f, noiseHydration);
                    
                    // Oceanic geothermal gradient: 20-30 °C/km
                    data.GeothermalGradient = math.lerp(
                        TectonicReference.GeothermalGradientOceanic.Min,
                        TectonicReference.GeothermalGradientOceanic.Max,
                        noiseThermal
                    );
                    
                    // Oceanic pore pressure: moderate 0.4-0.55
                    data.PorePressureRatio = math.lerp(0.4f, 0.55f, noiseHydration);
                    
                // Oceanic: no age tracking yet (requires spreading ridges)
                data.OceanAge = -1;
            }
            
            // Scale strength parameters proportionally with thickness variance
            // Thicker = stronger, thinner = weaker
            float thicknessRatio = data.CrustThickness / MaterialData.CreateDefault(basement, kind).CrustThickness;
            thicknessRatio = math.clamp(thicknessRatio, 0.7f, 1.4f);
            
            data.OpeningTensileStrength *= thicknessRatio;
            data.Cohesion *= thicknessRatio;
            data.NormalStiffness *= thicknessRatio;
            data.TangentialStiffness *= thicknessRatio;
            
            return data;
        }
        
        #endregion
        
        #region 1. Voronoi Seed Selection
        
        /// <summary>
        /// Pick seeds using farthest-point sampling for "blue-noise-ish" spacing.
        /// Much better than random sampling which tends to cluster.
        /// </summary>
        static int[] PickSeedsFarthestPoint(Dual dual, int seedCount, bool forceCenteredSupercontinent, uint randomSeed) {
            var random = new System.Random((int)randomSeed);
            
            int N = dual.Cells.Length;
            
            var seeds = new int[seedCount];
            seeds[0] = forceCenteredSupercontinent ? dual.GetClosestCell(Double3.back).Index : random.Next(0, N); // Start with a random seed
            
            // Track each cell's distance to closest seed (use 1-dot as monotonic angular proxy)
            var best = new double[N];
            for (int i = 0; i < N; i++) best[i] = 1 - Double3.Dot(dual.Cells[i].Centre, dual.Cells[seeds[0]].Centre);
            
            for (int s = 1; s < seedCount; s++) {
                // Find the cell farthest from any existing seed
                int farIdx = 0;
                double farVal = best[0];
                for (int i = 1; i < N; i++) {
                    if (best[i] > farVal) {
                        farVal = best[i];
                        farIdx = i;
                    }
                }
                
                seeds[s] = farIdx;
                
                // Update best distances
                var seedDir = dual.Cells[farIdx].Centre;
                for (int i = 0; i < N; i++) {
                    double d = 1d - Double3.Dot(dual.Cells[i].Centre, seedDir);
                    if (d < best[i]) best[i] = d;
                }
            }
            
            return seeds;
        }
        
        #endregion
        
        #region 2. Voronoi Region Assignment
        
        /// <summary>
        /// Warp a direction on the sphere using 3D noise in the tangent plane.
        /// Creates organic, non-linear region borders.
        /// </summary>
        static float3 WarpOnSphere(float3 dirUnit, float warpStrength, float warpFreq, float warpSeed) {
            if (warpStrength <= 0f) return dirUnit;
            
            // 3D noise-based vector field
            float3 p = dirUnit * warpFreq + warpSeed;
            float3 v = new float3(
                noise.snoise(p + new float3(19.1f, 0, 0)),
                noise.snoise(p + new float3(0, 23.7f, 0)),
                noise.snoise(p + new float3(0, 0, 31.3f))
            );
            
            // Project to tangent plane so it doesn't push inward/outward
            float3 vTangent = v - dirUnit * math.dot(v, dirUnit);
            
            return math.normalize(dirUnit + vTangent * warpStrength);
        }
        
        /// <summary>
        /// Assign each cell to its nearest seed (spherical Voronoi).
        /// Uses max dot product for closest on unit sphere.
        /// </summary>
        static int[] AssignVoronoiRegions(Dual dual, int[] seeds, float warpStrength, float warpFreq, float warpSeed) {
            int k = seeds.Length;
            
            // Seed directions
            var seedDir = new Double3[k];
            for (int s = 0; s < k; s++) seedDir[s] = dual.Cells[seeds[s]].Centre;
            
            var regionOfCell = new int[dual.Cells.Length];
            for (int i = 0; i < dual.Cells.Length; i++) {
                float3 c = new float3((float)dual.Cells[i].Centre.x, (float)dual.Cells[i].Centre.y, (float)dual.Cells[i].Centre.z);
                float3 _p = WarpOnSphere(c, warpStrength, warpFreq, warpSeed);
                Double3 p = new Double3(_p.x, _p.y, _p.z);
                
                int bestS = 0;
                double bestDot = Double3.Dot(p, seedDir[0]);
                for (int s = 1; s < k; s++) {
                    double d = Double3.Dot(p, seedDir[s]);
                    if (d > bestDot) {
                        bestDot = d;
                        bestS = s;
                    }
                }
                
                regionOfCell[i] = bestS;
            }
            
            return regionOfCell;
        }
        
        #endregion
        
        #region 3. Region Graph & Merge
        
        /// <summary>
        /// Build region adjacency graph and compute region sizes.
        /// </summary>
        static void BuildRegionGraph(Dual dual, int[] regions, int regionCount, out int[] regionSize, out List<int>[] regionNeighbors) {
            regionSize = new int[regionCount];
            regionNeighbors = new List<int>[regionCount];
            for (int r = 0; r < regionCount; r++) regionNeighbors[r] = new List<int>(8);
            
            // Count sizes
            for (int i = 0; i < regions.Length; i++) regionSize[regions[i]]++;
            
            // Build adjacency (undirected)
            var seen = new HashSet<long>();
            for (int i = 0; i < regions.Length; i++) {
                int a = regions[i];
                var nb = dual.Neighbourhood[i];
                for (int t = 0; t < nb.Length; t++) {
                    int j = nb[t];
                    int b = regions[j];
                    if (a == b) continue;
                    
                    int lo = math.min(a, b);
                    int hi = math.max(a, b);
                    long key = ((long)lo << 32) | (uint)hi;
                    
                    if (seen.Add(key)) {
                        regionNeighbors[lo].Add(hi);
                        regionNeighbors[hi].Add(lo);
                    }
                }
            }
        }
        
        /// <summary>
        /// Expand land regions from a core to target fraction (single blob guaranteed).
        /// Uses randomized frontier expansion at the region level.
        /// </summary>
        static bool[] PickSupercontinentRegions(
            int regionCount,
            int[] regionSize,
            List<int>[] regionNeighbors,
            float targetLandFraction,
            bool forceCenteredSupercontinent,
            uint randomSeed
        ) {
            var random = new System.Random((int)randomSeed);
            
            int totalCells = 0;
            for (int r = 0; r < regionCount; r++) totalCells += regionSize[r];
            
            int targetCells = (int)math.round(totalCells * math.clamp(targetLandFraction, 0.05f, 0.95f));
            
            // Pick core region:
            // - If forceCenteredSupercontinent: use region 0 (contains the north pole seed)
            // - Otherwise: weighted random by size for a chunky pangea
            int core = 0;
            if (!forceCenteredSupercontinent) {
                int roll = random.Next(0, totalCells);
                int acc = 0;
                for (int r = 0; r < regionCount; r++) {
                    acc += regionSize[r];
                    if (roll < acc) { core = r; break; }
                }
            }
            
            var isLandRegion = new bool[regionCount];
            var inFrontier = new bool[regionCount];
            var frontier = new List<int>(128);
            
            isLandRegion[core] = true;
            int landCells = regionSize[core];
            
            // Initialize frontier with core's neighbors
            foreach (var nb in regionNeighbors[core]) {
                inFrontier[nb] = true;
                frontier.Add(nb);
            }
            
            while (landCells < targetCells && frontier.Count > 0) {
                // Pick random frontier region
                int idx = random.Next(0, frontier.Count);
                int r = frontier[idx];
                frontier[idx] = frontier[frontier.Count - 1];
                frontier.RemoveAt(frontier.Count - 1);
                inFrontier[r] = false;
                
                if (isLandRegion[r]) continue;
                
                // Annex it
                isLandRegion[r] = true;
                landCells += regionSize[r];
                
                // Add its neighbors to frontier
                foreach (var nb in regionNeighbors[r]) {
                    if (!isLandRegion[nb] && !inFrontier[nb]) {
                        inFrontier[nb] = true;
                        frontier.Add(nb);
                    }
                }
            }
            
            return isLandRegion;
        }
        
        #endregion
        
        #region 4. CA Smoothing
        
        /// <summary>
        /// CA smoothing: fill pinholes, remove toothy edges.
        /// Only operates on coastal cells for performance.
        /// 
        /// Rules (hex grid, 0-6 neighbors):
        /// - Land with ≤1 land neighbors → become water (removes spikes)
        /// - Water with ≥4 land neighbors → become land (fills bays/holes)
        /// </summary>
        static void SmoothCoastCA(Dual dual, bool[] land, int iterations) {
            int n = land.Length;
            var tmp = new bool[n];
            
            for (int it = 0; it < iterations; it++) {
                Array.Copy(land, tmp, n);
                
                for (int i = 0; i < n; i++) {
                    bool isCoastal = dual.Neighbourhood[i].Any(neighbour => land[i] != land[neighbour]); // Check if a cell is on the coastline (has neighbors of different type)
                    if (!isCoastal) continue;
                    
                    int landNeighbours = dual.Neighbourhood[i].Count(neighbour => land[neighbour]);
                    if (land[i]) {
                        if (landNeighbours <= 1) tmp[i] = false;
                    } else {
                        if (landNeighbours >= 4) tmp[i] = true;
                    }
                }
                
                Array.Copy(tmp, land, n);
            }
        }
        
        #endregion
        
        #region 5. DLA Accretion
        
        /// <summary>
        /// Compute BFS distance from land for each cell (up to maxDist).
        /// </summary>
        static int[] DistanceToLand(Dual dual, bool[] land, int maxDist) {
            int n = land.Length;
            var dist = new int[n];
            for (int i = 0; i < n; i++) dist[i] = int.MaxValue;
            
            var q = new Queue<int>(n / 8);
            for (int i = 0; i < n; i++) {
                if (land[i]) {
                    dist[i] = 0;
                    q.Enqueue(i);
                }
            }
            
            while (q.Count > 0) {
                int a = q.Dequeue();
                int da = dist[a];
                if (da >= maxDist) continue;
                
                var nb = dual.Neighbourhood[a];
                for (int k = 0; k < nb.Length; k++) {
                    int b = nb[k];
                    if (dist[b] > da + 1) {
                        dist[b] = da + 1;
                        q.Enqueue(b);
                    }
                }
            }
            
            return dist;
        }
        
        /// <summary>
        /// DLA-style coastline roughening.
        /// Walkers start in ocean band, random walk, and accrete when adjacent to land.
        /// Creates natural-looking peninsulas and ragged edges.
        /// 
        /// Note: Walker count is scaled proportionally to cell count to prevent land ratio
        /// from shooting up at low resolutions. Reference: ~10,000 cells (roughly resolution 5).
        /// </summary>
        static void CoastAccretionDLA(
            Dual dual,
            bool[] land,
            uint randomSeed,
            int walkers,
            int maxStepsPerWalker,
            int bandRadius,
            float stickProbability
        ) {
            var random = new System.Random((int)randomSeed);
            
            int n = land.Length;
            
            // Scale walker count proportionally to cell count to prevent aggressive land ratio
            // changes at low resolutions. Reference: ~10,000 cells (roughly resolution 5).
            const int referenceCellCount = 10000;
            int scaledWalkers = (int)math.max(1, (long)walkers * n / referenceCellCount);
            var dist = DistanceToLand(dual, land, bandRadius);
            
            // Collect start candidates: ocean cells with dist in [2..bandRadius]
            var starts = new List<int>(n / 4);
            for (int i = 0; i < n; i++)
                if (!land[i] && dist[i] >= 2 && dist[i] <= bandRadius)
                    starts.Add(i);
            
            if (starts.Count == 0) return;
            
            for (int w = 0; w < scaledWalkers; w++) {
                int cur = starts[random.Next(0, starts.Count)];
                
                for (int step = 0; step < maxStepsPerWalker; step++) {
                    // Check if adjacent to land
                    bool adjacentLand = false;
                    var nb = dual.Neighbourhood[cur];
                    for (int k = 0; k < nb.Length; k++)
                        if (land[nb[k]]) { adjacentLand = true; break; }
                    
                    // Maybe stick (turn into land)
                    if (adjacentLand && random.NextDouble() < stickProbability) {
                        land[cur] = true;
                        break;
                    }
                    
                    // Random walk, stay in ocean band
                    int nxt = nb[random.Next(0, nb.Length)];
                    if (!land[nxt] && dist[nxt] >= 1 && dist[nxt] <= bandRadius)
                        cur = nxt;
                }
            }
        }
        
        #endregion
        
        #region 5b. Fractal Coast Erosion
        
        /// <summary>
        /// Uses 3D noise to erode/accrete coastal cells, creating natural fractal coastlines.
        /// Cells with noise below threshold get eroded, above threshold get accreted.
        /// </summary>
        static void FractalCoastErosion(Dual dual, bool[] land, float frequency, float threshold, uint randomSeed) {
            int n = land.Length;
            
            // Find all coastal cells
            var coastalLand = new List<int>();
            var coastalOcean = new List<int>();
            
            for (int i = 0; i < n; i++) {
                bool hasLandNeighbor = dual.Neighbourhood[i].Any(nb => land[nb]);
                bool hasOceanNeighbor = dual.Neighbourhood[i].Any(nb => !land[nb]);
                
                if (land[i] && hasOceanNeighbor) coastalLand.Add(i);
                else if (!land[i] && hasLandNeighbor) coastalOcean.Add(i);
            }
            
            // Seed offset for noise variation
            float seedOffset = randomSeed * 0.001f;
            
            // Erode land cells where noise is low
            foreach (int i in coastalLand) {
                float3 p = new float3(
                    (float)dual.Cells[i].Centre.x,
                    (float)dual.Cells[i].Centre.y,
                    (float)dual.Cells[i].Centre.z
                ) * frequency + seedOffset;
                
                float noiseVal = (noise.snoise(p) + 1f) * 0.5f; // Normalize to 0-1
                if (noiseVal < threshold) land[i] = false;
            }
            
            // Accrete ocean cells where noise is high
            foreach (int i in coastalOcean) {
                float3 p = new float3(
                    (float)dual.Cells[i].Centre.x,
                    (float)dual.Cells[i].Centre.y,
                    (float)dual.Cells[i].Centre.z
                ) * frequency + seedOffset;
                
                float noiseVal = (noise.snoise(p) + 1f) * 0.5f;
                if (noiseVal > (1f - threshold)) land[i] = true;
            }
        }
        
        #endregion
        
        #region 6. Cleanup
        
        /// <summary>
        /// Keep only the largest connected land component.
        /// Removes any tiny detached islands created by CA/DLA.
        /// </summary>
        static void KeepLargestLandComponent(Dual dual, bool[] land) {
            int n = land.Length;
            var visited = new bool[n];
            var bestComponent = new List<int>();
            var q = new Queue<int>();
            
            for (int i = 0; i < n; i++) {
                if (!land[i] || visited[i]) continue;
                
                var comp = new List<int>(256);
                visited[i] = true;
                q.Enqueue(i);
                
                while (q.Count > 0) {
                    int a = q.Dequeue();
                    comp.Add(a);
                    
                    var nb = dual.Neighbourhood[a];
                    for (int k = 0; k < nb.Length; k++) {
                        int b = nb[k];
                        if (land[b] && !visited[b]) {
                            visited[b] = true;
                            q.Enqueue(b);
                        }
                    }
                }
                
                if (comp.Count > bestComponent.Count)
                    bestComponent = comp;
            }
            
            // Clear all, re-add best
            Array.Fill(land, false);
            for (int i = 0; i < bestComponent.Count; i++) land[bestComponent[i]] = true;
        }
        
        /// <summary>
        /// Fills inland seas (lakes) smaller than the given area threshold.
        /// Preserves the largest ocean component (Main Ocean).
        /// </summary>
        static void FillSmallInnerSeas(Dual dual, bool[] land, float minAreaKm2, float planetRadiusKm) {
            int n = land.Length;
            double sphereArea = 4.0 * System.Math.PI * planetRadiusKm * planetRadiusKm;
            double avgCellArea = sphereArea / n;
            double minCells = minAreaKm2 / avgCellArea;
            
            if (minCells <= 0.5) return; // Threshold too small to affect any single cell
            
            // Identify water components (land[i] == false)
            var visited = new bool[n];
            var components = new List<List<int>>();
            
            for (int i = 0; i < n; i++) {
                if (!land[i] && !visited[i]) {
                    var comp = new List<int>(64);
                    var q = new Queue<int>();
                    q.Enqueue(i);
                    visited[i] = true;
                    comp.Add(i);
                    
                    while (q.Count > 0) {
                        int cur = q.Dequeue();
                        var nb = dual.Neighbourhood[cur];
                        for (int k = 0; k < nb.Length; k++) {
                            int next = nb[k];
                            // Visit unvisited water cells
                            if (!land[next] && !visited[next]) {
                                visited[next] = true;
                                comp.Add(next);
                                q.Enqueue(next);
                            }
                        }
                    }
                    components.Add(comp);
                }
            }
            
            if (components.Count <= 1) return; // Only one ocean or no water, nothing to fill
            
            // Identify main ocean (largest component)
            int mainOceanIdx = 0;
            int maxSize = components[0].Count;
            for (int k = 1; k < components.Count; k++) {
                if (components[k].Count > maxSize) {
                    maxSize = components[k].Count;
                    mainOceanIdx = k;
                }
            }
            
            // Fill others if smaller than threshold
            for (int k = 0; k < components.Count; k++) {
                if (k == mainOceanIdx) continue; // Skip main ocean
                
                if (components[k].Count < minCells) {
                    // Turn lake into land
                    foreach (int cell in components[k]) {
                        land[cell] = true;
                    }
                }
            }
        }
        
        #endregion
        
        #region 7. Quota Correction
        
        /// <summary>
        /// Adjusts land mask to match target land fraction by eroding or accreting coastal cells.
        /// </summary>
        static void AdjustLandToQuota(Dual dual, bool[] land, float targetFraction) {
            int n = land.Length;
            int targetCount = (int)math.round(n * math.clamp(targetFraction, 0.01f, 0.99f));
            int currentCount = land.Count(x => x);
            
            // Nothing to do if we're already at target
            if (currentCount == targetCount) return;
            
            // Build list of coastal cells (land cells with at least one ocean neighbor)
            var coastalLand = new List<int>();
            var coastalOcean = new List<int>();
            
            for (int i = 0; i < n; i++) {
                bool hasLandNeighbor = false;
                bool hasOceanNeighbor = false;
                
                foreach (int nb in dual.Neighbourhood[i]) {
                    if (land[nb]) hasLandNeighbor = true;
                    else hasOceanNeighbor = true;
                }
                
                if (land[i] && hasOceanNeighbor) coastalLand.Add(i);
                else if (!land[i] && hasLandNeighbor) coastalOcean.Add(i);
            }
            
            if (currentCount > targetCount) {
                // Too much land - erode coastal cells
                int toRemove = currentCount - targetCount;
                
                // Sort by number of land neighbors (ascending) - remove cells with fewer land neighbors first
                coastalLand.Sort((a, b) => {
                    int countA = dual.Neighbourhood[a].Count(nb => land[nb]);
                    int countB = dual.Neighbourhood[b].Count(nb => land[nb]);
                    return countA.CompareTo(countB);
                });
                
                for (int i = 0; i < math.min(toRemove, coastalLand.Count); i++) {
                    land[coastalLand[i]] = false;
                }
            } else {
                // Too little land - accrete coastal ocean cells
                int toAdd = targetCount - currentCount;
                
                // Sort by number of land neighbors (descending) - add cells with more land neighbors first
                coastalOcean.Sort((a, b) => {
                    int countA = dual.Neighbourhood[a].Count(nb => land[nb]);
                    int countB = dual.Neighbourhood[b].Count(nb => land[nb]);
                    return countB.CompareTo(countA);
                });
                
                for (int i = 0; i < math.min(toAdd, coastalOcean.Count); i++) {
                    land[coastalOcean[i]] = true;
                }
            }
        }
        
        #endregion
        
        #region 8. Craton Generation
        
        /// <summary>
        /// Generate cratons within the landmass. Seeds are placed randomly in the interior
        /// (avoiding coastal margin) and grown via flood-fill until coverage target is met.
        /// </summary>
        static void GenerateCratons(
            Dual dual, 
            bool[] land, 
            int[] cratonId,  // output: 0 = not craton, >0 = craton seed id (1-indexed)
            ref Color[] debugColors,
            SupercontinentConfig config,
            float planetRadiusKm
        ) {
            int n = land.Length;
            var random = new System.Random((int)(config.Seed ^ 0xC8A70001));
            
            // Count land cells
            int landCount = 0;
            for (int i = 0; i < n; i++) if (land[i]) landCount++;
            if (landCount == 0) return;
            
            // Convert km to cell hops
            double avgCellEdgeKm = EstimateCellEdgeKm(n, planetRadiusKm);
            int marginHops = (int)System.Math.Ceiling(config.CratonCoastMarginKm / avgCellEdgeKm);
            
            // 1) Compute BFS distance from coast
            int[] distFromCoast = ComputeDistanceFromCoast(dual, land);
            
            // 2) Collect candidate cells for seeding
            var candidates = CollectCratonCandidates(land, distFromCoast, marginHops);
            
            // Debug: color ocean, land, margin, and candidates
            PopulateDebugColors_CratonCandidates(ref debugColors, land, distFromCoast, marginHops, candidates);
            
            if (candidates.Count == 0) return;
            
            // 3) Pick craton seeds with jittered farthest-point sampling
            // var seeds = PickCratonSeeds_Random(candidates, config.CratonCount, random);
            var seeds = PickCratonSeeds_FarthestPointSampling(dual, candidates, config.CratonCount, random, config.CratonSeedJitter);
            
            // 4) Initialize cratonId for seeds
            for (int s = 0; s < seeds.Count; s++) cratonId[seeds[s]] = s + 1; // 1-indexed
            
            // 5) Grow cratons via flood-fill until coverage target is met
            GrowCratons(dual, land, cratonId, distFromCoast, seeds, landCount, config.CratonCoverageTarget, marginHops, config.CratonSizeVariance, random);
            
            // 6) Smooth cratons: fill holes and smooth edges
            if (config.CratonSmoothIterations > 0) {
                SmoothCratons(dual, land, cratonId, distFromCoast, marginHops, config.CratonSmoothIterations);
            }
            
            // Debug: color grown cratons (seeds get darker shade)
            PopulateDebugColors_GrownCratons(ref debugColors, cratonId, seeds);
        }
        
        /// <summary>
        /// Smooths craton boundaries and fills holes inside cratons.
        /// Uses majority voting: if a land cell has majority neighbors of a craton, it becomes that craton.
        /// Also fills any holes (non-craton cells completely surrounded by craton cells).
        /// </summary>
        static void SmoothCratons(Dual dual, bool[] land, int[] cratonId, int[] distFromCoast, int marginHops, int iterations) {
            int n = land.Length;
            var tempId = new int[n];
            
            for (int iter = 0; iter < iterations; iter++) {
                // Copy current state
                Array.Copy(cratonId, tempId, n);
                
                for (int i = 0; i < n; i++) {
                    if (!land[i]) continue; // Skip non-land
                    if (distFromCoast[i] <= marginHops) continue; // Skip margin cells
                    
                    var nb = dual.Neighbourhood[i];
                    
                    // Count craton neighbors
                    var counts = new Dictionary<int, int>();
                    int cratonNeighbors = 0;
                    
                    for (int k = 0; k < nb.Length; k++) {
                        int nId = tempId[nb[k]];
                        if (nId > 0) {
                            cratonNeighbors++;
                            if (!counts.ContainsKey(nId)) counts[nId] = 0;
                            counts[nId]++;
                        }
                    }
                    
                    // If cell is not craton but majority neighbors are same craton, claim it
                    if (cratonId[i] == 0 && cratonNeighbors > nb.Length / 2) {
                        int bestId = 0;
                        int bestCount = 0;
                        foreach (var kv in counts) {
                            if (kv.Value > bestCount) {
                                bestCount = kv.Value;
                                bestId = kv.Key;
                            }
                        }
                        if (bestCount > nb.Length / 2) {
                            cratonId[i] = bestId;
                        }
                    }
                    
                    // Fill holes: if surrounded by craton cells (all neighbors are craton), take majority
                    if (cratonId[i] == 0 && cratonNeighbors == nb.Length) {
                        int bestId = 0;
                        int bestCount = 0;
                        foreach (var kv in counts) {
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
        
        /// <summary>
        /// Estimates the average cell edge length in km for a hex sphere.
        /// </summary>
        static double EstimateCellEdgeKm(int cellCount, float planetRadiusKm) {
            // Surface area of sphere = 4πR², divided by cell count gives avg cell area
            // For hex cells, edge ~ sqrt(area * 2 / (3 * sqrt(3))) ≈ sqrt(area) * 0.62
            double sphereAreaKm2 = 4.0 * System.Math.PI * planetRadiusKm * planetRadiusKm;
            double avgCellAreaKm2 = sphereAreaKm2 / cellCount;
            return System.Math.Sqrt(avgCellAreaKm2) * 0.62;
        }
        
        /// <summary>
        /// Computes BFS distance from coast for all cells. Coast = ocean cells adjacent to land.
        /// Ocean cells get distance 0, land cells get distance based on hops from coast.
        /// </summary>
        static int[] ComputeDistanceFromCoast(Dual dual, bool[] land) {
            int n = land.Length;
            int[] dist = new int[n];
            for (int i = 0; i < n; i++) dist[i] = land[i] ? int.MaxValue : 0;
            
            var q = new Queue<int>(n / 4);
            
            // Initialize with ocean cells adjacent to land (coastal ocean)
            for (int i = 0; i < n; i++) {
                if (!land[i]) {
                    var nb = dual.Neighbourhood[i];
                    for (int k = 0; k < nb.Length; k++) {
                        if (land[nb[k]]) {
                            dist[i] = 0;
                            q.Enqueue(i);
                            break;
                        }
                    }
                }
            }
            
            // BFS to propagate distance into land
            while (q.Count > 0) {
                int a = q.Dequeue();
                int da = dist[a];
                var nb = dual.Neighbourhood[a];
                for (int k = 0; k < nb.Length; k++) {
                    int b = nb[k];
                    if (dist[b] > da + 1) {
                        dist[b] = da + 1;
                        q.Enqueue(b);
                    }
                }
            }
            
            return dist;
        }
        
        /// <summary>
        /// Collects candidate cells for craton seeding (land cells beyond margin from coast).
        /// Falls back to all land cells if none are beyond the margin.
        /// </summary>
        static List<int> CollectCratonCandidates(bool[] land, int[] distFromCoast, int marginHops) {
            int n = land.Length;
            var candidates = new List<int>(n / 4);
            
            for (int i = 0; i < n; i++) {
                if (land[i] && distFromCoast[i] > marginHops) candidates.Add(i);
            }
            
            // No cells beyond margin, fall back to all land cells
            if (candidates.Count == 0) {
                for (int i = 0; i < n; i++) if (land[i]) candidates.Add(i);
            }
            
            return candidates;
        }
        
        /// <summary>
        /// Picks craton seed cells randomly from candidates.
        /// </summary>
        static List<int> PickCratonSeeds_Random(List<int> candidates, int seedCount, System.Random random) {
            seedCount = math.min(seedCount, candidates.Count);
            var seeds = new List<int>(seedCount);
            var available = new List<int>(candidates);
            
            for (int s = 0; s < seedCount && available.Count > 0; s++) {
                int idx = random.Next(0, available.Count);
                seeds.Add(available[idx]);
                available.RemoveAt(idx);
            }
            
            return seeds;
        }
        
        /// <summary>
        /// Picks craton seed cells using farthest point sampling from candidates.
        /// Each subsequent seed is chosen from top candidates by distance, with jitter for irregularity.
        /// </summary>
        /// <param name="jitter">0 = exact farthest point, 1 = fully random from top candidates. Default 0.3.</param>
        static List<int> PickCratonSeeds_FarthestPointSampling(Dual dual, List<int> candidates, int seedCount, System.Random random, float jitter = 0.3f) {
            seedCount = math.min(seedCount, candidates.Count);
            var seeds = new List<int>(seedCount);
            
            // Track each candidate's distance to closest seed
            var distToSeed = new double[candidates.Count];
            for (int i = 0; i < candidates.Count; i++) distToSeed[i] = double.MaxValue;
            
            // Start with random candidate
            int firstIdx = random.Next(0, candidates.Count);
            seeds.Add(candidates[firstIdx]);
            
            // Update distances from first seed
            var firstDir = dual.Cells[candidates[firstIdx]].Centre;
            for (int i = 0; i < candidates.Count; i++) {
                distToSeed[i] = 1.0 - Double3.Dot(dual.Cells[candidates[i]].Centre, firstDir);
            }
            distToSeed[firstIdx] = -1; // Mark as used
            
            // Farthest-point sampling with jitter for remaining seeds
            for (int s = 1; s < seedCount; s++) {
                // Collect unused candidates
                var available = new List<int>();
                for (int i = 0; i < candidates.Count; i++) {
                    if (distToSeed[i] >= 0) available.Add(i);
                }
                
                if (available.Count == 0) break;
                
                int chosenIdx;
                
                if (jitter >= 0.99f) {
                    // Full jitter = pure random selection
                    chosenIdx = available[random.Next(0, available.Count)];
                } else {
                    // Find max distance for normalization
                    double maxDist = 0;
                    for (int i = 0; i < available.Count; i++) {
                        if (distToSeed[available[i]] > maxDist) maxDist = distToSeed[available[i]];
                    }
                    
                    if (maxDist <= 0) break;
                    
                    // Build weighted selection: weight = dist^(1/(jitter+0.01))
                    // Higher jitter = flatter weights = more random
                    // Lower jitter = steeper weights = prefer farthest
                    double exponent = 1.0 / (jitter + 0.01);
                    var weights = new double[available.Count];
                    double totalWeight = 0;
                    
                    for (int i = 0; i < available.Count; i++) {
                        double normalizedDist = distToSeed[available[i]] / maxDist;
                        weights[i] = System.Math.Pow(normalizedDist, exponent);
                        totalWeight += weights[i];
                    }
                    
                    // Weighted random selection
                    double r = random.NextDouble() * totalWeight;
                    double cumulative = 0;
                    chosenIdx = available[available.Count - 1]; // fallback
                    for (int i = 0; i < available.Count; i++) {
                        cumulative += weights[i];
                        if (r < cumulative) {
                            chosenIdx = available[i];
                            break;
                        }
                    }
                }
                
                seeds.Add(candidates[chosenIdx]);
                distToSeed[chosenIdx] = -1; // Mark as used
                
                // Update distances
                var seedDir = dual.Cells[candidates[chosenIdx]].Centre;
                for (int i = 0; i < candidates.Count; i++) {
                    if (distToSeed[i] < 0) continue; // Already used
                    double d = 1.0 - Double3.Dot(dual.Cells[candidates[i]].Centre, seedDir);
                    if (d < distToSeed[i]) distToSeed[i] = d;
                }
            }
            
            return seeds;
        }
        
        /// <summary>
        /// Grows cratons from seeds by randomly selecting a craton each step and growing it by one cell.
        /// Each craton maintains its own frontier of valid neighbors.
        /// Size variance creates disparity by assigning random growth "vigor" to each craton.
        /// </summary>
        static void GrowCratons(
            Dual dual,
            bool[] land,
            int[] cratonId,
            int[] distFromCoast,
            List<int> seeds,
            int landCount,
            float coverageTarget,
            int marginHops,
            float sizeVariance,
            System.Random random
        ) {
            int targetCratonCells = (int)math.round(landCount * math.clamp(coverageTarget, 0.05f, 0.95f));
            int cratonCells = seeds.Count;
            int cratonCount = seeds.Count;
            
            // Per-craton frontiers: list of valid neighbor cells for each craton
            var frontiers = new List<List<int>>(cratonCount);
            for (int c = 0; c < cratonCount; c++) frontiers.Add(new List<int>());
            
            // Per-craton vigor: random growth rate multiplier for size variance
            // Uses exponential distribution for aggressive disparity at high variance
            var vigor = new double[cratonCount];
            double totalVigor = 0;
            for (int c = 0; c < cratonCount; c++) {
                // Exponential vigor: exp(variance * 6 * (random - 0.5))
                // At variance=1: ratio of max to min vigor is ~400x
                double r = random.NextDouble();
                vigor[c] = System.Math.Exp(sizeVariance * 6.0 * (r - 0.5));
                totalVigor += vigor[c];
            }
            
            // Initialize frontiers with neighbors of seeds
            for (int s = 0; s < seeds.Count; s++) {
                int seedCell = seeds[s];
                var nb = dual.Neighbourhood[seedCell];
                for (int k = 0; k < nb.Length; k++) {
                    int neighbor = nb[k];
                    if (land[neighbor] && cratonId[neighbor] == 0 && distFromCoast[neighbor] > marginHops) {
                        frontiers[s].Add(neighbor);
                    }
                }
            }
            
            // Count active cratons and compute active vigor sum
            double ActiveVigorSum() {
                double sum = 0;
                for (int c = 0; c < cratonCount; c++) {
                    if (frontiers[c].Count > 0) sum += vigor[c];
                }
                return sum;
            }
            
            // Grow until target reached or all frontiers empty
            while (cratonCells < targetCratonCells) {
                double activeVigor = ActiveVigorSum();
                if (activeVigor <= 0) break;
                
                // Weighted random selection: pick craton proportional to vigor
                double r = random.NextDouble() * activeVigor;
                double cumulative = 0;
                int cIdx = 0;
                for (int c = 0; c < cratonCount; c++) {
                    if (frontiers[c].Count == 0) continue;
                    cumulative += vigor[c];
                    if (r < cumulative) {
                        cIdx = c;
                        break;
                    }
                    cIdx = c; // Fallback to last active
                }
                
                var frontier = frontiers[cIdx];
                
                // Skip if this craton has no valid neighbors (shouldn't happen due to active check)
                if (frontier.Count == 0) continue;
                
                // Pick a random cell from this craton's frontier
                int fIdx = random.Next(0, frontier.Count);
                int cell = frontier[fIdx];
                frontier.RemoveAt(fIdx);
                
                // Validate cell is still claimable
                if (cratonId[cell] != 0) continue; // Already claimed by another craton
                if (!land[cell]) continue; // Not land
                if (distFromCoast[cell] <= marginHops) continue; // Too close to coast
                
                // Claim cell
                int cId = cIdx + 1; // 1-indexed craton id
                cratonId[cell] = cId;
                cratonCells++;
                
                // Add valid neighbors to this craton's frontier
                var nb = dual.Neighbourhood[cell];
                for (int k = 0; k < nb.Length; k++) {
                    int neighbor = nb[k];
                    if (land[neighbor] && cratonId[neighbor] == 0 && distFromCoast[neighbor] > marginHops) {
                        frontier.Add(neighbor);
                    }
                }
            }
        }
        
        #endregion
        
        #region Debug
        
        /// <summary>
        /// Colors cells to visualize craton candidate selection:
        /// - Ocean: light gray
        /// - Land (valid candidates): light tan
        /// - Margin (land too close to coast): light yellow
        /// </summary>
        static void PopulateDebugColors_CratonCandidates(
            ref Color[] debugColors, 
            bool[] land, 
            int[] distFromCoast, 
            int marginHops,
            List<int> candidates
        ) {
            var oceanColor = new Color(0.7f, 0.7f, 0.75f);    // Light gray-blue for ocean
            var marginColor = new Color(1f, 1f, 0.6f);        // Light yellow for margin
            var landColor = new Color(0.85f, 0.75f, 0.55f);   // Light tan for valid land
            
            // Build candidate set for fast lookup
            var candidateSet = new HashSet<int>(candidates);
            
            for (int i = 0; i < debugColors.Length; i++) {
                if (!land[i]) {
                    debugColors[i] = oceanColor;
                } else if (distFromCoast[i] <= marginHops) {
                    debugColors[i] = marginColor;
                } else {
                    debugColors[i] = landColor;
                }
            }
        }
        
        /// <summary>
        /// Colors craton seed cells with unique hues on top of existing colors.
        /// </summary>
        static void PopulateDebugColors_CratonSeeds(ref Color[] debugColors, List<int> seeds) {
            for (int s = 0; s < seeds.Count; s++) {
                float hue = (float)s / seeds.Count;
                debugColors[seeds[s]] = Color.HSVToRGB(hue, 0.9f, 0.9f);
            }
        }
        
        /// <summary>
        /// Colors grown cratons with unique hues per craton.
        /// Seeds get a darker shade, grown cells get a brighter shade.
        /// </summary>
        static void PopulateDebugColors_GrownCratons(ref Color[] debugColors, int[] cratonId, List<int> seeds) {
            int cratonCount = seeds.Count;
            var seedSet = new HashSet<int>(seeds);
            
            for (int i = 0; i < cratonId.Length; i++) {
                int cId = cratonId[i];
                if (cId <= 0) continue; // Not a craton cell
                
                float hue = (float)(cId - 1) / cratonCount;
                bool isSeed = seedSet.Contains(i);
                
                // Seeds: darker (value=0.5), grown cells: bright (value=0.95)
                float value = isSeed ? 0.5f : 0.95f;
                debugColors[i] = Color.HSVToRGB(hue, 0.8f, value);
            }
        }

        /// <summary>
        /// Colors seed cells with unique hues, all other cells dark gray.
        /// </summary>
        private static void PopulateDebugColors_Seeds(ref Color[] debugColors, int[] seeds) {
            // Initialize all cells to dark gray
            var darkGray = new Color(0.15f, 0.15f, 0.15f);
            for (int i = 0; i < debugColors.Length; i++) 
                debugColors[i] = darkGray;
            
            // Color each seed with a unique hue
            for (int s = 0; s < seeds.Length; s++) {
                float hue = (float)s / seeds.Length;
                debugColors[seeds[s]] = Color.HSVToRGB(hue, 0.9f, 1f);
            }
        }
        /// <summary>
        /// Colors all cells by their region with unique hues. Seeds are shown with a darker shade.
        /// </summary>
        private static void PopulateDebugColors_Regions(ref Color[] debugColors, int[] seeds, int[] regionOfCell) {
            int regionCount = seeds.Length;
            
            // Create a set of seed indices for quick lookup
            var seedSet = new HashSet<int>(seeds);
            
            // Color each cell by its region
            for (int i = 0; i < regionOfCell.Length; i++) {
                int region = regionOfCell[i];
                float hue = (float)region / regionCount;

                if (region == 0) {
                    debugColors[i] = seedSet.Contains(i) ? Color.black : Color.white;
                    continue;
                }
                
                // Seeds get darker shade (value = 0.5), regular cells are bright (value = 1.0)
                float value = seedSet.Contains(i) ? 0.5f : 1f;
                debugColors[i] = Color.HSVToRGB(hue, 0.8f, value);
            }
        }
        
        #endregion
    }
}
