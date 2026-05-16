# Visualization System Specification

> **Document status:** Current as of `2026-04-21`
> **Scope:** Doctrine and canonical architecture for projection-aware visualization in Basanos v4
> **Applies to:** Planet mesh projection, shared planet edge-band geometry, feature rendering, edge rendering, kinematics preview, analysis visualization, interaction hit-testing, SceneView overlays, and all future projection-dependent tooling

---

## Table of Contents

1. [Purpose](#1-purpose)
2. [Why This Spec Exists](#2-why-this-spec-exists)
3. [Non-Negotiable Doctrine](#3-non-negotiable-doctrine)
4. [Canonical Ownership Model](#4-canonical-ownership-model)
5. [Source Of Truth And Persistence](#5-source-of-truth-and-persistence)
6. [Canonical Runtime Architecture](#6-canonical-runtime-architecture)
7. [Canonical Editor Architecture](#7-canonical-editor-architecture)
8. [Projection And Hit-Testing Contracts](#8-projection-and-hit-testing-contracts)
9. [Visualization Data Flow](#9-visualization-data-flow)
10. [Windows, Panels, And Hooks](#10-windows-panels-and-hooks)
11. [Required Consumer Behavior](#11-required-consumer-behavior)
12. [Forbidden Patterns](#12-forbidden-patterns)
13. [Canonical File Layout](#13-canonical-file-layout)
14. [Migration And Deprecation Targets](#14-migration-and-deprecation-targets)
15. [Validation Requirements](#15-validation-requirements)
16. [Rejection Criteria](#16-rejection-criteria)
17. [Future Extensions](#17-future-extensions)

---

## 1. Purpose

This document defines the final intended architecture for visualization in Basanos v4.

In this repository, visualization is not a cosmetic afterthought. It is the product surface through which users understand:

- where things are on the planet;
- how authored geometry relates to the sphere;
- how analyses and kinematic previews should be interpreted;
- what projection is active;
- what the current map orientation means;
- what a click, hover, contour, arrow, or overlay actually represents.

The goal of this spec is to make all projection-aware rendering and hit-testing flow through one coherent subsystem instead of several partially overlapping ones.

This is a doctrine-level spec. If future work reveals a better visualization architecture, the correct move is to update this spec and then migrate code toward it, not to add another local projection owner.

---

## 2. Why This Spec Exists

The historical reason for this spec is that the codebase used to have multiple projection owners and several partial contracts:

- `PlanetSettings` used to own planet projection state for planet meshes and many feature renderers.
- `PlanetMeshSettings.GridMode` used to mix two different responsibilities: spherical topology selection (`Triangular`, `Hexagonal`) and visualization projection selection (`Mollweide`).
- `InteractionSettings` used to own a separate projection choice for picking and brush rendering.
- `OverlayVisualizationState` used to own an editor-only overlay projection choice in `EditorPrefs`.
- several subsystems re-derived "Mollweide vs sphere" locally instead of consuming one shared context.
- several renderers distinguished 2D versus 3D but did not carry the active central meridian.

That architecture creates visible drift:

- the planet can render in Mollweide while interaction still assumes `Orthographic3D`;
- editor overlays can disagree with the planet projection;
- SceneView handles can use slightly different projection logic than runtime feature rendering;
- some consumers honor central meridian offset while others silently ignore it;
- the same user action can mean different things in edit mode and play mode.

Phase 6 of the cutover removed those owners and compatibility wrappers. This spec remains as the durable guardrail that prevents future work from quietly reintroducing them.

This spec exists to eliminate that class of bug without pretending topology selection and projection selection are the same concept.

It does not require deleting all planet-owned mesh-layout choices. It requires a clean authority split:

- topology selection stays with planet or mesh configuration when it still has product meaning there;
- projection selection and central meridian move to the visualization subsystem;
- temporary bridges are allowed only when they are explicit, phase-bound, and headed toward one final owner.

---

## 3. Non-Negotiable Doctrine

The following rules are mandatory for all projection-aware visualization work.

### 3.1 One Visualization Authority

There must be exactly one authoritative visualization subsystem for projection-aware rendering and hit-testing.

No other subsystem may own its own independent projection state.

### 3.2 Editor And Play Mode Must Use The Same Visualization Truth

Edit mode and play mode may use different input plumbing, but they must use the same projection context, the same projection math, and the same visualization assumptions.

If something renders one way in edit mode and another way in play mode because the projection state came from different owners, that is a bug.

### 3.3 Overlay Projection Drift Is Not A Feature

Scene overlays, debug overlays, and editor visualization helpers must follow the same active projection as the planet and feature visualization unless this spec is explicitly revised to allow a documented exception.

The current ability for overlays to drift independently is accidental and must not survive the cutover.

### 3.4 Projection Context Is Product State, Not Local Window State

The active projection mode and central meridian are product-level visualization state. They must not live only in editor window state or `EditorPrefs`.

### 3.5 Spherical Data Remains The Source Of Truth

Geometry, boundaries, anchors, and feature footprints remain spherical first.

Mollweide and 3D sphere views are projections of spherical truth, not alternate persistence formats.

### 3.6 Projection Math Must Be Centralized

Consumers must not each decide for themselves how to:

- project a spherical point;
- unproject a world or plane hit;
- split a path at the antimeridian;
- project a contour or polygon;
- compute layer depth for 2D versus 3D.

Those are subsystem responsibilities.

### 3.7 Every Projection-Dependent UI Must Explain Itself

Any user-facing control or visualization that depends on projection must state:

- what projection is active;
- what the central meridian is when applicable;
- whether the output is normalized, split, remapped, or layered for display;
- where to change the active projection.

### 3.8 Build Safety Is Mandatory

The visualization subsystem must load its authoritative state in both editor and player builds without relying on editor-only asset loading paths.

---

## 4. Canonical Ownership Model

The visualization subsystem is the sole owner of:

- active projection type;
- active central meridian offset;
- projection-specific world-space conversion rules;
- hit-testing rules for projected views;
- 2D versus 3D layering rules;
- seam-splitting and projection-ready polyline/polygon generation;
- projection-aware visualization diagnostics.

Other systems may own their own domain state, but they must ask the visualization subsystem how to render or interpret that state spatially.

### 4.1 Visualization Does Not Own Domain Meaning

The visualization subsystem does not decide:

- geology;
- feature semantics;
- analysis conclusions;
- interaction mode;
- brush growth logic;
- topology generation.

It only owns the "how does this become visible and spatially interpretable?" layer.

### 4.2 Planet Settings Remain Physical And Topological, Not Projection-Authoritative

`PlanetSettings` remains the home for physical planet configuration such as:

- radius;
- resolution;
- material;
- display mode;
- color mode;
- spherical topology selection such as `Triangular` versus `Hexagonal` if that choice remains user-facing there or in closely related mesh settings.

It must stop being the owner of active projection selection and central meridian.

### 4.3 Topology Selection Is Not Projection Selection

This repository used to conflate topology and projection under `PlanetMeshSettings.GridMode`.

The corrected ownership model is:

- topology selection: spherical mesh layout choice such as `Triangular` or `Hexagonal`; this remains a planet or mesh configuration concern;
- projection selection: visualization choice such as `Orthographic3D` or `Mollweide`; this belongs to `VisualizationSettings`;
- central meridian: visualization orientation state for supported map projections; this belongs to `VisualizationSettings`.

This spec does not require deleting topology controls purely because they currently share an enum with projection.

It does require ending the current "Mollweide as a grid mode" authority model before the cutover is considered complete.

### 4.4 InteractionSettings Stops Owning Projection

`InteractionSettings` remains interaction-specific configuration such as:

- region mode;
- growth settings;
- brush settings;
- entity type;
- input affordances.

It must not own `ProjectionType` or `CentralMeridianOffset`.

### 4.5 Overlay State Stops Owning Projection

Editor overlay state may retain local preferences such as "show equator" or "show 45 degree meridians", but it must not own the active projection type.

---

## 5. Source Of Truth And Persistence

### 5.1 Canonical Asset

The visualization subsystem must be backed by a dedicated ScriptableObject:

- `VisualizationSettings`

Canonical asset:

- `Assets/Resources/Visualization/VisualizationSettings.asset`

This asset is the sole persistent source of truth for:

- `ProjectionType`
- `CentralMeridianOffsetDegrees`
- `EquatorOffsetDegrees`
- shared planet directed edge-band count and per-band width as display/readability settings
- projection-specific overlay enablement that is intended to be shared between edit mode and play mode
- read-only or editable display constants that materially affect visualization interpretation

### 5.2 VisualizationSettings Must Reference PlanetSettings

`VisualizationSettings` should contain a serialized reference to the active `PlanetSettings` asset.

That gives the visualization subsystem one build-safe root object that can construct a complete visualization context for:

- radius;
- resolution;
- projection;
- central meridian;
- projection equator;
- display mode when relevant to rendering strategy.

### 5.3 VisualizationContext

The runtime-facing contract is a readonly context struct:

- `VisualizationContext`

Minimum required fields:

- `PlanetSettings PlanetSettings`
- `float SphereRadius`
- `int Resolution`
- `SphereProjectionType ProjectionType`
- `double CentralMeridianOffsetDegrees`
- `double CentralMeridianOffsetRadians`
- `double EquatorOffsetDegrees`
- `double EquatorOffsetRadians`
- `int SharedGridEdgeBandCount`
- `float SharedGridEdgeBandWidthFraction`
- `bool IsMollweide`
- `bool IsSphere`

This context is the canonical snapshot passed to renderers and hit-test consumers.

### 5.4 Events

The subsystem must expose a single event family for visualization changes:

- `VisualizationSettings.OnVisualizationChanged`
- optional narrower events:
  `OnProjectionChanged`, `OnCentralMeridianChanged`, `OnEquatorOffsetChanged`, `OnSharedGridColoringChanged`, `OnOverlaySettingsChanged`

Consumers should subscribe to visualization events instead of subscribing independently to `PlanetSettings` and re-deriving projection assumptions locally.

### 5.5 Temporary Migration Bridges

This spec was implemented through a staged hard cutover.

During migration, the following temporary bridge pattern was allowed:

- `VisualizationSettings` or `VisualizationService` may import legacy projection fields from `PlanetSettings` or closely related planet-owned settings while the authoritative runtime path is being introduced;
- legacy events such as `PlanetSettings.OnProjectionChanged` may temporarily fan into visualization-owned refresh paths while consumers are still being moved;
- readonly wrappers derived from `VisualizationContext` may temporarily preserve narrow consumer signatures during refactors.

Phase 6 removed the remaining planet-owned bridge code. New work must not reintroduce any of these temporary patterns.

The following are not allowed as "temporary bridges":

- a second long-lived projection owner that users can edit independently;
- new consumer code that keeps reading `PlanetSettings`, `InteractionSettings`, or `OverlayVisualizationState` directly for normal projection behavior;
- bridge code with no named removal phase in the migration ledger.

Every temporary bridge must be listed in Section 14 with the phase that removes it.

### 5.6 Editor Convenience State Versus Product State

The following may remain editor-local:

- foldout expansion;
- debug drawer visibility that has no product meaning;
- window layout;
- temporary diagnostic selections.

The following must not be editor-local:

- active projection type;
- active central meridian;
- any display constant that materially changes interpretation of visible results.

---

## 6. Canonical Runtime Architecture

### 6.1 Core Runtime Types

The subsystem must define the following runtime contracts.

#### `VisualizationSettings`

Persistent serialized configuration and event source.

#### `VisualizationContext`

Readonly, projection-complete snapshot derived from `VisualizationSettings`.

#### `VisualizationService`

The main entry point used by other runtime systems.

Required responsibilities:

- provide `GetCurrentContext()`;
- provide projection adapters for the active projection;
- provide world projection and unprojection helpers;
- provide ray-to-surface hit-testing;
- provide projection-ready polyline and polygon conversion;
- provide layer/depth helpers for 2D and 3D rendering;
- own shared seam-splitting policy.

#### `IProjectionAdapter`

Projection-specific implementation seam.

Required responsibilities:

- `ProjectDirectionToWorld`
- `TryUnprojectWorldPoint`
- `TryRaycastSurface`
- `ProjectPolyline`
- `ProjectPolygon`
- `GetSurfaceNormalHint` if needed for renderer orientation

#### `OrthographicProjectionAdapter`

Implements 3D sphere projection behavior.

#### `MollweideProjectionAdapter`

Implements Mollweide map behavior, including:

- central meridian offset;
- seam splitting;
- antimeridian handling;
- plane hit validation.

#### `VisualizationLayering`

Centralizes depth and layering behavior for:

- feature layering;
- edge layering;
- overlay layering;
- analysis visualization layering;
- shared planet-mesh analysis colour modes and border-band repaint paths;
- 2D map Z offsets versus 3D sphere scale offsets.

### 6.2 Shared Projection Math Boundary

Low-level math helpers such as `Mollweide` and `SphereProjection` remain valid implementation helpers, but only the visualization subsystem may call them directly for app-level rendering and hit-testing.

All other consumers should call `VisualizationService`.

### 6.3 Context Replacement For Existing Lightweight Structs

The following narrow projection structs are insufficient and must be replaced or expanded to consume `VisualizationContext`:

- `PlanetProjectionDefinition`
- `AnalysisVisualizationContext`

If a consumer needs only a subset, it may receive a trimmed readonly view, but that trimmed view must still originate from `VisualizationContext`, not local reconstruction.

---

## 7. Canonical Editor Architecture

### 7.1 Visualization Window

There must be one authoritative editor window for visualization state:

- `Tools > Planet > Visualization`

Class:

- `VisualizationWindow`

This is the only editor UI that may directly mutate `VisualizationSettings`.

`VisualizationWindow` may also host explicit batch authoring actions over durable feature data when those actions are presented as feature-editing tools rather than new shared visualization state.

### 7.2 Window Responsibilities

`VisualizationWindow` must contain the following sections.

#### Projection

- active projection selector
- inline explanation of what each projection means
- warning that projection changes affect all projection-aware tooling

#### Map Orientation

- central meridian offset control in degrees
- projection equator control in degrees latitude
- visible only when `Mollweide` is active
- tooltip describing eastward/westward central-meridian meaning and northward/southward projection-equator recentering
- debounced live preview while dragging so projection-aware rebuilds do not fire on every mouse delta
- final flush on drag release, window close, and any switch away from `Mollweide` so the persisted value matches the last previewed map orientation
- edit-mode preview commits must refresh feature meshes through `FeaturesManager.RefreshForVisualizationChange()` so geometry feature fills, border bands, and edge feature visuals follow the new projected frame, not only the base planet mesh

#### Shared Overlays

- overlay toggles that are intended to be part of shared visualization state
- each overlay must explain what it encodes and what it does not mean

#### Shared Grid Coloring

- shared `Band Count` control that edits `VisualizationSettings.SharedGridEdgeBandCount`
- shared `Per-Band Width` control that edits `VisualizationSettings.SharedGridEdgeBandWidthFraction`
- inline explanation that both controls are display/readability settings relative to current cell size, not physical geologic thicknesses
- discoverable diagnostics or assumptions text that reports the resolved internal band corridor and the display cap that preserves visible fill

#### Feature Visualization

- batch tools for geometry feature display authoring that operate on stored `Feature` fields, not on new global overrides
- `Redraw Active Features` action for rebuilding currently active feature visuals
- batch `Border Contour Mode` action that writes `Feature.BorderContourMode` across geometry features
- batch `Perimeter Ribbon Width` action that writes `Feature.PerimeterRibbonWidthFraction` across geometry features
- batch `Show Borders` action that writes `Feature.UseBorderColor` across geometry features
- batch `Show Fills` action that writes `Feature.UseFillColor` across geometry features
- every batch mutation must use an explicit apply button rather than mutating all geometry features continuously while the control is being adjusted
- UI copy for perimeter ribbon width must state plainly that it changes only the authored feature perimeter ribbon and does not change the shared internal edge-band geometry

#### Assumptions And Display Constants

- discoverable list of read-only or editable constants that materially affect visualization interpretation
- each constant labeled with provenance:
  literature-backed, geologically motivated heuristic, display/readability constant, or numerical detail

#### Diagnostics

- current resolved visualization context
- active shared-grid base color mode plus the raw requested authored mode when fallback or compatibility translation occurred
- active shared-grid transient overlay owner, if any
- current shared band count plus requested and resolved per-band width
- last shared-grid refresh reason and refresh status
- active planet settings asset
- active projection adapter
- current edit/play mode state
- stale-consumer warnings when a known consumer is still using deprecated projection APIs
- migration-shim warnings when compatibility baggage such as hidden legacy mirrors or compatibility refresh entry points still survive
- IMGUI diagnostics rows that show a left label plus a dynamic right-side value must pass both sides as explicit `GUIContent` values rather than relying on ambiguous string overloads; dynamic values like `Cell Index` or `Manual Recovery Rebuild` are data, not GUI style names, and the diagnostics surface must stay Console-clean in both edit mode and play mode.

### 7.3 Other Windows Must Stop Owning Projection

The following windows must become read-only consumers of visualization state:

- `PlanetSettingsWindow`
- `InteractionToolsWindow`
- `OverlayVisualizationWindow`
- projection-dependent analysis windows
- projection-dependent feature tooling windows

Those windows should show:

- the current projection;
- the current central meridian when applicable;
- an "Open Visualization" button or equivalent handoff.

They must not provide their own independent projection dropdown.

### 7.4 Overlay Window Fate

`OverlayVisualizationWindow` should not remain a separate projection owner.

One of two acceptable outcomes:

1. retire it and fold its controls into `VisualizationWindow`;
2. keep it as an overlay-only companion window with no projection selector and no independent projection persistence.

The preferred outcome is option 1.

---

## 8. Projection And Hit-Testing Contracts

### 8.1 Required High-Level API

The visualization subsystem must provide high-level helpers with the following intent.

#### Context

- `VisualizationContext GetCurrentContext()`

#### Point Projection

- `Vector3 ProjectDirectionToWorld(Double3 direction, VisualizationLayer layer = VisualizationLayer.Surface)`
- `Vector2 ProjectDirectionToMap(Double3 direction)` when explicitly needed for 2D logic

#### Point Unprojection

- `bool TryUnprojectWorldPoint(Vector3 worldPoint, out Double3 direction)`

#### Ray Hit-Testing

- `bool TryRaycastSurface(Ray ray, out VisualizationSurfaceHit hit)`

`VisualizationSurfaceHit` must carry:

- spherical direction;
- world hit point;
- projection type;
- whether the hit was on projected plane or sphere;
- any projection-specific metadata needed by consumers.

#### Polyline And Polygon Projection

- `ProjectedPolyline ProjectPolyline(IReadOnlyList<Double3> spherePoints, ProjectedShapeOptions options = default)`
- `ProjectedPolygonSet ProjectPolygon(Double3 centre, IReadOnlyList<Double3> boundary, ProjectedShapeOptions options = default)`

The result types must be explicit about:

- split pieces;
- loop versus open path;
- seam insertions;
- world-space vertices ready for rendering.

### 8.2 Map Orientation Policy

User-facing central meridian is always expressed in degrees.

User-facing projection equator is always expressed in degrees latitude. It is a visualization-only recentering of the Mollweide projection frame: positive values move the map centerline toward the north pole, and negative values move it toward the south pole.

Internal math may use radians, but conversion must happen inside the visualization subsystem.

Consumers must not perform their own repeated degree/radian conversion for normal rendering and picking flows.

### 8.3 Layering Policy

2D map layering and 3D sphere layering must be centralized.

Canonical Mollweide viewing contract:

- projected map geometry lives in the `XY` plane;
- the intended viewer/camera is on the `-Z` axis looking toward the origin;
- negative map `Z` is viewer-facing and positive map `Z` is farther from the viewer.

Consumers must not hardcode:

- `radius * 1.002`
- arbitrary negative map Z offsets
- camera-relative map offsets that change with SceneView orbit
- custom per-system precedence scaling

The visualization subsystem must provide named helpers for:

- surface layer;
- feature layer;
- overlay layer;
- analysis layer;
- interaction preview layer.

If display constants are needed, they must be surfaced in the visualization UI or assumptions panel when they materially affect interpretation.

### 8.4 Seam Policy

The subsystem must own the canonical strategy for:

- antimeridian crossing detection;
- seam insertion;
- contour splitting;
- polyline splitting;
- full-circle projection in Mollweide.

No consumer should carry its own seam policy.

---

## 9. Visualization Data Flow

### 9.1 Outbound Flow

The canonical data flow is:

1. `VisualizationSettings` stores projection authority.
2. `VisualizationService` builds `VisualizationContext`.
3. Consumers request projection or hit-testing behavior from `VisualizationService`.
4. Consumers render only from subsystem-produced world vertices, path pieces, and layer helpers.

### 9.2 Projection Change Flow

When projection state changes:

1. `VisualizationSettings` raises visualization events.
2. `VisualizationService` invalidates cached context and adapter state.
3. renderers rebuild from the new context.
4. in edit mode, `VisualizationWindow` explicitly refreshes live geometry feature meshes after central-meridian commits because `FeaturesManager` is not an `ExecuteAlways` visualization owner.
5. windows repaint and refresh any projection readouts.

For the `Central Meridian (deg)` slider specifically, the editor window should debounce drag-time preview commits to reduce editor hitching, but it must still guarantee one final immediate commit and persistence pass when the drag ends.
6. hit-test consumers immediately begin using the new projection behavior.

### 9.3 Shared Planet Surface Paint Flow

The shared planet surface is ordered so each layer has one clear owner:

1. authored base cell fill from the selected user-facing `CellColorMode`;
2. active runtime analysis overlay provider, if one is registered;
3. selection overlay and other interaction emphasis that must remain readable above analysis overlay paint.

The authored base layer comes from persistent planet, feature, or debug data. Runtime analysis overlay providers own transient analysis overlay cell fills, border bands, legend rows, diagnostics, active-resolution checks, and clear behavior. Selection overlay priority stays above both so selected cells remain visible when an analysis overlay is active.

Future analyses that need shared-surface paint must register a runtime grid color overlay provider instead of adding a dedicated analysis `CellColorMode` or taking over the user's selected base mode. Provider paint is still rendered through the canonical `GridColorSurfaceState`, so 3D sphere and `Mollweide` share the same surface order and projection-depth rules.

### 9.4 Resolution Change Flow

When physical planet resolution changes:

1. `PlanetSettingsWindow` stores edits as a resolution draft first.
2. The user clicks `Apply Resolution`; only this commit writes `PlanetSettings.Resolution`.
3. `PlanetSettings.OnResolutionChanged` notifies resolution-dependent caches and feature systems.
4. `VisualizationContext` reflects the new resolution.
5. the active runtime analysis overlay provider is cleared if its topology-addressed overlay state belongs to the old resolution.
6. resolution-dependent projected caches are invalidated.
7. visualization consumers rebuild through the subsystem.

The resolution draft exists because mesh resolution has exponential cell-count cost. Editing the field must not regenerate topology, invalidate feature caches, or persist a dangerous high resolution until the explicit apply button is clicked.

### 9.5 Domain Data Changes

Feature edits, topology changes, and analysis reruns do not change the projection authority. They only request fresh projected geometry from the subsystem.

---

## 10. Windows, Panels, And Hooks

### 10.1 Runtime Rendering Hooks

Projection-aware runtime rendering that needs camera callbacks must use a shared URP-safe hook layer rather than ad hoc per-system callback selection.

Canonical runtime hook owner:

- `VisualizationRenderHooks`

Preferred render-pipeline integration:

- `RenderPipelineManager.beginCameraRendering`
- `RenderPipelineManager.endCameraRendering`

If a system still needs `LineRenderer`, mesh renderers, or `Handles`-style editor drawing, the projection math must still come from `VisualizationService`.

### 10.2 Editor Scene Hooks

Canonical editor hook owner:

- `VisualizationEditorHooks`

Allowed responsibilities:

- `SceneView.duringSceneGui` integration for editor-only overlays and handles
- repaint and cache invalidation on play-mode transitions
- cleanup on assembly reload

Editor hooks may orchestrate drawing, but they must not become a second projection authority.

### 10.3 Window Handoffs

All projection-dependent editor windows must be able to open `VisualizationWindow`.

Minimum examples:

- `PlanetSettingsWindow`
- `InteractionToolsWindow`
- `FeatureInspectorWindow`
- analysis windows with spatial output

### 10.4 Read-Only Projection Banner

Projection-dependent windows must display a compact read-only projection banner showing:

- current projection name
- central meridian in degrees when Mollweide is active
- source asset name or path if helpful

This reduces hidden-state debugging.

---

## 11. Required Consumer Behavior

The following systems must consume the visualization subsystem instead of reconstructing projection locally:

### 11.1 Planet Mesh

Planet mesh generation may branch on projection type, but it must obtain projection state from `VisualizationContext`, not from `PlanetSettings.GridMode`.

Planet-owned topology choice may still affect mesh generation, but topology and projection must no longer be represented as one product-level switch.

### 11.2 Features

`FeatureObject` must ask the subsystem to:

- project cell vertices;
- project polygon boundaries;
- compute world positions in Mollweide and 3D;
- obtain layer depth rules.

### 11.3 Edge Features

`EdgeFeatureObject` must ask the subsystem to:

- project polyline points;
- split paths for Mollweide;
- obtain center, inner, and outer projected contours when needed;
- obtain projection-aware world-space depth.

### 11.4 Interaction

`InteractionManager` and all interaction renderers must ask the subsystem to:

- raycast to the surface;
- unproject map-plane hits;
- project brush previews;
- project contour previews;
- resolve central meridian consistently.

### 11.5 Kinematics Preview

Kinematic preview builders must receive `VisualizationContext` and must never treat "Mollweide vs 3D" as a two-value flag that drops the central meridian.

### 11.6 Analysis Visualization

Analysis visualization must receive `VisualizationContext` or a context-derived view.

No analysis overlay may guess the current projection from `PlanetSettings` or maintain its own local projection enum.

### 11.7 Topology And Debug Drawers

Debug and topology visualization tools must use the subsystem for any user-facing projection-aware drawing. Local math experiments are acceptable only for temporary debugging and must not become durable product code.

---

## 12. Forbidden Patterns

The following are not allowed once this subsystem is canonical.

### 12.1 Independent Projection State

No subsystem may store its own long-lived active projection type or central meridian if that state is meant to describe the current product visualization.

### 12.2 Direct PlanetSettings Projection Reads In Consumers

Consumers must not call:

- `PlanetSettings.GetGridMode()`
- `PlanetSettings.GetCentralMeridianOffset()`

for ordinary projection behavior after cutover.

### 12.3 Direct InteractionSettings Projection Reads

Consumers must not use:

- `InteractionSettings.ProjectionType`
- `InteractionSettings.CentralMeridianOffset`

because those fields should no longer exist.

### 12.4 EditorPrefs Projection Truth

No editor-only preference store may decide the active projection.

### 12.5 Local Mollweide Calls In Product Consumers

Outside the visualization subsystem, product systems must not directly call:

- `Mollweide.Project(...)`
- `Mollweide.UnprojectScaled(...)`
- `SphereProjection.RaycastToSurface(...)`

except inside narrowly approved low-level helpers that are themselves owned by the subsystem.

### 12.6 Local Layering Constants

No consumer may invent its own projection-specific Z offset or sphere scale hack for normal rendering.

### 12.7 Treating Topology As Projection Authority

The final architecture must not treat a topology enum such as `GridMode` as the authoritative projection selector.

The following specific anti-patterns are forbidden in the end state:

- leaving `Mollweide` inside a planet topology enum while still using that enum as the product projection switch;
- deleting topology selection entirely just to avoid separating ownership;
- claiming the cutover is complete while `Triangular`, `Hexagonal`, and `Mollweide` still share one authority model.

---

## 13. Canonical File Layout

### 13.1 Runtime

```
Assets/Scripts/Runtime/Visualization/
├── VisualizationSettings.cs                 # ScriptableObject source of truth
├── VisualizationContext.cs                  # Readonly resolved context
├── VisualizationService.cs                  # Main access point for consumers
├── VisualizationSurfaceHit.cs               # Hit-test result contract
├── VisualizationLayer.cs                    # Named rendering layers
├── VisualizationLayering.cs                 # 2D/3D depth rules
├── Projection/
│   ├── IProjectionAdapter.cs                # Projection-specific interface
│   ├── OrthographicProjectionAdapter.cs     # 3D sphere implementation
│   ├── MollweideProjectionAdapter.cs        # 2D map implementation
│   ├── ProjectedPolyline.cs                 # Split/open/loop path result
│   ├── ProjectedPolygonSet.cs               # One-or-many polygon result
│   └── ProjectedShapeOptions.cs             # Projection options for paths/shapes
└── Rendering/
    └── VisualizationRenderHooks.cs          # Shared render-pipeline callbacks
```

### 13.2 Editor

```
Assets/Editor/Visualization/
├── VisualizationWindow.cs                   # Authoritative visualization editor window
├── VisualizationWindow.State.cs             # Optional SessionState-backed UI state
├── VisualizationEditorHooks.cs              # SceneView hooks, cleanup, repaint
├── VisualizationReadoutGUI.cs               # Shared read-only projection banners
└── Overlay/
    └── VisualizationOverlayDrawer.cs        # Overlay drawing that follows active context
```

### 13.3 Existing Files Expected To Migrate To This Subsystem

Current projection-aware logic to absorb or reroute includes:

- `Assets/Scripts/Utilities/Projection/SphereProjection.cs`
- `Assets/Scripts/Utilities/Projection/Mollweide.cs`
- `Assets/Scripts/Runtime/Mesh/MollweideProjectionMeshBuilder.cs`
- `Assets/Scripts/Runtime/ProjectedTopology.cs`
- `Assets/Editor/OverlayVisualizationWindow.cs`
- `Assets/Editor/OverlayVisualizationDrawer.cs`
- `Assets/Scripts/Interaction/Runtime/Rendering/ProjectedShapeRenderer.cs`
- `Assets/Scripts/Interaction/Runtime/Rendering/BrushRenderer.cs`
- `Assets/Scripts/Runtime/Features/FeatureObject.cs`
- `Assets/Scripts/Runtime/Features/EdgeFeatureObject.cs`
- `Assets/Scripts/Runtime/Features/Kinematics/*`
- `Assets/Scripts/Runtime/Features/Analysis/AnalysisVisualizationInfrastructure.cs`

Planet-owned physical and topology configuration may still remain outside this folder layout in `Assets/Scripts/Runtime/Planet/` and related settings assets. The point of this spec is to centralize projection authority, not to move every planet-facing enum into the visualization folder.

---

## 14. Migration And Deprecation Targets

This section is the migration ledger for the visualization cutover.

Temporary bridges are allowed only when listed here, only for the named phases, and only in service of the one-authority end state.

### 14.1 Migration Order

The required cutover order is:

1. Phase 1: correct this spec so topology ownership, projection ownership, and migration bridges are described truthfully.
2. Phase 2: introduce `VisualizationSettings`, `VisualizationContext`, `VisualizationService`, and any narrowly scoped import bridges needed to bootstrap the subsystem.
3. Phase 3: stop using planet-owned settings as the active projection owner and split topology selection from projection selection.
4. Phase 4: remove projection ownership from interaction and overlays.
5. Phase 5: replace renderer-local projection contracts and local reconstruction paths.
6. Phase 6: delete leftover bridge code, refresh related specs, and close proof.

### 14.2 PlanetSettings And PlanetMeshSettings

Historical seam:

- `PlanetSettings.GetGridMode()`
- `PlanetSettings.GetCentralMeridianOffset()`
- `PlanetSettings.OnProjectionChanged`
- `PlanetMeshSettings.GridMode` / `Mode`

Current problem:

- planet-owned settings used to act as the main projection authority;
- `PlanetMeshSettings.GridMode` used to mix topology selection and projection selection in one enum family.

Allowed temporary bridge:

- during Phase 2, `VisualizationSettings` or `VisualizationService` may import legacy projection values from planet-owned settings so the new subsystem can come online before every consumer is migrated;
- Phase 3 should remove that import path and make `VisualizationSettings` the only mutable projection owner;
- Phase 6 removes the last of those temporary wrappers so the finished architecture no longer exposes a planet-owned projection compatibility surface.

Required end state:

- planet-owned settings keep physical configuration and any surviving topology selection;
- projection type and central meridian live in `VisualizationSettings`;
- `Mollweide` no longer survives as a planet topology enum value that doubles as projection authority;
- planet-owned projection events stop being the main product contract.

Phase 6 status:

- complete in code;
- `PlanetSettings` no longer exposes projection accessors or a projection change event;
- `PlanetMeshSettings.GridMode` has been removed from live runtime/editor code, leaving only `TopologyMode` as the planet-owned mesh-layout surface.

Current color-ownership note as of `2026-04-21`:

- `PlanetSettings.ColorMode` is the authored shared-grid base-mode owner, while runtime recolor invalidation and upload now flow through `GridColorRefreshService` and `GridColorResolver`.
- `PlanetMeshSettings.ColorMode` and `Resolution` no longer act as live colour authority surfaces; they survive only as hidden compatibility baggage for older assets, and the Visualization diagnostics call that out explicitly.
- `PlanetRenderer` now uploads a canonical `GridColorSurfaceState` containing shared cell fills, directed edge-band colours, and optional analysis hatching. The old `ComputeCellsColors(...)` and `RefreshActivePlanetRenderer()` entry points remain only as compatibility shims that self-report warnings when used.
- `FeatureObject` still renders a scoped local mesh, but it now consumes the same canonical addressed colour contract through its own `GridColorSurfaceState` instead of re-deriving semantic winners locally.
- See `Docs/implementations/0420-cell-coloring-investigation.md` for the preserved pre-cutover system map and the closeout addendum that explains which findings were resolved by the cutover.

### 14.3 InteractionSettings

Current seam:

- `InteractionSettings.ProjectionType`
- `InteractionSettings.CentralMeridianOffset`

Current problem:

- interaction persists a second projection owner and uses it for picking and preview rendering.

Allowed temporary bridge:

- none beyond normal consumer migration work that reads `VisualizationContext` while preserving unrelated interaction settings.

Required end state:

- interaction owns interaction semantics only;
- all projection and hit-testing behavior comes from `VisualizationService`.

Phase 4 status:

- complete in code;
- `InteractionSettings` no longer owns projection or central meridian fields;
- `InteractionManager`, `SmallCircleRenderer`, and `CellCollectionRenderer` now resolve picking and preview projection from `VisualizationService`.

Remove by:

- Phase 4.

### 14.4 OverlayVisualizationState And OverlayVisualizationWindow

Current seam:

- `OverlayVisualizationState.ProjectionType`
- `OverlayVisualizationWindow` as a projection-editing surface

Current problem:

- overlays can drift from the active planet projection through editor-only persistence.

Allowed temporary bridge:

- overlay-specific toggles with no product-level projection meaning may remain editor-local;
- projection readouts may remain in overlay UI during the transition, but they must be readonly.

Required end state:

- overlays follow the authoritative visualization context;
- no `EditorPrefs` value decides the active projection;
- `OverlayVisualizationWindow` is either retired or reduced to an overlay-only companion window with no projection selector.

Phase 4 status:

- complete in code;
- `OverlayVisualizationWindow` is now an overlay-only companion bound to shared `VisualizationSettings`;
- overlay drawing follows `VisualizationContext`;
- `OverlayVisualizationState` no longer exists as a runtime projection owner or compatibility type.

Remove by:

- Phase 4.

### 14.5 Local Projection Structs

Current seam:

- `PlanetProjectionDefinition`
- `AnalysisVisualizationContext`

Current problem:

- these contracts drop central meridian or otherwise encourage local projection reconstruction.

Allowed temporary bridge:

- readonly wrapper types derived from `VisualizationContext` are acceptable while broad consumer signatures are being updated, as long as they do not reconstruct projection independently.

Required end state:

- major consumers receive `VisualizationContext` or a clearly context-derived view;
- no analysis or kinematics path guesses projection from planet-owned settings.

Phase 5 status:

- complete in code;
- `PlanetProjectionDefinition` has been removed from live kinematics preview builders;
- `AnalysisVisualizationContext` now carries a `VisualizationContext`-derived view so analysis overlays retain central meridian and shared layer semantics.

Remove by:

- Phase 5 for local reconstruction behavior;
- Phase 6 for any redundant compatibility wrappers that still survive.

### 14.6 Direct Low-Level Projection Calls In Product Consumers

Current seam:

- direct product-level calls to `Mollweide.Project(...)`
- direct product-level calls to `Mollweide.UnprojectScaled(...)`
- direct product-level calls to `SphereProjection.RaycastToSurface(...)`

Current problem:

- seam handling, hit-testing rules, and projection conversion drift across consumers.

Allowed temporary bridge:

- low-level calls may remain inside visualization-owned adapters and helpers;
- temporary adapter wrappers may forward old consumer entry points into `VisualizationService` during Phases 4 and 5.

Required end state:

- product consumers ask the visualization subsystem for projection, unprojection, hit-testing, and seam-aware shape projection;
- low-level math remains an implementation detail of the subsystem, not a user-level contract spread through the app.

Phase 5/6 status:

- complete in code for the major product consumers covered by this migration;
- `FeatureObject`, `EdgeFeatureObject`, topology debug drawing, and the feature polyline editor now project through `VisualizationService` instead of calling low-level Mollweide helpers directly for normal visualization behavior.
- `FeatureObject` treats `Mollweide` feature cell fills and internal directed edge bands as projected-piece-local display geometry: the spherical cell boundary is split once by the projection adapter, and inset rings are built inside each projected XY piece so feature meshes do not bridge across the map edge.
- the remaining repository hits are confined to visualization-owned adapters, low-level helper implementations, or archival `.txt` files rather than live product consumers that own their own projection logic.

Remove by:

- Phase 5 for ordinary consumers;
- Phase 6 for any deprecated forwarding wrappers.

### 14.7 Consumer Refactors

Every direct projection read or local projection helper in:

- feature rendering
- edge rendering
- interaction
- kinematics
- analyses
- overlays

must be migrated to `VisualizationService` or a context-derived adapter supplied by that subsystem.

---

## 15. Validation Requirements

All implementation work that claims to establish or migrate to this subsystem must be validated manually in Unity.

### 15.1 Required Edit Mode Proof

At minimum:

1. Open `Tools > Planet > Visualization`.
2. Switch between `Orthographic3D` and `Mollweide`.
3. Confirm the planet mesh, feature rendering, edge rendering, kinematic preview, analysis overlays, interaction brush preview, and scene overlays all change together.
4. Adjust central meridian in Mollweide.
5. Confirm the planet, handles, overlays, hit-testing, and preview paths rotate together without visible drift.
6. Confirm projection readout banners in dependent windows update immediately.

### 15.2 Required Play Mode Proof

At minimum:

1. Enter play mode with the same scene and settings.
2. Confirm the active projection matches edit mode.
3. Repeat click, hover, brush preview, feature selection, and any active analysis or kinematic preview checks.
4. Confirm no subsystem falls back to stale editor-only projection state.

### 15.3 Required Seam Proof

In Mollweide:

1. visualize features, edges, and previews that cross the antimeridian;
2. confirm they split consistently;
3. confirm picking and editing still target the intended spherical location.

### 15.4 Required Regression Proof

In `Orthographic3D`:

1. confirm globe rendering still appears on the sphere;
2. confirm layering remains correct;
3. confirm interaction still hits the intended cells and features.

### 15.5 Required Diagnostics Proof

Confirm the visualization diagnostics surface:

- active projection;
- central meridian;
- active shared-grid base color mode and active overlay owner;
- requested versus resolved shared band width;
- last shared-grid refresh reason and refresh status;
- active settings asset;
- active mode in edit and play;
- any stale/deprecated consumer warnings implemented as part of the migration; and
- any remaining migration-shim warnings implemented as part of the shared-grid color cutover.

---

## 16. Rejection Criteria

A visualization implementation is not acceptable if any of the following remain true.

- Another subsystem still owns active projection state.
- Edit mode and play mode resolve projection through different authorities.
- Overlays can drift independently from the active planet projection.
- Any major consumer still renders from local projection logic instead of the subsystem.
- Central meridian changes affect some visible systems but not others.
- Projection-aware picking uses a different projection contract than projection-aware rendering.
- The authoritative visualization state is not build-safe.
- Users cannot tell in-window what projection is active.

---

## 17. Future Extensions

This spec is intentionally written to support future additions without re-fragmenting projection logic.

Examples that should fit this design:

- additional map projections;
- projection-specific legends;
- projection-aware label placement;
- runtime UI readouts;
- higher-resolution seam policies;
- projection-aware screenshot/export workflows.

If a future projection is added:

1. add a new projection adapter;
2. extend `VisualizationSettings` and `VisualizationWindow`;
3. keep `VisualizationContext` authoritative;
4. do not add a subsystem-specific projection owner.

---

If future contributors can build or migrate any projection-aware renderer by following this document and the result automatically behaves the same in edit mode and play mode, this spec is doing its job.

If future contributors repeatedly need to bypass this architecture to make rendering or hit-testing work, the right answer is to improve this spec rather than fragment the projection model again.
