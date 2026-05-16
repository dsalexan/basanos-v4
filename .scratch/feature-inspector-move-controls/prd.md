# Feature Inspector Geometry QoL Controls PRD

Status: ready-for-agent
Issue tracker: local markdown fallback
Created: 2026-05-13

## Problem Statement

Feature authoring in the Feature Inspector has useful geometry operations, but the selected-feature workflow is still too slow for common placement adjustments. A user can grow or shrink a direct geometry feature by rings, but there is no dedicated, projection-aware way to pick up an existing feature and move its whole footprint across the planet while preserving its spherical shape.

The practical pain is iteration speed. When a craton, continental crust patch, or oceanic crust patch is in the wrong place, the user needs a direct manipulation control that works from the same Feature Inspector context where the feature is selected. The control must behave correctly in both Unity edit mode and play mode, and it must respect Basanos' projection model: the sphere and Mollweide are separate proof surfaces, not interchangeable flat views.

## Solution

Add a direct-geometry "Move Feature" mode to the Feature Inspector. When a single direct geometry feature is selected and visible at the current timeline time, the inspector shows a toggle button. Enabling the mode lets the user click inside the selected feature footprint in SceneView, drag the whole feature across the current visible surface, and release to commit the new normalized spherical polygon directions.

The existing grow/shrink controls remain ring-based for this pass. Their behavior is already present in the inspector and should continue to operate on boundary rings and selected-region rings.

The move workflow is sphere-native. The grab point is the exact surface point/cell under the cursor, and the committed motion is the shortest spherical rotation from the original grab direction to the current release direction. The selected feature's authored `SphericalPolygons` remain the source of truth; final geometry vertices are preserved as normalized spherical directions and are not snapped to cell centers.

## User Stories

1. As a worldbuilder, I want to move a selected craton by dragging it, so that I can place it without rebuilding the feature from scratch.
2. As a worldbuilder, I want to move a selected continental crust feature by dragging it, so that I can quickly tune continent layout.
3. As a worldbuilder, I want to move a selected oceanic crust feature by dragging it, so that oceanic regions can be adjusted with the same workflow as land regions.
4. As a worldbuilder, I want the move control in the Feature Inspector, so that placement edits live next to the selected feature's other controls.
5. As a worldbuilder, I want "Move Feature" to be an explicit toggle, so that ordinary selection, region tools, and camera navigation are not accidentally hijacked.
6. As a worldbuilder, I want a clear way to stop moving a feature, so that I can leave the edit mode without changing selection.
7. As a worldbuilder, I want dragging to begin only when I click inside the selected feature's footprint, so that clicks elsewhere on the planet do not unexpectedly move the feature.
8. As a worldbuilder, I want the grabbed point/cell to stay under the cursor as much as the projection permits, so that dragging feels direct and predictable.
9. As a worldbuilder, I want the feature to preserve its spherical shape while moving, so that the edit is a placement adjustment rather than a deformation.
10. As a worldbuilder, I want the final feature geometry to remain normalized spherical data, so that later resolution changes still resolve from projection-agnostic source geometry.
11. As a worldbuilder, I want movement to work in 3D sphere view, so that I can edit features directly on the globe.
12. As a worldbuilder, I want movement to work in Mollweide view, so that I can tune global layout from the flat proof surface.
13. As a worldbuilder, I want Mollweide drag to respect seams and poles, so that the flat map does not corrupt spherical feature data.
14. As a worldbuilder, I want the feature to update visually while dragging, so that I can stop at the right place.
15. As a worldbuilder, I want sphere dragging to be lightweight, so that moving a feature does not rebuild cell collections on every mouse movement.
16. As a worldbuilder, I want Mollweide dragging to preview exact projected geometry, so that the non-linear projection does not mislead me during placement.
17. As a worldbuilder, I want release to commit the move once, so that undo treats the drag as one meaningful operation.
18. As a worldbuilder, I want undo/redo to restore the feature's previous footprint and visualization, so that exploratory placement is safe.
19. As a worldbuilder, I want move mode to be disabled for inactive features, so that I do not edit invisible geometry with no SceneView feedback.
20. As a worldbuilder, I want move mode to be disabled for container features, so that moving a plate does not silently rewrite descendant geometry.
21. As a worldbuilder, I want move mode to be disabled for edge features and drivers, so that path editing and kinematic controls keep their own semantics.
22. As a worldbuilder, I want child drivers and edge features not to be rewritten automatically, so that moving a footprint does not silently change tectonic meaning.
23. As a worldbuilder, I want dependent visuals and caches to refresh after commit, so that fills, border bands, contours, and readouts reflect the moved footprint.
24. As a worldbuilder, I want the ring-based grow and shrink controls to remain available, so that existing fast footprint adjustments still work.
25. As a worldbuilder, I want grow/shrink and move controls to explain themselves with tooltips or help text, so that their units and side effects are discoverable in-window.
26. As a maintainer, I want the move implementation to share the Feature Inspector's existing SceneView edit-mode patterns, so that interaction state, event cleanup, and repaint behavior remain familiar.
27. As a maintainer, I want the move implementation to use the shared visualization raycast path, so that sphere and Mollweide cursor hits follow the same projection contracts as the rest of the editor.
28. As a maintainer, I want the move implementation to respect edit-mode asset persistence and play-mode transient state, so that the same workflow behaves correctly in both Unity contexts.
29. As a maintainer, I want the touched production code to include durable comments for projection assumptions, undo grouping, cache invalidation, and edit/play persistence, so that future agents can understand the flow locally.
30. As a maintainer, I want manual validation steps recorded, so that the feature is not considered complete without proof in edit mode, play mode, sphere view, and Mollweide view.

## Implementation Decisions

- Keep grow/shrink ring-based for this pass. Do not convert the visible controls to kilometers.
- Add an explicit "Move Feature" toggle to the Feature Inspector for a single selected direct geometry feature.
- Support only direct geometry features: cratons, continental crust features, and oceanic crust features.
- Do not support container features such as plates in this pass. A plate footprint is derived from geometry descendants, so moving a plate is a separate multi-feature operation.
- Do not support edge features, driver features, or multi-selection in this pass.
- Enable move mode only when the selected direct geometry feature is active at the current timeline time and has a live feature visualization object.
- Use the shared visualization raycast service to resolve SceneView cursor hits to normalized spherical directions in both 3D sphere and Mollweide projections.
- Require drag start to occur inside the selected feature's current resolved cell footprint.
- Use the exact cursor hit direction at mouse-down as the drag anchor.
- Capture the selected feature's original spherical polygons at mouse-down.
- Compute movement as the shortest sphere-native rotation from the original grab direction to the current hit direction.
- Preserve the selected feature's shape by applying the same sphere-native rotation to every polygon vertex.
- Preserve final polygon vertices as normalized spherical directions. Do not snap final vertices to cells.
- Use a hybrid preview strategy:
  - On the 3D sphere, preview by rotating the live feature object transform during drag and keep feature data unchanged until release.
  - In Mollweide, update exact rotated spherical polygons and refresh projected visualization during drag because rigid flat-map transforms are not faithful to the non-linear projection.
- On sphere mouse-up, reset the preview transform, write the rotated polygons once, and run the normal feature-modified path.
- On Mollweide mouse-up, collapse the drag into one committed operation and leave the exact final rotated polygons in place.
- Group each drag into a single undo operation named around "Move Feature".
- In edit mode, dirty the manager and backing features asset where appropriate, following existing Feature Inspector and polyline-editor persistence patterns.
- In play mode, mutate only runtime manager state and avoid treating the edit as an asset write.
- After commit, mark the selected feature's geometry/cache state dirty, refresh visualization, refresh Feature Inspector stats, request SceneView repaint, and allow normal dependent visualization paths to rebuild.
- Do not rewrite child driver data, edge feature polylines, anchor point data, or other dependent authored data.
- Allow movement across Mollweide seams and poles; rely on the existing projection adapter's split-piece handling.
- Add in-window explanation for the move toggle and drag behavior. Explain that the operation moves only the selected direct geometry feature, preserves spherical shape, and commits normalized spherical geometry on release.
- Add focused code commentary around the move mode's projection assumptions, preview-vs-commit split, undo grouping, and edit/play dirtying contract.
- Refresh the durable feature editor specification after implementation so the Feature Inspector documentation describes the new move mode and validation expectations.

## Testing Decisions

- Basanos does not have a project-owned automated test harness for this editor workflow. Validation should be focused manual Unity proof, not new automated test scaffolding.
- Manual validation should cover edit mode on the 3D sphere:
  - Select an active direct geometry feature.
  - Enable Move Feature.
  - Click inside the feature footprint, drag, and release.
  - Confirm visual preview moves during drag.
  - Confirm the committed feature remains in the released location.
  - Confirm undo and redo restore the old and new footprint.
- Manual validation should cover play mode on the 3D sphere with the same interaction and undo expectations available in-editor.
- Manual validation should cover edit mode in Mollweide:
  - Enable Move Feature.
  - Drag within the selected feature footprint.
  - Confirm exact projected geometry updates during drag.
  - Confirm release does not jump to a meaningfully different position.
  - Confirm seams/poles do not corrupt the committed spherical geometry.
- Manual validation should cover play mode in Mollweide with the same interaction path.
- Manual validation should cover disabled states:
  - No selected feature.
  - Multi-selection.
  - Selected plate/container.
  - Selected edge feature.
  - Selected driver feature.
  - Selected direct geometry feature inactive at current timeline time.
- Manual validation should cover cache/refresh behavior:
  - Feature cell count and area readouts mark dirty or refresh as expected after commit.
  - Cell fill, border band, perimeter ribbon, and dependent overlays repaint after commit.
  - Feature selection remains stable after moving.
- Manual validation should cover persistence:
  - In edit mode, save/reload or domain reload preserves the moved feature.
  - In play mode, movement affects runtime state without unexpectedly writing the backing asset as an edit-mode save.
- Manual validation should cover existing grow/shrink regression:
  - Boundary ring grow and shrink still operate.
  - Selection-based grow and shrink still operate.
  - Existing randomness and radius controls still behave as before.
- Good tests for this feature are behavior-focused: they prove selected feature movement, projection parity, undo grouping, dirtying/persistence, cache refresh, and disabled states. They should not assert private helper structure or incidental IMGUI layout.

## Out of Scope

- Converting grow/shrink controls from rings to kilometers.
- Moving plates or other container features by moving all geometry descendants.
- Moving multiple selected features as a block.
- Automatically moving child drivers, edge feature polylines, anchored contour supports, subduction appendages, or other dependent authored data.
- Snapping moved polygon vertices to cell centers.
- Adding a new global interaction mode outside the Feature Inspector.
- Reworking the region selection, brush, polygon capture, or polyline editing systems.
- Adding a new automated Unity test harness.
- Changing the canonical Mollweide projection contract or visualization layering convention.

## Further Notes

- The existing Feature Inspector already contains ring-based boundary and selection grow/shrink controls. This PRD treats those as retained behavior, with only minor explanatory polish if needed.
- The existing edge-feature polyline editor provides useful prior art for SceneView event subscription, drag undo grouping, edit/play dirtying, and inline inspector controls.
- The feature must use canonical terminology in UI, comments, and documentation. Prefer "cell fill", "border band", "perimeter", "contour", and "footprint" where appropriate; avoid ambiguous legacy terms when a canonical term is available.
- The implementation should be especially careful with `FeatureKinematics`, because feature objects already use local rotation for kinematic preview. The move-preview rotation must not permanently interfere with runtime kinematic transforms.
- The final implementation should close out by updating the relevant feature editor specification and by recording concrete manual proof for edit mode and play mode in both 3D sphere and Mollweide.
