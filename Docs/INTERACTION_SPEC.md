# Interaction System — Specification

> **Document status:** Current as of `2026-05-09` (updated for Mollweide contour-loop rendering)
> **Codebase version:** Basanos v4
> **Primary assembly:** `Basanos.Interaction.Runtime` / `Basanos.Interaction.Editor`
> **Source files:**
> - `Assets/Scripts/Interaction/Runtime/InteractionManager.cs`
> - `Assets/Scripts/Interaction/Runtime/InteractionController.cs`
> - `Assets/Scripts/Interaction/Runtime/InteractionSettings.cs`
> - `Assets/Scripts/Interaction/Runtime/EntityType.cs`
> - `Assets/Scripts/Interaction/Runtime/Rendering/ProjectedShapeRenderer.cs`
> - `Assets/Scripts/Interaction/Runtime/Rendering/BrushRenderer.cs`
> - `Assets/Scripts/Interaction/Runtime/Rendering/SmallCircleRenderer.cs`
> - `Assets/Scripts/Interaction/Runtime/Rendering/CellCollectionRenderer.cs`
> - `Assets/Scripts/Interaction/Editor/InteractionDrawer.cs`
> - `Assets/Scripts/Interaction/Editor/InteractionToolsWindow.cs`
> - `Assets/Scripts/Interaction/Editor/UI/InteractionToolsWindowUI.cs`

> ⚠️ **Known bugs:** Several bugs are documented in Section 11.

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

The Interaction system provides unified mouse/keyboard input handling for the planetary sphere. It translates raw pointer events into meaningful geological selections: a set of hexagonal cells (for feature painting), a specific geological feature (for inspection/editing), or a precise point on a polygon edge (for geometry editing). These selections are broadcast as typed C# events to any subscriber — the Feature Tools window, the kinematics system, the topology debug overlay, and so on.

The system has four discrete interaction modes. **RegionSelection** is the default: the user hovers over the sphere and sees a brush preview, clicks to commit a selected cell region whose shape is controlled by `CellRegionSpec` (single cell or grown BFS blob). **FeatureSelection** instead hits-tests every geological feature's spherical polygon in layer order and returns the topmost match. **PolygonPointCapture** snaps the click to the nearest point on a set of polygon edges using a great-circle arc projection, enabling precise vertex placement during feature editing. **PaintBrush** enables continuous drag-to-paint: holding LMB while in this mode fires `OnPaintBrushApplied(HashSet<int>)` for each drag event, delivering a snapshot of the brush region to subscribers (e.g., `PlanetDataBrushWindow`) for writing `MaterialData` into cells. No Shift modifier is required — the mode itself authorises painting.

All four modes work in both Play Mode (via `UnityEngine.Input`) and Editor Scene View (via `SceneView.duringSceneGui` hooks registered by the nested `[InitializeOnLoad]` class `EditorHooks`). For `RegionSelection`, `FeatureSelection`, and `PolygonPointCapture`, the same `ProcessHover(Ray)` and `ProcessClick(Ray)` methods are called from both contexts. For `PaintBrush`, a separate `ProcessPaintBrush(Ray)` method is called — from `HandleEditorPaintBrush()` in the editor and from `HandlePaintBrush(Vector3)` in Play Mode.

The visual feedback layer uses three specialized renderers. `SmallCircleRenderer` draws a geodesic circle (small circle on the sphere) using Unity `LineRenderer` objects. `CellCollectionRenderer` renders the contour of a `CellCollection`. `BrushRenderer` is a composite that chooses between these two based on `BrushMode`. As of the visualization cutover, hit-testing and preview rendering follow the shared `VisualizationService` context rather than an interaction-owned projection setting. All renderers are created with `HideFlags.HideAndDontSave` so they do not dirty the scene or persist across domain reloads, but they must be explicitly cleaned up.

### 1.2 What This System Is NOT

The system does not physically intersect geometry. Picking goes through `VisualizationService.TryRaycastSurface()`, which resolves either an analytic sphere hit in Orthographic 3D or a projected-plane hit in Mollweide and always returns a shared spherical direction.

The system does not perform selection persistence. `SelectedRegionCells`, `SelectedFeature`, and `LastCapturedPolygonPoint` are in-memory properties on `InteractionController`. They are not serialized and do not survive domain reloads or scene reloads.

The system does not render geological features themselves. Feature geometry (colored hexagon meshes) is rendered by `FeatureObject` in the Runtime assembly. The Interaction system only renders the brush preview and selection contour.

The system does not filter or validate selections against geological rules (e.g., checking if a cell belongs to a specific plate). Consumers must apply their own domain logic after receiving the raw selection events.

### 1.3 Relationship to the Simulation

If this system is removed, users lose the ability to interactively pick cells, select features, or capture polygon points. Feature editing workflows in the Feature Tools window become inaccessible (its selection display shows a warning). The topology debug overlay loses auto-sync with the current cell selection. All other simulation systems continue to function as the system has no direct effect on geological data.

---

## 2. Architecture

### 2.1 File Structure

```
Assets/Scripts/Interaction/
├── Runtime/                                    # Basanos.Interaction.Runtime assembly
│   ├── Basanos.Interaction.Runtime.asmdef
│   ├── EntityType.cs                           # Enum: Vertex/Triangle/Hexagon
│   ├── InteractionController.cs                # Selection state machine + event hub
│   ├── InteractionManager.cs                   # Input handling + raycasting + EditorHooks
│   ├── InteractionSettings.cs                  # ScriptableObject configuration
│   └── Rendering/
│       ├── ProjectedShapeRenderer.cs           # Abstract base (color, lineWidth, SafeDestroy)
│       ├── BrushRenderer.cs                    # Composite: delegates to Circle or Contour
│       ├── SmallCircleRenderer.cs              # Geodesic circle via LineRenderers
│       └── CellCollectionRenderer.cs           # Canonical contour-loop mesh renderer
└── Editor/                                     # Basanos.Interaction.Editor assembly (Editor-only)
    ├── Basanos.Interaction.Editor.asmdef
    ├── InteractionDrawer.cs                    # Editor static class: wires controller events → renderers
    ├── InteractionToolsWindow.cs               # EditorWindow: configuration UI + manual controls
    └── UI/
        └── InteractionToolsWindowUI.cs         # Static UI helpers (stateless draw functions)
```

### 2.2 Assembly

**Runtime Assembly:** `Basanos.Interaction.Runtime`
(`Assets/Scripts/Interaction/Runtime/Basanos.Interaction.Runtime.asmdef`)
**Editor Only:** No (runs in both Editor and Player builds)

**Dependencies (consumed by runtime):**
- `Unity.Mathematics` — `float3`, `math` utilities
- `Basanos.Utilities` — `Double3`, `SphereProjection`, `Mollweide`, `Sphere`, `Geographic`
- `Basanos.Topology.Runtime` — `Dual`, `Vertex`, `CellRegionSpec`, `CellCollection`, `Builder`
- `Basanos.Runtime` — `PlanetSettings`, `FeaturesManager`, `Feature`

**Editor Assembly:** `Basanos.Interaction.Editor`
(`Assets/Scripts/Interaction/Editor/Basanos.Interaction.Editor.asmdef`)
**Editor Only:** Yes (`includePlatforms: ["Editor"]`)

**Dependencies (consumed by editor):**
- All runtime dependencies above
- `Basanos.Interaction.Runtime` — `InteractionManager`, `InteractionController`, `InteractionSettings`

**Dependents (assemblies that consume Basanos.Interaction.Runtime):**
- `Basanos.Editor` — `FeatureToolsWindow` reads `InteractionController` for selection display
- `Basanos.Topology.Editor` — `InteractionSelectionDebugSync` syncs to topology debug overlay

**Assembly constraint notes:** The runtime assembly references `Basanos.Runtime`, which means adding new runtime dependencies must not violate the assembly order in CLAUDE.md. The editor assembly cannot be referenced by any runtime assembly.

### 2.3 Class Relationships

```
InteractionManager (MonoBehaviour)
├── has ref → InteractionSettings (ScriptableObject)
├── has ref → InteractionController (MonoBehaviour, sibling on same GameObject)
├── spawns → BrushRenderer (hidden child GameObject)
│               └── spawns → SmallCircleRenderer or CellCollectionRenderer
├── uses → VisualizationService.TryRaycastSurface() (Runtime)
├── uses → ProjectedTopology.GeographicToVertex() (Runtime)
├── uses → FeaturesManager (singleton, runtime-found)
├── uses → Double3.IsInsideSphericalPolygon() (polygon containment)
└── contains → EditorHooks (nested [InitializeOnLoad] static class)
                    └── hooks → SceneView.duringSceneGui

InteractionController (MonoBehaviour)
├── has ref → InteractionSettings (for topology resolution)
├── uses → Builder.GetOrBuild() (lazy dual mesh)
├── uses → CellRegionSpec.BuildRegion() (region expansion)
├── fires → SelectedRegionChanged, HoveredRegionChanged
├── fires → SelectedFeatureChanged, OnFeatureClicked
├── fires → OnModeEntered, OnModeExited, OnVertexClicked, OnPolygonPointCaptured
└── exposes → RegionChangedEvent (UnityEvent wrapper for Inspector wiring)

InteractionSettings (ScriptableObject) ← Assets/Settings/InteractionSettings.asset
├── may delegate → PlanetSettings.GetInstance() (for resolution/radius)
└── builds → CellRegionSpec via BuildSpec(Vertex)

InteractionDrawer ([InitializeOnLoad] static, Editor-only)
├── finds → InteractionManager (via FindFirstObjectByType)
├── subscribes → InteractionController.SelectedRegionChanged
├── subscribes → InteractionController.HoveredRegionChanged
├── subscribes → InteractionController.OnModeEntered
└── manages → CellCollectionRenderer (selection contour)

InteractionToolsWindow (EditorWindow)
├── finds → InteractionManager + InteractionController
├── uses → SerializedObject for manager + settings
├── subscribes → SelectedRegionChanged, SelectedFeatureChanged, OnModeEntered, OnPolygonPointCaptured
├── uses reflection → EditorHooks.SetEnabled / EditorHooks.ClearCache
└── uses reflection → IsBrushEnabled property setter on InteractionController
```

### 2.4 Partial Class Organization

The window itself is not partial (no partials here). `InteractionManager` has a nested non-partial static class for editor hooks. The UI helpers are separated into `InteractionToolsWindowUI` (pure stateless draw functions) and `InteractionToolsWindow` (stateful EditorWindow).

---

## 3. Data Models

### 3.1 `InteractionSettings` — `Runtime/InteractionSettings.cs`

**Type:** `class` (ScriptableObject)
**Namespace:** `Basanos.Interaction.Runtime`
**Serializable:** Yes (ScriptableObject inherits from Object)

#### Fields

| Field | Type | Serialized | Default | Description |
|-------|------|------------|---------|-------------|
| `DefaultIsEnabled` | `bool` | Yes | `true` | Initial value of `IsEnabled` on the controller at `Awake` |
| `DefaultIsBrushEnabled` | `bool` | Yes | `true` | Initial value of `IsBrushEnabled` on the controller at `Awake` |
| `UsePlanetSettings` | `bool` | Yes | `true` | When true, `GetResolution()` and `GetRadius()` delegate to `PlanetSettings` |
| `Resolution` | `int` | Yes | `3` | Override resolution when `UsePlanetSettings = false` (range 0–8) |
| `Radius` | `float` | Yes | `100f` | Override radius when `UsePlanetSettings = false` |
| `EntityType` | `EntityType` | Yes | `Hexagon` | Entity type for selection (currently informational, not used for dispatch) |
| `RegionMode` | `CellRegionSpec.RegionMode` | Yes | `Growth` | Single cell or grown region |
| `Seed` | `int` | Yes | `-1` | Random seed; `-1` maps to `null` in `BuildSpec`, meaning random per-spec-build |
| `GrowthRadius` | `int` | Yes | `0` | BFS growth radius in cells (range 0–100) |
| `GrowthRandomness` | `double` | Yes | `0d` | Noise factor on BFS frontier (0 = perfect circle, 1 = maximally random) |

#### Methods

| Method | Signature | Description |
|--------|-----------|-------------|
| `GetInstance` | `static InteractionSettings GetInstance()` | Loads from `Assets/Settings/InteractionSettings.asset` in Editor, `Resources.Load` in builds |
| `GetResolution` | `int GetResolution()` | Returns `PlanetSettings.GetResolution()` if `UsePlanetSettings`, else `Resolution` |
| `GetRadius` | `float GetRadius()` | Returns `PlanetSettings.GetRadius()` if `UsePlanetSettings`, else `Radius` |
| `BuildSpec` | `CellRegionSpec BuildSpec(Vertex vertex)` | Constructs a `CellRegionSpec` struct from current field values |

#### Design Notes

`InteractionSettings` is a ScriptableObject rather than a component field so it can be shared across multiple scene configurations and modified via the editor without touching the GameObject hierarchy. The `DEFAULT_PATH = "Assets/Settings/InteractionSettings.asset"` is a convention, not enforced by Unity — if the asset is moved, `GetInstance()` silently returns null in Editor.

The `Seed = -1` convention is specific to this system: it maps to `int? seed = null` in `BuildSpec`, and `null` means the spec will pick a random seed each call. A fixed seed produces a deterministic random growth shape.

---

### 3.2 `InteractionController` — `Runtime/InteractionController.cs`

**Type:** `class` (MonoBehaviour)
**Namespace:** `Basanos.Interaction.Runtime`

#### Fields (inspector)

| Field | Type | Serialized | Default | Description |
|-------|------|------------|---------|-------------|
| `selectionSettings` | `InteractionSettings` | `[SerializeField]` | — | Settings for region building; auto-loaded via `GetInstance()` in `Awake` if null |
| `rebuildOnEnable` | `bool` | `[SerializeField]` | `true` | Re-run `RebuildSelectedRegion/HoveredRegion` on `OnEnable` |
| `OnSelectedRegionChangedEvent` | `RegionChangedEvent` | `public` (UnityEvent) | — | Inspector-wirable equivalent of `SelectedRegionChanged` |
| `OnHoveredRegionChangedEvent` | `RegionChangedEvent` | `public` (UnityEvent) | — | Inspector-wirable equivalent of `HoveredRegionChanged` |

#### Properties (public read, private set)

| Property | Type | Description |
|----------|------|-------------|
| `IsEnabled` | `bool` | Whether the controller is active; gates `RebuildSelectedRegion` |
| `IsBrushEnabled` | `bool` | Whether brush preview should be shown; checked by `InteractionManager.ProcessHover` |
| `Mode` | `InteractionMode` | Current mode (`RegionSelection`, `FeatureSelection`, `PolygonPointCapture`) |
| `SelectedRegionSpec` | `CellRegionSpec` | The spec used to generate the last selected region |
| `SelectedRegionCells` | `HashSet<int>` | Cell indices in the selected region |
| `SelectedAnchorCell` | `int` | Dual cell index of the selection center |
| `SelectedAnchorPosition` | `Double3` | Normalized sphere position of the selection center |
| `HoveredRegionSpec` | `CellRegionSpec` | The spec for the current hover region |
| `HoveredRegionCells` | `HashSet<int>` | Cell indices in the hovered region |
| `SelectedFeature` | `Feature` | Currently selected feature (null if none) |
| `CaptureTargetPolygons` | `List<List<Double3>>` | Derived from `SelectedFeature.SphericalPolygons`; null if no feature selected |
| `LastCapturedPolygonPoint` | `Double3?` | Last point captured in `PolygonPointCapture` mode |

#### Events (C#)

| Event | Signature | Fired when |
|-------|-----------|------------|
| `SelectedRegionChanged` | `Action<CellRegionSpec?, HashSet<int>, int, Double3>` | Selected region is rebuilt |
| `HoveredRegionChanged` | `Action<CellRegionSpec?, HashSet<int>>` | Hovered region is rebuilt |
| `SelectedFeatureChanged` | `Action<Feature>` | Selected feature changes (including to null) |
| `OnModeExited` | `Action<InteractionMode>` | Immediately before mode changes (carries old mode) |
| `OnModeEntered` | `Action<InteractionMode>` | Immediately after mode changes (carries new mode) |
| `OnFeatureClicked` | `Action<Feature, Double3>` | Feature was clicked in FeatureSelection mode |
| `OnPolygonPointCaptured` | `Action<Double3>` | Point on polygon edge was captured |
| `OnVertexClicked` | `Action<Vertex, Double3>` | Vertex was clicked in RegionSelection mode |
| `OnPaintBrushApplied` | `Action<HashSet<int>>` | Paint stroke touches the brush region (PaintBrush mode, LMB only) |
| `OnEraseBrushApplied` | `Action<HashSet<int>>` | Erase stroke touches the brush region (PaintBrush mode, RMB only) |

#### Nested Types

```csharp
public enum InteractionMode {
    RegionSelection,      // Brush-based cell region
    FeatureSelection,     // Click to select topmost feature
    PolygonPointCapture,  // Click to snap to nearest polygon edge point
    PaintBrush            // Hold LMB + drag to continuously paint MaterialData into cells
}

[Serializable]
public class RegionChangedEvent : UnityEvent<CellRegionSpec?, HashSet<int>, int, Double3> { }
```

#### Internal Methods (called by InteractionManager only)

| Method | Description |
|--------|-------------|
| `NotifyVertexClicked(Vertex, Double3)` | Sets selected + hovered vertex, triggers rebuild, fires `OnVertexClicked` |
| `NotifyFeatureClicked(Feature, Double3)` | Sets selected feature, fires `OnFeatureClicked` |
| `NotifyPolygonPointCaptured(Double3)` | Sets `LastCapturedPolygonPoint`, fires `OnPolygonPointCaptured` |
| `NotifyPaintBrushApplied(HashSet<int>)` | Fires `OnPaintBrushApplied` with a snapshot of the current brush region |
| `NotifyEraseBrushApplied(HashSet<int>)` | Fires `OnEraseBrushApplied` with a snapshot of the current erase region |

---

### 3.3 `InteractionManager` — `Runtime/InteractionManager.cs`

**Type:** `class` (MonoBehaviour)
**Namespace:** `Basanos.Interaction.Runtime`

#### Inspector Fields

| Field | Type | Serialized | Default | Description |
|-------|------|------------|---------|-------------|
| `sceneCamera` | `Camera` | `public` | null | Camera for `ScreenPointToRay`. Falls back to `Camera.main` |
| `settings` | `InteractionSettings` | `public` | — | Auto-loaded in `Awake` if null |
| `controller` | `InteractionController` | `public` | — | Must be assigned (no auto-find at runtime) |
| `sphereTransform` | `Transform` | `public` | null | Optional transform for off-origin sphere center (not currently used by raycast, present as inspector reference) |
| `selectionMouseButton` | `int` | `public` | `0` | Mouse button for play-mode click (0=Left) |
| `requireModifier` | `bool` | `public` | `false` | Whether modifier key must be held in play mode |
| `modifierKey` | `ModifierKey` | `public` | `Shift` | Which modifier key (when `requireModifier = true`) |

#### State Fields

| Field | Type | Attribute | Description |
|-------|------|-----------|-------------|
| `hasHover` | `bool` | `[HideInInspector]` | True when a valid hover vertex exists |
| `hoveredVertex` | `Vertex` | `[HideInInspector]` | Currently hovered primal vertex |
| `hoveredPosition` | `Double3` | `[HideInInspector]` | Sphere surface position under cursor |
| `_activeCamera` | `Camera` | private | Resolved camera each Update |
| `_brushRenderer` | `BrushRenderer` | private | Child renderer; recreated if destroyed |

#### Nested Class: `EditorHooks`

`[InitializeOnLoad]` private static nested class. Hooks into `SceneView.duringSceneGui` to relay editor mouse events to `ProcessHover` / `ProcessClick` / `ProcessPaintBrush` / `ProcessEraseBrush`. The static constructor registers the handler; editor reload re-registers. Registers `AssemblyReloadEvents.beforeAssemblyReload` to reset `_isPainting = false` and `_isErasing = false`. Has `SetEnabled(bool)` and `ClearCache()` public static methods (accessed via reflection by `InteractionToolsWindow.ToggleEditorHooks`).

The `OnSceneGUI` handler calls three sub-handlers:
- `HandleEditorHover()` — processes `MouseMove`/`Repaint` events via `ProcessHover(ray)`
- `HandleEditorClick()` — processes **Shift + LMB** (`e.shift && e.button == 0 && !e.alt`) via `ProcessClick(ray)`; **guarded: returns immediately if mode is `PaintBrush`**
- `HandleEditorPaintBrush()` — processes LMB `MouseDown`/`MouseDrag`/`MouseUp` via `ProcessPaintBrush(ray)` and RMB equivalents via `ProcessEraseBrush(ray)`; **only active when mode is `PaintBrush`**

**Critical hardcoded behavior — editor click:** `HandleEditorClick` requires **Shift + Left Mouse Button** for `RegionSelection`, `FeatureSelection`, and `PolygonPointCapture` modes. This ignores `selectionMouseButton`, `requireModifier`, and `modifierKey` on the manager. These settings only apply in Play Mode.

**Critical hardcoded behavior — paint/erase brush:** `HandleEditorPaintBrush` uses **unmodified LMB/RMB** (no Shift required). `_isPainting` is set to `true` on LMB `MouseDown` and reset to `false` on LMB `MouseUp`. `_isErasing` tracks RMB equivalently. `MouseDrag` events are processed while their respective flag is `true`. All event types call `e.Use()` to prevent the Scene View camera from orbiting during a paint/erase stroke.

---

### 3.4 `CellRegionSpec` — `Assets/Scripts/Topology/Runtime/DualSubdividedIcosahedron/CellRegionSpec.cs`

Defined in `Basanos.Topology.Runtime`, not the interaction assembly, but used throughout. This is a struct (value type).

| Field | Type | Description |
|-------|------|-------------|
| `Mode` | `RegionMode` | `Single` or `Growth` |
| `Vertex` | `Vertex` | The primal vertex at the center of the region |
| `Seed` | `int?` | Random seed; null = pick a seed |
| `GrowthOptions` | `(int radius, double randomness)?` | Only valid for `Growth` mode |

`BuildRegion(Dual topology)` converts the spec into a `HashSet<int>` of cell indices: for `Single`, returns `{ centerIndex }`; for `Growth`, uses `CellCollection.Grow(radius, options)` (BFS with noise frontier).

---

### 3.5 `BrushRenderer` — `Runtime/Rendering/BrushRenderer.cs`

**Type:** `class` (MonoBehaviour)
Created at runtime as a hidden child of `InteractionManager`. Never attached manually in the scene.

| Field | Type | Serialized | Description |
|-------|------|------------|-------------|
| `interactionSettings` | `InteractionSettings` | `[SerializeField] public` | Configuration forwarded to child renderers |
| `brushMode` | `BrushMode` | `[SerializeField]` | `Circle` or `Contour` |
| `color` | `Color` | `[SerializeField]` | Black at 85% alpha by default |
| `lineWidth` | `float` | `[SerializeField]` | `2f` |

`Show(Vertex centerVertex, CellRegionSpec spec)`: builds `CellCollection`, then delegates to `SmallCircleRenderer` (Circle mode) or `CellCollectionRenderer` (Contour mode). Contains an inner `[InitializeOnLoad]` class `EditorCleanup` that removes stale hidden GameObjects named `"BrushRenderer"`, `"BrushCircle"`, `"BrushContour"` on domain reload, `beforeAssemblyReload`, and editor quit.

---

### 3.6 `ProjectedShapeRenderer` — `Runtime/Rendering/ProjectedShapeRenderer.cs`

Abstract MonoBehaviour base. Provides:
- `Settings` (get/set `InteractionSettings`)
- `Color` (get/set, triggers `OnColorChanged()`)
- `LineWidth` (get/set, triggers `OnLineWidthChanged()`)
- Protected helpers: `GetVisualizationContext()`, `GetBaseSphereRadius()`, `GetLayerSphereRadius()`, `GetLayerMapDepth()`
- Static `SafeDestroy(Object)`: uses `DestroyImmediate` in editor, `Destroy` in play mode
- Abstract `Hide()` and `Cleanup()` (called from `OnDestroy`)

---

### 3.7 `EntityType` — `Runtime/EntityType.cs`

Simple enum stored in `InteractionSettings.EntityType`. Currently informational — it is stored and displayed in the UI but does not alter dispatch behavior. Possible future use: switch between vertex-level, triangle-level, and cell-level selection.

```csharp
public enum EntityType { Vertex, Triangle, Hexagon }
```

---

## 4. How It Works

### 4.1 Hover Processing

**Triggered by:** Play Mode `Update()` (every frame) or Editor `SceneView.duringSceneGui` on `MouseMove` / `Repaint` events.
**Entry point:** `InteractionManager.ProcessHover(Ray ray)` (`InteractionManager.cs:128`)

```
ProcessHover(Ray ray)
│
├── Guard: settings != null && controller != null
├── Guard: controller.IsEnabled && controller.IsBrushEnabled
│       (if brush disabled → ClearHover(), return)
│
├── VisualizationService.TryRaycastSurface(ray)
│   → bool hit + VisualizationSurfaceHit
│
├── ProjectedTopology.GeographicToVertex(topology, Sphere.ToGeographic(hit.SphericalDirection))
│   → Vertex? vertex
│
├── If vertex found:
│   ├── hasHover = true
│   ├── hoveredVertex = vertex.Value
│   ├── hoveredPosition = hit.SphericalDirection
│   ├── controller.SetHoveredVertex(hit.SphericalDirection, vertex.Value, rebuild: true)
│   │       → RebuildHoveredRegion()
│   │           → spec = settings.BuildSpec(vertex)
│   │           → cells = spec.BuildRegion(topology)
│   │           → HoveredRegionChanged?.Invoke(spec, cells)
│   │           → OnHoveredRegionChangedEvent?.Invoke(...)
│   ├── OnHoverChanged?.Invoke(vertex.Value)
│   ├── EnsureBrushRenderer()
│   └── brushRenderer.Show(vertex.Value, spec)
│
└── If no hit: ClearHover()
```

**Key invariant:** `OnHoverChanged` carries the `Vertex?` (null when cleared). `HoveredRegionChanged` carries the full `CellRegionSpec?` and `HashSet<int>`. These are separate events with different payloads.

**What can go wrong:** If `settings.UsePlanetSettings = true` and `PlanetSettings` is not yet initialized, `GetResolution()` will fail. The topology `Builder.GetOrBuild` is called inline each hover; it is cached by resolution so it is O(1) on subsequent calls.

---

### 4.2 Click Processing

**Triggered by:** Play Mode `Input.GetMouseButtonDown(selectionMouseButton)` or Editor Shift+Left-Click.
**Entry point:** `InteractionManager.ProcessClick(Ray ray)` (`InteractionManager.cs:162`)

```
ProcessClick(Ray ray)
│
├── Guard: settings != null && controller != null && controller.IsEnabled
│
├── VisualizationService.TryRaycastSurface(ray)
│   → bool hit + VisualizationSurfaceHit
│   (if miss → return)
│
├── Fire click events:
│   ├── Projected-plane hit: OnPlaneClicked?.Invoke(hit.SphericalDirection)
│   └── Sphere hit: OnSphereClicked?.Invoke(hit.SphericalDirection)
│
└── Switch on controller.Mode:
    │
    ├── RegionSelection:
    │   ├── ProjectedTopology.GeographicToVertex() → Vertex?
    │   └── If vertex found:
    │       ├── controller.NotifyVertexClicked(vertex, surfacePos)
    │       │       → SetSelectedVertex() → RebuildSelectedRegion()
    │       │           → spec = settings.BuildSpec(vertex)
    │       │           → cells = spec.BuildRegion(topology)
    │       │           → SelectedRegionChanged?.Invoke(spec, cells, anchorCell, anchorPos)
    │       │           → OnSelectedRegionChangedEvent?.Invoke(...)
    │       │       → OnVertexClicked?.Invoke(vertex, surfacePos)
    │       ├── Update local hasHover/hoveredVertex state
    │       └── If brush enabled: brushRenderer.Show(vertex, spec)
    │
    ├── FeatureSelection:
    │   ├── FindTopmostFeatureAtPoint(surfacePos)
    │   │   → iterate FeaturesManager.GetFeaturesInLayerOrder()
    │   │   → foreach feature with geometry: Double3.IsInsideSphericalPolygon()
    │   │   → return first match or null
    │   └── controller.NotifyFeatureClicked(feature, surfacePos)
    │           → SetSelectedFeature(feature)
    │               → SelectedFeature = feature
    │               → SelectedFeatureChanged?.Invoke(feature)
    │           → OnFeatureClicked?.Invoke(feature, surfacePos)
    │
    └── PolygonPointCapture:
        ├── Guard: controller.CaptureTargetPolygons != null
        ├── GetClosestPolygonEdgePoint(surfacePos, polygons)
        │   → foreach polygon edge: ClosestPointOnGreatCircleArc(point, A, B)
        │   → return closest normalized point
        └── controller.NotifyPolygonPointCaptured(point)
                → LastCapturedPolygonPoint = point
                → OnPolygonPointCaptured?.Invoke(point)
```

---

### 4.3 Region Building

**Entry point:** `InteractionController.RebuildSelectedRegion()` (`InteractionController.cs:292`)

The region is rebuilt any time the selection center changes or settings are reapplied. The process:
1. Guard: `IsEnabled`, `selectionSettings != null`, `topology != null`, `_hasSelectedVertex`
2. `spec = selectionSettings.BuildSpec(_selectedVertex)` — constructs `CellRegionSpec`
3. `cells = spec.BuildRegion(topology)` — for `Single`: returns `{centerIndex}`; for `Growth`: BFS from center with noise
4. `anchorCell = topology.GetCellByVertex(_selectedVertex).Index`
5. Fire `SelectedRegionChanged` and `OnSelectedRegionChangedEvent`

The hovered region follows the same logic in `RebuildHoveredRegion()` but does not track anchor cell/position.

---

### 4.4 Closest Point on Great-Circle Arc

**Entry point:** `InteractionManager.ClosestPointOnGreatCircleArc(Double3 point, Double3 a, Double3 b)` (`InteractionManager.cs:371`)

Used by `PolygonPointCapture` mode. Algorithm:
1. Normalize all inputs
2. Compute arc normal `n = Cross(A, B)`. If degenerate (antipodal or coincident), return closer endpoint.
3. Project `P` onto the great-circle plane: `P' = P - n(n·P)`, normalize. If at a pole of the great circle, return closer endpoint.
4. Check if `P'` is within the arc: `Cross(A, P') · Cross(A, B) ≥ 0` AND `Cross(P', B) · Cross(A, B) ≥ 0`
5. If within arc: return `P'`. Otherwise return the closer of `A` or `B` by angular distance.

The outer `GetClosestPolygonEdgePoint` iterates all edges of all polygons using `Double3.Angle` as the distance metric, returning the globally closest normalized point.

---

### 4.5 Paint Brush Processing

**Triggered by:** Play Mode `Update() → HandlePaintBrush(screenPos)` (while `Input.GetMouseButton(selectionMouseButton)` for paint or `Input.GetMouseButton(1)` for erase) or Editor `HandleEditorPaintBrush()` (on `MouseDown`/`MouseDrag` in `PaintBrush` mode).
**Entry point:** `InteractionManager.ProcessPaintBrush(Ray ray)` or `ProcessEraseBrush(Ray ray)`

```
ProcessPaintBrush(Ray ray)
│
├── Guard: settings != null && controller != null
├── Guard: controller.IsEnabled
├── Guard: controller.Mode == PaintBrush
│       (if not in PaintBrush mode → return immediately)
│
├── VisualizationService.TryRaycastSurface(ray)
│   → bool hit + VisualizationSurfaceHit
│   (if miss → return)
│
├── ProjectedTopology.GeographicToVertex(topology, Sphere.ToGeographic(hit.SphericalDirection))
│   → Vertex? vertex
│   (if no vertex → return)
│
├── controller.SetHoveredVertex(surfacePos, vertex, rebuild: true)
│       → RebuildHoveredRegion()
│           → HoveredRegionChanged?.Invoke(spec, cells)
│               → InteractionDrawer.OnHoveredRegionChanged() → brush preview update
│
├── spec = settings.BuildSpec(vertex.Value)
├── cells = spec.BuildRegion(topology)
│
├── If cells != null && cells.Count > 0:
│   └── controller.NotifyPaintBrushApplied(new HashSet<int>(cells))
│           → OnPaintBrushApplied?.Invoke(snapshot)
│               → PlanetDataBrushWindow.OnPaintBrushApplied(snapshot)
│                     → [read/write PlanetDataStore, SetDirty, redraw]
│
└── If IsBrushEnabled:
    └── brushRenderer.Show(vertex.Value, spec)
```

**Editor-specific flow (drag stroke lifecycle):**

```
MouseDown (LMB, no alt):
  _isPainting = true
  ProcessPaintBrush(ray) → paint first region
  e.Use()

MouseDrag (LMB, _isPainting == true):
  ProcessHover(ray)       → brush preview tracks drag position
  ProcessPaintBrush(ray)  → paint as brush moves
  e.Use()

MouseUp (LMB, _isPainting == true):
  _isPainting = false
  e.Use()
```

**Key difference from RegionSelection click:** `ProcessPaintBrush`/`ProcessEraseBrush` fires `OnPaintBrushApplied`/`OnEraseBrushApplied` **every drag event**, not just on mouse-down. Each fired event carries a **snapshot** (`new HashSet<int>(cells)`) — the caller owns the snapshot and can read it outside the event callback safely. `OnPaintBrushApplied` does NOT carry anchor cell or anchor position (those are only part of `SelectedRegionChanged`).

**Play Mode flow:** `Update()` calls `HandlePaintBrush(Input.mousePosition)` which checks `Input.GetMouseButton(selectionMouseButton)` for paint or `GetMouseButton(1)` for erase continuously. As long as the button is held, the respective method fires every frame. There is no `_isPainting` flag in Play Mode — the `GetMouseButton` check IS the gate.

---

### 4.6 Brush Rendering — Circle Mode

**Entry point:** `BrushRenderer.Show(Vertex, CellRegionSpec)` → `SmallCircleRenderer.Draw(Double3 center, double angularRadius)` (`BrushRenderer.cs:65`)

1. `spec.BuildRegion(topology)` → `HashSet<int>` cells
2. For each cell, compute `angle = Acos(Dot(centerDir, cellCenter))`, take maximum → `maxAngle`
3. If `maxAngle == 0` (single-cell region): use `cellSpacing = (1.051 / max(1, frequency)) * 0.75` as fallback
4. `SmallCircleRenderer.Draw(centerDir, maxAngle)`:
   - Generates 64 points around a small circle at angular radius via `Sphere.GenerateSmallCircle()`
   - **3D mode**: single `LineRenderer`, `loop = true`, `LineAlignment.View`. Note: positions include `+ new Vector3(1,1,1)` offset (likely debugging artifact — see §11.1)
   - **Mollweide mode**: split at antimeridian via `Sphere.SplitShape()`, then project each segment through `Geographic.ProjectPolyline()` → `Mollweide.Project()`, multiple `LineRenderer` instances

---

### 4.7 Selection Contour Rendering (InteractionDrawer)

**Entry point:** `InteractionDrawer.OnSelectedRegionChanged(spec, cells, ...)` (`InteractionDrawer.cs:76`)

1. Guard: mode must be `RegionSelection`
2. `UpdateSelectionRenderer(spec, cells, Color.black, lineWidth: 20f)`
3. Build `CellCollection(dual, cells)`, then `TraceBoundary(true)`
4. Pass to `CellCollectionRenderer.Draw(collection)`, which traces canonical contour corridors, renders each exterior or hole loop separately, and projects each Mollweide seam-split piece as an open run so the contour does not bridge the map edge.

---

### 4.8 Domain Reload Lifecycle

All three renderer types register `[InitializeOnLoad]` cleanup hooks:
- `BrushRenderer.EditorCleanup` (via `[InitializeOnLoad]` on the nested class)
- `SmallCircleRenderer` static constructor
- `CellCollectionRenderer` static constructor

Each uses `Resources.FindObjectsOfTypeAll<GameObject>()` to find hidden GameObjects by name prefix and calls `SafeDestroy` on them. This runs on `EditorApplication.delayCall`, `AssemblyReloadEvents.beforeAssemblyReload`, and `EditorApplication.quitting`.

`InteractionDrawer` registers `EditorApplication.update += EnsureController` to re-find and re-subscribe to the controller after reload. `AssemblyReloadEvents.beforeAssemblyReload += Reset` unsubscribes and disposes the selection renderer before reload.

`InteractionManager.EditorHooks` static constructor re-registers with `SceneView.duringSceneGui` on each assembly reload (the `-=` before `+=` prevents duplicate registration).

---

## 5. Why It Works This Way

### 5.1 Separation of Input (Manager) from State (Controller)

**Decision:** Input handling lives in `InteractionManager`; state and events live in `InteractionController`.
**Alternatives:** A single MonoBehaviour; state in a static class; state in `PlanetSettings`.
**Rationale:** The controller needs to be referenced from editor windows and other systems without depending on the input backend. The manager can be swapped or disabled (e.g., in a cutscene) without losing the current selection state. The controller can be queried from any system without needing to know about `SceneView` or `Input`.
**Tradeoffs:** Requires both components to be present on the same (or related) GameObjects. If only one is found, the other is non-functional. The internal `Notify*` methods are `internal` rather than `public`, so only assemblies in the same assembly can call them — the manager and controller must be in the same assembly.
**When to revisit:** If the system ever needs to support multiple simultaneous inputs (multi-user or multi-viewport), the current single-manager design would need to be reconsidered.

---

### 5.2 SceneView Hooks via Nested `[InitializeOnLoad]` Class

**Decision:** Editor scene view input is handled by a nested private `[InitializeOnLoad]` static class inside `InteractionManager`, rather than a separate editor class.
**Alternatives:** Put the hooks in `InteractionDrawer`; use a separate editor assembly class; use `OnDrawGizmos`.
**Rationale:** Keeps editor-mode input handling co-located with the play-mode `ProcessHover` and `ProcessClick` methods it delegates to. The `#if UNITY_EDITOR` guard prevents any editor code from shipping in builds.
**Tradeoffs:** The `EditorHooks` class must be accessed via reflection to be enabled/disabled from `InteractionToolsWindow`. This is fragile — if the class is renamed or moved out of `InteractionManager`, the reflection call silently fails.
**When to revisit:** If editor hooks need to become more sophisticated (multiple scene views, custom handles), extract to a proper editor class in `Basanos.Interaction.Editor`.

---

### 5.3 BrushRenderer as a Hidden Child GameObject

**Decision:** `BrushRenderer` and its child renderers are created dynamically as `HideFlags.HideAndDontSave` children.
**Alternatives:** Pool renderers as scene singletons; use `Handles.DrawLine` directly in `OnSceneGUI`; use a separate prefab.
**Rationale:** `HideAndDontSave` prevents the GameObjects from being saved with the scene or shown in the hierarchy, keeping the scene clean. This also means Unity handles memory correctly for Play Mode entry/exit. The MonoBehaviour approach allows using Unity's standard `LineRenderer` and `Mesh` APIs without reimplementing a rendering pipeline.
**Tradeoffs:** Domain reloads destroy these hidden objects (Unity does not preserve `DontSave` objects). The `OnEnable` guard in `InteractionManager` (`if (_brushRenderer == null || _brushRenderer.gameObject == null) _brushRenderer = null`) and the `EditorCleanup` sweeper both exist to handle this. If the cleanup is incomplete, stale hidden GameObjects persist and multiply.
**When to revisit:** If scene complexity grows or hidden GameObject leaks become a recurring problem, switching to `Handles`-based drawing for the brush would eliminate the cleanup complexity entirely.

---

### 5.4 `CellRegionSpec` as a Value-Type Struct

**Decision:** `CellRegionSpec` is a `struct`, not a `class`.
**Alternatives:** Class with virtual `BuildRegion`; separate `ISingleSpec`/`IGrowthSpec` interfaces.
**Rationale:** Specs are small, frequently created, and short-lived. Being a struct avoids GC allocation per-hover. The discriminated union pattern (`Mode` enum + optional `GrowthOptions?`) keeps all configuration in a single type.
**Tradeoffs:** Nullable struct parameters appear as `CellRegionSpec?` (nullable value type) which requires `.HasValue` / `.Value` access. The events pass `CellRegionSpec?` meaning a null indicates "no selection" rather than "empty selection" — two different states.
**When to revisit:** If many more modes are added, the struct with nullable optional fields becomes unwieldy; a class hierarchy would be more maintainable.

---

### 5.5 `InteractionSettings` as ScriptableObject

**Decision:** Configuration is a ScriptableObject asset, not a serialized field on `InteractionManager`.
**Alternatives:** Inspector fields directly on `InteractionManager`; static class; `PlayerPrefs`.
**Rationale:** ScriptableObjects allow the same configuration to be reused across multiple scenes and are editable outside of play mode. The `UsePlanetSettings` flag lets the interaction system track the global planet resolution without coupling to a specific scene hierarchy.
**Tradeoffs:** The `DEFAULT_PATH` hardcoded constant means the asset must live at exactly `Assets/Settings/InteractionSettings.asset`. Moving it breaks auto-load in both editor and runtime builds (in builds, `Resources.Load` requires the asset to be in a `Resources` folder, which this default path is not). See §11.2.
**When to revisit:** When shipping a build, `Resources.Load("InteractionSettings")` will fail unless the asset is placed in a `Resources` folder or loaded via Addressables.

---

### 5.6 Reflection for `IsBrushEnabled` and EditorHooks Toggle

**Decision:** `InteractionToolsWindow` accesses `IsBrushEnabled` (private setter) and `EditorHooks.SetEnabled` (private nested type) via reflection.
**Alternatives:** Make the setter public; add explicit editor-only `[Conditional]` helper methods; use `UnityEditor.EditorGUI` property drawers.
**Rationale:** `IsBrushEnabled` has a private setter to prevent arbitrary external code from toggling the brush. The editor window is the one legitimate external controller. The nested `EditorHooks` class is private by design to avoid cluttering the public API.
**Tradeoffs:** Reflection is fragile to refactoring. If the property or nested class is renamed, the reflection silently fails (a null `MethodInfo` is checked but falls through gracefully). The `SetEnabled` in `InteractionToolsWindow` logs a warning if the hook type is not found.
**When to revisit:** Add public `[ConditionalCompile]` or internal editor API methods to avoid reflection.

---

### 5.7 Antimeridian Splitting for Mollweide Projection

**Decision:** Renderers split shapes at the antimeridian before Mollweide-projecting.
**Alternatives:** Clip in the shader; render only the visible half; ignore crossing.
**Rationale:** Mollweide projection maps the sphere to a 2D ellipse. A great-circle arc crossing the antimeridian (±180°) wraps around the ellipse, causing a visual artifact where a line shoots from one edge to the other. The `Sphere.SplitShape()` function detects these crossings and inserts seam points, producing separate sub-shapes that can be projected independently.
**Tradeoffs:** Multiple `LineRenderer` or mesh-segment instances are created per shape. For complex polygon outlines with multiple antimeridian crossings, this pool grows. The pool is not cleared between `Draw()` calls — unused renderers are only disabled, not destroyed.
**When to revisit:** If Mollweide rendering performance degrades with many features, the pool should be pruned aggressively.

---

## 6. Data Flow & Events

### 6.1 Events Produced

#### By `InteractionManager`

| Event | Type | When Fired | Payload |
|-------|------|------------|---------|
| `OnSphereClicked` | `Action<Double3>` | On click, non-Mollweide mode | Sphere surface position |
| `OnPlaneClicked` | `Action<Double3>` | On click, Mollweide mode | 2D plane position |
| `OnHoverChanged` | `Action<Vertex?>` | Hover vertex changes or cleared | `null` on clear, `Vertex` when hovering |

#### By `InteractionController`

| Event | Type | When Fired | Payload |
|-------|------|------------|---------|
| `SelectedRegionChanged` | `Action<CellRegionSpec?, HashSet<int>, int, Double3>` | Region rebuilt after click | `null` spec when no vertex, cells, anchor cell index, anchor position |
| `HoveredRegionChanged` | `Action<CellRegionSpec?, HashSet<int>>` | Region rebuilt after hover | Spec and cells (no anchor position) |
| `SelectedFeatureChanged` | `Action<Feature>` | Feature selection changes | The feature (null to deselect) |
| `OnModeExited` | `Action<InteractionMode>` | Before mode switch | Old mode |
| `OnModeEntered` | `Action<InteractionMode>` | After mode switch | New mode |
| `OnFeatureClicked` | `Action<Feature, Double3>` | FeatureSelection click | Feature (may be null) + position |
| `OnPolygonPointCaptured` | `Action<Double3>` | PolygonPointCapture click | Captured point on edge |
| `OnVertexClicked` | `Action<Vertex, Double3>` | RegionSelection click | Clicked vertex + position |
| `OnPaintBrushApplied` | `Action<HashSet<int>>` | Paint stroke fires in PaintBrush mode | Snapshot of brush region cell indices |
| `OnEraseBrushApplied` | `Action<HashSet<int>>` | Erase stroke fires in PaintBrush mode | Snapshot of erase region cell indices |

### 6.2 Events Consumed

| Event Source | Event | Consumed By | Subscribed In | Response |
|-------------|-------|------------|--------------|----------|
| `InteractionController` | `SelectedRegionChanged` | `InteractionDrawer` | `EnsureController()` → `EditorApplication.update` | Update selection contour renderer |
| `InteractionController` | `HoveredRegionChanged` | `InteractionDrawer` | same | Update brush preview via `InteractionManager.ShowBrushPreview` |
| `InteractionController` | `OnModeEntered` | `InteractionDrawer` | same | Hide renderer when exiting RegionSelection |
| `InteractionController` | `SelectedRegionChanged` | `InteractionSelectionDebugSync` | static ctor → `EditorApplication.update` | Sync to `DebugSettings` for topology overlay |
| `InteractionController` | `SelectedRegionChanged` | `InteractionToolsWindow` | `SubscribeToEvents()` in `OnEnable` | Repaint window |
| `InteractionController` | `SelectedFeatureChanged` | `InteractionToolsWindow` | same | Repaint window |
| `InteractionController` | `OnModeEntered` | `InteractionToolsWindow` | same | Repaint window |
| `InteractionController` | `OnPolygonPointCaptured` | `InteractionToolsWindow` | same | Repaint window |
| `InteractionController` | `SelectedRegionChanged` | `FeatureToolsWindow` | `SubscribeInteractionEvents()` | Cache selection, repaint |
| `InteractionController` | `OnPolygonPointCaptured` | `FeatureToolsWindow` | `OnEnable` | Capture trench points for SubductionZone editing |
| `InteractionController` | `OnFeatureClicked` | `FeatureToolsWindow` | `OnEnable` | Handle subduction feature click |
| `InteractionController` | `OnPaintBrushApplied` | `PlanetDataBrushWindow` (`Basanos.Editor`) | `SubscribeToController()` in `OnEnable` | Paint cells: read/write `PlanetDataStore`, dirty-mark, trigger redraw |

### 6.3 Update Cascade

**RegionSelection click:**
```
User: Shift+Left Click in Scene View (or Left Click in Play Mode)
  │
  ▼
InteractionManager.EditorHooks.HandleEditorClick() / HandleClick()
  │
  ▼
InteractionManager.ProcessClick(ray)
  ├── VisualizationService.TryRaycastSurface() → hit
  ├── OnSphereClicked?.Invoke(surfacePos) [external subscribers]
  └── ProjectedTopology.GeographicToVertex() → vertex
        │
        ▼
  InteractionController.NotifyVertexClicked(vertex, surfacePos)
    ├── SetSelectedVertex() → RebuildSelectedRegion()
    │     ├── CellRegionSpec.BuildRegion() → HashSet<int> cells
    │     ├── SelectedRegionChanged?.Invoke(spec, cells, anchor, pos)
    │     │     ├── InteractionDrawer.OnSelectedRegionChanged()
    │     │     │     └── CellCollectionRenderer.Draw()
    │     │     ├── InteractionSelectionDebugSync.OnSelectedRegionChanged()
    │     │     │     └── DebugSettings updated → SceneView.RepaintAll()
    │     │     ├── InteractionToolsWindow → Repaint()
    │     │     └── FeatureToolsWindow.HandleSelectionChanged() → Repaint()
    │     └── OnSelectedRegionChangedEvent?.Invoke(...) [Inspector-wired]
    ├── SetHoveredVertex() → RebuildHoveredRegion()
    │     └── HoveredRegionChanged?.Invoke(spec, cells)
    │           └── InteractionDrawer.OnHoveredRegionChanged()
    │                 └── InteractionManager.ShowBrushPreview()
    │                       └── BrushRenderer.Show() → SmallCircleRenderer.Draw()
    └── OnVertexClicked?.Invoke(vertex, surfacePos)
```

**Hover (Editor):**
```
User: Move mouse in Scene View
  │
  ▼
EditorHooks.HandleEditorHover() [on MouseMove or Repaint events]
  │
  ▼
InteractionManager.ProcessHover(ray)
  ├── VisualizationService.TryRaycastSurface()
  ├── ProjectedTopology.GeographicToVertex()
  └── InteractionController.SetHoveredVertex()
        └── RebuildHoveredRegion()
              └── HoveredRegionChanged → InteractionDrawer.OnHoveredRegionChanged()
                    └── InteractionManager.ShowBrushPreview()
                          └── BrushRenderer.Show() → SmallCircleRenderer.Draw()
```

**PaintBrush drag (Editor):**
```
User: Hold LMB + drag in Scene View (PaintBrush mode active)
  │
  ▼
EditorHooks.HandleEditorPaintBrush()
  │
  ├── [MouseDown] _isPainting = true
  │         │
  │         ▼
  │   InteractionManager.ProcessPaintBrush(ray)
  │     ├── VisualizationService.TryRaycastSurface() → hit
  │     ├── ProjectedTopology → vertex
  │     ├── controller.SetHoveredVertex() → HoveredRegionChanged → brush preview
  │     ├── spec.BuildRegion() → cells
  │     └── controller.NotifyPaintBrushApplied(snapshot)
  │               └── OnPaintBrushApplied → PlanetDataBrushWindow.OnPaintBrushApplied()
  │                     ├── store.SetDataAtResolution(cell, res, newData) [per cell]
  │                     ├── EditorUtility.SetDirty(store)
  │                     ├── PlanetDataProvider.Instance.SetGlobalStore(store)
  │                     ├── renderer.UpdateCellColors()
  │                     └── SceneView.RepaintAll()
  │
  ├── [MouseDrag] _isPainting == true
  │         │
  │         ▼
  │   ProcessHover(ray) → brush preview tracks drag
  │   ProcessPaintBrush(ray) → same flow as MouseDown above
  │
  └── [MouseUp] _isPainting = false
```

### 6.4 Initialization Sequence

```
Domain reload / assembly load
  │
  ▼
[InitializeOnLoad] static constructors fire:
  ├── InteractionManager.EditorHooks() → subscribe SceneView.duringSceneGui
  ├── BrushRenderer.EditorCleanup() → schedule cleanup of stale hidden GOs
  ├── SmallCircleRenderer() → schedule cleanup of stale hidden GOs
  ├── CellCollectionRenderer() → schedule cleanup of stale hidden GOs
  └── InteractionDrawer() → subscribe EditorApplication.update + playModeChanged + beforeAssemblyReload

Scene loaded / InteractionManager.Awake()
  ├── If settings == null: settings = InteractionSettings.GetInstance()
  └── [nothing else — controller is wired via Inspector]

InteractionController.Awake()
  ├── If selectionSettings == null: load default
  └── IsEnabled = DefaultIsEnabled, IsBrushEnabled = DefaultIsBrushEnabled

InteractionController.OnEnable()
  └── if rebuildOnEnable: RebuildSelectedRegion() + RebuildHoveredRegion()
        (no-ops if _hasSelectedVertex == false)

InteractionToolsWindow.OnEnable() (when window is open)
  ├── AutoFindTargets()
  ├── RefreshSerializedObjects()
  └── SubscribeToEvents()

InteractionDrawer.EnsureController() (called each editor update frame)
  ├── Find InteractionManager in scene
  └── Subscribe to controller events
```

---

## 7. Integration Points

### 7.1 Systems This Depends On

| System | What Is Used | Why |
|--------|-------------|-----|
| `Basanos.Topology.Runtime` | `Dual`, `Vertex`, `CellRegionSpec`, `CellCollection`, `Builder.GetOrBuild()` | Region building, topology lookup, cell set operations |
| `Basanos.Utilities` | `Double3`, `Sphere.GenerateSmallCircle()`, `Sphere.ToGeographic()`, `Geographic.ProjectPolyline()` | Shared geometry helpers used alongside visualization results |
| `Basanos.Runtime` | `PlanetSettings`, `FeaturesManager`, `Feature` | Resolution/radius, feature enumeration, polygon containment |
| `Unity.Mathematics` | `math`, `float3` | Vector math in renderers |

### 7.2 Systems That Depend On This

| System | What It Uses | Purpose |
|--------|-------------|---------|
| `FeatureToolsWindow` (`Basanos.Editor`) | `InteractionController.SelectedRegionChanged`, `SelectedFeature`, `OnPolygonPointCaptured`, `OnFeatureClicked` | Shows selection info, drives feature painting and SubductionZone point capture |
| `InteractionSelectionDebugSync` (`Basanos.Topology.Editor`) | `InteractionController.SelectedRegionChanged` | Syncs selected vertex to topology debug overlay when `AutoSyncFromInteraction = true` |
| `KinematicsToolsWindow` (`Basanos.Editor`) | `CellRegionSpec` (type only) | Reads region spec for kinematics tools |
| `PlanetDataBrushWindow` (`Basanos.Editor`) | `InteractionController.OnPaintBrushApplied`, `controller.SetMode(PaintBrush)`, `controller.OnModeEntered` | Subscribes to paint events to write `MaterialData` into `PlanetDataStore`; activates/deactivates `PaintBrush` mode via `SetMode()` |

### 7.3 Singleton & Global State Dependencies

| Global | Access Pattern | Risk if Null |
|--------|---------------|-------------|
| `PlanetSettings.GetInstance()` | Called in `InteractionSettings.GetResolution/GetRadius()` when `UsePlanetSettings = true` | NullReferenceException during hover/click if PlanetSettings asset missing |
| `FeaturesManager` | `FindFirstObjectByType<FeaturesManager>()` called per click in FeatureSelection mode | Click has no effect (returns null feature); no crash |
| `Builder.GetOrBuild(resolution)` | Called inline per hover/click | Returns cached topology; only slow on first call at new resolution |
| `InteractionSettings.GetInstance()` | Static asset load; called in `Awake` fallback | If asset missing at default path, settings is null → all guards fail silently |

---

## 8. Configuration

### 8.1 InteractionSettings Asset

**Asset path:** `Assets/Settings/InteractionSettings.asset`
**Create via:** `Create > Basanos > Interaction Settings` (`[CreateAssetMenu]`)

Current values in the project asset (from `InteractionSettings.asset`):

| Setting | Current Value | Effect |
|---------|---------------|--------|
| `DefaultIsEnabled` | `true` | Controller starts enabled |
| `DefaultIsBrushEnabled` | `true` | Brush preview shown by default |
| `UsePlanetSettings` | `true` | Resolution and radius follow `PlanetSettings` |
| `Resolution` | `3` | Fallback if `UsePlanetSettings = false` |
| `Radius` | `100` | Fallback if `UsePlanetSettings = false` |
| `EntityType` | `Hexagon` (2) | Informational only |
| `RegionMode` | `Growth` (0) | BFS region |
| `Seed` | `-1` | Random growth each click |
| `GrowthRadius` | `0` | Zero growth = single cell |
| `GrowthRandomness` | `0` | No randomness |

### 8.2 How Configuration Is Applied

Settings changes in the `InteractionToolsWindow` use `SerializedObject.ApplyModifiedProperties()`, which writes through Unity's serialization and marks the asset dirty. Changes take effect immediately on the next hover/click because `GetResolution()`, `GetRadius()`, and `BuildSpec()` read the fields directly from the ScriptableObject instance without caching.

Projection is no longer configured in `InteractionSettings`. The window now shows a readonly shared-visualization banner and opens `Tools > Planet > Visualization` for projection and central-meridian edits. Interaction hover, click, paint, erase, and preview rendering follow that shared visualization state immediately.

---

## 9. Usage Guide

### 9.1 Subscribing to Cell Region Selection

**When to use this:** You need to react when the user paints/selects a region of cells — for example, to assign cells to a geological feature.

#### Good Example: Subscribe and unsubscribe symmetrically in OnEnable/OnDisable

```csharp
// Context: editor window or MonoBehaviour that consumes selections
// Why correct: symmetric subscribe/unsubscribe prevents memory leaks and stale callbacks

using Basanos.Interaction.Runtime;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;

public class FeaturePainter : MonoBehaviour {
    private InteractionController _controller;

    private void OnEnable() {
        _controller = FindFirstObjectByType<InteractionController>();
        if (_controller != null)
            _controller.SelectedRegionChanged += OnRegionSelected;
    }

    private void OnDisable() {
        if (_controller != null)
            _controller.SelectedRegionChanged -= OnRegionSelected;
    }

    private void OnRegionSelected(CellRegionSpec? spec, HashSet<int> cells, int anchorCell, Double3 anchorPos) {
        if (!spec.HasValue || cells == null || cells.Count == 0) return;
        // cells is the live set owned by the controller — copy if you need to hold it:
        var snapshot = new HashSet<int>(cells);
        // Do something with snapshot
    }
}
```

#### Bad Example: Holding a reference to `SelectedRegionCells` directly

```csharp
// DO NOT do this
private HashSet<int> _myCells;

void Start() {
    var controller = FindFirstObjectByType<InteractionController>();
    _myCells = controller.SelectedRegionCells; // Direct reference to the controller's set
}

void Update() {
    foreach (var cell in _myCells) { /* ... */ } // _myCells is replaced per selection
}
```

**Why the bad example fails:** `RebuildSelectedRegion()` does `SelectedRegionCells = SelectedRegionSpec.BuildRegion(topology)` — it replaces the reference, not the contents. Your stale reference points to the old `HashSet<int>` object, which is no longer updated. Take a snapshot inside the `SelectedRegionChanged` callback if you need to hold cells across frames.

---

### 9.2 Switching Interaction Modes

**When to use this:** You want to temporarily switch from region selection to feature selection or polygon capture.

#### Good Example: Use SetMode with OnModeEntered/OnModeExited for cleanup

```csharp
// Context: editor tool that needs to enter feature selection, do something, then return
// Why correct: uses events to cleanly initialize and clean up per-mode state

void EnterFeatureSelectionMode() {
    _controller.OnModeEntered += HandleModeEntered;
    _controller.OnFeatureClicked += HandleFeatureClicked;
    _controller.SetMode(InteractionController.InteractionMode.FeatureSelection);
}

void HandleModeEntered(InteractionController.InteractionMode mode) {
    if (mode == InteractionController.InteractionMode.FeatureSelection) {
        // Initialize mode-specific state here
    }
}

void HandleFeatureClicked(Feature feature, Double3 pos) {
    // Got the feature, return to region selection
    _controller.OnModeEntered -= HandleModeEntered;
    _controller.OnFeatureClicked -= HandleFeatureClicked;
    _controller.ExitCaptureMode(); // returns to RegionSelection
    DoSomethingWith(feature);
}
```

#### Bad Example: Directly assigning Mode without using SetMode

```csharp
// DO NOT do this
_controller.Mode = InteractionController.InteractionMode.FeatureSelection;
```

**Why the bad example fails:** `Mode` has a private setter. More importantly, `SetMode()` fires `OnModeExited` and `OnModeEntered` events, which `InteractionDrawer` uses to hide the selection renderer when leaving `RegionSelection`. Direct field assignment (which Unity's serialization might allow via `SerializeField` workarounds) would leave the visual state inconsistent.

---

### 9.3 Setting Up Polygon Point Capture

**When to use this:** Editing a feature polygon and you want to snap a new vertex to an existing polygon edge.

#### Good Example: Select feature first, then enter capture mode

```csharp
// Context: polyline editor that snaps new points to existing feature edges
// Why correct: checks the precondition (selected feature with polygons) before entering capture mode

void StartCapture(InteractionController controller) {
    if (controller.SelectedFeature == null) {
        Debug.LogWarning("Select a feature with geometry before entering PolygonPointCapture mode.");
        return;
    }
    if (controller.CaptureTargetPolygons == null || controller.CaptureTargetPolygons.Count == 0) {
        Debug.LogWarning("Selected feature has no polygon geometry.");
        return;
    }

    controller.OnPolygonPointCaptured += OnPointCaptured;
    controller.SetMode(InteractionController.InteractionMode.PolygonPointCapture);
}

void OnPointCaptured(Double3 point) {
    // point is normalized, on the sphere surface, on the nearest polygon edge
    AppendPoint(point);
}

void StopCapture(InteractionController controller) {
    controller.OnPolygonPointCaptured -= OnPointCaptured;
    controller.ExitCaptureMode();
}
```

#### Bad Example: Entering capture mode without a selected feature

```csharp
// DO NOT do this
controller.SetMode(InteractionController.InteractionMode.PolygonPointCapture);
```

**Why the bad example fails:** `CaptureTargetPolygons` returns `SelectedFeature?.SphericalPolygons`, which is `null` when no feature is selected. In `ProcessClick`, the guard `if (controller.CaptureTargetPolygons != null)` causes the entire click to be silently ignored. No event fires. The user gets no feedback that nothing happened.

---

### 9.4 Programmatic Selection (no user interaction)

**When to use this:** You want to pre-select a region from code — e.g., when loading a saved state or syncing to a debug selection.

#### Good Example: Set vertex from known cell index

```csharp
// Context: restoring a selection from a saved cell index
// Why correct: constructs the Vertex correctly and triggers full rebuild

void RestoreSelection(int cellIndex, InteractionController controller, InteractionSettings settings) {
    var topology = Basanos.Topology.Runtime.DualSubdividedIcosahedron.Builder.GetOrBuild(settings.GetResolution());
    var cell = topology.GetCell(cellIndex);
    if (cell == null) return;

    // Vertex is built from the cell's primal vertex data
    var vertex = topology.GetVertexForCell(cellIndex);  // use topology API
    controller.SetSelectedVertex(cell.Centre, vertex, rebuild: true);
}
```

#### Bad Example: Calling `RebuildSelectedRegion` directly

```csharp
// DO NOT do this — RebuildSelectedRegion is private
controller.RebuildSelectedRegion(); // compile error
// If you somehow bypass it, it would rebuild with stale _selectedVertex
```

**Why the bad example fails:** `RebuildSelectedRegion` is private. `ForceRebuild()` is the public equivalent, but it only makes sense after `SetSelectedVertex` has been called with a valid vertex. Calling `ForceRebuild()` before any vertex is set rebuilds with `_hasSelectedVertex = false`, which broadcasts an empty selection.

---

### 9.5 Gotchas & Common Mistakes

| Gotcha | Symptom | Root Cause | Fix |
|--------|---------|-----------|-----|
| `SelectedRegionCells` reference goes stale | Loop over cached cells yields old data | `RebuildSelectedRegion()` replaces the `HashSet<int>` reference, not its contents | Snapshot inside `SelectedRegionChanged` callback: `new HashSet<int>(cells)` |
| Editor click doesn't respect manager settings | Shift+LMB always triggers click regardless of `requireModifier`/`selectionMouseButton` | `EditorHooks.HandleEditorClick` has hardcoded `e.shift && e.button == 0 && !e.alt` | Editor input is intentionally simpler; configure modifier/button only for Play Mode |
| Brush preview appears but selection contour doesn't | Only circle brush visible; no black contour on selection | Renderer object was not created, hidden renderers were cleaned up late, or the selected cell set is empty | Re-enter RegionSelection, move the mouse over the planet, or call `SceneView.RepaintAll()` from a subscriber |
| No hover in Editor without move | Brush appears only after mouse moves | `HandleEditorHover` only processes `MouseMove` and `Repaint` events | Move the mouse or call `SceneView.RepaintAll()` from a subscriber |
| `InteractionSettings` is null at runtime | NullReferenceException in `ProcessHover` | Asset not at `Assets/Settings/InteractionSettings.asset` or not in a `Resources` folder for builds | Keep asset at default path in Editor; for builds, move to `Resources/InteractionSettings.asset` |
| Domain reload leaves stale hidden GameObjects | Multiple `BrushRenderer`/`BrushCircle`/etc. in scene | `SafeDestroy` not called before reload completes | Cleanup is automatic via `[InitializeOnLoad]` sweepers, but can lag by one frame; call manually if needed |
| `InteractionController` state lost after domain reload | `SelectedRegionCells` is empty, `SelectedFeature` is null | Controller is a MonoBehaviour; state fields are in-memory and not `[SerializeField]` | This is by design; selections must be re-established after reload. Use `InteractionSelectionDebugSync` to restore debug state. |
| `OnHoveredRegionChangedEvent` fires with wrong cells | Hovered event carries selected cells | Bug in `RebuildHoveredRegion()` line 341: `OnHoveredRegionChangedEvent?.Invoke(null, SelectedRegionCells, ...)` should use `HoveredRegionCells` | See §11.1; not critical if only C# events (not UnityEvents) are used |
| 3D brush circle is offset by (1,1,1) | Circle appears slightly off-center in 3D view | `SmallCircleRenderer.Draw()` line 121: `+ new Vector3(1f, 1f, 1f)` artifact | Known bug §11.1 |
| `IsBrushEnabled` setter via reflection fails silently | Brush toggle in editor window has no effect | Property renamed or reflection type string mismatch | Check `typeof(InteractionController).GetProperty("IsBrushEnabled")` manually if toggling seems broken |
| Entering `PaintBrush` mode with Shift+LMB | Shift+LMB does nothing in `PaintBrush` mode | `HandleEditorClick` guards against `PaintBrush` mode; use `controller.SetMode(PaintBrush)` from a tool window instead | Call `SetMode(InteractionMode.PaintBrush)` from your tool; `PlanetDataBrushWindow` does this via its "Activate Brush" button |

---

## 10. Extension Guidelines

### 10.1 Adding a New Interaction Mode

The `InteractionMode` enum drives the click dispatch switch in `InteractionManager.ProcessClick`.

1. **Add to `InteractionMode` enum** in `InteractionController.cs` (`Runtime/InteractionController.cs:31`):
   ```csharp
   public enum InteractionMode {
       RegionSelection,
       FeatureSelection,
       PolygonPointCapture,
       MyNewMode          // ← add here
   }
   ```

2. **Add a handler to `ProcessClick` switch OR add a separate entry point** in `InteractionManager.cs`:
   - For click-based modes (like `RegionSelection`, `FeatureSelection`, `PolygonPointCapture`): add a `case` to the `ProcessClick` switch (~line 182):
     ```csharp
     case InteractionController.InteractionMode.MyNewMode:
         // perform your raycast logic
         // call an internal controller.Notify* method
         break;
     ```
   - For continuous/drag modes (like `PaintBrush`): do NOT add a `ProcessClick` case. Instead, add a dedicated `ProcessMyNewMode(Ray)` public method and a `HandleEditorMyNewMode()` private static method in `EditorHooks`. Guard `HandleEditorClick()` to return early when your mode is active (`if (_cached.controller.Mode == InteractionMode.MyNewMode) return;`).

3. **Add notification method to `InteractionController`** (internal, called only by `InteractionManager`):
   ```csharp
   internal void NotifyMyNewModeAction(/* params */) {
       // update state
       // fire event
   }
   ```

4. **Add corresponding C# event and state property** to `InteractionController` public API section.

5. **Update `InteractionDrawer.OnModeEntered`** to hide the selection renderer when your mode is active if needed.

6. **Update `InteractionToolsWindowUI.DrawModeSettings`** to show mode-specific info in the editor window.

**What will break if you skip step 2:** The mode will be selectable via `SetMode()` but clicks will fall through to no-op (no case exists in the switch). No crash — but no action.

**What does NOT need to change:** `SetMode()`, `OnModeExited/OnModeEntered` events, `ExitCaptureMode()` (which always returns to `RegionSelection`).

---

### 10.2 Adding a New Brush Visualization Mode

`BrushRenderer.BrushMode` has two values (`Circle`, `Contour`). To add a third:

1. **Add to `BrushMode` enum** in `BrushRenderer.cs` (`Runtime/Rendering/BrushRenderer.cs:42`):
   ```csharp
   public enum BrushMode { Circle, Contour, MyCustomMode }
   ```

2. **Add case to `Show()` method** in `BrushRenderer.cs` (~line 73):
   ```csharp
   case BrushMode.MyCustomMode:
       // ensure custom renderer
       // call custom renderer with spec/cells
       break;
   ```

3. **Create a new renderer class** extending `ProjectedShapeRenderer` with `Draw()` and `Hide()` implementations. Follow the pattern of `SmallCircleRenderer` (hidden child GameObject, pooled resources, cleanup hooks).

4. **Add `[InitializeOnLoad]` cleanup** in the new renderer's static constructor to sweep stale hidden GameObjects on domain reload (follow `SmallCircleRenderer`'s pattern exactly).

**What does NOT need to change:** `InteractionSettings`, `CellRegionSpec`, `InteractionManager`, or any event wiring.

---

### 10.3 Adding a New Setting to InteractionSettings

1. **Add the field** to `InteractionSettings.cs` with `[SerializeField]` (or public):
   ```csharp
   [Header("My Section")]
   [Tooltip("Description of my setting.")]
   public float MySetting = 1.0f;
   ```

2. **Add a getter method** if the value may be sourced from `PlanetSettings`:
   ```csharp
   public float GetMySetting() => UsePlanetSettings ? PlanetSettings.GetInstance().SomeValue : MySetting;
   ```
   If not sourced from PlanetSettings, a direct field access is fine.

3. **Update `BuildSpec()`** if the setting should affect region building.

4. **Update `InteractionToolsWindowUI`** to add a draw helper for the new setting.

5. **Update `InteractionToolsWindow.DrawSettingsSection`** to call the new UI helper and write back via `SerializedObject`.

6. **Update the `.asset` file** — Unity will serialize default values on next asset load, but existing assets will not have the field until Unity reimports them. New fields with default values are safe to add without breaking existing `.asset` files.

**What will break if you skip step 6:** Existing `.asset` files will use Unity's default value for the C# type (0, false, null, etc.) rather than the value you specified with `= ...`. This is usually fine but can be surprising for non-zero defaults.

---

## 11. Known Issues & Limitations

### 11.1 Bugs & Incorrect Behavior

| Issue | Location | Trigger Condition | Symptom | Workaround |
|-------|----------|------------------|---------|------------|
| `SmallCircleRenderer` 3D positions offset by (1,1,1) | `SmallCircleRenderer.cs:121` | 3D sphere projection mode | Circle brush appears slightly off the sphere surface | `+ new Vector3(1f, 1f, 1f)` appears to be a debugging offset never removed. In practice the effect is minor at radius 100. |
| `OnHoveredRegionChangedEvent` fires with wrong set | `InteractionController.cs:341` | Any hover | Inspector-wired `OnHoveredRegionChangedEvent` receives `SelectedRegionCells` instead of `HoveredRegionCells` | Use C# `HoveredRegionChanged` event instead of the UnityEvent. The C# event is correct. |
| `RebuildSelectedRegion` no-early-return after "no vertex" path | `InteractionController.cs:304–310` | No vertex selected, rebuild triggered | Code clears and broadcasts empty, then immediately rebuilds with uninitialized `_selectedVertex` below | Minor: will produce a second broadcast with a (likely valid) default vertex spec. Fixed by adding `return` after line 307. |
| `InteractionSelectionDebugSync._controller` not null-checked | `InteractionSelectionDebugSync.cs:18` | `_manager` found but `controller` field null | NullReferenceException on `_controller.SelectedRegionChanged +=` | Ensure `InteractionManager.controller` is wired in scene. |
| Editor click hardcoded to Shift+LMB | `InteractionManager.cs:460–461` | Editor Scene View | `selectionMouseButton`, `requireModifier`, `modifierKey` settings on Manager have no effect in editor | Expected behavior for editor workflow; document for users expecting Play Mode input settings to apply in editor. |

### 11.2 Intentional Limitations

| Limitation | Reason | Impact |
|------------|--------|--------|
| `InteractionSettings` runtime loading requires `Resources` folder | `Resources.Load` requires the path to be inside a `Resources` folder; the default path `Assets/Settings/` is not | In Player builds, `GetInstance()` returns null unless the asset is moved to `Assets/Resources/InteractionSettings.asset` |
| Hover rebuilds region every mouse-move event | No throttle or dirty check on vertex change | High-resolution growth regions rebuild on every cell boundary crossing, which may be expensive at large radii |
| `EntityType` field has no functional effect | Enum is stored and displayed but not used in dispatch | `EntityType.Vertex` and `EntityType.Triangle` behave identically to `Hexagon` — the system always resolves the nearest cell |
| No multi-selection | Only one active `SelectedRegionCells` | Cannot select disjoint regions; each click replaces the previous selection |
| `sphereTransform` is inspector-only | The transform is never read by the raycast code | Off-origin spheres (translated/rotated in world space) will misalign brush with sphere surface |
| `ProcessClick` has no `PaintBrush` case | `PaintBrush` is a drag-continuous mode, not a click mode; it has a separate `ProcessPaintBrush` entry point | Shift+LMB in `PaintBrush` mode does nothing (guarded in `HandleEditorClick`); this is correct behaviour |

### 11.3 Technical Debt

| Debt Item | Location | Description | Risk If Unaddressed |
|-----------|----------|-------------|---------------------|
| `CellCollectionRenderer` one-sided ribbon stroke | `CellCollectionRenderer.cs` | The contour mesh builds a strip from the contour toward an offset side rather than a centerline-expanded stroke | Very thick lines can read as offset from the exact contour, especially on tight holes |
| `SmallCircleRenderer` debug offset | `SmallCircleRenderer.cs:121` | `+ new Vector3(1f, 1f, 1f)` — clearly a test artifact | Minor visual artifact in 3D mode |
| Reflection for `IsBrushEnabled` setter | `InteractionToolsWindow.cs:465` | Fragile to renaming | Silent failure if property name changes |
| Reflection for `EditorHooks` toggle | `InteractionToolsWindow.cs:399` | Fragile to nested class rename or move | Toggle button in editor silently does nothing |
| `GetFeaturesInLayerOrder()` called every click | `InteractionManager.cs:325` | O(n) enumeration of all features per click in FeatureSelection mode | As feature count grows, FeatureSelection becomes sluggish |
| `FindFirstObjectByType<FeaturesManager>()` per click | `InteractionManager.cs:319` | Should be cached | Minor performance cost on every feature-mode click |

---

## 12. Performance Characteristics

### 12.1 Operation Costs

| Operation | Complexity | Notes |
|-----------|------------|-------|
| `VisualizationService.TryRaycastSurface` | O(1) | Shared projection-aware raycast to globe or projected map |
| `ProjectedTopology.GeographicToVertex` | O(1) amortized | Hashes into primal vertex lookup after geographic conversion |
| `Builder.GetOrBuild(resolution)` | O(1) after first call | Cached by resolution; first build is O(V) where V = vertex count |
| `CellRegionSpec.BuildRegion` — Single | O(1) | Returns `{centerIndex}` |
| `CellRegionSpec.BuildRegion` — Growth | O(R²) where R = growth radius | BFS over R rings of hex cells |
| `FindTopmostFeatureAtPoint` | O(F × P) where F = feature count, P = polygon point count | Iterates all features in layer order; `IsInsideSphericalPolygon` is O(P) |
| `GetClosestPolygonEdgePoint` | O(E) where E = total polygon edges | Iterates all edges of all polygons |
| `CellCollection.TraceBoundary` | O(B) where B = boundary cell count | Walking the perimeter |
| `SmallCircleRenderer.Draw` | O(S) where S = sample count (64) | Plus `SplitShape` which is O(S) |

### 12.2 Caching Behavior

| Cache | Key | Miss Cost | Invalidation Trigger | Scope |
|-------|-----|-----------|---------------------|-------|
| `Builder.GetOrBuild` dual topology | `resolution` (int) | O(V) vertex build + allocation | Never automatic; call `Builder.InvalidateCache(resolution)` to force | Per-resolution |
| `BrushRenderer._brushRenderer` | GameObject null-check | Recreate child GO + component | Domain reload destroys `HideAndDontSave` objects | Per-`InteractionManager` |
| `CellCollectionRenderer` mesh pool | Count needed vs. count existing | Allocate new `Mesh` + `MeshRenderer` child GO | Never; pool only grows, unused renderers are disabled | Per-renderer instance |
| `SmallCircleRenderer` LineRenderer pool | Count needed vs. count existing | Allocate new `LineRenderer` child GO | Never; pool only grows | Per-renderer instance |

### 12.3 Memory Profile

- `BrushRenderer` allocates one hidden child GO and one `SmallCircleRenderer` or `CellCollectionRenderer` per `BrushMode`. At most 2 child GOs exist simultaneously (one per mode, the other disabled).
- `SmallCircleRenderer` allocates one child GO per antimeridian segment. A circle that crosses the antimeridian twice produces 3 segments, thus 3 `LineRenderer` GOs. These are pooled and not freed between draws.
- `CellCollectionRenderer` allocates one `Mesh` + child GO per shape segment (after antimeridian split). These are pooled similarly.
- `CellRegionSpec.BuildRegion` allocates a new `HashSet<int>` per rebuild. At hover rate (60fps), this is significant GC pressure for large growth regions. Consider reducing `GrowthRadius` in production or throttling hover rebuilds.
- `InteractionDrawer` allocates one `CellCollectionRenderer` per session for the selected region contour.

### 12.4 Editor vs Runtime

- In Editor: `EditorHooks.OnSceneGUI` fires on every `SceneView` repaint (including `Repaint` events triggered by `SceneView.RepaintAll()`). If the scene repaints frequently (e.g., animation), hover is processed every repaint even when the mouse hasn't moved.
- In Play Mode: hover is processed every frame in `Update()` regardless of mouse position change.
- No throttle exists in either path. To reduce rebuild frequency, callers should check if the hovered vertex has actually changed before triggering region rebuilds. Currently `InteractionController.SetHoveredVertex` always sets `_hasHoveredVertex = true` and calls `RebuildHoveredRegion`, even if the same vertex is passed twice.

---

*Generated by `/spec-feature`. Last verified against codebase: `2026-02-22`.*
