# Features Editor System Specification

## Overview

The Features Editor system provides Unity Editor tooling for managing geological features in the Basanos planetary tectonics simulation. It consists of the `FeatureToolsWindow` (main editor window), the `TectonicBoundariesWindow` boundary-authoring workflow, the shared `AnalysisWindow` foundation plus dedicated analysis windows, and supporting utilities for editing geometry features, kinematic drivers, hierarchy, and temporal properties.

**Primary Entry Point:** `Tools > Features > Feature Tools`

---

## Table of Contents

1. [Architecture](#1-architecture)
0. [Mandatory Update Contract](#0-mandatory-update-contract)
2. [Data Models](#2-data-models)
3. [FeatureToolsWindow Implementation](#3-featuretoolswindow-implementation)
4. [FeatureInspectorWindow Implementation](#4-featureinspectorwindow-implementation)
5. [Inspector Display Details](#5-inspector-display-details)
6. [Data Flow](#6-data-flow)
7. [Improvement Opportunities](#7-improvement-opportunities)
8. [Known Issues & Problems](#8-known-issues--problems)
9. [Extension Guidelines](#9-extension-guidelines)

---

## 0. Mandatory Update Contract

**Whenever `Feature` data model fields are added, renamed, or removed, ALL of the following
editor windows and files must be audited and updated:**

| Window / File | What to check |
|---------------|---------------|
| `FeatureInspectorWindow.GeometryFeatures.cs` | Inspector color, temporal, type, and geometry fields |
| `FeatureToolsWindow.FeatureList.cs` | Feature row display (type prefix, status indicator) |
| `FeatureInspectorWindow.MultiSelection.cs` | Batch operations that reference Feature fields |
| `TectonicBoundariesWindow.EdgeFeatureInspector.cs` | All `feature.*` field references in inspector UI |
| `TectonicBoundariesWindow.EdgeFeatureList.cs` | Color swatch, feature row display, `CreateEdgeFeature()` initializer |
| `EdgeFeatureObject.cs` | GL rendering callback: `RenderPipelineManager.endCameraRendering`<br>                           (NOT Camera.onPostRender — URP). Color source: `feature.FillColor`,<br>                           `feature.UseFillColor`. Cell-path visualization via `Dual.GetClosestCell`<br>                           and `Dual.Neighbourhood` A* pathfinding. |
| `FeatureInspectorWindow.EdgeFeatures.cs` | Edge feature inspector UI: references `feature.FillColor`,<br>                                             `feature.EdgeData.*`, `feature.TemporalRange`,<br>                                             `feature.Type == FeatureType.SubductionZone` |
| `FeatureObject.cs` | Mesh rendering (`GetCellColor`, `UpdateMaterialColors`, fill/border None guards) |
| `CellColor.cs` | Feature color cache rebuild (uses `FillColor`, `UseFillColor`) |
| `FeaturesManager.DeepCopyFeature()` | Deep-copy switch must include any new `[SerializeReference]` fields |
| `FeatureOperations.CreateNewFeature()` | `new Feature {}` initializer — `FillColor`, `UseFillColor` |
| `PlanetDataFeatureConverter.CreateFeaturesFromPlanetData()` | `new Feature {}` initializers (2×) — `FillColor`, `UseFillColor` |
| `TectonicsGenerator` (plate creation loop ~line 387) | `new Feature {}` initializer — `FillColor`, `UseFillColor` |

**Also audit** any class that calls `new Feature { ... }` inline — these are not editor
windows but will still reference Feature fields and must use `FillColor`/`UseFillColor`
instead of `VisualColor`.

**Mollweide parity note:** editor tooling must use the same central-meridian-aware Mollweide projection contract as runtime rendering. If `FeatureObject`, `EdgeFeatureObject`, and `FeatureInspectorWindow` do not share projection and unprojection settings, SceneView handles and rendered edge features will visibly drift apart.

**This list must be kept up to date.** If you add a new editor window that displays `Feature` data,
add it to this table.

_Last updated: 2026-03-07 (Phase 5, 0703-features-inspector-v2)_

---

## 1. Architecture

### 1.1 File Structure

_Last updated: 2026-03-07 (Phase 5, 0703-features-inspector-v2)_

```
Assets/Editor/Features/
├── FeatureToolsWindow/
│   ├── FeatureToolsWindow.cs              # Hierarchy window main: lifecycle, OnGUI
│   ├── FeatureToolsWindow.Timeline.cs     # Timeline controls
│   ├── FeatureToolsWindow.FeatureList.cs  # Hierarchy tree, create feature
│   ├── FeatureToolsWindow.Helpers.cs      # Interaction event handling
│   ├── FeatureToolsWindow.PlanetData.cs   # Planet data import, mesh mode tools
│   ├── FeatureWindowHelpers.cs            # Static helpers shared with FeatureInspectorWindow
│   └── Core/
│       └── FeatureToolsWindowState.cs     # Shared static singleton state
│
├── FeatureInspectorWindow/
│   ├── FeatureInspectorWindow.cs              # Inspector window main: lifecycle, OnGUI
│   ├── FeatureInspectorWindow.Selection.cs    # Cell selection info display
│   ├── FeatureInspectorWindow.GeometryFeatures.cs  # Feature inspector, hierarchy ops, geometry grow/shrink
│   ├── FeatureInspectorWindow.MoveFeature.cs       # Direct geometry footprint move mode
│   ├── FeatureInspectorWindow.Drivers.cs      # Driver editing UI
│   ├── FeatureInspectorWindow.MultiSelection.cs   # Multi-select batch operations
│   ├── FeatureInspectorWindow.EdgeFeatures.cs # Edge feature inspector
│   └── FeatureInspectorWindow.Helpers.cs      # Interaction event handling
│
├── AnalysisWindow/
│   ├── HalfEdgeFailure/
│   │   ├── HalfEdgeFailureAnalysisWindow.cs      # Dedicated Half-Edge Failure window
│   │   ├── HalfEdgeFailureAnalysisWindowState.cs # SessionState-backed window state
│   │   └── HalfEdgeFailureAnalysisWindowUtility.cs # Shared Half-Edge Failure UI helpers
│   └── Shared/
│       ├── AnalysisWindowState.cs            # SessionState-backed shared window state
│       ├── AnalysisWindowFeatureTargets.cs   # Shared target-feature discovery and adoption helpers
│       └── FeatureAnalysisWindow.cs          # Thin generic base for dedicated analysis windows
│
├── Utilities/                             # (unchanged)
├── KinematicsToolsWindow/                 # (unchanged)
└── TectonicsToolsWindow/                  # (unchanged)
```

### 1.2 Partial Class Organization

_Last updated: 2026-03-06 (Phase 6, 0603-split-features-tools)_

**FeatureToolsWindow** (5 partial class files):

| File | Responsibility |
|------|----------------|
| `FeatureToolsWindow.cs` | Lifecycle, OnGUI (timeline + hierarchy + planet data) |
| `FeatureToolsWindow.Timeline.cs` | Timeline slider and current time |
| `FeatureToolsWindow.FeatureList.cs` | Hierarchy tree, shift/ctrl multi-select, create feature |
| `FeatureToolsWindow.PlanetData.cs` | Planet data import, mesh mode batch tools |
| `FeatureToolsWindow.Helpers.cs` | AutoFindInteractionTargets, event subscription |

**FeatureInspectorWindow** (7 partial class files):

| File | Responsibility |
|------|----------------|
| `FeatureInspectorWindow.cs` | Lifecycle, OnGUI (selection info + feature inspector) |
| `FeatureInspectorWindow.Selection.cs` | Cell selection info from InteractionController |
| `FeatureInspectorWindow.GeometryFeatures.cs` | Feature inspector, hierarchy ops, geometry grow/shrink |
| `FeatureInspectorWindow.MoveFeature.cs` | SceneView move mode for one active direct geometry footprint |
| `FeatureInspectorWindow.Drivers.cs` | Driver editing (Point/Trench/Rotational/SubductionZone) |
| `FeatureInspectorWindow.MultiSelection.cs` | Batch set parent, batch reorder |
| `FeatureInspectorWindow.Helpers.cs` | AutoFindInteractionTargets, event subscription |

### 1.3 Dependencies

```
FeatureToolsWindow
├── Basanos.Runtime.Features.Data        → Feature, FeatureType, DriverData, FeaturesManager
├── Basanos.Runtime.Features.Timeline    → Timeline, TemporalRange
├── Basanos.Runtime.Planet               → PlanetSettings, FeatureObject
├── Basanos.Interaction.Runtime          → InteractionController, InteractionManager
├── Basanos.Topology.Runtime.*           → Dual mesh, CellCollection
└── Basanos.Utilities.*                  → Double3, spherical math
```

---

## 2. Data Models

### 2.1 Feature (Core Data Model)

_Last updated: 2026-02-24 (Phase 6, feature-tools-v2.1)_

**Location:** `Assets/Scripts/Runtime/Features/Data/Feature.cs`

```csharp
[Serializable]
public class Feature : ISerializationCallbackReceiver {
    // Identity
    public string ID;                          // GUID string
    public string ParentID;                    // Parent reference (null for roots)

    // Type & Visual
    public FeatureType Type;                   // Craton, ContinentalCrust, OceanicCrust, Plate, *Driver
    [FormerlySerializedAs("VisualColor")]
    public Color FillColor;         // was VisualColor
    public bool UseFillColor = true;
    public Color BorderColor = Color.black;
    public bool UseBorderColor = true;

    // Geometry (only for HasGeometry types)
    public List<List<Double3>> SphericalPolygons;  // Normalized cartesian vertices

    // Temporal
    public TemporalRange TemporalRange;        // StartTimestamp, EndTimestamp (Ma)

    // Coloring Settings
    public bool UsePlanetSettings;             // Use global or local color mode
    public CellColorMode CellColorMode;        // Features, Plate, Index, etc.
    public EdgeColorMode EdgeColorMode;        // SameAsCell, Parent, Custom
    public float EdgeInsetPercentage;          // 0.01-0.5

    // Hierarchy
    [NonSerialized] public List<Feature> Children;

    // Driver Data (only for IsDriver types)
    [SerializeReference] public DriverData DriverData;

    // Plate-specific
    public int SeedCell;                       // Initial growth cell index
}
```

**Serialization:** Uses `ISerializationCallbackReceiver` to flatten polygons into `_serializedPolygonVertices` + `_serializedPolygonLengths` lists for Unity serialization.

### 2.2 FeatureType Enum

**Location:** `Assets/Scripts/Runtime/Features/Data/FeatureType.cs`

| Category | Types | HasGeometry | IsDriver | IsContainer |
|----------|-------|-------------|----------|-------------|
| Geometry | Craton, ContinentalCrust, OceanicCrust | ✓ | | |
| Container | Plate | | | ✓ |
| Drivers | RotationalAxisDriver, PointVelocityDriver, TrenchVelocityDriver | | ✓ | |

### 2.3 DriverData Hierarchy

**Location:** `Assets/Scripts/Runtime/Features/Data/DriverData.cs`

```
DriverData (abstract)
├── Color: Color
├── IsPreviewVisible: bool
├── PropagationDirection: ForcePropagationDirection (flags)
├── abstract GetRotationAxis(Double3): Double3
└── abstract GetVelocity(): double

RotationalAxisDriverData : DriverData
├── Axis: Double3 (normalized Euler pole)
└── Velocity: double (cm/yr)

PointDriverData : DriverData
├── AnchorPoint: Double3 (normalized)
└── Velocity: double (cm/yr, positive=toward anchor)

TrenchDriverData : DriverData
├── Points: List<Double3> (polyline, normalized)
├── Velocity: double (cm/yr, positive=toward trench)
└── [Geometry methods: GetClosestPointOnTrench, GetTractionDirection, etc.]

SubductionZoneDriverData : DriverData
├── TrenchPoints: List<Double3> (polyline)
├── Closed: bool (loop or open)
├── IsLeftSideSubducting: bool (polarity)
├── ConvergenceRate: double (cm/yr)
├── RollbackRate: double (cm/yr)
├── TrenchParallelRate: double (cm/yr)
├── OverridingCompressionCoupling: double (0..1)
├── InfluenceWidth: double (radians)
├── MaxInfluence: double (radians)
├── OverridingPlateID: string (optional reference)
└── [Geometry methods: GetTrenchFrame, GetVelocityAtPoint, etc.]
```

### 2.4 ForcePropagationDirection (Flags Enum)

```csharp
[Flags]
public enum ForcePropagationDirection {
    None = 0,
    Upwards = 1 << 0,      // Affects ancestors
    Downwards = 1 << 1,    // Affects descendants
    Sideways = 1 << 2,     // Affects siblings
    All = Upwards | Downwards | Sideways,
    SiblingsAndDescendants = Sideways | Downwards,
    SiblingsAndAncestors = Sideways | Upwards
}
```

---

## 3. FeatureToolsWindow Implementation

### 3.1 Window Lifecycle

```csharp
// MenuItem registration
[MenuItem("Tools/Features/Feature Tools")]
public static void ShowWindow() {
    var window = GetWindow<FeatureToolsWindow>("Feature Tools");
    window.minSize = new Vector2(350, 500);
}

// OnEnable
void OnEnable() {
    // 1. Load timeline value
    if (Timeline.Instance != null) _timelineValue = Timeline.Instance.CurrentTime;

    // 2. Find interaction targets
    AutoFindInteractionTargets();  // PlanetSettings, InteractionManager, InteractionController

    // 3. Subscribe to events
    SubscribeInteractionEvents();  // SelectedRegionChanged
    SubscribeFeatureEvents();      // SelectedFeatureChanged

    // 4. Subscribe to subduction zone capture events
    _interactionController.OnPolygonPointCaptured += OnTrenchPointCaptured;
    _interactionController.OnFeatureClicked += HandleSubductionFeatureClicked;

    // 5. Subscribe to SceneView for custom drawing
    SceneView.duringSceneGui += OnSceneGUI;

    // 6. Subscribe to feature manager reload
    FeaturesManager.OnFeaturesRecreated += SyncSelectionWithManager;
    FeaturesManager.Instance.OnFeatureRemoved += HandleFeatureRemoved;
}

// OnDisable - mirror cleanup
void OnDisable() {
    UnsubscribeInteractionEvents();
    UnsubscribeFeatureEvents();
    // ... cleanup subduction editing state, scene GUI, feature manager subscriptions
}
```

### 3.2 OnGUI Structure

```csharp
void OnGUI() {
    _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

    DrawHeader();                    // Title + help box
    DrawTimelineSection();           // Timeline controls (foldout)
    DrawFeaturesByTypeSection();     // Hierarchy tree (foldout)
    DrawPlanetDataSection();         // Planet data import (foldout)

    EditorGUILayout.EndScrollView();
}
```

### 3.3 Core State Variables

_Last updated: 2026-03-06 (Phase 6, 0603-split-features-tools)_

```csharp
// Window state
private Vector2 _scrollPos;
private bool _timelineFoldout = true;
private bool _featuresByTypeFoldout = true;
private bool _createFeatureFoldout = true;

// Interaction references
private InteractionManager _interactionManager;
private InteractionController _interactionController;
private PlanetSettings _planetSettings;
public Feature SelectedFeature => _interactionController?.SelectedFeature;

// Timeline
private double _timelineValue = 0.0;
```

---

## 4. FeatureInspectorWindow Implementation

### 4.1 OnGUI Structure

```csharp
void OnGUI() {
    // Reserve bottom space for capture overlay if active
    float bottomMargin = _isCapturingTrench ? 120f : 0f;

    GUILayout.BeginArea(new Rect(0, 0, position.width, position.height - bottomMargin));
    _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

    DrawSelectionInfoSection();      // Cell selection info (foldout)
    DrawSelectedFeatureSection();    // Feature inspector (foldout)

    // Create new feature if none selected (appended below inspector or empty state)
    DrawCreateFeatureSection();

    EditorGUILayout.EndScrollView();
    GUILayout.EndArea();

    DrawCaptureOverlay();            // Subduction capture modal (bottom of window)
}
```

### 4.2 Shared State & Selection

Both `FeatureToolsWindow` and `FeatureInspectorWindow` share state via the `FeatureToolsWindowState` singleton.

```csharp
// Access shared state
var state = FeatureToolsWindowState.Instance;
```

**Cross-Window Repaint**
`FeatureToolsWindowState` fires a static `OnSelectionChanged` event whenever selection is modified:
```csharp
FeatureToolsWindowState.OnSelectionChanged += Repaint;
```

**Shift-Select Anchor**
The state singleton maintains `SelectionAnchorFeatureId`, which tracks the origin feature for Shift+Click range selection. It is set on standard or Ctrl+Click selection actions, ensuring the anchor is stable over multiple shift-clicks.

### 4.3 Edge Feature Inspector

_Last updated: 2026-03-07 (Phase 5, 0703-features-inspector-v2)_

When `SelectedFeature.IsEdgeFeature == true`, `DrawSelectedFeatureSection()` delegates to
`DrawEdgeFeatureInspectorSection(Feature)` in `FeatureInspectorWindow.EdgeFeatures.cs`.
This shows: ID (selectable), line color (FillColor), temporal range, plate A/B references.
Under "Polyline Geometry" sub-section: point count, total arc length, closed toggle, **Polyline Mode** toolbar (Free / Anchor), inline "Edit Polyline" toggle button.
In Anchor Mode: Anchor Feature picker, Margin (km), Anchor Points count, Clear button.
If `SubductionZone`, shows kinematic parameters plus the resolved trench-side geology summary. That geology summary is cached per selected feature/input signature inside the inspector and revalidated on a short editor-time cadence so the window does not rerun trench sampling on every IMGUI repaint while still picking up outside material edits.
Edge-feature undo recording should happen only when values actually change; do not place unconditional `Undo.RecordObject(...)` calls at the top of the inspector repaint path.
Dynamic edge-inspector readout rows that show a left label plus a computed right-side value must pass both sides as explicit `GUIContent` objects rather than relying on ambiguous string overloads. Resolved values such as `Subduction`, `Left Of Trench Direction`, and `Right Of Trench Direction` are content, not IMGUI style names, and the inspector must stay Console-clean in both edit mode and play mode.

### 4.4 TectonicBoundariesWindow Implementation

_Last updated: 2026-04-16 (Phase 4, 16-04-1-analysis-windows-edge-failure-rebuild)_

TectonicBoundariesWindow now contains:
- Edge Feature list (create, select, delete edge features)
- Minimal read-only edge feature info + hint to open FIW
- Shortcut to open the dedicated Half-Edge Failure analysis window

Half-Edge Failure analysis has moved out of this window entirely. Polyline edit section has been completely removed. Full property inspection and polyline editing of edge features is now handled in FeatureInspectorWindow when an edge feature is selected.

---

## 5. Inspector Display Details

### 4.1 Selection Section (`DrawSelectionInfoSection`)

**Displayed when:** Always visible, foldout header "Selection"

```
Selection
├── Selection Type: [Growth/GrowthWithBoundary/Single/etc.]
├── Vertex: R[res]:F[face] ([i], [j])
├── Cell: #[index]
├── Selected Cells: [count]
└── [If Growth mode]
    ├── Growth Radius: [radius]
    └── Randomness: [0.00-1.00]
```

**Warning states:**
- "InteractionController not found"
- "Selection is disabled"
- "No cell selection available"

### 4.2 Timeline Section (`DrawTimelineSection`)

**Displayed when:** Always visible, foldout header "Timeline"

```
Timeline
├── [If no Timeline] "Create Timeline" button
└── [If Timeline exists]
    ├── Current Time (Ma): [DoubleField]
    └── Active Features: [count]
```

### 5.3 Selected Feature Section (`DrawSelectedFeatureSection` + `DrawFeatureInspector`)

_Last updated: 2026-03-06 (Phase 6, 0603-split-features-tools)_

**Displayed when:** A feature is selected (`SelectedFeature != null`)

#### 4.3.1 Common Properties

```
Selected Feature
├── ID: [GUID string, read-only]
├── Type: [EnumPopup]
├── Start Time (Ma): [DoubleField]
├── End Time (Ma): [DoubleField]
├── [✓] Fill Color       ← ToggleLeft (bold); shows color picker when checked
│   [■ color picker]
├── [✓] Border Color     ← ToggleLeft (bold); shows color picker when checked
│   [■ color picker]
│
├── Feature Info (outdated?)
│   ├── Cells: [N] [↻ refresh]
│   ├── Area: [N km²] ([X% of Earth]) [↻ refresh]
│   ├── Polygons: [N] [↻ refresh]
│   └── Status: [Active/Inactive]
│
└── Visualization Settings (if FeatureObject active)
    ├── Use Planet Settings: [Toggle]
    ├── Mesh Mode: [EnumPopup - Cells/RawPolygons]
    ├── Cell Color Mode: [Sectioned popup with headers, disabled if UsePlanetSettings]
    ├── Edge Color Mode: [EnumPopup]
    └── Edge Inset: [Slider 0.01-0.5]
```

For geometry features, `Border Contour` sits inside the `Border Color` controls. It is an immediate-refresh exception: changing it rebuilds the selected feature visual right away in edit mode and play mode even when `Apply Changes Automatically` is off. Other feature inspector fields still follow the normal apply workflow.

#### 4.3.2 Geometry Features (Craton/ContinentalCrust/OceanicCrust)

```
[Common Properties above]
│
├── Placement
│   ├── [Move Feature] explicit SceneView toggle
│   └── Help text explaining direct geometry footprint movement and child-data limits
│
├── Growth Randomness: [Slider 0-1]
│
├── Boundary Operations
│   ├── Radius: [IntSlider 1-25]
│   └── [Shrink] [Grow] buttons
│
├── Selection Operations (disabled if no selection)
│   ├── Radius: [IntSlider 1-25]
│   └── [Shrink] [Grow] buttons
│
├── Apply Changes Automatically: [Toggle]
└── [Apply Changes] [Delete Feature] buttons
```

`Move Feature` is shown only for a single selected direct geometry feature (`Craton`, `ContinentalCrust`, or `OceanicCrust`) that is active at the current timeline time and has a live `FeatureObject`. It is disabled for multi-selection, containers such as `Plate`, edge features, driver features, inactive features, and geometry without valid authored spherical polygons.

When enabled, the SceneView handler uses `VisualizationService.TryRaycastSurface()` so both 3D sphere and Mollweide cursor hits resolve to normalized spherical directions. Mouse-down must occur inside the selected feature's current resolved cell footprint. The drag records one undo group, captures the original `SphericalPolygons`, and applies the shortest sphere-native rotation from the grab direction to the current cursor direction. Sphere view previews by rotating the live feature transform for responsiveness and writes authored geometry once on mouse-up. Mollweide previews by writing exact rotated spherical polygons and refreshing the projected visualization during drag because a rigid flat-map transform would not preserve the projection. Release commits through `FeaturesManager.NotifyFeatureModified()`, marks feature stats dirty, and lets cell fill, border band, perimeter, and cache consumers rebuild from the moved footprint. Child drivers, edge-feature polylines, and anchored contour data are intentionally not rewritten.

#### 4.3.3 Driver Features (when driver is directly selected)

```
[Common Properties above]
│
├── Driver Properties
│   ├── [If SubductionZone] "Recapture Points" button
│   └── [Driver-specific editor via DriverEditorUtils.DrawDriverEditor]
│
└── [Apply Changes] [Delete Feature] buttons
```

#### 4.3.4 Multi-Selection Inspector

Multi-Selection (shown when 2+ features selected)
├── N features selected
│
├── Set Parent
│   ├── [Make Root (remove parent)] button
│   └── [Parent dropdown] [Set Parent] button
│
├── Reorder (only when all share same parent)
│   └── [⇤ To First] [↑ Up] [↓ Down] [⇥ To Last]
│
└── [Clear Selection] button

### 4.4 Hierarchy Section (`DrawHierarchySection`)

**Displayed when:** A feature is selected, inside Selected Feature foldout

```
Hierarchy
├── Parent: [Type (ID...)] or "(Root)"
├── Set Parent: [Dropdown of valid parents]
├── [↑ To Grandparent] [Make Root] buttons
│
├── Create Child Feature (geometry features only)
│   └── [Create Subduction Zone] button
│
├── Order
│   ├── Position: N of M
│   └── [⇤] [↑ Up] [↓ Down] [⇥] buttons
│
└── Children: [count] (if any)
```

### 5.5 Features By Type Section (`DrawFeaturesByTypeSection`)

_Last updated: 2026-03-07 (Phase 5, 0703-feature-tools-window)_

**Displayed when:** Always visible, foldout header "Hierarchy"

```
Hierarchy
├── Filter Type: [EnumPopup]
├── [Show Hierarchy] [Show Filtered] toggle buttons
│
└── All Features (N):
    ├─ [●/○] [Type] ID... [N children] [↑↓+×]
    │  ├─ [●/○] [Type] ID...
    │  └─ [●/○] [Type] ID...
    └─ [●/○] [Type] ID...
```

**Type prefixes:** `[Cr]` Craton, `[Co]` Continental, `[Oc]` Oceanic, `[Pl]` Plate, `[⟳]` Rotational, `[⊙]` Point, `[⌇]` Trench, `[?]` Unknown

**Interaction:**
- Click:       single select (clear all, select this)
- Ctrl+click:  toggle this feature in/out of selection
- Shift+click: range select from primary to this feature
Multiple selected features are highlighted blue.

**Status indicator:** `●` active at current time, `○` inactive

**Buttons per row:**
- `↑` Move up in sibling order (CTRL+click moves to very top `⇈`)
- `↓` Move down in sibling order (CTRL+click moves to very bottom `⇊`)
- `+` Add child (shows context menu for geometry/container/driver types, plus an Edge Feature submenu with all three edge types. tooltip: "Add a child feature")
- `×` Remove feature (with confirmation if has children, tooltip: "Remove this feature (and all children)")

**Create Feature Section:**
- Contains buttons to create root-level Geometry, Container, Driver, and Edge features. Includes an Edge Features subsection (Rift Zone, Subduction Zone, Transform Fault).

**Child Selection Row:**
- Features with children show an additional row with `[Sel. Children]` and `[Desel. Children]` buttons below them.

### 5.6 Visualization Window Feature Visualization Section

`Tools > Planet > Visualization` now contains a `Feature Visualization` section for batch display authoring across all geometry features. These controls edit stored `Feature` data and then refresh active visuals; they do not introduce new global feature overrides in `VisualizationSettings`.

- `Redraw Active Features` rebuilds current active geometry visuals through `FeaturesManager.RefreshAllFeatures()`.
- `Border Contour Mode` batch-applies `Feature.BorderContourMode` to all geometry features and refreshes active visuals.
- `Border Band Thickness` batch-applies `Feature.EdgeInsetPercentage` to all geometry features. The UI must state clearly that this reuses `Edge Inset`, so it remains a cell-relative display/readability width rather than a geologic thickness.
- `Show Borders` batch-applies `Feature.UseBorderColor` to all geometry features and refreshes active visuals.
- `Show Fills` batch-applies `Feature.UseFillColor` to all geometry features, invalidates feature color caches, and refreshes active visuals.
- Each batch mutation uses an explicit apply button so the window does not silently rewrite every geometry feature while a slider or toggle is being adjusted.

### 4.6 Drivers Section (`DrawDriversSection`)

**Displayed when:** Geometry feature selected, via tab toolbar

```
Kinematic Drivers (foldout)
├── [Point | Trench | Rotational] tab bar
│
├── [Tab-specific content]
│   ├── Driver list with add/remove/select
│   └── Selected driver parameters
│
└── Drivers: Point (N) | Trench (N) | Rotational (N)
```

#### 4.6.1 Point Driver Tab

```
[Driver list with checkboxes]
│
├── Anchor Point
│   ├── [Geographic/Cartesian toggle]
│   ├── [Lat/Lon or X/Y/Z inputs]
│   └── Anchor Presets: [North Pole] [South Pole] [Null Island] [Arbitrary]
│
├── Velocity (cm/yr): [DoubleField]
│   └── Help: "(Positive = toward anchor, Negative = away)"
│
└── Propagation Direction: [Flags field]
```

#### 4.6.2 Trench Driver Tab

```
[Driver list with checkboxes]
│
├── Trench Line
│   ├── Points: [count]
│   └── Arc Length: [degrees]
│
├── Velocity (cm/yr): [DoubleField]
│   └── Help: "(Positive = toward trench, Negative = away)"
│
├── Propagation Direction: [Flags field]
│
└── Help: "Use Kinematics Tools window for detailed trench point editing."
```

#### 4.6.3 Rotational Driver Tab

```
[Driver list with checkboxes]
│
├── Rotation Axis (Euler Pole)
│   ├── [Geographic/Cartesian toggle]
│   ├── [Lat/Lon or X/Y/Z inputs]
│   └── Axis Presets: [North Pole] [South Pole] [Null Island] [Arbitrary]
│
├── Angular Velocity (cm/yr): [DoubleField]
│   └── Help: "(Positive = counter-clockwise, Negative = clockwise)"
│
└── Propagation Direction: [Flags field]
```

### 4.7 Planet Data Section (`DrawPlanetDataSection`)

```
Planet Data (foldout)
├── Data Store: [ObjectField PlanetDataStore]
├── [Create Features from Planet Data] button
│
├── Remove All Features
│   └── [Remove All Features (N)] button (red)
│
└── Mesh Mode Tools (foldout)
    ├── Target Mode: [EnumPopup Cells/RawPolygons]
    └── [Update All Features Mesh Mode (N)] button
```

### 4.8 Capture Overlay (`DrawCaptureOverlay`)

**Displayed when:** `_isCapturingTrench == true` (legacy subduction capture)

```
┌─────────────────────────────────────────┐
│ Capturing Subduction Zone               │
│ Parent: [feature ID]                    │
│ Points Captured: [N]                    │
│                                         │
│ Click on feature edges to capture...    │
│                                         │
│ [Cancel] [Finish & Create]              │
└─────────────────────────────────────────┘
```

### 4.9 Scene View Debug Overlays

_Last updated: 2026-05-09 (Mollweide selected-feature contour fix)_

When `Tools > Basanos > Debug` is active and "Draw Feature Highlight" or "Draw Feature Vertices" is enabled, the selected feature is visualized in the Scene View:
- **Geometry Features**: Draws the selected feature highlight from the feature-derived cell collection's canonical contour loops, not directly from authored polygon vertices.
- **Container Features (Plate)**: Draws the aggregated canonical contour loops of all geometry descendants (contours shown in gold).
- **Mollweide projection**: Projects each contour loop through `VisualizationService.ProjectPolyline(...)`; seam-split pieces are drawn as open projected runs so the highlight does not bridge across the map edge. Hole loops keep their own contour identity and render separately.
- **Feature Vertices**: Still draws authored polygon vertices for point inspection, using the active projection and `Vector3.back` disc normals in Mollweide.
- **Driver Features**: No debug polygons drawn.

---

## 6. Data Flow

### 6.1 Feature Selection Flow

_Last updated: 2026-03-06 (Phase 6, 0603-split-features-tools)_

```
User clicks feature in hierarchy list:
    ├── Plain click   → SetSingleSelection()
    ├── Ctrl+click    → ToggleSelection()
    └── Shift+click   → SelectRange()
         ↓
    State.SelectedFeatureIds updated
    InteractionController.SetSelectedFeature(primary)  ← still single-selection scene
         ↓
    Repaint() → OnGUI() → DrawSelectedFeatureSection()
         ├── Count == 1 → DrawFeatureInspector() (single feature)
         └── Count > 1  → DrawMultiSelectionSection() (batch ops)
```

### 6.2 Feature Modification Flow

```
User modifies property (e.g., growth radius slider)
    ↓
EditorGUI.BeginChangeCheck() / EndChangeCheck() detects change
    ↓
Feature property modified directly on Feature object
    ↓
If _applyChangesAutomatically:
    ApplyChangesToFeature(feature, "Auto Apply")
Else:
    User clicks "Apply Changes" button
    ↓
ApplyChangesToFeature():
    ├── Undo.RecordObject(featuresManager, undoName)
    ├── Undo.RecordObject(featureObject, undoName)
    ├── CellColor.InvalidateFeatureColorCache()
    ├── CellColor.InvalidatePlateColorCache()
    ├── featuresManager.UpdateFeatureVisualization(feature.ID)
    ├── EditorUtility.SetDirty(featuresManager)
    └── SceneView.RepaintAll()
```

### 6.3 Growth Operation Flow

```
User clicks "Grow" button
    ↓
FeatureOperations.GrowFeatureRing(feature, radius, randomness, planetSettings)
    ↓
TryBuildCollection():
    ├── Get resolution from PlanetSettings
    └── FeatureDataCache.GetCellCollection(feature, resolution)
    ↓
CellCollection.Grow(radius, FrontierOptions)
    ↓
CellCollection.TraceBoundary()
    ↓
ApplyPolygonUpdate():
    ├── collection.ToPolygons() → List<List<Double3>>
    ├── feature.SphericalPolygons = polygons
    ├── FeaturesManager.UpdateFeatureVisualization(feature.ID)
    └── EditorUtility.SetDirty(featuresManager)
    ↓
_featureStatsDirty = true
SceneView.RepaintAll()
```

### 6.4 Move Feature Flow

```
User enables Move Feature in Feature Inspector
    ↓
SceneView.duringSceneGui uses VisualizationService.TryRaycastSurface()
    ↓
MouseDown inside selected feature footprint:
    ├── record one "Move Feature" undo group
    ├── capture original normalized SphericalPolygons
    ├── capture exact spherical grab direction
    └── capture live FeatureObject transform for sphere preview reset
    ↓
MouseDrag:
    ├── resolve current cursor to a normalized spherical direction
    ├── compute shortest spherical rotation from grab direction to current direction
    ├── sphere view: rotate the live FeatureObject transform only
    └── Mollweide: write exact rotated spherical polygons and refresh projected visualization
    ↓
MouseUp:
    ├── reset any sphere transform preview
    ├── write final rotated normalized SphericalPolygons
    ├── FeaturesManager.NotifyFeatureModified(feature.ID)
    ├── mark Feature Inspector stats dirty
    ├── collapse undo group
    └── SceneView.RepaintAll()
```

Manual closeout proof for this workflow must cover edit mode and play mode on both 3D sphere and Mollweide. Check that drag starts only inside the selected footprint, preview follows the cursor, release does not jump, undo/redo restore the old and new footprint, disabled states stay disabled, selection remains stable, and cell fill / border band / perimeter visuals refresh after commit. For Mollweide, also check seam and pole-adjacent movement because the map-space preview is rebuilt from spherical data rather than a flat transform.

### 6.5 SubductionZone Editing Flow

```
User enters continuous append mode:
    SZ_EnterContinuousAppendMode()
        ├── Store _szPreviousSelectedFeature
        ├── Set capture source as selected feature
        └── Set InteractionMode.PolygonPointCapture
    ↓
User clicks on feature boundary in scene
    ↓
InteractionController fires OnPolygonPointCaptured(Double3 point)
    ↓
OnTrenchPointCaptured():
    ├── Check if IsContinuousAppendMode → HandleContinuousAppendPointCaptured()
    │   ├── Undo.RecordObject
    │   ├── subductionData.TrenchPoints.Add(point)
    │   ├── _szEditState.ContinuousAppendPoints.Add(point)
    │   ├── MarkFeatureDirty()
    │   └── Repaint() + SceneView.RepaintAll()
    └── Stay in capture mode for more points
    ↓
User clicks "Done":
    SZ_FinishContinuousAppendMode()
        ├── Points already added to TrenchPoints
        ├── Reset state
        ├── Restore previous selection
        └── Set InteractionMode.RegionSelection
```

---

## 7. Improvement Opportunities

### 7.1 Architecture Improvements

| Issue | Description | Recommendation |
|-------|-------------|----------------|
| **Partial class sprawl** | 8 partial classes make navigation difficult | Consider consolidating into fewer files or using composition over inheritance |
| **State machine complexity** | `SubductionZoneEditingState` has many flags | Refactor to proper state machine pattern with explicit state transitions |
| **Mixed responsibilities** | Window handles both display and business logic | Extract business logic into separate service classes |
| **Direct field access** | UI modifies Feature fields directly | Use command pattern or serialized property wrappers |

### 7.2 UI/UX Improvements

| Issue | Description | Recommendation |
|-------|-------------|----------------|
| **Deep nesting** | Many nested foldouts reduce usability | Consider tab-based organization at top level |
| **Stats refresh** | Manual refresh buttons for cell count/area | Auto-refresh on feature change with debouncing |
| **Hierarchy depth** | Tree indentation becomes cramped | Add expand/collapse all, virtual scrolling for large hierarchies |
| **Mode confusion** | Multiple modal editing states | Add persistent mode indicator banner at top |
| **Undo granularity** | Some operations don't record undo | Audit all mutations for proper Undo.RecordObject calls |

### 7.3 Performance Improvements

| Issue | Description | Recommendation |
|-------|-------------|----------------|
| **Stats calculation** | `FeatureDataCache.GetCellCount` can be slow | Cache results aggressively, invalidate on feature/resolution change |
| **Polygon serialization** | Large polygon lists cause GC pressure | Use pooled lists or native arrays |
| **Repeated lookups** | `GetFeatureObject` iterates children | Build and maintain a dictionary lookup |
| **Full repaint** | `SceneView.RepaintAll()` called frequently | Batch repaints, use dirty flags |

### 7.4 Feature Additions

_Last updated: 2026-03-06 (Phase 6, 0603-split-features-tools)_

| Feature | Description |
|---------|-------------|
| **Bulk operations** | (Implemented in v2.1) Select multiple features and apply operations |
| **Copy/paste** | Copy feature with all children and drivers |
| **Presets** | Save/load driver configurations |
| **Validation** | Real-time validation of feature configurations |
| **Search/filter** | Search features by name/ID/type |
| **Drag-and-drop** | Reparent features via drag-and-drop in hierarchy |

---

## 8. Known Issues & Problems

### 8.1 Critical Issues

| Issue | Location | Impact | Workaround |
|-------|----------|--------|------------|
| **Selection sync on reload** | `SyncSelectionWithManager()` | Selection can become stale after domain reload | Manual reselect from hierarchy |
| **Undo state corruption** | Various mutation sites | Undo can leave feature in inconsistent state | Re-apply changes manually |
| **Resolution mismatch** | `FeatureDataCache` | Cached cells invalid when resolution changes | Refresh stats manually |

### 8.2 UI Issues

| Issue | Location | Impact | Notes |
|-------|----------|--------|-------|
| **Tree modification during iteration** | `DrawFeatureListItem` | Deferred via `EditorApplication.delayCall` | Works but adds complexity |
| **SerializedObject for private fields** | `DrawFeatureObjectSettings` | MeshMode accessed via reflection | Could move MeshMode to Feature |
| **Continuous append cancel** | `SZ_CancelContinuousAppendMode` | Points removed by count, not by reference | Could fail if list modified elsewhere |

### 8.3 Architectural Issues

| Issue | Description | Risk |
|-------|-------------|------|
| **Singleton dependencies** | Heavy reliance on `FeaturesManager.Instance`, `Timeline.Instance`, etc. | Tight coupling, testing difficulty |
| **Event subscription timing** | Events subscribed in OnEnable, but targets may not exist | Null checks throughout |
| **Mixed coordinate systems** | Geographic vs Cartesian vs cell indices | Conversion errors possible |
| **Partial state machine** | SubductionZone editing uses flags instead of proper FSM | State inconsistencies possible |

### 8.4 Data Integrity Issues

| Issue | Description | Mitigation |
|-------|-------------|------------|
| **ParentID desync** | ParentID stored but children list is source of truth | `OnAfterDeserialize` sets ParentIDs |
| **Orphaned drivers** | Driver with deleted parent may persist | Should cascade delete on parent removal |
| **Polygon validity** | Operations can produce <3 vertex polygons | Validation in `ApplyPolygonUpdate` |

---

## 9. Extension Guidelines

### 9.1 Adding a New Feature Type

1. **Add to FeatureType enum** (`FeatureType.cs`):
   ```csharp
   public enum FeatureType {
       // ... existing types ...
       NewType,
   }
   ```

2. **Update extension methods** (`FeatureType.cs`):
   ```csharp
   public static bool HasGeometry(this FeatureType type) {
       return type == FeatureType.NewType || ...;
   }
   ```

3. **Add type prefix** (`FeatureToolsWindow.FeatureList.cs`):
   ```csharp
   string GetTypePrefix(FeatureType type) => type switch {
       FeatureType.NewType => "[Nt]",
       // ...
   };
   ```

4. **Add default color** (`FeatureOperations.cs`):
   ```csharp
   public static Color GetDefaultColorForType(FeatureType type) => type switch {
       FeatureType.NewType => new Color(0.5f, 0.5f, 0.5f),
       // ...
   };
   ```

5. **Add creation button** (`FeatureToolsWindow.FeatureList.cs` in `DrawCreateFeatureSection`).

### 9.2 Adding a New Driver Type

1. **Create DriverData subclass** (`DriverData.cs`):
   ```csharp
   [Serializable]
   public class NewDriverData : DriverData {
       public double SomeParameter;

       public override Double3 GetRotationAxis(Double3 referencePoint) { ... }
       public override double GetVelocity() { ... }
   }
   ```

2. **Add FeatureType** (see 8.1).

3. **Create editor config** (`IDriverEditorConfig.cs`):
   ```csharp
   public class NewDriverEditorConfig : IDriverEditorConfig<NewDriverData> { ... }
   ```

4. **Add tab to driver toolbar** (`FeatureToolsWindow.Drivers.cs`):
   ```csharp
   private static readonly string[] _driverTypeTabs = { ..., "New Driver" };
   ```

5. **Implement tab UI** (`FeatureToolsWindow.Drivers.cs`):
   ```csharp
   void DrawNewDriversUI() { ... }
   ```

### 9.3 Adding Inspector Fields

1. **Add field to Feature class** (`Feature.cs`).

2. **Handle serialization** if needed (add to `OnBeforeSerialize`/`OnAfterDeserialize`).

3. **Add UI in `DrawFeatureInspector`** (`FeatureToolsWindow.GeometryFeatures.cs`):
   ```csharp
   EditorGUI.BeginChangeCheck();
   feature.NewField = EditorGUILayout.IntField("New Field", feature.NewField);
   if (EditorGUI.EndChangeCheck()) {
       EditorUtility.SetDirty(FeaturesManager.Instance);
       ApplyChangesIfAuto();
   }
   ```

### 9.4 Best Practices

1. **Always record undo** before mutations:
   ```csharp
   Undo.RecordObject(FeaturesManager.Instance, "Operation Name");
   ```

2. **Mark dirty after changes**:
   ```csharp
   EditorUtility.SetDirty(FeaturesManager.Instance);
   ```

3. **Repaint scene** after visual changes:
   ```csharp
   SceneView.RepaintAll();
   ```

4. **Use deferred calls** for collection modifications during iteration:
   ```csharp
   EditorApplication.delayCall += () => { /* modify collection */ };
   ```

5. **Validate inputs** before applying:
   ```csharp
   if (polygons == null || polygons.Count == 0 || polygons.All(p => p.Count < 3)) {
       EditorUtility.DisplayDialog("Error", "Invalid boundary", "OK");
       return false;
   }
   ```

---

## 10. TectonicBoundariesWindow And Analysis Windows

### 10.1 TectonicBoundariesWindow

**Menu:** `Tools > Features > Tectonic Boundaries`

```
Assets/Editor/Features/TectonicBoundariesWindow/
├── TectonicBoundariesWindow.cs                      # Main window, shared selection sync, analysis handoff button
├── TectonicBoundariesWindow.EdgeFeatureList.cs      # Edge feature list, creation/deletion
├── TectonicBoundariesWindow.EdgeFeatureInspector.cs # Read-only summary + redirect to Feature Inspector
├── TectonicBoundariesWindow.Polyline.cs             # Legacy placeholder; editing moved to FeatureInspectorWindow
└── TectonicBoundariesWindowState.cs                 # SessionState persistence for edge-feature list state
```

TectonicBoundariesWindow is now focused on edge-feature authoring only. It no longer runs
Half-Edge Failure analysis. Instead, the header points users to the dedicated analysis window.

### 10.2 TectonicBoundariesWindow Sections

| Section | Method | Shows when |
|---------|--------|-----------|
| Header + analysis handoff | `DrawHeader()` | Always |
| Edge Features List | `DrawEdgeFeatureListSection()` | Always |
| Feature Inspector Redirect | `DrawEdgeFeatureInspectorSection()` | Always |

### 10.3 TectonicBoundariesWindow Selection Model

_Last updated: 2026-04-16 (Phase 4, 16-04-1-analysis-windows-edge-failure-rebuild)_

Edge feature selection in this window remains independent of shared geometry-feature selection:
- **Selected edge feature:** `_state.SelectedEdgeFeatureID` (string, persisted in SessionState)
- Selection is set by clicking a row or `Select` button in the list
- No multi-select; single-selection only
- Selecting an edge feature pushes the same feature ID into `FeatureToolsWindowState` and `InteractionController` so Feature Inspector follows along

### 10.4 TectonicBoundariesWindow Events

| Event | Handler | Purpose |
|-------|---------|---------|
| `FeatureToolsWindowState.OnSelectionChanged` | `HandleSharedSelectionChanged()` | Adopt shared selection when the primary selected feature is itself an edge feature |

### 10.5 Dedicated Half-Edge Failure Window

**Menu:** `Tools > Features > Analyses > Half-Edge Failure`

```
Assets/Editor/Features/AnalysisWindow/HalfEdgeFailure/
├── HalfEdgeFailureAnalysisWindow.cs         # Dedicated editor window and UI
├── HalfEdgeFailureAnalysisWindowState.cs    # SessionState-backed analysis state
└── HalfEdgeFailureAnalysisWindowUtility.cs  # Labels, colors, and helper text
```

The dedicated window owns:
- Target-feature selection through the shared `AnalysisWindow` foundation
- Typed `AnalysisRun<EdgeFailureAnalysisSettings, EdgeFailureAnalysisResult>` execution via `AnalysisRunner`
- Conclusion-first presentation (stability headline, ranked hotspot corridors, supporting diagnostics)
- SessionState-backed scientific controls for rigid-fit time scaling, oblique classification, clustering sensitivity, hotspot candidate threshold, and hotspot continuity span
- Supporting runtime-owned overlays for residual motion, rigid-fit motion, applied subduction forcing on first affected boundary cells with either timespan-scaled or unitary average-cell-diameter arrow lengths, and half-edge directional diagnostics
- Scene rendering through `KinematicsVisualization.GetAnalysisVisualizationHost()`

### 10.6 Edge Feature Rendering

Edge features are rendered by `EdgeFeatureObject.cs` as overlay GL primitives. Unlike geometry features:
- No mesh is generated; rendering is via `RenderPipelineManager.endCameraRendering`
- Main trench and appendage paths are emitted with `GL.LINES`
- Subduction zones also emit permanent overriding-side triangle teeth with `GL.TRIANGLES`
- Color is taken from `feature.FillColor` (`UseFillColor = false` hides the line entirely)
- Selecting a subduction zone only brightens the trench line slightly; it no longer adds a separate arrow/tick overlay
- Tooth spacing is a schematic display constant for readability at approximately `1500 km`, while each triangle side length follows the active-resolution average cell diameter; this is still display-only, not motion magnitude
- Shader: `Hidden/Internal-Colored` with `ZTest=Always` (always visible, like an overlay)

_Last updated: 2026-04-28 (subduction overriding-side teeth rendering)_

---

## Appendix A: Class Relationships Diagram

```
┌─────────────────────────────────────────────────────────────────────┐
│                        FeatureToolsWindow                           │
│  ┌──────────────┐  ┌───────────────┐  ┌────────────────────────┐   │
│  │ .Selection   │  │ .Timeline     │  │ .GeometryFeatures      │   │
│  │ - cell info  │  │ - time slider │  │ - inspector            │   │
│  │ - region     │  │ - active ct   │  │ - growth ops           │   │
│  └──────────────┘  └───────────────┘  └────────────────────────┘   │
│  ┌──────────────┐  ┌───────────────┐  ┌────────────────────────┐   │
│  │ .FeatureList │  │ .Drivers      │  │ .PlanetData            │   │
│  │ - hierarchy  │  │ - driver tabs │  │ - import               │   │
│  │ - creation   │  │ - SZ editing  │  │ - mesh mode            │   │
│  └──────────────┘  └───────────────┘  └────────────────────────┘   │
│  ┌──────────────┐                                                   │
│  │ .Helpers     │  FeatureOperations (static)                      │
│  │ - lookup     │  - CreateNewFeature()                            │
│  │ - events     │  - GrowFeatureRing()                             │
│  └──────────────┘  - ShrinkFeatureRing()                           │
└─────────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────────────┐
│                      Runtime Data Models                            │
│  ┌─────────────┐  ┌───────────────┐  ┌─────────────────────────┐   │
│  │   Feature   │◄─┤ FeaturesManager│  │    DriverData (abstract)│   │
│  │ - ID        │  │ - Features[]  │  │    ├─ RotationalAxis    │   │
│  │ - Type      │  │ - CRUD ops    │  │    ├─ Point             │   │
│  │ - Polygons  │  │ - hierarchy   │  │    └─ Trench            │   │
│  │ - Children  │  └───────────────┘  │                         │   │
│  │ - DriverData│                     └─────────────────────────┘   │
│  └─────────────┘                                                    │
└─────────────────────────────────────────────────────────────────────┘
```

---

## Appendix B: Event Flow Diagram

```
User Interaction
      │
      ├─► Click in Scene ─────────► InteractionController
      │                                    │
      │                    ┌───────────────┴───────────────┐
      │                    │                               │
      │               OnPolygonPointCaptured      SelectedFeatureChanged
      │                    │                               │
      │                    ▼                               ▼
      │           OnTrenchPointCaptured()        HandleFeatureChanged()
      │           HandleSubductionPointCaptured()          │
      │                    │                               │
      │                    └───────────┬───────────────────┘
      │                                │
      │                                ▼
      │                           Repaint()
      │                                │
      ├─► Click in Window ─────────────┤
      │                                │
      │                                ▼
      │                            OnGUI()
      │                                │
      │               ┌────────────────┼────────────────┐
      │               │                │                │
      │               ▼                ▼                ▼
      │       DrawSelection()  DrawFeature()   DrawDrivers()
      │                                │
      │                                ▼
      │                    [User modifies property]
      │                                │
      │                                ▼
      │                    ApplyChangesToFeature()
      │                                │
      │                                ▼
      │              FeaturesManager.UpdateFeatureVisualization()
      │                                │
      │                                ▼
      └──────────────────────► SceneView.RepaintAll()
```

---

*Document generated: 2026-01-24*
*Codebase version: Basanos v4*
