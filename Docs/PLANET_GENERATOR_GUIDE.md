# Planet Generator Implementation Guide

This document describes the required structure, conventions, and integration points for implementing a new planet generator in the Basanos codebase. Follow this guide exactly when building any generator that writes per-cell planetary data.

---

## What Is a Planet Generator?

A planet generator is a **static utility class** that takes a dual icosahedral mesh and a `PlanetDataStore`, runs a multi-stage procedural algorithm, and writes `MaterialData` values into the store — one per cell. The output is the geological substrate on which features, tectonics, and rendering operate.

The canonical example is `SupercontinentGenerator` in `Assets/Scripts/Runtime/Planet/Generation/`.

---

## File Layout

All generator files live under:

```
Assets/Scripts/Runtime/Planet/Generation/
├── <GeneratorName>Config.cs       ← configuration struct
└── <GeneratorName>Generator.cs    ← static generator class
```

No additional files (base classes, interfaces, registries) are needed. Generators are standalone static classes invoked directly by editor windows.

---

## 1. Configuration Struct

Every generator defines a dedicated configuration struct in `<GeneratorName>Config.cs`.

```csharp
using System;
using UnityEngine;

namespace Basanos.Runtime.Planet.Generation
{
    [Serializable]
    public struct MyGeneratorConfig
    {
        // --- Seed ---
        public uint Seed;

        // --- Algorithm parameters, grouped into logical regions ---

        // #region Section A
        [Range(0f, 1f)]
        public float SomeFloat;

        [Range(1, 100)]
        public int SomeInt;

        public bool SomeToggle;
        // #endregion

        // --- Default factory ---
        public static MyGeneratorConfig Default => new MyGeneratorConfig
        {
            Seed        = 42,
            SomeFloat   = 0.5f,
            SomeInt     = 10,
            SomeToggle  = true,
        };
    }
}
```

**Rules:**
- Use `[Serializable]` so the struct is serialized by the editor window's `[SerializeField]`.
- Use `[Range(min, max)]` on numeric fields for editor slider support.
- All parameters must have sane defaults captured in a `static Default` property.
- Group fields into logical `#region` blocks matching the pipeline stages they control.
- Avoid class-level state; keep the struct pure data.

---

## 2. Generator Class

The generator is a `static class` in `<GeneratorName>Generator.cs`.

```csharp
using System;
using System.Collections.Generic;
using Unity.Mathematics;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Planet;

namespace Basanos.Runtime.Planet.Generation
{
    public static class MyGenerator
    {
        // ── Public API ───────────────────────────────────────────────────────

        /// <summary>Quick entry-point with minimal parameters.</summary>
        public static void Generate(Dual dual, PlanetDataStore dataStore, int seed)
        {
            var config    = MyGeneratorConfig.Default;
            config.Seed   = (uint)seed;
            Generate(dual, dataStore, config);
        }

        /// <summary>Full entry-point with explicit configuration.</summary>
        public static void Generate(Dual dual, PlanetDataStore dataStore, MyGeneratorConfig config)
        {
            int cellCount = dual.Cells.Length;
            dataStore.Initialize(dual.Resolution);

            // Allocate working arrays
            var someState = new bool[cellCount];

            // Run pipeline stages
            StageA(dual, config, someState);
            StageB(dual, config, someState);
            // ...

            // Write final MaterialData
            PopulateMaterialData(dual, dataStore, config, someState);
        }

        // ── Pipeline Stages ──────────────────────────────────────────────────
        // Each stage is private static and operates on plain arrays.
        // No stage mutates PlanetDataStore directly — only the final
        // PopulateMaterialData step writes to the store.

        #region Stage A

        private static void StageA(Dual dual, MyGeneratorConfig config, bool[] someState)
        {
            var rng = new Random((int)(config.Seed ^ 0x1234ABCD));
            // ... algorithm body
        }

        #endregion

        #region Stage B

        private static void StageB(Dual dual, MyGeneratorConfig config, bool[] someState)
        {
            var rng = new Random((int)(config.Seed ^ 0xDEADBEEF));
            // ... algorithm body
        }

        #endregion

        // ── Material Data Population ─────────────────────────────────────────

        #region Material Data

        private static void PopulateMaterialData(
            Dual dual, PlanetDataStore dataStore,
            MyGeneratorConfig config, bool[] someState)
        {
            var rng = new Random((int)(config.Seed ^ 0xCAFEBABE));
            int cellCount = dual.Cells.Length;

            for (int i = 0; i < cellCount; i++)
            {
                // Start from the appropriate factory method
                var data = someState[i]
                    ? MaterialData.CreateContinental()
                    : MaterialData.CreateOceanic();

                // Apply noise-based spatial variation (see conventions below)
                float3 pos = (float3)(float3)dual.Cells[i].Centre;
                float t = (noise.snoise(pos * 4f) + 1f) * 0.5f;
                data.CrustThickness = math.lerp(30f, 50f, t);

                dataStore.SetData(i, data);
            }
        }

        #endregion

        // ── Debug Visualization ──────────────────────────────────────────────

        #region Debug Colors

        /// <summary>
        /// Populates MaterialData.Color for debugging a specific intermediate state.
        /// Call from a stage after computing the relevant data.
        /// </summary>
        private static void PopulateDebugColors_SomeStageName(
            Dual dual, PlanetDataStore dataStore, bool[] someState)
        {
            int cellCount = dual.Cells.Length;
            for (int i = 0; i < cellCount; i++)
            {
                var data = dataStore.GetData(i);
                data.Color = someState[i] ? Color.green : Color.blue;
                dataStore.SetData(i, data);
            }
        }

        #endregion
    }
}
```

---

## 3. Core Conventions

### 3.1 Working Arrays

Intermediate state (masks, IDs, distances) lives in plain `T[]` arrays allocated at the top of `Generate()`. Pass them between stages as parameters. Never store transient state in static fields.

```csharp
var land        = new bool[cellCount];
var regionId    = new int[cellCount];
var distToCoast = new int[cellCount];
```

### 3.2 Seeded Randomness

Use `System.Random` with decorrelated XOR seeds — one `new Random(...)` per stage:

```csharp
var rng = new Random((int)(config.Seed ^ 0x1234ABCD));  // Stage A
var rng = new Random((int)(config.Seed ^ 0xDEADBEEF));  // Stage B
var rng = new Random((int)(config.Seed ^ 0xCAFEBABE));  // Stage C
```

Never use `UnityEngine.Random` inside a generator. Always produce the same output for the same seed.

### 3.3 Spatial Noise

Use `Unity.Mathematics.noise.snoise(float3)` for coherent noise. Normalize to `[0, 1]`:

```csharp
float t = (noise.snoise(pos * frequency) + 1f) * 0.5f;
```

Apply XOR seed offsets to `pos` or use different frequency multiples to decorrelate noise fields used for different properties.

### 3.4 Resolution-Aware Distances

Never hardcode distance thresholds in cell hops. Convert physical distances (km) to hops via:

```csharp
float edgeKm    = Dual.ApproximateEdgeLength(dual.Resolution) * Earth.RadiusKm;
int   marginHops = (int)Math.Ceiling(distanceKm / edgeKm);
```

Similarly, convert area thresholds:
```csharp
float cellAreaKm2 = Earth.SurfaceAreaKm2 / dual.Cells.Length;
int   minCells    = (int)Math.Ceiling(areaKm2 / cellAreaKm2);
```

### 3.5 Neighborhood Traversal

Access neighbors exclusively via `dual.Neighbourhood[cellIndex]` (jagged int array). This is the single source of topology truth. Use BFS for flood-fills and distance maps:

```csharp
var queue = new Queue<int>();
var dist  = new int[cellCount];
Array.Fill(dist, -1);

queue.Enqueue(seedCell);
dist[seedCell] = 0;

while (queue.Count > 0)
{
    int cur = queue.Dequeue();
    foreach (int nb in dual.Neighbourhood[cur])
    {
        if (dist[nb] == -1)
        {
            dist[nb] = dist[cur] + 1;
            queue.Enqueue(nb);
        }
    }
}
```

### 3.6 MaterialData Factory Methods

Always start from a factory method — never `new MaterialData()` directly:

| Situation                         | Factory                          |
|-----------------------------------|----------------------------------|
| Oceanic crust                     | `MaterialData.CreateOceanic()`   |
| Generic continental crust         | `MaterialData.CreateContinental()` |
| Ancient stable craton             | `MaterialData.CreateCraton()`    |
| Deformed orogen / mountain belt   | `MaterialData.CreateOrogen()`    |
| Catch-all / unknown               | `MaterialData.CreateDefault()`   |

Then apply spatial noise on top of the factory baseline.

### 3.7 Scientific Parameters

Any geophysically-meaningful value must be sourced from `TectonicReference`. Use the `ReferencedValue<T>` / `ReferencedRange` wrappers and cite the specific reference constant:

```csharp
float moho = math.lerp(
    TectonicReference.CratonMohoTemperature.Min,
    TectonicReference.CratonMohoTemperature.Max,
    t);
```

Avoid magic numbers for material properties.

### 3.8 Debug Colors

Each meaningful intermediate state should have a dedicated `PopulateDebugColors_<StageName>` method. These write to `MaterialData.Color` and are rendered by `CellColorMode` in the editor. Add one at the end of any stage you want to inspect. These calls are conditional — wrap them behind a config toggle or `#if UNITY_EDITOR` guard.

---

## 4. PlanetDataStore Integration

The generator initializes and writes the store in these steps:

```csharp
// 1. Initialize at the correct resolution
dataStore.Initialize(dual.Resolution);

// 2. Write per-cell (inside PopulateMaterialData)
dataStore.SetData(cellIndex, data);

// 3. Bulk write is also available (more efficient for full overwrite)
dataStore.SetBulkData(materialDataArray);
```

After `Generate()` returns, the caller (editor window) is responsible for:
```csharp
EditorUtility.SetDirty(dataStore);
AssetDatabase.SaveAssets();
```

Do not call those from inside the generator.

---

## 5. Pipeline Stage Pattern

Every generator must implement stages in this order:

1. **Seeding** — establish spatial seeds or initial cell assignments (Voronoi, random sampling, etc.)
2. **Assignment** — flood-fill or classify all cells from seeds
3. **Smoothing** — reduce noise in the classification (CA majority voting)
4. **Detail / Accretion** — add complexity or fractal character (DLA, noise erosion)
5. **Cleanup** — guarantee invariants (connectivity, size thresholds, quota correction)
6. **Sub-feature generation** — secondary layers within the primary result (e.g., cratons within continents)
7. **Material population** — final write to `PlanetDataStore`

Not every stage is mandatory, but the order must be preserved when multiple stages are present.

---

## 6. Editor Window Integration

The generator is invoked from an editor window (typically `PlanetSettingsWindow`). The window owns the UI and the `[SerializeField] MyGeneratorConfig _config` field. The integration pattern is:

```csharp
// In the editor window:
[SerializeField] MyGeneratorConfig _myConfig = MyGeneratorConfig.Default;

void RunGenerator()
{
    int resolution = _currentDataStore.DataResolution;
    var dual       = Builder.GetOrBuild(resolution);
    var config     = _myConfig;
    config.Seed    = _useFixedSeed ? (uint)_fixedSeed : (uint)UnityEngine.Random.Range(0, int.MaxValue);

    MyGenerator.Generate(dual, _currentDataStore, config);

    EditorUtility.SetDirty(_currentDataStore);
    AssetDatabase.SaveAssets();
    ReloadDataToProvider();
    RedrawMesh();
}
```

**UI guidelines for config parameters:**
- One `EditorGUILayout.Foldout` section per logical stage group
- Every field gets a `GUIContent` tooltip explaining units and typical range
- Show the effective per-cell area (`Earth.SurfaceAreaKm2 / cellCount`) as an info label when area-based thresholds are shown
- Provide a "Reset to Defaults" button that assigns `MyGeneratorConfig.Default`
- Use `EditorGUILayout.Slider` for floats, `EditorGUILayout.IntSlider` for ints, `EditorGUILayout.Toggle` for bools

---

## 7. Checklist for Implementers

Before considering a generator complete, verify:

- [ ] Config struct is `[Serializable]`, has `Default`, and all fields have `[Range]`
- [ ] Generator class is `static` with exactly two public `Generate()` overloads
- [ ] All stages are `private static` and receive data via parameters (no static fields)
- [ ] Each stage uses its own `new Random(seed ^ UNIQUE_CONSTANT)`
- [ ] Distance/area thresholds are derived from `Dual.ApproximateEdgeLength` and `Earth.*`
- [ ] Material data starts from a `MaterialData.Create*()` factory method
- [ ] Geophysical values reference `TectonicReference` constants
- [ ] At least one `PopulateDebugColors_*` method exists for the primary classification
- [ ] `dataStore.Initialize(dual.Resolution)` is called before any `SetData`
- [ ] `EditorUtility.SetDirty` is NOT called from inside the generator
- [ ] Output is fully deterministic for the same `Seed`
- [ ] Files are placed under `Assets/Scripts/Runtime/Planet/Generation/`
