# Analysis System Specification

> **Document status:** Current as of `2026-04-17`
> **Scope:** Doctrine and implementation standard for all new analyses in Basanos v4
> **Applies to:** Runtime analysis contracts, editor analysis windows, scene visualization, validation, and future analysis-specific specs/plans

---

## Table of Contents

1. [Purpose](#1-purpose)
2. [Definition Of An Analysis](#2-definition-of-an-analysis)
3. [Non-Negotiable Doctrine](#3-non-negotiable-doctrine)
4. [Canonical Architecture](#4-canonical-architecture)
5. [Runtime And Editor Responsibility Split](#5-runtime-and-editor-responsibility-split)
6. [Targets And Inputs](#6-targets-and-inputs)
7. [Window And Presentation Rules](#7-window-and-presentation-rules)
8. [Settings, Defaults, And Scientific Controls](#8-settings-defaults-and-scientific-controls)
9. [State, Persistence, And Invalid Targets](#9-state-persistence-and-invalid-targets)
10. [Visualization Rules](#10-visualization-rules)
11. [Edit Mode And Play Mode Parity](#11-edit-mode-and-play-mode-parity)
12. [Canonical File Layout](#12-canonical-file-layout)
13. [Standard Delivery Process For A New Analysis](#13-standard-delivery-process-for-a-new-analysis)
14. [Required Validation](#14-required-validation)
15. [Required Documentation Updates](#15-required-documentation-updates)
16. [Rejection Criteria](#16-rejection-criteria)
17. [Exceptions And Pattern Evolution](#17-exceptions-and-pattern-evolution)
18. [Required Checklist For New Analyses](#18-required-checklist-for-new-analyses)

---

## 1. Purpose

This document defines the repository standard for how new analyses must be designed, implemented, visualized, validated, and documented in Basanos v4.

In this repository, an analysis is not just a computation. It is a user-facing workflow that:

- takes in planetary, grid, feature, or interaction-derived state;
- performs meaningful work on that state;
- produces structured results;
- explains those results in-window; and
- visualizes those results properly when the output is spatial.

The goal of this spec is to make future analyses feel canonical instead of improvised. A new analysis should not invent its own lifecycle, state rules, visualization ownership, or validation bar unless this document explicitly allows it.

This document is doctrine-level. Future analysis plans and implementations should treat it similarly to `AGENTS.md` and `PLANS.md`. If a future analysis reveals a better pattern, the correct move is to update this spec and then implement the new standard, not to silently diverge.

---

## 2. Definition Of An Analysis

### 2.1 What Counts

An analysis in Basanos is any workflow that takes in planet or grid information, performs meaningful work on it, and produces results that should be visualized properly.

Valid analysis goals include:

- diagnosis;
- decision support;
- visualization;
- authoring guidance;
- validation;
- any combination of the above.

An analysis may target:

- a specific feature;
- a container feature such as a plate;
- an edge feature;
- a whole-planet state;
- a transient user selection or interaction-defined region;
- a time-dependent scenario;
- another explicitly defined analysis subject.

For some analyses, especially tectonic or transmission-driven ones, the selected target is best understood as the **readout region** rather than as the full scientific subject.

In those cases:

- the UI target still defines where results are reported and visualized;
- the scientific subject may be a larger connected plate system or the coupled planetary state; and
- the contract and documentation should say so explicitly rather than implying the target is being analyzed in isolation.

### 2.2 What Does Not Count

The following do not count as analyses by themselves:

- a pure editor convenience command with no result model;
- a destructive authoring operation with no analytical result;
- a visualization toggle that does not compute or explain anything;
- an ad hoc debug script that bypasses the shared analysis pattern;
- a mutation workflow that directly edits data without a distinct analysis/readout stage.

### 2.3 Read-Only By Default

Analyses are read-only by default.

They may compute, conclude, rank, visualize, and explain. They must not directly mutate feature data, planet data, or authored state as part of their normal execution path.

If an analysis needs to drive changes, those changes must happen through a separate explicit apply/action workflow. That apply path must be clearly named and treated as a separate responsibility from analysis execution itself.

---

## 3. Non-Negotiable Doctrine

The following rules are mandatory for new analyses unless this document is explicitly revised.

### 3.1 Proper Visualization Is Part Of The Product

An analysis is not complete if it only computes useful information internally. It must expose the result clearly.

Minimum rule:

- every analysis must provide in-window explanation of the result;
- if the result is spatial, it must also provide scene visualization.

### 3.2 Edit Mode And Play Mode Are Both First-Class

If an analysis supports visualization or execution in one mode, it must be designed to support both Unity edit mode and play mode.

Future contributors must not treat play mode as optional or as a later add-on for visualization-capable analyses.

### 3.3 One Window Per Analysis By Default

The default pattern is a dedicated window for a dedicated analysis.

Multiple analyses may share a window only when the user explicitly asks for that grouping. Future contributors must not group analyses together merely for convenience or because a shared window feels architecturally tidy.

### 3.4 Shared Selection Is A Convenience

Shared feature selection is allowed and encouraged as an adoption convenience, but it is not the source of truth for all analyses.

An analysis window must still own its own chosen target and must remain understandable even when shared selection is absent or incompatible with the analysis target type.

### 3.5 Runtime Interpretation Is Preferred

Derived interpretation layers such as conclusions, summaries, classifications, rankings, or hotspot grouping should live in runtime code by default, not only in editor code.

This keeps edit mode and play mode conceptually aligned and prevents the editor from becoming the only place where the analysis tells the real story.

### 3.6 Canonical Over Fast

When there is tension between "quickly added" and "fully polished/canonical," this repository prefers the canonical result.

That means:

- coherent runtime/editor layering;
- clear visualization;
- enough controls;
- meaningful defaults;
- truthful documentation;
- a reusable standard that future analyses can follow.

---

## 4. Canonical Architecture

New analyses should be built on a shared analysis foundation rather than as bespoke editor-only tools.

The canonical architecture has four layers:

1. Analysis contracts and execution envelopes.
2. Analysis settings, result models, and interpretation logic.
3. Runtime visualization builders and visualization-host integration.
4. Editor windows and editor-only presentation/state helpers.

The shared runtime contract layer should support both feature-scoped and whole-planet analyses truthfully. In code terms, that means the shared execution envelope may expose sibling contracts such as `IFeatureAnalysis<...>` and `IPlanetAnalysis<...>` instead of forcing whole-planet workflows through a selected-feature abstraction.

The shared analysis foundation should be strong enough to improve consistency across analyses. This repository is comfortable with a stronger framework if that helps future analyses feel standard and reduces reimplementation.

That said, the framework must still serve the analyses. It must not hinder execution in edit mode or play mode. If a proposed shared abstraction would make analyses harder to run, harder to visualize, or harder to validate in either mode, that abstraction is the problem and should be revised.

---

## 5. Runtime And Editor Responsibility Split

### 5.1 Runtime Owns

Runtime code should own:

- analysis identity and metadata;
- subject/target contracts;
- settings models;
- result models;
- interpretation or conclusion layers;
- pure computation;
- time/context-sensitive execution logic;
- visualization builders and scene-rendering contracts when scene output exists;
- any logic that should behave the same in edit mode and play mode.

### 5.2 Editor Owns

Editor code should own:

- dedicated analysis windows;
- UI layout and presentation;
- SessionState-backed editor window state;
- shared-selection adoption buttons or helpers;
- editor-only messaging, foldouts, and presentation helpers;
- invoking the runtime analysis path and showing the result.

### 5.3 Forbidden Split Failures

The following are architectural smells and should be treated as problems:

- editor-only interpretation logic that changes the meaning of the runtime result;
- editor-owned visualization math that prevents parity in play mode;
- runtime code depending on editor-only assemblies;
- duplicated result interpretation in both runtime and editor with no single source of truth;
- a shared framework that makes analysis execution harder in one mode than the other.

---

## 6. Targets And Inputs

### 6.1 Allowed Targets

Analyses may target any of the following when they are meaningful for the workflow:

- single geometry features;
- container features such as plates;
- edge features;
- whole-planet state;
- transient selections;
- interaction-defined regions;
- time-sensitive contexts;
- any other explicit target type defined by the analysis contract.

Whole-planet analyses are explicitly allowed and do not require a selected feature.

### 6.2 Scientific Subject Versus Readout Region

Not every analysis should assume that the selected target and the full scientific subject are the same thing.

For example:

- a whole-planet analysis may have no narrower readout region at all;
- a plate analysis may genuinely treat the plate as the subject;
- a coupled tectonic analysis may use a selected supercontinent as the readout region while the scientific subject is the broader planetary forcing and transmission system.

When these differ, the analysis spec and UI should make that distinction explicit.

Minimum rule:

- the **readout region** is where results are summarized, visualized, and user-selected;
- the **scientific subject** is the larger state the analysis actually reasons over; and
- contributors must not imply target isolation when the implementation depends on wider planetary context.

### 6.3 Interaction And Transient Inputs

Analyses are allowed to consume transient interaction selections and scene-picked regions. They are not limited to persisted feature data.

If an analysis uses transient inputs, its contract and UI must say so clearly. The user should not be left guessing whether the analysis is using shared feature selection, selected cells, an interaction payload, or authored feature geometry.

### 6.4 Shared Selection Behavior

Shared selection should be offered as a convenience, not forced as the only path.

Good pattern:

- the window may offer "Adopt Primary Selection";
- the analysis window still stores and shows its own chosen target;
- the analysis remains usable even if no shared selection exists.

Bad pattern:

- silently re-running because shared selection changed;
- hiding the actual target state inside a different editor window's selection model;
- assuming all analyses naturally map to the feature-selection system.

---

## 7. Window And Presentation Rules

### 7.1 Dedicated Windows

The default pattern for a new analysis is a dedicated editor window, typically under:

`Tools > Features > Analyses > <Analysis Name>`

If an analysis does not belong under Features, a domain-appropriate menu root is acceptable, but the dedicated-window doctrine still applies unless the user has explicitly asked for grouping.

### 7.2 Presentation Style

An analysis should present the clearest truthful story for its actual purpose.

Conclusions-first presentation is preferred when the user is trying to decide or act on the outcome.

Diagnostic-first presentation is allowed when that is genuinely the right product. Not every analysis must force a conclusions-first story if the honest product is a diagnostic instrument.

The rule is not "always conclusions first." The rule is "lead with the clearest truthful story."

### 7.3 Standard Window Sections

There is no single mandatory visual layout for all analyses, but new analyses should strongly consider the following canonical sections:

- target/input section;
- analysis/settings section;
- run controls;
- result summary or conclusion section;
- diagnostics/evidence section;
- visualization section;
- run status section.

If a section is omitted, it should be omitted intentionally, not because the implementation forgot to define that part of the workflow.

### 7.4 First-Run Behavior

When a user opens a new analysis window for the first time, the experience should be clear even if there is no saved state.

At minimum:

- the window explains what the analysis does;
- it shows what kind of target or input it expects;
- it exposes enough settings to run meaningfully;
- it explains what each visible control does without requiring the user to read code or external docs first;
- it makes the meaning of every visible overlay legible, especially when arrows, colors, contours, or glyphs could be mistaken for force, influence, velocity, displacement, susceptibility, or another intermediate term;
- it does not overwhelm the user with avoidable clutter;
- it makes the next step obvious.

---

## 8. Settings, Defaults, And Scientific Controls

### 8.1 Enough Controls

Analyses must expose enough controls to be genuinely useful.

An analysis is not acceptable if it withholds important settings that materially affect interpretation, classification, thresholds, or visualization behavior.

### 8.1.1 Explain Every Control

Every user-adjustable control in an analysis window must explain itself.

Minimum rule:

- every knob, toggle, slider, dropdown, threshold field, visualization option, and run-affecting control must have a tooltip, inline help text, or another immediately discoverable explanation;
- the explanation must say what the control changes in product terms, not only restate the label;
- science-facing controls must include the meaning of the value and its units when applicable;
- threshold-style controls must explain what crossing the threshold means for interpretation or visualization;
- visualization controls and legends must explain what the visualization actually encodes, including units when applicable, and must distinguish final readouts from intermediate weights or attenuation terms;
- if a visualization normalizes, clamps, or otherwise remaps magnitude, the UI must say plainly that the displayed size or color is no longer a faithful magnitude readout;
- users should not need to inspect source code, plans, or external documents to understand what a visible control is for.

Tooltips are preferred when the UI framework supports them cleanly. Short inline help text is an acceptable companion or fallback when the tooltip alone would be too terse.

### 8.2 Opinionated Defaults

Defaults should still be opinionated and helpful.

Good defaults:

- make the common path readable on first run;
- reduce clutter where possible;
- prefer recommended settings instead of blank or undecidable states;
- reflect the intended product story of the analysis.

### 8.3 Academic And Domain References

When an analysis is science-facing, defaults and important controls should be backed by academic references or explicit domain rationale whenever possible.

This is especially important for geology-related analyses.

Required behavior:

- do not choose scientific defaults arbitrarily;
- do not expose a threshold without explaining its meaning;
- document the unit and real-world meaning of important values;
- if a default is a heuristic rather than literature-backed, say so plainly;
- avoid false precision.

### 8.4 Surface Scientific Constants

Scientifically meaningful constants are part of the product story, even when they are not editable controls.

This includes, but is not limited to:

- physical constants;
- geologic defaults;
- heuristics;
- conversion factors;
- thresholds;
- coupling coefficients;
- preview-time assumptions;
- attenuation widths;
- fixed display scales;
- normalization or remapping constants that affect interpretation.

Minimum rule:

- if a constant can materially change what the user concludes, it must not live only in source code;
- every user-relevant scientific constant must have at least two discoverable cues in product surfaces;
- one cue should be a visible label, named readout, legend item, or read-only assumption entry;
- the second cue should be a tooltip, inline help text, assumptions panel description, legend note, or another immediately discoverable explanation;
- non-editable constants are not exempt if they materially affect interpretation;
- the UI should explain what the constant means physically or analytically, what unit it uses when applicable, why this value was chosen, and what changes if it increases or decreases when that matters to interpretation;
- contributors should classify the provenance plainly: literature-backed, geologically motivated heuristic, display/readability constant, or numerical implementation detail;
- heuristics must be named as heuristics rather than implied to be hard scientific law;
- normalization, fixed-length display modes, clamps, remaps, and similar display-time constants must be disclosed where the user sees the result so presentation does not masquerade as literal magnitude.

Acceptable exception:

- low-level numerical stability terms and similarly narrow implementation details may remain code-only when they do not materially affect scientific interpretation, but they should still be clearly named and commented in code.

### 8.5 Geological Semantics

For geology-related analyses, the same doctrine from `AGENTS.md` still applies:

- prefer physical or geological units first;
- keep mesh-relative quantities as implementation details where possible;
- preserve geological meaning across resolution changes;
- document how physical meaning converts into implementation details when necessary.

---

## 9. State, Persistence, And Invalid Targets

### 9.1 What Persists By Default

By default, an analysis window should persist:

- selected target or chosen input identity when valid;
- settings values;
- foldout/open UI state;
- visualization toggles and similar display preferences.

### 9.2 What Does Not Persist By Default

By default, an analysis window should not persist:

- the previous run result;
- derived transient scene output;
- stale computed conclusions;
- temporary execution artifacts that should be recomputed.

Results are disposable by default. A user reopening the window should not be looking at a silently stale result and assuming it is current.

### 9.3 Invalid Targets

When a target becomes invalid because it was deleted, reloaded, or no longer satisfies the analysis contract, the window should:

- clear the invalid target;
- clear the last run/result;
- clear the visualization;
- show a gentle status message rather than attempting magical recovery.

The window should not keep a dangling target ID or continue showing a result that no longer matches reality.

---

## 10. Visualization Rules

### 10.1 In-Window Explanation Is Mandatory

Every analysis must explain its result in-window.

Result semantics are part of that requirement. If the window or scene shows arrows, colors, contours, source lists, or other encoded output, the user must be able to tell what quantity is being shown and what the encoding does not mean without consulting source code.

This may be:

- a conclusion panel;
- a structured result summary;
- ranked evidence;
- diagnostic metrics with clear interpretation;
- another truthful presentation appropriate to the analysis.

### 10.2 Scene Visualization For Spatial Output

If the analysis output is spatial, it must also support scene visualization.

The scene visualization should reinforce the in-window story, not contradict it or require the user to reverse-engineer the result from raw overlays alone.

### 10.3 Visualization Ownership

Visualization should be owned through the shared runtime visualization path, not through ad hoc editor-only scene object management.

The analysis must have a clear answer for:

- who creates the visualization;
- who updates it;
- who clears it;
- how it is identified;
- how it avoids leaving behind stale scene output.

When an analysis temporarily takes over the shared planet color surface, that takeover must be an explicit transient overlay producer feeding the canonical runtime surface state rather than a second hidden buffer owner. The overlay layer and its priority relative to selection/debug emphasis must be discoverable in runtime code.

Any analysis that uses shared cell colouring as part of its visualization must define its own dedicated authored/selectable `CellColorMode` and keep that mode active in the runtime shared-surface refresh path while the visualization is active. It must not piggyback on a generic authored mode such as `Features`, `Basement`, or `CellIndex` and hope the overlay is inferred indirectly. That runtime activation must not require overwriting the user's currently selected authored shared `Cell Color Mode`.

Minimum rule for shared cell-colouring analyses:

- create a dedicated authored/selectable analysis `CellColorMode`;
- keep that mode active automatically in the runtime shared-surface refresh path while the analysis visualization is shown or refreshed;
- preserve the user's current authored shared color mode as the transient base beneath the analysis overlay so diagnostics and restore behavior stay truthful without seizing authored selection; and
- clear that analysis-owned runtime overlay request when the visualization is hidden, invalidated, or the window closes.

### 10.4 Clarity Over Noise

Visualization is a primary rejection bar.

An analysis implementation is not acceptable if:

- the visualization is not sufficiently clear;
- the important information is missing;
- the user can plausibly mistake the displayed quantity for a different scientific or mechanical quantity because the UI never names what is actually being shown;
- magnitude-normalized or otherwise remapped output is presented without warning, making arrow length, color strength, or other display size look more literal than it is;
- scientifically meaningful constants that materially shape interpretation are left source-only, unnamed in-window, or unexplained beyond a magic number in code;
- the default presentation is too noisy to understand;
- the scene output obscures the actual conclusion instead of supporting it.

---

## 11. Edit Mode And Play Mode Parity

### 11.1 Required Capability

Visualization-capable analyses must support both edit mode and play mode.

That support must be architectural, not accidental.

### 11.2 Validation Expectation

This document requires edit-mode walkthrough proof as the baseline manual validation bar for every new analysis.

Play-mode support still remains mandatory for visualization-capable analyses, but a full manual play-mode walkthrough is not required in every implementation pass unless the user or plan explicitly requires it.

Future contributors must not interpret that reduced proof requirement as permission to design for edit mode only.

### 11.3 Parity Questions To Ask

For every new analysis, future contributors should ask:

- Does the analysis execute correctly in edit mode?
- Does it execute correctly in play mode?
- Does the visualization host work in both?
- Does cleanup work in both?
- Does the interpretation layer mean the same thing in both?

---

## 12. Canonical File Layout

### 12.1 Runtime Analysis Folder

For new work, the preferred runtime location is:

`Assets/Scripts/Runtime/Features/Analysis/<AnalysisName>/`

This folder should contain the analysis-specific runtime types such as:

- metadata/contracts;
- settings;
- results;
- interpretation/conclusion types;
- analysis-specific helpers;
- other runtime analysis logic.

### 12.2 Runtime Visualization

Runtime visualization builders may live in a shared runtime visualization area such as:

`Assets/Scripts/Runtime/Features/Kinematics/Renderer/`

or another appropriate runtime visualization area when the analysis does not belong to kinematics.

The key rule is not the exact folder name. The key rule is that scene visualization logic remains runtime-owned and not editor-only.

### 12.3 Editor Window Folder

For new work, the preferred editor location is:

`Assets/Editor/Features/AnalysisWindow/<AnalysisName>/`

This folder should contain:

- the dedicated analysis window;
- SessionState-backed editor state;
- analysis-specific editor presentation helpers.

### 12.4 Shared Editor Foundation

Shared editor analysis infrastructure should live under:

`Assets/Editor/Features/AnalysisWindow/Shared/`

This is the home for reusable window foundations, target adoption helpers, run-status panels, and similar shared editor infrastructure.

### 12.5 Legacy Paths

Existing analyses may still live in older paths. That does not make those paths the preferred standard for new work.

For new analyses, future contributors should follow the canonical layout above unless a deliberate, documented exception is approved and added to this spec.

---

## 13. Standard Delivery Process For A New Analysis

The standard sequence for a new analysis is:

1. User interview and problem framing.
2. Analysis-specific spec or implementation plan.
3. Runtime contract and result model design.
4. Runtime interpretation layer design.
5. Runtime visualization path design, if spatial.
6. Dedicated editor window implementation.
7. Default-setting and presentation polish.
8. Validation.
9. Documentation updates.

Contributors should not jump straight from "we need an analysis" to "we drew some overlays in a tool window."

---

## 14. Required Validation

Every new analysis must define a concrete validation checklist.

Minimum required validation:

- build validation for the touched projects;
- an edit-mode walkthrough;
- visualization cleanup proof when scene output exists;
- any focused proof search required when replacing or removing an older path.

Optional but often appropriate validation:

- play-mode walkthrough;
- targeted tests for interpretation or result-shaping logic;
- proof of stale-target cleanup;
- proof that shared selection adoption behaves correctly;
- proof that visualization defaults are readable on first run.

This repository does not require negative proof for every analysis by doctrine. Negative proof is required when the work is removing or replacing an older seam.

---

## 15. Required Documentation Updates

Every new analysis must update documentation truthfully.

At minimum, future contributors should audit:

- this file, if the analysis changes the shared pattern;
- relevant feature/editor specs;
- `CLAUDE.md` when the repository orientation for future contributors changes;
- the analysis-specific plan or spec;
- window copy, tooltips, legends, and glossary-style wording wherever the scientific meaning of a visualization, metric, or control has changed;
- any workflow docs or menu-entry references that would otherwise become stale.

The implementation is not complete if the code says one thing and the docs still describe an older workflow.

---

## 16. Rejection Criteria

A new analysis implementation should be rejected if any of the following are true:

- the visualization is not sufficiently clear;
- important information is missing from the presentation;
- the analysis lacks enough controls to be useful;
- visible controls are not explained clearly enough for a user to understand what they do;
- defaults are not properly justified for science-facing behavior;
- scientific defaults are not backed by academic references or explicit domain rationale when they should be;
- the result is only understandable by reading raw debug metrics;
- the workflow only really works in one mode even though it claims parity;
- interpretation logic lives only in editor code without good reason;
- results are silently stale after target invalidation or reopen;
- the implementation bypasses the shared analysis pattern without a documented doctrine update.

---

## 17. Exceptions And Pattern Evolution

This specification is intended to be durable, but not rigid for its own sake.

If a future analysis does not fit the current pattern cleanly, that does not automatically mean the analysis is wrong. It may mean the pattern needs to evolve.

The correct response is:

1. identify the pressure clearly;
2. decide whether the exception is local or general;
3. if it is general, update this spec;
4. implement the new analysis against the revised pattern.

Do not silently ship a one-off exception and leave the doctrine stale.

### 17.1 Grouped Windows

Grouped/shared windows for multiple analyses are a documented exception path, but only when the user explicitly asks for that grouping.

### 17.2 Diagnostic-First Analyses

Diagnostic-first presentation is a documented allowed variation when that is the clearest truthful product.

### 17.3 Pattern Update Triggers

This spec must be updated whenever one of the following becomes the new normal:

- a new shared analysis framework change;
- a new canonical analysis pattern;
- a new required validation rule;
- an exception that is good enough to become standard;
- a new persistence or visualization rule that future analyses should follow.

---

## 18. Required Checklist For New Analyses

Every new analysis spec or implementation plan should explicitly define:

- the analysis name and purpose;
- the target/subject types it supports;
- whether the selected target is also the full scientific subject or only the readout region;
- whether it consumes persisted data, transient interaction input, or both;
- the settings type and the meaning of important settings;
- how each user-facing control will be explained in-window;
- the result type;
- the interpretation/conclusion layer;
- the visualization path;
- whether the visualization needs a dedicated analysis-owned `CellColorMode` takeover on the shared planet surface;
- whether the output is spatial;
- what persists across reloads and what does not;
- how invalid targets are handled;
- the dedicated window path and menu path;
- the runtime/editor file layout;
- the default validation checklist;
- the required docs to update.

Future contributors should also explicitly answer:

- why this is an analysis rather than just a tool;
- what the user learns after running it;
- why the default presentation is the right one;
- how the workflow behaves in edit mode;
- how the workflow behaves in play mode;
- what would make the result misleading or low quality.

---

## Closing Rule

If a future contributor can implement a new analysis by following this document and the result feels like it naturally belongs in Basanos, this spec is doing its job.

If a future contributor repeatedly has to break this pattern to build good analyses, the right answer is to improve this spec.
