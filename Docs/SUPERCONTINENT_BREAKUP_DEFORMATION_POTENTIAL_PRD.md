# Supercontinent Breakup Deformation Potential PRD

> **Implementation status:** Reviewed and partially implemented after user confirmation. The current
> runtime path includes source-resolved transmitted contribution fields, cluster-required deformation
> potential scoring, and deformation-potential visualization aliases that keep legacy cached/editor
> state loadable while moving active callers to deformation-potential terminology.

## Problem Statement

The current deformation-candidate process is not good enough for supercontinent breakup analysis. It starts from local neighboring-cell relative motion in the combined transmitted field, then optionally weights that result with geological susceptibility. That makes deformation evidence appear only after the local interface already has strong opening, closing, or shearing motion.

The desired Apple Pie VA-style workflow is different. A user should be able to place a small number of motion sources, such as subduction zones on opposite sides of a supercontinental mass, and inspect where deformation is likely to localize from the interaction between source-resolved transmitted motion, co-moving clusters, rheology, and inherited weakness. The tool should reveal likely rifting inside continental crust before the continent has already split into separate clusters, and it should later be able to represent oceanic extension where subduction consumes oceanic crust elsewhere.

The old local interface-tendency workflow should be replaced, not preserved as a parallel product or debug layer.

## Solution

Replace deformation candidates with **Deformation Potential**.

Deformation Potential is an interface-first, evidence-based interpretation layer. It uses co-moving clusters as moving material domains, source-resolved transmitted contribution fields as driving evidence, and rheology/material context as localization evidence. The output remains on neighboring-cell interfaces, with optional adjacent cell fill aggregation only for inspection.

The top-level classes remain familiar:

- `Opening`
- `Closing`
- `Shearing`
- `Mixed`
- `None`

Those labels are no longer assigned from local neighboring-cell relative motion alone. They are assigned from gated evidence channels: cluster-relative motion, source competition, cluster residual tension, rheology/material localization, and material-context interpretation.

Phase 1 must replace the old workflow end-to-end. Later phases can add oceanic area-balance heuristics, coherent-zone analysis, and triple-junction annotations.

## User Stories

1. As a worldbuilder, I want deformation potential to respond to opposing motion sources, so that supercontinent breakup can appear before local neighboring-cell relative motion is already obvious.
2. As a worldbuilder, I want likely rift zones inside a supercontinent to be visible, so that I can decide where continental breakup should start.
3. As a worldbuilder, I want deformation potential to use co-moving clusters, so that the tool reasons about material domains rather than isolated cell pairs.
4. As a worldbuilder, I want intra-cluster and inter-cluster deformation potential to be independently toggleable, so that I can inspect domain-boundary deformation separately from internal strain.
5. As a worldbuilder, I want intra-cluster deformation to require stronger evidence, so that weak material inside one cluster does not light up without a driving signal.
6. As a worldbuilder, I want weak rheology to localize deformation but not create it by itself, so that the result remains driven by motion.
7. As a worldbuilder, I want craton interiors to resist rifting, so that strong continental cores do not become default breakup zones.
8. As a worldbuilder, I want craton margins and represented weak/orogenic zones to be easier to deform, so that inherited weakness can guide breakup.
9. As a worldbuilder, I want source-resolved transmitted motion to be computed automatically, so that deformation potential works without enabling a separate source-summary feature.
10. As a worldbuilder, I want all supported source types to contribute to source competition, so that deformation potential is not hardcoded to subduction-only scenarios.
11. As a worldbuilder, I want subduction sources to remain identifiable, so that future oceanic consumption / extension-balance evidence can use them.
12. As a worldbuilder, I want opening, closing, and shearing potential to be comparable on one intensity scale, so that I can rank deformation regions visually.
13. As a worldbuilder, I want material-context labels, so that opening in continental crust reads differently from opening in oceanic crust.
14. As a worldbuilder, I want closing in continental and oceanic settings to remain visible, so that collision, accretion, and oceanic convergence are not collapsed into one ambiguous result.
15. As a worldbuilder, I want shearing to be a first-class class, so that transform-like and oblique breakup zones are not hidden as modifiers.
16. As a worldbuilder, I want `Mixed` to appear when several class scores are genuinely strong, so that oblique extension or transpression can be represented.
17. As a worldbuilder, I want one-ring smoothing to reduce speckle without blurring labels, so that coherent zones are easier to read without inventing false class changes.
18. As a worldbuilder, I want deformation potential to use all available border-band lanes, so that the primary interface interpretation is visually legible.
19. As a worldbuilder, I want optional cell fill aggregation, so that I can inspect broad regions adjacent to deformation interfaces.
20. As a worldbuilder, I want the cell fill to remain explicitly secondary, so that I do not mistake cell-center color for the scientific deformation unit.
21. As a worldbuilder, I want physical gates in `cm/yr` and `degrees`, so that thresholds preserve geological meaning across mesh resolutions.
22. As a worldbuilder, I want the most important gates editable, so that I can tune the interpretation for a scenario.
23. As a worldbuilder, I want heuristic multipliers surfaced as assumptions, so that hidden constants do not shape interpretation without explanation.
24. As a worldbuilder, I want summaries to show which evidence drove a result, so that I can understand why an interface scored high.
25. As a worldbuilder, I want per-interface explanations, so that I can inspect passed gates, source ids, cluster ids, material context, and final class.
26. As a worldbuilder, I want deformation potential to warn when clusters are disabled, so that the tool does not silently fall back to the failed old model.
27. As a worldbuilder, I want the old deformation-candidate controls removed, so that I do not accidentally use a stale workflow.
28. As a worldbuilder, I want the old weak tendency threshold removed, so that local relative-motion gating no longer defines deformation.
29. As a worldbuilder, I want the old geological susceptibility checkbox removed, so that rheology is part of the actual evidence model rather than an optional final multiplier.
30. As a worldbuilder, I want the analysis to remain non-destructive, so that deformation potential does not create or persist plate-boundary data.
31. As a worldbuilder, I want both edit mode and play mode to show the same deformation-potential behavior, so that the tool is dependable in both Unity contexts.
32. As a worldbuilder, I want the 3D sphere and `Mollweide` views to render deformation potential correctly, so that projection does not change the interpretation.

## Implementation Decisions

- Replace the deformation-candidate product surface with deformation potential throughout UI, summaries, visualization labels, result types, and durable documentation.
- Do not preserve the old local interface-relative-motion deformation diagnostic as a user-facing or debug output.
- Keep neighboring-cell interfaces as the primary scientific unit.
- Keep optional adjacent cell fill as a visualization aggregation of nearby interface potential only.
- Use co-moving clusters as required input for deformation potential.
- If deformation potential is enabled while cluster derivation is disabled or unavailable, skip deformation-potential scoring and show a clear warning.
- Add independent toggles for inter-cluster and intra-cluster potential.
- Inter-cluster potential can be driven by representative cluster-relative motion or source-competition evidence.
- Intra-cluster potential requires source competition or cluster residual evidence. Weak rheology alone is not sufficient.
- Source-resolved transmitted motion is computed automatically when deformation potential is enabled. It is independent of the existing source-summary option.
- The first implementation can use source-by-source transmitted solves behind the existing service boundary instead of redesigning the transmission solver.
- Do not add a source budget in Phase 1. The user will intentionally use a small number of sources.
- All supported applied-motion source types contribute to source competition evidence.
- Subduction sources additionally retain source-type metadata for later oceanic consumption / extension-balance work.
- Build a representative cluster motion model for deformation scoring.
- Fitted-pole clusters should predict motion at interface midpoints from the fitted angular-velocity model.
- Spherical Flow Coherence clusters should use representative transported flow direction plus representative speed, or an equivalent local smoothed cluster field.
- All source, cluster, residual, and interface comparisons happen in the interface midpoint tangent plane.
- Define class-specific evidence scores for opening, closing, and shearing before assigning a final label.
- Smooth class-specific evidence scores, not final labels.
- Use one-ring smoothing by default, based on adjacent interfaces sharing either cell.
- Keep `Shearing` as a first-class class, not only a modifier.
- Keep `Mixed` for near-tied strong class scores.
- Keep final scores broadly comparable across classes for visualization ranking.
- Add material-context interpretation labels separate from top-level class.
- Remove old controls for deformation candidates, weak tendency threshold, geological susceptibility weighting, susceptibility influence sliders, and candidate score visualization.
- Add editable key gates under an advanced foldout: minimum cluster-relative motion, minimum source contribution speed, minimum source divergence angle, minimum residual tension, and minimum visible potential score.
- Surface heuristic multipliers as read-only assumptions unless implementation tuning proves they need to be editable.
- Use all available border-band lanes for deformation-potential border bands.
- Keep cluster fills and internal cluster boundary border bands semantically separate from deformation-potential visualization.
- Do not implement oceanic consumption / extension balance in Phase 1.
- Do not implement coherent-zone length analysis in Phase 1.
- Do not implement triple-junction annotations in Phase 1.
- Do not implement recommended preset and rich cluster-quality warnings in Phase 1 beyond the required clusters warning.
- Write and review docs/spec before starting implementation.

## Phase 1 Scope

Phase 1 must be usable end-to-end and must remove the old deformation-candidate workflow.

Included:

- deformation-potential naming and product surface;
- source-resolved contribution fields computed automatically;
- representative cluster motion model;
- inter-cluster and intra-cluster toggles;
- source competition evidence;
- cluster-relative evidence;
- cluster residual evidence;
- rheology/material localization;
- craton-interior suppression;
- material-context tags;
- class-comparable `0..1` scores;
- one-ring class-specific smoothing;
- summaries and per-interface explanations;
- all-band deformation-potential border-band visualization;
- optional adjacent cell fill aggregation;
- edit mode and play mode behavior.

Deferred:

- oceanic consumption / extension-balance evidence;
- coherent-zone length boost in `km`;
- possible triple-junction / branching rift annotations;
- recommended deformation-potential preset;
- rich warnings for suboptimal cluster settings;
- source budget controls.

## First-Pass Heuristic Defaults

These defaults are geologically motivated heuristics, not literature-calibrated constants.

- `Minimum Cluster-Relative Motion`: `0.5 cm/yr`
- `Minimum Source Contribution Speed`: `0.5 cm/yr`
- `Minimum Source Divergence Angle`: `25 degrees`
- `Minimum Residual Tension`: `0.5 cm/yr`
- `Intra-Cluster Evidence Multiplier`: `0.75x` score treatment or equivalent stricter gate
- `Craton Interior Suppression`: `0.5x` score multiplier plus higher opening threshold
- `Weak-Zone Threshold Relief`: `25%`
- `Material Contrast Boost`: `1.25x`
- `One-Ring Smoothing Influence`: `0.35x`
- `Mixed Class Near-Tie Ratio`: `0.75`
- `Minimum Visible Potential Score`: `0.10`

## Testing Decisions

Basanos does not have a project-owned automated test harness for this workflow. Validation should use build checks, focused proof searches, and manual Unity checks in both edit mode and play mode.

Good validation checks external behavior:

- the old deformation-candidate UI and summaries are gone;
- deformation potential requires clusters and does not silently fall back;
- source-resolved motion is computed automatically when deformation potential is enabled;
- inter-cluster and intra-cluster toggles affect only their intended interface sets;
- intra-cluster potential does not appear from weak rheology alone;
- craton interiors are suppressed relative to craton margins and represented weak zones;
- final class labels are assigned from evidence scores after smoothing, not from smoothed labels;
- material-context tags clarify interpretation without changing the top-level class vocabulary;
- border-band visualization uses all available bands;
- cell fill remains an adjacent-interface inspection aggregation;
- 3D sphere and `Mollweide` both render the new surfaces correctly;
- play mode and edit mode clear stale surfaces correctly.

Manual Unity checks should cover:

- one supercontinent scenario with opposing source pulls;
- one inter-cluster opening scenario;
- one intra-cluster opening scenario with source/residual evidence;
- one craton-interior suppression scenario;
- one shear-dominant scenario;
- one mixed oblique scenario;
- one run with clusters disabled and deformation potential enabled;
- one run with deformation potential disabled after a visible run;
- 3D sphere and `Mollweide` projection checks;
- edit mode and play mode checks.

## Out Of Scope

- Preserving the old deformation-candidate process.
- Keeping the old local interface-relative-motion deformation diagnostic as debug output.
- Adding source-budget controls.
- Redesigning the transmitted-motion solver for one-pass multi-source contribution emission.
- Oceanic consumption / extension-balance scoring.
- Coherent-zone length scoring.
- Triple-junction / branching rift annotations.
- Creating or persisting plate-boundary data.
- Advecting cells, features, sources, or material data.
- Adding a new automated test harness.

## Further Notes

Apple Pie VA is the standing reference for the breakup framing: subduction can drive plate motion, supercontinent breakup can exploit inherited weak points, and rift systems can organize into branching patterns with failed arms. Phase 1 uses that as a geologically motivated heuristic frame, not as calibrated physics.

The implementation should update the durable analysis spec as behavior changes. If implementation discovers that a Phase 1 default or scoring gate is misleading, update this PRD or the spec before treating the code as complete.

The May 13, 2026 implementation slice tightened source-resolved contribution sampling so each one-source transmitted field reuses the same stored direction-plus-magnitude vector contract as the combined transmitted field. That keeps source-competition evidence aligned with the actual transmitted readout instead of accidentally depending on raw vector storage details.

The original user-review gate was satisfied by the implementation request on May 13, 2026.
