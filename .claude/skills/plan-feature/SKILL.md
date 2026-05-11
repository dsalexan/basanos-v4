---
name: Implementation Plan
description: Create a thorough, phased implementation plan for a new feature or refactor in the Basanos v4 Unity project. Trigger this skill with "Implementation Plan" or "Implement a Plan". Produces a complete plan folder in Docs/plans/ with overview, phase files, and a living walkthrough document.
disable-model-invocation: true
argument-hint: <plan-name> [description]
---

# Basanos v4 Feature Implementation Plan Generator

You are creating a **thorough, phased implementation plan** for the feature described in `$ARGUMENTS`.

## Core Principles

1. **DO NOT make assumptions.** If something is ambiguous, unclear, or has multiple valid approaches, use AskUserQuestion to ask the user before proceeding.
2. **Be exhaustive.** Read every file that could be affected. Trace every call path. Understand every data flow.
3. **Ground everything in the actual codebase.** Reference specific files, line numbers, classes, methods, and types. Never describe code you haven't read.
4. **Identify risks and edge cases.** Every phase must call out what can go wrong — especially Unity-specific hazards like domain reload, serialization, and assembly coupling.

---

## Process

### Step 1: Parse Arguments

Extract from `$ARGUMENTS`:
- **Plan name** (kebab-case, used as folder name): the first argument (e.g., `craton-splitting`)
- **Description**: everything after the plan name, OR if only a name was given, ask the user what the feature should do.

If `$ARGUMENTS` is empty or unclear, use AskUserQuestion to ask:
- What is the feature or refactor?
- Which systems does it touch (Features, Kinematics, Topology, Rendering, Editor)?
- Are there any constraints or preferences?

### Step 2: Deep Codebase Research

Before writing anything, thoroughly explore the codebase. Focus on:

1. **Assembly structure** — determine which assembly the feature lives in. Dependency order:
   ```
   Basanos.Utilities → Basanos.Topology.Runtime → Basanos.Runtime
   → Basanos.Interaction.Runtime → Basanos.Editor
   → Basanos.Topology.Editor → Basanos.Interaction.Editor
   → Rendering
   ```
   Confirm that new code doesn't introduce circular assembly references.

2. **Current system behavior** — read all files end-to-end that this feature would touch, not just the parts you think matter.

3. **Data models** — read the `Feature`, `DriverData`, and related ScriptableObject classes. Note:
   - What fields are `[SerializeField]` vs transient
   - What serialization callbacks (`ISerializationCallbackReceiver`) exist
   - What deep-copy logic exists in `FeaturesManager` (especially the driver deep-copy switch)

4. **Rendering pipeline** — if the feature affects visuals, read `FeatureObject.GenerateMesh`, `CellColor`, `FeatureDataCache`, and the shader. Understand which cache flags need invalidation and which events drive rebuilds.

5. **Editor windows** — if the feature touches UI, read all relevant `FeatureToolsWindow.*.cs` partial classes and the `FeatureToolsWindowState` container.

6. **Topology system** — if the feature touches cells or mesh topology, read `Dual`, `CellCollection`, and `Builder`. Understand `FromPolygon`, `TraceBoundary`, and the primal ↔ dual relationship.

7. **Kinematics** — if the feature affects drivers or edge failure, read `VelocityResolver`, `EdgeFailureAnalysis`, and the relevant driver classes.

8. **Existing event wiring** — trace `PlanetSettings.OnResolutionChanged`, `Timeline.OnTimeChanged`, and `PlanetSettings.OnColorModeChanged` to understand what triggers what.

9. **Domain reload survival** — check which state is stored in `SessionState` (editor) vs `ScriptableObject` assets vs in-memory. New persistent data must survive assembly reload.

Use Explore, Grep, Glob, and Read tools extensively. Do NOT proceed until you have a comprehensive understanding.

### Step 3: Clarify with User

After research, use AskUserQuestion for ANY of these that apply:
- Multiple valid architectural approaches exist (e.g., new Feature subtype vs new property on existing type)
- The scope could reasonably differ (e.g., editor-only vs runtime)
- There are Unity-specific tradeoffs (e.g., serialized data format changes that break existing `.asset` files)
- You found existing code that might conflict with or duplicate the feature
- The feature touches shared infrastructure like `FeaturesManager`, `PlanetSettings`, or `FeatureDataCache`
- An assembly reference change would be required

### Step 4: Design Phases

Break the implementation into **sequential phases** where:
- Each phase is independently compilable — Unity must not have compilation errors at the end of any phase
- Each phase builds on the previous one
- Early phases establish data models and backend logic; later phases wire up rendering and editor UI
- No phase should be too large to implement in a single session
- Document exactly what the Unity Editor state looks like after each phase (what works, what doesn't yet)

**Typical phase ordering for this codebase:**
1. Data model changes (new fields, new types, serialization)
2. Core logic / algorithms
3. Rendering / mesh changes
4. Editor window UI
5. Cleanup and polish
6. **Documentation & References** ← always the final phase (see template below)

**Before finalizing phases:** Check `Docs/` for any existing `*_SPEC.md` documents that cover systems this plan will modify (use `Glob("Docs/*_SPEC.md")`). For each spec found, identify which phases will change the documented system. Each such phase **must** include a "Spec Document Updates" section naming the spec and which sections to revise.

**The final phase of every plan must be a Documentation & References phase.** It is a first-class implementation phase, not optional cleanup. It ensures that every reference file consumers of this codebase rely on (specs, CLAUDE.md, MEMORY.md) stays accurate after the feature lands.

### Step 5: Generate Deliverables

Create the folder `Docs/plans/<plan-name>/` with these files:

---

#### `00-overview.md`

```markdown
# <Feature Name> - Implementation Plan

**Status:** Planning
**Created:** <today's date>
**Last Updated:** <today's date>

---

## Problem Statement

<What problem does this solve? Why is it needed? Reference specific code/behavior.>

## Current Behavior

<How does the system currently work in the areas this feature touches?
Include file paths, class names, method names, line numbers.>

## Proposed Solution

<High-level description of the approach.>

## Architecture Diagram

<ASCII diagram showing new data/control flow, or class structure changes.>

## Assembly Impact

<Which assemblies are affected? Are any new assembly references needed?
Will existing .asmdef files need modification?>

## Unity-Specific Concerns

<Serialization: Which new fields need [SerializeField]? Will existing .asset files break?>
<Domain Reload: What state must survive assembly reload? How?>
<Editor vs Runtime: What is editor-only vs runtime-safe?>

## Implementation Phases

| Phase | Description | Files Affected | Status |
|-------|-------------|----------------|--------|
| 1     | ...         | ...            | Not Started |
| 2     | ...         | ...            | Not Started |
| ...   | ...         | ...            | Not Started |

## File Map

| File | Action | Purpose |
|------|--------|---------|
| `Assets/Scripts/Runtime/Features/...` | Create/Modify | ... |
| ...  | ...    | ... |

## Edge Cases & Considerations

<List every edge case and failure mode — especially:
- What happens at the icosahedron pentagon cells (12 special cells)?
- What happens with empty CellCollections?
- What happens when a Feature has no drivers?
- What happens at geological time boundaries (feature activation/deactivation)?
- What happens on resolution change?>

## Risks & Mitigations

| Risk | Likelihood | Impact | Mitigation |
|------|------------|--------|------------|
| ...  | ...        | ...    | ...        |

## Dependencies

<Prerequisite work, or blocking items. Reference existing phase documents if applicable.>

## Success Criteria

<How do we know this is done and working correctly? What can we verify in the Unity Editor?>

## Changelog

| Date | Change |
|------|--------|
| <today> | Initial plan created |
```

---

#### `XX-phase-<name>.md` (one per phase)

```markdown
# Phase X: <Phase Name>

**Status:** Not Started
**Depends On:** Phase X-1 (if applicable)
**Estimated Scope:** <number of files to create/modify>

---

## Objective

<What does this phase accomplish? What is the state of the Unity project after this phase?
Specifically: does it compile? Can you open the editor? What works?
What is intentionally deferred to a later phase?>

## Preconditions

<What must be true before starting this phase? Include any prerequisite phases,
existing asset state, or manual setup steps in the Unity Editor.>

## Affected Files

| File | Action | What Changes |
|------|--------|--------------|
| `Assets/Scripts/Runtime/Features/X.cs:line` | Modify | <specific description> |
| `Assets/Scripts/Runtime/Features/NewFile.cs` | Create | <purpose> |

## Detailed Steps

### Step X.1: <Step Name>

**File:** `Assets/path/to/file.cs`

<Detailed description of what to do. Reference current code by quoting the relevant lines.
Explain WHY each change is needed, not just WHAT to change.
For new types, include the expected class signature and key fields/methods.>

**Current code** (lines XX-YY):
```csharp
// Quote the actual current code
```

**Changes:**
- <specific change 1>
- <specific change 2>

### Step X.2: <Step Name>

...

## Unity-Specific Notes

<Serialization concerns for this phase.>
<Domain reload behavior: will new SessionState keys be needed?>
<Cache invalidation: which FeatureDataCache flags must be dirtied?>
<Event wiring: which events need new listeners or must be fired after changes?>

## Edge Cases

<Edge cases specific to this phase.>

## Verification

<How to verify this phase works correctly. Describe what to check in the Unity Editor:
- Does it compile without errors?
- Which menu items / windows to open?
- What to click, what to observe?
- What should NOT be broken?>

## Rollback Plan

<How to undo this phase if something goes wrong.
Usually: revert the modified files. Note any .asset files that may have changed on disk.>

## Walkthrough Update

After completing this phase, update `walkthrough.md` with:
- Status change in Phase Summary table
- New entry in Progress Log with dates and notes
- Fill in Implementation Notes section for this phase
- Add architectural decisions to Key Decisions Log

## Spec Document Updates

After completing this phase, update every spec document that covers a system modified by this phase:

| Spec Document | Sections to Update | What Changed |
|---------------|--------------------|--------------|
| `Docs/<NAME>_SPEC.md` | <e.g., "3. Data Models, 4. How It Works"> | <brief description of what the implementation changed> |

If no `*_SPEC.md` exists for a modified system, note that gap in `walkthrough.md` (under Blockers & Issues) so a spec can be written later.
```

---

#### `XX-phase-documentation.md` (always the final phase)

```markdown
# Phase N: Documentation & References

**Status:** Not Started
**Depends On:** Phase N-1 (all implementation phases complete)
**Estimated Scope:** <number of spec/reference files to update>

---

## Objective

Update every reference document that describes systems modified by this feature so that
they accurately reflect the implemented state. The project must never have stale docs
that contradict the actual code.

This phase is only startable when **all preceding phases are marked Complete** in
`walkthrough.md`.

## Preconditions

- All implementation phases complete and verified
- No open compilation errors
- Feature verified working in the Unity Editor per the success criteria in `00-overview.md`

## Affected Files

| File | Action | What Changes |
|------|--------|--------------|
| `Docs/<NAME>_SPEC.md` | Modify | Update sections listed below |
| `CLAUDE.md` | Modify (if needed) | New key classes, patterns, or systems |
| `C:\Users\dsale\.claude\projects\D--Code-paradise-lost-basanos-v4\memory\MEMORY.md` | Modify (if needed) | New critical paths, known bugs, or key patterns |
| `Docs/plans/<plan-name>/walkthrough.md` | Modify | Final status update |

## Detailed Steps

### Step N.1: Update Spec Documents

For each `Docs/*_SPEC.md` identified in earlier phases, make the following updates:

> **How to fill this in during planning:** after Step 2 research, list each spec document
> that covers a system being changed, and enumerate the specific sections that will be
> affected. Do not leave these rows as placeholders — they must name actual sections.

| Spec Document | Sections to Update | Summary of Changes |
|---------------|--------------------|-------------------|
| `Docs/<NAME>_SPEC.md` | <e.g., "§3 Data Models, §4.2 Mesh Pipeline"> | <what specifically changed: new fields, new methods, changed behaviour> |

**For each row above:**
1. Open the spec document
2. Read the listed sections against the implemented code
3. Rewrite those sections to match the actual implementation
4. Add a `_Last updated: <date> (Phase N, <plan-name>)_` note at the top of each revised section

### Step N.2: Update CLAUDE.md (if applicable)

Check whether the implementation introduced any of the following that are not already
documented in `CLAUDE.md`:

- [ ] New key class added to the "Important Classes" table
- [ ] New editor window or menu item
- [ ] New singleton or global event
- [ ] New assembly or changed assembly dependency order
- [ ] New data storage location (new `.asset` file, new `SessionState` key, new JSON path)
- [ ] New rendering event or cache invalidation trigger
- [ ] New coordinate system or unit convention

If any box is checked, edit the relevant section of `CLAUDE.md` to include the new
information. Do not rewrite unrelated sections.

### Step N.3: Update MEMORY.md (if applicable)

Review `C:\Users\dsale\.claude\projects\D--Code-paradise-lost-basanos-v4\memory\MEMORY.md` and update it if the implementation:

- [ ] Introduced a new critical file path that future sessions will need to navigate to
- [ ] Introduced a known bug or workaround that should be tracked
- [ ] Established a new pattern used in multiple places (worth remembering for consistency)
- [ ] Completed or changed the status of active work listed under "Active Work / Plans"
- [ ] Invalidated an existing memory entry (e.g., a known bug was fixed)

Edit only the relevant entries. Do not add session-specific or speculative content.

### Step N.4: Mark Plan Complete

In `Docs/plans/<plan-name>/walkthrough.md`:
1. Set `**Current Phase:** Complete` in the header
2. Update the Phase Summary table: change Phase N status to `Done`
3. Add a Progress Log entry for today with:
   - What was updated in each doc
   - Any sections that were intentionally left unchanged and why
4. Update the "Spec Document Updates" tracking table: mark all rows `Updated`

## Unity-Specific Notes

No Unity Editor actions required. This phase is pure documentation editing.

## Verification

- Open each updated spec document and read the changed sections aloud against the
  actual code. They must agree.
- Confirm `CLAUDE.md` "Important Classes" table includes every new singleton or
  major class introduced by this plan.
- Confirm `MEMORY.md` "Active Work / Plans" no longer lists this plan as in-progress
  (or correctly reflects its new status).
- Confirm `walkthrough.md` shows all phases as `Done`.

## Rollback Plan

Documentation changes are text-only. Revert with `git checkout` on any file if an
update was incorrect.

## Walkthrough Update

After completing this phase, update `walkthrough.md` as described in Step N.4 above.
```

---

#### `walkthrough.md`

```markdown
# <Feature Name> - Implementation Walkthrough

> **This is a living document.** It MUST be updated after completing each phase.

**Started:** <today's date>
**Last Updated:** <today's date>
**Current Phase:** Planning Complete

---

## Phase Summary

| Phase | Name | Status | Plan Document |
|-------|------|--------|---------------|
| 0 | Planning | Done | [00-overview.md](./00-overview.md) |
| 1 | ... | Not Started | [01-phase-....md](./01-phase-....md) |
| 2 | ... | Not Started | [02-phase-....md](./02-phase-....md) |
| ... | ... | ... | ... |
| N | Documentation & References | Not Started | [NN-phase-documentation.md](./NN-phase-documentation.md) |

## Dependencies

```
Phase 1 (<name>)
    ↓
Phase 2 (<name>)
    ↓
...
```

Phases must be completed in order. Each phase must leave the project in a compilable state.

---

## Progress Log

### <today's date> - Planning Complete

**What was done:**
- Created implementation plan with X phases
- Analyzed current codebase: <list key files examined>
- Identified X affected files across Y assemblies

**Key decisions:**
- <list key architectural decisions made>

**Files created:**
- Docs/plans/<plan-name>/00-overview.md
- Docs/plans/<plan-name>/01-phase-<name>.md
- ...
- Docs/plans/<plan-name>/walkthrough.md (this file)

**Next steps:**
- Start Phase 1: <phase name>

---

## Implementation Notes

### Phase 1: <Phase Name>

**Status:** Not Started

<!--
Update after completing this phase:
- Date completed
- Files created/modified (actual, not planned)
- Any deviations from plan
- Issues encountered (compilation errors, serialization breaks, domain reload bugs)
-->

### Phase 2: <Phase Name>

**Status:** Not Started

<!-- Same template as above -->

...

---

## Key Decisions Log

| Date | Decision | Rationale |
|------|----------|-----------|
| <today> | <decision made during planning> | <why> |

---

## Blockers & Issues

| Date | Issue | Status | Resolution |
|------|-------|--------|------------|
| - | - | - | - |

---

## Deviations from Plan

| Date | Deviation | Reason |
|------|-----------|--------|
| - | - | - |

---

## Spec Document Updates

Track which spec documents need updating as phases complete. Each phase's "Spec Document Updates" section populates this table.

| Spec Document | Phase(s) That Affect It | Sections to Update | Status |
|---------------|------------------------|-------------------|--------|
| `Docs/<NAME>_SPEC.md` | Phase X | <sections> | Pending / Updated |

> Spec documents not yet updated are **stale** and should not be treated as authoritative for the sections listed above.

---

## References

- [00-overview.md](./00-overview.md)
- [01-phase-<name>.md](./01-phase-<name>.md)
- ...
```

---

## Quality Checklist (verify before finishing)

Before presenting the plan to the user, verify:

- [ ] Every affected file was **READ**, not guessed at
- [ ] Every class/method/field referenced includes file path and line number
- [ ] No assumptions were made — ambiguities were resolved with AskUserQuestion
- [ ] Each phase compiles independently (no dangling references)
- [ ] All new `[SerializeField]` fields are documented; existing `.asset` file breakage risk is noted
- [ ] Domain reload survival is addressed (SessionState, ScriptableObjects)
- [ ] `FeatureDataCache` invalidation requirements are specified per phase
- [ ] Event wiring (`OnResolutionChanged`, `OnTimeChanged`, `OnColorModeChanged`) is accounted for
- [ ] Deep-copy logic in `FeaturesManager` is updated if new driver data types are added
- [ ] Assembly reference graph remains acyclic
- [ ] Edge cases specific to this codebase are addressed:
  - Pentagon cells (12 icosahedron corners)
  - Empty CellCollections / features with no geometry
  - Features with no active drivers
  - Geological time boundary behavior
  - Resolution change behavior
- [ ] All `Docs/*_SPEC.md` documents covering systems this plan modifies have been identified — each relevant phase includes a **Spec Document Updates** section, and the walkthrough's "Spec Document Updates" table is pre-populated
- [ ] A final **Documentation & References** phase exists as the last numbered phase, with Step N.1 rows populated with actual spec document names and section names (not left as placeholders)
- [ ] `CLAUDE.md` impact is assessed in the Documentation phase: any new key classes, editor windows, singletons, events, or storage locations are listed
- [ ] `MEMORY.md` impact is assessed in the Documentation phase: any new critical file paths, known bugs, or active plan status changes are listed
- [ ] The walkthrough has placeholder sections for every phase
- [ ] ASCII diagrams show before/after structure where helpful
- [ ] No test files are written (project has no test suite)
- [ ] No auto-commits are created (per project policy)

---

## Final Output

After generating all files, present a summary to the user:
1. The plan folder path (`Docs/plans/<plan-name>/`)
2. Number of phases
3. List of all files created
4. Any open questions or decisions that need further input
5. Suggested next step (which phase to start with, and the command to invoke it)
