# Implementation Plans

This document defines the repository standard for an Implementation Plan: a self-contained design and execution document that a coding agent or human can follow to deliver a working feature, refactor, migration, tooling change, or documentation-backed cleanup in Basanos v4.

Treat the reader as a complete beginner to this repository. They may have only the current working tree plus the plan artifacts you provide. There is no memory of prior conversations, no hidden context, and no unwritten knowledge they can rely on safely.

## Terminology

- Use `Implementation Plan` as the human-facing name for this workflow in prompts, reviews, docs, and plan artifacts.
- Historical repository documents may still say `Plan`, `Refactor Plan`, or similar. Treat those as older names for the same general idea unless they are clearly post-hoc notes.
- In this repository, `walkthrough.md` means the execution journal that tracks live progress, blockers, deviations, and proof gathered during implementation.
- Files under `Docs/implementations/` are implementation notes or request writeups, not canonical Implementation Plans unless they explicitly say otherwise.

## Plan Placement

- All new Implementation Plans belong under `Docs/plans/<plan-folder>/`.
- Do not create new single-file plans in the repository root, directly under `Docs/`, or directly under `Docs/plans/`.
- Do not create new `Docs/refactor/` plan trees. Historical folders can remain for reference, but new work must use `Docs/plans/`.
- Short post-hoc notes, request summaries, or already-shipped implementation writeups may live under `Docs/implementations/`, but they do not replace a plan folder for work that still needs to be implemented or staged.

Folder naming is mandatory for new plans:

- Use `<plan-folder> = <dd>-<mm>-<planNumber>-<slug>`.
- `<dd>-<mm>` uses the current local day and month when the plan is created.
- `<planNumber>` is the next sequential number for that day inside `Docs/plans/`.
- `<slug>` is a short kebab-case summary of the work.

Example: the first plan created on April 15 for a new anchored trench workflow would be `15-04-1-anchor-boundary-walk`.

Legacy folders such as `0703-feature-tools-window` or `feature-tools-v2.1` are grandfathered in as historical artifacts. New work should not copy those older naming styles.

The expected on-disk shape for every new plan is:

- `Docs/plans/<plan-folder>/00-overview.md`
- `Docs/plans/<plan-folder>/walkthrough.md`
- `Docs/plans/<plan-folder>/01-phase-<name>.md`, `02-phase-<name>.md`, and so on for the full phase sequence

Keep supporting reference docs in the normal repository locations:

- root doctrine and durable agent guidance in `AGENTS.md`, `CLAUDE.md`, and `MEMORY.md`;
- feature and system specs in `Docs/*_SPEC.md`;
- guides in `Docs/*_GUIDE.md`;
- supplemental implementation notes in `Docs/implementations/`.

## Required Shape

Every new Implementation Plan must use the foldered shape. Single-file plans are legacy and are no longer valid for new work.

Each plan folder must contain, at minimum:

- `00-overview.md`
- `walkthrough.md`
- numbered phase files such as `01-phase-<name>.md`, `02-phase-<name>.md`, and so on, covering the full phase sequence

Phase count is not a vanity metric and should not be minimized for neatness. New plans should bias toward **more, smaller phases** when that reduces the amount of code, risk, and validation bundled into any one completion step. Do not default to 4 or 5 broad phases unless the work is genuinely that small.

Use additional files whenever they improve execution clarity:

- `NN-test-coverage.md` when test impact or coverage planning is a material part of the work;
- `NN-research-<topic>.md` when feasibility findings or source-backed defaults need to be preserved;
- other supporting artifacts only when they point back to the canonical plan and do not replace it.

Within the folder:

- `00-overview.md` is the canonical, self-contained Implementation Plan;
- `walkthrough.md` is the living execution journal;
- numbered phase files deepen execution detail for their phase.

Do not duplicate mutable phase status or day-by-day execution state in both `00-overview.md` and `walkthrough.md`.

## How To Use PLANS.md

When authoring an Implementation Plan, follow `PLANS.md` closely. Re-read source material until the plan is accurate, specific, and grounded in actual code.

For new work, the required order is:

1. Read `PLANS.md`.
2. Read `AGENTS.md`.
3. Read `CLAUDE.md`.
4. Read `MEMORY.md` if it exists and is relevant.
5. Read the relevant `Docs/*_SPEC.md`, `Docs/*_GUIDE.md`, existing plan folders, and implementation notes for the area you are changing.
6. Read the relevant code deeply enough to understand current behavior, ownership boundaries, serialization, event flow, and validation hooks.
7. Conduct the user interview.
8. Only then write or substantially revise the plan files.

Do not jump from a request to plan authoring after only a shallow scan of the repo. The user interview must be grounded in real code, real constraints, and real repository doctrine discovered during that research pass.

Before creating a new plan folder or heavily revising an existing plan for new work, stop after research and conduct a plan interview with the user. Do this before writing the plan, not after. The goal of the interview is to remove hidden assumptions about what should be built, how the work should be staged, what tradeoffs are acceptable, and what sort of artifact the user expects to receive.

Treat the interview as mandatory discovery, not a perfunctory confirmation. At minimum, cover:

- the user-visible outcome and who needs it;
- what is in scope, what is out of scope, and what must wait;
- the preferred rollout order or milestone order;
- constraints on architecture, ownership boundaries, assemblies, or files that must or must not be touched;
- validation expectations, including Unity editor walkthroughs, manual verification, visual inspection, and observability;
- migration, data compatibility, domain reload, deployment, rollback, and cleanup expectations;
- whether the user wants spikes, prototypes, or alternative options captured before commitment;
- any supporting artifacts beyond the required overview, walkthrough, and phase files.

If the first round of answers leaves meaningful ambiguity, ask follow-up questions before writing the plan. Meaningful ambiguity includes unclear acceptance criteria, uncertain geologic meaning, unresolved ownership boundaries, missing environment assumptions, unclear asset compatibility expectations, or uncertainty about the amount of detail the user wants.

If the user explicitly tells you to proceed with assumptions, record that instruction and convert the gaps into clearly labeled assumptions inside the plan rather than silently deciding them.

When implementing from an Implementation Plan, begin by re-reading the exact doctrine and reference files named in the plan before making edits. Treat this as a required execution step. If the code or plan conflicts with current doctrine, update the plan first, record the conflict in the `Decision Log`, and then implement the doctrine-aligned approach unless the user explicitly instructs otherwise.

When implementing from an Implementation Plan, do not stop to ask for "next steps" between milestones unless a real product decision, geological interpretation question, or hidden-risk tradeoff appears. Keep the canonical plan and the walkthrough up to date as the work evolves.

When researching a design with significant unknowns, use explicit spike or prototype phases that validate feasibility before the full design is committed.

## Requirements

NON-NEGOTIABLE REQUIREMENTS:

- Every Implementation Plan must be fully self-contained.
- Every Implementation Plan is a living document and must be revised as discoveries are made.
- Every Implementation Plan must enable a novice contributor to produce a working result end-to-end.
- Every Implementation Plan must define every term of art in plain language or avoid using it.
- Every assumption the plan relies on must be stated explicitly.
- Every plan must explain why the work matters from a user's or operator's perspective.
- Every plan must target demonstrably working behavior, not merely code edits.
- Plans must tell the truth about unfinished work. A phase is not complete while required cleanup, deletion, migration, or validation remains open.
- Plans must treat `AGENTS.md` annotation doctrine as a completion gate. If a phase changes production behavior, editor tooling, tests, debug utilities, or durable docs, the phase instructions and acceptance criteria must require accurate local commentary for the touched flow before completion can be claimed.
- Every plan must keep phase footprint small enough that each phase can be validated, resumed, or retried without dragging half the project with it.
- A walkthrough, progress note, or deviation log must never silently weaken the plan's original acceptance criteria. If scope or acceptance changes, update `00-overview.md`, the affected phase file, and the `Decision Log` together.

Purpose and intent come first. Begin by explaining, in a few sentences, why the work matters from a contributor, editor user, or simulation author perspective: what someone can do after the change that they could not do before, and how to see it working in Basanos.

### Annotation Doctrine In Plans

Every Implementation Plan must operationalize the `Annotation Comes First` section of `AGENTS.md`, not merely mention that `AGENTS.md` was read. The plan must tell the executor where commentary is expected, what the commentary must explain, and how to prove the touched scope is readable after implementation.

For `00-overview.md`, annotation requirements must appear in `Architecture Alignment`, `Plan of Work`, and `Validation and Acceptance` whenever the work changes behavior or interpretation. The overview must name the durable workflow, side-effect boundary, state owner, validation rule, projection assumption, geologic meaning, or sequencing constraint that future maintainers must understand.

For each numbered phase file, annotation is a phase-local deliverable. Phase instructions must require the executor to:

- identify every materially changed production, editor, test, debug, or documentation file before editing;
- preserve and improve existing XML doc comments, method summaries, numbered breadcrumbs, and local explanations near the touched flow;
- add or refresh commentary that explains ownership, ordering, units, tangent frame, geologic assumption, serialization rule, undo/redo behavior, cache invalidation, persistence path, projection assumption, visualization remapping, or validation rationale when those concerns are present;
- avoid comments that only narrate obvious syntax;
- re-read the touched scope before marking the phase complete and ask whether the next maintainer can understand the changed flow without the conversation, commit history, or call graph.

Plans must not allow a phase to be marked `complete` while annotation work remains open. If implementation reveals that a touched file needs commentary not anticipated by the plan, update the phase file, `00-overview.md` if the requirement affects the broader design, and `walkthrough.md` before claiming completion.

### Geological Doctrine In Plans

All Implementation Plans in this repository must respect the doctrine in `AGENTS.md`:

- Geologic numbers first. Prefer physical and geological units such as `km`, `km2`, `degrees`, `radians`, `cm/yr`, `Ma`, and `Myr`.
- If an algorithm must operate in cells, derive the cell-space value from a physical quantity and record the conversion close to the implementation plan and phase instructions.
- Research-backed defaults are preferred over UI-convenience defaults. If literature, internal guidance, or Apple Pie-derived reasoning informs a default, restate the actual number, range, and rationale inside the plan rather than requiring the next contributor to open an external link.
- Avoid false precision. A plainly stated geological heuristic is better than a precise-looking mesh-relative constant with no meaning.
- Resolution robustness is mandatory. Every new brush size, threshold, offset, falloff width, and distance-derived behavior must preserve the same geologic meaning as mesh resolution changes.
- Distinguish outer perimeters from holes, lakes, and interior seas when the behavior is meant to follow a continental rim or ocean-facing boundary.
- For boundary-following work, prefer ordered topological boundary walks over shortest-path shortcuts unless the user explicitly wants shortcut behavior.

### Unity And Runtime Doctrine In Plans

Implementation Plans for Basanos almost always touch Unity-specific concerns. When relevant, the plan must explicitly cover:

- serialization compatibility for `ScriptableObject` assets, `[SerializeField]`, and `[SerializeReference]` data;
- domain reload survival for editor state and tool state;
- `Undo.RecordObject`, `EditorUtility.SetDirty`, and asset persistence expectations for editor tooling;
- cache invalidation and event wiring, especially around `PlanetSettings.OnResolutionChanged`, `PlanetSettings.OnColorModeChanged`, and `Timeline.OnTimeChanged`;
- runtime versus editor assembly boundaries;
- topology-specific edge cases such as pentagon cells, empty cell collections, and boundary tracing assumptions.

## Canonical Content Requirements

The canonical plan in `00-overview.md` must include:

- `Purpose / Big Picture`
- `User Interview Summary`
- `Progress`
- `Surprises & Discoveries`
- `Decision Log`
- `Outcomes & Retrospective`
- `Context and Orientation`
- `Architecture Alignment`
- `Plan of Work`
- `Validation and Acceptance`
- `Idempotence and Recovery`
- `Interfaces and Dependencies`

Additional sections are encouraged when useful, including:

- `Problem Statement`
- `Current Behavior`
- `Proposed Solution`
- `Implementation Phases`
- `File Map`
- `Unity-Specific Concerns`
- `Geological Semantics and Units`
- `Resolution and Topology Notes`
- `Edge Cases & Considerations`
- `Risks & Mitigations`
- `Artifacts and Notes`

For work that changes defaults, thresholds, offsets, falloff widths, driver magnitudes, ages, timescales, brush sizes, or any other value with geological meaning, `00-overview.md` must also include:

- `Geological Semantics and Units`
- `Resolution Conversion Notes`

`Geological Semantics and Units` must explain the real-world meaning of each important number, the intended unit, the supported range if known, and why the chosen default is appropriate.

`Resolution Conversion Notes` must explain how any physically meaningful quantity is converted into cell-space or other mesh-relative implementation details, and where that conversion will live in code.

For migrations, cutovers, refactors, and layer-removal work, `00-overview.md` must also include:

- `Legacy Surface Inventory`
- `Removal and Cutover Rules`

`Legacy Surface Inventory` must enumerate every old seam, wrapper, adapter, helper, compatibility export, duplicate implementation, or deprecated file that the work touches. For each item, state:

- what it is and where it lives;
- whether it must be deleted, inlined, replaced, or explicitly retained;
- what user-approved reason justifies retention, if any;
- which phase removes or resolves it.

`Removal and Cutover Rules` must state the non-negotiable end state in plain language. Example: "This is a hard cutover. Old edge-feature wrappers must be deleted in the same change. A forwarding implementation does not count as completion."

The `User Interview Summary` section must capture the decisions, constraints, preferences, and unresolved questions surfaced during the interview that shaped the plan. If the user instructed the planner to proceed with assumptions, say so explicitly and list those assumptions in plain language.

The `Architecture Alignment` section must name the exact repository doctrine and reference files reviewed for the plan. In this repository that usually means some subset of:

- `AGENTS.md`
- `CLAUDE.md`
- `MEMORY.md`
- relevant `Docs/*_SPEC.md`
- relevant `Docs/*_GUIDE.md`
- relevant existing plan folders or implementation notes when they still matter

That section must summarize the rules that materially constrain the design and explain how the planned change obeys them. If a rule seems in tension with the requested work, surface that tension explicitly instead of silently working around it.

## Formatting

Format and envelope are simple and strict. When drafting an Implementation Plan inline in a response, present the canonical `00-overview.md` content as one fenced code block labeled `md`. Do not nest additional triple-backtick fences inside it; when you need to show commands, transcripts, diffs, or code, present them as indented blocks inside that single fence.

When writing the actual plan files to disk, omit the outer triple backticks.

Write in plain prose. Prefer sentences over tables and checklists unless the information becomes harder to follow without a compact structure. Checklists are permitted only in the `Progress` section, where they are mandatory. Historical plans in this repository are often table-heavy; treat that as legacy style, not the default for new plans.

Use Markdown headings with clear hierarchy. Leave a blank line after each heading. Keep the plan readable to someone scanning it in a text editor.

## Foldered Plan Rules

For every required plan folder:

- `00-overview.md` must stand on its own. A contributor should be able to implement from it even if the walkthrough and phase files disappear.
- `walkthrough.md` owns live phase completion state, current phase, blockers, deviations, and progress entries.
- `00-overview.md` may list phases, but it must not become a second live status tracker.
- Phase files must also stand on their own for execution. A contributor who starts from a numbered phase file must be able to complete that phase without hidden prerequisite knowledge.
- Every plan must use numbered phase files rather than compressing everything back into `00-overview.md`.
- Optional supporting files such as test coverage notes or research findings must point back to the canonical plan and not replace it.
- `00-overview.md` must make the doctrine review discoverable. A later contributor should not need to guess which repo documents govern the work.
- `walkthrough.md` is a journal, not a policy document. It may report deviations, but it must not redefine what done means by itself.
- If a deviation changes scope, acceptance, or required deletions, the plan is not coherent until `00-overview.md`, the relevant phase file, and the `Decision Log` are updated to match.
- Prefer splitting work into the smallest independently meaningful phases you can justify. If one phase would introduce contracts, migrate consumers, remove legacy paths, and do final validation all at once, it is probably too large and should be broken apart.

## Phase File Guidance

Treat numbered phase files as phase-local execution guides. They must be executable by someone who has not memorized the rest of the plan and may have little prior familiarity with the codebase.

Phase granularity matters. In this repository, a good phase usually has a narrow enough footprint that:

- its goal can be stated in one sentence without using "and then";
- its acceptance can be proven with a focused build, search, or editor walkthrough that mostly concerns that phase alone;
- its rollback or retry surface is limited to a small cluster of files or one coherent seam; and
- completion of the phase leaves the repository in a truthful, usable state even if later phases have not landed yet.

Do not compress work into a few oversized phases just because the high-level story has only a few chapters. Milestones can stay broad and narrative; phases should usually be finer-grained execution slices inside those milestones.

As a minimum quality bar, every numbered phase file should spell out:

- the phase-local goal;
- the inputs or assumptions it inherits from earlier phases;
- the exact file and module targets;
- the concrete deliverable or exit state expected by the end of the phase;
- the commands to run for the phase, if any;
- the observable acceptance signals;
- the retry or recovery guidance if the work stops halfway through.

Every numbered phase file must include a local orientation section that makes the phase independently navigable. That orientation must include:

- a plain-language summary of what this phase changes and why it exists;
- a glossary for any non-obvious terms used in the phase;
- a file map naming the exact repo paths the executor will read or edit in this phase;
- `Read This First` references to the exact docs, plan files, and code files that must be consulted before editing;
- a short explanation of how the named files relate to one another in this repository.

Every numbered phase file must also include phase-local doctrine checks:

- which repository docs must be re-read before editing;
- which touched flows require annotation under `AGENTS.md`, and what that annotation must explain;
- which geological, Unity, topology, or layering rules are most relevant to the phase;
- what concrete signs would indicate the phase is drifting into a forbidden direction.

Every numbered phase file must include annotation-specific completion checks when it changes code, tests, editor tools, debug utilities, or durable docs:

- `Annotation Targets`, naming the files, classes, methods, UI controls, validation fixtures, or local blocks whose comments or XML docs must be added, preserved, or refreshed;
- `Annotation Acceptance`, stating how the executor will verify that each materially changed flow explains the relevant ownership, sequencing, units, tangent frame, geologic meaning, side effects, cache refresh, projection rule, persistence rule, or manual validation rationale;
- a rule that phase completion is forbidden if any touched behavioral flow remains understandable only from the plan, walkthrough, conversation, commit history, or call graph.

When deciding whether to split a phase further, use these heuristics:

- split the phase if it touches more than one major ownership boundary, such as contracts plus consumers, runtime plus editor, or service introduction plus legacy deletion;
- split the phase if a human would struggle to say exactly what "done for this phase" means without listing multiple unrelated outcomes;
- split the phase if validation would need to prove several distinct behaviors rather than one coherent change;
- split the phase if failure halfway through would leave the repository in a confusing dual-path or partially migrated state that could have been isolated earlier.

It is acceptable, and often preferred, for a plan to have many small numbered phase files. A longer phase list is healthier than a shorter list that hides large completion footprints.

Examples of forbidden direction in this repository include:

- changing behavior while leaving the touched flow without the commentary required by `AGENTS.md`;
- introducing a resolution-relative default without recording its physical meaning;
- adding new serialized fields without describing asset compatibility or migration impact;
- choosing a shortest-path boundary approximation where ordered perimeter walking is the required behavior;
- moving code across assemblies in a way that breaks the established dependency order;
- marking a phase complete while the legacy path still exists as a wrapper or compatibility shim.

For migrations, cutovers, refactors, and layer-removal work, every numbered phase file must additionally include:

- `Legacy Targets In Scope`
- `Forbidden End State`
- `Proof Searches`

If any forbidden end state remains, the phase must stay open.

## Guidelines

Self-containment and plain language are paramount. If you introduce a phrase that is not ordinary English, define it immediately and tie it to the exact files or commands where the reader will encounter it.

Assume the executor is inexperienced and context-poor. Write so that an arbitrary contributor can pick up a single phase file, follow its references, and execute the work without hidden ownership rules or tribal knowledge.

Avoid common failure modes:

- Do not rely on undefined jargon.
- Do not describe only the letter of the feature so narrowly that the code compiles but does nothing useful.
- Do not outsource key decisions to the reader.
- Do not treat existing code as authoritative if it appears to conflict with current doctrine.
- Do not allow mesh-relative values to stand in for physical meaning without an explicit conversion note.
- Do not ignore pentagon behavior or boundary topology when the feature operates on the cell graph.

Anchor the plan with observable outcomes. State what the user can do after implementation, the exact windows or scenes to open if the work is editor-facing, the commands to run if tests exist, and the outputs or visuals they should see.

Specify repository context explicitly. Name files with full repository-relative paths, name functions and modules precisely, and describe where new files should be created.

Reference aggressively when explanation would otherwise become ambiguous. It is acceptable to say "read `Assets/Scripts/Runtime/Features/FeaturesManager.cs` and `Assets/Editor/Features/FeatureInspectorWindow/FeatureInspectorWindow.PolylineEditor.cs` before editing." It is not acceptable to assume the executor knows where the relevant feature system, topology helper, cache, or editor state lives.

Be idempotent and safe. Write the steps so they can be repeated without causing damage or drift. If a step can fail halfway, include how to retry safely. If a migration or destructive operation is necessary, spell out backups or fallback steps.

## Validation

Validation is not optional. Every plan must explain how to prove the change works.

For this repository, manual Unity validation is the required proof path. Basanos does not have a project-owned automated test harness, proof-script workflow, or Playwright-style UI validation system, and plans should not ask about them, assume them, or suggest them as ordinary follow-up work.

Validation and acceptance must include the exact command and working directory when command-line checks exist, plus exact Unity/editor walkthrough steps when manual verification is required. Phrase acceptance as behavior a human can observe, not as an internal implementation fact.

Validation instructions should name the exact Unity windows, inspectors, scene interactions, play mode checks, edit mode checks, logs, rendered visuals, and proof searches needed to demonstrate the change. Do not tell the reader to add automated tests, write proof scripts, or investigate future automation unless the user explicitly changes repository policy.

Examples of acceptable proof in this repository include:

- Unity compiles with no new errors in the touched area;
- a specific editor window opens and the new workflow behaves as described;
- a rendering change visibly affects a selected feature or edge path in the Scene View or Game View;
- a proof search shows that a removed wrapper or enum reference no longer exists.

If repository-wide validation is blocked by unrelated failures, the plan must still require focused proof for the touched area. "Full validation had unrelated errors" is not enough evidence for completion.

For migrations, refactors, and cleanup work, validation must prove both positive behavior and negative cleanup:

- behavioral checks that show the new path works;
- focused searches that show the old seam is gone;
- the exact leftovers, if any, that are still allowed and why.

## Milestones

Milestones are narrative, not bureaucracy. If you break the work into milestones, introduce each with a brief paragraph that describes the scope, what will exist at the end that did not exist before, the commands to run, and the acceptance you expect to observe. Progress and milestones are distinct: milestones tell the story, progress tracks granular work. Both must exist.

Each milestone must be independently verifiable and incrementally implement the overall goal of the plan.

A milestone may contain multiple numbered phases. Do not force phase count to match milestone count. When in doubt, keep milestones broad enough to explain the arc of the work and phases small enough to reduce completion footprint and risk.

## Living Plans And Design Decisions

- Implementation Plans are living documents. As you make key design decisions, update the plan to record both the decision and the reasoning behind it.
- Every Implementation Plan must contain and maintain a `Progress` section, a `Surprises & Discoveries` section, a `Decision Log`, and an `Outcomes & Retrospective` section.
- When implementation reveals unexpected behavior, performance tradeoffs, resolution issues, topology edge cases, or asset migration hazards, capture those observations in `Surprises & Discoveries` with concise evidence.
- If you change course mid-implementation, document why in the `Decision Log` and reflect the implications in `Progress`.
- At completion of a major task or the full plan, write an `Outcomes & Retrospective` entry summarizing what was achieved, what remains, and lessons learned.

## Completion Truthfulness

Use status words narrowly:

- `complete` means the stated exit conditions are actually satisfied;
- `partial` means some intended work landed, but required cleanup, deletion, or validation is still open;
- `blocked` means the plan cannot proceed without a user decision, prerequisite, or separate fix;
- `de-scoped` means the user explicitly changed scope, and the canonical plan was updated before completion was claimed.

Never use `complete` for "the new path exists, but the old path still exists too" unless the canonical plan explicitly called for a temporary dual-path state and named the retirement phase.

For any plan that removes or replaces an old architecture seam, a contributor must not mark the relevant phase complete until all of the following are true:

- the intended replacement path exists and is used by the migrated callers;
- the old seam is deleted, or its remaining ownership is explicitly listed as allowed in `Legacy Surface Inventory`;
- focused proof searches show no unexpected leftover call sites or compatibility exports;
- `Progress`, `Decision Log`, and `Outcomes & Retrospective` describe the same reality.

## Prototyping Milestones And Parallel Implementations

It is acceptable, and often encouraged, to include explicit prototype or spike phases when they de-risk a larger change. Keep prototypes additive and testable. Clearly label the scope as prototyping, describe how to run and observe the result, and state the criteria for promoting or discarding the prototype.

Parallel implementations are acceptable only when the canonical plan explicitly says they are temporary and explains:

- why the temporary dual-path state is necessary;
- what exact files, types, or exports are duplicated;
- what proof keeps the two paths behaviorally aligned;
- which later phase removes the old path.

Do not invent a temporary compatibility layer during implementation and then quietly normalize it in the walkthrough.

## Skeleton Of A Good Implementation Plan

    # <Short, action-oriented title>

    This document is the canonical Implementation Plan for this work. If this plan lives in a folder, `walkthrough.md` is the execution journal and must not replace the context here.

    This document must be maintained in accordance with `PLANS.md`.

    ## Purpose / Big Picture

    Explain what someone gains after this change and how they can observe it working in Basanos.

    ## User Interview Summary

    Summarize the user's goals, constraints, sequencing preferences, validation expectations, requested plan depth, and any unresolved questions. If the user asked the planner to proceed with assumptions, list those assumptions plainly.

    ## Progress

    Use a list with checkboxes to summarize granular steps. Every stopping point must be documented here.

    - [x] (2026-04-15 14:00 local) Example completed step.
    - [ ] Example incomplete step.
    - [ ] Example partially completed step (completed: X; remaining: Y).

    ## Surprises & Discoveries

    Record unexpected behaviors, topology edge cases, asset hazards, performance findings, or geometric insights. Include concise evidence.

    ## Decision Log

    Record every decision made while working on the plan:

    - Decision: ...
      Rationale: ...
      Date/Author: ...

    ## Outcomes & Retrospective

    Summarize outcomes, gaps, and lessons learned at major milestones or at completion.

    ## Context and Orientation

    Describe the current state relevant to this task as if the reader knows nothing. Name the key files and modules by full path. Define any non-obvious term you will use.

    ## Architecture Alignment

    List the exact repository doctrine and reference files reviewed for this plan, such as `AGENTS.md`, `CLAUDE.md`, `MEMORY.md`, and the relevant spec or guide docs. Summarize the rules from those documents that materially constrain the design, and explain how the plan obeys them. Include a specific annotation paragraph naming the touched workflows that must receive or preserve commentary under `AGENTS.md`.

    ## Geological Semantics and Units

    When the work introduces or changes geologically meaningful values, explain the meaning, units, default choices, ranges, and resolution-scaling strategy here.

    ## Unity-Specific Concerns

    When relevant, describe serialization, domain reload, undo/dirty handling, cache invalidation, event wiring, editor/runtime separation, and asset compatibility.

    ## Plan of Work

    Describe, in prose, the sequence of edits and additions. For each edit, name the file and location and what to insert or change. Keep it concrete. Include the annotation work alongside the behavioral work, so comments, XML docs, tooltips, assumptions panels, and validation breadcrumbs are implemented as part of the change rather than as optional cleanup.

    ## Validation and Acceptance

    Describe how to exercise the system and what to observe. Phrase acceptance as behavior, with specific inputs and outputs. Include a documentation/commentary review confirming that materially changed flows are understandable locally and that user-facing controls or scientific constants carry the explanations required by `AGENTS.md`.

    ## Idempotence and Recovery

    If steps can be repeated safely, say so. If a step is risky, provide a safe retry or rollback path.

    ## Interfaces and Dependencies

    Name the types, modules, events, assets, and commands that must exist at the end of the work.

Before marking a plan ready for implementation, verify that:

- a real user interview happened before plan authoring, unless the user explicitly declined and asked for assumption-driven planning;
- the interview answers were summarized in `User Interview Summary`;
- the relevant repository doctrine and reference files were read during planning;
- the `Architecture Alignment` section names them explicitly;
- the plan turns `AGENTS.md` annotation doctrine into concrete work items, not a generic reminder;
- each phase file tells the implementer which docs to re-read before editing;
- each phase file names `Annotation Targets` and `Annotation Acceptance` whenever the phase changes behavior, editor tools, tests, debug utilities, durable docs, UI controls, scientific constants, visualization, persistence, projection, serialization, undo/redo, cache invalidation, spherical math, or geologic assumptions;
- the plan captures geologic meaning and unit choices whenever numbers or defaults matter;
- the plan calls out serialization, cache, topology, or editor-state hazards whenever those areas are touched;
- migration or refactor plans include `Legacy Surface Inventory` and `Removal and Cutover Rules`;
- each relevant phase file names its `Forbidden End State` and `Proof Searches`;
- the walkthrough cannot truthfully mark a phase complete while any forbidden end state still exists.

## Revision Rule

When you revise a plan, update every affected section so the plan remains coherent. Do not patch one section and leave the rest stale.

## Legacy Note

Historical single-file plans, older folder names, and stale references to `Docs/refactor/` may remain in the repository. Treat them as archival context. New work should use the foldered shape under `Docs/plans/` described here.
