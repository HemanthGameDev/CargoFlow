# Canonical project handoff — Cargo Flow + Gravity Grid

**Updated:** 20 November 2026  
**Current stage:** Cargo Flow AI Studio prototype implemented and reviewed; entering visual identity, HUD, animation/VFX/SFX design and Unity 6 vertical-slice planning  
**Active scope:** Two original Unity 6 mobile puzzle games only  
**Tentative target:** Aim to submit eligible, release-ready builds before the second week of December (by 6 December 2026 where feasible); 7–12 December is contingency time. Submission is not approval or public rollout.

## 1. User's current decision

The active project contains **two games only**:
1. **Cargo Flow**
2. **Gravity Grid**

**Room Reset** and **Mini Mystery Scenes** are paused. Do not research, design or implement them unless the user explicitly reactivates them.

## 2. Current design documents — read these first

- `CARGO_FLOW_GAME_DESIGN_BRIEF_V1.md` — current proposed Cargo Flow rules, board, pieces, simulation, levels, art/audio/UI and acceptance criteria.
- `GRAVITY_GRID_GAME_DESIGN_BRIEF_V1.md` — current proposed Gravity Grid rules, movement resolution, target/lock behaviour, solver, levels, art/audio/UI and acceptance criteria.
- `TWO_GAME_DESIGN_DECISIONS_AND_NEXT_STEPS.md` — compares the two games, identifies design choices vs. observed reference facts, and sets the next gates.
- `UNITY_DECEMBER_TWO_GAME_ROADMAP.md` — updated schedule and production sequence.

These V1 briefs are proposed baselines for review. Their details are original design decisions, not claims about competitor implementations.



## 2A. New prototype review — Cargo Flow (20 November 2026)

- User uploaded `WhatsApp Video 2026-11-20 at 2.06.44 PM.mp4` (2:33.3, 478×850, 30 fps), a phone-camera recording of a desktop browser preview.
- Confirmed visible screens/levels: home (`0/8 Depots Cleared`), Level 01 First Delivery, Level 02 Around the Corner, Level 03 Two Destinations, Level 04 Blocked Bay, Level 05 Sort It, Level 06 Shared Track and Level 07 Limited Parts. Level 08 is not shown.
- Observed: central teal grid board; straight/corner conveyor modules; parcel/dock glyphs; delivery `x/y` counter; level instruction; Rotate/Flip; piece inventory; Run; Pause/Stop-Edit Plan; sorter configuration with North/South mapping and Routing Preview; level-clear modal with delivered count and ticks.
- The mechanic/progression and information hierarchy are strong enough to preserve. Main production gap is the flat prototype presentation: board, cells, conveyors, parcels and docks need tactile stylised 3D treatment; HUD/tool states, sorter panel, delivery celebration, cozy workshop lighting/environment, VFX and SFX need a deliberate art/game-feel pass.
- Audio classification: no speech; UI/game clicks and chime-like effects, physical mouse clicks and faint ambient room noise. The recording is not a clean sound-mix capture; no clearly identifiable music bed is evident.
- Important: touch behaviour and frame smoothness are not validated by this recording. It is a camera recording of a desktop browser preview; direct Android capture and touch tests are still required.
- No Gravity Grid gameplay appears in this clip. Ask for its separate recording before auditing that game's visual style.
- Detailed report: `CARGO_FLOW_PROTOTYPE_VISUAL_AUDIT_NOV_20_2026.md`.

## 3. Original game definitions

### Cargo Flow
- Player configures a conveyor network before starting simulation.
- The MVP uses Straight, Corner and destination-aware Sorter pieces.
- Parcels carry destination glyphs/IDs and must reach matching docks.
- A level has a compact grid, fixed sources/docks/walls and highlighted build cells.
- Parcels move deterministically one cell per fixed tick. They may wait behind occupied cells.
- Explicit fail states: missing/disconnected route, wrong dock, deadlock or repeated route cycle.
- Win when all parcels are delivered.
- No currency, ads, IAP, timed gates, moving belts, bridges, random generation or online features in MVP.
- Working detailed brief: `CARGO_FLOW_GAME_DESIGN_BRIEF_V1.md`.

### Gravity Grid
- Player chooses Up/Down/Left/Right; all unlocked marbles slide in that direction.
- Use a 6×6 integer grid; marbles are resolved from the leading edge to trailing edge to prevent overlap.
- A correct marble locks only if it ends an action on its matching target.
- A non-matching marble may pass over or temporarily rest on a target without locking.
- Locked marbles become fixed blockers.
- No-op directions do not count as moves. An unsolved board with no productive direction is a stalemate.
- Undo restores exact prior positions, lock state and move count; Reset restores the initial state.
- No timer, move limit, currency or power-up economy in MVP.
- Working detailed brief: `GRAVITY_GRID_GAME_DESIGN_BRIEF_V1.md`.

## 4. Completed competitor analysis

### Pixel Flow → Cargo Flow differentiation reference
- User supplied a 6:38 portrait recording; early levels and relevant menus were reviewed.
- Observed core loop: coloured pig/token selected and launched onto conveyor; token fires at matching-colour pixel blocks; number indicates ammo; remaining tokens can use a five-slot waiting tray.
- Also observed profile/avatar, leaderboard, coin shop, completion reward and a Level 4 out-of-space recovery offer.
- Cargo Flow must remain a route-network planning and destination delivery puzzle, not a colour-token launch/clear loop.
- Report: `PIXEL_FLOW_REVERSE_ENGINEERING_REPORT_NOV_16_2026.md`.

### Rotate Rings → Gravity Grid UX reference only
- User supplied `VID_20261116_165459.mp4` (8:59.52, 864×1920, 60 fps).
- Observed core loop: rotate open coloured rings to align gaps with pins/latches; freed rings detach and fly away. Levels 1–11 sampled.
- Also observed pale cream board, colourful ring geometry, compact HUD, bottom boosters, positive feedback, win card and Level 11 tutorial.
- Google Play listing research described additional mechanics, but store claims must be kept separate from direct video observations.
- Audio transcription attempts were interrupted; do not claim a verified audio inventory.
- Gravity Grid remains a four-direction marble/gravity puzzle. Do not reproduce ring rotation, gap/latch unlocking or ring removal.
- Report: `ROTATE_RINGS_REVERSE_ENGINEERING_REPORT_NOV_16_2026.md`.

## 5. Design evidence rules

Label content as one of:
- **Direct observation:** what is visibly present in supplied recordings.
- **External/store research:** statements from current public pages; cite and date them.
- **Design decision:** rules chosen for our original games.
- **Inference:** reasoned proposal not yet validated by player testing.
- **Unknown:** information not captured or tested.

Do not invent competitor timings, score formulas, booster semantics, level counts, ad placements, economy or audio details. Never copy competitor art, character, layouts, text, sounds, names or distinctive presentation.

## 6. Immediate next gates

The user has implemented both Google AI Studio prototypes and reports that both core mechanics are fun. The 20 Nov recording reviewed here shows Cargo Flow only.

1. Preserve Cargo Flow core logic and current level progression unless an actual usability/correctness test indicates a problem.
2. Use `CARGO_FLOW_PROTOTYPE_VISUAL_AUDIT_NOV_20_2026.md` as the evidence-based review for its existing screens and interactions.
3. Lock Cargo Flow style frames and HUD details: home, gameplay, sorter configuration, win, and object/material sheet.
4. Create a complete Unity 6 vertical slice for Cargo Flow with a tactile miniature-depot board, belts/parcels/docks, polished HUD, interaction feedback, animation, VFX, SFX and all first-session states.
5. Capture and review a separate Gravity Grid prototype video before making detailed visual recommendations for that game.
6. Then create its own style frames and one complete Unity 6 vertical slice.
7. Test both on actual Android touch devices, with direct screen recordings and frame profiling.
8. After a vertical slice passes, apply its approved style/game-feel system across the remaining authored levels.

Do not restart design or change core mechanics just to add visual polish. Keep AI Studio prototypes as functional references; the final games remain Unity 6 LTS + URP + C#.

## 7. Unity technical direction

- Unity 6 LTS + URP, Android first, portrait.
- Keep each game in its own project/repository or fully isolated folder, namespaces, scenes, ScriptableObjects and assets.
- Share only generic infrastructure: safe-area layout, input abstraction, local save, audio settings, scene/state shell, build pipeline and test helpers.
- Use data-driven authored levels (ScriptableObjects).
- Deterministic puzzle rules must not depend on frame-rate, Rigidbody physics or animation callbacks.
- Use lightweight Particle System and Shader Graph only where useful; don't require VFX Graph for broad Android compatibility.
- Offline-first. No multiplayer, accounts, backend, ads or IAP in MVP.
- Keep a commercial-use asset register with source, creator, licence/version, date and attribution requirements.

## 8. User / tool context relevant to execution

- User is a Unity Developer, uses C# and Unity 6 LTS.
- Uses Codex and Claude Code for implementation assistance; expects clear, self-contained prompts and project handoff files.
- Has an RTX 4050 laptop with 6 GB VRAM; Android device performance still needs real-device testing.
- Google AI Studio is for quick web prototypes/interaction tests only. Final game implementation is Unity 6.
- Keep cost-conscious choices and prioritize free assets with explicit commercial-use permissions.

## 9. Existing relevant source files

- `PIXEL_FLOW_REVERSE_ENGINEERING_REPORT_NOV_16_2026.md`
- `ROTATE_RINGS_REVERSE_ENGINEERING_REPORT_NOV_16_2026.md`
- `CARGO_FLOW_UNITY_MVP_SPEC_V1.md` (earlier Cargo design source; current baseline is the new V1 brief)
- `UNITY_SHARED_FOUNDATION_AGENT_PROMPT.md`
- `DEEP_RESEARCH_VISUAL_UX_VFX_AUDIO_ASSETS_NOV_2026.md`
- `VISUAL_REFERENCE_CAPTURE_GUIDE_NOV_2026.md`
- `GOOGLE_AI_STUDIO_MASTER_PROMPT_CARGO_FLOW_V4.md` (current self-contained web-prototype prompt; aligned to Cargo Flow design brief V1)
- `GOOGLE_AI_STUDIO_MASTER_PROMPT_GRAVITY_GRID_V4.md` (current self-contained web-prototype prompt; aligned to Gravity Grid design brief V1)
- `AI_STUDIO_PROTOTYPE_VISUAL_QA_REFINEMENT_PROMPT_V1.md` (paste into the same project after the initial build)
- `HOW_TO_USE_AI_STUDIO_V4_PROMPTS.md` (usage guide and limitations)
- `CARGO_FLOW_PROTOTYPE_VISUAL_AUDIT_NOV_20_2026.md` (screen-by-screen review of the 20 Nov Cargo Flow prototype recording)
- `Google_AI_Studio_Master_Prompt_Cargo_Flow_V3.md` and `Google_AI_Studio_Master_Prompt_Gravity_Grid_V3.md` are archived exploratory versions; do not use them as current prompts.
- `ASSET_LICENSE_REGISTER_TEMPLATE_V2.csv`

Earlier four-game research, Room Reset and Mini Mystery files remain archived and are outside active scope.

## 10. Handoff discipline

At the end of each major work session, update this file and `UNITY_DECEMBER_TWO_GAME_ROADMAP.md`, then provide the latest handoff link and a refreshed ZIP. Do not claim implementation, testing, submission or store approval occurred unless actually verified.

## 11. New free-asset research — 20 November 2026

The user requested a deep, non-generic research pack of free assets for the two active games, ranked by fit and with licence details preserved.

- Research pack: `TWO_GAME_FREE_ASSET_RESEARCH_PACK_NOV_20_2026.zip`
- Main index: `TWO_GAME_FREE_ASSET_RESEARCH_PACK_NOV_20_2026/README_START_HERE.md`
- Ranked list: `MASTER_RANKED_ASSET_SHORTLIST.md`
- Per-game catalogues: `CARGO_FLOW_ASSET_PLAN.md`, `GRAVITY_GRID_ASSET_PLAN.md`
- Audio / animation / VFX / font notes: `AUDIO_SFX_MUSIC.md`, `VFX_ANIMATION_UI_FONTS_TOOLS.md`
- Legal risks and workflow: `LICENCE_POLICY_AND_RISKS.md`, `DOWNLOAD_IMPORT_CHECKLIST.md`
- Source record: `SOURCE_LEDGER.md`
- Register: `ASSET_REGISTER.csv`

Key recommendations:
- Cargo Flow's top two asset candidates are Kenney Factory Kit (CC0, 140+ models; direct tags include conveyor belt/industrial/warehouse/factory) and Kenney Conveyor Kit (60+ models, CC0 stated by creator pack page). Verify the actual mesh topology / ports and use custom sorter/dock/parcel hero assets as needed.
- Gravity Grid should use original project-created hero objects for marbles, target wells, walls and board; use CC0 packs only for blockout, UI glyphs, surface materials and tiny VFX sources. Avoid ring-gap/latch/open-ring silhouettes.
- Kenney UI Pack, Board Game Icons, Input Prompts, Particle Pack, Light Masks and Interface Sounds are high-value CC0 candidates.
- Poly Haven and ambientCG are CC0 material sources; use selected 1K/2K maps and stylise them.
- Sonniss GDC 2026 is a large commercially usable SFX bundle (7.47GB+ / 347+ files; no attribution per official page). Download/search selectively; no standalone redistribution; AI/ML training prohibited.
- Kenney Interface Sounds is CC0. Mixkit Free SFX allows games, but Mixkit Free Music explicitly excludes video games. Do not use Mixkit Free Music in either game.
- Freesound is per-file: use CC0 or CC BY only; avoid CC BY-NC for commercial builds.
- Free Unity Asset Store items remain under Standard Unity Asset Store EULA, not CC0. Verify Extension Asset seat rules, publisher terms and exact Unity 6 patch compatibility. PrimeTween and new free UI-SFX listings are candidates to test, not mandatory dependencies.
- Candidate register records entries as not downloaded/not tested until the team actually downloads, audits, imports and Android-tests them. Do not promote candidates to “approved” merely because their source page was checked.

Research cutoff: 20 November 2026. Re-open each source and licence at download time and before release. Asset binaries are not redistributed in the ZIP; it contains the curated source catalogue, licence workflow, register and project context.

---

# 12. Major production / monetisation / Play Store decisions — 26 November 2026

The user wants Cargo Flow built first, a scalable 1,000+ level pipeline, Google Play commercial readiness, IAP planned from the beginning, and efficient Claude Code / Codex / Unity CLI workflow.

## Current setup status
- User has selected Unity 6.3 LTS and confirms Android Build Support, SDK/NDK and OpenJDK modules are installed.
- Unity project creation and Git initialisation are **not yet confirmed complete**. The last setup response said Git was not initialised.
- Do not assume `D:\UnityProjects\CargoFlow` exists until user confirms/creates it.

## Updated asset licence decision
- Kenney Factory Kit official page lists 140 3D files/models, tags including conveyor/belt/industrial/warehouse/factory and CC0: `https://kenney.nl/assets/factory-kit`.
- Kenney Conveyor Kit official creator page lists 60+ models and explicitly CC0 1.0, commercial use allowed: `https://kenney-assets.itch.io/conveyor-kit`.
- Kenney support confirms all assets on Kenney asset pages are CC0 and can be used in commercial projects; attribution is not required. Do not use Kenney's logo as an official endorsement.
- Download from official sources, preserve included licence and dated source proof, record assets in ASSET_REGISTER, inspect all meshes/pivots/materials/ports/mobile costs. These are leading candidates, not yet imported or final-approved.
- Use Factory Kit for environment machinery/support/dressing and Conveyor Kit for belt candidates. Custom-build parcels, destination docks, source intake, sorter junction, grid tray, glyphs and route feedback if the packs do not match the mechanics.

## Competitor reference interpretation
- Use Pixel Flow to study onboarding, level pacing, completion feedback, reward/shop discoverability and general market patterns.
- Do not copy its pig/token launch-to-pixel-clear mechanic, waiting tray, pixel board, characters, UI composition, levels, assets, sounds, brand or text. Cargo Flow remains a pre-run conveyor-network planning and parcel-delivery puzzle.
- Avoid pay-to-fail/paid-recovery design. Keep gameplay recovery free.

## IAP decision — supersedes old “no IAP in MVP” wording
- IAP architecture is now planned from the start, but the first grid/simulation milestone should not be blocked by store setup.
- Recommended future launch products are non-consumable chapter packs and a cosmetic Supporter Pack. `Remove Ads` only exists if ads are later added. Defer consumable hint packs / virtual currency and subscriptions; do not add a coin/energy economy by default.
- Google Play Billing is required for Play-distributed digital content/features unless an explicit exception/program applies. Use current Unity IAP verified for Unity 6.3; Unity's docs state IAP 5.5+ uses `PurchasingController` while 5.4 uses `StoreController`.
- Billing Library 7's extension deadline was 1 Nov 2026 and has passed; use a current Unity IAP package whose generated Android project resolves to Billing Library 8 or newer.
- Implement IAP behind an interface, with `FetchPurchases`/restore, idempotent fulfilment, pending/cancelled/error handling and price lookup from Google Play. Google strongly recommends a secure backend for purchase-token verification, especially if consumables are ever added.

## Level content scale — new plan
- Architecture target: 1,000+ levels through data-driven `CargoLevelDefinition` records, one reusable gameplay scene, `LevelRepository`, in-Editor `CargoLevelEditorWindow`, a single `CargoSimulationCore` used by runtime/validator/tests, `CargoLevelValidator`, chapter manifest and batch validator.
- Keep first content bundled locally/offline. Add Addressables/remote chapter delivery only if later updates require it.
- Every level passes structural, route, simulation, solver/replay, regression and human-quality checks. Generator output is only a candidate and must be validated and reviewed.
- Proposed public release goal: 30 validated levels minimum; 50 stretch if quality and schedule allow. A 1,000-level-ready pipeline is a goal; 1,000 launch levels are not. Expand with curated 25–50 level content updates.
- Detailed content system: `CARGOFLOW_1000_LEVEL_CONTENT_PIPELINE_V1.md`.

## Play Store requirements checked 26 Nov 2026
- New apps and updates must target Android 16 / API 36 or higher from 31 Aug 2026. Unity 6.3 documentation supports targeting API 36; verify Android SDK Platform 36 installed and inspect the resulting AAB targetSdkVersion.
- If Play Console account is Personal and created after 13 Nov 2023: at least 12 testers must remain opted into a closed test continuously for at least 14 days before applying for production access. Confirm account type/date immediately; this can become the schedule critical path.
- All apps need a public, accessible privacy policy link in Play Console and inside the app; complete Data Safety accurately including third-party SDKs.
- Complete app content declarations, target audience, content rating, ads declaration (if applicable), and reviewer access instructions.
- Store assets: 512×512 icon PNG (32-bit alpha, max 1MB), short description up to 80 characters, 1024×500 feature graphic, 2–8 phone screenshots; games are highly recommended to include at least 3 portrait 1080×1920 or landscape 1920×1080 actual gameplay images.
- IAP digital content uses Google Play Billing. Test products and purchase flows through internal/closed tracks.
- Detailed checklist: `GOOGLE_PLAY_IAP_COMPLIANCE_CARGOFLOW_NOV_26_2026.md`.

## CLI / agents
- Unity standalone `unity` CLI is experimental; using it to control the Editor requires the Unity Pipeline package. Use Unity Editor CLI (`Unity.exe -projectPath`, `-batchmode`, `-runTests`, `-executeMethod`) for tests/builds at the start.
- Unity 6.3 Test Framework supports `-runTests`, `-testPlatform EditMode/PlayMode`, `-testResults`. Do not pass `-quit` while tests are running; the current Test Framework reference says it is unsupported during tests.
- Use root `AGENTS.md` for Codex and a short `CLAUDE.md` for Claude Code that points to `AGENTS.md` plus the relevant design brief/task file.
- One writer agent per task. Recommended default: Claude Code implements one bounded task; Codex reviews read-only. Reverse the roles if account/token economics favour Codex. Never have both agents edit the same scenes/prefabs/scripts concurrently. Use Git checkpoints and narrowly scoped prompts to minimise token use.
- Detailed workflow: `CARGOFLOW_CLAUDE_CODE_CODEX_UNITY_CLI_WORKFLOW_V1.md`.

## New durable planning files
- `CARGOFLOW_COMMERCIAL_PRODUCTION_STRATEGY_NOV_26_2026.md`
- `CARGOFLOW_1000_LEVEL_CONTENT_PIPELINE_V1.md`
- `GOOGLE_PLAY_IAP_COMPLIANCE_CARGOFLOW_NOV_26_2026.md`
- `CARGOFLOW_CLAUDE_CODE_CODEX_UNITY_CLI_WORKFLOW_V1.md`

## Immediate next action
1. Confirm whether the Play Console account is personal and whether it was created after 13 November 2023.
2. Create/confirm the Unity 6.3 LTS URP project folder.
3. Initialise Git and create the first commit.
4. Then create agent instructions and implement the deterministic Level 01 core.
