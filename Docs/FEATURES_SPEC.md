# Features System — Specification

> **Document status:** Current as of `2026-04-21`
> **Codebase version:** Basanos v4
> **Primary assembly:** `Basanos.Runtime` (runtime), `Basanos.Editor` (editor tooling)
> **Source files:**
> - `Assets/Scripts/Runtime/Features/Data/Feature.cs`
> - `Assets/Scripts/Runtime/Features/Data/DriverData.cs`
> - `Assets/Scripts/Runtime/Features/Data/FeatureType.cs`
> - `Assets/Scripts/Runtime/Features/Data/FeaturesData.cs`
> - `Assets/Scripts/Runtime/Features/Data/FeatureDataCache.cs`
> - `Assets/Scripts/Runtime/Features/Data/FeatureCompute.cs`
> - `Assets/Scripts/Runtime/Features/FeaturesManager.cs`
> - `Assets/Scripts/Runtime/Features/FeatureObject.cs`
> - `Assets/Scripts/Runtime/Features/PlanetDataFeatureConverter.cs`
> - `Assets/Scripts/Runtime/Features/Analysis/AnalysisInfrastructure.cs`
> - `Assets/Scripts/Runtime/Features/Analysis/AnalysisVisualizationInfrastructure.cs`
> - `Assets/Scripts/Runtime/Features/Timeline/Timeline.cs`
> - `Assets/Scripts/Runtime/Features/Timeline/TemporalRange.cs`
> - `Assets/Scripts/Runtime/Features/Kinematics/FeatureKinematics.cs`
> - `Assets/Scripts/Runtime/Features/Kinematics/Drivers/VelocityResolver.cs`
> - `Assets/Scripts/Runtime/Features/Kinematics/Analysis/EdgeFailure/EdgeFailureAnalysis.cs`
> - `Assets/Scripts/Runtime/Features/Kinematics/Renderer/EdgeFailureBuilder.cs`
> - `Assets/Editor/Features/AnalysisWindow/HalfEdgeFailure/HalfEdgeFailureAnalysisWindow.cs`
> - `Assets/Editor/Features/FeatureToolsWindow/FeatureOperations.cs`
> - `Assets/Editor/Features/FeatureToolsWindow/FeatureToolsWindow.PlanetData.cs`
> - `Assets/Editor/Features/FeatureToolsWindow/FeatureToolsWindow.FeatureList.cs`
>
> **⚠️ Active plans that will make this spec stale:**
> - `Docs/refactor/` — FeatureToolsWindow refactor (Phases 2–5 Not Started). Phase 2 will add a type-specific inspector system. Phase 3 will replace the polyline editor for trench/subduction drivers. These affect editor UI only, not the runtime Feature data model.
> - `Docs/plans/new-supercontinent-generator/` — may add new creation pathways that bypass `PlanetDataFeatureConverter`. Section 4.2 may need updating.
> - `Docs/plans/isolated-cratons-v2.1/` and `Docs/plans/craton-shrinkage-v2.2/` — may change how craton features are created/shaped in the generator, impacting Section 4.2 and 11.
>
> When any listed plan completes a phase, the sections noted in the phase's "Spec Document Updates" table **must be revised**.

---

## Table of Contents

1. [Purpose & Overview](#1-purpose--overview)
2. [Architecture](#2-architecture)
3. [Data Models](#3-data-models)
4. [How It Works](#4-how-it-works)
5. [Why It Works This Way](#5-why-it-works-this-way)
6. [Data Flow & Events](#6-data-flow--events)
7. [Integration Points](#7-integration-points)
8. [Configuration](#8-configuration)
9. [Usage Guide](#9-usage-guide)
10. [Extension Guidelines](#10-extension-guidelines)
11. [Known Issues & Limitations](#11-known-issues--limitations)
12. [Performance Characteristics](#12-performance-characteristics)

---

## 1. Purpose & Overview

### 1.1 What This System Does

The Features system is the central modeling layer of Basanos v4. It defines geological regions on the planet surface as discrete units (Features), manages their lifecycle and persistence, renders them as colored meshes on the hexagonal grid, and provides the data substrate for all kinematic and tectonic analysis.

A **Feature** is a named, typed geological body with:
- A **spatial footprint** — a spherical polygon (or multiple polygons) describing its boundary on the unit sphere
- A **type** — which determines whether it has renderable geometry, acts as a container for other features, or applies kinematic forces
- A **temporal range** — a [start, end] interval in millions of years (Ma) controlling when it exists
- **Hierarchy** — parent/child relationships enabling grouping (e.g., cratons grouped under a plate)
- **Driver children** — child features that apply kinematic forces to their siblings or ancestors

The primary creation pathway is: load a `PlanetDataStore` (CSV-derived material data keyed by cell index) → run `PlanetDataFeatureConverter` → receive a list of `Feature` objects ready to be added to `FeaturesManager`. This converts connected components of continental and craton cells into spatial polygon features.

The secondary pathway is manual creation in the editor: a single seed-cell feature is created via `FeatureOperations.CreateNewFeature()`, then grown or trimmed interactively. Edge features can also be created manually, which initializes their `EdgeData` without assigning cells or geometry.

### 1.2 What This System Is NOT

- **Not a physics engine.** All motion is authored (driven by explicit `DriverData` parameters), not emergent. The system computes what motion would be at a given time but does not simulate forces.
- **Not a simulation runner.** The system stores authored state and resolves velocities on demand. There is no time-stepping loop, no integration of positions over time. `FeatureKinematics` exists but its core transform-update method is **not yet implemented** (see §11.1).
- **Not a cell/topology manager.** The topology (hexagonal grid, cell adjacency) is managed by `Basanos.Topology.Runtime`. This system consumes it.
- **Not a renderer.** `FeatureObject` generates Unity meshes but does not implement the shader. The shader is `FeatureCellShader.hlsl` in the `Rendering` assembly.

### 1.3 Relationship to the Simulation

The Features system is the load-bearing layer between planet data authoring and tectonic analysis:
- **Below it**: `PlanetData` (raw material properties per cell) and `Topology` (the mesh)
- **Above it**: `VelocityResolver` (reads feature drivers to compute velocities), `EdgeFailureAnalysis` (reads feature boundaries and velocities to classify tectonic activity), and all editor visualization

Removing this system would eliminate all visual feedback (no feature meshes rendered), all tectonic analysis (no feature polygons to operate on), and all kinematics authoring (no driver features).

---

## 2. Architecture

### 2.1 File Structure

```
Assets/Scripts/Runtime/Features/
├── FeaturesManager.cs               # Singleton — lifecycle, persistence, GameObject management
├── FeatureObject.cs                 # MonoBehaviour — mesh generation and rendering per feature
├── PlanetDataFeatureConverter.cs    # Converts PlanetDataStore → List<Feature>
├── Analysis/
│   ├── AnalysisInfrastructure.cs    # Shared analysis metadata, context, contracts, and runner
│   └── AnalysisVisualizationInfrastructure.cs # Shared visualization context and ExecuteAlways host
├── Data/
│   ├── Feature.cs                   # Core data model (geometry + hierarchy + drivers)
│   ├── FeatureType.cs               # Enum of all feature types + extension methods
│   ├── DriverData.cs                # Abstract DriverData + all four concrete driver types
│   ├── FeaturesData.cs              # ScriptableObject persistence container
│   ├── FeatureDataCache.cs          # Static cache: cells, boundary, materials, area
│   └── FeatureCompute.cs            # Pure computation functions (cache-bypass)
├── Timeline/
│   ├── Timeline.cs                  # Singleton — global time state and event
│   ├── TemporalRange.cs             # Struct [StartTimestamp, EndTimestamp] in Ma
│   └── TemporalState.cs             # Enum: NonExistent | Active
├── Kinematics/
│   ├── FeatureKinematics.cs         # MonoBehaviour on FeatureObjects — transform rotation (NOT IMPLEMENTED)
│   ├── SphericalRotation.cs         # Axis-angle rotation utilities for polygon points
│   ├── Drivers/
│   │   └── VelocityResolver.cs      # Resolves per-cell velocities from all driver features
│   ├── Renderer/                    # Kinematics visualization builders (arrows, circles, etc.)
│   └── Analysis/
│       └── EdgeFailure/             # Edge failure analysis (Rift/Thrust/Transform classification)
└── Tectonics/
    ├── TectonicsGenerator.cs        # Initial tectonics plate/feature generation
    ├── TectonicsState.cs            # State for tectonics results
    └── ...                          # Supporting types

Assets/Editor/Features/FeatureToolsWindow/
├── FeatureToolsWindow.cs            # Main window (OnGUI, lifecycle, subduction capture)
├── FeatureToolsWindow.FeatureList.cs # Hierarchy tree, creation buttons, reorder UI
├── FeatureToolsWindow.GeometryFeatures.cs # Geometry inspector, grow/shrink tools
├── FeatureToolsWindow.Drivers.cs    # Driver editing UI
├── FeatureToolsWindow.PlanetData.cs # Planet data import section
├── FeatureToolsWindow.Timeline.cs   # Timeline slider
├── FeatureToolsWindow.Selection.cs  # Selection info
├── FeatureToolsWindow.Helpers.cs    # Shared helpers
├── FeatureOperations.cs             # Static: create, grow, shrink, polygon update
└── Core/
    └── FeatureToolsWindowState.cs   # SessionState-persisted UI state container
```

### 2.2 Assembly

**Runtime assembly:** `Basanos.Runtime` (`Assets/Scripts/Runtime/Basanos.Runtime.asmdef`)
**Editor assembly:** `Basanos.Editor` (`Assets/Editor/Basanos.Editor.asmdef`)
**Editor only:** Runtime classes are all runtime. Editor classes are editor-only.

**Runtime assembly dependencies:**
- `Basanos.Utilities` — `Double3`, `Rotation`, spherical geometry, `Earth` constants
- `Basanos.Topology.Runtime` — `Dual`, `CellCollection`, `Builder`, `Cell`, `Primal`
- `Basanos.Interaction.Runtime` — none in runtime Features; only in Editor layer

**Assemblies that depend on `Basanos.Runtime`:**
- `Basanos.Editor` — all editor windows
- `Basanos.Interaction.Runtime` — `InteractionController` selects Feature objects
- `Rendering` — shader/color systems reference `PlanetSettings`, `CellColor`

**Assembly constraint:** Runtime Features code **cannot** reference `Basanos.Editor`. All editor-only code is guarded with `#if UNITY_EDITOR`.

### 2.3 Class Relationships

```
PlanetDataStore ──────────► PlanetDataFeatureConverter
                                    │ creates List<Feature>
                                    ▼
FeatureOperations ──────────► FeaturesManager (singleton MonoBehaviour)
                                    │ owns
                                    ├── List<Feature> _runtimeFeatures   (root features)
                                    │     └── Feature.Children             (recursive)
                                    │
                                    ├── Dictionary<id, GameObject>        (active GameObjects)
                                    │     └── FeatureObject (MonoBehaviour)
                                    │           ├── uses → FeatureDataCache
                                    │           ├── has → FeatureKinematics (component)
                                    │           └── generates → Unity Mesh
                                    │
                                    └── persists to → FeaturesData (ScriptableObject)
                                                         └── _features: List<Feature>

Feature (data model)
├── ID: string (GUID)
├── Type: FeatureType
├── SphericalPolygons: List<List<Double3>>
├── TemporalRange: [Start, End] Ma
├── Children: List<Feature>          [NonSerialized, rebuilt by OnAfterDeserialize]
├── _serializedChildren: List<Feature>  [SerializeField, actual serialized form]
├── DriverData: DriverData            [SerializeReference, polymorphic]
│     ├── RotationalAxisDriverData
│     ├── PointDriverData
│     ├── TrenchDriverData
│     └── SubductionZoneDriverData
└── EdgeData: EdgeFeatureData         [SerializeReference, polymorphic]
      ├── RiftZoneData
      ├── TransformFaultData
      └── SubductionZoneData

FeatureDataCache (static)
├── _cache: Dict<featureID, FeatureCacheEntry>
│     └── FeatureCacheEntry { CellCollection, Boundary, MaterialMap, AreaKm2, Resolution }
└── _dirtyFlags: Dict<featureID, FeatureCacheFlags>

Timeline (singleton MonoBehaviour)
└── CurrentTime: double (Ma) → fires OnTimeChanged
```

### 2.4 Partial Class Organization (FeatureToolsWindow)

| File | Responsibility |
|------|----------------|
| `FeatureToolsWindow.cs` | `OnEnable`/`OnDisable`, `OnGUI` orchestration, subduction point-capture state machine, `OnSceneGUI` highlight |
| `FeatureToolsWindow.FeatureList.cs` | Hierarchy tree drawing, feature creation buttons, reorder/parent UI |
| `FeatureToolsWindow.GeometryFeatures.cs` | Geometry inspector, grow/shrink ring/selection tools |
| `FeatureToolsWindow.Drivers.cs` | Driver list and type-specific editing UI |
| `FeatureToolsWindow.PlanetData.cs` | Planet data import section, mesh mode batch tools |
| `FeatureToolsWindow.Timeline.cs` | Timeline slider, temporal range editing |
| `FeatureToolsWindow.Selection.cs` | Current selection info display |
| `FeatureToolsWindow.Helpers.cs` | `IsGeometryFeature`, `AutoFindInteractionTargets`, event subscription |

---

## 3. Data Models

### 3.1 `Feature` — `Assets/Scripts/Runtime/Features/Data/Feature.cs`

_Last updated: 2026-02-24 (Phase 6, feature-tools-v2.1)_

**Type:** `class`
**Namespace:** `Basanos.Runtime.Features.Data`
**Serializable:** Yes (`[Serializable]`)
**Implements:** `ISerializationCallbackReceiver`

#### Fields

| Field | Type | Serialized | Default | Description |
|-------|------|------------|---------|-------------|
| `ID` | `string` | `[SerializeField]` (public) | New GUID | Unique identifier. Auto-generated by default constructor. |
| `ParentID` | `string` | `[SerializeField]` (public) | `null` | Parent feature's ID. `null`/empty = root feature. Set by `AddChild()`. |
| `FillColor` | `Color` | `[SerializeField]` (public) | `Color.gray` | Fill color for cells (was VisualColor, migrated via FormerlySerializedAs). |
| `UseFillColor` | `bool` | `[SerializeField]` (public) | `true` | False = no fill rendered ("None"). |
| `BorderColor` | `Color` | `[SerializeField]` (public) | `Color.black` | Per-feature border band color (was hardcoded black). |
| `UseBorderColor` | `bool` | `[SerializeField]` (public) | `true` | False = no border band rendered ("None"). |
| `BorderContourMode` | `FeatureBorderContourMode` | `[SerializeField]` (public) | `Inner` | Selects which part of the resolved boundary corridor is rendered for the feature border: `Inner`, `Centre`, or `Outer`. |
| `Type` | `FeatureType` | `[SerializeField]` (public) | `FeatureType.Craton` | Determines geometry/container/driver behavior. |
| `SphericalPolygons` | `List<List<Double3>>` | via callbacks (see below) | empty | Boundary polygon(s) as normalized 3D cartesian vectors. Multiple polygons for fragmented features. |
| `TemporalRange` | `TemporalRange` | `[SerializeField]` (public) | `default` | [StartTimestamp, EndTimestamp] in Ma. |
| `SeedCell` | `int` | `[SerializeField]` (public) | `-1` | Reserved for future Plate seed growth; not actively used by current code. |
| `UsePlanetSettings` | `bool` | `[SerializeField]` (public) | `false` | When `true`, inherits `CellColorMode`/`EdgeColorMode` from `PlanetSettings`. |
| `CellColorMode` | `PlanetMeshSettings.CellColorMode` | `[SerializeField]` (public) | `Features` | Per-feature color mode override. |
| `EdgeColorMode` | `PlanetMeshSettings.EdgeColorMode` | `[SerializeField]` (public) | `SameAsCell` | Per-feature edge color mode override. |
| `PerimeterRibbonWidthFraction` | `float` | `[SerializeField]` (public) | `0.2f` | Display/readability width of the authored feature perimeter ribbon as a fraction of current cell size. `[Range(0.01, 0.5)]`. Internal directed edge-band count and per-band width are now shared `VisualizationSettings` controls, not per-feature authored state. |
| `Children` | `List<Feature>` | `[NonSerialized]` | new list | Runtime child list. **Not directly serialized.** Populated from `_serializedChildren` in `OnAfterDeserialize`. |
| `_serializedChildren` | `List<Feature>` | `[SerializeField]` private | new list | Serialized form of children. Unity handles nested `Feature` serialization directly. |
| `_serializedPolygonVertices` | `List<Double3>` | `[SerializeField, HideInInspector]` private | new list | Flattened polygon vertices. |
| `_serializedPolygonLengths` | `List<int>` | `[SerializeField, HideInInspector]` private | new list | Length of each polygon in the flattened list. |
| `DriverData` | `DriverData` | `[SerializeReference]` public | `null` | Polymorphic driver-specific data. `[SerializeReference]` is required for polymorphic Unity serialization (stores type info). Only valid when `Type.IsDriver()`. |
| `EdgeData` | `EdgeFeatureData` | `[SerializeReference]` public | `null` | Polymorphic edge-specific data. Valid when `Type.IsEdgeFeature()`. |

#### Properties

| Property | Type | Get/Set | Description |
|----------|------|---------|-------------|
| `IsDriver` | `bool` | `{ get; }` | `Type.IsDriver()` |
| `HasGeometry` | `bool` | `{ get; }` | `Type.HasGeometry()` — Craton/ContinentalCrust/OceanicCrust |
| `HasDriverChildren` | `bool` | `{ get; }` | `Children.Exists(c => c.IsDriver)` |
| `IsContainer` | `bool` | `{ get; }` | `Type.IsContainer()` — only Plate |
| `IsEdgeFeature` | `bool` | `{ get; }` | `Type.IsEdgeFeature()` |
| `IsKinematicEdgeFeature` | `bool` | `{ get; }` | `Type.IsKinematicEdgeFeature()` |
| `HasDriverData` | `bool` | `{ get; }` | `DriverData != null && IsDriver` |
| `HasEdgeData` | `bool` | `{ get; }` | `EdgeData != null && IsEdgeFeature` |

#### Methods

| Method | Signature | Description |
|--------|-----------|-------------|
| `AddChild` | `void AddChild(Feature child)` | Sets `child.ParentID = this.ID`, adds to `Children` if not already present. |
| `RemoveChild` | `bool RemoveChild(string childID)` | Removes child by ID. Returns true if removed. |
| `GetChild` | `Feature GetChild(string childID)` | Finds direct child by ID. Returns null if not found. |
| `GetDriverChildren` | `List<Feature> GetDriverChildren()` | All direct children with `IsDriver == true`. |
| `GetGeometryChildren` | `List<Feature> GetGeometryChildren()` | All direct children with `HasGeometry == true`. |
| `GetAllDescendants` | `List<Feature> GetAllDescendants()` | Recursive DFS collection of all descendants. |
| `GetAllDriversInSubtree` | `List<Feature> GetAllDriversInSubtree()` | All driver-type features in subtree (including self if driver). |

#### Constructors

| Constructor | Used For |
|-------------|----------|
| `Feature()` | Default — auto-generates GUID, `Type = Craton`, empty polygons. Used by C# object initializer syntax (e.g., in `PlanetDataFeatureConverter`). |
| `Feature(id, type, polygon, temporalRange, color)` | Geometry features with one polygon. |
| `Feature(id, driverType, driverData, temporalRange)` | Driver features. Validates `driverType.IsDriver()`. |
| `Feature(id, name, temporalRange, color)` | Container (Plate) features. Hardcodes `Type = Plate`. |

#### Serialization Callbacks (`ISerializationCallbackReceiver`)

**`OnBeforeSerialize` (line 285):**
```csharp
// Copies Children to _serializedChildren (Unity serializes Feature list natively)
// Flattens SphericalPolygons (List<List<Double3>>) into:
//   _serializedPolygonVertices: all vertices concatenated
//   _serializedPolygonLengths:  count per polygon
// WHY: Unity cannot serialize nested generic lists (List<List<T>>).
//      The flattened parallel arrays ARE serializable.
```

**`OnAfterDeserialize` (line 304):**
```csharp
// Restores Children from _serializedChildren
// Reconstructs SphericalPolygons from the flattened arrays
// Also: ensures all Children have correct ParentID = this.ID
// WHY: The children's ParentID must match this feature's ID after reload.
//      Without this fixup, ParentID could be stale after a feature rename.
```

> ⚠️ **Critical:** `OnAfterDeserialize` is called during Unity's deserialization pass, which happens **before** the full object graph is reconstructed. `Children` populated here are valid object references because Unity processes the entire ScriptableObject tree, but external lookups (e.g., `FeaturesManager.FindFeatureById`) should not be called here.

#### Design Notes

- `SphericalPolygons` is a list of polygons, not a single polygon, to support **fragmented features** (a landmass split by an ocean that later rejoins). This is why `FeatureCompute.ComputeCellCollection` unions cells from all polygons.
- `Children` being `[NonSerialized]` while `_serializedChildren` is `[SerializeField]` is an intentional double-field pattern: the runtime field is the working list; the serialized field is the persisted snapshot.
- `[SerializeReference]` on `DriverData` is mandatory for polymorphism. Without it, Unity would serialize all derived types as the base `DriverData` type, losing derived fields entirely.

---

### 3.2 `FeatureType` — `Assets/Scripts/Runtime/Features/Data/FeatureType.cs`

_Last updated: 2026-02-23 (Phase 1, remove-subduction-zone-driver-refs)_

**Type:** `enum`
**Namespace:** `Basanos.Runtime.Planet`

| Value | Category | Has Geometry | Has FeatureObject | DriverData/EdgeData Required |
|-------|----------|-------------|-------------------|------------------------------|
| `Craton` | Geometry | ✓ | ✓ (when active) | ✗ |
| `ContinentalCrust` | Geometry | ✓ | ✓ (when active) | ✗ |
| `OceanicCrust` | Geometry | ✓ | ✓ (when active) | ✗ |
| `Plate` | Container | ✗ | ✗ | ✗ |
| `RiftZone` | Edge | ✗ | ✗ | `RiftZoneData` |
| `SubductionZone` | Edge | ✗ | ✗ | `SubductionZoneData` |
| `TransformFault` | Edge | ✗ | ✗ | `TransformFaultData` |
| `RotationalAxisDriver` | Driver | ✗ | ✗ | `RotationalAxisDriverData` |
| `PointVelocityDriver` | Driver | ✗ | ✗ | `PointDriverData` |
| `TrenchVelocityDriver` | Driver | ✗ | ✗ | `TrenchDriverData` |

Extension methods on `FeatureType` (all in `FeatureTypeExtensions`):
- `IsDriver()` — true for the 3 driver types
- `HasGeometry()` — true for Craton, ContinentalCrust, OceanicCrust
- `IsContainer()` — true only for Plate
- `IsEdgeFeature()` — true for RiftZone, SubductionZone, TransformFault
- `IsKinematicEdgeFeature()` — true for SubductionZone

---

### 3.3 `DriverData` Hierarchy — `Assets/Scripts/Runtime/Features/Data/DriverData.cs`

**Base class:** `DriverData` (abstract, `[Serializable]`)

| Field | Type | Description |
|-------|------|-------------|
| `Color` | `Color` | Visualization color (markers, arcs) |
| `IsPreviewVisible` | `bool` | Whether editor preview is shown |
| `PropagationDirection` | `ForcePropagationDirection` | Which hierarchy members this driver affects. Default: `Sideways`. |

Abstract methods: `GetRotationAxis(Double3 referencePoint)`, `GetVelocity() → double` (cm/y)

#### `RotationalAxisDriverData`

| Field | Type | Description |
|-------|------|-------------|
| `Axis` | `Double3` | Euler pole (normalized). Right-hand rule rotation. |
| `Velocity` | `double` | cm/y. Applied as angular velocity: `rad/My = cm/y / Earth.RadiusCm`. |

**GetRotationAxis:** Returns `Axis` (constant, ignores `referencePoint`).

#### `PointDriverData`

| Field | Type | Description |
|-------|------|-------------|
| `AnchorPoint` | `Double3` | Normalized anchor on sphere. |
| `Velocity` | `double` | cm/y. Positive = away from anchor, negative = toward. |

**GetRotationAxis:** `Cross(referencePoint, AnchorPoint)` — creates a local rotation axis perpendicular to both. Handles the degenerate (collinear) case by finding a perpendicular vector.

#### `TrenchDriverData`

| Field | Type | Description |
|-------|------|-------------|
| `Points` | `List<Double3>` | Ordered polyline points on sphere (normalized). |
| `Velocity` | `double` | cm/y magnitude. |

Key methods:
- `GetTractionDirection(Double3 cellPosition, int samplesPerSegment = 8)`: Samples each polyline segment at `samplesPerSegment+1` positions, weights each sample by `1/distance²`, returns normalized weighted-sum direction vector. O(n × samplesPerSegment) where n = segment count.
- `GetDistanceToTrench(Double3 cellPosition)`: Min great-circle distance to any point on polyline.
- `GetClosestPointOnTrench(Double3 cellPosition)`: Nearest point on the polyline arcs.

**Properties:** `SegmentCount`, `StartPoint`, `EndPoint`, `Midpoint`, `TotalArcLengthRadians`, `GetSegmentArcLength(int)`.

#### `SubductionZoneDriverData`

The most complex driver. Models a two-sided tectonic boundary with convergence, rollback (back-arc extension), and trench-parallel shear.

| Field | Type | Description |
|-------|------|-------------|
| `TrenchPoints` | `List<Double3>` | Polyline of the trench trace. |
| `Closed` | `bool` | Whether the polyline is a closed loop. |
| `IsLeftSideSubducting` | `bool` | Which plate subducts. |
| `ConvergenceRate` | `double` | cm/y total closure. |
| `RollbackRate` | `double` | cm/y back-arc extension (overriding side only). |
| `TrenchParallelRate` | `double` | cm/y along-strike component. |
| `OverridingCompressionCoupling` | `double` | 0–1. What fraction of downgoing slab-pull closure is transmitted into overriding-side trenchward compression. |
| `InfluenceWidth` | `double` | Gaussian falloff width (radians). |
| `MaxInfluence` | `double` | Hard cutoff (radians). |
| `OverridingPlateID` | `string` | Optional reference to overriding plate feature ID. |

Key method: `GetVelocityAtPoint(Double3 position)`: Computes convergence + rollback + shear vectors, weights by `GetFalloffWeight(position)`, returns summed tangent-projected velocity.

#### `ForcePropagationDirection`

```csharp
[Flags]
public enum ForcePropagationDirection {
    None = 0,
    Upwards = 1 << 0,     // Affects ancestors
    Downwards = 1 << 1,   // Affects descendants
    Sideways = 1 << 2,    // Affects siblings (default)
    All = Upwards | Downwards | Sideways,
    SiblingsAndDescendants = Sideways | Downwards,
    SiblingsAndAncestors = Sideways | Upwards
}
```

---

### 3.4 `EdgeFeatureData` Hierarchy — `Assets/Scripts/Runtime/Features/Data/EdgeFeatureData.cs`

_Last updated: 2026-05-05 (control-point curvature for edge polylines)_

**Base class:** `EdgeFeatureData` (abstract, `[Serializable]`)

| Field | Type | Description |
|-------|------|-------------|
| `PolylinePoints` | `List<EdgePolylinePoint>` | Canonical authored guide polyline. Every point stores a snapped cell-centre position plus point-kind metadata; anchored points also store anchored-boundary metadata. |
| `Points` | `List<Double3>` | Legacy authored-point list kept only as a migration snapshot while older assets are resaved. |
| `Closed` | `bool` | Whether the polyline is a closed loop. |
| `PlateAID` | `string` | ID of the first referenced Plate feature. |
| `PlateBID` | `string` | ID of the second referenced Plate feature. |
| `IsPreviewVisible` | `bool` | Whether editor preview is shown. |
| `AnchorFeatureID` | `string` | Shared geometry feature whose perimeter any anchored polyline points follow. Empty means all points behave as free snapped cell centres. |
| `AnchorMarginKm` | `double` | Global physical offset distance in km used by anchored points unless a point opts into a local override. |
| `AnchorCellIndices` | `List<int>` | Legacy anchored boundary-cell list kept only for migration from older whole-feature anchor data. |
| `AnchorPointUsesLocalMargin` | `List<bool>` | Legacy local-margin override flags kept only for migration. |
| `AnchorPointMarginKm` | `List<double>` | Legacy local-margin override values kept only for migration. |
| `AnchorResolution` | `int` | Resolution at which legacy anchor indices were authored; also updated when anchored points are remapped across resolutions. |

> `IsAnchorMode` - `true` when `AnchorFeatureID` is non-null/non-empty and at least one authored `PolylinePoint` is anchored.

#### Point-Kind Behavior
`EdgePolylinePoint.Kind` is now a three-state authored contract:
1. `Free` points snap to any cell centre and lie directly on the realized path.
2. `Anchored` points snap to eligible perimeter cells on the shared `AnchorFeatureID` feature and may carry local margin overrides.
3. `Control` points snap like free points, but they are guide-only curvature controls and are not guaranteed to lie on the final realized path.

When `IsAnchorMode` is true, anchored endpoint support still resolves from the shared anchor feature perimeter and any effective physical margin in km. The shared resolver now owns the effective path for both anchored and control-aware spans:
1. Anchored-anchored spans walk the shared ordered perimeter between anchored cells and apply effective margin km along that walk.
2. Free-free spans use shortest A* cell-centre walks.
3. Mixed anchored/free spans are directional and obey the authored starting point.
4. Any run `A -> control... -> B` becomes one spherical Bezier guide span between the two non-control endpoints, then gets sampled, snapped back to nearest cells, deduped, and A*-stitched so the final path remains on grid topology.
5. Anchored curved spans use the same anchored endpoint support space as linear anchored spans. For subduction this means `Centre`, `Inner`, and `Outer` still affect anchored endpoint support even when the curved interior leaves the anchor corridor.

A ghost render (30% alpha) shows the unoffset boundary positions when any effective margin is greater than 0.

The margin values are product-facing physical distances. Cell-growth rings are an implementation approximation and change with the active mesh resolution. Rendering, resolved trench-side geology, and direct applied-motion sampling all use the shared anchor-polyline resolver so subduction-zone trench readouts follow the same locally offset path shown in the Scene view.

On `PlanetSettings.OnResolutionChanged`, `FeaturesManager.HandleResolutionChanged` remaps `AnchorCellIndices` from `AnchorResolution` to the new resolution via nearest-cell lookup.

**2026-05 mixed/control-point update:** the canonical data model is now `PolylinePoints : List<EdgePolylinePoint>`, not the older whole-feature `Points + AnchorCellIndices` split. Each point stores a snapped `CellCentre`, an explicit `Kind` (`Free`, `Anchored`, or `Control`), `AnchorCellIndex` when anchored, and optional `UseLocalMargin` / `LocalMarginKm` override. The legacy `Points`, `AnchorCellIndices`, `AnchorPointUsesLocalMargin`, `AnchorPointMarginKm`, and shared `AnchorContour` fields remain serialized only as migration inputs while older assets are resaved.

In the mixed/control model, every authored point snaps to a cell centre. Free-free spans still route by A* cell-centre walks. Anchored-anchored spans walk the shared anchor-feature perimeter between anchored perimeter cells and apply physical margin km along that walk. Mixed spans are directional and obey the starting point of the authored segment: free-anchored spans route by cell-centre walk to the anchored endpoint's mapped perimeter support and then bridge onto the anchored contour support, while anchored-free spans follow the ordered perimeter first, leave at the active traced-perimeter cell nearest the free endpoint, and only then continue by shortest cell-centre path. Control-point runs `A -> control... -> B` use one spherical Bezier guide curve between the non-control endpoints, then realize that curve back onto the grid by dense sampling, nearest-cell snapping, duplicate removal, and A* stitching between successive sampled cells. Resolution changes now re-snap free and control points to the nearest current-resolution cell centre and remap anchored points to the nearest current-resolution perimeter cell on the shared anchor feature.

#### `RiftZoneData` and `TransformFaultData`
Empty subclasses of `EdgeFeatureData`. Used as annotation-only tectonic boundaries with no kinematic forces. Edge features can now be created as child features (not only root-level) via FeatureToolsWindow.

#### `SubductionZoneData`
Replaces `SubductionZoneDriverData`. Convergent boundary that also acts as a kinematic driver.
- `PlateAID` = subducting plate ID. 
- `PlateBID` = overriding plate ID.
- `ContourMode` (`AnchorContourMode`) is now a subduction-zone attribute. `Centre`, `Inner`, and `Outer` affect only anchored or mixed subduction spans; rift zones and transform faults always use centre support for anchored spans.

The fields and geometry helpers are identical to `SubductionZoneDriverData`.

---

### 3.5 `FeaturesData` — `Assets/Scripts/Runtime/Features/Data/FeaturesData.cs`

**Type:** `ScriptableObject`
**Asset path:** `Assets/Settings/FeaturesData.asset`

Stores the canonical list of root features. Children are embedded within Feature.Children (serialized recursively).

| Field | Type | Description |
|-------|------|-------------|
| `_features` | `List<Feature>` | `[SerializeField]` list of **root-level** features only. Children embedded in Feature. |

Methods: `AddFeature`, `RemoveFeature(string id)`, `ClearFeatures`, `GetFeature(string id)`, `HasFeature(string id)`.

> ⚠️ **`GetFeature(id)` only searches root features** via `List.Find`. It does NOT recurse into children. To find a feature anywhere in the hierarchy use `FeaturesManager.FindFeatureById(id)` which does recursive search.

---

### 3.5 `FeaturesManager` — `Assets/Scripts/Runtime/Features/FeaturesManager.cs`

**Type:** `MonoBehaviour`, singleton
**Namespace:** `Basanos.Runtime.Planet`

**Singleton pattern:** `Instance` getter checks `_instance` (static field), then `FindObjectOfType`, then creates new GameObject. This means **accessing `FeaturesManager.Instance` in editor code when no manager exists in the scene will create one** without a `_featuresData` reference assigned.

#### Key Fields

| Field | Type | Serialized | Description |
|-------|------|------------|-------------|
| `_featuresData` | `FeaturesData` | `[SerializeField]` | The asset reference. Must be assigned in Inspector. |
| `_runtimeFeatures` | `List<Feature>` | private (not serialized) | Working list of root features. In editor mode = same reference as `_featuresData.Features`. In play mode = deep copy. |
| `_activeFeatureObjects` | `Dictionary<string, GameObject>` | private | Maps featureID → active FeatureObject GameObject. |

#### Lifecycle

```
Awake:
  LoadFeatures()          → populate _runtimeFeatures
  DestroyAllFeatureObjects() → clear existing GameObjects (handles domain reload)
  _isInitialized = true
  UpdateActiveFeatures()  → create FeatureObject GameObjects for active geometry features
  UpdateAllKinematics()

OnEnable:
  Subscribe to Timeline.Instance.OnTimeChanged
  Subscribe to VisualizationSettings.OnProjectionChanged
  Subscribe to VisualizationSettings.OnCentralMeridianChanged

OnDisable:
  Unsubscribe all

OnApplicationQuit / OnApplicationPause:
  SaveFeatures()
```

#### Persistence Mode Matrix

| Context | Load Source | Save Target | Is Deep Copy? |
|---------|------------|-------------|---------------|
| Editor mode | `_featuresData.Features` (direct reference) | `FeaturesData` ScriptableObject | No — `_runtimeFeatures IS _featuresData.Features` |
| Play mode (Editor) | Deep copy of `_featuresData.Features` | JSON at `persistentDataPath/features.json` | Yes |
| Standalone build | JSON (if exists) or deep copy of `_featuresData` | JSON at `persistentDataPath/features.json` | Yes |

> ⚠️ **In editor mode, `_runtimeFeatures` is the same list object as `_featuresData.Features`.** This means any mutation to `_runtimeFeatures` directly mutates the ScriptableObject. Call `MarkDirty()` / `EditorUtility.SetDirty(_featuresData)` after any mutation to ensure Unity serializes the change.

#### Key Methods

| Method | Description |
|--------|-------------|
| `AddFeature(Feature)` | Adds to `_runtimeFeatures`. Calls `MarkDirty()`, `UpdateActiveFeatures()`. |
| `AddChildFeature(parent, child)` | Calls `parent.AddChild(child)`, then `MarkDirty()`, `UpdateActiveFeatures()`. |
| `RemoveFeature(string id)` | Removes from root list or parent's children. Destroys GameObject, removes cache, fires `OnFeatureRemoved`. |
| `ClearFeatures()` | Destroys all GameObjects, clears `_runtimeFeatures`, calls `FeatureDataCache.InvalidateAll()`. |
| `NotifyFeatureModified(string id)` | Marks all cache dirty, then calls `UpdateFeatureVisualization()`. Use this after editing feature data or anything else that changes cached border/cell inputs. |
| `UpdateFeatureVisualization(string id)` | If active: calls `FeatureObject.UpdateVisualization()`. If not active: calls `CreateFeatureObject()`. Use this for visualization-setting changes that keep the feature footprint unchanged. |
| `SetParent(child, newParent)` | Moves feature in hierarchy. Handles both root→child and child→child transfers. |
| `FindFeatureById(string id)` | Recursive DFS search through entire hierarchy. |
| `GetFeaturesInLayerOrder()` | Returns geometry features in render-layer order (post-order DFS: children first). |
| `UpdateFeatureLayerScales()` | Sets GameObject scales/Z-positions for render layering based on order. |
| `EditorRebuildFeatures()` | Called after domain reload. Re-loads, re-creates all GameObjects. |

#### Domain Reload Handler

`FeaturesManagerEditorReloadHandler` (`[InitializeOnLoad]`) subscribes to `EditorApplication.delayCall`. On reload:
1. `FindObjectsByType<FeaturesManager>()` — finds existing manager in scene
2. Calls `manager.EditorRebuildFeatures()` — reloads features and recreates GameObjects
3. Fires `FeaturesManager.OnFeaturesRecreated` static event

The `delayCall` defers until after Unity's reload is complete. Not using it would cause issues with half-reconstructed objects.

---

### 3.6 `FeatureDataCache` — `Assets/Scripts/Runtime/Features/Data/FeatureDataCache.cs`

**Type:** `static class`
**Namespace:** `Basanos.Runtime.Features.Data`

Caches computed spatial data per feature. The static constructor subscribes to `PlanetSettings.OnResolutionChanged` to call `InvalidateAll()`.

#### Cache Flags

```csharp
[Flags]
public enum FeatureCacheFlags {
    None = 0,
    Cells = 1 << 0,       // CellCollection
    Boundary = 1 << 1,    // List<int> boundary cells
    MaterialMap = 1 << 2, // Dictionary<cellIndex, MaterialData>
    Area = 1 << 3,        // double AreaKm2
    All = Cells | Boundary | MaterialMap | Area
}
```

**Dirty cascade rule:** Marking `Cells` dirty **automatically also marks** `Boundary` and `Area` dirty (line 150). `MaterialMap` is NOT auto-dirtied with Cells and must be explicitly marked.

#### Cache Entry

```csharp
public class FeatureCacheEntry {
    public CellCollection CellCollection;      // Set of cell indices + live CellCollection.Boundary field
    public List<int> Boundary;                 // Current single-loop convenience cache (selected from canonical TraceOrderedBoundary() loop data)
    public Dictionary<int, MaterialData> MaterialMap; // Cell → material properties
    public double AreaKm2;                     // Derived from cell count
    public int Resolution;                     // Stored to detect resolution change
}
```

#### Resolution Invalidation

`GetOrCreateEntry()` checks `entry.Resolution != resolution`. If the resolution has changed (even by one level), the entry is replaced with a fresh one and `MarkAllDirty` is called. This is a per-entry check that catches cases where `OnResolutionChanged` was missed (e.g., a new feature added after the event fired).

---

### 3.7 `PlanetDataFeatureConverter` — `Assets/Scripts/Runtime/Features/PlanetDataFeatureConverter.cs`

**Type:** `static class`
**Namespace:** `Basanos.Runtime.Planet`

Converts `PlanetDataStore` (cell index → `MaterialData` map) into `Feature` objects.

**Input:** `PlanetDataStore` with `HasData == true`, plus `ConversionOptions { TimelineStart, TimelineDuration }`.

**Output:** `ConversionResult { TotalFeaturesCreated, CratonFeaturesCreated, ContinentalFeaturesCreated, CratonCellCount, ContinentalCellCount, OceanicCellCount, List<Feature> CreatedFeatures }`.

> **OceanicCrust features are not created by design.** The converter identifies oceanic cells and reports `OceanicCellCount` for informational purposes, but no `OceanicCrust` features are produced. This is intentional — see §11.2.

> ⚠️ **Craton and ContinentalCrust features OVERLAP spatially.** Craton features cover craton cells only. ContinentalCrust features cover ALL continental cells (including craton cells). This is intentional: cratons are visually overlaid on top of their host continental crust mass, and the layer ordering system ensures cratons render above continental.

---

### 3.8 `Timeline` — `Assets/Scripts/Runtime/Features/Timeline/Timeline.cs`

**Type:** `MonoBehaviour`, singleton
**Namespace:** `Basanos.Runtime.Features.Timeline`

| Field | Type | Description |
|-------|------|-------------|
| `_currentTime` | `double` | Current geological time in **Ma (millions of years ago)**. |

`CurrentTime` setter fires `OnTimeChanged` event only if the value actually changes (epsilon comparison). `SetTimeSilent(time)` changes the value without firing the event.

> **Intended time convention:** `StartTimestamp` = when the feature **formed** (geologically older = **larger** Ma). `EndTimestamp` = when the feature **ceased to exist** (geologically younger = **smaller** Ma). Example: a craton that formed 2000 Ma ago and was destroyed 500 Ma ago → `[2000, 500]`.
>
> ⚠️ **`IsActiveAtTime` is BUGGY for this convention.** The current implementation (`t >= Start && t <= End`) can **never** return true when Start > End. For a feature `[2000, 500]`, `IsActiveAtTime(1000)` evaluates `1000 >= 2000` = false — the craton appears non-existent at 1000 Ma even though it should be active. The correct implementation for the stated convention is `time >= EndTimestamp && time <= StartTimestamp`. See §11.1.
>
> **Practical workaround currently in use:** `PlanetDataFeatureConverter` creates features as `[TimelineStart, TimelineStart + 1000]` (Start < End, i.e., Start is the more recent boundary). This makes `IsActiveAtTime` work numerically, but the semantic meaning of Start/End is reversed from the intended convention. Features are active when the timeline is scrubbed between the two values regardless of which is "older."

---

## 4. How It Works

### 4.1 Feature Creation from Planet Data

_Last updated: 2026-02-24 (Phase 2, feature-tools-v2.1.3)_

**The primary authoring workflow.** Triggered by user pressing "Create Features from Planet Data" in the Feature Tools window.

**Entry point:** `FeatureToolsWindow.PlanetData.cs:CreateFeaturesFromPlanetData()` (line 150)

```
User assigns PlanetDataStore in "Planet Data" section of Feature Tools window
    │
    ▼
FeatureToolsWindow: validates PlanetDataStore.HasData and FeaturesManager presence
    │
    ▼
PlanetDataFeatureConverter.CreateFeaturesFromPlanetData(store, options):
    │
    ├── 1. GetAllData() from store → Dict<cellIndex, MaterialData>
    │
    ├── 2. Partition cells:
    │      allContinentalCells = { cells where CrustalBasement == Continental }
    │      cratonCells = { cells where IsCraton == true } ⊆ allContinentalCells
    │      (OceanicCrust cells: counted but not converted)
    │
    ├── 3. For cratonCells:
    │      CellCollection(dual, cratonCells)
    │        .GetConnectedComponents()        → List<HashSet<int>> per connected region
    │      For each component:
    │        subCollection = new CellCollection(dual, component)
    │        subCollection.TraceBoundary()    → ordered boundary cell list
    │        polygon = subCollection.ToPolygon() → List<Double3> (boundary vertex positions)
    │        if polygon.Count < 3: skip
    │        Create Feature { Type=Craton, TemporalRange, FillColor, UseFillColor=true, SphericalPolygons=[polygon] }
    │
    ├── 4. For allContinentalCells (same algorithm, Type=ContinentalCrust):
    │      (includes craton cells — intentional overlap)
    │
    └── 5. Return ConversionResult with created features list + statistics

Back in editor:
    │
    ├── Undo.RecordObject(featuresManager, "Create Features from Planet Data")
    ├── For each created feature: featuresManager.AddFeature(feature)
    │     → _runtimeFeatures.Add(feature)
    │     → MarkDirty() → SaveToScriptableObject() (editor mode)
    │     → UpdateActiveFeatures() → CreateFeatureObject() for each geometry feature active at current time
    │
    ├── EditorUtility.SetDirty(featuresManager)
    ├── SceneView.RepaintAll()
    └── Display dialog with statistics
```

**Key invariants:**
- `dataStore.DataResolution` must match the current planet mesh resolution for cells to align correctly. If they differ, cell indices are valid but may not correspond to the visible mesh.
- Features are created with `TemporalRange = [TimelineStart, TimelineStart + TimelineDuration]`. Default: `[State.TimelineValue, State.TimelineValue + 1000]` Ma. The `TimelineValue` comes from the current timeline slider position.
- Created features are added as **root features** (no parent). To group under a Plate, the user must manually set parents after creation.

---

### 4.2 Manual Feature Creation

_Last updated: 2026-02-24 (Phase 2, feature-tools-v2.1.3)_

**Entry point:** `FeatureOperations.CreateNewFeature(featureType, timelineValue, controller, planetSettings)` (line 27)

```
1. Instantiate Feature with default constructor (auto GUID, Type=featureType)
   Set TemporalRange = [timelineValue, timelineValue + 100.0]
   Set FillColor = GetDefaultColorForType(type), UseFillColor = true

2. If `featureType` is an edge feature:
   Initialize `feature.EdgeData` with a default instance matching the type, add to manager, and return early. Edge features do not use polygons.

3. GetCellFromSelectionOrDefault(controller, planetSettings):
   → If controller.SelectedRegionCells has cells: use first selected cell
   → Else if controller.HoveredRegionCells has cells: use first hovered cell
   → Else: use Vertex.NullIsland(resolution) = cell at lat=0°, lon=0° (prime meridian)

4. Create CellCollection(resolution, cell.Index) — single-cell collection
   TraceBoundary()
   ToPolygon() → single-cell polygon (6 vertices for hexagon, 5 for pentagon)

5. feature.SphericalPolygons = [polygon]
6. featuresManager.AddFeature(feature)
7. Undo.RecordObject(featuresManager, "Create Feature")
```

The resulting feature covers exactly one hexagonal cell. The user then uses `GrowFeatureRing()` or `GrowFromSelection()` to expand it.

**Growing a feature:**

`FeatureOperations.GrowFeatureRing(feature, radius, randomness)`:
1. `FeatureDataCache.GetCellCollection(feature, resolution)` — get current cells (cached)
2. `collection.Grow(radius, FrontierType.Random + randomness)` — expand outward by `radius` rings
3. `TraceBoundary()` → `ToPolygons()` — re-derive polygon from grown cell set
4. `feature.SphericalPolygons = polygons`
5. `FeaturesManager.UpdateFeatureVisualization(feature.ID)` → triggers mesh rebuild

**Shrinking:** `ShrinkFeatureRing` — same pattern but uses `collection.Shrink(...)`.

**Grow/Shrink from selection:** `GrowFromSelection` starts from the user's selected cells, grows them by `radius`, then unions with the existing feature cells.

---

### 4.3 Feature Lifecycle in FeaturesManager

```
Exist in hierarchy
    │
    ▼
Timeline.CurrentTime changes
    │
    ▼
FeaturesManager.HandleTimeChanged(newTime):
    UpdateActiveFeatures():
        For each root feature, recursively:
            if feature.TemporalRange.IsActiveAtTime(currentTime):
                if feature.HasGeometry:
                    if not in _activeFeatureObjects: CreateFeatureObject(feature)
                    mark as active
                recurse into Children
            (else: feature exists in data but has no active GameObject)

        For all active IDs no longer in activeSet: DestroyFeatureObject(id)
        UpdateFeatureLayerScales()

    UpdateAllKinematics(newTime):
        For each active FeatureObject: featureObject.UpdateKinematics(newTime)
        (Currently: FeatureKinematics.CalculateComposedRotation returns identity — NOT IMPLEMENTED)
```

**Non-geometry features (Plate, drivers) never get FeatureObject GameObjects.** Their data is used by `VelocityResolver` directly from the feature tree without needing a scene presence.

---

### 4.4 Mesh Generation Pipeline (FeatureObject)

_Last updated: 2026-02-24 (Phase 6, feature-tools-v2.1)_

**Entry point:** `FeatureObject.GenerateMesh(resolution, sphereRadius)` (approx. line 653)

#### Feature border perimeter contract (Phase 1 cutover target)

- Canonical perimeter data is topology-owned ordered closed boundary loops. Each disconnected exterior or hole loop keeps its own loop identity; projected `Mollweide` split pieces are downstream views, not source truth.
- Contour-corridor ownership is one perimeter loop to one paired outer/inner contour corridor sampled from that same loop. `FeatureBorderContourMode` selects which band of that corridor is rendered (`Inner`, `Centre`, or `Outer`) without changing loop identity.
- Cache and rendering must converge on the same topology result. A future single-loop accessor is allowed only as an explicit selection from canonical loop data; a renderer-local second definition of "boundary" is not.
- `RawPolygons` is now a non-semantic visualization choice. It keeps the same canonical fill answer and feature perimeter ribbon as `Cells`, but omits the internal directed edge bands.

**Mode: `Cells`** (default, produces hexagonal cell grid rendering):

```
Prepass:
  `FeatureDataCache.GetBoundaryLoops(feature, resolution)`
    -> canonical ordered perimeter loops cached per feature/resolution
  `FeatureDataCache.GetPrimaryBoundaryLoop(feature, resolution)`
    -> explicit single-loop convenience selection from that canonical loop ordering

For each cell in CellCollection.Set:

  1. Get cell boundary vertices (5 or 6 points for pentagon/hexagon)
  2. Resolve the shared internal directed edge-band geometry from `VisualizationSettings`:
     rings[0] = boundary vertices
     rings[1..N] = progressively inset rings using the shared per-band width and shared band count

  3. Build EDGE TRIANGLES (per adjacent boundary segment):
     For each boundary edge i, for each ring pair [r, r+1]:
       2 triangles forming a quad: (ring[r][i], ring[r+1][i], ring[r][i+1]),
                                   (ring[r][i+1], ring[r+1][i], ring[r+1][i+1])
       Vertex color alpha = 0 → shader uses _EdgeColor (or per-mode EdgeColorSpec)

  4. Build INNER FILL TRIANGLES (fan from center):
     (Skipped if UseFillColor = false)
     For i = 1..boundaryCount-2:
       Triangle: (ring[InnerEdgeCount][0], ring[InnerEdgeCount][i+1], ring[InnerEdgeCount][i])
       Vertex color alpha = 1.0 → shader uses RGB (from CellColor.Compute)

  5. Build FEATURE BORDER BAND (only when UseBorderColor = true):
     (Skipped if UseBorderColor = false)
     FeatureBorderContourBuilder.BuildBorderBands(...) consumes the cache-backed
     canonical perimeter loops, resolves one contour corridor per selected loop, and
     emits a shared-source border ribbon for the selected BorderContourMode
     (Inner / Centre / Outer)
     Vertex color alpha = 0.5 → shader uses per-feature _BorderColor

Upload: vertices, triangles, colors, normals arrays → Unity Mesh

Mollweide-specific rule:
  VisualizationService.ProjectPolygon(...) returns seam-aware projected pieces.
  FeatureObject preserves each piece's returned vertex order as the canonical winding and
  only normalizes XY-facing orientation for triangulation.
  It must not re-sort projected vertices in 2D before stitching fill or border rings.
  Feature border contour loops must be phase-aligned in spherical space before shared
  sample indices are assigned; otherwise split Mollweide pieces will match the wrong
  inner/outer fragments and most of the ribbon can disappear or self-cross.
  Projected polygon pieces carry source sample indices for cell fills and internal directed
  edge bands. Feature border bands do not project outer and inner contour loops independently:
  they walk paired source contour segments, split those paired segments at shared spherical
  parameters before projection, and emit only non-crossing projected subsegments.
  Antimeridian and pole cuts must be evaluated in the central-meridian-adjusted projection
  frame rather than against the unrotated globe seam.

Current-state border mounting / rendering notes:
  Cache ownership is now explicit. `FeatureDataCache.GetBoundaryLoops(...)` stores the
  canonical ordered perimeter loops, and `GetPrimaryBoundaryLoop(...)` is the explicit
  compatibility selection layer for consumers that still need one loop.
  `FeatureDataCache.GetContourCorridors(...)` now stores the canonical contour corridors
  beside those cached perimeter loops, so feature-border rendering no longer rebuilds
  border ownership locally from `_cellCollection`.
  Border settings (`UseBorderColor`, `BorderColor`, `BorderContourMode`) live on `Feature`
  and are read directly by `FeatureObject`.
  `FeatureObject.BuildExternalBorder(...)` owns border triangle emission for geometry features.
  `FeatureObject` now asks `FeatureDataCache` for the canonical contour corridors and passes
  that cache-backed corridor data into `FeatureBorderContourBuilder`, so the renderer no
  longer teaches a second definition of feature boundary separate from the shared cache
  contract.
  `RawPolygons` mode now reuses the same canonical fill answer and still calls
  `BuildExternalBorder(...)`, so border settings remain visible output there. The only
  semantic difference left is that `RawPolygons` skips the internal directed edge bands.
  Shared visualization refresh ownership is now explicit too: `FeaturesManager` owns
  projection and central-meridian rebuilds through `RefreshAllFeatures()`, while
  `FeatureObject` keeps only its local planet color-mode refresh hook.
  Feature-local transient emphasis is now explicit instead of hidden semantic ownership:
  `FeatureObject` keeps `_transientCellFillColors` and `_transientEdgeColorSpecs` as
  runtime-only overlays layered into its local `GridColorSurfaceState`, so cluster/custom
  emphasis no longer rewrites durable `Feature` color-mode settings and now competes
  against analysis takeover through the same explicit overlay priority contract.
  `CellCollection.TraceContourCorridors()` now derives one paired outer/inner contour corridor
  per canonical perimeter loop, keeps shared source sample indices on both loops, and leaves
  `TraceContour(bool)` as a compatibility flattening for older contour consumers.
  `FeatureBorderContourBuilder` now preserves canonical loop IDs on the rendered border-band
  loops so `Inner`, `Centre`, and `Outer` all stay attached to the same source perimeter
  identity.
  In sphere mode `FeatureObject` stitches those paired spherical contour loops directly. In
  Mollweide it walks the paired outer/inner contour segments in source order, finds projection
  cuts on both sides of the band, splits at the combined spherical parameters, and emits border
  band quads only from non-crossing projected subsegments. Internal hole loops keep their loop
  identity, and antimeridian or pole cuts do not fall back to centroid-directed insetting or
  post-projection piece matching, because those shortcuts can bridge across the `Mollweide`
  map edge or pair the wrong hole fragment.
  Pole-adjacent antimeridian cut points resolve their map-edge side from a local non-pole
  neighbour or segment midpoint before projection, so a contour polyline that touches the pole
  does not arbitrarily flip to the opposite edge of the `Mollweide` ellipse.
  Projected `Mollweide` border-band quads are emitted double-sided because polar-cap loops can
  change apparent winding as they are clipped by the ellipse edge; visibility must not depend on
  which side of the map cut a particular subsegment lands on.
  Feature cell fills and internal directed edge bands in `Mollweide` project the cell boundary
  once through `VisualizationService.ProjectPolygon(...)`, then derive display/readability
  inset rings inside each projected piece in XY. This keeps feature meshes from wrapping a
  triangle or border band across the projection edge when the spherical cell touches the
  antimeridian cut.
  Border triangles are mounted into the same Unity mesh as fill and edge triangles and use
  vertex alpha `0.5`, which `FeatureCellShader.shader` routes to material `_BorderColor`.
  `FeaturesManager.CreateFeatureObject(...)` mounts each geometry feature as its own
  `FeatureObject` GameObject under the manager, and `UpdateFeatureLayerScales()` controls
  overlap ordering through transform scale in sphere view and transform Z in Mollweide.
  The topology owner is now canonical for both phases completed so far: the ordered-boundary
  helpers build deterministic perimeter loops from exposed boundary sides and shared boundary
  vertices, and the contour layer now derives paired corridors directly from those perimeter
  loops instead of from first-admissible edge hops. Shared boundary consumers now either use
  the cached canonical loop set or call an explicitly named primary-loop selector on top of
  that data instead of relying on an implicit single-loop convenience cache contract.

```

> ⚠️ **Every triangle uses its own independent vertices** (no shared vertices). This allows per-edge and per-fill color assignments. The cost is 3N vertices per triangle with no reuse.

**Shader routing (FeatureCellShader.hlsl):**

| Vertex alpha | Shader selects |
|-------------|----------------|
| `< 0.25` | `_EdgeColor` (or override from `EdgeColorSpec`) |
| `0.25 – 0.75` | `_BorderColor` |
| `≥ 0.75` | Vertex RGB (from `CellColor.Compute`) |

---

### 4.4.1 EdgeFeatureObject Rendering

_Last updated: 2026-04-28 (subduction overriding-side teeth rendering)_

Edge features are rendered by `EdgeFeatureObject.cs` as overlay GL primitives.
Most edge features remain GL polylines. Subduction zones now render as two cached primitives:
- GL line segments for the main trench polyline plus any cyan appendage segments.
- GL filled triangles for permanent overriding-side teeth attached directly to the main trench polyline.

Lines are colored using `feature.FillColor`. When `feature.UseFillColor = false`, the edge visualization is hidden. `GetTypeColor()` is a static helper that provides default colors for new features but is no longer used in the render path.

Anchor-mode contour rendering now treats `Inner` and `Outer` differently on purpose. `Outer` continues to use the canonical contour corridor and snaps anchors to the nearest outer contour samples. `Inner` now walks the actual inside-only cell-boundary vertices for each ordered boundary cell: the vertices whose adjacent neighbours both remain inside the traced set. That keeps the trench on the inner wall of the boundary-cell ring instead of dropping toward the cell-centre corridor.

Mollweide edge rendering now sends each spherical line strip through `VisualizationService.ProjectPolyline(...)` before caching GL segments. Seam-aware projected pieces therefore inherit the same antimeridian and central-meridian handling as the grid, so subduction-zone endpoints stay aligned with projected cell boundaries at the map’s hemisphere extremes in both edit mode and play mode.
`MollweideProjectionAdapter.ProjectPolyline(...)` now projects those pieces through the same geographic-to-Mollweide conversion path used by projected polygon splitting, rather than a separate direct point-projection path, so edge-line XY positions match the projected hex-grid vertices more exactly.

Subduction teeth use the same projection-safe contract through `VisualizationService.ProjectPolygon(...)` per tooth so seam-aware projected polygon pieces can be triangulated without bridging across the `Mollweide` seam.

Subduction polarity for tooth placement is resolved from `SubductionZoneResolvedContextResolver` whenever trench-side geology can infer downgoing and overriding roles. If geology is unavailable or ambiguous, rendering falls back to authored `IsLeftSideSubducting`. Teeth are always placed on the overriding side and use a mixed display heuristic: spacing is a schematic physical cadence of about `1500 km`, while each triangle's side length follows the active-resolution average cell diameter using the repository's equal-area cell-diameter heuristic. Those constants are cartographic display choices, not motion-magnitude readouts.

Selection no longer spawns a subduction-specific arrow/tick overlay. The only selection-specific subduction rendering is a slight brighten of the trench line itself.

### 4.5 Cache Lifecycle

```
Feature created or polygon changed:
    FeaturesManager.NotifyFeatureModified(id)
        → FeatureDataCache.MarkAllDirty(id)
        → UpdateFeatureVisualization(id)
              → FeatureObject.UpdateVisualization()
                    → FeatureDataCache.GetCellCollection(feature, resolution)
                          → IsDirty(Cells) = true → recompute via FeatureCompute
                          → ClearDirty(Cells) → also clears Boundary, Area
                    → (uses fresh CellCollection for mesh)

Resolution changed:
    PlanetSettings.OnResolutionChanged fires
        → FeatureDataCache.InvalidateAll()  (static constructor subscription)
        → All cache entries cleared entirely
        → Next access recomputes from scratch

Feature deleted:
    FeaturesManager.RemoveFeature(id)
        → FeatureDataCache.Remove(id)  (entry fully removed)
```

---

### 4.6 Layer Ordering for Rendering

`FeaturesManager.UpdateFeatureLayerScales()` (line 540):

1. Collect geometry features via **post-order DFS** (children collected before parents):
   ```
   CollectFeaturesInOrder(root, result):
     For each child: CollectFeaturesInOrder(child, result)
     If root.HasGeometry: result.Add(root)
   ```
 2. Assign scales/positions by index (0 = topmost), with a small extra offset per geometry ancestor so overlapping descendant geometry stays visibly above broader geometry:
    - Current implementation detail: the runtime now uses `precedenceOffset = ((totalCount - i - 1) * 0.0001f) + (geometryDepth * 0.00005f)`.
    - **Spherical:** `scale = 1.0f + precedenceOffset`. Index 0 → largest scale → renders on top.
    - **Mollweide:** `z = -precedenceOffset * 1000f`. Index 0 → most negative Z (toward camera).

**Effect:** Earlier siblings still outrank later siblings, children still render on top of their parents, and overlapping descendant geometry keeps a slightly clearer separation from larger enclosing geometry.

**Mollweide update:** The repository now treats projected maps as viewed from `-Z`, but hierarchy-based feature layering no longer multiplies `precedenceOffset` into a large map-space jump. The runtime normalizes hierarchy precedence into a bounded local feature-layer offset, `z = -(MapLayerDepthStep * 0.85f) * (precedenceOffset / maxPrecedenceOffset)`, so projected features stay inside the shared feature-layer band instead of leaping ahead of other map layers while giving overlapping fills more viewer-facing separation.

---

### 4.7 Edge Failure Analysis

_Last updated: 2026-04-15 (analysis infrastructure cutover)_

Feature-scoped analysis now runs through the shared runtime layer in
`Assets/Scripts/Runtime/Features/Analysis/`.

- `AnalysisRunner` creates the execution envelope (`AnalysisContext`) and returns typed
  `AnalysisRun<TSettings, TResult>` records.
- `EdgeFailureAnalysis` is the first concrete `IFeatureAnalysis<TSettings, TResult>` client and
  exposes stable metadata ID `kinematics.edge-failure`.
- Container features no longer rely on a bespoke aggregation helper. The analysis resolves
  geometry and material inputs through
  `FeatureDataCache.GetCellCollectionForFeatureOrDescendants()` and
  `FeatureDataCache.GetMaterialMapForFeatureOrDescendants()`.
- Visualization lifecycle is no longer owned by tectonic-boundary authoring code.
  `HalfEdgeFailureAnalysisWindow` renders the typed run through
  `KinematicsVisualization.GetAnalysisVisualizationHost()`, and
  `AnalysisVisualizationHost` owns creation, reuse, and cleanup of `EdgeFailureBuilder`.

---

## 5. Why It Works This Way

### 5.1 Polygon Storage as Normalized Double3 Vectors

**Decision:** `SphericalPolygons` stores `List<List<Double3>>` (normalized cartesian direction vectors) rather than geographic coordinates (lat/lon pairs).

**Rationale:** All spherical geometry operations in the codebase (intersection tests, great-circle distance, cross products, rotation) operate on normalized cartesian vectors. Storing geographic coordinates would require constant conversion at every usage site, introducing floating-point accumulation and coordinate-system confusion.

**Tradeoffs:** The polygon data is not human-readable in the Inspector without a custom editor. The `HideInInspector` attribute on the serialization backing fields acknowledges this.

**When to revisit:** If the system needs to export/import data in standard GIS formats (GeoJSON, KML), a conversion layer would be needed.

---

### 5.2 Feature Hierarchy Stored Within Feature Objects (Not FeaturesManager)

**Decision:** Children are stored in `Feature.Children`, not in a separate adjacency structure in `FeaturesManager`.

**Rationale:** Unity's `[Serializable]` nested object support serializes this naturally. Having the hierarchy embedded in the data model makes it trivially serializable to `FeaturesData.asset` without a separate relationship store. It also allows passing a `Feature` subtree as self-contained data (e.g., deep copy, conversion output).

**Tradeoffs:** Finding a feature by ID requires recursive tree traversal (O(n) where n = total features). There is no O(1) lookup by ID for children. `FeaturesManager` mitigates this with `FindFeatureById()`.

**When to revisit:** If feature counts grow large (thousands) and ID lookups become a bottleneck, a flat dictionary index in `FeaturesManager` would help.

---

### 5.3 Two-Pass Serialization for Polygons (`ISerializationCallbackReceiver`)

**Decision:** `SphericalPolygons: List<List<Double3>>` is not serialized directly. Instead, `OnBeforeSerialize` flattens it to parallel arrays and `OnAfterDeserialize` reconstructs it.

**Rationale:** Unity's serializer cannot handle nested generic lists (`List<List<T>>`). The constraint is a Unity limitation with no clean alternative except a custom `ISerializationCallbackReceiver` pattern or a separate `PolygonData` wrapper class.

**Tradeoffs:** Adds complexity to the Feature class. Any code that modifies `SphericalPolygons` after deserialization but before `OnBeforeSerialize` is called (which happens at `EditorUtility.SetDirty` flush time) will see the live data correctly. But if Unity reads back the serialized data without calling the callbacks (unusual, shouldn't happen), the backing arrays would be stale.

---

### 5.4 Craton and ContinentalCrust Features Overlap Spatially

**Decision:** `PlanetDataFeatureConverter` creates ContinentalCrust features from all continental cells (including craton cells), and Craton features from only craton cells.

**Rationale:** Geologically, a craton IS a type of continental crust. It shares the same material body but has distinct structural properties. Having them as separate features enables: (a) independent visual styling, (b) independent temporal ranges (a craton can be deactivated in a time slice while the surrounding continental crust remains), (c) independent driver assignments.

**Tradeoffs:** The visual overlap can be confusing. Layer ordering ensures cratons render on top by default (post-order DFS means child-craton features have lower index = larger scale). But this is fragile: if a craton is added as a root feature rather than as a child of a continental crust feature, it may not order correctly.

**When to revisit:** When implementing simulation runs that need non-overlapping material assignment per cell. The current `MaterialMap` approach in `FeatureCompute` assigns materials by feature type from a single feature, but if two features overlap, the last one to write wins. This needs a priority/precedence system for simulation.

---

### 5.5 `[SerializeReference]` for Driver Polymorphism

**Decision:** `DriverData` field uses `[SerializeReference]` instead of `[SerializeField]`.

**Rationale:** Unity's default `[SerializeField]` serializer cannot handle polymorphism — it would serialize all `DriverData` subclass instances as the base `DriverData` type, losing all derived fields. `[SerializeReference]` stores type metadata alongside the value, enabling correct round-trip serialization of any `DriverData` subtype.

**Tradeoffs:** `[SerializeReference]` fields are stored by full type name. Renaming the class or moving it to a different namespace without a `[MovedFrom]` attribute will break existing `.asset` files.

---

### 5.6 Static `FeatureDataCache`

**Decision:** `FeatureDataCache` is a static class with static dictionary fields.

**Rationale:** Multiple systems need access to cached feature data (`FeatureObject`, `VelocityResolver`, `EdgeFailureAnalysis`, the editor window). A static cache avoids passing a cache instance to every consumer and provides a single point of invalidation.

**Tradeoffs:** Static fields are cleared on domain reload (Unity reinitializes static state). This is actually desirable here. The `static FeatureDataCache()` constructor re-subscribes to `PlanetSettings.OnResolutionChanged` on each domain reload.

---

### 5.7 Editor Mode: Direct Reference vs. Deep Copy in Play Mode

**Decision:** In editor mode, `FeaturesManager._runtimeFeatures` holds a direct reference to `_featuresData.Features`. In play mode, it holds a deep copy.

**Rationale:** In editor mode, changes should persist immediately to the asset (to be undoable, saveable). A reference avoids an extra copy and keeps the ScriptableObject as the source of truth. In play mode, the game should not pollute the authored asset data with simulation-driven changes. A deep copy isolates runtime mutations.

**Tradeoffs:** In editor mode, any direct mutation to `_runtimeFeatures` mutates the ScriptableObject without going through `Undo`. Always use `Undo.RecordObject` before mutations in editor code.

---

## 6. Data Flow & Events

### 6.1 Events Produced

| Event | Type/Signature | When Fired | Payload |
|-------|---------------|------------|---------|
| `FeaturesManager.OnFeatureRemoved` | `Action<string>` | When a feature is removed (including `ClearFeatures()`) | Feature ID, or `null` for clear-all |
| `FeaturesManager.OnFeaturesRecreated` | `static Action` | After domain reload, when `EditorRebuildFeatures()` completes | None |
| `Timeline.OnTimeChanged` | `Action<double>` | When `Timeline.CurrentTime` is set to a new value | New time in Ma |

### 6.2 Events Consumed

Projection and shared-band refresh note as of `2026-04-21`: broad feature and edge refresh no longer fans out from per-object projection listeners. `FeaturesManager` owns shared visualization-context rebuilds by listening to `VisualizationSettings.OnProjectionChanged`, `VisualizationSettings.OnCentralMeridianChanged`, and `VisualizationSettings.OnSharedGridColoringChanged`, while individual `FeatureObject`s only self-refresh for local planet color-mode changes. Edit-mode projection and central-meridian changes also call `FeaturesManager.RefreshForVisualizationChange()` from `VisualizationWindow` after each debounced preview commit and final release flush because `FeaturesManager` is not an `ExecuteAlways` visualization owner.

| Event Source | Event | Subscribed In | Response |
|-------------|-------|--------------|----------|
| `Timeline.Instance` | `OnTimeChanged` | `FeaturesManager.OnEnable` | `UpdateActiveFeatures()` + `UpdateAllKinematics()` |
| `VisualizationSettings` | `OnProjectionChanged` | `FeaturesManager.OnEnable` | `RefreshAllFeatures()` - rebuilds all active FeatureObject meshes and marks edge visuals dirty |
| `VisualizationSettings` | `OnCentralMeridianChanged` | `FeaturesManager.OnEnable` | `RefreshAllFeatures()` - rebuilds all active FeatureObject meshes and marks edge visuals dirty in play mode; edit mode also gets an explicit `VisualizationWindow` refresh pass for debounced drag commits |
| `VisualizationSettings` | `OnSharedGridColoringChanged` | `FeaturesManager.OnEnable` | `RefreshAllFeatures()` - rebuilds active FeatureObject meshes so feature-local internal directed edge bands stay aligned with the shared grid-coloring settings |
| `PlanetSettings` | `OnColorModeChanged` | `FeatureObject.OnEnable` | `UpdateVisualization()` for FeatureObjects using planet-driven color mode |
| `PlanetSettings` | `OnResolutionChanged` | `FeatureDataCache` static ctor | `InvalidateAll()` - wipes entire cache |
| `PlanetSettings` | `OnResolutionChanged` | `FeaturesManager.OnEnable` | Re-anchor anchored edge features to the new dual resolution and persist the updated indices |
| `FeaturesManager` | `OnFeaturesRecreated` | `FeatureToolsWindow.OnEnable` | `SyncSelectionWithManager()` — re-find selected feature |
| `FeaturesManager.Instance` | `OnFeatureRemoved` | `FeatureToolsWindow.OnEnable` | Clear selection if removed feature was selected |

### 6.3 Update Cascade: Timeline Change

```
User moves Timeline slider in Feature Tools window
    │
    ▼
FeatureToolsWindow: Timeline.Instance.CurrentTime = newValue
    │
    ▼
Timeline.OnTimeChanged fires
    │
    ├──► FeaturesManager.HandleTimeChanged(newTime)
    │         │
    │         ├── UpdateActiveFeatures():
    │         │       For each feature in hierarchy:
    │         │           IsActiveAtTime? → CreateFeatureObject() or DestroyFeatureObject()
    │         │       → new FeatureObject.Initialize() → GenerateMesh()
    │         │       UpdateFeatureLayerScales() → set GameObject scales/positions
    │         │
    │         └── UpdateAllKinematics(newTime):
    │                 For each active FeatureObject:
    │                     FeatureKinematics.UpdateKinematics(time)
    │                     (currently returns identity — NOT IMPLEMENTED)
    │
    └──► (FeatureToolsWindow.Timeline handles its own Repaint())
```

### 6.4 Update Cascade: Feature Polygon Edited

```
User edits feature polygon (grow/shrink/manual vertex edit)
    │
    ▼
FeatureOperations.ApplyPolygonUpdate(feature, collection, context):
    feature.SphericalPolygons = polygons
    │
    ▼
FeaturesManager.UpdateFeatureVisualization(featureID):
    FeatureDataCache.MarkAllDirty(featureID)
    │
    ├── If active: FeatureObject.UpdateFeatureReference(feature)
    │              FeatureObject.UpdateVisualization(resolution, radius)
    │                    → FeatureDataCache.GetCellCollection(feature, resolution)
    │                          → IsDirty(Cells)=true → FeatureCompute.ComputeCellCollection()
    │                          → CellCollection.FromPolygon() for each polygon
    │                    → GenerateMesh() → upload new Unity Mesh
    │
    └── If not active: CreateFeatureObject(feature)
                            → FeatureObject.Initialize() → GenerateMesh()
```

### 6.5 Update Cascade: Resolution Changed

```
PlanetSettings.SetResolution(newResolution)
    │
    ▼
PlanetSettings.OnResolutionChanged fires
    │
    ├──► FeatureDataCache.InvalidateAll()
    │         → _cache.Clear(), _dirtyFlags.Clear()
    │
    └──► FeaturesManager.HandleProjectionChanged (or direct call RefreshAllFeatures)
              For each active FeatureObject:
                  FeatureObject.Initialize(feature, newResolution, radius)
                      → FeatureDataCache.GetCellCollection() (cold cache miss → recompute)
                      → GenerateMesh()
```

### 6.6 Initialization Sequence

```
Scene loaded / domain reload
    │
    ▼
FeaturesManagerEditorReloadHandler [InitializeOnLoad] static ctor:
    EditorApplication.delayCall += OnDomainReloadComplete
    │
    ▼ (after Unity reload finishes)
OnDomainReloadComplete():
    if Application.isPlaying: return
    FindObjectsByType<FeaturesManager>()
    manager.EditorRebuildFeatures():
        LoadFeatures()          → _runtimeFeatures = _featuresData.Features (reference)
        DestroyAllFeatureObjects() → wipe stale GameObjects from before reload
        UpdateActiveFeatures()  → recreate FeatureObject GameObjects
        UpdateAllKinematics()
        UpdateFeatureLayerScales()
        FeaturesManager.OnFeaturesRecreated?.Invoke()
            → FeatureToolsWindow.SyncSelectionWithManager()
```

---

## 7. Integration Points

Projection ownership note as of `2026-04-18`: `PlanetSettings` still owns physical planet configuration such as radius, resolution, and topology, but projection type plus central meridian now come from `VisualizationSettings` / `VisualizationService`. Any older mention of `GetGridMode()` or planet-owned projection callbacks in this spec should be read as historical migration context rather than live architecture.

### 7.1 Systems This Depends On

| System | What Is Used | Why |
|--------|-------------|-----|
| `Basanos.Topology.Runtime` — `Dual`, `Builder`, `CellCollection`, `Cell` | `Builder.GetOrBuild(resolution)`, `CellCollection.FromPolygon()`, `GetConnectedComponents()`, `TraceBoundary()`, `ToPolygon()` | All polygon-to-cell and cell-to-polygon conversions |
| `Basanos.Utilities.Mathematics` — `Double3`, `Rotation` | All spatial computations, polygon storage | Normalized spherical math |
| `Basanos.Utilities.Planet` — `Earth` | `Earth.SurfaceAreaKm2`, `Earth.RadiusCm` | Area calculations and velocity unit conversion |
| `PlanetSettings` (singleton ScriptableObject) | `GetResolution()`, `GetRadius()`, `GetTopologyMode()`, `OnResolutionChanged` | Resolution drives cell computation; topology remains a planet-owned mesh concern |
| `VisualizationSettings` / `VisualizationService` | `OnProjectionChanged`, `OnCentralMeridianChanged`, `GetCurrentContext()` | Projection type and central meridian drive feature, edge, and analysis projection behavior |
| `PlanetDataStore` (external) | `GetAllData()`, `DataResolution`, `HasData` | Source of per-cell material data for converter |
| `Timeline.Instance` | `CurrentTime`, `IsFeatureActive()`, `OnTimeChanged` | Temporal visibility management |

### 7.2 Systems That Depend On This

| System | What It Uses | Purpose |
|--------|-------------|---------|
| `VelocityResolver` | `Feature.GetAllDriversInSubtree()`, `FeaturesManager.GetSubductionZonesForPlate()`, `DriverData` / `EdgeFeatureData` velocity methods | Computes per-cell velocities from driver features and root-level edge features |
| `EdgeFailureAnalysis` | `AnalysisRunner`, `FeatureDataCache.GetCellCollectionForFeatureOrDescendants()`, `FeatureDataCache.GetMaterialMapForFeatureOrDescendants()`, `VelocityResolver` results | Half-edge tectonic failure classification through the shared analysis infrastructure |
| `FeatureToolsWindow` | `FeaturesManager` (all public API), `Feature` data model, `FeatureOperations` | Main editor for authoring |
| `KinematicsVisualization` | `FeaturesManager.FindFeatureById()`, `VelocityResolver` | Visualizes driver previews and velocity arrows |
| `TectonicsGenerator` | `FeaturesManager.AddFeature()`, `Feature` constructors | Initial tectonic plate/feature generation |
| `CellColor.Compute()` | Feature data (type, fill color) keyed by cell index | Compute per-cell render colors in all color modes |
| `InteractionController` | `SelectedFeature`, `OnFeatureClicked` | Selection and editing interaction |

### 7.3 Singleton & Global State Dependencies

| Global | Access Pattern | Risk |
|--------|---------------|------|
| `FeaturesManager.Instance` | Accessed from editor windows, `FeatureOperations`, `VelocityResolver` | If accessed when no manager in scene, **creates a new manager GameObject without `_featuresData` assigned**. All feature operations will silently succeed but nothing will persist. |
| `Timeline.Instance` | Accessed in `FeaturesManager.Awake`, `FeatureToolsWindow`, `FeatureKinematics` | Null-checked before use. Will be auto-created as an empty singleton if missing. |
| `PlanetSettings` | Via `PlanetSettings.GetInstance()` (singleton ScriptableObject) | Missing asset causes NullReferenceException in `FeatureObject.Initialize`. |
| `FeatureDataCache` (static) | `GetCellCollection()`, `MarkDirty()` etc. from anywhere | Static state survives across frames but not domain reloads. No lock — not thread-safe. |

---

## 8. Configuration

### 8.1 FeaturesData Asset

**Type:** ScriptableObject (`FeaturesData`)
**Asset path:** `Assets/Settings/FeaturesData.asset`
**Assigned on:** `FeaturesManager._featuresData` [SerializeField] in scene

This is the persisted storage for all authored features. In editor mode, `FeaturesManager._runtimeFeatures` is a direct reference to `FeaturesData._features`. Changes in the runtime list are saved back at application quit via `SaveToScriptableObject()`.

### 8.2 PlanetSettings (Relevant to Features)

Visualization note as of `2026-04-18`: `Topology` remains planet-owned, while projection and central meridian live in `Assets/Resources/Visualization/VisualizationSettings.asset` and are surfaced as readonly handoffs in dependent feature and analysis tooling.

**Asset path:** `Assets/Settings/PlanetSettings.asset`

| Setting | Type | Effect on Features |
|---------|------|-------------------|
| `Resolution` | `int` | Changes cell count, invalidates all feature caches, and forces feature visuals to rebuild against the new dual |
| `Topology` | `enum` | Changes the spherical mesh layout used by planet generation; projection is not controlled here and dependent feature workflows must rebuild against the new topology/resolution |
| `ColorMode` | `enum` | `OnColorModeChanged` -> `FeatureObject.UpdateVisualization()` for FeatureObjects using planet settings |
| `Radius` | `float` | Used for feature mesh vertex positions whenever `FeaturesManager` or a `FeatureObject` rebuilds visualization |

### 8.3 ConversionOptions (Planet Data → Features)

**Mollweide note:** `VisualizationContext.CentralMeridianOffsetDegrees` is part of feature rendering, not just the base planet mesh. `FeatureObject`, `EdgeFeatureObject`, analysis overlays, and the edge polyline editor all need to use the same projection and unprojection offset so fills, borders, trenches, edit handles, and derived readouts stay aligned in both edit mode and play mode.

Configured inline in `FeatureToolsWindow.CreateFeaturesFromPlanetData()`:

| Setting | Source | Effect |
|---------|--------|--------|
| `TimelineStart` | `State.TimelineValue` (current slider position) | Start time for all created features |
| `TimelineDuration` | Hardcoded `1000` | Duration Ma for all created features |

> These options are not exposed in the UI. The TimelineStart comes from wherever the timeline slider currently sits, and duration is always 1000 Ma. For simulation runs, you may want to make these configurable.

---

## 9. Usage Guide

### 9.1 Creating Features from Planet Data

**When to use:** After loading a planet data CSV into a `PlanetDataStore`, to initialize the feature hierarchy for a geological scenario.

**Steps:**
1. Open `Tools > Features > Feature Tools`
2. Set the Timeline slider to the desired start time (Ma)
3. Assign a `PlanetDataStore` asset in the "Planet Data" section
4. Press "Create Features from Planet Data"
5. Review the statistics dialog; note that **OceanicCrust features are not created**

#### Good Example: Create features at scenario start time

```csharp
// In editor code — this is what CreateFeaturesFromPlanetData() does internally:
var options = new PlanetDataFeatureConverter.ConversionOptions {
    TimelineStart = Timeline.Instance.CurrentTime,  // current editor time
    TimelineDuration = 1000  // features exist for 1000 Ma
};

var result = PlanetDataFeatureConverter.CreateFeaturesFromPlanetData(store, options);

// Add via manager (triggers visualization):
foreach (var feature in result.CreatedFeatures) {
    featuresManager.AddFeature(feature);
}
```

#### Bad Example: Calling converter without checking HasData

```csharp
// DO NOT do this:
var result = PlanetDataFeatureConverter.CreateFeaturesFromPlanetData(null, options);
// result.CreatedFeatures will be empty and a warning is logged
// BUT the code will continue without error — you'll have no features
```

**Why the bad example fails:** `PlanetDataFeatureConverter` does a null/HasData check and returns an empty result with a `Debug.LogWarning`. No exception is thrown. The caller may not notice.

---

### 9.2 Adding a Feature Programmatically

_Last updated: 2026-02-24 (Phase 2, feature-tools-v2.1.3)_

**When to use:** In simulation code that needs to create features dynamically (e.g., a rifting algorithm that splits one feature into two).

#### Good Example: Create a geometry feature with a known polygon

```csharp
// Create the feature data
var feature = new Feature {
    Type = FeatureType.ContinentalCrust,
    TemporalRange = new TemporalRange(startMa, endMa),
    FillColor = new Color(0.4f, 0.6f, 0.3f),
    UseFillColor = true,
    SphericalPolygons = new List<List<Double3>> { myPolygon }
    // ID is auto-generated by the default constructor
};

// Add via manager (triggers visualization, persistence)
FeaturesManager.Instance.AddFeature(feature);
// In editor: also call EditorUtility.SetDirty(featuresManager) for Undo support
```

#### Bad Example: Modify SphericalPolygons without notifying the manager

```csharp
// DO NOT do this:
var feature = FeaturesManager.Instance.FindFeatureById(someId);
feature.SphericalPolygons.Clear();
feature.SphericalPolygons.Add(newPolygon);
// The FeatureObject still shows the OLD polygon — cache not invalidated
// The FeaturesData asset is not dirtied — change won't be saved
```

**Why the bad example fails:** The feature's cached `CellCollection` in `FeatureDataCache` still reflects the old polygon. The `FeatureObject` mesh is not rebuilt. In editor mode, `MarkDirty()` is never called, so the change is lost on reload.

**Fix:**
```csharp
feature.SphericalPolygons = new List<List<Double3>> { newPolygon };
FeaturesManager.Instance.NotifyFeatureModified(feature.ID);
// In editor, also: Undo.RecordObject(featuresManager, "Edit Feature") before mutation
```

---

### 9.3 Reading a Feature's Cell Footprint

**When to use:** In simulation/analysis code that needs to iterate the cells a feature occupies (e.g., to assign material properties, compute velocity fields).

#### Good Example: Use the cache

```csharp
// Uses FeatureDataCache — returns cached result or recomputes if dirty
var cellCollection = FeatureDataCache.GetCellCollection(feature, PlanetSettings.GetInstance().GetResolution());
foreach (int cellIndex in cellCollection.Set) {
    // ... process cell
}
```

#### Bad Example: Recompute directly in a loop

```csharp
// DO NOT do this in a loop:
foreach (var feature in features) {
    var collection = FeatureCompute.ComputeCellCollection(feature, resolution); // bypasses cache
    // ... this rebuilds CellCollection from polygon every iteration (expensive)
}
```

**Why the bad example fails:** `FeatureCompute.ComputeCellCollection` is a full polygon-to-cell flood fill — O(n cells) per call. Calling it in a loop over all features would be O(features × cells) per frame. Use `FeatureDataCache.GetCellCollection` instead — it only recomputes when the polygon has changed.

---

### 9.4 Adding a Driver to a Feature

**When to use:** Adding kinematic force authoring to a plate or geometry feature.

#### Good Example: Add a rotational driver as a child

```csharp
// Create driver feature
var driverFeature = new Feature(
    Guid.NewGuid().ToString(),
    FeatureType.RotationalAxisDriver,
    new RotationalAxisDriverData(
        axis: new Double3(0, 1, 0),  // north pole
        velocity: 2.5,               // cm/y
        color: Color.blue
    ),
    new TemporalRange(0, 1000)
);

// Parent it to the target plate/geometry feature
FeaturesManager.Instance.AddChildFeature(plateFeature, driverFeature);
```

#### Bad Example: Add a driver as a root feature

```csharp
// DO NOT do this if you want the driver to affect sibling features:
FeaturesManager.Instance.AddFeature(driverFeature);
// A root driver with PropagationDirection = Sideways has no siblings to affect.
// VelocityResolver.DoesDriverAffect() will find no matching targets.
```

**Why the bad example fails:** `ForcePropagationDirection.Sideways` means "affect siblings (other children of the same parent)." A root-level driver has no parent, so it has no siblings. It affects nothing. The driver must be parented to a container that also contains the geometry features it should affect.

---

### 9.5 Temporal Range Gotchas

**When to use:** When authoring features for multi-period geological scenarios.

> ⚠️ **There is a known bug in `IsActiveAtTime` that affects this usage.** See §11.1 and §3.8. The intended convention (Start = older = larger Ma) is not correctly implemented. Until it is fixed, use the **workaround convention** shown below.

#### Intended convention (DO NOT use until `IsActiveAtTime` is fixed)

```csharp
// INTENDED: Start = geologically older (larger Ma), End = geologically younger (smaller Ma)
// A craton that formed 2000 Ma ago and was destroyed 500 Ma ago:
var range = new TemporalRange(2000.0, 500.0);
// BUG: IsActiveAtTime(1000) = 1000 >= 2000 → false (WRONG — craton should be active at 1000 Ma)
```

#### Current workaround: Start < End (smaller number = more recent boundary)

```csharp
// WORKAROUND: put the more-recent time as Start, older time as End (reversed from intent)
// This makes the buggy IsActiveAtTime work numerically:
var range = new TemporalRange(500.0, 2000.0);  // Start < End
// IsActiveAtTime(1000) = 1000 >= 500 && 1000 <= 2000 = true ✓ (numerically correct)

// PlanetDataFeatureConverter uses this workaround implicitly:
// TemporalRange = [TimelineStart, TimelineStart + 1000]
// where TimelineStart is the MOST RECENT time in the scenario (timeline slider position)
```

**When `IsActiveAtTime` is fixed**, the correct creation will be:
```csharp
// After fix: Start = older (formed), End = younger (destroyed or still-existing = 0)
var range = new TemporalRange(startMa_older, endMa_younger);
// e.g., craton formed 1500 Ma ago, still exists: new TemporalRange(1500.0, 0.0)
```

---

### 9.6 Gotchas & Common Mistakes

_Last updated: 2026-02-23 (Phase 1, remove-subduction-zone-driver-refs)_

| Gotcha | Symptom | Root Cause | Fix |
|--------|---------|-----------|-----|
| FeaturesManager.Instance creates new manager | `_featuresData` is null, features added but not saved | `Instance` getter creates a new GameObject if none in scene | Ensure scene has a FeaturesManager with `_featuresData` assigned before accessing Instance in editor scripts |
| Domain reload clears FeatureDataCache | First request after reload is slow (recomputes all CellCollections) | Static fields reset on reload | Expected behavior; first render after reload incurs a rebuild. No fix needed, it's correct. |
| `FeaturesData.GetFeature()` misses child features | Returns null for a feature that exists | Only searches root list, not recursive | Use `FeaturesManager.FindFeatureById()` for recursive search |
| Children not visible after domain reload | Feature exists but Children list is empty | `Children` is `[NonSerialized]`; if `OnAfterDeserialize` didn't run, the list is never populated | Ensure FeaturesData is assigned to FeaturesManager; check that `_serializedChildren` is populated in the .asset file |
| OceanicCrust features missing after planet data import | No OceanicCrust FeatureObjects rendered | `PlanetDataFeatureConverter` does not create OceanicCrust features | Known limitation — create OceanicCrust features manually or extend converter (§11.2) |
| Modification lost on play mode exit | Edit made in play mode doesn't persist | Play mode uses a deep copy; changes to `_runtimeFeatures` don't affect `_featuresData` | Save features to JSON explicitly during play mode, or make edits in editor mode only |
| FeatureKinematics.UpdateKinematics() does nothing | Features don't move when timeline changes | `CalculateComposedRotation()` always returns identity (§11.1) | Known issue — not yet implemented |
| Pentagon cells in boundary tracing | Boundary polygon has 5-vertex cells mixed with 6-vertex cells | 12 icosahedron vertices are pentagons with 5 neighbors | `CellCollection.TraceBoundary()` and `ToPolygon()` handle pentagons correctly — no action required |
| `[SerializeReference]` type name change breaks asset | Feature loads with `DriverData = null` | Renaming a `DriverData` subclass breaks the type reference in the `.asset` | Add `[MovedFrom]` attribute when renaming driver classes |

---

## 10. Extension Guidelines

### 10.1 How to Add a New Geometry Feature Type

1. **Add to `FeatureType` enum** in `Assets/Scripts/Runtime/Features/Data/FeatureType.cs`:
   ```csharp
   // After OceanicCrust:
   LithosphericMantle,
   ```

2. **Update `HasGeometry()` extension** in `FeatureTypeExtensions`:
   ```csharp
   public static bool HasGeometry(this FeatureType type) {
       return type == FeatureType.Craton
           || type == FeatureType.ContinentalCrust
           || type == FeatureType.OceanicCrust
           || type == FeatureType.LithosphericMantle; // ADD
   }
   ```

3. **Add default material in `FeatureCompute.ComputeMaterialMap()`**:
   ```csharp
   FeatureType.LithosphericMantle => MaterialData.CreateDefault(CrustalBasementType.Mantle),
   ```
   (Add the appropriate `CrustalBasementType` value if needed.)

4. **Add default color in `PlanetDataFeatureConverter.GetDefaultColorForType()`** and **`FeatureOperations.GetDefaultColorForType()`**:
   ```csharp
   FeatureType.LithosphericMantle => new Color(0.5f, 0.3f, 0.6f),
   ```

5. **Add to `DrawCreateFeatureSection()`** in `FeatureToolsWindow.FeatureList.cs`:
   ```csharp
   if (GUILayout.Button("Lithospheric Mantle", GUILayout.Height(24)))
       CreateFeatureOfType(FeatureType.LithosphericMantle);
   ```

6. **Add to `ShowAddChildMenu()`** in the same file.

7. **Add type prefix in `GetTypePrefix()`**:
   ```csharp
   FeatureType.LithosphericMantle => "[Lm]",
   ```

**What does NOT need to change:** `FeaturesManager.CreateFeatureObject()` — it creates `FeatureObject` for any `HasGeometry` feature automatically. The mesh pipeline in `FeatureObject` — it works for any geometry type. The cache system — `FeatureDataCache` is type-agnostic.

---

### 10.2 How to Add a New Driver Type

1. **Create a concrete `DriverData` subclass** in `DriverData.cs`:
   ```csharp
   [Serializable]
   public class MyNewDriverData : DriverData {
       public double SomeParameter;

       public MyNewDriverData(...) : base(color, ...) { ... }

       public override Double3 GetRotationAxis(Double3 ref) { ... }
       public override double GetVelocity() { ... }
   }
   ```

2. **Add to `FeatureType` enum** and update `IsDriver()`:
   ```csharp
   MyNewDriver  // in enum

   public static bool IsDriver(this FeatureType type) {
       return ... || type == FeatureType.MyNewDriver;
   }
   ```

3. **Add deep copy case in `FeaturesManager.DeepCopyFeature()`** (line 256):
   ```csharp
   MyNewDriverData mnd => new MyNewDriverData(mnd.SomeParameter, ...),
   ```
   **This step is critical.** Missing it means play mode loses driver data on every run.

4. **Add velocity accumulation in `VelocityResolver.AccumulateDriverVelocity()`** (approx. line 287):
   ```csharp
   case FeatureType.MyNewDriver:
       // compute velocity contribution for this cell
       break;
   ```

5. **Add editor UI** in `FeatureToolsWindow.Drivers.cs` or a new editor config class.

6. **Add to `ShowAddChildMenu()`** in `FeatureToolsWindow.FeatureList.cs`.

**What will break if you skip step 3:** In play mode, `DeepCopyFeature` falls through to `_ => null` for unknown driver types, producing a driver Feature with `DriverData = null`. `VelocityResolver` will call `HasDriverData` which returns false, silently contributing zero velocity. No exception — the driver is invisible to the simulation.

---

### 10.3 How to Create Features from a New Data Source (for Simulation)

_Last updated: 2026-02-24 (Phase 2, feature-tools-v2.1.3)_

For simulation runs that need to create features programmatically (e.g., from a generator, from a previous run's output):

```csharp
// Pattern: create feature list, bulk add to manager

var featureList = new List<Feature>();

// Example: create from a set of cell indices
var cellSet = new HashSet<int> { 100, 101, 102, 103, ... };
var dual = Builder.GetOrBuild(resolution);
var collection = new CellCollection(dual, cellSet);
collection.Boundary = collection.TraceBoundary();
var polygon = collection.ToPolygon();  // or .ToPolygons() for fragmented sets

if (polygon.Count >= 3) {
    var feature = new Feature {
        Type = FeatureType.OceanicCrust,
        TemporalRange = new TemporalRange(startMa, endMa),
        FillColor = new Color(0.2f, 0.4f, 0.7f),
        UseFillColor = true,
        SphericalPolygons = new List<List<Double3>> { polygon }
    };
    featureList.Add(feature);
}

// Bulk add (each add triggers visualization)
// For large batches, consider suppressing updates and doing one batch refresh:
foreach (var f in featureList) {
    FeaturesManager.Instance.AddFeature(f);
}
```

> **Performance note for simulation:** Adding features one by one calls `UpdateActiveFeatures()` on each add, which is O(n features). For batch creation, consider temporarily suppressing updates (there is no built-in batch API yet — this is a gap for simulation development).

---

## 11. Known Issues & Limitations

### 11.1 Bugs & Incorrect Behavior

_Last updated: 2026-02-23 (Phase 1, remove-subduction-zone-driver-refs)_

| Issue | Location | Trigger Condition | Symptom | Workaround |
|-------|----------|------------------|---------|------------|
| **`IsActiveAtTime` comparison operators are inverted** for the intended convention | `TemporalRange.cs:34` | Any feature with StartTimestamp > EndTimestamp (i.e., correct geological authoring where Start = older = larger Ma) | Feature is never active — `IsActiveAtTime` always returns false | Use the reversed workaround: put the more-recent time as Start and the older time as End (smaller < larger), making Start < End. This is what `PlanetDataFeatureConverter` does. The fix is to change `t >= Start && t <= End` to `t >= End && t <= Start`. |
| `FeatureKinematics.CalculateComposedRotation()` always returns identity | `FeatureKinematics.cs:58` | Timeline scrubbing with drivers present | Features do not visually rotate/move with time | None — this is unimplemented. `VelocityResolver` works correctly for velocity computation, but the transform update is not implemented. |
| `FeaturesData.GetFeature()` does not search children | `FeaturesData.cs:50` | Any hierarchical feature lookup via FeaturesData directly | Returns null for non-root features | Use `FeaturesManager.FindFeatureById()` instead |
| Layer ordering follows hierarchy precedence rather than polygon area | `FeaturesManager.CollectFeaturesInOrder()` | Two overlapping features need a different visual winner | The earlier sibling / descendant stays on top, even if a broader later feature covers more area | Reorder features in the hierarchy list so the intended winner has higher precedence |

### 11.2 Intentional Limitations

| Limitation | Reason | Impact |
|------------|--------|--------|
| OceanicCrust not created from planet data (intentional) | Oceanic crust is not a direct target of the feature-based simulation in its current form; creating OceanicCrust features for every oceanic connected component would produce a very large number of features at most resolutions and is not needed for the authoring workflow | Oceanic material data is available in the `PlanetDataStore` per-cell and can be read directly by analysis systems without requiring Feature objects; if OceanicCrust features are needed for a specific simulation run, extend `PlanetDataFeatureConverter` to add a third pass |
| `RawPolygons` mesh mode omits internal directed edge bands | `GenerateMeshFromRawPolygons(...)` intentionally skips the per-cell directed-edge-band mesh build | `RawPolygons` keeps canonical fills and the feature perimeter ribbon, but it simplifies the interior view by not drawing internal cell-edge bands |
| Batch feature creation has no update suppression | No `BeginBatchUpdate()`/`EndBatchUpdate()` API | Adding 100+ features is O(n²) due to `UpdateActiveFeatures()` on each add |
| No polygon simplification after grow/shrink | Boundary polygons can become very complex after many grow/shrink cycles | Memory and mesh complexity grow unbounded with large features |
| Pentagon cells have 5 boundary edges, not 6 | Fundamental topology — 12 cells in the icosahedral mesh have 5 neighbors | Edge rendering correctly handles 5-vertex boundaries, but visual symmetry differs from hexagons |
| Runtime simulation does not persist to asset | Play mode uses deep copy, JSON save only | Run outcomes are lost if the runtime JSON is not explicitly loaded back |

### 11.3 Technical Debt

| Debt Item | Location | Description | Risk |
|-----------|----------|-------------|------|
| `CellCollection.ToPolygon()` vs `ToPolygons()` inconsistency | `FeatureOperations.cs:212` uses `ToPolygons()`, `PlanetDataFeatureConverter` uses `ToPolygon()` | Two methods for same operation — unclear when to use which | New code may use wrong method, losing multi-polygon support |
| `FeatureObject` has no batch color update path separate from full mesh rebuild | `FeatureObject.cs` | Changing color mode requires calling `UpdateVisualization()` which rebuilds geometry unnecessarily | Performance cost when only color changes |
| `TemporalRange` uses `StartTimestamp < EndTimestamp` but no validation | `TemporalRange.cs` | Reversed ranges silently produce always-inactive features | Hard-to-debug authoring errors |
| `FeaturesManager.Instance` auto-creates a manager | `FeaturesManager.cs:78-84` | Any accidental access in a scene without a manager creates an unconfigured one | Silent persistence failures |
| Driver velocity units are inconsistent | `DriverData.cs`, `VelocityResolver.cs` | Rotational/Point drivers use cm/y converted to rad/My; Trench/SubductionZone use cm/y as linear velocity without angular conversion | Velocity magnitudes are not comparable across driver types |

---

## 12. Performance Characteristics

### 12.1 Operation Costs

| Operation | Complexity | Notes |
|-----------|------------|-------|
| `PlanetDataFeatureConverter.CreateFeaturesFromPlanetData()` | O(C) where C = total cell count | Dominated by `GetConnectedComponents()` flood-fill and `TraceBoundary()`. Runs once per import. |
| `FeatureCompute.ComputeCellCollection()` | O(P × C) where P = polygon point count, C = enclosed cells | Point-in-polygon test per neighbor during flood-fill. Primary cache miss cost. |
| `FeatureCompute.ComputeBoundaryLoops()` | O(B) where B = boundary cell count | Canonical perimeter-loop walk. Cheap after cells are computed. |
| `FeatureObject.GenerateMesh()` | O(C × V) where V = cell vertex count (5 or 6) | Allocates vertex arrays per cell. Dominant cost: array allocation + mesh upload. |
| `VelocityResolver.ComputeCellVelocities()` | O((D + E) × C) where D = driver count, E = edge feature count, C = cell count | For each cell, evaluates each driver and root-level SubductionZone edge feature referencing the plate. SubductionZone is most expensive (polyline sample). |
| `FeaturesManager.FindFeatureById()` | O(N) where N = total features in hierarchy | DFS traversal. Not suitable for per-frame calls on large hierarchies. |
| `FeaturesManager.UpdateActiveFeatures()` | O(N) | Full tree traversal + O(1) per feature for timeline check. |
| `FeaturesManager.UpdateFeatureLayerScales()` | O(N) | Collects all geometry features, sets transforms. |
| `FeaturesManager.AddFeature()` | O(N) | Includes `UpdateActiveFeatures()` which is O(N). |

### 12.2 Caching Behavior

| Cache | Key | Miss Cost | Invalidation Trigger | Invalidation Scope |
|-------|-----|-----------|---------------------|-------------------|
| `FeatureDataCache._cache` | `featureID → FeatureCacheEntry` | `ComputeCellCollection()` O(P×C) | `NotifyFeatureModified()`, resolution change | Per-feature or global |
| `Boundary` (within entry) | Same as Cells | Selected single-loop convenience cache via canonical `TraceOrderedBoundary()` O(B) | Auto when `Cells` dirtied | Per-feature |
| `Area` (within entry) | Same as Cells | O(1) — just counts cells | Auto when `Cells` dirtied | Per-feature |
| `MaterialMap` (within entry) | Same as Cells | O(C) | Must be explicitly dirtied | Per-feature |
| `Builder.GetOrBuild(resolution)` (topology) | `resolution` | Full icosahedral subdivision | Resolution change | Per-resolution |

### 12.3 Memory Profile

- **Per geometry feature:** `CellCollection.Set` = `HashSet<int>` with C entries ≈ 4 bytes × C. At resolution 5 (10,242 cells), a large feature covering 30% of the planet ≈ 3,072 cells ≈ 12 KB for the set.
- **Mesh per feature:** 6 triangles × 3 vertices × cell count. At C = 3,000 cells with Vector3 (12B) + Color (16B) + int (4B) ≈ 38B/vertex × 9/cell × 3,000 ≈ 1 MB per mesh for a large feature.
- **DriverData:** negligible — small structs (a few vectors + scalars per driver). TrenchDriverData and SubductionZoneDriverData have `List<Double3>` polylines; long polylines can be 100s of KB.
- **GC pressure:** `GenerateMesh()` allocates fresh `vertices`, `triangles`, `colors` arrays on every call. For features that never change geometry, this is only called once. For interactive editing, each grow/shrink triggers one full allocation.

### 12.4 Editor vs Runtime

- **Editor mode:** `FeatureDataCache` is populated on demand. First access after a domain reload or resolution change is a cold miss. Subsequent accesses hit cache until invalidated.
- **Play mode:** Deep copy of features on Awake (O(N × C) for polygons). `FeatureDataCache` starts empty and is rebuilt on first access per feature.
- **Simulation runs:** No structural difference from play mode. The system does not distinguish "simulation time" from "editor scrubbing time." All time-driven updates go through the same `Timeline.OnTimeChanged` path.

---

*Generated by `/spec-feature`. Last verified against codebase: `2026-04-21`.*




