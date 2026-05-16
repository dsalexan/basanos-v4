# AGENTS.md

Guidance for coding agents working in this repository.

This file is the durable policy layer for agent behavior in this workspace. Keep it concise, keep it high-signal, and keep it aligned with `CLAUDE.md` when project doctrine changes.

## Project Snapshot

- Basanos v4 is a Unity geological / tectonic simulation on a spherical dual-primal grid.
- Mesh resolution is expected to grow over time.
- Features and tools must preserve geological meaning as resolution changes.

## Agent skills

### Issue tracker

Issues and PRDs are tracked as local markdown under `.scratch/`. See `docs/agents/issue-tracker.md`.

### Triage labels

Triage uses the default local label vocabulary. See `docs/agents/triage-labels.md`.

### Domain docs

This is a single-context repository with durable domain/spec docs under `Docs/`. See `docs/agents/domain.md`.

## Non-Negotiable Doctrine

### Annotation Comes First

- Treat code annotation and commentary as a completion requirement, not optional polish. Code that changes behavior but does not leave the next reader with enough local explanation is unfinished.
- Every materially changed production file must leave with accurate module, class, method, or local commentary for the touched flow. If the touched flow involves editor/runtime state, serialization, undo/redo, cache invalidation, persistence, projection, spherical math, analysis readouts, visualization, or geologic assumptions, annotation is mandatory.
- Start non-trivial changes by identifying the durable workflow, side-effect boundary, state owner, validation rule, projection assumption, geologic meaning, or sequencing constraint that a future reader must understand.
- Prefer clear XML doc comments, method-level summaries, named constants, and focused inline breadcrumbs over terse cleverness. Comments should explain why the code exists, what contract it preserves, what units or tangent frame it uses, and what side effects or refresh paths matter.
- Preserve and improve existing comments, numbered breadcrumbs, XML docs, and local explanations when touching nearby code. Do not remove commentary merely to reduce visual noise if the behavior still benefits from local explanation.
- Tests, editor tools, and debug utilities need commentary when they encode workflow policy, regression rationale, non-obvious fixtures, manual validation expectations, or projection/runtime sequencing.
- Annotation is not a license to restate obvious syntax. Avoid comments that merely narrate the next line; document ownership, ordering, units, assumptions, edge cases, persistence rules, cache refresh requirements, and geological interpretation.
- Before declaring a code change complete, re-read the touched scope and ask: "Can the next maintainer understand the changed flow without the conversation, commit history, or a call graph?" If not, add or refresh the missing commentary.

### Editor and Runtime Parity

- Treat Unity edit mode and play mode as first-class execution contexts. Do not consider a feature complete if it only works in one of them when the workflow is expected to exist in both.
- Be explicit about where state lives in each context. Editor tooling often operates on serialized assets and runtime tools often operate on copied or transient state; changes must respect the correct persistence path for both.
- Undo/redo, serialization, visualization refreshes, and data mutation paths must be reviewed with both contexts in mind.
- When fixing a bug or adding a tool, ask: "Does this behave correctly in edit mode? Does it behave correctly in play mode?" If the answer is not clearly yes for both, keep working or document the limitation.
- Basanos does not have a project-owned automated test harness, proof-script workflow, or Playwright-style validation system. Validate work through focused manual Unity checks instead, and do not frame future automation as an expected part of ordinary feature work.

### Geologic Numbers First

- Prefer physical and geological units for semantics and defaults: `km`, `km2`, `degrees` / `radians`, `cm/yr`, `Ma`, `Myr`.
- Treat `cells`, `cell rings`, `boundary index counts`, and other resolution-relative values as implementation details, not product meaning.
- Do not justify a default primarily as "1 cell", "3 cells", or similar unless the user explicitly wants a resolution-relative tool.
- If an algorithm must operate in cells, derive the cell-space value from a physical quantity at the current resolution.
- When choosing a number, ask: "What is the geological meaning of this value?" Encode that meaning first, then convert for implementation.

### Sphere-Surface Math First

- Treat the planet surface as the primary mathematical domain. Basanos data usually lives on a sphere, not in a shared flat Cartesian workspace.
- Normalized `Double3` positions are surface directions. Tangential vectors such as velocity, transmitted motion, displacement, traction, gradients, glyph directions, and interface-relative motion belong to the local tangent plane at a specific surface point.
- Never add, average, subtract, compare angles, take dot products, or cluster tangential vectors from different cells or surface points as raw 3D vectors unless the operation is deliberately modeling a global angular velocity or another explicitly sphere-native quantity.
- Before blending or comparing tangent vectors from different surface points, parallel-transport or otherwise resolve them into one named tangent frame, such as the receiving cell centre, a cluster representative point, or an interface midpoint. Project the result back onto that frame's tangent plane.
- Prefer shared spherical helpers such as `Rotation.ProjectOntoTangent`, `Rotation.TransportTangentVector`, `Rotation.TangentAngleDegrees`, cell tangent helpers, great-circle operations, and established topology/projection utilities over hand-rolled vector math.
- When subtracting two motions, state which tangent frame owns the residual or relative vector. For neighboring-cell interfaces, the default comparison frame should be the interface midpoint tangent plane unless a more specific geologic frame is documented.
- Raw Euclidean shortcuts are acceptable only for low-level numerical plumbing where the operands are already known to share the same tangent frame, or where the code comments/name make the global 3D interpretation explicit.
- During reviews and bug investigations involving motion, direction, arrows, clusters, boundaries, propagation, or surface distances, actively search for raw `Double3.Dot`, vector sums, vector differences, and normalization that may be crossing tangent frames.

### Research-Backed Defaults

- Prefer literature-backed or geologically motivated defaults over UI-convenience defaults.
- When the user refers to "Apple Pie - Va", consult `https://worldbuildingpasta.blogspot.com/2020/01/an-apple-pie-from-scratch-part-va.html#theobsessivelydetailedapproach` as a standing reference for values, techniques, and related tectonic guidance.
- If research supports a range, keep the range in physical units and choose a documented default within that range.
- If research does not support a specific number, say so explicitly and choose a conservative physical heuristic.
- Avoid false precision. A rough, explicit geologic heuristic is better than a precise-looking mesh-relative value.

### Surface Scientific Constants

- Treat scientifically meaningful constants as product-level knowledge, not hidden implementation trivia.
- This bucket includes physical constants, geologic defaults, heuristics, conversion factors, thresholds, coupling coefficients, preview-time assumptions, attenuation widths, fixed display scales, normalization constants, and similar numbers that shape interpretation or readout meaning.
- If a constant can materially change what the user concludes, it must not live only in source code.
- Minimum visibility bar: every user-relevant scientific constant needs at least two discoverable cues in product surfaces.
- One cue should be a visible label or named readout. The second cue should be a tooltip, inline help text, read-only assumptions panel entry, legend note, or another immediately discoverable explanation.
- Non-editable constants are not exempt. If they materially affect interpretation, surface them as read-only assumptions or otherwise visible explanatory UI rather than hiding them as magic numbers.
- Explain what the constant means physically or analytically, what unit it uses when applicable, why this value was chosen, and what changes if it increases or decreases when that change matters to interpretation.
- Classify the provenance of scientifically meaningful constants plainly: literature-backed, geologically motivated heuristic, display/readability constant, or numerical implementation detail.
- If a constant is heuristic rather than literature-backed, say so explicitly. Do not let a heuristic masquerade as a law of nature.
- If a visualization, threshold, or preview mode depends on normalization, clamping, fixed lengths, remapping, or another display-time constant, say so in-window where the user sees that result.
- Source-only treatment is acceptable only for low-level numerical stability terms and similarly narrow implementation details that do not materially change scientific interpretation. Even then, give them clear names and comments in code.

### Resolution Robustness

- New tools, defaults, offsets, falloff widths, brush sizes, and thresholds should behave sensibly at much higher resolution than the current project state.
- Review any mesh-relative value for whether it preserves the same real-world meaning when resolution changes.
- Keep physical-to-cell conversions close to the implementation and easy to audit.

### Explain Every Control

- Treat UI clarity as part of the product, not polish to add later.
- Every user-facing control should explain itself with a tooltip, inline help text, or another immediately discoverable in-window explanation.
- Labels alone are not enough for non-obvious controls. Explain what the control changes in user/product terms, not just its code-facing name.
- When a control uses scientific, geological, temporal, or threshold values, explain the unit and what changing the value means.
- Treat analysis/readout overlays as part of that explanation burden. If the UI shows arrows, heatmaps, contours, glyphs, or reach categories, explain what physical or analytical quantity they encode, in what units, and what they do not mean.
- Do not leave users to infer whether a visualization is showing force, influence, velocity, displacement, susceptibility, or another intermediate term. Name the actual quantity plainly in-window and in tooltips.
- If a visualization normalizes, clamps, bins, or otherwise remaps magnitude, say so explicitly where the user sees the control or legend. Do not let a normalized arrow or color ramp masquerade as a faithful magnitude readout.
- Do not make users read source code, plans, or external docs to understand what a visible knob, toggle, slider, dropdown, or button is for.

### Canonical Terminology

- `CANONICAL_TERMINOLOGY.md` at the repository root is the authoritative terminology source for cells, interfaces, fills, border bands, contours, clusters, perimeters, and related rendering or analysis terms.
- Always use the canonical terminology from that file in specs, plans, UI copy, tooltips, code comments, reviews, and user-facing explanations unless the user explicitly asks for a temporary alternate phrasing.
- Do not casually substitute non-canonical near-synonyms such as `edge`, `border`, `outline`, `boundary`, `group`, or `segment` when the canonical term is more precise.
- When repository code or older docs still use legacy wording, prefer the canonical term in new writing and call out the legacy alias only when needed to keep the mapping clear.
- If the user uses a term outside the canonical terminology, and the intended meaning is not fully unambiguous from context, stop and ask for clarification before editing or describing behavior.
- That clarification should be concrete and helpful: name the ambiguous user term, offer 1-3 likely canonical interpretations, and ask which one they mean. Prefer examples such as: "Do you mean the cell fill, the border band, the interface, the cluster perimeter, or an inner contour segment?"
- If the user's wording is clear enough to proceed safely, still mirror back the canonical term in the response so the shared vocabulary stays aligned.

### Projection-Safe Visualization

- Treat sphere and `Mollweide` as separate rendering proof surfaces, not one visualization with trivial projection swapping.
- The canonical `Mollweide` world contract is: projected map geometry lives in the `XY` plane, the intended viewer/camera is on the `-Z` axis looking toward the origin, and the viewer-facing side of the map is therefore `-Z`.
- In projected map space, negative `Z` means "toward the viewer" and positive `Z` means "away from the viewer". Do not describe positive `Z` as "in front" of the `Mollweide` map.
- For any new arrows, glyphs, contours, bands, or overlay meshes, verify both of these questions explicitly: "Is it facing the intended direction?" and "Is it drawn on the intended side / depth layer in `Mollweide`?"
- `Mollweide` hit-testing, disc normals, handle facing, and any other planar orientation hint should agree with that `-Z` viewing model. If a projected gizmo needs a plane normal, default to `Vector3.back`, not `Vector3.forward`.
- Do not assume a local transform Z offset is sufficient for `Mollweide` visibility. Prefer the shared visualization layering / projection path, and when a projection-specific depth lift is needed, make it explicit, named, and verified against the active map-depth convention.
- Do not use camera-relative offsets to fake `Mollweide` visibility. A projected overlay should stay correct even if the SceneView camera is orbiting; map-space placement should still behave as though the viewer is on `-Z`.
- Shared `Mollweide` layer helpers should move higher-priority projected content toward more negative `Z`, not toward positive `Z`. If a system must sit even farther above the map, add an explicit negative lift on top of that shared convention.
- For directional glyphs and arrows, check winding / sign / tangent orientation in both projections. A glyph that points correctly on the sphere but reverses in `Mollweide`, or renders behind the map, is not complete.
- When closing projection-aware visualization work, include concrete manual proof for both edit mode and play mode in both projection families where relevant: at minimum 3D sphere plus `Mollweide`.

## Tectonic and Geometry Guidance

- Treat `Feature.SphericalPolygons` as the canonical geometry for geometry features. These points are normalized `Double3` directions on the unit sphere; keep them normalized and projection-agnostic.
- Do not assume one feature has only one polygon. Existing code unions all polygons into one cell collection, so multi-polygon features must remain valid.
- Only geometry features own `SphericalPolygons`. Container features such as plates derive their footprint from geometry descendants; edge features use `EdgeData.Points` and `AnchorCellIndices` instead.
- Keep spherical data as the source of truth. `Mollweide` and 3D sphere coordinates are view/render projections, not persistence formats.
- The grid is a dual-primal icosahedral mesh, not a perfect hex map. Most cells are hexagons, but 12 are pentagons, so never hardcode 6-neighbour assumptions.
- Prefer repository helpers such as `Builder.GetOrBuild`, `CellCollection.FromPolygon`, `TraceBoundary`, `TraceOrderedBoundary`, `TraceContour`, and `FeatureDataCache` over custom polygon-to-cell or boundary-walk logic.
- When working with container geometry or anchored edge tools, use `FeatureDataCache.GetCellCollectionForFeatureOrDescendants` and `GetBoundaryForFeatureOrDescendants` instead of assuming only direct feature geometry matters.
- When a workflow must handle multiple disconnected regions or holes, do not rely on a single boundary list alone. Be explicit about whether you need connected components, outer perimeters only, or all polygons.
- Distinguish outer perimeters from holes, lakes, and interior seas. If a workflow means "continental rim" or "ocean-facing margin", do not accidentally operate on interior voids.
- For boundary-following tools, prefer ordered/topological boundary walks over shortest-path shortcuts that cut across interiors, unless the user explicitly wants the shortcut behavior.
- Follow existing edge-tool semantics: free polylines snap to nearest cell centres; anchor mode stores ordered boundary cell indices at a specific resolution and may render centre/inner/outer contours from that boundary.
- Edge features should only be parented under other features when that hierarchy is semantically intentional. Anchoring to a feature does not automatically mean the anchored feature should be the parent.

## Selection System Guidance

- Treat shared editor feature selection and interaction-region selection as separate systems. `FeatureToolsWindowState` owns cross-window feature selection; `InteractionController` owns selected regions, anchor cells/positions, hovered regions, and runtime-selected feature state.
- In shared feature selection, `SelectedFeatureIds` is the source of truth and preserves selection order. `SelectedFeatureId` is the primary selection and should stay equal to the last item in `SelectedFeatureIds`.
- Preserve existing modifier semantics in feature lists: plain click = single selection, `Ctrl`/`Cmd` = toggle in multi-select, `Shift` = range select from `SelectionAnchorFeatureId`. Shift-select changes the primary selection but must not move the anchor.
- `SelectionAnchorFeatureId` is part of the behavior, not incidental state. It is set by plain click or toggle-add, cleared on clear-selection, and used for visible-order range selection.
- After any shared selection mutation, call `FeatureToolsWindowState.NotifySelectionChanged()` so other windows repaint and resync. If the selection change comes from feature tools UI, keep `InteractionController.SelectedFeature` aligned to the primary selected feature or `null`.
- Preserve SessionState-backed selection persistence and reload hygiene. Selection code should continue to survive domain reloads and should prune stale feature IDs when features are deleted or reloaded.
- Batch multi-selection operations should respect current hierarchy semantics: reorder is only valid when selected features share the same parent, moves should preserve block order, and parent reassignment must exclude selected features and their descendants to avoid cycles.
- When syncing specialized windows from shared selection, preserve their filters instead of assuming all windows mirror every selection. Existing edge-boundary tooling only adopts the shared selection when the primary selected feature is an edge feature.
- Region selection consumers should use the interaction payload they are given (`SelectedRegionSpec`, selected cells, anchor cell, anchor position) rather than trying to reconstruct it from feature selection.

## Editing Expectations

- Prefer small, auditable changes.
- Preserve unrelated user changes already present in the working tree.
- On Windows, large combined multi-file patches can be rejected by tooling path/input limits, especially when many deep-path docs or plan files are created at once.
- Anticipate that limit instead of treating it as an exceptional failure. When a Windows task involves many new docs, deep paths, or broad plan scaffolding, start with smaller file-by-file or hunked patches by default.
- Do not keep retrying the same oversized combined patch. Prefer this fallback order from the start when work is broad: patch one file at a time; if needed, split one file into smaller hunks; scaffold headings first and fill content in follow-up patches; create new docs in separate file-by-file patches instead of one batch.
- Keep new file names and paths reasonably short when practical, particularly for large doc or refactor-plan batches.
- When a patch failure is caused by tooling limits rather than a bad design, say so plainly and continue with smaller application steps.
- When completing work on a feature, update that feature's spec `.md` file before considering the task done if one exists. Treat the spec refresh as part of implementation closeout, not optional follow-up documentation.
- For any feature, editor tool, or persistence change that could reasonably run in both contexts, verify behavior in both Unity edit mode and play mode, not just one.
- When describing validation in plans, reviews, or implementation notes, name the concrete manual proof: Unity windows, inspectors, scene interactions, edit mode checks, play mode checks, logs, rendered visuals, and focused proof searches where relevant. Do not ask for automated tests or proof scripts in this repository unless the user explicitly changes that policy.
- After geometry edits, update the proper cache/refresh path. Do not mutate feature or edge data and assume rendering, cached cell collections, or editor overlays will notice automatically.
- When changing doctrine or defaults, update nearby docs or code comments so the geological intent stays visible to future agents.
- For deep system-mapping, bug-tracing, or cross-cutting behavioral investigations, follow `Docs/INVESTIGATION_DOCTRINE.md` and refresh the most relevant durable spec/doc on closeout.

## Important Repository Anchors

- `Assets/Scripts/Runtime/Features/`
- `Assets/Scripts/Topology/Runtime/DualSubdividedIcosahedron/`
- `Assets/Editor/Features/`
- `Docs/INVESTIGATION_DOCTRINE.md` defines the default standard for evidence-heavy subsystem and behavior investigations.
- `CLAUDE.md` contains longer project notes; keep it aligned with this file when durable policy changes.
