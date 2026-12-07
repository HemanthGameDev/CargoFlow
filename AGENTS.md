# Cargo Flow — Agent Instructions

These instructions apply to every coding agent working in this repository. This file is the shared engineering
contract. `CLAUDE.md` adds Claude Code-specific workflow instructions; it must not override the rules here.

Last revised: 2026-12-07 (owner-approved update A5: landscape, perspective camera, current implementation, production
gates). The approved production roadmap is `D:\CargoFlow_Reports\PRODUCTION_PLAN\` (documents 00–14).

## 1. Project identity and locked direction

- Project: **Cargo Flow** (working title) — an original, landscape-only, stylised miniature parcel-logistics puzzle.
- Engine: **Unity 6.3 LTS — Editor `6000.3.9f1`**, URP 17.3.0. Project root: `D:\CargoFlow`.
- **Landscape-only gameplay** (Landscape Left/Right). Do not design, build or optimise portrait layouts.
- **Android / Google Play first, Web browser later.** Keep the simulation, level data and UI models platform-neutral.
- Camera: the existing **perspective** landscape camera framed by `BoardCameraFraming`; stable puzzle framing. Cinemachine
  is used only for the menu diorama and the level-intro ride.
- Android application id: **pending owner approval** (owner's candidate: `com.hemanthgamedev.cargoflow`). Do not set a
  production id, create a Play Console app or upload anything until the owner confirms it.
- Production priority: Cargo Flow only. Do not start unrelated projects in this repository.

Do not upgrade Unity, packages, render pipeline or project settings unless the owner explicitly requests it.

## 2. Source of truth and document order

The **live project** is the source of truth; reports and handoffs are evidence and may be stale. Before a gameplay,
architecture, content, visual or commercial decision, read the relevant documents:

1. `D:\CargoFlow_Reports\PRODUCTION_PLAN\` — approved roadmap, milestones (doc 14), designs (docs 02–06), release,
   security, QA and risk plans.
2. `Documentation/Production/SESSION_HANDOFF_LATEST.md` — canonical rolling handoff (current state and next steps).
3. `Documentation/Production/CARGO_FLOW_GAME_DESIGN_BRIEF_V1.md` — original game rules (portrait/orthographic parts
   are superseded by §1 above).
4. `CARGOFLOW_COMMERCIAL_PRODUCTION_STRATEGY_NOV_26_2026.md`, `CARGOFLOW_1000_LEVEL_CONTENT_PIPELINE_V1.md`,
   `GOOGLE_PLAY_IAP_COMPLIANCE_CARGOFLOW_NOV_26_2026.md`, `CARGOFLOW_CLAUDE_CODE_CODEX_UNITY_CLI_WORKFLOW_V1.md`.

If a document is missing, say so; never invent its contents. If documents conflict, stop and name the conflict.

## 3. Current verified implementation (preserve; do not re-implement)

Verified in the live project on 2026-12-07 (see `PRODUCTION_PLAN\01_VERIFIED_CURRENT_STATE.md`):

- **Six conveyor families**: Straight, 90° Corner, T-Junction (passive splitter), Cross-Junction, Diverter (active),
  Merger (fair alternation, `MergeArbiter`). Port contracts, phase-aligned belts, placement/editing, parcel paths.
- **Package identity** A/B/C (letter + glyph + colour, `PackageTag`) and destination **acceptance** (`DockConfig`).
- **Ordered manifest + source queue** with automatic release (`ManifestEntry`, `RunSession`).
- **Per-package Diverter sorting rules** (`SortRule`), **Deadlock** and **endless-loop** failures (`StateHasher.CycleKey`).
- **Game-feel layer** (`Gameplay/Feel/`): drop-in placement, lift-away removal, pooled particles, camera juice,
  procedural + rendered SFX, original music (`MusicDirector`), 3-star rating, warm post-processing (`CozyAtmosphere`).
- **Tutorial** (`Gameplay/Tutorial/`): event-driven `TutorialGuide`, dimmed overlay with hand pointer, skip, replay,
  new-piece and sorting cards, `TutorialProgress`.
- **Menus** (`Gameplay/UI/`): workshop title + level select over a Cinemachine diorama, loading shutter (`SceneFlow`),
  settings/pause card, credits; Nunito fonts (OFL).
- **Levels 01–08** (`LevelNN_*.cs`, `LevelCatalogue`); 01–04 are technical testbeds. Levels are currently C# factories
  with one scene each; the approved target (milestone M2) is level data in one reusable gameplay scene.
- Not yet implemented: delivery ledger, score/mistakes, obstacles, level data assets/validator, hover/focus states,
  TMP fonts, audio mixer, quality tiers, coins, timers, leaderboard, ads, IAP, save versioning.

**Extend existing systems. Never create a duplicate implementation** (second tween system, second tutorial, second
settings store, second level format) without the owner approving a replacement and its migration.

## 4. Gameplay rules that must remain deterministic

- Discrete tick-based simulation (`TickSeconds = 0.65`); no Rigidbody or frame-rate-dependent routing.
- A parcel advances at most one logical cell per tick; parcels processed in stable order by stable Parcel ID.
- Movement resolves from the tick-start occupancy snapshot; a target cell is claimed by at most one parcel per tick.
- Waiting behind another parcel is normal, not a failure. Queued parcels never occupy board cells.
- A parcel is delivered only to a dock that accepts its type/destination. Wrong deliveries never count as success.
- Wrong dock, lost route, deadlock and repeated state produce specific, understandable failures.
- Won only when every manifest parcel is correctly delivered and nothing is queued, active, waiting or held.
- Never use colour alone to carry meaning.
- Presentation never invents or alters simulation moves.

Do not subtly change these rules while refactoring. Add or update tests whenever simulation behaviour changes.

## 5. Architecture principles

- Separate pure simulation (`CargoFlow.Simulation`, no UnityEngine scene dependencies) from presentation.
- Keep state explicit and deterministic; EditMode-testable without scene timing.
- Separate UI, input, level loading, simulation and presentation; no monolithic `GameManager`.
- Platform services (save, ads, purchases, auth, leaderboard, analytics, haptics, back button) go behind interfaces
  with no-op implementations for Editor, tests and Web-before-decision.
- No online services, accounts, analytics, ads, IAP, currencies or timers before their approved milestone/gate.
- No energy systems, paid gameplay advantages, loot boxes, or ads during tutorials/active play.
- Suggested content root: `Assets/_Game/CargoFlow/`; third-party content under `Art/ThirdParty/` with its licence.

## 6. Level content and validation

Every level has stable IDs and must pass validation before use: structural checks, route/inventory checks,
intended-solution replay through the real simulation, regression replay, and a human playtest by a non-author.
Automated checks cannot decide whether a level is fun. Final level design and decorative props come after the level
pipeline and the vertical slice are approved.

## 7. Code and Unity project standards

- Follow existing naming, folder, asmdef and formatting conventions.
- Explicit access modifiers; `[SerializeField] private` for Inspector data.
- Avoid per-frame allocations, `Find*` scene searches, hidden static state and LINQ in hot paths.
- Never hand-edit `Library/`, `Temp/`, `obj/`, `Logs/`, package caches, build output or `.meta` files. Preserve GUIDs.
- Do not edit `Packages/manifest.json`, `packages-lock.json`, `ProjectSettings/`, input or render-pipeline settings
  unless the task requires it and the change is surfaced in the task summary.
- Add packages only with a written reason, version, licence, platform compatibility and rollback
  (`PRODUCTION_PLAN\12_DEPENDENCY_DECISION_REGISTER.md`). No DOTween: tweens use `FeelTweens`.

## 8. Tests and verification

- EditMode tests for deterministic logic, validation, routing, sorting, delivery and failures; regression test for
  every simulation bug fixed.
- Run the narrowest tests first, then broader suites; full regression one test class at a time (low machine memory).
- Use the already-open Unity Editor via its Test Runner / the `unity` CLI bridge. **Never start a second Editor or a
  batch-mode import.** Check free memory before test suites, Play Mode or builds.
- Never claim compilation, tests, device testing or audio quality that was not actually run and inspected.
  Physical Android devices are **pending** until the owner names them; do not claim device testing.

## 9. Assets, licensing and visual identity

Cozy miniature parcel depot/workshop: warm wood, cream/kraft, teal, charcoal, amber and terracotta; painted-metal
conveyors, cardboard parcels, paper labels, soft shadows.

- **Protected owner assets:** Source Machine FBX, Scanner v002, parcel model, receiver, the six conveyor families and
  their source files. Do not change their geometry or replace them without owner approval; use versioned copies.
- Original identity only; do not copy any other game's art, UI, icons, sounds, levels or branding.
- Check exact licences; keep licence files with third-party content; record imports in the asset ledger.
- No bulk downloads; no unclear-licence, ripped or unlicensed AI-generated material.
- Blender sources live outside the repo in `D:\Assets_Archive\CargoFlow\Generated\`.

## 10. Security and privacy

- Never commit secrets, API keys, service credentials, signing keystores or passwords. Keystores live outside Git.
- Treat the client as untrusted for purchases, coins tied to money, leaderboard scores and unlocks; validate
  server-side where online features exist.
- Minimise personal data; no SDK initialises tracking or ads before required consent; target audience/age must be
  decided before any ad or analytics SDK. Data Safety and the privacy policy must match actual SDK behaviour.
- Saves are versioned, written atomically and recoverable.

## 11. Scope control, sessions and git safety

- Work only on the assigned milestone; do not start the next one automatically. Keep diffs small and reviewable.
- **Five-hour session continuity:** update `Documentation/Production/SESSION_HANDOFF_LATEST.md` (and the pointer in
  `D:\CargoFlow_Reports\SESSION_HANDOFF_LATEST.md` + `HANDOFF_CHANGELOG.md`) at the end of every task and before long or
  risky steps: git state, Unity/scene state, changed files, tests, evidence, blockers, decisions, exact next prompt.
- **Low-token workflow:** read the handoff and only the relevant code; don't re-audit the whole project, re-run
  completed suites or research beyond the current milestone's question.
- Back up scenes to `D:\CargoFlow_Reports\backups\<date>_<task>\` before editing them.
- Do not commit, push, amend, rebase, reset, clean, force-push or change remotes without the owner's explicit
  instruction. Never discard user changes. Pushing to GitHub always needs separate owner approval.
- If a requirement is unclear or conflicts with the documents, ask one focused question.

## 12. Gates and release

Milestones and owner approval gates are in `PRODUCTION_PLAN\14_MILESTONE_BACKLOG_AND_APPROVAL_GATES.md`
(G1 simulation → G2 vertical slice/tutorial → G3 level pipeline → G4 content/app → G5 polish → G6 privacy/ads/IAP →
G7/G8 Android test/production → G9/G10 Web). Only the owner approves a gate. No release is "production ready" until
critical bugs are closed, no data-loss issue remains, purchases/ads/consent are verified, Data Safety matches SDKs,
target API and 16 KB page-size compatibility are verified, and real-device performance budgets are met.

## 13. Completion report format

1. **Implemented** 2. **Files changed** 3. **Verification** (real results or exact blocker) 4. **Inspector/manual
steps** 5. **Risks or follow-ups** 6. **Git status** (no commit/push unless asked).
A task is not complete because code was written; report what was verified.
