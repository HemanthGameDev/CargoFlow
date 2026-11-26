# Cargo Flow — Agent Instructions

These instructions apply to every coding agent working in this repository. This file is the shared engineering contract. `CLAUDE.md` adds Claude Code-specific workflow instructions; it must not override the rules here.

## 1. Project identity

- Project: **Cargo Flow**
- Engine: **Unity 6.3 LTS — Editor version `6000.3.9f1`**
- Project root: `D:\CargoFlow`
- Initial target: Android, portrait orientation
- Primary implementation language: C#
- Current production priority: Cargo Flow only. Do not start Gravity Grid or unrelated projects in this repository.
- The initial project commit has already been pushed to GitHub. Preserve the existing repository and history.

Do not upgrade Unity, packages, render pipeline, or project settings unless the user explicitly requests it.

## 2. Source of truth and document order

Before making a gameplay, architecture, content, visual, or commercial decision, inspect the relevant project documents in `Documentation/Production/`.

Use these documents as the primary references when present:

1. `CARGO_FLOW_GAME_DESIGN_BRIEF_V1.md` — authoritative game rules, MVP scope, UI, and acceptance criteria.
2. `CARGOFLOW_COMMERCIAL_PRODUCTION_STRATEGY_NOV_26_2026.md` — production priorities and commercial boundaries.
3. `CARGOFLOW_1000_LEVEL_CONTENT_PIPELINE_V1.md` — level data, editor, validation, and content pipeline.
4. `CARGO_FLOW_PROTOTYPE_VISUAL_AUDIT_NOV_20_2026.md` — findings from the existing prototype; distinguish observed facts from unverified areas.
5. `GOOGLE_PLAY_IAP_COMPLIANCE_CARGOFLOW_NOV_26_2026.md` — store and billing constraints; do not implement billing during the first gameplay milestone.
6. `CARGOFLOW_CLAUDE_CODE_CODEX_UNITY_CLI_WORKFLOW_V1.md` — agent and test workflow.

If a referenced document is missing, report that clearly. Do not silently invent its contents or replace it with assumptions. If documents conflict, stop and identify the conflict instead of choosing silently.

## 3. Product definition

Cargo Flow is an original logistics and route-planning puzzle. The player configures a conveyor network in **Plan**, starts a deterministic simulation in **Run**, and sees a clear **Resolve** result. Parcels must reach destination docks matching their destination IDs.

MVP components:
- Straight conveyor belt
- Corner conveyor belt
- Destination-aware sorter
- Parcel source and destination dock

Core UX:
- Plan: place/edit routes; Undo and Reset are available.
- Run: simulate the configured network; Pause and Stop are available.
- Resolve: show a clear win or explainable failure.
- Stopping a run returns to Plan, restores original parcel positions, and preserves route edits.

The early game uses a logical grid. Standard planned grid size is 7×7; an introductory level may use a smaller board. A level is data loaded into a reusable gameplay scene, not a separate scene per level.

## 4. Gameplay rules that must remain deterministic

- Use a discrete, tick-based simulation. Do not use Rigidbody physics or frame-rate-dependent movement for parcel routing.
- A parcel advances at most one logical cell per simulation tick.
- Process parcels in a stable order using their stable Parcel IDs.
- Resolve movement from a snapshot of cell occupancy at the start of the tick.
- A target cell can be claimed by at most one parcel in a tick.
- Occupied cells block movement according to the documented rules; waiting behind another parcel is normal and is not itself a failure.
- A parcel is delivered only by a dock whose destination ID matches the parcel's destination ID.
- Wrong dock, missing route, deadlock, or a repeated full simulation state must produce an understandable failure reason, according to the design brief.
- The level is won when every parcel is delivered.
- Never use colour alone to identify a destination. Use a readable glyph and/or label alongside colour.

Do not subtly change these rules while refactoring. Add or update tests when changing simulation behavior.

## 5. Architecture principles

- Keep level content data-driven with ScriptableObject level definitions and stable IDs.
- Use one reusable Gameplay scene that loads a level definition.
- Separate pure simulation/domain logic from Unity presentation wherever practical.
- Keep simulation state explicit and deterministic so it can be unit-tested without scene timing.
- Keep UI, input, level loading, simulation, and presentation responsibilities separated; avoid a monolithic `GameManager`.
- Prefer small, understandable classes and focused interfaces over speculative frameworks.
- Avoid adding dependencies for functionality that can be implemented cleanly with the existing Unity project.
- Do not introduce online services, accounts, analytics, ads, IAP, currencies, energy, or timers into the first gameplay logic milestone.
- Do not create one Unity scene per level. Levels are data.

Suggested game-owned content root: `Assets/_Game/CargoFlow/`. Keep third-party assets clearly separated (for example, `Assets/ThirdParty/`) and retain required license notices.

## 6. Level content and validation

Every level must have stable IDs and pass validation before it is considered usable. The planned pipeline includes:

1. Structural validation: dimensions, bounds, unique IDs, overlaps, and capacity.
2. Route validation: ports, sorter mapping, and piece inventory.
3. Intended-solution replay through the actual runtime simulation.
4. Automated regression replay for released levels.
5. Human playtesting for clarity, difficulty, and fun.

A generated or editor-authored level is only a candidate until it passes the same validation. Automated checks cannot decide whether a level is enjoyable.

For the documented Level 01 greybox, preserve these known coordinates and IDs unless the user changes the brief:
- 5×5 board
- Source A at `(0,2)`, output East
- Build cells at `(1,2)`, `(2,2)`, `(3,2)`
- Dock A at `(4,2)`, ID `DEPOT_A`, accepts from West
- Parcel ID `PARCEL_001`, destination `DEPOT_A`
- Straight-belt inventory: 3

Do not bake these Level 01 values into general simulation code.

## 7. Code and Unity project standards

- Follow the existing repository's naming, folder, assembly-definition, and formatting conventions where they exist.
- Use clear C# names, explicit access modifiers, serialized private fields for Inspector data, and `[SerializeField]` rather than making fields public only for Inspector access.
- Avoid unnecessary `Update()` polling, `FindObjectOfType`/global scene searches, hidden static state, and runtime allocations in tight simulation loops.
- Keep public APIs small and validate external data at boundaries.
- Use stable IDs for content references; do not rely on array order or display names as identity.
- Do not hand-edit generated files, package caches, `Library/`, `Temp/`, `Obj/`, or build output.
- Do not modify `.meta` files manually. Preserve GUIDs when moving or renaming Unity assets.
- Do not edit `Packages/manifest.json`, `Packages/packages-lock.json`, `ProjectSettings/`, input settings, or render-pipeline settings unless required by the assigned task and explicitly surfaced in the task summary.
- Avoid adding packages unless the task needs them. Explain the reason and compatibility before adding one.

## 8. Tests and verification

- Add EditMode/unit tests for deterministic logic, level validation, routing, sorter behavior, delivery rules, and failure conditions.
- Add regression tests for every bug fixed in the simulation.
- Run the narrowest relevant tests first, then the broader applicable test suite.
- Use the Unity Editor command-line Test Runner for automated tests. Do not make the experimental standalone `unity` CLI a project dependency.
- Do not claim tests passed unless the test process completed and its result file/log was inspected.
- If Unity is unavailable or a test cannot run, report the exact blocker and what remains unverified.
- Do not add `-quit` to the documented Unity Test Runner invocation.

## 9. Assets, licensing, and visual identity

The intended visual identity is a cozy miniature parcel depot/workshop: warm cream, sage/olive, muted teal/slate, painted-metal conveyors, cardboard parcels, paper labels, gentle shadows, and a fixed orthographic three-quarter camera.

- Create an original identity. Do not copy another game's artwork, UI layout, icons, level compositions, or branding.
- A free download is not automatically CC0 and is not automatically safe for commercial use.
- Check the exact source license and preserve attribution/license files where required.
- Do not import an entire asset pack into the project without curation.
- Treat research shortlist entries as candidates, not as downloaded, tested, or approved assets.
- Prefer light, mobile-friendly assets and effects. Avoid expensive effects or dependencies without a measured need.

## 10. Scope control and agent safety

- Work only on the task explicitly assigned by the user.
- Do not begin the next milestone automatically after finishing one.
- Before editing, inspect the current project and report the files/systems that will be affected.
- Keep changes small, focused, and reviewable. Do not reformat or rewrite unrelated files.
- Do not delete, overwrite, move, or bulk-rename project content unless the task explicitly requires it.
- Do not run destructive shell commands, alter Git history, force-push, change remotes, or push to GitHub without the user's explicit approval.
- Do not commit unless the user explicitly asks for a commit.
- Never place secrets, credentials, API keys, or personal tokens in the repository.
- If a requirement is unclear or conflicts with the design documents, stop and ask one focused question or report the ambiguity; do not invent a product decision.

## 11. Completion report format

At the end of every assigned task, provide:

1. **Implemented:** concise list of actual changes.
2. **Files changed:** exact paths.
3. **Verification:** tests run and real results, or why they could not run.
4. **Inspector/manual steps:** any Unity Editor actions still required.
5. **Risks or follow-ups:** only concrete outstanding items.
6. **Git status:** changed/untracked files; do not commit or push unless asked.

A task is not complete merely because code was written. Report what was actually verified.
