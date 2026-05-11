# Canonical Terminology

This document defines the preferred vocabulary for cell-based analysis, rendered surfaces, clustered motion views, and derived contour paths in Basanos.

The goal is simple:

- one term per concept;
- clear separation between scientific/topological terms and rendered/display terms; and
- fewer overloaded words such as `edge`, `border`, `outline`, `boundary`, and `group`.

Use these terms in specs, editor copy, tooltips, code comments, and new API names unless there is a strong local reason not to.

## 1. Core Naming Rules

- Prefer `interface` for the scientific shared boundary between neighboring cells.
- Prefer `border band` for a rendered painted strip along a cell edge slot.
- Prefer `cell fill` for painted cell interiors.
- Prefer `cluster` for a contiguous co-moving set of readout cells.
- Prefer `perimeter` for the outside-facing outline of a cluster.
- Prefer `contour` for a traced or derived path with geometric/editor meaning.
- Prefer `polyline` when referring to the concrete ordered geometry representation of a path.

## 2. Cell And Interface Terms

### Cell

- **Cell**
  The base dual-primal grid unit.

- **Readout cell**
  A cell inside the active analysis readout region.

- **Support cell**
  A cell outside the readout region that still participates in transmission, propagation, or neighboring-boundary interpretation.

### Interface

- **Interface**
  The scientific cell-to-cell shared boundary where local deformation is evaluated.

- **Touching interface**
  An interface currently included by the active touching-edge filter.

- **Boundary-crossing interface**
  An interface whose two sides do not both lie inside the readout region.

Preferred rule:

- Use `interface` in scientific/runtime language.
- Avoid using `edge` as the primary scientific noun when the real thing is the shared cell-to-cell contact.

## 3. Surface And Paint Terms

### Fill

- **Cell fill**
  The interior color painted for a cell.

- **Readout fill**
  The default fill used to show that a cell belongs to the readout region but is not currently carrying a stronger interpretation color.

- **Cluster fill**
  The cluster identity color painted into the cells belonging to one cluster.

### Borders

- **Border band**
  The rendered painted strip along one cell edge slot on the planet mesh.

- **Cell border**
  The full set of border bands around a single cell.

- **Perimeter edge**
  An outward-facing border segment on the perimeter of a cluster.

Preferred rule:

- Use `border band` when talking about the visual strip itself.
- Use `cell border` when referring to the whole border around one cell.
- Use `perimeter edge` when referring to the outward outline of a cluster.

Avoid:

- `border` alone when the exact scale is important.
- `edge` alone when it could mean topology, interface science, or rendered border paint.

## 4. Cluster Terms

- **Cluster**
  A contiguous co-moving set of readout cells grouped by transmitted-motion similarity.

- **Micro-cluster**
  A provisional cluster below the accepted physical area or cell-count floor.

- **Cluster membership**
  The set of readout cells assigned to one cluster.

- **Cluster fill**
  The identity color painted into member cells.

- **Cluster perimeter**
  The outside-facing outline of a cluster.

- **Perimeter edge**
  One outward-facing border segment on that perimeter.

- **Internal cluster boundary**
  A border between neighboring clusters, used for motion-difference diagnostics.

- **Boundary marker**
  A rendered diagnostic showing converging, diverging, or shearing behavior between neighboring clusters.

Preferred rule:

- Use `cluster` as the canonical interpreted unit.
- Treat `block` as explanatory copy only.
- Avoid `group` as the primary noun in product language.

## 5. Contour And Path Terms

This section covers derived linework such as centre/inner/outer subduction-zone modes and other boundary-following paths.

### Support Versus Geometry

- **Boundary cells**
  The discrete ordered cell support along a feature boundary.

- **Boundary cell path**
  The ordered sequence of boundary-cell indices before geometric projection into a rendered line.

- **Contour**
  A semantically meaningful traced path derived from boundary cells, boundary geometry, or cell collections.

- **Contour polyline**
  The concrete ordered geometry representation of that contour for rendering or editing.

- **Contour vertex**
  One point in the contour polyline.

- **Contour segment**
  One segment between neighboring contour vertices.

Preferred rule:

- Use `boundary cells` for discrete topological support.
- Use `contour polyline` for the rendered or editable geometric path derived from that support.
- Use `contour segment`, not `cell segment`, for one piece of that path.

### Contour Modes

- **Cell-center contour**
  A contour that runs through boundary cell centers.

- **Inner contour**
  A contour derived on the inward side of the supported boundary path.

- **Outer contour**
  A contour derived on the outward side of the supported boundary path.

- **Inner contour segment**
  One segment of an inner contour.

- **Outer contour segment**
  One segment of an outer contour.

If the mode is explicitly implemented as an offset from another contour, these alternatives are also valid:

- **Inner-offset contour**
- **Outer-offset contour**
- **Inner-offset contour segment**
- **Outer-offset contour segment**

Preferred rule:

- For user-facing language, prefer `inner contour` / `outer contour`.
- For implementation language where offset mechanics matter, `inner-offset contour` / `outer-offset contour` is acceptable.

Avoid:

- `cell segment`
- `inner edge segment`
- `segment using inner edges`

## 6. Allowed Short Forms

These short forms are acceptable when the surrounding context is unambiguous:

- `fill` for `cell fill`
- `cluster color` for `cluster fill`
- `perimeter` for `cluster perimeter`
- `contour` for `contour polyline`

These short forms are not preferred when ambiguity is possible:

- `edge`
- `border`
- `boundary`
- `group`
- `outline`

## 7. Recommended Canonical Sentences

Use these as reference phrasings in docs and UI copy:

- `Interfaces carry deformation results, while cells carry fills and glyphs.`
- `Cluster fills identify clusters, and black perimeter edges outline each cluster.`
- `Boundary cells define the support, and a contour polyline is derived from that support.`
- `Centre, inner, and outer are contour modes.`
- `In Inner mode, the subduction zone is rendered as an inner contour composed of inner contour segments.`

## 8. Quick Mapping Table

| Use case | Preferred term |
| --- | --- |
| Scientific shared boundary between two cells | `interface` |
| Filtered scientific shared boundary | `touching interface` |
| Painted strip along one cell edge slot | `border band` |
| Full painted outline around one cell | `cell border` |
| Interior color of a cell | `cell fill` |
| Cluster identity color painted into cells | `cluster fill` |
| Outside-facing outline of a cluster | `cluster perimeter` |
| One outward-facing segment of that outline | `perimeter edge` |
| Neighboring-cluster diagnostic separator | `internal cluster boundary` |
| Ordered boundary cell indices | `boundary cell path` |
| Derived meaningful path | `contour` |
| Concrete path geometry | `contour polyline` |
| One piece of that path | `contour segment` |
| Inner-mode subduction-zone piece | `inner contour segment` |

## 9. Bottom Line

When in doubt:

- `interface` is scientific;
- `border band` is painted surface;
- `fill` is interior color;
- `cluster` is the interpreted co-moving unit; and
- `contour` is the derived path.
