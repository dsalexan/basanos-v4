# Direct Applied Motion Service Specification

> **Document status:** Current as of `2026-05-09`
> **Scope:** Canonical runtime infrastructure for direct applied-motion discovery, evaluation, sampling, and provenance
> **Primary assembly:** `Basanos.Runtime`
> **Legacy predecessor:** the removed pre-split `KinematicFieldService` runtime seam
> **Primary consumer:** `Supercontinent Breakup Analysis`
> **Runtime owner:** `DirectAppliedMotionService`

---

## 1. Purpose

The direct applied motion service is the canonical runtime answer to this question:

> "What active sources are directly imposing tangential motion here, at this time, before transmission through the geological medium?"

This service exists to make the direct, source-imposed motion field explicit and reusable.

It owns:

1. source discovery;
2. source-local motion evaluation;
3. target-scoped and point sampling; and
4. source provenance for those sampled answers.

It does **not** own path-dependent transmission through the grid, shielding, channeling, or susceptibility interpretation.

Target-scoped sampling in this service should be understood as a request and provenance convenience, not as a claim that the selected target alone defines the full scientific subject of any downstream tectonic interpretation.

---

## 2. Canonical Semantics

### 2.1 What The Service Returns

The canonical product is a **direct applied motion field**.

That means:

- active kinematic sources are discovered for the requested target or point;
- each source is evaluated at the sampled location;
- source-local spatial behavior is preserved; and
- the returned vectors are summed direct imposed motion, not transmitted motion.

Direct applied motion includes source-local behavior that is intrinsic to the source itself, such as:

- trench/source distance falloff;
- anchored trench reconstruction;
- resolved trench-side geology and side-role inference;
- role-aware side-of-trench logic; and
- driver-local orientation math.

Direct applied motion does **not** include:

- attenuation through intervening cells;
- amplification or damping from traversed materials;
- shielding by continental interiors;
- channeling through weak belts; or
- susceptibility or break-risk interpretation.

### 2.2 Not Force

This service should describe **applied motion**, not literal physical force.

Its outputs are tangential surface velocity vectors imposed by sources. Consumers may later interpret those velocities as inputs to deformation, transmission, or susceptibility models, but the direct service itself should stay velocity-first.

### 2.3 Units

The direct layer standardizes these author-facing units:

- velocity vectors: `cm/yr`
- evaluation time or duration labels: `Ma` / `Myr`
- support width: `km`
- source-local angular widths and falloffs: `radians`

### 2.4 Support Width Semantics

Target-scoped requests should expose an explicit physical `SupportWidthKm`.

That width exists so nearby offshore or adjacent source regions can remain part of the direct-motion story even when the target samples are feature-interior cells. This is especially important for cases such as a subduction zone that sits offshore from a supercontinent margin but still matters to the target analysis.

`SupportWidthKm` is:

- author-facing and physical;
- expressed in `km`, not cell rings;
- allowed to include cells not owned by the feature; and
- part of the request context, not a susceptibility heuristic.

Support width does **not** convert the direct service into a transmission solver. It only defines how much nearby space the request should consider relevant when building the direct motion picture, and it should not be treated as a hard limit on what later transmission models may carry across larger connected plate systems.

---

## 3. Core Responsibilities

`DirectAppliedMotionService` should be the canonical owner for:

- discovering active hierarchy drivers that affect the target;
- discovering geology-first subduction sources relevant to the target support region;
- evaluating each discovered source at sampled positions;
- sampling direct applied motion at points, feature interiors, boundaries, and halos;
- exposing per-source provenance, diagnostics, and summaries; and
- serving as the upstream source field for transmitted-motion evaluation.

New direct applied-motion behavior should be added here, not to `VelocityResolver`.

---

## 4. Boundaries

### 4.1 What Belongs Here

This service should answer:

- "Which sources directly affect this target or readout region?"
- "What direct motion does each source impose at this sample?"
- "What is the summed direct applied motion here?"
- "Which sources were inactive, unsupported, or outside direct influence?"

### 4.2 What Does Not Belong Here

This service should **not** answer:

- "How much of that motion reaches the interior after crossing oceanic and continental cells?"
- "How is the motion attenuated or focused by the traversed medium?"
- "Where is this feature most rift-prone, collision-prone, or shear-prone?"

Those questions belong to:

- `TransmittedAppliedMotionService` for shared through-medium motion; and
- `SupercontinentBreakupAnalysis` for breakup interpretation.

---

## 5. Sampling Model

### 5.1 Public Sampling Modes

The direct service should support the same public sampling modes that already make sense in the current field layer:

- `Point`
- `FeatureInterior`
- `FeatureBoundary`
- `FeatureHalo`
- `Planet`

Those sample domains should stay honest. If a caller asks for interior cells, the returned samples are interior samples even if the service used a larger support context around the target.

For the planet-scoped mode, the returned direct seed field samples all cells on the active dual grid. This is the source layer for the whole-planet transmitted field used by Supercontinent Breakup; it is still direct imposed motion, not transmitted motion or breakup interpretation.

### 5.2 Support Region Versus Sample Region

The sample region and support region should remain separate ideas.

- The **sample region** is where the returned answers are reported.
- The **support region** is the larger physical neighborhood around the target that the request may consider relevant.

For example:

- a feature-interior request may still use a coastal/offshore support width in `km`;
- a feature-boundary request may still consider nearby external cells for context; and
- a point request may use a radial support context if needed for source selection or diagnostics.

### 5.3 Resolution Semantics

Resolution remains explicit and should continue to control:

- target cell lookups;
- boundary reconstruction;
- anchor-mode trench reconstruction; and
- halo/support-region traversal on the current dual mesh.

User-facing semantics must stay physical where possible. `SupportWidthKm` and halo widths should not become author-facing cell counts.

### 5.4 Run-Scoped Direct Evaluation Preparation

Whole-planet consumers such as Supercontinent Breakup ask the direct service to sample every planet cell against the same discovered source inventory. The direct service therefore creates a `DirectAppliedMotionEvaluationContext` once per `DirectAppliedMotionService.EvaluateForCells(...)` call and passes that context through the source-evaluator contract.

The context is a runtime preparation surface, not an editor-only profiler shortcut. It is where expensive source data that is stable for the whole direct-field run should live, such as resolved subduction trench polylines or prepared nearest-trench segment data. Point one-off callers may still evaluate without prepared data and must preserve the same source-local behavior.

Subduction direct evaluation now prepares `PreparedSubductionSource` instances through this context. Each prepared source is keyed by source identity plus a run fingerprint covering the active resolution, authored subduction geometry, convergence-rate override state, and resolved trench-side context. The prepared source stores the effective `SubductionZoneData`, the resolved trench polyline, resolved trench-side context, and precomputed trench segment records. Analysis-local convergence overrides remain request-scoped clones and do not mutate authored feature assets.

The prepared-source cache is deliberately run-scoped. It is not a static editor cache and it is not allowed to survive across source edits, resolution changes, timeline/source-state changes, or different analysis-local convergence overrides. The fingerprint must include the data that can change the effective trench or response: source identity, active resolution, authored/free/control/anchored point data, anchor-derived geometry inputs, appendage settings, polarity or trench-side context, and the effective convergence value used for the run. If the fingerprint is missing or mismatched, the safe behavior is to rebuild the prepared source from the authored source and the active sampling context rather than reuse stale geometry.

Prepared subduction response uses one nearest-frame query per source/sample. `PreparedSubductionSource.TryEvaluateNearestFrame(...)` scans the prepared trench segment records once and returns the closest trench point, tangent, normal, segment index, angular distance, trench side, and falloff weight. Role-aware response then reuses that frame for downgoing closure, collision-like compression, overriding-side coupled compression, rollback, and trench-parallel shear. The resulting motion remains resolved in the sampled point tangent plane and reported in `cm/yr`.

The current baseline hot path for Supercontinent Breakup is:

- `TransmittedAppliedMotionService.SamplePlanet(...)` discovers the planet-scoped direct source inventory.
- `DirectAppliedMotionService.EvaluateForCells(...)` creates the run-scoped evaluation context once, then samples planet cells.
- Each sampled cell is evaluated against each discovered source.
- Source evaluators return tangential direct applied motion in `cm/yr` plus source-local diagnostics.

Manual timing notes for direct-field performance should record resolution, transmission analysis level, source count, clustering mode, and approximate wall-clock duration from the Unity Profiler or focused `Stopwatch` instrumentation around the scaffold run. Those notes are implementation evidence only; they are not scientific readouts and should not be surfaced as geological constants.

---

## 6. Source Discovery Rules

### 6.1 Hierarchy Drivers

Direct applied motion should continue to discover hierarchy drivers according to propagation semantics:

- sideways;
- upwards;
- downwards; or
- none.

This remains the canonical place for that applicability logic.

### 6.2 Resolved Subduction Sources

Direct applied motion should discover subduction forcing by trench geometry, support-region relevance, and resolved trench-side geology rather than by authored plate identity:

- subduction features are considered when their reconstructed trench geometry is relevant to the target support region;
- discovery may use support-feature overlap, nearby boundary proximity, or other geometry-first relevance tests that stay physical and auditable; and
- each discovered source should carry resolved context explaining whether the trench currently looks downgoing/overriding, collision-like, or ambiguous and why.

The important point is that direct discovery should not require shared authored plate membership or exact trench overlap with the target feature. Offshore and nearby-margin sources must still be discoverable and explainable.

For large connected plate features such as supercontinents, a discovered source may later matter well beyond the local margin. The direct layer should preserve that source provenance cleanly rather than assuming its relevance ends near the discovery neighborhood.

### 6.3 Planet-Scoped Source Inventory

For whole-planet transmitted-field runs, direct applied motion should provide a planet-scoped source inventory rather than requiring a selected local target.

The active planet-scoped inventory includes:

- authored hierarchy drivers as direct source candidates;
- all authored subduction-zone features with resolved trench-side context; and
- provenance that says the source was included by the whole-planet seed-field path rather than by local support overlap.

This planet-scoped inventory does not change target-scoped discovery semantics. Feature-scoped requests should continue to use propagation direction, support-region relevance, and nearby subduction discovery as before.

---

## 7. Result Model

The direct service should return a result model that keeps source provenance explicit.

Recommended runtime surface:

- `DirectAppliedMotionService`
- `AppliedMotionSharedContext`
- `AppliedMotionSamplingContext`
- `AppliedMotionTargetContext`
- `AppliedMotionSourceHandle`
- `DirectAppliedMotionContribution`
- `DirectAppliedMotionSample`
- `DirectAppliedMotionSourceSummary`
- `DirectAppliedMotionSummary`
- `DirectAppliedMotionResult`

Shared request/context types between direct and transmitted services are acceptable, but result types should stay semantically explicit so callers do not confuse direct and transmitted motion.

`AppliedMotionSharedContext` is the preferred per-run orchestration bundle when a caller needs more than one applied-motion answer for the same readout. The direct service should remain the canonical owner that creates this bundle because it owns target-context construction and source discovery. The shared bundle should hold:

- one authoritative `AppliedMotionSamplingContext`;
- one authoritative `AppliedMotionTargetContext`; and
- one discovered source set that later direct and transmitted steps can reuse without rediscovery.

In the active Supercontinent Breakup path, the direct service owns the planet-scoped source inventory, planet target context, and direct seed field used by transmitted orchestration. `AppliedMotionSharedContext` remains the reusable bundle shape for callers that need to carry those inputs across several direct or transmitted requests.

Each sample should preserve:

- sampled domain;
- sampled point or cell;
- summed direct applied motion;
- per-source contribution entries; and
- diagnostic messages for inactive, unsupported, or out-of-influence sources.

---

## 8. How Supercontinent Breakup Analysis Should Use It

`SupercontinentBreakupAnalysis` should use the direct service for:

- source discovery and explanation;
- direct-force-context summaries;
- debugging why a nearby trench or driver matters; and
- providing the upstream imposed-motion field for transmission.

When one whole-planet Supercontinent Breakup run needs its authoritative motion input, it should ask the direct service for the planet-scoped source inventory and direct seed field once. Cluster, internal-cluster-boundary, and corridor explanations should reuse those planet-level results where possible instead of rediscovering sources independently for local regions.

Readout-boundary explanation may still be a separate boundary sample set, but it should come from the same planet run context or source inventory so the run does not pay again for target resolution, source discovery, or duplicate direct-field assembly.

When transmitted orchestration later needs a broader propagation-domain direct field for that same run, direct applied motion should remain the canonical owner of the sampling story. Reusing already-known readout-cell samples inside a larger propagation-domain field is correct, but the reuse should still flow through `DirectAppliedMotionService` rather than duplicating direct-evaluation semantics inside transmitted code.

It should **not** treat direct applied motion as the final breakup input when the geological story depends on motion crossing intervening oceanic or continental cells.

In particular, a subduction zone that sits kilometers offshore from a supercontinent margin should still appear here as a real direct source, even if the transmitted interior response is evaluated later by another service.

The same separation should hold for plate-scale coupling stories. If a one-margin source ends up contributing to the opposite side of the same supercontinent, that far-side relevance should come from transmission and downstream interpretation, not from overloading the direct layer with assumptions about what reaches where.

---

## 9. Extension Guidance

### 9.1 Add A New Source Type

To add a new direct source kind:

1. extend the source-kind model if needed;
2. teach discovery how to produce a stable source handle;
3. implement a direct source evaluator;
4. keep outputs tangential and in `cm/yr`; and
5. document the new source family here and in nearby runtime comments.

### 9.2 Add A New Sampling Pattern

If a direct workflow needs a new sample region:

1. keep author-facing parameters physical where possible;
2. convert to resolution-specific traversal close to the implementation;
3. preserve source provenance and summaries; and
4. avoid sneaking transmission logic into the direct layer.

If broader source-discovery surfaces or planet-scale provenance queries become useful later, they should be added in a way that still keeps the direct layer focused on source-imposed motion rather than through-medium propagation.

---

## 10. Validation Expectations

When implementing or changing this service, minimum proof should include:

- a focused build for the touched runtime/editor assemblies;
- proof that nearby offshore or margin-adjacent sources are still discoverable;
- proof that whole-planet direct sampling creates one `DirectAppliedMotionEvaluationContext` per `EvaluateForCells(...)` call and reuses prepared subduction geometry across sampled cells;
- proof searches showing `BuildRenderedAnchorPolylinePoints(...)` is only used during preparation or one-off compatibility evaluation, not from the per-cell whole-planet hot path;
- proof that the service behaves correctly in both Unity edit mode and play mode when used by expected workflows; and
- truthful documentation updates when service ownership changes.

If a target-scoped workflow expects both edit mode and play mode, the feature is not complete until both paths are reviewed.

---

## 11. Bottom Line

`DirectAppliedMotionService` should become the canonical shared answer to:

> "What motion is directly imposed here by active sources, before transmission through the medium?"

That gives the codebase a clean direct-motion layer:

- source-aware;
- provenance-rich;
- support-width-aware; and
- reusable by transmitted-motion and breakup-analysis workflows without overloading one service with two different scientific meanings.

---

*Generated for the service split planning effort. Last aligned with repo docs: `2026-04-20`.*
