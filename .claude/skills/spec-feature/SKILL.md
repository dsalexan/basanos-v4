---
name: spec-feature
description: Create a comprehensive specification document for an existing feature or system in the Basanos v4 codebase. Covers architecture, data models, how it works, WHY it works that way, design rationale, data flows, integration points, good and bad usage examples, known issues, and extension guidelines. Output is a single authoritative reference document saved to Docs/.
disable-model-invocation: true
argument-hint: <system-name> [description or scope]
---

# Basanos v4 Feature Specification Generator

You are creating a **comprehensive specification document** for the existing system or feature described in `$ARGUMENTS`.

This document is a **reference artifact** — it describes what already exists. It is not a plan for future work. Its purpose is to be the authoritative answer to: "How does this system work, why does it work that way, and how do I use it correctly?"

---

## Core Principles

1. **DO NOT make assumptions.** If scope is ambiguous, which classes are "the system", or which behaviors to include, use AskUserQuestion before writing anything.
2. **Read everything.** Every class, method, and field you document must be read from actual source files. Never describe code you haven't read. Reference file paths and line numbers.
3. **Document the WHY, not just the WHAT.** For every major design decision, explain the rationale — why this approach over alternatives. If the code itself doesn't make the rationale clear, note that it is inferred or unknown.
4. **Good and bad examples are mandatory.** Every significant usage pattern must include a correct example and a common mistake or antipattern.
5. **Gotchas specific to this codebase are first-class content.** Domain reload, serialization, cache invalidation, pentagon cells, coordinate system mismatches — these must all be surfaced explicitly.

---

## Process

### Step 1: Parse Arguments

Extract from `$ARGUMENTS`:
- **System name** (used to name the output file): the first argument (e.g., `CellCollection`, `FeatureDataCache`, `KinematicsSystem`)
- **Scope / description**: everything after the name, OR if only a name was given, infer scope from the name and confirm with the user.

**Naming the output file:**
- Convert the system name to SCREAMING_SNAKE_CASE: `CellCollection` → `CELL_COLLECTION_SPEC.md`
- Multi-word names: `FeatureDataCache` → `FEATURE_DATA_CACHE_SPEC.md`, `kinematic drivers` → `KINEMATIC_DRIVERS_SPEC.md`
- Output path: `Docs/<NAME>_SPEC.md`

If `$ARGUMENTS` is empty or unclear, use AskUserQuestion to ask:
- What system, class, or feature group should be documented?
- What is the intended audience? (Contributor extending the system vs. consumer calling its API)
- Are there specific behaviors, edge cases, or areas of confusion that prompted this request?

### Step 2: Establish Scope

Before researching, use AskUserQuestion if ANY of the following apply:

- The system name refers to multiple distinct subsystems (e.g., "Rendering" could mean mesh generation, shader, color system, or all three)
- The system spans multiple assemblies and it's unclear which layers are in scope
- There's an obvious related system that may or may not be in scope (e.g., documenting `DriverData` — should `VelocityResolver` be included?)
- The system is in active flux (check `Docs/refactor/` and `Docs/plans/` — if an active plan exists, note it in the spec)

### Step 3: Deep Codebase Research

Before writing a single word of the spec, thoroughly explore the codebase. This step is not optional. The spec is only as good as the research.

**Read every file end-to-end** that is part of or closely related to the system. Focus on:

#### 3a. File & Assembly Structure

- Locate all source files: use Glob patterns like `**/<SystemName>*.cs`, `**/<namespace>/**/*.cs`
- Identify the assembly (`*.asmdef`) the system belongs to
- Map out every file that contributes to the system (partial classes, helper classes, interfaces)
- Note which files are editor-only vs runtime

#### 3b. Data Models

For every class/struct/enum in the system:
- Read ALL fields: types, names, default values, `[SerializeField]` / `[NonSerialized]` / `[SerializeReference]` attributes
- Read ALL public and internal methods: signatures, return types, parameters
- Read ALL properties
- Read `ISerializationCallbackReceiver` implementations: `OnBeforeSerialize` / `OnAfterDeserialize` — document exactly what they do and why
- Note any `[Flags]` enums and their composition patterns

#### 3c. Algorithms & Processing Pipelines

For every non-trivial method:
- Read the implementation completely
- Trace every call it makes into other systems
- Document the algorithm: step-by-step, with key data transformations called out
- Note computational complexity where relevant (O(n), O(1), etc.)

#### 3d. State & Lifecycle

- What state is held where? (`SessionState` for editor persistence, `ScriptableObject` assets for persistent data, in-memory fields for transient state)
- How does the system initialize? (`[InitializeOnLoadMethod]`, `OnEnable`, constructor, `Awake`, lazy singletons, `Builder.GetOrBuild`)
- What triggers destruction or cleanup?
- What state survives domain reload? What is lost?

#### 3e. Event System & Data Flow

- Identify every event this system fires (C# events, `UnityEvent`, `Action<>` callbacks)
- Identify every event this system subscribes to
- Trace the full cascade: what fires → what it triggers → what that triggers
- Map any `PlanetSettings.OnResolutionChanged`, `Timeline.OnTimeChanged`, `PlanetSettings.OnColorModeChanged` connections

#### 3f. Caching

- What data does this system cache?
- What are the cache keys?
- What invalidates the cache? Identify every call site that triggers invalidation.
- What is the cost of a cache miss?
- Are there stale-cache failure modes?

#### 3g. Coordinate Systems

If the system uses spatial data:
- Document which coordinate systems are used (normalized Double3, cell indices, face coordinates (face, i, j), tangent plane (E1, E2), geographic lat/lon, Mollweide 2D)
- Document where conversions happen and which utilities handle them
- Note any places where coordinate system confusion is a known risk

#### 3h. Unity-Specific Concerns

- Which fields use `[SerializeField]`? Are any `[SerializeReference]` for polymorphic types?
- Which `.asset` files store this system's data?
- Does adding a new field break existing `.asset` files? (Unity serialization forward/backward compatibility)
- Does the system use `Undo.RecordObject`? Where, and for what operations?
- Does the system call `EditorUtility.SetDirty`? When?
- Are there `SceneView.duringSceneGui` subscriptions?
- Does the system depend on `[InitializeOnLoad]` or `[InitializeOnLoadMethod]`?

#### 3i. Integration Points

For every other system this system calls or is called by:
- Document what is consumed (specific methods/events/properties)
- Document what is produced (what this system provides to callers)
- Note any tight coupling or singleton dependencies
- Note any assembly reference constraints (can only depend downward in the dependency graph)

#### 3j. Pentagon Cell Behavior

If the system processes cell topology:
- Does it handle the 12 pentagon cells correctly?
- Are there any special cases for pentagons vs hexagons?
- Document the behavior and whether it is correct, a known limitation, or a known bug

#### 3k. Related Documentation

Check these locations for existing context:
- `Docs/` — existing specs and guides
- `Docs/plans/` — active implementation plans
- `Docs/refactor/` — active refactors
- `CLAUDE.md` — project-level documentation
- Code comments (inline, XML doc comments)

Use Explore, Grep, Glob, and Read tools extensively. Do NOT proceed to writing until you have read every file in the system.

### Step 4: Clarify Before Writing

After research, use AskUserQuestion for ANY of these:
- You found behaviors that seem like bugs — confirm whether they are intentional
- Multiple interpretations of a design decision exist — ask which is correct
- A section of the system is clearly placeholder or incomplete — confirm whether to document as-is or note as unimplemented
- The audience for the doc is unclear (internal contributor? system consumer? future refactor?)
- You found significant deviation between what code does and what existing comments say

### Step 5: Generate the Specification Document

Create `Docs/<NAME>_SPEC.md` using the template below. Every section is mandatory unless explicitly marked optional. Do not omit sections — write "N/A — this system does not [X]" if truly not applicable, with a brief explanation.

---

## Output Document Template

```markdown
# <System Name> — Specification

> **Document status:** Current as of `<today's date>`
> **Codebase version:** Basanos v4
> **Primary assembly:** `<AssemblyName>`
> **Source files:** `<list of primary files>`
>
> **⚠️ Active plans that will make this spec stale:**
> <List any `Docs/plans/*/` or `Docs/refactor/` entries that touch this system, with a one-line note on what will change. Write "None" if no active plans affect this system.>
> When any listed plan completes a phase, the sections noted in that phase's "Spec Document Updates" table **must be revised** before this document is considered current again.

---

## Table of Contents

1. [Purpose & Overview](#1-purpose--overview)
2. [Architecture](#2-architecture)
3. [Data Models](#3-data-models)
4. [How It Works](#4-how-it-works)
5. [Why It Works This Way](#5-why-it-works-this-way)
6. [Data Flow & Events](#6-data-flow--events)
7. [Integration Points](#7-integration-points)
8. [Configuration](#8-configuration)
9. [Usage Guide](#9-usage-guide)
10. [Extension Guidelines](#10-extension-guidelines)
11. [Known Issues & Limitations](#11-known-issues--limitations)
12. [Performance Characteristics](#12-performance-characteristics)

---

## 1. Purpose & Overview

### 1.1 What This System Does

<2–4 paragraph description. Answer: what problem does this system solve? What is it responsible for? What are its primary outputs? Be concrete — name the specific features of the simulation it enables.>

### 1.2 What This System Is NOT

<Explicitly state what is out of scope. Common confusions or things the name implies but this system doesn't do. This is especially important for systems with broad names like "Rendering" or "Features".>

### 1.3 Relationship to the Simulation

<How does this system fit into the larger geological simulation? What breaks if this system is removed or disabled? What is the user-visible effect of this system?>

---

## 2. Architecture

### 2.1 File Structure

```
<path/to/system/>
├── <File.cs>           # <one-line purpose>
├── <File.cs>           # <one-line purpose>
└── <SubFolder/>
    └── <File.cs>       # <one-line purpose>
```

### 2.2 Assembly

**Assembly:** `<AssemblyName>` (`<path/to/Assembly.asmdef>`)
**Editor only:** <Yes/No>

**Dependencies (consumed by this assembly):**
- `<AssemblyName>` — <why this dependency exists>
- ...

**Dependents (assemblies that consume this one):**
- `<AssemblyName>` — <what they use from here>
- ...

**Assembly constraint notes:**
<Any restriction on what this assembly CAN reference. Note if adding a new reference would require careful review.>

### 2.3 Class Relationships

```
<ASCII diagram showing primary classes and their relationships>
<Use → for dependency/call, ◄─► for bidirectional, ─── for composition, ──◄ for inheritance>

Example:
FeatureToolsWindow
├── uses → FeaturesManager (singleton)
├── uses → InteractionController (scene component)
└── delegates to → FeatureOperations (static class)
         │
         └── reads/writes → Feature (data model)
                    ├── contains → DriverData (polymorphic)
                    └── cached by → FeatureDataCache
```

### 2.4 Partial Class Organization

<If the system uses partial classes, document each file's responsibility in a table.>

| File | Responsibility |
|------|----------------|
| `<File.cs>` | <what this partial handles> |
| ... | ... |

---

## 3. Data Models

<For every significant class, struct, and enum. Include the actual signature as it exists in code. Quote directly from the source — do not paraphrase field names or types.>

### 3.1 `<ClassName>` — `<file path>`

**Type:** `class` / `struct` / `abstract class` / `enum` / `interface`
**Namespace:** `<Namespace>`
**Serializable:** Yes/No (`[Serializable]` attribute present)

#### Fields

| Field | Type | Serialized | Default | Description |
|-------|------|------------|---------|-------------|
| `<fieldName>` | `<Type>` | `[SerializeField]` / `[NonSerialized]` / N/A | `<value or "none">` | <what it stores and why> |

#### Properties

| Property | Type | Get/Set | Description |
|----------|------|---------|-------------|
| `<PropertyName>` | `<Type>` | `{ get; }` / `{ get; set; }` | <what it exposes> |

#### Methods

| Method | Signature | Description |
|--------|-----------|-------------|
| `<MethodName>` | `<ReturnType> <Name>(<params>)` | <what it does> |

#### Serialization Callbacks

<If `ISerializationCallbackReceiver` is implemented, document exactly what OnBeforeSerialize and OnAfterDeserialize do and why. Incorrect understanding of this is a common source of bugs.>

```csharp
// OnBeforeSerialize: <what runs, what state is flattened, why>

// OnAfterDeserialize: <what runs, what state is reconstructed, why>
```

#### Design Notes

<For this specific class: what design decisions are embedded in its shape? Why are certain fields NonSerialized? Why does this exist as a separate class rather than being inlined elsewhere?>

---

<Repeat Section 3.X for every significant type in the system.>

---

## 4. How It Works

<For every significant operation, algorithm, or pipeline this system implements. Be specific. Quote actual code where it clarifies the behavior. Use numbered steps and ASCII diagrams for complex flows.>

### 4.1 `<Operation Name>`

**Triggered by:** <what causes this operation to run>
**Entry point:** `<ClassName.MethodName>` (`<file>:<line>`)

<Step-by-step description of what happens, including:>
- What inputs are consumed
- What decisions are made and why
- What sub-operations are delegated
- What outputs are produced
- What side effects occur (events fired, caches invalidated, assets dirtied, etc.)

```
<algorithm pseudocode or ASCII step diagram>
```

**Key invariants:** <what must be true before/during/after this operation>

**What can go wrong:** <conditions under which this operation fails, degrades, or produces incorrect output>

---

<Repeat Section 4.X for every significant operation.>

---

## 5. Why It Works This Way

<This is the most important section that most specs omit. For every major design decision, explain the rationale. If the rationale is unknown or inferred, say so explicitly.>

### 5.1 `<Design Decision>`

**Decision:** <what was chosen>
**Alternatives considered:** <what else could have been done>
**Rationale:** <why this choice was made — cost, complexity, Unity constraints, simulation requirements, historical reasons>
**Tradeoffs:** <what this approach costs — performance, flexibility, maintainability>
**When to revisit:** <conditions under which this decision should be reconsidered>

---

<Repeat Section 5.X for every significant design decision. Minimum 3 decisions. Aim for 5–8.>

---

## 6. Data Flow & Events

### 6.1 Events Produced

<Every event this system fires, who can subscribe, and what payload is delivered.>

| Event | Type/Signature | When Fired | Payload Meaning |
|-------|---------------|------------|-----------------|
| `<EventName>` | `Action<T>` / `UnityEvent` | <when> | <what each parameter means> |

### 6.2 Events Consumed

<Every event this system subscribes to, where it subscribes, and what it does in response.>

| Event Source | Event | Subscribed In | Response |
|-------------|-------|--------------|----------|
| `<ClassName>` | `<EventName>` | `<method where sub happens>` | <what this system does> |

### 6.3 Update Cascade

<The full end-to-end chain from user action to visual result. Use an ASCII diagram.>

```
<Trigger: e.g., "User moves Timeline slider">
    │
    ▼
<System A fires event X>
    │
    ├──► <System B responds: does Y>
    │         │
    │         └──► <System C responds: does Z>
    │
    └──► <System D responds: does W>
              │
              └──► <Visual result>
```

### 6.4 Initialization Sequence

<In what order does this system come online? What must exist before it can initialize? What happens if dependencies aren't ready?>

```
<Assembly reload / domain reload / scene load>
    │
    ▼
[InitializeOnLoadMethod] or OnEnable or Awake
    │
    ├── <Step 1: what is set up>
    ├── <Step 2: ...>
    └── <Step 3: ...>
```

---

## 7. Integration Points

### 7.1 Systems This Depends On

<What other systems does this system call into? Document the exact API surface consumed.>

| System | What Is Used | Why |
|--------|-------------|-----|
| `<ClassName>` | `<method/property/event>` | <why this system needs it> |

### 7.2 Systems That Depend On This

<What other systems consume this system's API?>

| System | What It Uses | Purpose |
|--------|-------------|---------|
| `<ClassName>` | `<method/property/event>` | <what the consumer does with it> |

### 7.3 Singleton & Global State Dependencies

<Document every singleton or global state access. These are coupling points that affect testability and reload safety.>

| Global | Access Pattern | Risk |
|--------|---------------|------|
| `FeaturesManager.Instance` | <where accessed, why> | <what breaks if null> |
| `PlanetSettings` (singleton ScriptableObject) | ... | ... |
| `Timeline.Instance` | ... | ... |

---

## 8. Configuration

<How is this system configured? What assets, settings, or fields control its behavior?>

### 8.1 <Settings Class or Asset>

**Type:** ScriptableObject / serialized field on MonoBehaviour / compile-time constant
**Asset path:** `<Assets/Settings/....asset>` (if applicable)

| Setting | Type | Default | Effect |
|---------|------|---------|--------|
| `<FieldName>` | `<Type>` | `<value>` | <what changes when this is modified> |

### 8.2 How Configuration Is Applied

<Is it applied immediately on change? Requires a manual apply? Cached until resolution change? Document the mechanism.>

---

## 9. Usage Guide

<Concrete, working examples for every significant use case. Every example must include:>
<- The GOOD version (correct usage with explanation of why it's right)>
<- The BAD version (common mistake or antipattern with explanation of why it fails)>

### 9.1 <Use Case Name>

**When to use this:** <the scenario where this is the right approach>

#### Good Example: <Brief label>

```csharp
// Context: <what situation this is for>
// Why this is correct: <explanation>

<code>
```

#### Bad Example: <Brief label — what the mistake is>

```csharp
// DO NOT do this because: <specific failure mode>
// Common mistake: <why developers reach for this>

<code showing the antipattern>
```

**Why the bad example fails:** <detailed explanation of the failure — not just "it's wrong" but what specifically breaks, when, and what the symptom is>

---

<Repeat Section 9.X for every significant use case. Minimum 3 use cases.>

### 9.N Gotchas & Common Mistakes

<A consolidated list of traps specific to this system and this codebase.>

| Gotcha | Symptom | Root Cause | Fix |
|--------|---------|-----------|-----|
| <description> | <what the developer sees> | <why it happens> | <how to avoid or fix it> |

**Codebase-specific traps to cover (as applicable):**
- Domain reload: state that looks valid but is actually stale after assembly reload
- Resolution change: caches that become invalid when resolution changes but aren't properly invalidated
- Pentagon cells: the 12 icosahedron corner cells that have 5 neighbors instead of 6
- Serialization order: `OnAfterDeserialize` is called before `Children` list is built
- `[SerializeReference]` polymorphism: Unity-specific behavior when serializing abstract types
- Coordinate system mismatch: passing geographic coords where cartesian Double3 is expected
- `SceneView.RepaintAll()` vs `Repaint()`: which context each is needed in
- `EditorApplication.delayCall`: when to defer collection modification

---

## 10. Extension Guidelines

<How to extend this system. Every section must include a complete, working, step-by-step guide with specific file paths.>

### 10.1 How to Add a New <Type/Subclass/Mode>

<Step-by-step. For each step: file, line or location, exact change needed, and why that change is necessary.>

1. **Add to `<Enum>` in `<file>`:**
   ```csharp
   // Current (line N):
   public enum <Enum> { A, B, C }

   // Change to:
   public enum <Enum> { A, B, C, NewValue }
   ```

2. **Update `<switch/method>` in `<file>:<line>`:**
   ```csharp
   // Add this case:
   case <Enum>.NewValue:
       return <result>;
   ```

3. <...more steps...>

**What will break if you skip step N:** <concrete failure mode>

**What does NOT need to change:** <call out what the system handles automatically, to prevent over-engineering>

---

<Repeat Section 10.X for every common extension scenario.>

---

## 11. Known Issues & Limitations

<Be honest. Document bugs, missing features, and intentional limitations. Future contributors will save hours if this section is thorough.>

### 11.1 Bugs & Incorrect Behavior

| Issue | Location | Trigger Condition | Symptom | Workaround |
|-------|----------|------------------|---------|------------|
| <description> | `<file>:<line>` | <when it happens> | <what the user/developer sees> | <temporary fix or mitigation> |

### 11.2 Intentional Limitations

| Limitation | Reason | Impact |
|------------|--------|--------|
| <what is not supported> | <why this was not implemented> | <what cannot be done as a result> |

### 11.3 Technical Debt

| Debt Item | Location | Description | Risk If Unaddressed |
|-----------|----------|-------------|---------------------|
| <item> | `<file>` | <what the issue is> | <what could go wrong if left> |

---

## 12. Performance Characteristics

<Document the computational cost of every significant operation. This helps contributors understand where optimizations matter and where they don't.>

### 12.1 Operation Costs

| Operation | Complexity | Notes |
|-----------|------------|-------|
| `<MethodName>` | `O(<n>)` where n = <what n is> | <caveats, dominant cost factors> |

### 12.2 Caching Behavior

| Cache | Key | Miss Cost | Invalidation Trigger | Invalidation Scope |
|-------|-----|-----------|---------------------|-------------------|
| `<cacheField>` | `<what determines cache entry>` | `O(<cost>)` | <what triggers invalidation> | <one entry / full reset> |

### 12.3 Memory Profile

<What objects does this system keep alive? Are there GC pressure concerns? Any known allocation hotspots?>

### 12.4 Editor vs Runtime

<Is performance different in Editor vs Play Mode? Are there Editor-only code paths that would not exist at runtime?>

---

*Generated by `/spec-feature`. Last verified against codebase: `<today's date>`.*
```

---

## Quality Checklist (verify before writing the final document)

Before writing any section of the spec, confirm:

- [ ] Every class documented was **READ** end-to-end from the actual source file — no summarizing without reading
- [ ] Every method/field reference includes **file path and approximate line number**
- [ ] Every `[SerializeField]`, `[NonSerialized]`, `[SerializeReference]` attribute is noted and its purpose explained
- [ ] **Serialization callbacks** (`OnBeforeSerialize`/`OnAfterDeserialize`) are fully documented
- [ ] All **events** (produced and consumed) are listed with signatures and payload meaning
- [ ] The **full update cascade** is traced from user action to final visual output
- [ ] **Domain reload behavior** is addressed — what state survives, what is rebuilt, what is lost
- [ ] **Cache invalidation** is fully mapped — every call site that invalidates, every miss cost
- [ ] **Pentagon cells** (the 12 icosahedron corners with 5 neighbors) — behavior is documented if the system touches topology
- [ ] **Coordinate system usage** is documented — which systems use Double3 vs cell index vs face coords vs tangent plane
- [ ] **Assembly constraints** are noted — what this assembly cannot reference and why
- [ ] No assumptions were made — ambiguities resolved with AskUserQuestion
- [ ] **Good examples** for every use case are complete and runnable
- [ ] **Bad examples** explain specifically what breaks and when — not just "don't do this"
- [ ] **Gotchas table** covers domain reload, pentagon cells, coordinate mismatches, deferred calls, and serialization as applicable
- [ ] **Design rationale** section has ≥ 3 decisions documented with alternatives and tradeoffs
- [ ] **Known issues** section is honest — bugs and limitations are not omitted
- [ ] Existing related documentation in `Docs/` was checked and cross-referenced
- [ ] Active plans in `Docs/plans/` and `Docs/refactor/` were checked — if the system is in active change, a prominent warning note is added at the top of the document
- [ ] No test files are written (project has no test suite)
- [ ] No auto-commits are created (per project policy)

---

## Final Output

After generating the spec, present a summary to the user:

1. The document path (`Docs/<NAME>_SPEC.md`)
2. Total sections written and approximate word/line count
3. Any open questions or behaviors that remain unclear and should be verified
4. Any active plans or refactors found in `Docs/` that affect this system's documented behavior
5. Suggested follow-up: sections that would benefit from expansion after a code-reading session, or areas where the user's domain knowledge should be used to fill in rationale the code alone doesn't reveal
6. **Spec registration reminder:** For every active plan listed in the document header, remind the user to add this spec to that plan's "Spec Document Updates" tracking table in its `walkthrough.md` — so implementers know to update this spec when they complete affected phases.
