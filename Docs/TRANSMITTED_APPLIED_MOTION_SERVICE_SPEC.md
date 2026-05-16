# Transmitted Applied Motion Service Specification

> **Document status:** Current as of `2026-05-11` co-moving cluster retention-helper closeout
> **Scope:** Canonical runtime infrastructure for transmitted applied-motion evaluation through the grid and geological medium
> **Primary assembly:** `Basanos.Runtime`
> **Legacy predecessor:** the removed pre-split `KinematicFieldService` runtime seam
> **Primary upstream dependency:** `Docs/DIRECT_APPLIED_MOTION_SERVICE_SPEC.md`
> **Primary consumer:** `Supercontinent Breakup Analysis`
> **Runtime owner:** `TransmittedAppliedMotionService`

---

## 1. Purpose

The transmitted applied motion service is the canonical runtime answer to this question:

> "Given the known direct applied motion and the intervening geological medium, what motion meaningfully reaches these sampled places?"

This service exists so the codebase can distinguish:

- motion that sources directly impose; from
- motion that actually reaches a requested readout region after traveling through nearby or distant oceanic, continental, and other planet cells.

That distinction is necessary for analyses such as Supercontinent Breakup, especially when an important source such as a subduction zone sits kilometers offshore from the relevant margin or influences distant features through broader system coupling.

It is also necessary when a source on one margin of a large connected plate or supercontinent contributes to motion that meaningfully reaches distant interiors or opposite margins rather than remaining only a near-boundary effect.

---

## 2. Canonical Semantics

### 2.1 What The Service Returns

The canonical product is a **transmitted applied motion field**.

That means:

- the service begins from direct applied motion as its upstream source field;
- it evaluates how that motion is carried, attenuated, redirected, or otherwise modified through the geological medium; and
- it returns the motion that reaches the sampled cells or points after that transmission step.

Transmitted applied motion is still expressed as tangential surface velocity, not force and not integrated displacement.

### 2.2 Relationship To Legacy "Effective Motion"

The removed pre-split `KinematicFieldService` seam used the term **effective applied motion** for local response-shaped motion.

After the split:

- the direct service should own only direct source-imposed motion; and
- the transmitted service should absorb the useful part of the old effective-motion concept and extend it into a broader, cleaner through-medium model.

In other words, transmitted applied motion should include:

- local material response at the sampled place when the active transmitted-motion analysis level includes material response; and
- path-dependent transmission through intervening cells.

### 2.3 What Transmission Means

Transmission is a shared geologic interpretation of how imposed motion reaches a target through the surrounding medium.

That may include:

- topology-only spreading through neighboring-cell interfaces in the Level 1 baseline;
- rheology-weighted coupling differences across neighboring-cell interfaces in composition-aware levels;
- differential motion through weak, mobile, high-contrast, or otherwise low-retention interfaces;
- coherent neighboring-cell motion through similar strong lithosphere where the active level supports it;
- transmission across offshore oceanic cells before reaching a coastline;
- whole-plate or globe-spanning coupling in which forcing from one margin contributes to response on distant parts of the same connected plate system; and
- other reusable through-medium effects that still belong to a motion-field layer.

Transmission does **not** mean:

- susceptibility classification;
- corridor extraction;
- rift/collision/shear ranking; or
- tectonic event prediction.

Those remain analysis responsibilities.

### 2.4 Requested Readout Region Versus Propagation Domain

This service should distinguish between:

- the **requested readout region**, where the caller wants transmitted-motion answers returned; and
- the **propagation domain**, the larger set of cells and connections the solver may need in order to determine what reaches that readout.

In other words, a target-scoped request is a request-shaping convenience, not a claim that the selected target alone defines the full scientific subject of the transmission problem.

The propagation domain may need to include:

- offshore oceanic cells;
- neighboring external crust;
- distant cells on the same connected plate system; and
- broader planetary pathways when the chosen transmission model requires them.

### 2.5 Not Force

This service should continue to describe **applied motion**, not literal force.

Its result is a medium-affected velocity field that later analyses may interpret, but the service itself should remain motion-first and provenance-aware.

### 2.6 Units

The transmitted layer should standardize these author-facing units:

- transmitted motion vectors: `cm/yr`
- evaluation time or duration labels: `Ma` / `Myr`
- support width: `km`
- source-local and path-related angular distances: `radians`

If the implementation exposes attenuation or transmission weights, those should be explicitly documented as dimensionless diagnostics rather than silently conflated with velocity units.

---

## 3. Support Region And Planet-Cell Semantics

### 3.1 Physical Support Width

Target-scoped requests should expose an explicit physical `SupportWidthKm`.

That support width is required so the service can include the relevant near-target neighborhood when evaluating transmission, especially in cases where:

- a trench lies offshore from a continental margin;
- motion must cross oceanic cells before reaching the target feature; or
- neighboring external cells materially change what reaches the interior.

`SupportWidthKm` must stay author-facing and physical.

`SupportWidthKm` is an important request control, but it must not become:

- an architectural ceiling that prevents broader transmission evaluation when the geological question requires plate-scale or larger coupling; or
- an implicit claim that only near-target cells are scientifically relevant.

### 3.2 Not Limited To Feature-Owned Cells

Transmission should be allowed to travel through **all relevant planet cells** inside the support region, not only cells owned by the target feature.

That includes:

- offshore oceanic cells;
- neighboring crust outside the feature footprint;
- cells not covered by any `Feature`; and
- any other globally materialized planet cells needed by the transmission model.

This follows the repository's planet-material doctrine: every cell on the planet has material data even when no feature covers it.

For a supercontinent-scale target, this means the transmission model may need to use oceanic cells, distant continental cells, and other non-feature gaps as part of the pathway by which one-margin forcing influences the far side of the same connected plate.

### 3.3 Planet Data As The Medium

The transmitted service should prefer planet-wide material data as the source of geological-medium properties.

Feature-descendant material maps may still be useful as local annotations, but they are not sufficient as the canonical transmission substrate because they exclude non-feature cells that can lie between source and target.

---

## 4. Core Responsibilities

`TransmittedAppliedMotionService` should be the canonical owner for:

1. requesting or consuming direct applied motion as upstream input;
2. building the relevant support and propagation context in physical units and other model-appropriate terms;
3. reading the geological-medium properties for all needed cells;
4. evaluating how direct motion reaches sampled cells after traversing that support region or any broader propagation domain required by the chosen transmission model;
5. preserving source-aware provenance through the transmission step; and
6. returning transmitted motion samples and summaries for downstream analyses.

It should become the shared place for reusable through-medium motion logic.

---

## 5. Boundaries

### 5.1 What Belongs Here

This service should answer:

- "Given the direct source field, what transmitted motion reaches these samples?"
- "How do intervening materials and connected-system geometry change the motion that reaches the requested readout region?"
- "How much of an offshore or nearby-margin source meaningfully reaches the interior?"
- "Can a one-margin source materially influence the far side of this same connected plate, and if so how much?"
- "Which sources remain relevant after transmission?"

### 5.2 What Does Not Belong Here

This service should **not** answer:

- "Which cells are most susceptible to rifting, collision, or shear?"
- "Which belts should be grouped into tectonic corridors?"
- "Which break event is most likely next?"

Those remain the responsibility of `SupercontinentBreakupAnalysis` or another consumer analysis.

---

## 6. Public Sampling Model

### 6.1 Day-One Sampling Modes

The transmitted service should expose the same public sample domains as the direct service:

- `Point`
- `FeatureInterior`
- `FeatureBoundary`
- `FeatureHalo`
- `Planet`

This keeps the cutover understandable and lets the same consumer workflows choose whether they want direct or transmitted answers for the same sampled target domain.

The active Supercontinent Breakup path uses the planet-scoped entry point first. `TransmittedAppliedMotionService.SamplePlanet(...)` builds one all-cell transmitted field for the active resolution, material state, source inventory, support settings, transmitted-motion analysis level, and evaluation age. Downstream analysis code should derive cell, interface, cluster, internal-cluster-boundary, and corridor outputs directly from that global field instead of launching independent local transmission solves by default.

The planet-scoped execution path carries an explicit `TransmittedAppliedMotionAnalysisLevel`:

- `TopologyOnly = 1`: the Level 1 baseline. Motion spreads through neighboring-cell topology with a uniform material-neutral medium. The result answers how the source field spreads when connectivity is the only active medium structure. It should produce a connected, smooth topology-only baseline wherever medium is present. It still requires valid medium presence on both sides of a neighboring-cell interface, but it does not use material subtype, material traits, plate-coupling retention, or connected-craton coherence.
- `SimpleCompositionRetention = 2`: the default Level 2 composition-aware model. It keeps the same topology as Level 1, but coarse material subtype controls how strongly each neighboring-cell interface resists differential tangent motion.
- `RheologyWeightedRetention = 3`: the Level 3 continuous-property model. It keeps the Level 2 effective-coupling framing, but computes interface retention from normalized material-property signals.

`SimpleCompositionRetention` is the current compatibility default because the pre-level runtime already defaulted to a composition-aware solve. Callers that need the explicit baseline should request `TopologyOnly`.

`MaterialCompositionInfluence` remains the dimensionless sensitivity scale for composition-aware levels. Its range is `0.0x` to `8.0x`, stepped to `0.1x`, with `1.0x` preserving the standard geologically motivated heuristic. `TopologyOnly` resolves its effective influence to `0.0x` even if an older caller leaves a nonzero stored value on the execution profile. At `0.0x`, a composition-aware level collapses to the Level 1 uniform-medium baseline within numerical tolerance. Values above `1.0x` exaggerate material contrast for diagnosis and must be surfaced as sensitivity exaggeration, not calibrated physical constants.

The existing `ConsiderMaterialComposition` flag remains a compatibility shim. Setting it to `false` maps the profile to `TopologyOnly` with `0.0x` influence. Setting it to `true` maps the profile back to the default composition-aware level, `SimpleCompositionRetention`, with `1.0x` influence. New product-facing code should use the level and influence fields directly.

Level 2 composition changes effective neighboring-cell coupling, not only relative neighbor preference. Its interface-retention interpretation is:

```text
effective pairwise coupling =
    topological transfer weight
    * interface material retention

neighbor contribution =
    neighbor transmitted motion transported into the receiving cell tangent plane
    * effective pairwise coupling
```

The relaxation denominator must use the same effective pairwise coupling. Otherwise material retention changes the numerator but can still be partly normalized away, making strong and weak interfaces differ mostly by magnitude instead of by resistance to differential motion.

Neighbor motion must be compared and blended in the receiving cell's local tangential surface frame. Averaging raw 3D tangent vectors from adjacent cells and projecting only after the sum can create artificial cancellation on the sphere, so the relaxation step should tangent-transport or equivalently localize each neighboring vector before weighting it.

Coarse material rules should be easy to explain: similar strong continental material, especially craton-to-craton contacts, preserves transmitted motion more coherently; orogenic or mobile-belt subtypes damp coherent motion more strongly; strong material contrasts leak or scatter more motion than uniform interiors; and missing or unrecognized material classification falls back to the Level 1 neutral behavior rather than inventing false precision. Continuous properties such as hydration belong to Level 3, not the Level 2 subtype rule.

The first Level 2 retention defaults are geologically motivated heuristics, not calibrated physical constants:

- neutral topology-only interface retention: `1.00x`;
- craton-to-craton retention: `0.95x`;
- continental-to-continental retention: `0.82x`;
- oceanic-to-oceanic retention: `0.70x`;
- orogen-involved retention: `0.58x`;
- craton-to-non-craton contrast retention: `0.55x`;
- continental-to-oceanic contrast retention: `0.62x`; and
- diagnostic-sensitivity retention clamp: `0.05x` to `1.00x`.

The topological transfer weight remains the Level 1 neutral interface conductance, currently `0.25`, for Level 2. Composition affects pairwise coupling through the separate retention multiplier so high-retention interiors resist local direction and speed gradients, while low-retention interfaces allow differential motion.

Level 3 uses continuous `MaterialData` fields to refine the same differential-motion resistance question. It keeps the neutral Level 1 topological transfer weight, starts from the Level 2 subtype baseline, then applies normalized strength, lithosphere-thickness, thermal-state, hydration, stiffness, mobility, and interface-contrast factors. Strong, cold, thick, stiff, low-mobility paired rheology couples neighboring tangent motion closer to the topology-only ceiling than the coarse subtype baseline and must not be damped below that subtype baseline; weak, hot, hydrated, mobile paired rheology can reduce coupling below the subtype baseline; high interface contrast damps coupling further only when the paired rheology is below the surfaced neutral preservation reference. Connected craton domains then blend solved motion toward one best-fit spherical rigid-motion field after each relaxation iteration, and the stored direction field receives the same craton-domain coherence after zero-magnitude fallback directions are assigned. The blend defaults to `1.00x` at `1.0x` composition influence and `0.00x` at `0.0x` influence. Craton-to-non-orogenic continental contacts also keep a stable continental transition floor, initially `0.78x`, so stable continental material around a craton does not show an artificial directional cliff; craton-to-orogen and craton-to-oceanic contacts remain lower-coupling deformation candidates. The first Level 3 clamp is `0.20x` to `1.00x`. This clamp, the craton rigidity coherence blend, and the craton-stable continental transition floor are surfaced geologically motivated interpretation envelopes: rheology may weaken or preserve pairwise coupling, craton cells are treated as effectively non-deformable at standard Level 3 influence, and the solve cannot exceed topology-only coupling or turn non-craton interfaces into perfect walls. The clamp values are editable Supercontinent Breakup run assumptions and travel with the execution profile, propagation-domain cache identity, whole-planet summary, diagnostics, stale-result checks, and assumptions UI. Missing or flat continuous rheology fields fall back to the Level 2 subtype baseline and are reported as limited rheology support.

The shared runtime surface for this interface-retention interpretation is `TransmittedAppliedMotionMaterialRetentionHelper`. The propagation model uses it directly, and downstream analyses may ask the helper for the same Level 1, Level 2, or Level 3 material-retention result for a neighboring-cell interface without copying private transmitted-motion formulas. Supercontinent Breakup uses that shared result as a material-cohesion prior when deciding whether neighboring transmitted motions should remain in the same co-moving cluster; transmission still owns field propagation, while clustering owns the later interpretation of that field.

The older runtime composition model based on conductance scaling, plate-coupling retention, and connected-craton block coherence has been replaced for Levels 1 through 3. Craton coherence in Level 3 should emerge from subtype and continuous-rheology coupling, not from a rigid craton constraint. If an explicit plate solver returns later, it should be introduced as a separately named higher-level model with its own surfaced assumptions.

### 6.2 Sample Region Versus Transmission Support Region

The public sample domain, the internal transmission support region, and the broader propagation domain should remain separate ideas.

- The **sample region** is where the caller wants answers reported.
- The **support region** is the larger near-target neighborhood that the request explicitly asks the service to include.
- The **propagation domain** is the full set of cells and couplings the solver actually uses to determine what reaches those samples.

For example, a feature-interior request may still require:

- offshore oceanic cells in front of the margin;
- adjacent external crustal cells; and
- enough support width to evaluate meaningful attenuation or shielding.

And depending on the transmission model, it may also require:

- distant cells on the same connected plate system;
- remote sources whose effects are transmitted into the readout region; or
- broader planetary pathways that cannot be reduced to a purely local neighborhood without losing tectonic meaning.

### 6.3 Planet-Scoped Field

Planet-scale transmission is now part of the first Supercontinent Breakup implementation path.

For a planet-scoped field:

- the requested readout cells are all cells on the active dual grid;
- the propagation domain is all cells on that same grid;
- the direct seed field comes from the direct service's planet-scoped source inventory;
- local support width is not used by the planet-scoped field; and
- transmitted samples in the transmitted result are the dense planet field that breakup analysis interprets globally.

Arbitrary-region transmission fields remain future extension territory, but the service must no longer assume that a selected feature is required.

---

## 7. Result Model

Recommended runtime surface:

- `TransmittedAppliedMotionService`
- `AppliedMotionSharedContext`
- `AppliedMotionSamplingContext`
- `AppliedMotionTargetContext`
- `AppliedMotionSourceHandle`
- `TransmittedAppliedMotionContribution`
- `TransmittedAppliedMotionSample`
- `TransmittedAppliedMotionSourceSummary`
- `TransmittedAppliedMotionSummary`
- `TransmittedAppliedMotionResult`

Shared request/context/source-handle types with the direct service are acceptable, but transmitted result types should stay semantically explicit.

When a caller already has authoritative direct-layer orchestration state for the run, the transmitted service should be able to consume that shared state rather than reconstructing it. The preferred reusable inputs are:

- one caller-provided `AppliedMotionSharedContext`; and
- one caller-provided readout direct field for the same target and sampling context when the transmitted readout solve needs the same sampled cells.

If `AppliedMotionTargetContext` or similar names are retained for continuity, documentation and comments should make clear that this context identifies the requested readout region, not the full scientific subject or propagation domain.

### 7.1 Execution Profile And Payload Presence

The transmitted runtime should expose an explicit execution-profile contract that says which payloads a run was asked to materialize immediately.

That profile should distinguish at least:

- required readout samples and readout summary for the active deformation answer;
- optional compact whole-system or globe-subject summary payloads;
- optional globe-subject direct or transmitted sample surfaces; and
- optional per-source provenance or reach detail.

The active runtime is allowed to use different solve shapes behind those payloads.

- the default deformation answer may use one aggregate propagation solve for the sampled transmitted field;
- source-specific propagation solves should sit behind explicit provenance payloads such as transmitted reach summaries rather than defining every default run; and
- compact whole-system summaries should remain available even when dense globe-subject samples were not materialized for that execution profile.

In the active Supercontinent Breakup cutover, the planet-field execution profile should materialize:

- planet readout transmitted samples for all cells;
- planet readout transmitted summary;
- compact globe-subject transmitted summary metrics; and
- per-source transmitted summaries when provenance detail is enabled.

That execution profile should also preserve the transmitted-motion analysis level, composition influence, and active Level 3 rheology-retention assumptions when applicable. Downstream analysis and editor code should be able to report the actual mode used by the current transmitted result instead of inferring it from unrelated settings state.

Richer profiles may additionally request:

- readout-support samples for target-scoped feature diagnostics;
- globe-subject direct-field samples;
- globe-subject transmitted samples; and
- per-source transmitted reach summaries.

The result should also expose which optional payloads are actually present. Empty data and unrequested data are not the same thing:

- an empty materialized sample list means the payload was requested but resolved no non-zero usable samples; while
- an absent payload means the execution profile did not materialize that diagnostic for this run.

Contract truthfulness matters here. Downstream analysis and editor code must not have to infer payload ownership by creating scope-copy clones or by guessing from a null-versus-empty collection alone.

### 7.2 Singular Payload Ownership

`TransmittedAppliedMotionResult` should be the singular owner for transmitted payloads produced by one run.

That means:

- readout and optional globe-subject surfaces may coexist in the same result; but
- callers should not need extra copied result objects such as `CreateReadoutScopeView()` or `CreateGlobeSubjectScopeView()` just to understand scope.

If a lighter convenience surface is ever retained, it must be a non-owning view rather than a second payload owner.

Each sample should preserve:

- sampled domain;
- sampled point or cell;
- summed transmitted applied motion;
- stored transmitted magnitude in `cm/yr` and stored transmitted direction, with the solved direction field preserved separately from the compatibility vector when a reporting floor or true zero magnitude would otherwise make vector-only consumers directionless;
- per-source transmitted contribution entries;
- diagnostics explaining attenuation, support-region limits, or unavailable medium data when relevant; and
- enough provenance to connect transmitted motion back to direct sources.

---

## 8. Relationship To Direct Applied Motion

The architecture should be layered, not ambiguous:

1. `DirectAppliedMotionService`
   discovers sources, resolves trench-side geology, and evaluates role-aware source-imposed motion.

2. `TransmittedAppliedMotionService`
   uses that direct field plus the geological medium and connected-system context to determine what reaches the sampled readout region.

3. `SupercontinentBreakupAnalysis`
   interprets the transmitted field into supercontinent breakup readouts, internal cluster boundaries, corridors, and provenance.

This is the main architectural value of the split.

It lets the codebase say, clearly:

- what was imposed;
- what was transmitted; and
- what that implies for breakup-prone internal motion disagreement.

---

## 9. How Supercontinent Breakup Analysis Should Use It

`SupercontinentBreakupAnalysis` should use:

- `DirectAppliedMotionService` for force-context explanation, debugging, and source summaries; and
- `TransmittedAppliedMotionService` for the motion field that actually feeds breakup interpretation.

On the default Supercontinent Breakup path, that means the transmitted service should build one planet-scoped transmitted field from the direct service's planet-scoped source inventory and direct seed field. The analysis should then derive coherence, interface, cluster, internal-cluster-boundary, and corridor interpretation directly from that global field.

For planet-scoped runs, the requested readout field and propagation domain both cover the active dual grid. A planet-scoped propagation cache key should treat absent target and propagation feature IDs as valid "whole planet" identity fields, not as malformed input. Target-scoped calls may still merge already-known readout direct samples into propagation-domain assembly, ask the direct service to evaluate only the still-missing propagation cells, and reuse compatible cached propagation direct-field work when target, time, resolution, source set, and propagation-domain signature still match.

Target-scoped diagnostic paths may also build a compact readout-support field around a selected boundary so boundary-crossing touching interfaces can reuse nearby exterior transmitted samples. That support-field path is no longer the default Supercontinent Breakup architecture.

This especially improves the coastal/offshore subduction case.

Example:

- a subduction zone may lie kilometers offshore from the supercontinent coastline;
- the direct service still records that trench as a real source in the nearby support region together with resolved downgoing/overriding context; and
- the transmitted service evaluates how much of that motion reaches coastal and interior cells after crossing the intervening oceanic and continental materials.

The same conceptual layering should also support cases where the relevant response is not just coastal or near-interior. If the transmitted-motion model indicates that the same one-margin source contributes meaningfully to distant interiors or the opposite margin of the supercontinent, that transmitted contribution belongs here rather than being discarded as "too far" by a local-only assumption.

That is a much better input story for feature movement than collapsing all of that into one overloaded field pass.

---

## 10. Extension Guidance

### 10.1 Transmission Model

The service should be designed so the orchestration layer and the transmission model are not the same thing.

A clean extension seam is recommended, such as:

- a transmission-model interface;
- a solver/propagator interface; or
- another similarly explicit abstraction.

The service should own request assembly, provenance, and result packaging. The model/solver should own the actual through-medium math.

The propagation-domain support data that makes that solver practical should also have a reusable seam. At minimum, compatible runs should be able to reuse the domain cell list, domain index map, cell centres, material-availability flags, and neighbor transmission structure when the resolution, propagation footprint, transmitted-motion analysis level, level assumptions, and medium signature are unchanged.

Cache keys must stay level-aware. `TopologyOnly` support state ignores material-property variation once medium presence is known, but it must not accidentally reuse composition-aware retention state or vice versa. Composition-aware cache signatures must include the normalized influence step, the selected analysis level, and any material classifications or continuous properties that affect the active retention model. Level 3 cache identity must also include the rheology-retention clamp assumptions in propagation support data and propagated direct-field reuse so a changed interpretation envelope cannot masquerade as the same transmitted-field identity.

In the active runtime, that reuse seam should stay keyed by resolution plus physical support inputs, and support growth should prefer graph-distance expansion from the resolved boundary over repeated candidate-versus-boundary scans.

The default aggregate relaxation solve should run the full propagation-domain iteration budget across every eligible domain cell for each transmitted-motion level. The runtime should not use active-cell frontier updates, above-threshold wakeups, or early convergence stops that can truncate weak far-field motion before it reaches connected cells. Diagnostics should report the configured full budget, the estimated propagation-domain diameter, the iterations actually run, and the final maximum update in `cm/yr`; that final update is a residual readout, not a stopping threshold.

### 10.2 Conservative First Cut

The first implementation does not need to solve every possible geodynamic idea.

It should, however, truthfully provide a shared reusable answer to:

- motion crossing non-feature cells;
- motion reaching a target from nearby but non-overlapping sources; and
- motion being modified by the traversed material field rather than only by the sampled cell.

If the first implementation uses a narrower support-region approximation, that should be treated as a temporary model choice rather than a doctrinal constraint. The service is allowed to be substantially refactored or replaced if a cleaner plate-scale transmission model is needed.

### 10.3 Keep Susceptibility Out

If a new behavior answers:

- "What motion reaches this place?"

it likely belongs here.

If it answers:

- "What tectonic style or break tendency does that imply?"

it likely belongs in the consumer analysis instead.

---

## 11. Validation Expectations

When implementing or changing this service, minimum proof should include:

- a focused build for the touched runtime/editor assemblies;
- proof that transmission can use cells not owned by the target feature when they lie inside the support region;
- proof that nearby offshore or margin-adjacent subduction forcing can affect the transmitted field for a coastal target;
- proof that any temporary local or target-scoped implementation limit is documented as a model choice rather than the scientific limit of the phenomenon;
- proof that edit mode and play mode both behave correctly for expected workflows; and
- truthful documentation updates when the legacy cutover advances.

If the service falls back to a narrower path because required planet data is unavailable, that limitation should be explicit in diagnostics and docs.

---

## 12. Bottom Line

`TransmittedAppliedMotionService` should become the canonical shared answer to:

> "Given the direct imposed motion and the intervening geological medium, what motion actually reaches these sampled places?"

That gives the architecture the missing middle layer between:

- direct source-imposed motion; and
- breakup interpretation.

It is the layer that makes offshore-source, coastal-margin, and through-the-grid motion stories scientifically and architecturally understandable.

---

*Last aligned with repo docs: `2026-05-11` co-moving cluster retention-helper closeout.*
