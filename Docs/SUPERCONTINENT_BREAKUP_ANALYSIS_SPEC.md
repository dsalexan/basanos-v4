# Supercontinent Breakup Analysis Spec

> **Document status:** Draft v5 after the Supercontinent Breakup clustering reset. Current implementation builds a planet-wide transmitted motion field, derives per-cell and neighboring-cell interface diagnostics, renders transmitted-motion arrows, and optionally paints composition-delta fills.

> **Primary analysis units:** Planet cells and neighboring-cell interfaces.

## 1. Purpose

Supercontinent Breakup currently answers this scoped question:

> How does the current subduction-driven transmitted motion field vary across the whole planet, and where do neighboring-cell interfaces show meaningful relative motion?

The analysis is a field and interface diagnostic layer. It does not currently infer coherent moving domains or replacement partition identities. That reset is intentional so the next partitioning model can be designed from clearer requirements instead of extending the old first pass.

## 2. Current Output Contract

A successful run produces:

- one whole-planet direct seed field from active applied-motion sources;
- one whole-planet transmitted motion field for the selected material-assumption level;
- per-cell transmitted motion readouts in `cm/yr`;
- neighboring-cell interface relative-motion readouts in `cm/yr`;
- summary counts for analyzed cells, material coverage, transmitted samples, source inventory, and interface diagnostic thresholds;
- optional Level 1 versus active-level composition delta diagnostics; and
- visualization through transmitted-motion arrows plus optional composition-delta cell fill.

The current implementation no longer produces clusters, internal cluster boundaries, cluster fills, centroid arrows, cached cluster rederivation, or cluster-count composition comparisons.

## 3. Inputs And Controls

The editor window lives at `Tools > Features > Analyses > Supercontinent Breakup Analysis`.

Primary controls:

- `Source Summaries`: opt-in provenance summaries. This can require additional whole-planet transmitted solves and is off by default for interactive cost control.
- `Transmitted-Motion Level`: Level 1 topology-only, Level 2 simple composition retention, or Level 3 rheology-weighted retention.
- `Composition Influence In Transmission (x)`: dimensionless sensitivity multiplier for Level 2 and Level 3 transmission. Level 1 treats the effective value as `0.0x`.
- `Level 3 Retention Min (x)` and `Level 3 Retention Max (x)`: rheology-weighted coupling clamp for Level 3 transmission.
- `Minimum Interface Relative Motion (cm/yr)`: surfaced threshold below which neighboring-cell interface relative motion is classified as weak.
- `Composition Delta Diagnostic`: optional comparison against a Level 1 topology-only transmitted baseline.
- `Direction Change Threshold (degrees)`: direction-change threshold for the composition delta diagnostic.
- `Delta Fill Minimum (cm/yr)`: vector-delta threshold for optional composition delta fills.
- Subduction source convergence overrides in `cm/yr`, local to the analysis run.

## 4. Transmitted Motion Field

The analysis builds the transmitted field once for the active resolution, material state, source inventory, support settings, evaluation age, and subduction-source overrides.

Direction and motion vectors are tangential surface quantities. Any comparison between neighboring cells must use tangent-frame-safe helpers such as `Rotation.TransportTangentVector`, `Rotation.ProjectOntoTangent`, and `Rotation.TangentAngleDegrees`, with the neighboring-cell interface midpoint tangent plane as the default comparison frame.

Transmission levels:

- Level 1 uses a uniform material-neutral neighboring-cell interface medium.
- Level 2 applies coarse composition retention across neighboring-cell interfaces.
- Level 3 applies continuous rheology-weighted retention, including the surfaced retention clamp and connected-craton rigidity coherence behavior already documented in the assumptions panel.

## 5. Neighboring-Cell Interface Diagnostics

Neighboring-cell interface readouts are derived directly from the transmitted field. Each interface diagnostic owns its relative vector in the interface midpoint tangent plane.

The minimum meaningful interface relative motion is a geologically motivated heuristic in `cm/yr`. Interfaces below that threshold are treated as weak even when a small numerical relative vector exists. Interfaces at or above the threshold may be reported through separating, converging, and shearing components where the readout model supports them.

These diagnostics are not a partition identity rule. They are evidence for inspection and for future modeling work.

## 6. Composition Delta Diagnostic

When enabled, the composition delta diagnostic runs one extra Level 1 topology-only transmitted solve with the same source state and compares it to the active transmitted-motion level.

It reports:

- compared cell count;
- mean vector delta in `cm/yr`;
- peak vector delta in `cm/yr`;
- direction-comparable cell count;
- cells whose direction changes by more than the surfaced degree threshold; and
- cells eligible for optional composition delta fill based on the surfaced `cm/yr` vector-delta threshold.

Magnitude remains part of the transmitted field comparison because the compared vectors are physical `cm/yr` tangent motions. There is no separate magnitude-admission rule in the current Supercontinent Breakup analysis because no partitioning pass is active.

## 7. Visualization

The analysis-owned visualization consists of:

- transmitted-motion arrow glyphs; and
- optional composition-delta cell fill when the diagnostic is available.

Arrow direction follows the stored tangential transmitted-motion direction. Arrow color encodes local motion angle. Arrow length is either normalized for readability or scaled to a surfaced reference speed in `cm/yr`. Zero-magnitude arrows are display-only and only draw in normalized mode when a stored direction is available.

Composition-delta fill paints cells whose active-level transmitted vector differs from the Level 1 topology-only baseline by at least the surfaced `Delta Fill Minimum (cm/yr)` threshold.

## 8. Assumptions And Provenance

Surfaced scientific constants and assumptions should remain visible in the editor assumptions panel and in this spec when they materially affect interpretation.

Current surfaced constants include:

- composition influence range: `0.0x` to `8.0x`, with `1.0x` as the standard heuristic;
- minimum interface relative motion in `cm/yr`;
- composition delta direction threshold in `degrees`;
- composition delta fill minimum in `cm/yr`;
- Level 1 neutral conductance and retention;
- Level 2 subtype-retention values and clamp;
- Level 3 rheology weights, retention clamp, craton rigidity coherence, and craton to stable-continental transition retention;
- arrow reference speed in `cm/yr`; and
- arrow coverage percentage as a display/readability control.

Composition-aware transmission is a geologically motivated heuristic, not literature-calibrated physics. Source geometry is not advected or resampled across ages in this cut.

## 9. Manual Validation

Build checks:

- `dotnet build Basanos.Runtime.csproj --no-restore`
- `dotnet build Basanos.Editor.csproj --no-restore`
- focused searches under Supercontinent Breakup runtime/editor paths for removed partitioning terms.

Unity edit mode checks:

- Open `Tools > Features > Analyses > Supercontinent Breakup Analysis`.
- Confirm no removed partitioning controls or overlay controls appear.
- Run the analysis and confirm transmitted-motion arrows render, per-cell and neighboring-cell interface summaries populate, and Console has no errors.
- Enable composition delta diagnostic and confirm delta fills render when available.

Unity play mode checks:

- Repeat the same run and visualization checks in play mode.
- Confirm clearing or closing the window removes transmitted arrows and composition delta fills without looking for removed partitioning objects or surface state.