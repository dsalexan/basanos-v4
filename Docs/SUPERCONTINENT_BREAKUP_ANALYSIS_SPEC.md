# Supercontinent Breakup Analysis Spec

> **Document status:** Draft v21 after the source-resolved contribution and deformation-potential naming compatibility slice. The former local interface-relative-motion "deformation candidate" workflow is retired. The analysis now targets deformation potential: an evidence-based interface interpretation driven by co-moving clusters, source-resolved transmitted motion, rheology, material context, and optional inspection visualization.

> **Primary analysis units:** Planet cells, neighboring-cell interfaces, and co-moving clusters.

## 1. Purpose

Supercontinent Breakup answers this scoped question:

> How does the current source-driven transmitted motion field organize co-moving domains, and where do neighboring-cell interfaces show likely deformation potential for opening, closing, or shearing?

The analysis is a diagnostic and interpretation layer, not a forward tectonic simulation. It does not advect cells, mutate feature geometry, create plate-boundary data, or persist deformation as simulation state.

The previous deformation-candidate process classified local neighboring-cell relative motion from the combined transmitted field, then applied optional geological susceptibility weighting. That process is no longer the product contract because it cannot represent Apple Pie VA-style breakup reasoning where sparse subduction sources pull on large continental masses, inherited weak zones localize deformation, and important rift potential may appear before local neighboring-cell motion has separated into a strong relative signal.

The replacement deformation-potential model is interface-first. It uses clusters as moving material domains, source-resolved transmitted motion as the driver evidence, and rheology/material context as localization evidence. Optional cell fill remains an inspection aggregation only: a filled cell means an adjacent interface has deformation potential.

## 2. Current Output Contract

A successful run can produce:

- one whole-planet direct seed field from active applied-motion sources;
- one whole-planet combined transmitted motion field for the selected material-assumption level;
- source-resolved transmitted contribution fields when deformation potential is enabled;
- per-cell transmitted motion readouts in `cm/yr`;
- optional co-moving cluster memberships, cluster summaries, direction-availability diagnostics, and internal cluster boundary diagnostics;
- optional deformation-potential readouts on neighboring-cell interfaces, with opening, closing, shearing, mixed, or none as the top-level class;
- optional material-context interpretation tags for deformation-potential readouts;
- optional adjacent-cell aggregation of nearby interface potential for cell fill visualization;
- summary counts for analyzed cells, material coverage, transmitted samples, source inventory, cluster settings, and deformation-potential evidence gates;
- optional Level 1 versus active-level composition delta diagnostics; and
- visualization through transmitted-motion arrows, optional composition-delta cell fill, optional deformation-potential border bands using all available bands, optional deformation-potential cell fill, optional co-moving cluster fill, optional internal cluster boundary border bands, optional numeric cluster labels, and optional black metric-specific cluster direction arrows.

Cluster fills and internal cluster boundary border bands identify final co-moving cluster membership and interfaces between different final clusters only. They do not encode deformation intensity. Deformation-potential border bands are the primary interface interpretation surface when enabled.

## 3. Inputs And Controls

The editor window lives at `Tools > Features > Analyses > Supercontinent Breakup Analysis`.

Primary controls:

- `Source Summaries`: opt-in provenance summaries. This can require additional whole-planet transmitted solves and is off by default for interactive cost control. Deformation potential does not depend on this checkbox.
- `Transmitted-Motion Level`: Level 1 topology-only, Level 2 simple composition retention, or Level 3 rheology-weighted retention.
- `Composition Influence In Transmission (x)`: dimensionless sensitivity multiplier for Level 2 and Level 3 transmission. Level 1 treats the effective value as `0.0x`.
- `Level 3 Retention Min (x)` and `Level 3 Retention Max (x)`: rheology-weighted coupling clamp for Level 3 transmission.
- `Composition Delta Diagnostic`: optional comparison against a Level 1 topology-only transmitted baseline.
- `Direction Change Threshold (degrees)`: direction-change threshold for the composition delta diagnostic.
- `Delta Fill Minimum (cm/yr)`: vector-delta threshold for optional composition delta fills.
- `Derive Co-Moving Clusters`: pre-run checkbox. Deformation potential requires co-moving clusters. If deformation potential is enabled while cluster derivation is disabled, the run must warn and skip deformation-potential scoring rather than falling back to local relative-motion candidates.
- `Cluster Metric`: pre-clustering selector. `Fitted-Pole Direction Residual` keeps the Euler-pole residual behavior; `Spherical Flow Coherence` clusters smooth direction-field patches on the sphere.
- `Apply Rigid Domain Preclustering`: optional checkbox. When enabled, each connected craton / rigid-domain footprint discovered from material data is seeded as one indivisible co-moving cluster candidate before direction clustering.
- `Use Rheology-Aware Interface Cost`: optional checkbox. When enabled, candidate cluster joins across neighboring-cell interfaces include a Level 3 rheology-aware cost in addition to the selected direction metric.
- `Maximum Cluster Direction Residual (degrees)`: fitted-pole metric tolerance.
- `Spherical Flow Coherence Tolerance (degrees)`: flow-coherence metric tolerance.
- `Derive Deformation Potential`: optional per-run checkbox. When enabled, the analysis computes source-resolved transmitted contribution fields automatically, derives cluster/source/rheology evidence on neighboring-cell interfaces, and scores deformation potential.
- `Include Inter-Cluster Potential`: optional checkbox, on by default. Allows scoring on interfaces whose two sides belong to different final clusters.
- `Include Intra-Cluster Potential`: optional checkbox, on by default. Allows scoring on interfaces inside one final cluster, but with stricter evidence requirements.
- `Use One-Ring Evidence Smoothing`: optional checkbox, on by default. Smooths class-specific evidence scores from adjacent interfaces sharing either cell; it does not smooth final class labels.
- `Minimum Cluster-Relative Motion (cm/yr)`: editable physical gate for inter-cluster cluster-motion evidence.
- `Minimum Source Contribution Speed (cm/yr)`: editable physical gate for source-resolved contribution evidence.
- `Minimum Source Divergence Angle (degrees)`: editable physical gate for source-opposition and source-divergence evidence.
- `Minimum Residual Tension (cm/yr)`: editable physical gate for intra-cluster residual evidence.
- `Minimum Visible Potential Score`: visualization-only dimensionless threshold for deformation-potential border bands and optional cell fill.
- `Show Opening Potential`, `Show Closing Potential`, `Show Shearing Potential`, and `Show Mixed Potential`: visualization-only class filters.
- `Deformation Potential Border Bands`: optional neighboring-cell interface surface layer. When visible, the layer uses all available border-band lanes because deformation potential is the primary interface interpretation surface.
- `Deformation Potential Cell Fill`: optional cell fill surface layer aggregated from adjacent interface potential.
- `Cluster Fills`: optional cell fill overlay where categorical color identifies final co-moving cluster membership only.
- `Internal Cluster Boundary Border Bands`: optional border band overlay on neighboring-cell interfaces whose final cluster memberships differ.
- `Cluster Number Labels`: optional text labels where the displayed number is the final cluster id.
- `Cluster Direction Arrows`: optional black arrows at representative cluster positions. Direction is metric-specific; length is fixed for readability and does not encode magnitude.
- Subduction source convergence overrides in `cm/yr`, local to the analysis run.

Removed controls:

- `Derive Deformation Candidates`
- `Weak Tendency Threshold (cm/yr)`
- `Use Geological Susceptibility Weighting`
- `Rheology Susceptibility Influence (x)`
- `Material Contrast Influence (x)`
- `Weak-Zone Influence (x)`
- `Cluster-Separation Influence (x)`
- `Minimum Candidate Score`
- deformation-candidate marker and class-filter naming

## 4. Transmitted Motion Field

The analysis builds the combined transmitted field for the active resolution, material state, source inventory, support settings, evaluation age, and subduction-source overrides.

When `Derive Deformation Potential` is enabled, the analysis also computes source-resolved transmitted contribution fields automatically. `Source Summaries` is not required. The first implementation may compute these by source-by-source transmitted solves behind the existing service boundary. The contribution fields are transient analysis data and are not project persistence formats.

Current implementation note: source-resolved fields are built as transient one-source whole-planet transmitted solves after a usable co-moving cluster result exists. Runs with deformation potential enabled but co-moving clusters disabled or unavailable skip scoring and do not perform source-resolved solves. Each source-resolved sample reuses the same stored direction-plus-magnitude tangent-vector contract as the combined transmitted readout, so source competition does not depend on a raw vector storage detail that may differ from the authoritative readout direction.

All supported active applied-motion source types can contribute to source competition evidence. Subduction sources additionally provide the source type needed for later oceanic consumption / extension-balance evidence. Unsupported source types should be reported diagnostically rather than silently treated as deformation drivers.

Direction and motion vectors are tangential surface quantities. Any comparison between neighboring cells, source contributions, cluster-predicted motions, or residual vectors must use tangent-frame-safe helpers such as `Rotation.TransportTangentVector`, `Rotation.ProjectOntoTangent`, and `Rotation.TangentAngleDegrees`, with the neighboring-cell interface midpoint tangent plane as the default comparison frame.

## 5. Co-Moving Cluster Derivation

Cluster derivation remains the domain-interpretation layer that groups readout cells into contiguous co-moving domains. Deformation potential uses those clusters as first-class input.

Cluster derivation is controlled before a full run:

- Disabled `Derive Co-Moving Clusters` builds the direct seed field, combined transmitted field, per-cell readouts, and any non-cluster diagnostics, then returns a cluster result whose status says derivation was skipped. Deformation potential must also be skipped with a warning because clusters are required.
- Enabled `Derive Co-Moving Clusters` runs the same field path and then derives clusters during the analysis run.
- `Derive Clusters From Cached Field` reuses the current combined transmitted field with the selected metric and tolerance without rerunning transmission when field-affecting settings are not stale.

Cluster metric options:

- `Fitted-Pole Direction Residual` fits each cluster to a spherical angular-velocity / Euler-pole direction model.
- `Spherical Flow Coherence` clusters smooth direction-field patches on the sphere using candidate-path accumulated direction-field change and cluster RMS accumulated direction-field change.

For deformation-potential scoring, each final cluster needs a representative cluster motion model:

- fitted-pole clusters predict motion at an interface midpoint from the fitted angular-velocity model;
- Spherical Flow Coherence clusters use a representative transported flow direction and representative speed, or an equivalent local smoothed cluster field when implemented;
- predicted cluster-side motions must be evaluated in the interface midpoint tangent plane.

Current implementation note: fitted-pole clusters store pole direction but not a calibrated angular speed, so the first scoring pass uses `normalize(Omega x midpoint)` with the cluster mean transmitted speed. Spherical Flow Coherence clusters transport representative cluster motion or representative direction plus mean speed into the interface midpoint tangent plane.

Clusters are still not persisted as replacement plate identities. They are transient material-domain interpretations for the current analysis run.

## 6. Deformation Potential

Deformation potential replaces deformation candidates. It is an evidence-based interface interpretation, not a local relative-motion diagnostic and not a future deformation guarantee.

For every neighboring-cell interface with enough topology, material, cluster, and motion data, the analysis may store:

- first cell index;
- second cell index;
- interface midpoint direction;
- interface length estimate in `km`;
- final cluster id on each side when available;
- whether the interface is inter-cluster or intra-cluster;
- class-specific opening, closing, and shearing evidence scores, dimensionless `0..1`;
- class-specific smoothed scores when one-ring smoothing is enabled;
- final deformation-potential class: `None`, `Opening`, `Closing`, `Shearing`, or `Mixed`;
- final deformation-potential score, dimensionless `0..1` and broadly comparable across classes;
- strongest evidence channel;
- passed and failed evidence gates;
- source ids / source types involved where available;
- material-context interpretation tag;
- rheology/material localization evidence;
- craton-interior suppression state; and
- diagnostic status text suitable for a per-interface explanation.

The top-level class vocabulary is retained because it is scientifically legible:

- `Opening`: rift / extension potential, including continental rift potential, oceanic extension potential, or margin opening depending on material context.
- `Closing`: collision / shortening / subduction / accretion potential depending on material and source context.
- `Shearing`: transform-like or strike-slip potential, including oblique accommodation.
- `Mixed`: two or more class scores pass their gates and are near-tied.
- `None`: no class passes the physical gates under current settings.

Material-context interpretation tags are separate from top-level class. Examples include:

- `Continental Rift Potential`
- `Oceanic Extension Potential`
- `Continental-Oceanic Margin Opening`
- `Collision / Shortening Potential`
- `Subduction / Accretion Potential`
- `Oceanic Convergence / Subduction Potential`
- `Transform / Shear Zone Potential`
- `Oblique Rift Potential`
- `Craton-Interior Suppressed Opening`
- `Unknown Material Context`

## 7. Evidence Model

Deformation potential uses gated evidence channels with an explainable final score. It must not be a loose additive weighting pass over old local interface motion.

Phase 1 evidence channels:

- **Cluster-relative evidence:** compares representative cluster-side motions across an interface in the interface midpoint tangent plane. This can drive inter-cluster opening, closing, or shearing potential.
- **Source-competition evidence:** compares source-resolved contribution vectors around the interface. Divergent, convergent, or shear-like source conflicts can drive deformation potential even when the combined transmitted field is locally muted.
- **Cluster residual evidence:** compares local source-resolved or combined motion against the representative cluster motion model. This is required for intra-cluster potential unless source competition already provides the driver.
- **Rheology / material localization:** weak lithosphere, low retention, material contrast, and represented orogenic / mobile-belt style material lower the evidence needed to localize deformation. Strong craton interiors raise the evidence needed, especially for opening.
- **Material context:** classifies interpretation as continental, oceanic, continent-ocean, craton interior, craton margin, or unknown.
- **One-ring continuity support:** smooths class-specific evidence scores across adjacent interfaces sharing either cell when enabled. It is a noise suppressor and stabilizer, not an absolute gate.

Inter-cluster interfaces can score from strong cluster-relative evidence or source-competition evidence. Intra-cluster interfaces require source competition or cluster residual evidence. Rheology and material context localize, amplify, or suppress deformation potential, but do not create it without a driving signal.

Phase 1 first-pass heuristic defaults:

- `Minimum Cluster-Relative Motion`: `0.5 cm/yr`
- `Minimum Source Contribution Speed`: `0.5 cm/yr`
- `Minimum Source Divergence Angle`: `25 degrees`
- `Minimum Residual Tension`: `0.5 cm/yr`
- `Intra-Cluster Evidence Multiplier`: `0.75x` score treatment or equivalent stricter gate
- `Craton Interior Suppression`: strong suppression; first implementation target is `0.5x` score multiplier plus higher opening threshold
- `Weak-Zone Threshold Relief`: weak/orogenic material can lower driving gates by `25%`
- `Material Contrast Boost`: `1.25x`
- `One-Ring Smoothing Influence`: `0.35x`
- `Mixed Class Near-Tie Ratio`: `0.75`
- `Minimum Visible Potential Score`: `0.10`

These numbers are geologically motivated heuristics, not literature-calibrated physics. The editable gates must be surfaced as controls. The derived multipliers may be surfaced as read-only assumptions unless tuning proves necessary.

Deferred evidence:

- oceanic consumption / extension balance from subduction area demand;
- coherent-zone length boost in `km`;
- possible triple-junction / branching rift annotations;
- recommended deformation-potential preset and richer cluster-quality warnings.

## 8. Composition Delta Diagnostic

Composition delta remains an optional comparison against a Level 1 topology-only transmitted baseline. It answers:

> How much did the selected material-assumption level change the transmitted motion field?

Composition delta is separate from deformation potential. It can help explain why a material-aware transmitted field differs from the topology-only field, but it is not itself a deformation-potential score.

## 9. Visualization

The visualization contract includes:

- transmitted-motion arrows;
- optional composition-delta cell fill;
- optional deformation-potential border bands;
- optional deformation-potential cell fill;
- optional cluster fill;
- optional internal cluster boundary border bands;
- optional cluster number labels; and
- optional cluster direction arrows.

Deformation-potential border bands paint neighboring-cell interfaces whose score is at or above `Minimum Visible Potential Score` and whose class filter is enabled. Blue marks opening potential, red marks closing potential, yellow marks shearing potential, and purple marks mixed potential. Intensity encodes the dimensionless final potential score, not `cm/yr`.

Because deformation potential replaces deformation candidates as the primary interface interpretation, the deformation-potential layer should use all available border-band lanes when visible. It should not be limited to a center stripe reserved for secondary overlays.

Deformation-potential cell fill is an optional aggregation of nearby interface potential. A filled cell means one adjacent neighboring-cell interface has deformation potential; it does not mean deformation is centered inside the cell. When deformation-potential cell fill is enabled together with cluster fills, the deformation inspection fill temporarily replaces cluster color only at potential-adjacent cells where the user explicitly requested that mode.

Cluster fills paint final co-moving cluster membership with stable categorical colors. The colors do not encode speed, area, material composition, cohesion, or deformation intensity.

Internal cluster boundary border bands paint the neighboring-cell interfaces where final cluster memberships differ. They mark cluster context only and do not imply deformation unless deformation-potential border bands are also visible on that interface.

Supercontinent Breakup shared-surface paint is provider-backed analysis overlay state. The analysis-owned surface state caches cluster fills, composition-delta fills, deformation-potential cell fills, deformation-potential border bands, and internal cluster boundary border bands; the runtime grid color overlay provider adapts that state into the shared planet surface while leaving the user's authored base cell fill selected underneath.

The shared surface path owns 3D sphere and `Mollweide` layering. The surface order is authored base cell fill first, active Supercontinent Breakup analysis overlay second, and selection overlay priority last so selected cells remain readable above cluster fill or deformation-potential paint. In `Mollweide`, projected overlay depth follows the viewer-facing negative-`Z` convention and must not rely on camera-relative offsets.

Runs with `Derive Co-Moving Clusters` disabled, deformation potential disabled, hidden visualization, clear-run actions, closed windows, resolution changes, cached-cluster replacement runs, and play-mode exit must clear analysis-owned surfaces and annotation glyphs before refreshing so stale cluster fills, internal cluster boundary border bands, deformation-potential border bands, deformation-potential cell fill, cluster number labels, or cluster direction arrows cannot survive their owning run.

## 10. Assumptions And Provenance

Surfaced scientific constants and assumptions should remain visible in the editor assumptions panel and in this spec when they materially affect interpretation.

Current surfaced constants include:

- composition influence range: `0.0x` to `8.0x`, with `1.0x` as the standard heuristic;
- deformation-potential derivation checkbox;
- inter-cluster potential checkbox;
- intra-cluster potential checkbox;
- one-ring evidence smoothing checkbox;
- minimum cluster-relative motion in `cm/yr`;
- minimum source contribution speed in `cm/yr`;
- minimum source divergence angle in `degrees`;
- minimum residual tension in `cm/yr`;
- minimum visible potential score, dimensionless `0..1`;
- intra-cluster stricter evidence rule;
- craton interior suppression;
- weak-zone threshold relief;
- material contrast boost;
- one-ring smoothing influence;
- mixed class near-tie ratio;
- source-resolved motion requirement and additional solve cost;
- deformation-potential summary counts and mean/peak score by class;
- composition delta direction threshold in `degrees`;
- composition delta fill minimum in `cm/yr`;
- cluster metric selector;
- rigid-domain preclustering checkbox and seed diagnostics;
- rheology-aware interface cost checkbox and cost diagnostics;
- maximum cluster direction residual in `degrees`;
- Spherical Flow Coherence tolerance in `degrees`;
- cluster direction-availability and metric diagnostics;
- cluster number label size as a display/readability constant;
- cluster direction arrow length as a display/readability constant;
- average cell area reference in `km2`;
- Level 1 neutral conductance and retention;
- Level 2 subtype-retention values and clamp;
- Level 3 rheology weights, retention clamp, craton rigidity coherence, and craton to stable-continental transition retention;
- arrow reference speed in `cm/yr`; and
- arrow coverage percentage as a display/readability control.

Composition-aware transmission, deformation-potential scoring, and Phase 1 rheology/material localization are geologically motivated heuristics, not literature-calibrated physics. Source geometry is not advected or resampled across ages in this cut.

## 11. Manual Validation

This repository does not have a project-owned automated test harness for this workflow. Closeout should use build checks, focused proof searches, and concrete manual Unity checks in edit mode and play mode instead of claiming automated scene validation.

Build checks:

- `dotnet build Basanos.Runtime.csproj --no-restore`
- `dotnet build Basanos.Editor.csproj --no-restore`
- focused searches under Supercontinent Breakup runtime/editor paths for retired deformation-candidate naming, weak tendency threshold controls, susceptibility weighting controls, candidate score summaries, and local relative-motion-only classification.
- focused searches under Supercontinent Breakup runtime/editor paths for deformation-potential naming, source-resolved contribution fields, cluster motion model use, source competition, residual tension, inter-cluster / intra-cluster toggles, one-ring smoothing, all-band border-band visualization, and surfaced assumptions.
- focused searches involving `Rotation.TransportTangentVector`, `Rotation.ProjectOntoTangent`, and `Rotation.TangentAngleDegrees` to confirm source, cluster, residual, and interface comparisons happen in named tangent frames.
- focused searches for `CellColorMode.SupercontinentBreakup` and Supercontinent Breakup imports under shared coloring paths to confirm the removed analysis color mode and old direct shared-coloring coupling have not returned.
- focused searches in durable docs to confirm shared-surface analysis paint is described as runtime grid color overlay provider state, not as a dedicated authored/selectable analysis `CellColorMode`.

Unity edit mode checks:

- Open `Tools > Features > Analyses > Supercontinent Breakup Analysis`.
- Confirm the old `Deformation Candidates`, `Weak Tendency Threshold`, and `Use Geological Susceptibility Weighting` controls are gone.
- Confirm the `Deformation Potential` run section exposes `Derive Deformation Potential`, `Include Inter-Cluster Potential`, `Include Intra-Cluster Potential`, and `Use One-Ring Evidence Smoothing` with tooltips explaining physical meaning and limitations.
- Confirm advanced gates expose `Minimum Cluster-Relative Motion (cm/yr)`, `Minimum Source Contribution Speed (cm/yr)`, `Minimum Source Divergence Angle (degrees)`, `Minimum Residual Tension (cm/yr)`, and `Minimum Visible Potential Score`.
- Disable `Derive Co-Moving Clusters`, enable `Derive Deformation Potential`, run Planet Analysis, and confirm deformation-potential scoring is skipped with a clear warning rather than falling back to local relative-motion candidates.
- Enable clusters and deformation potential, run Planet Analysis, and confirm source-resolved contribution fields are computed automatically even when `Source Summaries` is disabled.
- Confirm summaries report inter-cluster and intra-cluster potential counts, opening / closing / shearing / mixed counts, mean/peak final score, dominant evidence channels, and skipped/unsupported source diagnostics where applicable.
- Confirm intra-cluster potential does not appear from weak rheology alone when source competition and residual evidence are absent.
- Confirm craton interiors are suppressed relative to weak or high-contrast craton margins under similar driving evidence.
- Confirm top-level class remains opening, closing, shearing, mixed, or none, while material-context interpretation tags distinguish continental rift, oceanic extension, collision, subduction/accretion, and shear-zone meanings.
- Toggle `Include Inter-Cluster Potential` and confirm only inter-cluster deformation-potential readouts are affected.
- Toggle `Include Intra-Cluster Potential` and confirm only intra-cluster deformation-potential readouts are affected.
- Toggle `Use One-Ring Evidence Smoothing` and confirm class-specific scores can change without label smoothing artifacts.
- Toggle deformation-potential border bands and confirm visible deformation potential uses all available border-band lanes.
- Toggle deformation-potential cell fill and confirm it is explained as nearby interface potential rather than cell-centre deformation.
- Change `Minimum Visible Potential Score` and confirm marker intensity still reflects final potential score while physical gate readouts remain unchanged until rerun where applicable.
- Toggle `Show Opening Potential`, `Show Closing Potential`, `Show Shearing Potential`, and `Show Mixed Potential` independently and confirm each class can be filtered without changing the underlying run summary.
- Toggle cluster fills and internal cluster boundary border bands and confirm those layers keep cluster-only meaning.
- Switch between the 3D sphere and `Mollweide` and confirm cluster fills, internal cluster boundary border bands, deformation-potential border bands, deformation-potential cell fill, cluster number labels, and cluster direction arrows remain visible and correctly layered. In `Mollweide`, confirm projected overlay depth follows the negative-`Z` viewer-facing convention.
- Open Planet Settings while the Supercontinent Breakup analysis overlay is active and confirm the legend shows the authored base cell fill legend plus the active analysis overlay legend, without changing the selected `CellColorMode`.
- Select cells while cluster fill, deformation-potential cell fill, and border bands are visible; confirm selection overlay priority remains readable above the active analysis overlay.
- Change resolution with the active analysis overlay visible and confirm topology-addressed cluster fills, deformation-potential cell fills, and border bands clear instead of being reapplied to the new grid.
- Confirm transmitted-motion arrows render, per-cell summaries populate, deformation-potential summaries populate, and Console has no errors.
- Confirm no deformation-potential readout is labelled as a prediction, plate-boundary creation, or simulation step.
- Clear the run and close the window, then confirm analysis-owned arrows, fills, border bands, and labels are removed.

Unity play mode checks:

- Repeat the edit-mode run and visualization checks in play mode.
- Repeat the disabled-clusters / enabled-deformation-potential warning check in play mode.
- Repeat inter-cluster and intra-cluster toggle checks in play mode.
- Repeat source-resolved automatic solve checks in play mode.
- Repeat one-ring smoothing on/off checks in play mode.
- Repeat the Planet Settings legend, selection overlay priority, 3D sphere, `Mollweide`, and resolution-change overlay-clearing checks in play mode.
- Confirm exiting play mode does not leave cluster surface layers or deformation-potential surface layers active in edit mode.
