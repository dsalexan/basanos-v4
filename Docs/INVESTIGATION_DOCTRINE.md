# Investigation Doctrine

> **Document status:** Current as of `2026-04-18`
> **Scope:** Durable doctrine for investigating, tracing, and organizing understanding of any meaningful behavior, subsystem, or cross-cutting concern in Basanos v4
> **Applies to:** Feature investigations, subsystem mapping, architecture-tracing, behavioral forensics, bug-oriented audits, and spec refresh work

---

## 1. Purpose

This document defines the repository standard for how to investigate and organize understanding of a system before proposing changes, documenting a subsystem, or closing out a difficult bug.

In this repository, a good investigation is not a loose set of notes. It is a structured current-state map backed by concrete evidence. It should let another engineer or agent understand:

- what the system is supposed to do;
- who owns each responsibility;
- where important state lives;
- how data and calculations flow;
- how the user sees the result;
- where the weak points and likely bugs are; and
- what is still unknown.

The standard output of an investigation is a **system map plus findings**. Recommendations matter, but they come after the map is trustworthy.

This doctrine is broader than a feature spec. It applies equally to:

- a single feature;
- a cross-cutting behavior such as projection, selection, or visualization;
- a runtime/editor split;
- a persistence path;
- a rendering pipeline;
- a bug whose root cause spans multiple systems.

---

## 2. When To Use This Doctrine

Use this doctrine when the task is primarily to understand or explain how something works, why it behaves the way it does, or where responsibility is fragmented.

Typical triggers include:

- taking stock of an existing subsystem;
- auditing a behavior before refactoring it;
- tracing a bug across multiple services or windows;
- mapping state ownership and persistence;
- documenting a visualization pipeline;
- identifying bottlenecks, drift, and hidden assumptions;
- refreshing a stale spec after major evolution.

Do not skip this doctrine just because the initial request sounds narrow. If the behavior crosses runtime/editor, data/rendering, or multiple state owners, treat it as a real investigation.

---

## 3. Non-Negotiable Doctrine

### 3.1 Map Before Fix

The first job of an investigation is to make the current system legible.

Do not collapse straight into solutioning. Before recommending a redesign, capture:

- current ownership;
- current state locations;
- current data flow;
- current visualization flow;
- current invalidation/refresh triggers;
- current weak points and bugs.

### 3.2 Cite The Code

Every material claim must be grounded in concrete evidence.

Valid evidence includes:

- source files and symbols;
- serialized assets and settings;
- scene or prefab references;
- explicit event subscriptions and call paths;
- observed editor or runtime behavior;
- focused manual checks when code alone is insufficient.

Do not write vague claims such as "this probably owns X" or "the app seems to use Y" without a citation or an explicit uncertainty label.

### 3.3 Separate Facts From Inference

Investigations should contain both facts and judgment, but they must not blur together.

Always distinguish:

- **Confirmed facts** — directly supported by code, assets, or observed behavior.
- **Likely issues** — high-plausibility conclusions drawn from evidence.
- **Open questions** — important product or architectural questions not yet settled.
- **Unresolved unknowns** — areas that could not be verified from available evidence.

If a conclusion depends on interpretation, say so plainly.

### 3.4 Product Meaning Counts

An investigation is not complete when it only maps code.

If the investigated system affects what the user sees or concludes, capture:

- what the feature or subsystem presents to the user;
- what visible controls mean;
- what units or assumptions are in play;
- what a visualization or readout encodes;
- what it does **not** encode;
- whether normalization, clamping, remapping, or fixed display constants shape interpretation.

This repository treats user-facing scientific meaning as part of the system, not as optional polish.

### 3.5 Edit Mode And Play Mode Both Matter

If the investigated behavior plausibly exists in both Unity edit mode and play mode, the investigation must cover both.

Be explicit about:

- where state lives in each mode;
- whether the code path is shared or duplicated;
- whether persistence differs;
- whether refresh and visualization behavior differ;
- whether one mode has drifted or become second-class.

### 3.6 State Ownership Must Be Named

Every meaningful investigation should identify:

- the source of truth;
- mirrored or derived state;
- cached state;
- persisted state;
- transient/editor-only/runtime-only state.

If ownership is fragmented, say so explicitly. Drift between owners is a finding, not an implementation detail.

### 3.7 Refresh And Invalidation Are Part Of The System

Do not stop at "where data is stored."

Also trace:

- who recomputes it;
- who listens for changes;
- which caches invalidate it;
- which visuals refresh automatically;
- which paths rely on manual rebuilds or hidden assumptions.

Many real bugs in Basanos live in refresh boundaries rather than in the primary algorithm.

---

## 4. Required Investigation Output

The default deliverable is a structured system map with the following sections. If a section truly does not apply, say so explicitly instead of omitting it silently.

### 4.1 Goal And Boundary

State what is being investigated, why, and what is intentionally out of scope.

### 4.2 Ownership And Source Of Truth

Name the primary owners, secondary consumers, and any duplicated or competing owners.

### 4.3 State Storage And Persistence

Document where important state lives:

- ScriptableObjects;
- runtime objects;
- editor-only state;
- serialized assets;
- Resources/asset loading;
- scene references;
- SessionState/EditorPrefs;
- transient caches.

### 4.4 Calculation And Data Flow

Trace the major path from input to output. Include important transforms, conversions, and handoff points.

### 4.5 Visualization And User-Facing Interpretation

Capture how the result is rendered, surfaced, or explained to the user, including controls, legends, overlays, and assumptions.

### 4.6 Edit Mode And Play Mode Behavior

Document whether the workflow exists in both contexts and where they diverge.

### 4.7 Dependencies, Caches, And Refresh Paths

Capture helper services, cache layers, events, rebuild triggers, and invalidation boundaries.

### 4.8 Findings

Separate:

- confirmed bugs;
- likely bugs;
- architectural weak points;
- bottlenecks and hot paths;
- documentation or doctrine drift.

### 4.9 Open Questions And Unverified Areas

List what still needs confirmation and what could materially change the interpretation of the system.

### 4.10 Prioritized Recommendations

Only after the map is complete, recommend the next fixes, cleanups, or doctrine updates in priority order.

---

## 5. Evidence Standard

### 5.1 Minimum Bar

Every material claim should be supported by at least one of:

- a file path and symbol;
- a concrete asset or serialized field;
- a traced call path;
- a direct observation from a focused manual check.

For higher-risk conclusions, use more than one cue when possible.

### 5.2 Citation Style

When possible, investigations should point to:

- the file;
- the relevant type or method;
- the asset or serialized field;
- the event or trigger that proves the behavior.

The goal is not citation for its own sake. The goal is that another reader can verify the claim quickly.

### 5.3 Forbidden Shortcuts

Do not:

- infer ownership only from names;
- treat stale comments as proof;
- assume runtime behavior from editor-only code;
- assume edit-mode parity because a type exists in runtime;
- treat a likely bug as confirmed without sufficient evidence.

---

## 6. Findings Taxonomy

Important findings should carry both **severity** and **confidence**.

### 6.1 Severity

- **P0** — critical correctness or data-integrity problem.
- **P1** — strong user-facing bug or serious architectural fault.
- **P2** — meaningful weakness, drift, or performance risk.
- **P3** — lower-risk cleanup, documentation drift, or local inconsistency.

### 6.2 Confidence

- **High** — directly supported by code or observed behavior.
- **Medium** — strongly indicated by evidence, but not fully verified.
- **Low** — plausible and worth tracking, but still speculative.

### 6.3 Required Separation

Do not merge all concerns into one undifferentiated list. Keep findings distinct from:

- open questions;
- unverified areas;
- preferences;
- implementation recommendations.

---

## 7. Recommendation Discipline

Recommendations are required, but they are downstream of the map.

Good recommendations should:

- follow from the evidence already presented;
- preserve the distinction between current state and desired state;
- identify the smallest trustworthy next step when a full redesign is still uncertain;
- say when a problem is architectural, not just local;
- call out when doctrine or specs need to be refreshed as part of the fix.

Do not use the recommendations section to hide missing investigation work.

If a recommendation depends on unresolved product intent, say so directly.

---

## 8. Closeout And Documentation Updates

An investigation is not fully closed when the insight lives only in a chat transcript or one-off memo.

When an investigation materially improves understanding of an existing feature, subsystem, or workflow:

- refresh the most relevant existing spec or doctrine if one exists;
- fold durable findings into the repository's long-lived documentation;
- keep the investigation output as supporting evidence, not as the only surviving knowledge.

If no durable doc exists yet and the subsystem matters, create one or explicitly recommend one.

When doctrine changes, update nearby durable guidance such as `AGENTS.md`, `CLAUDE.md`, or the relevant `Docs/*.md` spec so future agents do not silently regress.

---

## 9. Compact Investigation Template

Use this structure by default:

1. **Goal**
2. **Boundary**
3. **Ownership / source of truth**
4. **State / persistence**
5. **Flow / calculation path**
6. **Visualization / user meaning**
7. **Edit mode vs play mode**
8. **Dependencies / caches / refresh**
9. **Findings**
10. **Open questions / unknowns**
11. **Recommendations**

For each investigation, also keep a short checklist:

- Did I identify the actual owner, not just a nearby consumer?
- Did I trace where state is stored and where it drifts?
- Did I map refresh and invalidation, not just steady-state logic?
- Did I cover edit mode and play mode if both matter?
- Did I explain what the user sees and what it means?
- Did I separate confirmed bugs from likely bugs?
- Did I label inferences as inferences?
- Did I refresh the relevant durable docs on closeout?

---

## 10. Rejection Criteria

An investigation is not complete if it:

- jumps to redesign without mapping the current system;
- asserts ownership or behavior without evidence;
- ignores user-facing meaning for a visible system;
- ignores one execution context when both are relevant;
- mixes confirmed facts and speculation without labels;
- produces findings with no prioritization;
- leaves durable docs stale after materially improving understanding.

---

## 11. Minimal Example Shape

A projection-style cross-cutting investigation is a good model:

- it spans planet settings, interaction settings, visualization consumers, and editor overlays;
- it requires tracing both spherical and projected math paths;
- it can reveal fragmented ownership, state drift, and refresh gaps;
- it must distinguish confirmed bugs from likely bugs and from unanswered product questions.

Use that level of rigor. Do not bake projection-specific assumptions into future investigations.
