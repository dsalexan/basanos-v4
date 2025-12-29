using System;
using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Tectonics;
using Basanos.Topology.DualSubdividedIcosahedron;
using Unity.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Generates a supercontinent world using a multi-phase approach:
    /// 1. Generate cratons with proper count from TectonicReference
    /// 2. Grow continental halos around cratons  
    /// 3. Check connectivity and relocate disconnected masses to form supercontinent
    /// 4. Populate MaterialData with randomized values within TectonicReference ranges
    /// </summary>
    public static class SupercontinentGenerator {
        
        #region Public API
        
        /// <summary>
        /// Generates a supercontinent world.
        /// </summary>
        public static void Generate(Dual dual, PlanetDataStore dataStore, float oceanicRatio, int seed) {
            var rng = new System.Random(seed);
            int cellCount = dual.Cells.Length;
            
            // Initialize data store if needed
            int resolution = (int)Math.Round(Math.Log(cellCount / 10.0) / Math.Log(4));
            if (!dataStore.HasData || dataStore.CellCount != cellCount) {
                dataStore.Initialize(resolution);
            }
            
            // ==== PHASE 1: Generate CrustType map ====
            var crustTypes = new CrustType[cellCount];
            for (int i = 0; i < cellCount; i++) {
                crustTypes[i] = CrustType.Oceanic;
            }
            
            // Calculate target counts
            int targetContinentalCells = (int)(cellCount * (1f - oceanicRatio));
            float cratonFraction = TectonicReference.CratonContinentalCoveragePercent / 100f;
            int targetCratonCells = (int)(targetContinentalCells * cratonFraction);
            int targetHaloCells = targetContinentalCells - targetCratonCells;
            
            // Craton count from TectonicReference, scaled by resolution
            int baseCratonCount = rng.Next(
                TectonicReference.MajorCratonCount.Min,
                TectonicReference.MajorCratonCount.Max + 1);
            float resolutionScale = Math.Max(0.1f, Math.Min(1f, cellCount / 40000f));
            int cratonCount = Math.Max(3, (int)(baseCratonCount * resolutionScale));
            
            // Step 1: Pick craton seeds (randomly distributed)
            var cratonSeeds = PickDistributedSeeds(dual, cratonCount, rng);
            
            // Step 2: Grow cratons
            var allCratonCells = new HashSet<int>();
            int cellsPerCraton = Math.Max(1, targetCratonCells / cratonCount);
            
            foreach (int seedCell in cratonSeeds) {
                int targetSize = cellsPerCraton + rng.Next(-cellsPerCraton / 3, cellsPerCraton / 3 + 1);
                targetSize = Math.Max(1, targetSize);
                
                var cratonCells = GrowRegion(dual, seedCell, targetSize, 0.4f, rng, allCratonCells);
                allCratonCells.UnionWith(cratonCells);
            }
            
            foreach (int cellId in allCratonCells) {
                crustTypes[cellId] = CrustType.Craton;
            }
            
            // Step 3: Grow continental halos around cratons
            var allContinentalCells = new HashSet<int>(allCratonCells);
            var haloCells = GrowHalo(dual, allCratonCells, targetHaloCells, 0.5f, rng);
            
            foreach (int cellId in haloCells) {
                if (!allCratonCells.Contains(cellId)) {
                    crustTypes[cellId] = CrustType.Continental;
                    allContinentalCells.Add(cellId);
                }
            }
            
            // ==== PHASE 2: Check connectivity and relocate ====
            var components = FindConnectedComponents(dual, allContinentalCells);
            
            if (components.Count > 1) {
                Debug.Log($"SupercontinentGenerator: Found {components.Count} disconnected landmasses, relocating to form supercontinent...");
                
                // Sort by size, largest first
                components.Sort((a, b) => b.Count.CompareTo(a.Count));
                var mainLandmass = components[0];
                
                // Relocate smaller components to merge with main landmass
                for (int c = 1; c < components.Count; c++) {
                    RelocateComponentToMain(dual, crustTypes, components[c], mainLandmass, allCratonCells, rng);
                    mainLandmass.UnionWith(components[c]); // Track merged cells for next iteration
                }
            }
            
            // ==== PHASE 3: Generate full MaterialData based on CrustType ====
            // Recalculate continental cells after relocation
            allCratonCells.Clear();
            allContinentalCells.Clear();
            for (int i = 0; i < cellCount; i++) {
                if (crustTypes[i] == CrustType.Craton) allCratonCells.Add(i);
                if (crustTypes[i] != CrustType.Oceanic) allContinentalCells.Add(i);
            }
            
            var cellData = new MaterialData[cellCount];
            for (int i = 0; i < cellCount; i++) {
                switch (crustTypes[i]) {
                    case CrustType.Craton:
                        cellData[i] = CreateRandomizedMaterialData(CrustType.Craton, rng);
                        break;
                    case CrustType.Continental:
                        // Calculate gradient based on distance from craton
                        float dist = CalculateDistanceFromSet(dual, i, allCratonCells);
                        float t = Math.Clamp(dist / 10f, 0f, 1f);
                        cellData[i] = CreateGradientContinentalData(t, rng);
                        break;
                    default:
                        cellData[i] = CreateRandomizedMaterialData(CrustType.Oceanic, rng);
                        break;
                }
            }
            
            // Apply thickness modifiers
            for (int i = 0; i < cellCount; i++) {
                cellData[i].ApplyThicknessModifiers();
            }
            
            // Write to data store
            for (int i = 0; i < cellCount; i++) {
                dataStore.SetData(i, cellData[i]);
            }
            
            // Log statistics
            int oceanicCellCount = cellCount - allContinentalCells.Count;
            Debug.Log($"SupercontinentGenerator: {cratonCount} cratons ({allCratonCells.Count} cells), " +
                      $"{allContinentalCells.Count - allCratonCells.Count} continental, {oceanicCellCount} oceanic " +
                      $"(target: {oceanicRatio:P0}, actual: {(float)oceanicCellCount / cellCount:P0})");
        }
        
        #endregion
        
        #region Phase 2: Connectivity and Relocation
        
        /// <summary>
        /// Finds connected components of continental cells using BFS.
        /// </summary>
        private static List<HashSet<int>> FindConnectedComponents(Dual dual, HashSet<int> continentalCells) {
            var components = new List<HashSet<int>>();
            var visited = new HashSet<int>();
            
            foreach (int startCell in continentalCells) {
                if (visited.Contains(startCell)) continue;
                
                // BFS to find all connected continental cells
                var component = new HashSet<int>();
                var queue = new Queue<int>();
                queue.Enqueue(startCell);
                visited.Add(startCell);
                
                while (queue.Count > 0) {
                    int cell = queue.Dequeue();
                    component.Add(cell);
                    
                    foreach (int neighbor in dual.Neighbourhood[cell]) {
                        if (continentalCells.Contains(neighbor) && !visited.Contains(neighbor)) {
                            visited.Add(neighbor);
                            queue.Enqueue(neighbor);
                        }
                    }
                }
                
                components.Add(component);
            }
            
            return components;
        }
        
        /// <summary>
        /// Relocates a disconnected component to merge with the main landmass.
        /// Finds empty cells adjacent to main landmass and reassigns component cells there.
        /// </summary>
        private static void RelocateComponentToMain(
            Dual dual, CrustType[] crustTypes, HashSet<int> component, 
            HashSet<int> mainLandmass, HashSet<int> allCratonCells, System.Random rng) {
            
            // Find oceanic cells adjacent to main landmass (expansion frontier)
            var frontier = new List<int>();
            foreach (int cell in mainLandmass) {
                foreach (int neighbor in dual.Neighbourhood[cell]) {
                    if (crustTypes[neighbor] == CrustType.Oceanic) {
                        frontier.Add(neighbor);
                    }
                }
            }
            frontier = frontier.Distinct().ToList();
            
            if (frontier.Count == 0) return;
            
            // Separate component into cratons and continental
            var componentCratons = new List<int>();
            var componentContinental = new List<int>();
            foreach (int cell in component) {
                if (crustTypes[cell] == CrustType.Craton) {
                    componentCratons.Add(cell);
                } else {
                    componentContinental.Add(cell);
                }
            }
            
            // Clear original positions
            foreach (int cell in component) {
                crustTypes[cell] = CrustType.Oceanic;
                allCratonCells.Remove(cell);
            }
            
            // Place cratons first, growing from frontier
            var placed = new HashSet<int>();
            foreach (int cratonCell in componentCratons) {
                if (frontier.Count == 0) break;
                
                // Pick random frontier cell
                int idx = rng.Next(frontier.Count);
                int newCell = frontier[idx];
                frontier.RemoveAt(idx);
                
                crustTypes[newCell] = CrustType.Craton;
                allCratonCells.Add(newCell);
                placed.Add(newCell);
                mainLandmass.Add(newCell);
                
                // Add neighbors to frontier
                foreach (int neighbor in dual.Neighbourhood[newCell]) {
                    if (crustTypes[neighbor] == CrustType.Oceanic && !placed.Contains(neighbor)) {
                        frontier.Add(neighbor);
                    }
                }
            }
            
            // Place continental cells around the placed cratons
            foreach (int contCell in componentContinental) {
                if (frontier.Count == 0) break;
                
                int idx = rng.Next(frontier.Count);
                int newCell = frontier[idx];
                frontier.RemoveAt(idx);
                
                crustTypes[newCell] = CrustType.Continental;
                placed.Add(newCell);
                mainLandmass.Add(newCell);
                
                // Add neighbors to frontier
                foreach (int neighbor in dual.Neighbourhood[newCell]) {
                    if (crustTypes[neighbor] == CrustType.Oceanic && !placed.Contains(neighbor)) {
                        frontier.Add(neighbor);
                    }
                }
            }
        }
        
        #endregion
        
        #region Phase 1: Seed and Growth Utilities
        
        /// <summary>
        /// Picks randomly distributed seed cells across the sphere.
        /// </summary>
        private static List<int> PickDistributedSeeds(Dual dual, int count, System.Random rng) {
            var seeds = new List<int>();
            int cellCount = dual.Cells.Length;
            
            // First seed: random
            seeds.Add(rng.Next(cellCount));
            
            // Subsequent seeds: maximize minimum distance to existing seeds
            while (seeds.Count < count) {
                int bestCandidate = -1;
                float bestMinDist = -1f;
                
                // Sample some candidates
                int sampleCount = Math.Min(cellCount / 10 + 50, cellCount);
                for (int s = 0; s < sampleCount; s++) {
                    int candidate = rng.Next(cellCount);
                    if (seeds.Contains(candidate)) continue;
                    
                    float minDist = float.MaxValue;
                    foreach (int seed in seeds) {
                        var pos1 = dual.Cells[candidate].Centre;
                        var pos2 = dual.Cells[seed].Centre;
                        float d = (float)Math.Sqrt(
                            (pos1.x - pos2.x) * (pos1.x - pos2.x) +
                            (pos1.y - pos2.y) * (pos1.y - pos2.y) +
                            (pos1.z - pos2.z) * (pos1.z - pos2.z));
                        if (d < minDist) minDist = d;
                    }
                    
                    if (minDist > bestMinDist) {
                        bestMinDist = minDist;
                        bestCandidate = candidate;
                    }
                }
                
                if (bestCandidate >= 0) {
                    seeds.Add(bestCandidate);
                } else {
                    seeds.Add(rng.Next(cellCount));
                }
            }
            
            return seeds;
        }
        
        /// <summary>
        /// Grows a region from a seed cell using BFS with randomness.
        /// </summary>
        private static HashSet<int> GrowRegion(
            Dual dual, int seedCell, int targetSize, float randomness,
            System.Random rng, HashSet<int> exclude) {
            
            var result = new HashSet<int> { seedCell };
            if (targetSize <= 1) return result;
            
            var frontier = new List<int> { seedCell };
            
            while (result.Count < targetSize && frontier.Count > 0) {
                var candidates = new List<int>();
                foreach (int cell in frontier) {
                    foreach (int neighbor in dual.Neighbourhood[cell]) {
                        if (!result.Contains(neighbor) && !exclude.Contains(neighbor)) {
                            candidates.Add(neighbor);
                        }
                    }
                }
                
                if (candidates.Count == 0) break;
                candidates = candidates.Distinct().ToList();
                
                var nextFrontier = new List<int>();
                foreach (int candidate in candidates) {
                    if (result.Count >= targetSize) break;
                    
                    float threshold = 1f - randomness * 0.5f;
                    if (rng.NextDouble() < threshold) {
                        result.Add(candidate);
                        nextFrontier.Add(candidate);
                    }
                }
                
                if (nextFrontier.Count == 0 && candidates.Count > 0 && result.Count < targetSize) {
                    int forced = candidates[rng.Next(candidates.Count)];
                    result.Add(forced);
                    nextFrontier.Add(forced);
                }
                
                frontier = nextFrontier;
            }
            
            return result;
        }
        
        /// <summary>
        /// Grows a halo around a core set of cells.
        /// </summary>
        private static HashSet<int> GrowHalo(
            Dual dual, HashSet<int> core, int targetSize, float randomness, System.Random rng) {
            
            var result = new HashSet<int>(core);
            if (targetSize <= 0) return result;
            
            var frontier = new List<int>();
            foreach (int cell in core) {
                foreach (int neighbor in dual.Neighbourhood[cell]) {
                    if (!core.Contains(neighbor)) {
                        frontier.Add(cell);
                        break;
                    }
                }
            }
            
            int added = 0;
            while (added < targetSize && frontier.Count > 0) {
                var candidates = new List<int>();
                foreach (int cell in frontier) {
                    foreach (int neighbor in dual.Neighbourhood[cell]) {
                        if (!result.Contains(neighbor)) {
                            candidates.Add(neighbor);
                        }
                    }
                }
                
                if (candidates.Count == 0) break;
                candidates = candidates.Distinct().ToList();
                
                var nextFrontier = new List<int>();
                foreach (int candidate in candidates) {
                    if (added >= targetSize) break;
                    
                    float threshold = 1f - randomness * 0.5f;
                    if (rng.NextDouble() < threshold) {
                        result.Add(candidate);
                        nextFrontier.Add(candidate);
                        added++;
                    }
                }
                
                if (nextFrontier.Count == 0 && candidates.Count > 0 && added < targetSize) {
                    int forced = candidates[rng.Next(candidates.Count)];
                    result.Add(forced);
                    nextFrontier.Add(forced);
                    added++;
                }
                
                frontier = nextFrontier;
            }
            
            return result;
        }
        
        /// <summary>
        /// Calculates BFS distance from cell to nearest cell in target set.
        /// </summary>
        private static float CalculateDistanceFromSet(Dual dual, int cellId, HashSet<int> targetSet) {
            if (targetSet.Contains(cellId)) return 0;
            
            var visited = new HashSet<int> { cellId };
            var queue = new Queue<(int cell, int dist)>();
            queue.Enqueue((cellId, 0));
            
            while (queue.Count > 0) {
                var (current, dist) = queue.Dequeue();
                
                foreach (int neighbor in dual.Neighbourhood[current]) {
                    if (targetSet.Contains(neighbor)) return dist + 1;
                    
                    if (!visited.Contains(neighbor)) {
                        visited.Add(neighbor);
                        queue.Enqueue((neighbor, dist + 1));
                    }
                }
            }
            
            return float.MaxValue;
        }
        
        #endregion
        
        #region Phase 3: MaterialData Creation
        
        /// <summary>
        /// Creates MaterialData with randomized values within TectonicReference ranges.
        /// </summary>
        private static MaterialData CreateRandomizedMaterialData(CrustType crustType, System.Random rng) {
            return crustType switch {
                CrustType.Craton => new MaterialData {
                    CrustType = CrustType.Craton,
                    CrustThickness = TectonicReference.ShieldCrustThickness.Lerp((float)rng.NextDouble()),
                    RigidUpperMantleThickness = TectonicReference.CratonLithosphereThickness.Lerp((float)rng.NextDouble()) 
                                                - TectonicReference.ShieldCrustThickness.Mid,
                    OceanAge = -1,
                    Temperature = TectonicReference.CratonMohoTemperature.Lerp((float)rng.NextDouble()),
                    Hydration = TectonicReference.DryLithosphereHydration.Lerp((float)rng.NextDouble()),
                    // YSE inputs: cold craton + dry
                    GeothermalGradient = TectonicReference.GeothermalGradientCraton.Lerp((float)rng.NextDouble()),
                    PorePressureRatio = 0.2f + 0.2f * (float)rng.NextDouble(),
                    OpeningTensileStrength = TectonicReference.TensileStrengthLabIntact * (0.9f + 0.2f * (float)rng.NextDouble()),
                    Cohesion = TectonicReference.CohesionSimulation.Lerp(0.5f + 0.5f * (float)rng.NextDouble()),
                    FrictionCoefficient = TectonicReference.ByerleeFrictionCoefficient * (0.95f + 0.1f * (float)rng.NextDouble()),
                    SedimentThickness = 0f,
                    NormalStiffness = TectonicReference.StiffnessOrderOfMagnitude.Lerp(0.5f + 0.5f * (float)rng.NextDouble()),
                    TangentialStiffness = TectonicReference.StiffnessOrderOfMagnitude.Lerp(0.4f + 0.4f * (float)rng.NextDouble())
                },
                
                CrustType.Continental => new MaterialData {
                    CrustType = CrustType.Continental,
                    CrustThickness = TectonicReference.ContinentalCrustAverage.Lerp((float)rng.NextDouble()),
                    RigidUpperMantleThickness = TectonicReference.PhanerozoicLithosphereThickness.Lerp((float)rng.NextDouble())
                                                - TectonicReference.ContinentalCrustAverage.Mid,
                    OceanAge = -1,
                    Temperature = TectonicReference.ContinentalMohoTemperature.Lerp((float)rng.NextDouble()),
                    Hydration = TectonicReference.MORBSourceHydration.Lerp((float)rng.NextDouble()),
                    // YSE inputs: moderate continental
                    GeothermalGradient = TectonicReference.GeothermalGradientContinental.Lerp((float)rng.NextDouble()),
                    PorePressureRatio = TectonicReference.PorePressureRatioHydrostatic * (0.9f + 0.3f * (float)rng.NextDouble()),
                    OpeningTensileStrength = TectonicReference.TensileStrengthField + 
                                             (TectonicReference.TensileStrengthLabIntact - TectonicReference.TensileStrengthField) * (float)rng.NextDouble(),
                    Cohesion = TectonicReference.CohesionSimulation.Lerp((float)rng.NextDouble()),
                    FrictionCoefficient = TectonicReference.EffectiveFrictionDuctile.Max + 
                                          (TectonicReference.ByerleeFrictionCoefficient - TectonicReference.EffectiveFrictionDuctile.Max) * (float)rng.NextDouble(),
                    SedimentThickness = 0f,
                    NormalStiffness = TectonicReference.StiffnessOrderOfMagnitude.Lerp((float)rng.NextDouble()),
                    TangentialStiffness = TectonicReference.StiffnessOrderOfMagnitude.Lerp((float)rng.NextDouble()) * 0.7f
                },
                
                _ => new MaterialData {
                    CrustType = CrustType.Oceanic,
                    CrustThickness = TectonicReference.OceanicCrustRange.Lerp((float)rng.NextDouble()),
                    RigidUpperMantleThickness = TectonicReference.OceanicLithosphereMaxThickness.Lerp((float)rng.NextDouble())
                                                - TectonicReference.OceanicCrustAverage,
                    OceanAge = 0,
                    Temperature = TectonicReference.OceanicMohoTemperature * (0.9f + 0.2f * (float)rng.NextDouble()),
                    Hydration = TectonicReference.MORBSourceHydration.Lerp((float)rng.NextDouble()),
                    // YSE inputs: moderate oceanic
                    GeothermalGradient = TectonicReference.GeothermalGradientOceanic.Lerp((float)rng.NextDouble()),
                    PorePressureRatio = 0.4f + 0.2f * (float)rng.NextDouble(),
                    OpeningTensileStrength = TectonicReference.TensileStrengthField * (0.8f + 0.4f * (float)rng.NextDouble()),
                    Cohesion = TectonicReference.CohesionSimulation.Lerp((float)rng.NextDouble() * 0.5f),
                    FrictionCoefficient = TectonicReference.EffectiveFrictionDuctile.Lerp((float)rng.NextDouble()),
                    SedimentThickness = 0f,
                    NormalStiffness = TectonicReference.StiffnessOrderOfMagnitude.Lerp((float)rng.NextDouble() * 0.5f),
                    TangentialStiffness = TectonicReference.StiffnessOrderOfMagnitude.Lerp((float)rng.NextDouble() * 0.4f)
                }
            };
        }
        
        /// <summary>
        /// Creates continental MaterialData with gradient from craton edge to margin.
        /// </summary>
        private static MaterialData CreateGradientContinentalData(float t, System.Random rng) {
            float crustMin = TectonicReference.OceanicCrustAverage * 2f;
            float crustMax = TectonicReference.ShieldCrustThickness.Min;
            float crustThickness = Mathf.Lerp(crustMax, crustMin, t) * (0.9f + 0.2f * (float)rng.NextDouble());
            
            float tempMin = TectonicReference.CratonMohoTemperature.Max;
            float tempMax = TectonicReference.ContinentalMohoTemperature.Max;
            float temperature = Mathf.Lerp(tempMin, tempMax, t) * (0.95f + 0.1f * (float)rng.NextDouble());
            
            // YSE inputs gradient: near-craton (cold/dry) to margin (warmer/wetter)
            float geothermMin = TectonicReference.GeothermalGradientCraton.Max;
            float geothermMax = TectonicReference.GeothermalGradientContinental.Max;
            float geotherm = Mathf.Lerp(geothermMin, geothermMax, t) * (0.95f + 0.1f * (float)rng.NextDouble());
            
            float lambdaMin = 0.3f; // Near-craton: dry
            float lambdaMax = TectonicReference.PorePressureRatioHydrostatic; // Margin: hydrostatic
            float lambda = Mathf.Lerp(lambdaMin, lambdaMax, t) * (0.95f + 0.1f * (float)rng.NextDouble());
            
            return new MaterialData {
                CrustType = CrustType.Continental,
                CrustThickness = crustThickness,
                RigidUpperMantleThickness = TectonicReference.PhanerozoicLithosphereThickness.Lerp(1f - t) - crustThickness,
                OceanAge = -1,
                Temperature = temperature,
                Hydration = TectonicReference.MORBSourceHydration.Lerp(t * (float)rng.NextDouble()),
                GeothermalGradient = geotherm,
                PorePressureRatio = lambda,
                OpeningTensileStrength = Mathf.Lerp(TectonicReference.TensileStrengthLabIntact, TectonicReference.TensileStrengthField, t),
                Cohesion = TectonicReference.CohesionSimulation.Lerp(1f - t + t * (float)rng.NextDouble()),
                FrictionCoefficient = Mathf.Lerp(TectonicReference.ByerleeFrictionCoefficient, TectonicReference.EffectiveFrictionDuctile.Max, t * (float)rng.NextDouble()),
                SedimentThickness = t * (float)rng.NextDouble() * 0.3f,
                NormalStiffness = TectonicReference.StiffnessOrderOfMagnitude.Lerp(1f - t),
                TangentialStiffness = TectonicReference.StiffnessOrderOfMagnitude.Lerp(1f - t) * 0.7f
            };
        }
        
        #endregion
    }
}
