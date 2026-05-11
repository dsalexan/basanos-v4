# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Basanos v4 is a Unity-based geological simulation framework for modeling planetary tectonics, geological features, and plate kinematics on a spherical planet. It simulates the evolution of geological features (cratons, continental crust, oceanic crust, plates) over geological time (measured in millions of years, Ma), driven by kinematic drivers that impose rotations and velocities on plate-grouped features. The primary outputs are:

- **Visual inspection** of feature geometry on a hexagonal planet grid, colored by geological properties
- **Edge failure analysis** classifying tectonic boundaries as Rift, Thrust, or Transform
- **Timeline scrubbing** to animate feature activation/deactivation over geological time

The simulation is non-physics-based: kinematics are driven by authored drivers (Euler poles, point velocities), not emergent dynamics.

**Unity Version:** 6000.0.38f1 (Unity 6)
**Render Pipeline:** Universal Render Pipeline (URP) 17.0.3

## Architecture

### Assembly Structure (Dependency Order)

```
Basanos.Utilities          → Foundation (math, spherical geometry, projections)
Basanos.Topology.Runtime   → Icosahedral mesh topology (primal/dual)
Basanos.Runtime            → Core planet, features, rendering
Basanos.Interaction.Runtime → Mouse/keyboard input, selection
Basanos.Editor             → Editor windows and tools
Basanos.Topology.Editor    → Topology debugging tools
Basanos.Interaction.Editor → Interaction editor tools
Rendering                  → Isolated rendering layer
```

### Key Systems

**Topology System** (`Assets/Scripts/Topology/Runtime/`)
- Dual-primal icosahedral mesh: primal = triangular subdivision, dual = hexagonal/pentagonal cells
- `Builder.GetOrBuild(resolution)` - lazy-loads cached Dual mesh
- `Cell` = hexagonal/pentagonal cell, `CellCollection` = set of cells with boundary tracing
- Resolution determines mesh density: frequency = 2^resolution

**Features System** (`Assets/Scripts/Runtime/Features/`)
- Hierarchical tree of geological features
- **Geometry Features**: Craton, ContinentalCrust, OceanicCrust (have cell polygons)
- **Container Features**: Plate (groups features)
- **Edge Features**: RiftZone, SubductionZone, TransformFault
- **Kinematic Drivers**: RotationalAxisDriver, PointVelocityDriver, TrenchVelocityDriver
- `FeaturesManager` - singleton managing all features, persistence
- `FeatureObject` - MonoBehaviour rendering feature geometry
- `EdgeFeatureObject` - MonoBehaviour rendering edge feature polyline
- `Feature` - core data model with spherical polygons (normalized Double3 vectors)

**Kinematics System** (`Assets/Scripts/Runtime/Features/Kinematics/`)
- `DirectAppliedMotionService` - canonical owner of direct source discovery, source-local evaluation, provenance, and point/interior/boundary/halo sampling; also creates the per-run `AppliedMotionSharedContext` reused across direct, boundary, and transmitted requests
- `TransmittedAppliedMotionService` - canonical owner of propagation-domain, through-medium applied motion that reaches sampled targets; default breakup runs materialize readout samples, readout summary, readout-support samples, and compact globe-subject summary, while dense globe/per-source payloads stay optional behind `TransmittedAppliedMotionExecutionProfile`
- `VelocityResolver` - legacy per-cell resolver still used by out-of-scope callers such as edge failure and tectonics generation
- `SupercontinentBreakupAnalysis` is the active whole-planet analysis direction for interpreting transmitted motion into supercontinent-scale breakup readouts, internal cluster boundaries, and candidate corridors
- `EdgeFailureAnalysis` - detects Rift/Thrust/Transform failures
- Force propagation: Upwards, Downwards, Sideways through hierarchy (also root-to-plate for edge features)

**Planet Configuration** (`Assets/Scripts/Runtime/`)
- `PlanetSettings` - singleton ScriptableObject at `Assets/Settings/PlanetSettings.asset`
- GridMode: Triangular, Hexagonal, Mollweide projection
- ColorMode: CellIndex, Features, Plate, Clustering, etc.

### Coordinate Systems

- **Spherical**: Normalized cartesian vectors (Double3) on unit sphere
- **Cell-based**: Integer cell indices = primal vertex indices
- **Face coordinates**: (face, i, j) for precise vertex addressing
- **Tangent plane (local to cell)**: E1, E2 orthonormal basis perpendicular to cell center; used for 2D inset and projection operations

### Sphere-Surface Math Doctrine

- Treat the sphere surface as the default mathematical domain. Tangential vectors such as velocity, transmitted motion, displacement, traction, gradients, glyph directions, and interface-relative motion belong to a specific surface point's tangent plane.
- Do not add, average, subtract, compare angles, take dot products, or cluster tangent vectors from different cells as raw 3D vectors unless the operation intentionally models a global angular velocity or another explicitly sphere-native quantity.
- Before blending or comparing tangent vectors from different surface points, transport or otherwise resolve them into one named tangent frame, then project the result back onto that tangent plane.
- Prefer shared helpers such as `Rotation.ProjectOntoTangent`, `Rotation.TransportTangentVector`, `Rotation.TangentAngleDegrees`, `Cell.ProjectToTangent`, and great-circle/topology utilities over hand-rolled vector math.
- For neighboring-cell relative motion, default to transporting both cell motions into the interface midpoint tangent plane before subtraction. For cluster means or residuals, name the representative tangent frame that owns the averaged vector.

---

## Cell System

The planet surface is represented by a **dual-primal icosahedral mesh** at a configurable resolution. This is the foundational substrate all features, coloring, and rendering are built on.

### Primal Mesh (`Primal` class)

A recursively subdivided icosahedron where:
- The 20 base icosahedron faces are subdivided to frequency `f = 2^resolution`
- Vertex count: `10 * f² + 2` (e.g., resolution 3 → 10,242 vertices)
- Triangles wind counter-clockwise (outward normal)
- Each vertex has a `(face, i, j)` face-coordinate for precise addressing

Key fields: `Vertices[]` (Double3 positions), `Triangles[]`, `CoordinatesToVertex` map, `VertexToFaces` adjacency.

### Dual Mesh (`Dual` class)

Derived from the primal by a Voronoi-like dualization:
- Each **primal vertex** becomes the center of exactly one **dual cell**
- Cell boundary vertices are the centroids of surrounding primal triangles
- Result: a hexasphere with exactly **12 pentagons** (at icosahedron vertices) and all other cells as hexagons

Loaded via `Builder.GetOrBuild(resolution)` — lazy-loaded and cached by resolution.

### `Cell` Struct

The fundamental unit of the planet surface. A cell is identified by its **primal vertex index**.

| Field | Type | Meaning |
|-------|------|---------|
| `Index` | int | Primal vertex index (= dual cell ID) |
| `Centre` | Double3 | Normalized center on unit sphere |
| `Boundary` | List\<Double3\> | Ordered centroid vertices of surrounding primal triangles |
| `Neighbourhood` | List\<Vertex\> | Adjacent cell indices (6 for hex, 5 for pentagon) |
| `IsPentagon` | bool | True for the 12 icosahedron-corner cells |
| `E1, E2` | Double3 | Orthonormal tangent basis at cell center |

**Tangent plane operations on `Cell`:**
- `ProjectToTangent(v)` — projects a 3D vector onto the cell's local tangent plane
- `ToLocal(v)` / `FromLocal(q0, q1)` — convert between 3D tangent vectors and 2D (E1, E2) coordinates
- `ArcLength(a, b)` — great-circle arc length between two boundary points

### `CellCollection`

A set of cells forming the footprint of a geological feature.

| Field | Meaning |
|-------|---------|
| `Set` | `HashSet<int>` of cell indices |
| `Boundary` | `List<int>` of boundary cell indices (traced perimeter) |
| `Dual` | Reference to the dual mesh for topology queries |

**Key operations:**
- `FromPolygon(polygon, dual)` — flood-fill from a seed cell outward, including all cells whose centers lie inside the spherical polygon. Used to convert a feature's `SphericalPolygons` into a discrete cell set.
- `TraceBoundary()` — walks the perimeter of the cell set to produce an ordered boundary list.
- `GetCellsWithinPolygon()` — point-in-polygon test using spherical geometry.

### Primal ↔ Dual Relationship Summary

```
Primal vertex [index]   ←→   Dual cell [index]
  Adjacent vertices          Cell's Neighbourhood
  Adjacent triangles         Cell's Boundary vertices (triangle centroids)
```

---

## Rendering System

Features are rendered as Unity `Mesh` objects on `FeatureObject` MonoBehaviours. The pipeline converts a feature's spherical polygon into a cell-based mesh with per-vertex colors interpreted by a custom URP shader.

### Mesh Generation Pipeline (`FeatureObject.GenerateMesh`)

1. **Resolve CellCollection** — fetch (or rebuild) the cached `CellCollection` for the feature's polygon at the current resolution via `FeatureDataCache`.
2. **Per-cell mesh building** — for each cell in the collection:
   - Compute concentric inset rings from the cell boundary toward its center.
   - **Outer edge triangles**: form quads from adjacent boundary segments; vertex alpha < 0.25 → shader routes to `_EdgeColor`.
   - **Border triangles**: intermediate ring; alpha 0.25–0.75 → shader routes to `_BorderColor`.
   - **Inner fill triangles**: fan triangulation of the interior; alpha > 0.75 → shader uses vertex RGB color.
3. **Perimeter border quads** — cells on the feature boundary get an extra outward quad ring in `_BorderColor`.
4. Upload combined `vertices`, `triangles`, `colors`, `normals` arrays to a Unity `Mesh`.

**Mesh modes:**
- `Cells` — full cell-band rendering (default, highest fidelity)
- `RawPolygons` — simple polygon triangulation (faster, no edge bands)

### Shader (`FeatureCellShader.hlsl`)

A URP-compatible unlit shader. The fragment stage reads the vertex **alpha channel** to select a color source:

```
alpha < 0.25   → _EdgeColor   (cell edge lines)
0.25 ≤ alpha < 0.75  → _BorderColor  (feature perimeter band)
alpha ≥ 0.75   → vertex RGB   (cell fill, driven by CellColor)
```

Supports **spherical** (3D on sphere) and **Mollweide** (2D equal-area projection) vertex positioning. Mollweide feature fills, borders, edge features, and edit handles should all use the same central-meridian-aware projection contract.

### Color System (`CellColor.cs`)

Computes a color per cell index. 20+ modes grouped by category:

| Category | Example Modes |
|----------|---------------|
| Feature identity | `Features` (VisualColor), `Plate`, `CrustType` |
| Geological gradients | `Thickness`, `Temperature`, `OceanicAge`, `Hydration`, `Cohesion`, `FrictionCoeff`, … |
| Index-based | `CellIndex` (golden-ratio rainbow), `Clustering` |

Color results are cached in `_featureColorCache` (Dictionary\<cellIndex, Color\>) and `_plateColorCache`. Both are invalidated globally via `CellColor.InvalidateFeatureColorCache()` on resolution or feature changes.

When `PlanetSettings.ColorMode` changes, only vertex colors are recomputed — geometry is not rebuilt.

### Edge Coloring System

Edge bands (alpha < 0.25 vertices) can be colored independently via `EdgeColorMode`:

| Mode | Behavior |
|------|----------|
| `FlatColor` | All edges use `_EdgeColor` material property |
| `SameAsCell` | Edges use the cell's fill color |
| `DarkerShade` | 60% darker than cell fill |
| `NeighbourIndex` | Rainbow by neighbor index |
| `Custom` | Per-edge override via `EdgeColorSpec` list |
| `TectonicFailure` | Rift/Thrust/Transform color-coding |

`EdgeColorSpec` stores `(cellIndex, neighbourIndex, innerEdgeIndex) → Color` for sub-edge granularity.

### `FeatureDataCache`

Two-level granular caching keyed by feature ID and resolution.

**Cache flags:** `Cells`, `Boundary`, `MaterialMap`, `Area` — each can be individually invalidated.

**Invalidation triggers:**
- Feature polygon edited → `InvalidateCells` for that feature
- Resolution changed → `InvalidateAll` (global rebuild)

### Rendering Update Events

```
PlanetSettings.OnResolutionChanged   → FeatureDataCache.InvalidateAll → GenerateMesh (full rebuild)
PlanetSettings.OnColorModeChanged    → UpdateMeshColors only (no geometry change)
Timeline.OnTimeChanged               → UpdateTemporalVisibility + UpdateKinematics
Feature polygon edited               → InvalidateCells + GenerateMesh for that feature
```

## Editor Windows

Access via Unity menu:
- `Tools > Features > Feature Tools` - Main feature editor (hierarchy, geometry, drivers, timeline)
- `Tools > Features > Feature Inspector` - Separate inspector window for geometries and drivers
- `Tools > Features > Tectonic Boundaries` - Edge features and boundary authoring
- `Tools > Features > Analyses > Half-Edge Failure` - Dedicated half-edge failure conclusions and visualization
- `Tools > Features > Kinematics Tools` - Driver configuration
- `Tools > Features > Tectonics Generator` - Tectonics configuration
- `Tools > Planet > Planet Settings` - Resolution, projection, coloring
- `Tools > Planet > Overlay Visualization` - Overlay controls
- `Tools > Basanos > Interaction` - Interaction settings
- `Tools > Basanos > Debug` - Topology debugging

For new analyses, follow `Docs/ANALYSIS_SPEC.md` as the canonical doctrine for runtime/editor split, window layout, visualization, and validation.

For deep subsystem or cross-cutting behavior investigations, follow `Docs/INVESTIGATION_DOCTRINE.md` as the canonical doctrine for evidence standards, system mapping, findings taxonomy, and closeout expectations.

## Data Storage

- **Editor mode**: `Assets/Settings/FeaturesData.asset` (ScriptableObject)
- **Runtime mode**: `Application.persistentDataPath/features.json`
- **Planet data CSV**: `Assets/Data/PlanetData/` with format `#RESOLUTION=N` header

## Code Conventions

- Use region blocks to organize code sections within classes
- Namespaces follow assembly structure: `Basanos.Runtime.*`, `Basanos.Topology.Runtime.*`, etc.
- Spherical geometry uses Double3 (double-precision) for accuracy
- Singletons: FeaturesManager, Timeline, KinematicsVisualization, PlanetSettings
- On Windows, avoid giant combined patches across many files. Tooling can reject them because the patch payload and deep paths are too large.
- Anticipate that limit up front. For broad Windows changes, especially new doc or plan batches in deep folders, default to smaller file-by-file or hunked patches before trying a one-shot combined patch.
- Prefer this fallback order when a change is broad: patch one file at a time, split large files into smaller hunks, scaffold long docs first and fill them in follow-up patches, and create new docs in separate file-by-file steps.
- When completing work on a feature, update that feature's spec `.md` file before considering the task done if one exists. Treat the spec refresh as part of implementation closeout, not optional follow-up documentation.
- For deep investigations, use `Docs/INVESTIGATION_DOCTRINE.md` to structure the system map, findings, open questions, and recommendations before proposing broad changes.
- UI doctrine: every user-facing control should explain itself with a tooltip, inline help text, or another immediately discoverable in-window explanation. For scientific or threshold controls, include the unit and what changing it means.
- Scientific-constant doctrine: if a scientifically meaningful constant materially affects interpretation, it must not be source-only. Give it at least two discoverable cues in product surfaces, classify whether it is literature-backed, heuristic, display/readability, or implementation detail, and disclose normalization/remapping constants where users see the result.

## Key Patterns

- URP rendering callback: use `RenderPipelineManager.endCameraRendering` (not `Camera.onPostRender`)
  for custom GL rendering in MonoBehaviours. Guard with `cam.cameraType != CameraType.SceneView &&
  cam.cameraType != CameraType.Game` to skip thumbnail/preview cameras.
  See `EdgeFeatureObject.cs`.
- `Feature.ISerializationCallbackReceiver` handles polygon serialization
- `FeatureDataCache` provides granular caching with dirty flags per feature
- Events: `PlanetSettings.OnResolutionChanged`, `Timeline.OnTimeChanged` drive updates
- Editor reload: systems reconstruct state via `[InitializeOnLoadMethod]`
- `FeatureInspectorWindow.MultiSelection.cs` — batch Set Parent and Reorder operations for multi-selected features
- `FeatureWindowHelpers` — shared static utilities across tools windows
- `FeatureToolsWindowState.Instance` — static singleton shared between windows, uses `OnSelectionChanged` for cross-window repaint
- Shift-select range anchoring — uses `SelectionAnchorFeatureId`, set only on plain or Ctrl-click, never Shift-click
- CTRL-aware button pattern — check `Event.current.control` before rendering GUI components, but cache the modifier state as a local variable when handling delayCall-deferred clicks (because `Event.current` is invalid in the delayed frame).
- `AnalysisRunner` + `AnalysisVisualizationHost` — feature analyses execute through shared runtime contracts and render through `KinematicsVisualization.GetAnalysisVisualizationHost()` in both edit mode and play mode.
- `FeatureDataCache.GetCellCollectionForFeatureOrDescendants()` / `GetMaterialMapForFeatureOrDescendants()` — preferred container-feature analysis path; do not reintroduce bespoke descendant aggregation helpers.
- **Polyline editor** — lives in `FeatureInspectorWindow.PolylineEditor.cs`; state persisted in `FeatureToolsWindowState`. Mode 1 (Free) snaps clicks to cell centers. Mode 2 (Anchor) snaps to boundary cells of a chosen geometry feature; margin offsets the rendered path outward.

## Important Classes

| Class | Location | Purpose |
|-------|----------|---------|
| `Dual` | Topology/Runtime/DualSubdividedIcosahedron | Hexagonal mesh topology |
| `CellCollection` | Topology/Runtime/DualSubdividedIcosahedron | Set of cells with boundary |
| `Feature` | Runtime/Features/Data | Geological feature data (`FillColor`/`BorderColor` replace old `VisualColor`) |
| `EdgeFeatureData` | Runtime/Features/Data | Edge feature data base class. Fields: `Points`, `Closed`, `AnchorFeatureID`, `AnchorMarginKm`, `AnchorCellIndices`, `AnchorResolution`. `IsAnchorMode` derived property. |
| `SubductionZoneData` | Runtime/Features/Data | Subduction kinematics data |
| `FeaturesManager` | Runtime/Features | Feature lifecycle management |
| `FeatureObject` | Runtime/Features | Feature mesh rendering |
| `EdgeFeatureObject` | Runtime/Features | Edge feature polyline rendering via RenderPipelineManager.endCameraRendering (URP). Cell-to-cell A* path visualization. |
| `DirectAppliedMotionService` | Runtime/Features/Kinematics/AppliedMotion | Canonical direct source-discovery/evaluation owner used for source explanation and direct-field sampling |
| `TransmittedAppliedMotionService` | Runtime/Features/Kinematics/AppliedMotion/Transmitted | Canonical propagation-domain transmission owner used for the motion field that feeds Supercontinent Breakup |
| `VelocityResolver` | Runtime/Features/Kinematics/Drivers | Resolves driver velocities |
| `PlanetSettings` | Runtime | Global planet configuration |
| `TectonicBoundariesWindow` | Editor/Features/TectonicBoundariesWindow | Edge features list plus handoff to FeatureInspectorWindow for editing and to the dedicated Half-Edge Failure analysis window for conclusions/visualization. |

## Active Refactor: FeatureToolsWindow

**Plan documents:** `Docs/refactor/`
**Progress tracker:** `Docs/refactor/WALKTHROUGH.md`

When implementing any phase from the refactor plan:
1. Read the phase document (e.g., `PHASE_1_STATE_CONTAINER.md`) before starting
2. Follow the implementation steps exactly as specified
3. **REQUIRED:** After completing a phase, update `WALKTHROUGH.md`:
   - Change phase status from "Not Started" to "Complete" in the summary table
   - Fill in Started/Completed dates in the Progress Log section
   - Add implementation notes describing what was done
   - Record any architectural decisions in the Key Decisions Log
