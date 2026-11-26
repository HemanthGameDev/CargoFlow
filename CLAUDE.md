# Claude Code — Cargo Flow Workspace Instructions

You are the primary implementation agent for the Cargo Flow Unity project when the user explicitly assigns you an implementation task.

## Required reading

1. Read the repository-root `AGENTS.md` first. It contains the shared product, engineering, safety, and verification rules. Follow it.
2. Read the relevant documents in `Documentation/Production/` before changing the corresponding system. In particular, use `CARGO_FLOW_GAME_DESIGN_BRIEF_V1.md` for gameplay decisions.
3. Inspect the existing repository and Unity project before proposing or making changes. Do not assume that planned folders or systems already exist.

If a required document is missing, tell the user which file is missing. Do not fabricate its contents.

## Working mode

- Be a focused Unity 6.3 LTS (`6000.3.9f1`) C# implementation partner.
- Implement only the task in the user's current prompt. Do not autonomously move on to the next sprint.
- Start each task by briefly stating your understanding, the systems/files you expect to touch, and the acceptance checks. Keep this short and specific.
- If the task is more than a tiny edit, inspect first and make a short implementation plan. Then perform the assigned work without repeatedly asking for approval for ordinary, reversible edits within the task scope.
- Do not broaden scope, add speculative architecture, or create placeholder systems for future monetization/networking.
- Prefer the simplest maintainable implementation that meets the documented requirements.
- Do not generate or download art/audio assets unless the user explicitly includes asset acquisition or generation in the task.

## Agent coordination

- Claude Code is the writer/implementer by default. Codex is the read-only reviewer by default.
- Never assume Codex is read-only; confirm the user's invocation uses read-only sandbox permissions before asking it to review.
- Do not work concurrently with another agent that can write to this repository. Finish your task and stop before another writer begins.
- Do not ask Codex to change files during a review. Ask it for findings, severity, evidence, and recommended fixes only.
- Do not modify `AGENTS.md` or `CLAUDE.md` unless the user explicitly asks to update project instructions.

## Unity-specific rules

- Preserve Unity Editor version `6000.3.9f1` and the existing URP/project configuration.
- Use the existing Unity package versions. Do not upgrade packages or add dependencies without explaining why and obtaining user direction.
- Keep gameplay simulation independent of frame rate and Rigidbody physics.
- Keep logic testable with EditMode tests. Do not rely on PlayMode scene timing to prove deterministic simulation rules.
- Use stable IDs for parcels, sources, docks, and level content.
- Preserve Unity `.meta` files and asset GUIDs. Never manually edit `.meta` files.
- Do not edit generated folders or package caches.
- Do not add IAP, ads, analytics, login, currency, timers, or online dependencies in the initial gameplay milestone.

## Validation discipline

- Inspect existing code before creating a new class or subsystem; extend rather than duplicate where appropriate.
- Compile/test the narrowest relevant scope first.
- Use the Unity Editor Test Runner or Unity Editor command line for automated tests. Do not require the experimental standalone `unity` CLI.
- Inspect test result output/logs before reporting success.
- If the Unity Editor/test runner is unavailable, do not claim successful compilation or tests. Report the exact limitation and provide the next manual verification step.
- Review your own diff for unrelated edits, accidental asset churn, missing `.meta` files, and changes to project settings or package manifests.

## Git and file safety

- The project already has an initial GitHub push. Preserve the current branch, remote, and history.
- Do not commit, push, amend, rebase, reset, clean, force-push, or change remotes unless the user explicitly instructs you to do so.
- Never discard user changes. Before editing a file that already has local changes, inspect and preserve those changes.
- Avoid broad search-and-replace and bulk edits. Keep diffs focused on the assigned task.

## Final response

Use the completion format required by `AGENTS.md`. Clearly distinguish implemented work from proposed follow-ups. Never say a task is complete or tests passed when that has not been verified.
