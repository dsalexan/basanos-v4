using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Tectonics {
    /// <summary>
    /// Main tectonics generation pipeline.
    /// Procedurally generates cratons, continents, oceanic crust, plates, and boundaries.
    /// Writes cell MaterialData to PlanetDataStore and returns plate/boundary state.
    /// </summary>
    public static class TectonicsGenerator {
        
        #region Public API
        
        /// <summary>
        /// Generates tectonics and populates a PlanetDataStore with cell data.
        /// </summary>
        /// <param name="dual">The spherical hex grid topology.</param>
        /// <param name="config">Generation configuration parameters.</param>
        /// <param name="dataStore">The store to populate with MaterialData. Will be initialized if empty.</param>
        /// <returns>TectonicsState with plate features, boundaries, and cell-plate mappings.</returns>
        public static TectonicsState Generate(Dual dual, TectonicsGenConfig config, PlanetDataStore dataStore) {
            var rng = new System.Random(config.Seed);
            int cellCount = dual.Cells.Length;
            
            // Initialize data store if not already initialized
            if (!dataStore.HasData || dataStore.CellCount != cellCount) {
                dataStore.Initialize(config.Resolution);
            }
            
            // Work with local cell data array during generation, then push to store at end
            var cellData = new MaterialData[cellCount];
            var cellPlateMapping = new string[cellCount];
            
            // Initialize all cells with default oceanic values
            for (int i = 0; i < cellCount; i++) {
                cellData[i] = MaterialData.CreateDefault(CrustType.Oceanic);
            }
            
            // Initialize state
            var state = new TectonicsState {
                Seed = config.Seed,
                Resolution = config.Resolution,
                CellCount = cellCount,
                CellPlateMapping = cellPlateMapping
            };
            
            // Step 1: Generate cratons
            var cratonCells = GenerateCratons(dual, config, rng, cellData);
            state.CratonCellCount = cratonCells.Count;
            
            // Step 2: Grow continental halos around cratons
            var continentalCells = GrowContinentalHalos(dual, config, rng, cellData, cratonCells);
            state.ContinentalCellCount = continentalCells.Count;
            
            // Step 3: Fill remaining cells as oceanic
            int oceanCount = FillOceanic(cellData);
            state.OceanicCellCount = oceanCount;
            
            // Step 4: Partition into plates
            GeneratePlates(dual, config, rng, cellData, state);
            
            // Step 5: Assign plate kinematics
            AssignPlateKinematics(config, rng, state);
            
            // Step 6: Build and classify boundaries
            var boundaries = BuildBoundaries(dual, config, cellData, state);
            
            // Step 7: Compute oceanic age from ridges
            ComputeOceanicAge(dual, cellData, boundaries);
            
            // Finalize subduction polarity for ocean-ocean boundaries
            FinalizeSubductionPolarity(cellData, boundaries);
            
            state.Boundaries = boundaries.ToArray();
            
            // Step 8: Apply thickness modifiers to derive material properties
            ApplyMaterialModifiers(cellData);
            
            // Write cell data to PlanetDataStore
            for (int i = 0; i < cellCount; i++) {
                dataStore.SetData(i, cellData[i]);
            }
            
            // Compute statistics
            ComputeStatistics(state);
            
            return state;
        }
        
        /// <summary>
        /// Alternative: Generate without a PlanetDataStore, returning cell data in a dictionary.
        /// Useful for preview/testing without persisting data.
        /// </summary>
        public static (TectonicsState state, Dictionary<int, MaterialData> cellData) Generate(
            Dual dual, TectonicsGenConfig config) {
            
            var rng = new System.Random(config.Seed);
            int cellCount = dual.Cells.Length;
            
            // Work with local cell data array during generation
            var cellData = new MaterialData[cellCount];
            var cellPlateMapping = new string[cellCount];
            
            // Initialize all cells with default oceanic values
            for (int i = 0; i < cellCount; i++) {
                cellData[i] = MaterialData.CreateDefault(CrustType.Oceanic);
            }
            
            // Initialize state
            var state = new TectonicsState {
                Seed = config.Seed,
                Resolution = config.Resolution,
                CellCount = cellCount,
                CellPlateMapping = cellPlateMapping
            };
            
            // Step 1: Generate cratons
            var cratonCells = GenerateCratons(dual, config, rng, cellData);
            state.CratonCellCount = cratonCells.Count;
            
            // Step 2: Grow continental halos around cratons
            var continentalCells = GrowContinentalHalos(dual, config, rng, cellData, cratonCells);
            state.ContinentalCellCount = continentalCells.Count;
            
            // Step 3: Fill remaining cells as oceanic
            int oceanCount = FillOceanic(cellData);
            state.OceanicCellCount = oceanCount;
            
            // Step 4: Partition into plates
            GeneratePlates(dual, config, rng, cellData, state);
            
            // Step 5: Assign plate kinematics
            AssignPlateKinematics(config, rng, state);
            
            // Step 6: Build and classify boundaries
            var boundaries = BuildBoundaries(dual, config, cellData, state);
            
            // Step 7: Compute oceanic age from ridges
            ComputeOceanicAge(dual, cellData, boundaries);
            
            // Finalize subduction polarity for ocean-ocean boundaries
            FinalizeSubductionPolarity(cellData, boundaries);
            
            state.Boundaries = boundaries.ToArray();
            
            // Step 8: Apply thickness modifiers to derive material properties
            ApplyMaterialModifiers(cellData);
            
            // Compute statistics
            ComputeStatistics(state);
            
            // Convert array to dictionary
            var cellDataDict = new Dictionary<int, MaterialData>();
            for (int i = 0; i < cellCount; i++) {
                cellDataDict[i] = cellData[i];
            }
            
            return (state, cellDataDict);
        }
        
        #endregion
        
        #region Step 1: Craton Generation
        
        /// <summary>
        /// Generates cratons as ancient, stable continental cores.
        /// Uses priority-queue flood-fill growth from random seed cells.
        /// </summary>
        private static HashSet<int> GenerateCratons(
            Dual dual, TectonicsGenConfig config, System.Random rng, MaterialData[] cellData) {
            
            int cellCount = dual.Cells.Length;
            var allCratonCells = new HashSet<int>();
            
            // Pick N random seed cells for cratons, ensuring they're not too close together
            var cratonSeeds = PickDistributedSeeds(dual, config.CratonCount, rng, null);
            
            var cratons = new List<HashSet<int>>();
            foreach (int seedCell in cratonSeeds) {
                int targetSize = rng.Next(config.CratonSizeMin, config.CratonSizeMax + 1);
                var cratonCells = GrowRegion(dual, seedCell, targetSize, config.CratonShapeRandomness, 
                    rng, allCratonCells);
                
                cratons.Add(cratonCells);
                allCratonCells.UnionWith(cratonCells);
            }
            
            // Mark craton cells
            foreach (int cellId in allCratonCells) {
                cellData[cellId] = MaterialData.CreateDefault(CrustType.Craton);
            }
            
            return allCratonCells;
        }
        
        #endregion
        
        #region Step 2: Continental Halo Growth
        
        /// <summary>
        /// Grows continental crust halos around cratons.
        /// Creates gradients in thickness from craton core to margin.
        /// </summary>
        private static HashSet<int> GrowContinentalHalos(
            Dual dual, TectonicsGenConfig config, System.Random rng, 
            MaterialData[] cellData, HashSet<int> allCratonCells) {
            
            var allContinental = new HashSet<int>(allCratonCells);
            
            // Calculate how much continental area we need based on target land fraction
            int totalCells = dual.Cells.Length;
            int targetContinentalCells = (int)(totalCells * config.TargetLandFraction);
            int currentContinental = allContinental.Count;
            int remainingNeeded = targetContinentalCells - currentContinental;
            
            if (remainingNeeded <= 0) {
                return allContinental;
            }
            
            // Grow outward from craton boundary
            var haloCells = GrowHaloAroundCraton(dual, allCratonCells, remainingNeeded, 
                config.ContinentShapeRandomness, rng, allContinental);
            
            // Mark cells with gradient properties
            foreach (int cellId in haloCells) {
                if (cellData[cellId].CrustType == CrustType.Craton) continue;
                
                // Calculate distance from nearest craton cell for gradient
                float distanceFromCraton = CalculateDistanceFromSet(dual, cellId, allCratonCells);
                float maxDistance = config.ContinentHaloMax;
                float t = Mathf.Clamp01(distanceFromCraton / maxDistance);
                
                cellData[cellId].CrustType = CrustType.Continental;
                // Gradient from craton (thick) to margin (thinner, approaching oceanic x2)
                cellData[cellId].CrustThickness = Mathf.Lerp(
                    TectonicReference.ShieldCrustThickness.Max, TectonicReference.OceanicCrustAverage.Value * 2f, t);
                // Gradient from craton (thick mantle root) to margin (thinner)
                float cratonRigidMantle = TectonicReference.CratonLithosphereThickness.Mid - TectonicReference.ShieldCrustThickness.Max;
                float oceanicRigidMantle = 73f; // Typical mature oceanic: 80 km lithosphere - 7 km crust
                cellData[cellId].RigidUpperMantleThickness = Mathf.Lerp(cratonRigidMantle, oceanicRigidMantle, t);
                cellData[cellId].OceanAge = -1;
            }
            
            allContinental.UnionWith(haloCells);
            return allContinental;
        }
        
        /// <summary>
        /// Grows a halo of cells around a craton using BFS expansion.
        /// </summary>
        private static HashSet<int> GrowHaloAroundCraton(
            Dual dual, HashSet<int> craton, int targetSize, float randomness,
            System.Random rng, HashSet<int> exclude) {
            
            var result = new HashSet<int>(craton);
            if (targetSize <= 0) return result;
            
            // Start with craton boundary as initial frontier
            var frontier = new List<int>();
            foreach (int cell in craton) {
                foreach (int neighbor in dual.Neighbourhood[cell]) {
                    if (!craton.Contains(neighbor) && !exclude.Contains(neighbor)) {
                        frontier.Add(cell);
                        break;
                    }
                }
            }
            
            int added = 0;
            while (added < targetSize && frontier.Count > 0) {
                // Collect all candidate cells adjacent to frontier
                var candidates = new List<int>();
                foreach (int cell in frontier) {
                    foreach (int neighbor in dual.Neighbourhood[cell]) {
                        if (!result.Contains(neighbor) && !exclude.Contains(neighbor)) {
                            candidates.Add(neighbor);
                        }
                    }
                }
                
                if (candidates.Count == 0) break;
                
                // Remove duplicates
                candidates = new List<int>(new HashSet<int>(candidates));
                
                // Add candidates based on randomness
                var nextFrontier = new List<int>();
                foreach (int candidate in candidates) {
                    if (added >= targetSize) break;
                    
                    // Use randomness to decide inclusion
                    float threshold = 1f - randomness * 0.5f;
                    if (rng.NextDouble() < threshold) {
                        result.Add(candidate);
                        nextFrontier.Add(candidate);
                        added++;
                    }
                }
                
                // If nothing added due to randomness, force at least one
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
        
        #endregion
        
        #region Step 3: Oceanic Fill
        
        /// <summary>
        /// Fills all remaining cells as oceanic crust.
        /// </summary>
        private static int FillOceanic(MaterialData[] cellData) {
            int oceanCount = 0;
            
            for (int i = 0; i < cellData.Length; i++) {
                if (cellData[i].CrustType == CrustType.Craton || 
                    cellData[i].CrustType == CrustType.Continental) {
                    continue;
                }
                
                // Reset to oceanic defaults (already set during init, but ensure correct)
                cellData[i] = MaterialData.CreateDefault(CrustType.Oceanic);
                oceanCount++;
            }
            
            return oceanCount;
        }
        
        #endregion
        
        #region Step 4: Plate Partition
        
        /// <summary>
        /// Partitions the grid into tectonic plates using constrained flood-fill.
        /// Creates Feature instances of type Plate for each plate.
        /// </summary>
        private static void GeneratePlates(
            Dual dual, TectonicsGenConfig config, System.Random rng, 
            MaterialData[] cellData, TectonicsState state) {
            
            int cellCount = dual.Cells.Length;
            
            // Pick distributed seed cells for plates
            var plateSeeds = PickDistributedSeeds(dual, config.PlateCount, rng, null);
            
            // Create plate features
            state.Plates = new List<Feature>();
            var plateFeatureIds = new string[config.PlateCount];
            
            // Define plate colors for visualization
            var plateColors = new[] {
                new Color(0.90f, 0.30f, 0.30f),
                new Color(0.30f, 0.70f, 0.90f),
                new Color(0.30f, 0.85f, 0.40f),
                new Color(0.95f, 0.75f, 0.20f),
                new Color(0.70f, 0.35f, 0.85f),
                new Color(0.95f, 0.55f, 0.20f),
                new Color(0.40f, 0.85f, 0.85f),
                new Color(0.95f, 0.45f, 0.70f),
                new Color(0.55f, 0.55f, 0.35f),
                new Color(0.70f, 0.55f, 0.40f),
                new Color(0.50f, 0.75f, 0.50f),
                new Color(0.75f, 0.60f, 0.85f),
                new Color(0.40f, 0.50f, 0.70f),
                new Color(0.85f, 0.65f, 0.65f),
                new Color(0.60f, 0.75f, 0.35f),
                new Color(0.45f, 0.45f, 0.65f)
            };
            
            for (int p = 0; p < config.PlateCount; p++) {
                var plateFeature = new Feature {
                    ID = Guid.NewGuid().ToString(),
                    ParentID = null,
                    Type = FeatureType.Plate,
                    VisualColor = plateColors[p % plateColors.Length],
                    TemporalRange = new TemporalRange { StartTimestamp = 0, EndTimestamp = double.MaxValue },
                    SeedCell = plateSeeds[p]
                };
                state.Plates.Add(plateFeature);
                plateFeatureIds[p] = plateFeature.ID;
                
                // Mark seed cell with plate feature ID
                state.CellPlateMapping[plateSeeds[p]] = plateFeature.ID;
            }
            
            // Track which plate index each cell belongs to during growth (for efficiency)
            var cellPlateIndex = new int[cellCount];
            for (int i = 0; i < cellCount; i++) cellPlateIndex[i] = -1;
            for (int p = 0; p < config.PlateCount; p++) {
                cellPlateIndex[plateSeeds[p]] = p;
            }
            
            // Priority queue for Dijkstra-style expansion
            var pq = new SortedSet<(float cost, int cell, int plate)>(
                Comparer<(float, int, int)>.Create((a, b) => {
                    int cmp = a.Item1.CompareTo(b.Item1);
                    if (cmp != 0) return cmp;
                    cmp = a.Item2.CompareTo(b.Item2);
                    if (cmp != 0) return cmp;
                    return a.Item3.CompareTo(b.Item3);
                }));
            
            // Initialize queue with neighbors of all seeds
            for (int p = 0; p < config.PlateCount; p++) {
                int seed = plateSeeds[p];
                foreach (int neighbor in dual.Neighbourhood[seed]) {
                    float cost = GetPlateCrossingCost(cellData[neighbor].CrustType, config);
                    pq.Add((cost, neighbor, p));
                }
            }
            
            // Expand plates until all cells assigned
            while (pq.Count > 0) {
                var entry = pq.Min;
                pq.Remove(entry);
                
                int cell = entry.cell;
                int plateIndex = entry.plate;
                
                // Skip if already assigned
                if (cellPlateIndex[cell] >= 0) continue;
                
                // Assign cell to plate
                cellPlateIndex[cell] = plateIndex;
                state.CellPlateMapping[cell] = plateFeatureIds[plateIndex];
                
                // Add unassigned neighbors to queue
                foreach (int neighbor in dual.Neighbourhood[cell]) {
                    if (cellPlateIndex[neighbor] >= 0) continue;
                    
                    float baseCost = entry.cost;
                    float crossingCost = GetPlateCrossingCost(cellData[neighbor].CrustType, config);
                    
                    // Extra cost for crossing from craton into new cell
                    if (cellData[cell].CrustType == CrustType.Craton && 
                        cellData[neighbor].CrustType != CrustType.Craton) {
                        crossingCost += config.CratonCrossingCost;
                    }
                    
                    pq.Add((baseCost + crossingCost, neighbor, plateIndex));
                }
            }
        }
        
        /// <summary>
        /// Gets the cost for plate boundary crossing based on crust type.
        /// </summary>
        private static float GetPlateCrossingCost(CrustType crustType, TectonicsGenConfig config) {
            return crustType switch {
                CrustType.Craton => config.CratonCrossingCost,
                CrustType.Continental => config.ContinentalInteriorCost,
                CrustType.Oceanic => 1f,
                _ => 1f
            };
        }
        
        #endregion
        
        #region Step 5: Plate Kinematics
        
        /// <summary>
        /// Creates RotationalAxisDriver child features for each plate.
        /// </summary>
        private static void AssignPlateKinematics(
            TectonicsGenConfig config, System.Random rng, TectonicsState state) {
            
            for (int p = 0; p < state.Plates.Count; p++) {
                var plateFeature = state.Plates[p];
                
                // Random unit vector for rotation axis
                double theta = rng.NextDouble() * 2 * Math.PI;
                double phi = Math.Acos(2 * rng.NextDouble() - 1);
                
                var axis = new Double3(
                    Math.Sin(phi) * Math.Cos(theta),
                    Math.Sin(phi) * Math.Sin(theta),
                    Math.Cos(phi)
                ).normalized;
                
                // Random magnitude in configured range (convert from rad/unit to cm/y for driver)
                float speed = Mathf.Lerp(config.AngularSpeedMin, config.AngularSpeedMax, 
                    (float)rng.NextDouble());
                double velocityCmY = speed * 6371.0 * 100.0;
                
                // Create driver data
                var driverData = new RotationalAxisDriverData(
                    axis,
                    velocityCmY,
                    color: RotationalAxisDriverData.DefaultColors[p % RotationalAxisDriverData.DefaultColors.Length],
                    isPreviewVisible: true,
                    propagation: ForcePropagationDirection.Sideways
                );
                
                // Create driver feature as child of plate
                var driverFeature = new Feature(
                    id: Guid.NewGuid().ToString(),
                    driverType: FeatureType.RotationalAxisDriver,
                    driverData: driverData,
                    temporalRange: plateFeature.TemporalRange
                );
                
                plateFeature.AddChild(driverFeature);
            }
        }
        
        #endregion
        
        #region Step 6: Boundary Classification
        
        /// <summary>
        /// Builds and classifies all plate boundary half-edges.
        /// </summary>
        private static List<PlateBoundaryHalfEdge> BuildBoundaries(
            Dual dual, TectonicsGenConfig config, MaterialData[] cellData, TectonicsState state) {
            
            var boundaries = new List<PlateBoundaryHalfEdge>();
            
            for (int fromCell = 0; fromCell < cellData.Length; fromCell++) {
                string fromPlateId = state.CellPlateMapping[fromCell];
                if (string.IsNullOrEmpty(fromPlateId)) continue;
                
                var neighbors = dual.Neighbourhood[fromCell];
                for (int ni = 0; ni < neighbors.Length; ni++) {
                    int toCell = neighbors[ni];
                    string toPlateId = state.CellPlateMapping[toCell];
                    
                    // Only process half-edges that cross plate boundaries
                    if (fromPlateId == toPlateId) continue;
                    
                    var boundary = ClassifyBoundary(dual, config, cellData, state, fromCell, toCell);
                    boundaries.Add(boundary);
                }
            }
            
            return boundaries;
        }
        
        /// <summary>
        /// Classifies a single boundary half-edge.
        /// </summary>
        private static PlateBoundaryHalfEdge ClassifyBoundary(
            Dual dual, TectonicsGenConfig config, MaterialData[] cellData, TectonicsState state,
            int fromCell, int toCell) {
            
            string fromPlateId = state.CellPlateMapping[fromCell];
            string toPlateId = state.CellPlateMapping[toCell];
            
            // Get positions as unit vectors
            Vector3 posFrom = (Vector3)dual.Cells[fromCell].Centre;
            Vector3 posTo = (Vector3)dual.Cells[toCell].Centre;
            
            // Calculate normal direction (tangent to sphere, pointing from -> to)
            Vector3 edgeVector = posTo - posFrom;
            Vector3 normalDir = (edgeVector - posFrom * Vector3.Dot(edgeVector, posFrom)).normalized;
            
            // Calculate tangent direction (perpendicular in tangent plane)
            Vector3 tangentDir = Vector3.Cross(posFrom, normalDir).normalized;
            
            // Calculate relative velocity at the boundary using driver-computed omega
            Vector3 omegaFrom = GetPlateAngularVelocity(state, fromPlateId);
            Vector3 omegaTo = GetPlateAngularVelocity(state, toPlateId);
            
            Vector3 vFrom = Vector3.Cross(omegaFrom, posFrom);
            Vector3 vTo = Vector3.Cross(omegaTo, posFrom);
            Vector3 vRel = vTo - vFrom;
            
            float approach = Vector3.Dot(vRel, normalDir);
            float shear = Vector3.Dot(vRel, tangentDir);
            
            // Classify boundary type
            BoundaryType type;
            bool fromSubducts = false;
            
            if (approach > config.ConvergenceThreshold) {
                // Convergent boundary
                var fromCrust = cellData[fromCell].CrustType;
                var toCrust = cellData[toCell].CrustType;
                
                if (fromCrust == CrustType.Oceanic && toCrust != CrustType.Oceanic) {
                    type = BoundaryType.Subduction;
                    fromSubducts = true;
                } else if (fromCrust != CrustType.Oceanic && toCrust == CrustType.Oceanic) {
                    type = BoundaryType.Subduction;
                    fromSubducts = false;
                } else if (fromCrust == CrustType.Oceanic && toCrust == CrustType.Oceanic) {
                    type = BoundaryType.Subduction;
                    fromSubducts = true; // Placeholder, will be updated after oceanic age
                } else {
                    type = BoundaryType.Collision;
                }
            } else if (approach < -config.DivergenceThreshold) {
                type = BoundaryType.Ridge;
            } else {
                type = BoundaryType.Transform;
            }
            
            return new PlateBoundaryHalfEdge {
                FromCell = fromCell,
                ToCell = toCell,
                FromPlateId = fromPlateId,
                ToPlateId = toPlateId,
                NormalDir = normalDir,
                TangentDir = tangentDir,
                Approach = approach,
                Shear = shear,
                Type = type,
                FromSubducts = fromSubducts
            };
        }
        
        // Static velocity resolver instance for boundary classification
        private static readonly VelocityResolver _velocityResolver = new();
        
        /// <summary>
        /// Computes the effective angular velocity (Omega) for a plate from its driver children.
        /// Uses VelocityResolver for proper handling of all driver types.
        /// </summary>
        private static Vector3 GetPlateAngularVelocity(TectonicsState state, string plateFeatureId) {
            var plate = state.GetPlateFeature(plateFeatureId);
            if (plate == null) return Vector3.zero;
            return (Vector3)_velocityResolver.ComputeAngularVelocity(plate);
        }
        
        #endregion
        
        #region Step 7: Oceanic Age Computation
        
        /// <summary>
        /// Computes oceanic age using multi-source BFS from ridge cells.
        /// </summary>
        private static void ComputeOceanicAge(
            Dual dual, MaterialData[] cellData, List<PlateBoundaryHalfEdge> boundaries) {
            
            // Find all oceanic cells adjacent to ridge boundaries
            var ridgeSources = new HashSet<int>();
            foreach (var boundary in boundaries) {
                if (boundary.Type == BoundaryType.Ridge) {
                    if (cellData[boundary.FromCell].CrustType == CrustType.Oceanic) {
                        ridgeSources.Add(boundary.FromCell);
                    }
                    if (cellData[boundary.ToCell].CrustType == CrustType.Oceanic) {
                        ridgeSources.Add(boundary.ToCell);
                    }
                }
            }
            
            if (ridgeSources.Count == 0) {
                for (int i = 0; i < cellData.Length; i++) {
                    if (cellData[i].CrustType == CrustType.Oceanic) {
                        cellData[i].OceanAge = 0;
                    }
                }
                return;
            }
            
            // Multi-source BFS
            var queue = new Queue<int>();
            var age = new float[cellData.Length];
            for (int i = 0; i < age.Length; i++) age[i] = -1;
            
            foreach (int source in ridgeSources) {
                queue.Enqueue(source);
                age[source] = 0;
                cellData[source].OceanAge = 0;
            }
            
            while (queue.Count > 0) {
                int cell = queue.Dequeue();
                float currentAge = age[cell];
                
                foreach (int neighbor in dual.Neighbourhood[cell]) {
                    if (cellData[neighbor].CrustType != CrustType.Oceanic) continue;
                    
                    if (age[neighbor] < 0) {
                        age[neighbor] = currentAge + 1;
                        cellData[neighbor].OceanAge = currentAge + 1;
                        queue.Enqueue(neighbor);
                    }
                }
            }
            
            // Any oceanic cells not reached get age 0
            for (int i = 0; i < cellData.Length; i++) {
                if (cellData[i].CrustType == CrustType.Oceanic && cellData[i].OceanAge < 0) {
                    cellData[i].OceanAge = 0;
                }
            }
        }
        
        /// <summary>
        /// Finalizes subduction polarity for ocean-ocean boundaries based on age.
        /// </summary>
        private static void FinalizeSubductionPolarity(
            MaterialData[] cellData, List<PlateBoundaryHalfEdge> boundaries) {
            
            for (int i = 0; i < boundaries.Count; i++) {
                var boundary = boundaries[i];
                
                if (boundary.Type != BoundaryType.Subduction) continue;
                
                var fromCrust = cellData[boundary.FromCell].CrustType;
                var toCrust = cellData[boundary.ToCell].CrustType;
                
                if (fromCrust != CrustType.Oceanic || toCrust != CrustType.Oceanic) continue;
                
                float fromAge = cellData[boundary.FromCell].OceanAge;
                float toAge = cellData[boundary.ToCell].OceanAge;
                
                boundary.FromSubducts = fromAge >= toAge;
                boundaries[i] = boundary;
            }
        }
        
        #endregion
        
        #region Step 8: Material Modifiers
        
        /// <summary>
        /// Applies thickness and age modifiers to derive material properties.
        /// </summary>
        private static void ApplyMaterialModifiers(MaterialData[] cellData) {
            for (int i = 0; i < cellData.Length; i++) {
                cellData[i].ApplyThicknessModifiers();
            }
        }
        
        #endregion
        
        #region Statistics
        
        private static void ComputeStatistics(TectonicsState state) {
            state.RidgeCount = 0;
            state.SubductionCount = 0;
            state.CollisionCount = 0;
            state.TransformCount = 0;
            
            foreach (var boundary in state.Boundaries) {
                switch (boundary.Type) {
                    case BoundaryType.Ridge: state.RidgeCount++; break;
                    case BoundaryType.Subduction: state.SubductionCount++; break;
                    case BoundaryType.Collision: state.CollisionCount++; break;
                    case BoundaryType.Transform: state.TransformCount++; break;
                }
            }
        }
        
        #endregion
        
        #region Utility Methods
        
        private static List<int> PickDistributedSeeds(
            Dual dual, int count, System.Random rng, HashSet<int> exclude) {
            
            var seeds = new List<int>();
            int cellCount = dual.Cells.Length;
            
            int attempts = 0;
            while (seeds.Count == 0 && attempts < 1000) {
                int candidate = rng.Next(cellCount);
                if (exclude == null || !exclude.Contains(candidate)) {
                    seeds.Add(candidate);
                }
                attempts++;
            }
            
            while (seeds.Count < count && seeds.Count < cellCount) {
                int bestCandidate = -1;
                float bestMinDist = -1;
                
                int sampleCount = Math.Min(cellCount / 10 + 100, cellCount);
                for (int s = 0; s < sampleCount; s++) {
                    int candidate = rng.Next(cellCount);
                    if (seeds.Contains(candidate)) continue;
                    if (exclude != null && exclude.Contains(candidate)) continue;
                    
                    float minDist = float.MaxValue;
                    foreach (int seed in seeds) {
                        float dist = (float)Double3.Distance(
                            dual.Cells[candidate].Centre, dual.Cells[seed].Centre);
                        if (dist < minDist) minDist = dist;
                    }
                    
                    if (minDist > bestMinDist) {
                        bestMinDist = minDist;
                        bestCandidate = candidate;
                    }
                }
                
                if (bestCandidate >= 0) {
                    seeds.Add(bestCandidate);
                } else {
                    break;
                }
            }
            
            return seeds;
        }
        
        private static HashSet<int> GrowRegion(
            Dual dual, int seed, int targetSize, float randomness,
            System.Random rng, HashSet<int> exclude) {
            
            var result = new HashSet<int> { seed };
            if (targetSize <= 1) return result;
            
            var pq = new SortedSet<(float priority, int cell)>(
                Comparer<(float, int)>.Create((a, b) => {
                    int cmp = a.Item1.CompareTo(b.Item1);
                    return cmp != 0 ? cmp : a.Item2.CompareTo(b.Item2);
                }));
            
            foreach (int neighbor in dual.Neighbourhood[seed]) {
                if (!exclude.Contains(neighbor)) {
                    float priority = randomness > 0 ? (float)rng.NextDouble() * randomness : 0;
                    pq.Add((priority, neighbor));
                }
            }
            
            while (result.Count < targetSize && pq.Count > 0) {
                var entry = pq.Min;
                pq.Remove(entry);
                
                int cell = entry.cell;
                if (result.Contains(cell) || exclude.Contains(cell)) continue;
                
                result.Add(cell);
                
                foreach (int neighbor in dual.Neighbourhood[cell]) {
                    if (!result.Contains(neighbor) && !exclude.Contains(neighbor)) {
                        float dist = (float)Double3.Distance(
                            dual.Cells[neighbor].Centre, dual.Cells[seed].Centre);
                        float noise = randomness > 0 ? (float)rng.NextDouble() * randomness : 0;
                        float priority = dist + noise;
                        pq.Add((priority, neighbor));
                    }
                }
            }
            
            return result;
        }
        
        private static float CalculateDistanceFromSet(Dual dual, int cell, HashSet<int> targetSet) {
            if (targetSet.Contains(cell)) return 0;
            
            var visited = new HashSet<int>();
            var queue = new Queue<(int cell, int dist)>();
            queue.Enqueue((cell, 0));
            
            while (queue.Count > 0) {
                var (current, dist) = queue.Dequeue();
                if (visited.Contains(current)) continue;
                visited.Add(current);
                
                if (targetSet.Contains(current)) return dist;
                
                foreach (int neighbor in dual.Neighbourhood[current]) {
                    if (!visited.Contains(neighbor)) {
                        queue.Enqueue((neighbor, dist + 1));
                    }
                }
                
                if (dist > 50) break;
            }
            
            return 50;
        }
        
        #endregion
    }
}
