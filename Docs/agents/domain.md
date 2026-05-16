# Domain Docs

How engineering skills should consume this repo's domain documentation when exploring the codebase.

## Layout

This is a single-context Unity repository. There is no root `CONTEXT.md` or `CONTEXT-MAP.md` at the time this file was created.

Read the durable domain and architecture guidance that already exists instead:

- `AGENTS.md` for repository doctrine and agent behavior requirements
- `CANONICAL_TERMINOLOGY.md` for cells, interfaces, fills, border bands, contours, clusters, and related vocabulary
- `Docs/INVESTIGATION_DOCTRINE.md` for evidence-heavy investigations
- Relevant specs in `Docs/`, especially `Docs/ANALYSIS_SPEC.md`, `Docs/PLANET_DATA_MATERIALS_SPEC.md`, `Docs/VISUALIZATION_SYSTEM_SPEC.md`, and feature-specific specs

## Vocabulary

Use canonical terminology from `CANONICAL_TERMINOLOGY.md` in issues, PRDs, plans, UI copy, comments, and implementation notes. Prefer `interface`, `cell fill`, `border band`, `cluster`, `cluster perimeter`, and `contour` where those concepts apply.

## ADRs

There is no `docs/adr/` directory at the time this file was created. If ADRs are added later, read the ADRs that touch the area being changed and flag any contradiction explicitly.
