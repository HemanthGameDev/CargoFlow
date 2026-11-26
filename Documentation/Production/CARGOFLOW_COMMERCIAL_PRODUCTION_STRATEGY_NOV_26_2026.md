# Cargo Flow — Commercial Production Strategy

**Updated:** 26 November 2026  
**Scope:** Cargo Flow first; Gravity Grid remains the second active game but is not the current implementation priority.  
**Engine:** Unity 6.3 LTS + URP, Android / Google Play first.  
**Status:** Strategic decisions and proposed production plan; no Unity project creation, Git setup, asset import or Play Console setup has yet been confirmed complete.

---

## 1. Decisions confirmed in this planning update

1. Build Cargo Flow first in Unity 6.3 LTS. Keep Gravity Grid in the active roadmap, but do not split implementation effort until Cargo Flow has a stable vertical slice.
2. Use Kenney Factory Kit and Kenney Conveyor Kit as the leading free asset candidates. Both have official CC0 evidence and commercial use is permitted. Download the official packs, preserve their licence files and inspect the meshes before production use.
3. Keep the original Cargo Flow mechanic: configure a destination-aware conveyor network during Plan, then run the deterministic parcel simulation. Pixel Flow is a market/progression/UX reference only. Do not copy its pig/animal tokens, launch-to-clear loop, pixel board, layouts, exact screens, characters, text, sounds or art.
4. Plan Google Play Billing-based IAP architecture from the beginning. Actual store products and purchase flows will be integrated after app identity and Play Console products exist, not inside the first grid/simulation milestone.
5. Do not add ads to the first build by default. If ads are added later, declare them, review SDK data practices and use appropriate consent and child-safety handling.
6. Design a data-driven level pipeline capable of supporting 1,000+ levels, but do not hand-author 1,000 levels before launch. Proposed public-launch content target: 30 fully validated levels as a minimum goal, 50 as a stretch goal if quality and schedule allow. Build the architecture for 1,000+ and expand through curated content updates.
7. Use Claude Code and Codex sequentially: one writes a bounded task; the other reviews read-only. Do not run both as simultaneous writers in the same Unity project.
8. Prefer Unity Editor command-line automation (`Unity.exe -batchmode`, `-runTests`, `-executeMethod`) for tests/builds. The new standalone `unity` CLI is experimental; use it optionally for management/automation, not as a required dependency for core development.

## 2. Kenney asset licensing — verified answer

### Kenney Factory Kit
Official asset page: https://kenney.nl/assets/factory-kit

- The page lists 140 files/models, 3D category and tags including conveyor, belt, industrial, warehouse and factory.
- The page identifies the licence as Creative Commons CC0.
- Kenney's support page states that all game assets on Kenney asset pages are public-domain/CC0 licensed and may be used in commercial projects; attribution is not required.

### Kenney Conveyor Kit
Official creator page: https://kenney-assets.itch.io/conveyor-kit

- The page lists more than 60 models and a single colour map.
- It explicitly states CC0 1.0 Universal and permission to use in commercial projects without asking or providing attribution.

### Practical release conditions
- Download only from the official Kenney pages above, not an unknown mirror.
- Preserve the original ZIP, included licence/README and a dated copy or PDF/screenshot of the source page in the project licence archive.
- Record asset title, creator, official URL, download date, exact licence, file hashes, changes and Unity project path in `ASSET_REGISTER.csv`.
- Do not use Kenney's studio logo as if the game were an official Kenney project. Optional text credit such as “Kenney.nl” is fine, but not required.
- CC0 permission does not mean every model suits our game. Inspect for the exact meshes, pivots, scale, UVs, texture, material count, collider shape, mobile draw-call cost and clear entry/exit ports.
- If a model includes any embedded third-party mark, logo or unrelated content, do not ship that element until cleared.

**Recommended source/use split:**
- Factory Kit: background machinery, supports, warehouse/depot props and selected mechanical parts.
- Conveyor Kit: first candidates for straight/corner segments and roller details.
- Custom-made: parcel silhouettes, parcel stamps/glyphs, source intake, destination docks, sorter junction, board tray/cells, route arrows and all signature interactions.
- UI Pack/icons: temporary UI scaffolding; restyle heavily rather than shipping an unmodified generic kit look.

Official sources checked 26 Nov 2026: Kenney Factory Kit page, Kenney Conveyor Kit page and Kenney support/licensing page.

## 3. Competitor reference — how to “follow the same way” safely

Use Pixel Flow as a benchmark for:
- how quickly the player understands the objective;
- short levels and one-new-rule-at-a-time onboarding;
- visible progress, satisfying completion and a repeatable level journey;
- progression pacing and shop discoverability as market research;
- studying how it presents failure, recovery, rewards and optional purchases.

Do **not** clone the game. Cargo Flow's player verb remains **design a conveyor route before starting the parcel simulation**. A pig/token launch loop, projectile clearing, pixel-grid destruction, waiting tray, characters, names, distinctive layout or copied visual/audio treatment are out of scope. The previous Pixel Flow reverse-engineering report remains the evidence source.

## 4. Core gameplay remains frozen

Cargo Flow remains Plan → Run → Resolve:
- Player inspects fixed sources, docks, walls, parcel destination IDs/glyphs and available pieces.
- Player places/rotates Straight and Corner belts and configures destination-aware Sorter junctions.
- Route preview makes entry/exit ports and branches understandable.
- Run starts fixed-tick deterministic simulation.
- Parcels can wait behind an occupied cell; normal waiting is not failure.
- Win when all parcels reach their matching docks.
- Failure states are missing/invalid route, wrong dock, deadlock or repeated complete-state cycle.
- Undo/Reset and Edit Plan recovery remain free; no pay-to-recover requirement.

No extra conveyor mechanics are added in the first vertical slice. Future mechanics can be considered only after the base loop, level editor and QA pipeline are stable.

## 5. Monetisation recommendation

### Recommended launch-friendly IAP model
Prefer **non-consumable** purchases that are easy to explain and restore:

| Product concept | Store type | Timing | Notes |
|---|---|---|---|
| Chapter 2 pack / future world pack | Non-consumable one-time product | After launch or when content is ready | Permanent unlock; chapter must be clearly described and available. |
| Supporter Pack (workshop theme, belt skin, parcel cosmetics) | Non-consumable one-time product | Optional at launch | Cosmetics only; no gameplay advantage. |
| Remove Ads | Non-consumable one-time product | Only if ads are added later | Do not sell this if the game has no ads. |
| Hint bundle | Consumable | Defer | Avoid making hints necessary or creating pay-to-win pressure. No coins/energy economy required for v1. |

Do not introduce a subscription for this puzzle game at launch. Do not introduce random paid loot boxes. Do not hardcode local prices; fetch store-localised title, description and price from the store.

### Implementation architecture
- `IMonetizationService`: platform-neutral game-facing interface.
- `GooglePlayIAPService`: Unity IAP adapter.
- `ProductCatalogConfig`: product IDs, product type and entitlement mapping; product descriptions/prices remain store-managed.
- `PurchaseState`: pending, completed, failed, cancelled, restored, unavailable.
- `EntitlementService`: grants permanent chapter/cosmetic access only after purchase completion/validation.
- `PurchaseRestoreService`: re-fetches owned products on startup/foreground and restores non-consumable entitlements.
- `IAPStoreUI`: displays store-fetched price and clear product description; no misleading countdowns or fake discounts.

**Important purchase handling:**
- Never grant content merely because the purchase UI opened or because a purchase is pending.
- Process successful purchases idempotently so duplicate callbacks do not grant duplicate rewards.
- Fetch purchases when the store reconnects / app starts; provide a clear Restore Purchases action where appropriate.
- Handle cancellation, network interruption, pending payment, refund/revocation and product-fetch failure.
- Use current Unity IAP (5.5+ API differs from 5.4; current Unity docs describe `PurchasingController` for 5.5+). Select the latest package verified for our exact Unity 6.3 editor and inspect the resolved Play Billing dependency in the generated Gradle project.
- Google Play Billing Library v7's final extension deadline was 1 Nov 2026. As of 26 Nov 2026, use Billing Library v8 or newer through a current, compatible Unity IAP package; do not pin an expired Billing 7 dependency.
- Google strongly recommends a secure backend for purchase-token validation and entitlement protection. For a small first version with only permanent non-consumables, begin with the supported Unity IAP / Google Play restore flow and design the verification boundary so server validation can be added. If consumables/currency are added, prioritise secure server-side verification/fulfilment rather than trusting a local balance.

### Google Play payments rule
For a Play-distributed app, digital goods/content/features—including chapter unlocks, virtual currency and ad-free upgrades—must use Google Play Billing unless an explicit policy exception/program applies. In-game currency must remain within the title. Disclose the terms/pricing accurately and keep in-game price labels consistent with the Play billing UI.

## 6. 1,000-level strategy — architecture now, content in batches

A thousand level records are not a technical storage problem. The risks are level uniqueness, valid routes, difficulty curve, tutorial clarity, regression testing and content operations.

### Recommended architecture
- One reusable gameplay scene; never create a separate Unity scene per level.
- `CargoLevelDefinition` data records: ID, chapter, grid dimensions, cell map, fixed structures, sources, parcel IDs/destinations/glyphs, docks, editable cells, piece inventory, sorter mappings, tutorial step, tags, intended solution and difficulty metadata.
- `LevelRepository` loads a definition by stable ID.
- `CargoLevelValidator` validates grid bounds, entity overlaps, valid entry/exit directions, piece inventory, sorter mappings, route connections and successful completion.
- `CargoSimulationCore` is the single deterministic rule implementation used by runtime, the validator and tests.
- `CargoLevelEditorWindow` paints the grid, places sources/docks/walls/build cells, configures parcels and piece inventory, runs the level, saves a versioned level and invokes validation.
- `LevelBatchValidator` runs every level in a chapter and emits a CSV/JSON report; fail the content build if any level is invalid or unsolved.
- `LevelManifest` records level order, chapter membership, unlock conditions and schema version.
- Keep the first release's levels bundled locally for offline-first play. Introduce Addressables/remote chapter delivery only when post-launch downloadable content is truly needed; Addressables supports local and remote addressable content but adds build/content-catalog operations.

### Validation layers
1. **Structural:** valid dimensions, in-bounds coordinates, no duplicate cell ownership, valid sources/docks and inventories.
2. **Rule:** ports match, sorter destinations are mapped, no forbidden placements.
3. **Solution:** an intended solution exists and replaying it with the actual runtime simulation completes every parcel.
4. **Solver:** an editor-time search/solver explores route layouts for levels where full automatic solvability proof is tractable. Never maintain a second, slightly different copy of the movement rules.
5. **Regression:** every released level is automatically replayed after each change to the simulation core.
6. **Human quality:** playtests measure first-try completion, time-to-solve, hint usage, abandon points and perceived repetition. Automation cannot decide whether a level is fun.

### Level generation policy
- Use templates and generators to propose variants, not automatically publish raw generated levels.
- Tag each level by its dominant puzzle idea: straight path, corner, obstacles, multiple destinations, sorter, shared track, limited pieces, parcel order, branch congestion, deadlock avoidance, combined challenge.
- Detect near-duplicate layouts/solutions and remove them before publication.
- Every generated or hand-edited level passes the same validator and a designer review.
- Don't add timers, paid recovery or random difficulty as a shortcut to variety.

### Proposed content cadence
- Learning arc: 1–20; simple route placement and directions.
- Core vocabulary: 21–50; corners, obstacles and two destinations.
- Branching: 51–100; sorter mapping, multiple parcels and shared routes.
- Mastery: 101–250; constraint combinations, inventory limits and multi-step planning.
- Long-term catalog: expand toward 1,000 across themed chapters and later mechanic expansions, each introduced by a clear tutorial.

**Launch proposal:** 30 validated levels as the initial minimum target; 50 as a stretch target only if the authoring and validation system can maintain quality. A 1,000-level-ready pipeline is the target; 1,000 polished, playtested launch levels is not. After launch, release curated chapter updates in batches (e.g. 25–50 levels) after the validation and playtest gate.

## 7. Unity version and Android target

- Pin the latest available, security-patched Unity 6.3 LTS patch shown in Unity Hub; keep `ProjectVersion.txt` committed. Do not upgrade Editor or packages mid-sprint without a reason and a test pass.
- Google Play's current target API requirement for new apps and updates is Android 16 / API 36 from 31 Aug 2026.
- Unity 6.3 documentation lists API 36 as a supported target. The default SDK module may still include older SDK platforms, so verify/install Android SDK Platform 36 in the managed SDK configuration and confirm a test AAB reports `targetSdkVersion=36`.
- Use Android App Bundle (`.aab`) for Play release and Play App Signing. Configure IL2CPP and ARM64 for the production release; decide whether to include ARMv7 based on device reach and plugin compatibility.
- Choose `minSdkVersion` after deciding supported device age; API 26 (Android 8) is a reasonable proposed floor to evaluate, not a Play mandate.

## 8. Google Play readiness checklist

- [ ] Verify developer account type (personal/organisation) and account creation date.
- [ ] For personal accounts created after 13 Nov 2023: plan a closed test with at least 12 opted-in testers for 14 continuous days before applying for production access. Review can take seven days or longer, and production access is not automatic.
- [ ] Target API 36 or higher for new app submission.
- [ ] Build and test signed AAB; enable Play App Signing; increment versionCode.
- [ ] Complete App access instructions if any functionality is restricted.
- [ ] Complete IARC content rating questionnaire honestly.
- [ ] Complete Target audience and content accurately. Do not select children merely because the art is cozy; if children are a declared target audience, Families rules cover ads, monetisation, SDKs, content and data handling.
- [ ] Complete Ads declaration accurately if any ad SDK/ad format is present. First-release recommendation: no ads unless deliberately added and audited.
- [ ] Publish a privacy policy on an active public HTTPS webpage, accessible worldwide and not as a PDF; link it in Play Console and inside the app. It must explain actual app and SDK data practices.
- [ ] Complete and maintain Data safety declaration; include collection/sharing by every third-party SDK, not just code written by us.
- [ ] Request only permissions needed for the game; Cargo Flow should need no sensitive Android permissions for its core offline play.
- [ ] Ensure IAP digital content uses Play Billing; show truthful product descriptions and store-localised prices; test restores, cancellation, pending purchases and refunds.
- [ ] Store listing: app icon 512×512 PNG (32-bit, alpha, max 1 MB); short description max 80 characters; feature graphic 1024×500 JPEG or 24-bit PNG with no alpha; 2–8 phone screenshots. Highly recommended for games: at least 3 portrait 1080×1920 screenshots or 3 landscape 1920×1080 screenshots depicting actual gameplay.
- [ ] No copied competitor assets/screenshots/branding or claims; title/trademark availability checked.
- [ ] Complete pre-launch report, Android device matrix, crash/ANR checks and internal/closed testing.

No checklist guarantees approval. Check current Play Console policy status immediately before submission.

## 9. Tooling decision: Unity CLI + Claude Code + Codex

### The tool names are different
- **Unity standalone CLI (`unity`)**: a newer experimental command-line tool for installing/managing Editors and related automation. Unity documents that it is experimental; to control the Unity Editor through Unity CLI, the Unity Pipeline package is required.
- **Unity Editor command line**: call the actual `Unity.exe` with `-projectPath`, `-batchmode`, `-runTests`, `-executeMethod`, etc. This is the reliable path we should use for automated tests and builds.

### Recommended workflow
- Keep Unity Hub + Editor as the interactive source of truth.
- Use Editor command line for repeatable EditMode/PlayMode tests and AAB builds.
- Optionally use standalone Unity CLI for installation/version-management after checking `unity --help`; do not make the experimental Pipeline integration a blocker for the game.
- Claude Code and Codex work in the project root, with Git initialized first.
- Keep a concise root `AGENTS.md` for Codex; keep `CLAUDE.md` for Claude-specific entry rules and tell Claude to read `AGENTS.md` and the relevant game brief. Avoid duplicating huge documents into both instructions.
- Use Claude Code as the default implementation agent (unless Codex is more economical for your current access); use Codex read-only for milestone review, or reverse the roles. One writer per task; never both edit the same scenes/scripts at once.
- Use narrow tasks: one system, defined file scope, acceptance checklist, exact Unity test command and a short result report. Avoid broad prompts such as “build the whole game” and avoid repeated full-project summaries.
- Never run unattended `--yolo` / full-access mode for project writes. Use workspace-scoped write permissions and approval prompts; use read-only mode for review.

### Unity test command template (Windows)

```powershell
$Unity = "C:\Program Files\Unity\Hub\Editor\<6000.3.xf1>\Editor\Unity.exe"
$Project = "D:\UnityProjects\CargoFlow"
$Results = "$Project\Artifacts\Tests\editmode-results.xml"
$Log = "$Project\Artifacts\Logs\editmode.log"
New-Item -ItemType Directory -Force (Split-Path $Results) | Out-Null
New-Item -ItemType Directory -Force (Split-Path $Log) | Out-Null
& $Unity -batchmode -projectPath $Project -runTests -testPlatform EditMode -testResults $Results -logFile $Log
```

Unity's 6000.3 Test Framework command reference documents `-runTests`, `-testPlatform EditMode/PlayMode` and `-testResults`. Do not add `-quit` to the test invocation: Unity's current Test Framework reference says `-quit` is not supported while tests are running. Build scripts may use a separate `-executeMethod` workflow and exit after the build method finishes.

## 10. Immediate next sequence

1. Confirm Play Console account type and whether it is a personal account created after 13 Nov 2023.
2. Create the new Unity 6.3 LTS Universal 3D/URP project in `D:\UnityProjects\CargoFlow` (or confirm the chosen path).
3. Set Portrait, Visible Meta Files and Force Text; switch to Android Build Profile; verify Android SDK Platform 36 is available.
4. Initialise Git and create the first baseline commit before either agent writes code.
5. Download Kenney Factory Kit and Conveyor Kit from official sources, archive original ZIPs/licences, inspect and register. Do not yet import all models into the project.
6. Add `AGENTS.md`, `CLAUDE.md`, a concise architecture map and a task template.
7. Implement deterministic core + Level 01 greybox; run tests from Unity Editor CLI.
8. After the first gameplay loop works, integrate the IAP boundary and test Unity IAP in an internal Play track once the app/package and product IDs exist.
9. Build the Cargo Flow level editor/validator before scaling beyond the first 8–10 authored tutorial levels.
10. Create 30 launch-quality levels first, then target 50 if quality permits; expand toward 1,000 with curated updates.

## 11. Decisions that remain open

- Play Console account status/type and account creation date.
- Final Cargo Flow product name / package ID / developer identity.
- Whether the first release includes only optional IAP or also ads (recommended: optional IAP only; no ads initially).
- Exact launch level count after first content-production tests (proposed 30 minimum, 50 stretch).
- Product pack pricing and country availability. Prices must be configured in Play Console, not hardcoded in the game.
