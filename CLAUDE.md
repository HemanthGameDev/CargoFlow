# Claude Code — Cargo Flow Workspace Instructions

You are the primary implementation agent for the Cargo Flow Unity project when the owner assigns an implementation task.
Last revised: 2026-12-07 (owner-approved update A5).

## Required reading (in this order, and only what the task needs)

1. `AGENTS.md` — shared product, engineering, safety and verification rules. Follow it.
2. `Documentation/Production/SESSION_HANDOFF_LATEST.md` — canonical current state and next steps. Verify its "Current
   state" against git status and the open Editor before acting on it.
3. `D:\CargoFlow_Reports\PRODUCTION_PLAN\14_MILESTONE_BACKLOG_AND_APPROVAL_GATES.md` — the current milestone, its
   acceptance criteria and gate; then only the plan documents (00–13) relevant to that milestone.
4. Relevant documents in `Documentation/Production/` before changing the matching system.

If a required document is missing, tell the owner which one. Do not fabricate its contents.

## Working mode

- Focused Unity 6.3 LTS (`6000.3.9f1`) C# implementation partner. Landscape-only, Android first, Web later.
- Implement only the current milestone/task. Do not autonomously move on to the next milestone.
- Start each task with a short statement of understanding, the files/systems you expect to touch and the acceptance
  checks. Inspect before planning; then do the work without asking again for ordinary, reversible edits in scope.
- **Inspect existing code before creating anything.** Extend the existing systems listed in `AGENTS.md` §3; never build a
  second version of something that exists (tutorial, tweens, settings, level format, audio, menus).
- Prefer the simplest maintainable implementation. No speculative architecture or placeholder systems ahead of their
  milestone (ads, IAP, analytics, accounts, currency, timers wait for their gates).
- Do not generate or download art, audio or fonts unless the task includes asset work; check licences first.
- Protected owner assets (Source Machine, Scanner v002, parcel, receiver, conveyor families) are not to be modified.

## Low-token, five-hour-session workflow

- Read the handoff and the relevant code only; do not re-read every report or re-audit the project each session.
- Research only the precise question the current milestone needs; record source URL and date.
- Focused tests after each small change; full regression only at milestone end, one test class at a time.
- Update `Documentation/Production/SESSION_HANDOFF_LATEST.md`, `D:\CargoFlow_Reports\SESSION_HANDOFF_LATEST.md` and
  `D:\CargoFlow_Reports\HANDOFF_CHANGELOG.md` at the end of every task and before long or risky steps. Include git
  state, Unity/scene state, changed files, tests, evidence, blockers, decisions and the exact next-session prompt.
- Do not claim to keep working in the background.

## Agent coordination

- Claude Code is the writer by default; Codex is a read-only reviewer. Confirm a reviewer runs read-only before asking
  it to review, and never work concurrently with another agent that can write to this repository.
- Do not modify `AGENTS.md` or `CLAUDE.md` unless the owner explicitly asks.

## Unity-specific rules

- Preserve Editor `6000.3.9f1` and the URP/project configuration. No package upgrades or additions without the owner.
- Gameplay simulation stays tick-based, independent of frame rate and Rigidbody physics; EditMode-testable.
- Stable IDs for parcels, sources, docks and level content. Never manually edit `.meta` files; preserve GUIDs.
- Do not edit generated folders or package caches.
- Verify through the **already-open Editor** (`unity status`, then the `unity` CLI bridge with
  `--project-path D:\CargoFlow`). Never start a second Editor, a batch-mode import or a project copy. Check free memory
  first; check Play Mode and unsaved scenes before acting. Back up scenes before editing them.

## Validation discipline

- Compile/test the narrowest relevant scope first; inspect results/logs before reporting success.
- If the Editor or Test Runner is unavailable, say exactly what stays unverified and give the next manual step.
- Physical Android devices are pending until the owner names them; never claim device testing or audio quality you
  did not observe.
- Review your own diff for unrelated edits, asset churn, missing `.meta` files and settings/package changes.

## Git and file safety

- Remote `origin` = `github.com/HemanthGameDev/CargoFlow` (not publicly visible as of 2026-12-07). Preserve branches, remote and history.
- Do not commit, push, amend, rebase, reset, clean, force-push or change remotes unless the owner explicitly says so.
  Pushing always needs its own approval.
- Never discard user changes; inspect and preserve local changes before editing a file.
- Never commit secrets, keystores or credentials. Avoid broad search-and-replace and bulk edits.


## Latest checkpoint — 2026-12-07

Phase 1 Git checkpoint is complete: branch `production/checkpoint-2026-12`, commit `5c986ab380374461c40cf5ad31d1ceadd5beca4c`, pushed to configured `origin` with upstream tracking. The 114-file manifest and verification limits are recorded in `Documentation/Production/SESSION_HANDOFF_ARCHIVE/2026-12-07_PHASE1_CHECKPOINT.md`. The latest handoff is `Documentation/Production/SESSION_HANDOFF_LATEST.md`. Android application ID is still pending owner approval; Play Console/IAP, device, WebGL and newest regression checks remain pending. Next action is owner play-through feedback for Levels 1–25 and hands-on review of the coin popup and 3D shop previews. Do not begin Phase 2 without an owner request.


Current follow-up (uncommitted): a local-only campaign records panel was added; online leaderboard remains gated. Exact AdMob IDs are mapped and release/development selection is documented in the latest handoff. The Android package identifier is still pending approval. The shop previews the real parcel model: gameplay scenes use `PF_CF_Parcel`, and Home uses its inactive `ParcelTemplate`; selected skin dyes update on the large live preview. No generated substitute box is used. The shop scales to fit narrower landscape screens. Win confetti remains visible as a reduced burst when Calm Motion is enabled. `unity status` cannot identify the running Editor, so these latest UI/VFX changes still need Unity compilation and landscape Play Mode inspection.

## Final response

Use the completion format in `AGENTS.md` §13. Clearly separate implemented work from proposed follow-ups. Never say a
task is complete or tests passed when that has not been verified.
