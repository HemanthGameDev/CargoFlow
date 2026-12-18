# CargoFlow — Latest Session Handoff (read this first in a new session)

**Last updated:** 2026-12-07 (follow-up adds local records, a prominent live 3D shop preview, and visible Calm Motion confetti; all current follow-up work is uncommitted on branch `production/checkpoint-2026-12`).
**Project:** `D:\CargoFlow` · Unity 6000.3.9f1 · URP 17.3.0 · Android-first, landscape-only, Web later
**Roadmap (approved 2026-12-07):** `D:\CargoFlow_Reports\PRODUCTION_PLAN\00–15` — milestones and gates in doc 14.
Older planning bundle: `E:\CargoFlow_Opus55_Production_Handoff_FINAL_v003.zip` (no v004 exists).

## Phase 1 — Safe Git checkpoint and push (2026-12-07)

- Branch `production/checkpoint-2026-12`; commit `5c986ab380374461c40cf5ad31d1ceadd5beca4c` (`Checkpoint: gameplay fixes, monetization and visual polish`). Existing branch preserved; no history rewritten.
- Push succeeded to the configured `origin`; upstream tracking is set. 106 Git LFS objects (8.2 MB) uploaded.
- 114 files included across gameplay/planning fixes, levels 18–25, edited levels 5–17 scenes, tests, monetization, Unity assets and metadata, package/Android configuration, and this handoff. Full list archived at `Documentation/Production/SESSION_HANDOFF_ARCHIVE/2026-12-07_PHASE1_CHECKPOINT.md`.
- Previous tests recorded: 50 EditMode classes / 898 tests for chapter/economy/shop; earlier M1 46 classes / 850 tests and Level 07 Play Mode. Current latest-session compilation recorded 0 errors; regression field was a placeholder, so the newest LevelPlayability/Monetization suites are pending. No Android/WebGL/device test claimed.
- Production AdMob identifiers are public IDs; plugin settings asset rests on Google's test App ID. Android application ID remains template pending owner approval. `remove_ads` Play Console product and AdMob Play listing are not set up.
- Known visuals: floor slab seams, fallback arrow glyphs, mobile bloom omitted, Editor Gizmo icon in captures, audio quality unverified. Owner should play Levels 1–25, particularly 11/12, and inspect coin popup and shop previews.
- Exact next tasks: owner play-through and notes; run new EditMode suites in the existing Editor; resolve approved visual/playability feedback; confirm application ID; then follow milestone gates for Play Console/IAP, Android/device and WebGL checks. Do not start Phase 2 until the owner asks.
- See the archive for the complete 114-path file list and Phase 1 evidence.

## Follow-up — local records, AdMob mapping, shop and celebration (2026-12-07)

- User supplied the exact AdMob production identifiers. `AdUnits.Production` matches all four values: App ID `ca-app-pub-9179665325040324~3151563789`; interstitial `/4351422828`; rewarded undo `/6834115937` (`CargoFlow_Rewarded` in the dashboard); rewarded double coins `/4016380905`. The undo offer is paid only on the reward callback; the coin popup uses its separate rewarded placement. Interstitial pacing occurs only when leaving a won level, subject to chapter/tutorial, wins and time caps.
- Release Android builds select the production IDs. Editor/Development/`CARGOFLOW_TEST_ADS` builds use Google's test IDs. `GoogleMobileAdsSettings.asset` stays on the test App ID at rest; the build hook writes the selected Android App ID before the plugin's manifest step and restores the test ID after a successful build. Local project config is correct; AdMob dashboard setup, Play listing approval and live serving were not verified.
- The AdMob App ID is not the Android package identifier. Player Settings remain at the Unity template identifier because `com.hemanthgamedev.cargoflow` is still pending owner approval. The stale MonetizationTests assertion was corrected to preserve this gate.
- The existing CARGO SHOP is already implemented with eight coin-earned cosmetic skins, Remove Ads status/pending store handling, privacy options and 3D parcel previews. No cash currency bundles or paid gameplay offers were added from the visual references.
- Added a local-only `DEPOT RECORDS` board to the Home menu. It ranks this device's recorded campaign level best scores and stars. The `GLOBAL · LATER` tab is disabled; online ranking remains gated on audience/account decisions and M12. No remote player names or scores are fabricated.
- Receiver confetti is already shared by every campaign level win through `CargoFlowPlanBootstrap` / `GameFeelDirector`; it fires two volleys from both sides of every receiver when Reduced Motion is off. No scene edits were needed.
- Changed files: `Assets/_Game/CargoFlow/Gameplay/UI/HomeMenu.cs` and `Assets/_Game/CargoFlow/Tests/EditMode/MonetizationTests.cs`. The checkpoint branch was `ea1151c` before these uncommitted changes. No commit or push was made.
- `git diff --check` is clean. The reported CS0117 was fixed by replacing unsupported `HorizontalWrapMode.Truncate` with `HorizontalWrapMode.Wrap`; no remaining horizontal `Truncate` enum use was found. Unity CLI `unity status` could not determine which Editors are running, so the Editor compile, EditMode tests and Play Mode inspection remain unverified. Historical 50-class/898-test and M1 46-class/850-test results remain historical only.

## Follow-up — shop visibility and win confetti (2026-12-07)

- Shop issue traced: the Home scene keeps the real parcel model under the inactive name `ParcelTemplate`, while levels call it `PF_CF_Parcel`; the old studio only searched the latter. The studio now finds both names and renders the real owner model, never a substitute box. The shop has a large featured 3D view, preview selection separate from buying/equipping, and the selected model updates live with the selected skin dye. Existing eight coin-earned skins and store/privacy controls remain in place.
- The shop card is 1540×940 at its 1920×1080 reference size, with a 500×560 featured panel and a three-column, three-row tile grid. Canvas scaling matches width on landscape ratios narrower than the card to avoid horizontal clipping; visual inspection on device is pending.
- Confetti issue traced: `Celebrate()` skipped all confetti when Calm Motion was on (the saved setting noted in the prior handoff). Wins now show a smaller, slower board confetti burst in that mode; receiver cannons remain disabled for Calm Motion. All campaign levels use the shared `CargoFlowPlanBootstrap` / `GameFeelDirector` path.
- Changed files for this follow-up: `Gameplay/UI/ShopPanel.cs`, `Gameplay/UI/SkinPreviewStudio.cs`, `Gameplay/Feel/GameFeelDirector.cs`, and `Gameplay/Feel/FeelParticles.cs`. No scene, prefab or project settings were edited. The local records, package-ID test and handoff changes listed above remain uncommitted too.
- `git diff --check` is clean. `unity status` still cannot detect an Editor, so compilation and visual inspection of the shop/confetti remain pending; no tests were run. Historical test counts above are not evidence for these latest changes.
- Exact next task: open the already-running Unity Editor connection, compile, then view the shop in landscape and win a level with Calm Motion both on and off. Check the large preview, skin selection and coin actions, all campaign levels' shared celebration, and narrow landscape scaling. If the Editor connection remains unavailable, reopen Unity 6000.3.9f1 on this project and retry `unity status`.

## Follow-up — real parcel preview and layout pass (2026-12-07)

- Owner clarified that shop previews must use the real parcel. `SkinPreviewStudio` now searches for `PF_CF_Parcel` in gameplay scenes and `ParcelTemplate` in the Home scene, where the real model is intentionally inactive. Skin selection repaints this real model and updates the large rotating preview; the generated box fallback was removed.
- Refined tile spacing and featured-panel height to clear the footer and adjusted canvas scaling to fit landscape aspect ratios narrower than the shop card.
- Unity Editor compilation and visual checks remain pending because `unity status` cannot identify a running Editor. No tests run. Current branch `production/checkpoint-2026-12`, HEAD `ea1151c3e9d90a539e4b07544c2437c810cea592`; changes are uncommitted/unpushed.

### Next tasks

1. In the already-open Unity Editor, inspect the new Records button and panel at landscape aspect ratios; verify empty-state and long-list scrolling. Then run `CozyUiTests` and `MonetizationTests` one class at a time after confirming the Editor connection.
2. Play Levels 1–25, especially 11/12, inspect the shop's 3D previews and reward popup, and view receiver confetti with Reduced Motion off. Owner play-through is still required to judge level fun.
3. Test AdMob using a Development Build first. Verify production placements in the AdMob dashboard and Play listing before any release build; do not tap live ads.
4. Keep global online leaderboard disabled until audience and account decisions are approved for M12. Confirm the Android package ID separately from the AdMob App ID.
## How to start a new session

Paste this into a fresh Claude Code session opened on `D:\CargoFlow`:

> Read `AGENTS.md`, `CLAUDE.md`, then `Documentation/Production/SESSION_HANDOFF_LATEST.md` and
> `D:\CargoFlow_Reports\PRODUCTION_PLAN\14_MILESTONE_BACKLOG_AND_APPROVAL_GATES.md`. Verify `git status`, `unity status`,
> branch `production/checkpoint-2026-12`, and pushed handoff commit `8a93855`. The Phase 1 checkpoint is already committed
> and pushed. Preserve the current uncommitted follow-up in `HomeMenu.cs`, `MonetizationTests.cs`, `CLAUDE.md`, this handoff
> and the session archive; it adds local campaign records and corrects the package-ID approval test. Ask me for play-through
> notes on Levels 1–25, especially 11/12, the coin popup and the shop's 3D parcels.
> Do not claim Play Console billing or store verification. Run the pending EditMode suites in the existing Editor after
> the owner review, then follow the approved milestone gate. Do not begin Phase 2 until I ask.

## Polish + AdMob production IDs (2026-12-07; checkpointed and pushed)

Owner request (one message): Levels 12 and 11 unbeatable; use the CF_Merger_v001 asset for the merger; tutorial text
too big/complicated; the tutorial says RUN although the flow is not finished — only invite RUN when the route really
completes (all levels); a coin pop-up; rewarded + interstitial ads; 3D view of how a skin looks in the shop (owner's
reference screenshots of other shops/leaderboards were for look only — no leaderboard was built); confetti/firecrackers
from both sides of the receiver; AdMob production IDs with two rewarded units; handoff.

**Git:** the pre-change checkpoint commit was **refused by the permission classifier**, so instead a file backup was made:
`D:\CargoFlow_Reports\backups\2026-12-07_pre_admob_polish\` (`tracked_changes.patch` = `git diff` vs `513c084`,
`untracked_files.tgz`, `git_status.txt`, `HEAD.txt`, `Levels_scenes\` = all level scenes before the merger patch).
HEAD is still `513c084`; nothing committed or pushed this session.

### Root causes found
- **Levels 12 and 13 could not be won** (and any level with diverters/mergers but no corners): the HUD and
  tap-to-edit keyed on `PlanSession.OffersCorners`. With 0 corners the wide HUD showed only STRAIGHT/UNDO/RESET/RUN
  (no Merger, Diverter or ROTATE) and a placed diverter could not be selected, so the "B → RIGHT" rule was unreachable.
  Fix: new `PlanSession.OffersShapes` (corners or any junction/diverter/merger) used for `EditsPlacedPieces`, the HUD
  layout/tool build/refresh (`PlanHud`), and the placement preview (`PlanBoardView`). A tool the level hands out none
  of is shown dimmed (Corner included).
- **Merger art:** every level scene (05–25) had `ConveyorVisualSet.mergerPrefab` empty (the diverter test room they are
  copied from has no merger), so mergers were the procedural stand-in. Now `PF_CF_Merger` (built from the owner's
  `Art/CF_Merger_v001/CF_Merger_v001.fbx`, unchanged) is set: builder `CF_LevelSceneBuilder.UseMergerArt` on every
  rebuild, and menu *CargoFlow ▸ Levels ▸ Use Merger Art In Level Scenes* patched the 21 existing scenes (one line
  each, nothing else touched).
- **Level 11:** its intended solution wins when laid through the player's controls (verified). Its problem was the
  merger shown as the stand-in; with the real merger model the direction reads correctly. **Owner to re-play L11.**

### Changes
- `Gameplay/RouteProbe.cs` (new): silent dry run of the real simulation (tries each answer when a junction asks, max 32
  replays); cached per `PlanRevision`. `PlanHud.RouteReady` → RUN only glows when the plan delivers every parcel.
  `PieceLesson` takes a `routeReady` check: the hand points at RUN only then; with every piece down but the route wrong,
  the caption says "Almost! Check where each belt points". Presentation only — the player can still RUN and fail.
- Simpler/smaller text: status line 26 px (wide) / 32 px (portrait) instead of 32/40; "Tap a type to switch its way."
  (was a 20-word sentence); "Diverter picked: ROTATE or REMOVE."; tutorial caption card 740×124 with 32 px text.
- Coin popup `Gameplay/UI/CoinRewardPopup.cs` (new): after the stars, a modal "COINS EARNED!" card (coin pile on turning
  rays, "+50", COLLECT; "x2 COINS" with an AD tag only when the double-coins rewarded ad is ready). x2 doubles only on
  the ad's reward callback, then collects by itself; coins fly from the pile into the purse. Replaces the old small
  "x2 AD" button on the win card.
- Receiver confetti: `FeelParticles.ConfettiCannon` + `GameFeelDirector.FireReceiverCannons` — on a win, two volleys of
  confetti with gold sparks from both sides of every receiver (beside its opening), with a pop sound; off under CALM
  MOTION. Confetti pool 260 → 560.
- Shop 3D previews `Gameplay/UI/SkinPreviewStudio.cs` (new): a studio at y −600 copies the scene's own `PF_CF_Parcel`
  (instanced, scripts/tags/colliders removed, art unchanged), dyes it per skin (`SkinPainter.PaintParcel`, new,
  extracted from `Paint`) and renders a 256 px picture per tile; the worn skin keeps turning. Play Mode only; falls back
  to the flat icon when the scene has no parcel model. Released when the shop closes.
- **AdMob** (`Monetization/AdUnits.cs` rewritten): two separate sets.
  - Development = Google test IDs (App `ca-app-pub-3940256099942544~3347511713`, interstitial `/1033173712`, rewarded
    `/5224354917` for both offers). Used in the Editor, every Development Build, and builds with define
    `CARGOFLOW_TEST_ADS`.
  - Production = owner's IDs: App `ca-app-pub-9179665325040324~3151563789`; interstitial `/4351422828`;
    rewarded +1 UNDO `/6834115937` (CargoFlow_Rewarded); rewarded x2 COINS `/4016380905`. Release builds only.
  - `Monetization/Editor/CF_AdMobBuildConfig.cs` + `CargoFlow.Monetization.Editor.asmdef` (new, Editor only): before the
    plugin's manifest step (order −100 < 0) writes the matching App ID into
    `Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset`; after a successful Android build puts the test App ID
    back. The asset at rest keeps the test App ID (test-checked). If a release build fails midway, the asset may be left
    with the production App ID; the next build sets it again.
  - `RewardedOffer { ExtraUndo, DoubleCoins }`; `IAdService.CanShowRewarded(offer)` / `ShowRewarded(offer, done)`;
    `AdMobAdService` keeps one loaded ad per offer from its own unit (never borrows the other's). Reward only in the
    `RewardedAd.Show` reward callback; close/fail never grants. UNDO uses ExtraUndo only, the coin popup DoubleCoins only.
  - Unchanged: UMP consent first (`ConsentInformation.Update` → form → `CanRequestAds` → initialise), child treatment
    (`AgeRestrictedTreatment.Child`, max rating G, `TagForUnderAgeOfConsent`), interstitial pacing (`AdPacing`: not in
    chapter 1/lessons, every 3 wins, ≥ 3 min apart, 4 min grace), IAP (`UnityIapPurchaseService`, `remove_ads`).
  - Web: `CargoFlow.Monetization` is Android + Editor only; the new Editor assembly is Editor only; `CargoFlow.Gameplay`
    references no SDK (test-checked). **No WebGL build was made** — whether the Google package's own DLLs are excluded from
    WebGL by their importer settings is unverified.
- Tests: `LevelPlayabilityTests` (new): every level 05–25 is won using only player controls (tool, ROTATE, tap, select
  diverter, flip type); every level with shaped pieces gets the full tool set; Level 01 keeps the simple one;
  `RouteProbe` true for each solution and false for an empty plan; probe follows plan edits (Level 12 undoing the B rule);
  the lesson points at RUN only when ready; every level scene references `PF_CF_Merger`. `MonetizationTests`: dev/prod
  sets, build-type selection, settings asset at rest, per-offer rewarded, coin popup (double only when paid; collect only
  without an ad). `ChapterLevelsTests` solution helpers made `internal` for reuse.

### Verification (this session)
- Compile: 0 errors (`script recompile_status`: completed, no errors).
- REGRESSION_PLACEHOLDER

### Not done / needs the owner
- Google Play Console not set up: `remove_ads` product not registered; no billing or store verification claimed. AdMob
  app not linked to a Play listing yet. Release ads will only serve once AdMob approves the app.
- No Android build, no device, no WebGL build made this session. Never tap live ads on your own phone — use a
  Development Build or define `CARGOFLOW_TEST_ADS`, or register the phone as an AdMob test device.
- Child-directed treatment left exactly as it was (owner to confirm the audience; memory records "mixed audience incl.
  kids").
- No leaderboard (the reference images showed one; online leaderboards are milestone M12/G6 and need accounts).

## Chapters, Chapter 3 rules, coins and skins (2026-12-07, owner request "add all these properly … commit and go")

Owner asked (same day, after M1): centred level title / bulb hint, centred corner icon, top-down placement with
particles and a fall impact, a hand tutorial for each new piece in Chapter 1, more levels in three chapters (learn /
play / obstacles), few undos and timers later, cargo skins bought with coins, IAP to remove ads. Commits on
`production/checkpoint-2026-12` (local only, **not pushed** — no GitHub sign-in on this machine):

- `b8e67db` M1 (ledger, score, mistakes on the result cards).
- `5f740ed` HUD level card ("LEVEL 7" centred, bulb before the goal), centred piece icons, set-down placement
  (`FeelTweens.SetDown`) with dust + glints, fall whoosh/thud/impact (`FeelParticles.Impact`).
- Commit "Chapters 1–3, Chapter 3 rules, coins, cargo skins and shop" (the commit after `5f740ed`; see `git log`):
  everything below.

### Chapter 1 lessons (one new piece per level)
- `Gameplay/Tutorial/PieceLesson.cs` (new): `LessonHint` (piece, cell, facing, optional sort rule) and a stage machine
  PickPiece → TurnPiece → PlacePiece → (SelectSorter → SetSort) → FinishRoute → PressRun → Watch/TryAgain → Done.
  Reads the plan only; if the player goes their own way it stops pointing.
- `TutorialOverlay`: lessons replace the per-piece cards; round soft spotlight (`SpotSprite`, `SpotRadius`), ring
  frame, caption at the top of the screen (not the middle). Hints: L2 Corner, L3 T-junction, L4 Cross, L5 Diverter,
  L6 Merger, L7 Diverter + sort B→RIGHT. Level 8 keeps the sorting card. Seen flags `cf.tutorial.piece.<Kind>`.

### Chapters 2–3 as data (Levels 9–17)
- `Gameplay/Levels/AuthoredLevels.cs` (new): `LevelSpec` (5×5, every free cell buildable, crates, undo limit, plan
  seconds, intended solution). Ch.2 "On the Job": 09 Long Haul, 10 Split Shift, 11 Two Lines, 12 Top Shelf,
  13 Three of a Kind. Ch.3 "Rough Floors": 14 Crates in the Way (3 undos), 15 Stockroom (2 undos, 1:00),
  16 Rush Order (3 undos, 1:15), 17 Night Shift (2 undos, 1:30).
- `LevelCatalogue`: 17 entries with `Chapter`; `ChapterNames`, `ChapterName()`, `NumberOf()`.
- `LevelDefinition`: ids 9–17, `UndoLimit`, `PlanSeconds`, `Lesson`.
- Scenes `Scenes/Levels/CargoFlowLevel09…17_*.unity` built by `CF_LevelSceneBuilder.BuildAuthored()` (menu
  *CargoFlow ▸ Levels ▸ Build Level Scenes (05 onwards)*; copies of the diverter test room, machines only placed) and
  added to Build Settings after Level 08.
- Home map pages by chapter: one track page per chapter, ◀ ▶ arrows beside the chapter sign, the sign reads
  "CHAPTER 2 · ON THE JOB"; locked chapters can be looked at but nothing locked is chosen.
- Loading sign: "LEVEL 9 · CHAPTER 2", "LEVEL 14 · CHAPTER 3 · 3 UNDOS", "LEVEL 15 · 1:00 ON THE CLOCK".

### Chapter 3 rules
- Undo limit: `PlanSession.UndoLimit/UndosUsed/UndosLeft/RefillUndos()`; Undo and Reset each cost one, refused at 0
  (`PlanResult.NoUndosLeft`, message "No undos left…"); refilled when the player returns to planning after a run.
  `PlanHud` shows a count badge on UNDO and disables it at 0.
- Planning clock: `Gameplay/PlanTimer.cs` (`PlanClock` logic + `PlanTimer` chip). Counts only in Plan mode, app
  focused, settings closed, intro camera finished; red and ticking under 10 s; at 0 the run starts with whatever was
  built; full again for each new attempt.
- Crates: `PlanSetup.IsObstacle/Obstacles` (not buildable; a parcel driven into one stops like a wall).
  `Gameplay/ObstacleDresser.cs` stacks two boxes + one on a wooden pallet per crate cell, built at level start from
  copies of the scene's own parcel model (instanced and scaled only; the owner's asset is not changed).
  `RunController` drops a parcel against the stack height.

### Coins, skins, shop, store seam
- `Gameplay/Economy/Economy.cs`: `ISaveStore` (PlayerPrefs / memory), `Wallet` (`cf.coins`, cap 9,999,999),
  `CoinRewards.ForStars(bestBefore, stars)` = 20 first clear + 10 per new star (replays pay nothing).
- `Gameplay/Economy/CargoSkins.cs`: 8 skins (Classic free; Mint/Sky 120, Berry/Sunshine 200, Lilac 300, Night 450,
  Gold 800), `cf.skin.owned.<id>`, `cf.skin.equipped`; `SkinPainter` dyes only cardboard material slots through
  property blocks at level start (Classic = no change at all; type tags never dyed; no material/model edited).
- `Gameplay/Economy/StoreServices.cs`: `IPurchaseService` / `IAdService` with **offline** implementations
  (`OfflinePurchaseService` answers Unavailable; `NoAdService` shows nothing), `Products.RemoveAds`,
  `Entitlements` (`cf.ent.noads`, granted only when a store confirms). **No billing or ad SDK was added** — needs
  owner approval, A3 application id and a Play Console app (gate G6/G7 in doc 14).
- `Gameplay/UI/ShopPanel.cs`: CARGO SHOP card (purse, 8 tiles buy/USE/WORN, note line, REMOVE ADS · COMING SOON,
  DONE). Home: SHOP sign beside CREDITS, coin purse under the star count (tap opens the shop). Win card: "+N" coin
  sticker.
- Icons added: `CozySkin.Clock`, `CozySkin.Coin`.

### Tests (new)
`PieceLessonTests` 13, `AuthoredLevelsTests` 39, `ChapterThreeRulesTests` 16, `EconomyTests` 13,
`CozyUiTests.Map_PagesByChapter…`; `ChapterLevelsTests.Scene_IsDressedForItsLevel` now covers Levels 05–17.

### Verification (2026-12-07, open Editor PID 2176, Device Simulator view captured at 1280×720)
- Compile 0 errors. Full EditMode regression one class at a time: **50 classes, 898/898 passing** (before the last
  three small fixes); after them `EconomyTests` 13/13, `CozyUiTests` 18/18, `GameFeelTests` 10/10.
- Play Mode, Level 15: 4 crate stacks on pallets, clock chip counting (0:28 seen), UNDO ×2 badge; left alone, the clock
  hit 0 and the run started by itself (empty route → PARCEL LOST!, chip hidden during the run).
- Play Mode, Home: title shows SHOP beside CREDITS and the coin purse under 21/51 stars; level select shows
  "CHAPTER 1 · LEARN THE ROPES" with ◀ ▶; CARGO SHOP card renders 8 tiles, purse, REMOVE ADS / COMING SOON, DONE.
- Play Mode, Level 09: solution laid through `PlanSession` → LEVEL CLEAR, SCORE 1,000, 3 stars, "+50" coin sticker
  (moved off the ribbon after the first capture showed it covering the "L").
- Save hygiene: the test win's keys (`cf.stars/score/cleantime.Level09_LongHaul`, `cf.coins`) were deleted; the owner's
  save has no coin keys yet, so on the next Home visit the owner gets a one-time **350 coins** for the 21 stars already
  earned (`CoinRewards.SettleEarlierStars`). `cf.feel.reducedMotion` = 1 (owner's CALM MOTION) left as is — that is why
  placement shows a pop instead of the set-down drop. Editor left on the Home scene, auto-tick off, nothing dirty.
- `ProjectSettings/EditorBuildSettings.asset` saved with Levels 09–17 (additions only).

### Not done / not verified
- No physical Android device, no 16:9 capture (the simulator ignores custom resolutions), no real store or ads (needs
  owner approval of a billing/ads package, A3 application id, Play Console app). Remove Ads therefore says COMING SOON.
- Level fun/difficulty is checked only by tests (each level solvable, fails empty, uses every piece) — needs the
  owner's play-through. Levels 16–17 clocks (1:15, 1:30) are first guesses.
- Not pushed (no GitHub sign-in on this machine).

## M1 — Delivery ledger, score, mistakes (2026-12-07, verified in the Editor, not committed)

- `Simulation/Run/DeliveryLedger.cs` (new): `LedgerResult` (Delivered, WrongDestination, WrongType, WrongSide, DockFull,
  Lost, Jammed, Looping, NotDelivered, NotReleased), `LedgerEntry` (sequence, parcel, type, assigned/actual dock, tick,
  result), `DeliveryLedger.Of(state, lastResult)` — derived only from run state, manifest order, never alters the run.
- `RunSession.Ledger` property (only change to RunSession).
- `Simulation/Run/ScoreRules.cs` (new): published rules (+100/delivery, +500 complete, +300 clean, +40 per unplaced
  piece cap 5, −150 per failed run, optional challenge time bonus cap 300, floor 0); `ScoreBreakdown`.
- `Gameplay/Feel/RunRating.cs`: `RunRating.UnplacedPieces(plan)`; new `ScoreStore` (PlayerPrefs `cf.score.<id>`,
  `cf.cleantime.<id>`; moves to the versioned save in M10).
- `Gameplay/Feel/GameFeelDirector.cs`: tracks `PlanSeconds` (Plan mode, focused app), `FailedRuns`, `LastScore`; win
  card now 660×540 (wide) with SCORE count-up, MISTAKES line and ledger chips; NEW BEST also for a best score.
  `ScoreLine(int)` formats "SCORE 1,240".
- `Gameplay/UI/LedgerStrip.cs` (new): one chip per parcel (type letter on type colour; badge tick/cross/dot), collapses
  to "DELIVERED n / m" above 10 parcels, shrinks to fit narrow panels. `CozySkin.Cross` icon added.
- `Gameplay/PlanHud.cs`: result panel shows the ledger strip (`ResultLedger`), rebuilt only when the result changes;
  result body anchors moved up to make room (wide 0.50–0.80, tall 0.48–0.80).
- Tests: `Tests/EditMode/DeliveryLedgerTests.cs` (18 tests).
- **Editor verification (2026-12-07, Editor open, PID 2176):** import created the 4 `.meta` files; compile 0 errors.
  Full EditMode regression, one class at a time via the `unity` CLI: **46 classes, 850 tests, all passing**
  (`DeliveryLedgerTests` 18/18, `CozyUiTests` 17/17, `GameFeelTests` 10/10, `ScannerTapAndHudTests` 16/16,
  `SettingsPanelTests` 9/9, `TutorialTests` 9/9, `ChapterLevelsTests` 13/13, scene suites all green).
- **Fixed during verification (not an M1 regression):** `ProjectSettings/EditorBuildSettings.asset` in checkpoint
  `d291a5e` did **not** list the Level 05–08 scenes (the builder had added them in memory only), so
  `ChapterLevelsTests.Scene_IsDressedForItsLevel(Level05–08)` and `CozyUiTests.Build_StartsOnTheMap_...` failed and the
  map could not load Levels 5–8. Restored with the builder's own `CF_LevelSceneBuilder.AddToBuild` (scene list only,
  no scene rebuilt): 4 entries after CrossJunctionLevel. Both classes then passed.
- **Play Mode (Level 07, owner's Device Simulator = 2340×1080 landscape):** route placed through `PlanSession` (same
  calls as the HUD). Without the B sort rule → "WRONG PACKAGE!" panel with 4 chips A✓ B✗ B○ A○. With B→RIGHT →
  "LEVEL CLEAR!" card: SCORE 750 (4×100 + 500 − 150 for the failed run), "1 MISTAKE" in terracotta, First-try star
  grey, 4 green chips on the card and in the side panel; `cf.score.Level07_SortItOut` was written as 750.
  Afterwards: score key deleted, `cf.stars.Level07_SortItOut` = 3 (owner's) unchanged, auto-tick off, Home scene
  reopened, nothing dirty. **Not checked:** 16:9 1920×1080 — the play view is the Device Simulator, which ignores
  custom resolutions; the owner's simulator device was left alone. Check by switching the simulator to a 16:9 device.
- Console after the session: no game errors (6 errors/4 warnings were from CLI typos, the simulator refusing a custom
  resolution, and expected negative-test warnings).
- Not committed: awaiting owner approval (5 modified scripts, 4 new scripts + .meta, build settings, this handoff).

## M0 — Safety checkpoint (2026-12-07)

- Owner approved A1 (plan), A2 (local checkpoint, **no push**), A4 (landscape), A5 (instructions). A3 (application id)
  **pending**: owner's candidate `com.hemanthgamedev.cargoflow` is recorded only; Player Settings still hold the
  template id. No Play Console app, no upload.
- Branch **`production/checkpoint-2026-12`**, commit **`d291a5e`** "Checkpoint: all CargoFlow work since deterministic
  Run Mode" (616 files; 116 LFS files; `git lfs fsck` OK). `main` still at `830aff2`. **Not pushed.**
  Offline backup: `D:\CargoFlow_Reports\backups\2026-12-07_git_checkpoint\` (git bundle of both branches + LFS objects).
  Included file list: `D:\CargoFlow_Reports\PRODUCTION_PLAN\CHECKPOINT_2026-12_FILE_LIST.txt`.
- Pre-commit review: no secrets/keystores found (only empty Unity default fields); excluded only `.gitignore` items
  (Library, Temp, Logs, UserSettings, obj, .vs, *.csproj, *.sln). Noted: `organizationId`/`cloudProjectId` in
  ProjectSettings (Unity Cloud link, identifying but not secret); `SENTIS_ANALYTICS_ENABLED` define from
  `com.unity.ai.inference` (privacy review at G6); Kenney kit FBX in `Art/ThirdParty/` have no licence file beside them
  (CC0; licences are in `D:\Assets_Archive\CargoFlow\Licences\`) — copy them in during the next asset task.
- After the commit (uncommitted, on the checkpoint branch): `AGENTS.md` and `CLAUDE.md` rewritten (A5);
  `ProjectSettings.asset` `allowedAutorotateToPortrait`/`PortraitUpsideDown` = 0 (landscape left/right only, A4).
  Editor was closed while editing; open the Editor once to let it load the setting (expect no other change).
- UI canvases already scale by height in landscape (`matchWidthOrHeight = 1`), so no stretching; full aspect-ratio
  checks are part of M3/M5.
- Physical Android devices: none named yet — matrix in `PRODUCTION_PLAN\15_TEST_DEVICE_MATRIX.md`, all PENDING.

## Working rules learned (keep)

- Verify through the **already-open Editor** with the `unity` CLI (`unity status`, `unity recompile --project-path D:/CargoFlow`,
  `unity command ... script eval --file x.cs`, `unity command ... test run --mode EditMode --filter <FullClassName> --filter-type TestName`).
  Never start a second Editor or a batch-mode import. Play Mode: `editor.playmode start|stop` (dot, not space);
  when the Editor is unfocused frames stop — `editor set_auto_tick --enabled true`, and set it back to false after.
  `test run` only reports names of failing tests; get the message by invoking the test method via `script eval` +
  reflection. Class list: `test list --mode EditMode` (key `FullName`). Write scratch files with LF endings.
- **Memory is tight** (16 GB machine; the Editor plus two import workers can leave < 300 MB available). Check
  `(Get-Counter '\Memory\Available MBytes')` before test suites or Play Mode. Run scene test classes one at a time.
- No commits/pushes without the owner asking. Many files are untracked (`Assets/_Game/` is largely untracked); back up
  before editing scenes (`D:\CargoFlow_Reports\backups\`).
- Protected: Source Machine (user's FBX), Scanner v002, original FBX/.meta, belt phase logic, `TickSeconds = 0.65`.

## Delight pass (latest task — plan `CARGOFLOW_DELIGHT_PASS_PLAN_V1.md`)

Owner asked for: tutorial first, pieces dropping in from above, an icon-first HUD, real cozy music and much better SFX,
Cinemachine + Splines, more levels, Blender assets if needed, a much better loading screen, more UI polish.

| Plan phase | State | Evidence |
|---|---|---|
| 1 Drop from above | Done. `FeelTweens.DropIn` (falls ~1.25 m, squash on landing, dust + thock); reduced motion appears in place | `GameFeelTests`; Play Mode screenshots |
| Loading screen (owner's extra ask) | Done. `UI/SceneFlow`: roller shutter with hazard edge, kraft sign (LEVEL n / name), conveyor carrying a parcel to a depot while loading, taped tip; fade under reduced motion | Play Mode screenshots |
| 2 Icon-first HUD | Done. Tool tiles draw the piece (`CozySkin.Icons`), count badge `×n`, selected tile lifts/glows; icon buttons with a word; goal strip (parcel → depot icons) | `Tests/EditMode/HudAssert.cs` + all scene HUD tests updated and passing |
| 3 Tutorial | Done. `Gameplay/Tutorial/`: `TutorialGuide` (event-driven steps Welcome → PickBelt → LayBelts → PressRun → Watch → TryAgain/Done; re-targets, no softlock), `TutorialOverlay` (dim with a hole, pulsing frame, tapping hand, caption with dots, SKIP; HOW TO PLAY story card; one NEW PIECE card the first time Corner/T/Cross/Diverter/Merger appears), `TutorialProgress` (PlayerPrefs `cf.tutorial.*`, `ResetAll`) | `TutorialTests` 8/8; full flow played in Play Mode on Level 01; New Piece card seen on Level 02 |
| 4 Music + SFX | Done. Original music composed offline (F major, 84 bpm, 16 bars): `Resources/Audio/Music/music_menu/plan/run.ogg` + `stinger_win/fail.ogg`; Planning and Run loops are the same length and start on the same DSP sample (`MusicDirector`, crossfade when the belts start/stop, ducks under stingers, `FeelSettings.MusicVolume`, silent in background on mobile). SFX: rendered takes in `Resources/Audio/Sfx/sfx_<sound>_<n>.ogg` (`SfxBank`, never the same take twice in a row; procedural fallback). Import settings in `Editor/CF_AudioImport.cs` | `MusicAndSfxTests` 4/4; seamless loop checked numerically. **Not listened to by the agent** — owner to judge by ear |
| 5 Cinemachine + Splines | Done. Packages **added**: `com.unity.cinemachine` 3.1.8, `com.unity.splines` 2.9.2 (owner asked). Menu: `MenuDiorama` has `CM_Title` / `CM_Levels` cameras with gentle Perlin drift, brain blends EaseInOut 1.15 s; menu parcels ride the `ParcelPath` spline. Level: `Feel/LevelIntroCamera` rides a Catmull-Rom spline (Spline Dolly + Rotation Composer) from beside the depot over the board and blends into the framed play view; waits for the shutter, tap skips, off under reduced motion, hands the camera back to `BoardCameraFraming`/`CameraJuice` | `CameraShotTests` 3/3, `CozyUiTests` 17/17; Play Mode: ride logged depot side → play pose, live camera handed over at ~1.8 s, screenshots mid-ride and settled |
| 6 Levels 5–8 | Done. `Level05_TwoDoors` (first diverter, one B parcel, two receivers), `Level06_SideRoad` (two sources, first merger), `Level07_SortItOut` (diverter **sorting rule**, A,B,B,A to an A and a B receiver), `Level08_RushHour` (merge then sort). Scenes `Scenes/Levels/CargoFlowLevel05..08_*.unity`, built by `Editor/Levels/CF_LevelSceneBuilder.cs` (menu **CargoFlow/Levels/Build Levels 05-08**; copies the diverter bench scene and places the owner's machines, receivers, parcels and scanner from the level data; machine geometry untouched) and added to Build Settings after CrossJunction. Receivers that accept one type carry an A/B sign on the roof (`PlanBoardView.AddDockSigns`). Level map spaces 8 stops. `UI/OneLineFit` keeps one-word labels (STRAIGHT, DIVERTER) on one line | `ChapterLevelsTests` 13/13 (each solution wins, a wrong plan fails, each scene is dressed); `CozyUiTests` journey 1→8; Play Mode: L5–L8 loaded, L7 and L8 solved and won |
| 7 Pause/Settings/intro card/props | Done. `UI/SettingsPanel`: one card on its own canvas: MUSIC and SOUNDS sliders, CALM MOTION toggle, HOW TO PLAY (brings every tip back); in a level it is the pause card (RESUME / RESTART / LEVELS) and holds a running run until it closes. Opened from a new gear button beside the house (`GameFeelDirector.OpenSettings`) and a gear sign on the title. New one-time **SORTING** tip card on the first level that sorts by tag (`TutorialProgress.SortingSeen`, cleared by HOW TO PLAY). Intro card = the loading shutter's LEVEL n / name sign (already in place). **No new Blender props**: levels 5–8 reuse the owner's machines | `SettingsPanelTests` 9/9, `TutorialTests` 9/9, `CozyUiTests` 17/17; Play Mode: settings from the title, pause during a Level 07 run (held at tick 4, resumed on close), sorting card on Level 07 |
| 8 Full regression + screenshots | Done. Every EditMode class run one at a time: **45 classes, 832 tests, all passing** (2026-12-06). Three old guards that assumed only four levels were brought up to date: `DiverterTests.TheBenchIsNotALevel` and `MergerTests.TheBenchIsNotALevel_AndHandsOutAllSixConveyors` now check that LevelIds match the map and no bench scene is a level; `PackageIdentityTests.Levels01To04_HaveNoTypesAndNoLists` now covers only levels 1–4, as its name says. Owner's open scene `Scenes/Dev/CargoFlowMergerTest.unity` restored | Editor Test Runner via `unity` CLI; Play Mode screenshots of title + settings, Level 07 pause, sorting card, Level 08 |

Notes for the next session:
- Music/SFX sources (C# composer, renders, encode script) live **outside the repo** in
  `D:\Assets_Archive\CargoFlow\Generated\Audio\` (`Composer/Program.cs`, `dotnet run -c Release -- <out>`, then `encode.sh`).
- Asmdefs: Gameplay references `Unity.Cinemachine`, `Unity.Mathematics`, `Unity.Splines`; EditMode tests reference the same.
- The decision "No DOTween / Cinemachine / Splines yet" below is superseded for Cinemachine and Splines (still no DOTween).
- The Editor's Mute setting (`cf.feel.muted`) was found OFF during this session; tests don't change it.
- Star records `cf.stars.Level05..08` written by the agent's own Play Mode runs were deleted afterwards; L1–L4 records are the owner's.
- To change a level 5–8 layout: edit its `LevelNN_*.cs`, then run **CargoFlow/Levels/Build Levels 05-08** (rebuilds those four
  scenes from the diverter bench scene; hand edits to them are lost) and `ChapterLevelsTests`.

## Current state (verified 2026-12-06 unless marked)

| Area | State | Evidence |
|---|---|---|
| Six conveyor families, package identity A/B/C, destination acceptance | Implemented (prior sessions) | Code present; owner-accepted |
| Ordered manifest + source queue (`ManifestEntry`, `Manifest.CreateStart`, `RunSession` release) | Implemented (prior sessions; the v003 bundle calls it "not implemented" — it is stale on this) | `Simulation/ManifestEntry.cs`, `SourceQueueTests.cs` |
| Deadlock + cycle (endless loop) failures | **Implemented this session** (G1) | `OutcomeKind.Deadlock = 5`, `Cycle = 6`; `RunNoProgressTests` 5/5 |
| Per-package Diverter sorting (A LEFT / B RIGHT, set in Plan, judged per parcel) | **Implemented this session**; Play Mode checked on the bench (A, B, A delivered LEFT/RIGHT/LEFT, Won in 9 ticks) | `DiverterSortTests` 14/14, `DiverterSceneTests` 55/55 (6 new); all other EditMode suites re-run and passing |
| Delivery ledger / result summary | **Not implemented** | — |
| Greybox leftovers in factory scenes | **Removed this session**: orange source plinth (`Cell_0_2` renderer), cardboard tray (`TrayBase`, `Rim_*` deactivated), raised `Board/FloorSurface` square (renderer off; factory root lifted +0.085 so its slab top = deck height -0.04), slab joint lines (scene material override on `CF_Depot_FloorSlab`) | Rendered check in Editor; `PerspectiveBoardTests` 15/15 |
| Game-feel layer (`Gameplay/Feel/`) | **Added this session**; Play Mode checked on Level 01 (Lifecycle scene, 1920x1080): place, run, win card with 3 stars, best saved as `cf.stars.Level01_FirstDelivery` | `GameFeelTests` 10/10; screenshots in the session |
| Cozy visual pass + level journey (map, next level, transitions, warm grade) | **Implemented this session (latest task)**; Play Mode checked at 1920x1080: Home map -> Level 01 -> win -> NEXT LEVEL -> Level 02 | `CozyUiTests` 11/11; screenshots in the session |
| Full EditMode regression after this session's changes | **All passing after the cozy pass** (every test class, one at a time; note several files hold differently named classes, e.g. `CornerVisualTests.cs` -> `CornerBeltPlacementTests` + `CornerBoardViewTests`, and Level02Builder/Editing/Recovery are parts of `Level02SceneTests`) | Editor Test Runner via `unity` CLI, 2026-12-06 |

### This session's changes

- `Editor/CF_GreyboxTrayCleanup.cs` — menu **CargoFlow ▸ Presentation ▸ Hide Greybox Tray In Factory Scenes**; idempotent;
  applied to the six factory dev scenes (Lifecycle, Corner, TJunction, CrossJunction, Diverter, Merger). Scene backups:
  `D:\CargoFlow_Reports\backups\2026-12-06_scene_cleanup\`.
- `Gameplay/RunController.cs` `TryRimTop` — a hidden rim no longer catches falling parcels (they fall to the floor).
- `Gameplay/BoardFraming.cs` `Corners` — an inactive must-see object (the hidden rims) is still framed, measured from its mesh.
- `Simulation/Planning/PlanSession.cs` — new `PlanAction` enum and `Acted(action, cell, result)` event, raised before
  `Changed`. Presentation-only; no rule changes.
- `Gameplay/PlanBoardView.cs` — `PieceObject(cell)` lookup for effects.
- `Gameplay/Feel/` (new, same `CargoFlow.Gameplay` assembly, no new packages):
  - `FeelSettings` (mute, volume, reduced motion — PlayerPrefs, try/catch),
  - `FeelTweens` (tiny unscaled-time tween runner: PunchScale, PopIn, Run),
  - `ProceduralSfx` + `FeelAudio` (all sounds synthesised in code: tap, place thunk, remove, rotate ratchet, soft refusal,
    belt spin-up, release puff, delivery bells rising per parcel, win arpeggio, fail tones, star chime, room-tone loop),
  - `FeelParticles` (pooled world-space dust / sparks / confetti, opaque URP particle material at
    `Resources/CargoFlowFeel/MAT_CF_FeelParticle.mat`),
  - `CameraJuice` (additive shake + FOV push-in on the main camera; respects reduced motion),
  - `RunRating` + `RatingStore` (3 stars: Delivered / First try / No spare parts; best per level in PlayerPrefs),
  - `FeelSprites` (procedural star/circle sprites), `GameFeelDirector` (listens to PlanSession/RunController, drives all of
    the above, builds the win card with star reveal and a sound toggle in the HUD).
  - Attached in `CargoFlowPlanBootstrap.Start` after `PlanHud.Create`.
- G1 no-progress failures (simulation; presentation unchanged apart from the new texts):
  - `SimulationOutcome.cs` — `OutcomeKind.Deadlock` (no active parcel can move and the board is not complete) and
    `OutcomeKind.Cycle` (the complete logical state repeats before everything is delivered).
  - `StateHasher.CycleKey(state)` — the state hash plus every junction's chosen exit (the plain hash leaves that out, so a
    T-junction alternating its exit would otherwise look like a repeat).
  - `RunSession` — remembers every `CycleKey` seen since the run began; after each resolved tick, an unchanged key is a
    Deadlock and a previously seen key is a Cycle. Either way the tick-start state is kept, and the blamed parcel is the
    lowest-ordinal parcel still on the board (Deadlock `Target` = the cell it was waiting for).
  - `RunFeedback` — titles "TRAFFIC JAM" / "ENDLESS LOOP" and plain explanations; `PlanHud` lost-parcel hint now only
    shows for `RouteError`.
- `FeelTweens` — rest scales of destroyed objects are dropped, and an object's rest scale is kept while any tween still moves
  it (overlapping punches no longer record a mid-wobble scale).
- `GameFeelDirector.ShowCard` — the win card sits higher (y +250 in the wide layout) so the finished route and delivered
  parcel stay visible under it.
- **Per-package Diverter sorting** (G1; bundle doc 02 "evaluated per parcel, not fixed once for the whole run"):
  - `Simulation/SortRule.cs` (new): immutable type -> `SortTurn.Left/Right`, relative to the diverter's entry.
  - `BeltCell.Sort`, `Sorts`, `SortedExit(type)`, `Pointing(exit)`; `TickResolver.ExitSide(layout, cell, parcel)` routes a
    parcel on a sorting diverter by its own type; a type the rule lacks has no way out (RouteError on the diverter, with
    the text "The Diverter at … has no rule for type C …").
  - `RunSession.ChooseBranches` points a sorting diverter's blade (its `Exit`) for the parcel on it, or the one about to
    enter an empty one, before every tick, so the existing blade animation, arm lighting and parcel paths work unchanged.
    `BranchResolver.Decide` never asks about a sorting diverter.
  - Plan: `PlanSetup.PackageTypes` (optional ctor arg); a diverter placed on a level with types starts as every type
    LEFT; `BuildPlan.TrySetSort` (undoable like a rotation; rotation keeps the rule); `PlanSession.FlipSort(type)`,
    `SelectedSort`, `PlanAction.Sort`, `PlanResult.NotSortable`. Levels without package types keep the passive diverter.
  - HUD: with a sorting diverter selected, the belt-tool buttons are replaced by one button per type in its colour
    ("TYPE A ◀ LEFT" / "TYPE B RIGHT ▶"); tap flips it. Board: `PackageTag.CreateMark` tags stand in the tile's corner
    beside each way out (persistent legend, also during the run). Feel: ratchet + punch on a sort change.
  - Bench: `DiverterBenchCase.SortTwoTypes` (manifest A, B, A; A receiver LEFT capacity 2, B receiver RIGHT). Set it on
    the `DiverterTestBench` component of `Scenes/Dev/CargoFlowDiverterTest.unity` and press Play.
- `Level04SceneTests` East-spur fall now expects the parcel on the floor past the board edge (the rim it used to land on is hidden).
- Tests: `Tests/EditMode/GameFeelTests.cs` (new), `Tests/EditMode/RunNoProgressTests.cs` (new); `PerspectiveBoardTests` floor assertion updated; rim-obstacle collection
  in Level02Builder/Level03/Level04/Diverter scene tests now skips inactive rims.

### Workshop main menu and theme (latest task)

Owner asked for a different main menu (reference: their title-screen and chapter-select images; logo + menu on the left,
the industry on the right; PLAY then shows the levels; mobile) and a theme with more feel. Owner chose **Cozy workshop**
(wood, kraft cardboard, riveted steel, hazard stripes, warm lamp light) for **menus + HUD + grade**; 3D models unchanged.

- `CozySkin` re-themed: new colours `Wood`, `WoodDark`, `KraftLight`, `Steel`, `SteelDark`, `Safety`, `Go`, `Marker`;
  new sprites `Plate` (riveted brushed steel, sliced), `Hazard` (tiled stripes), icons `Back`, `SoundOn`, `SoundOff`.
  Button faces have wood grain and corner bolts; `Panel` is kraft card with tape on the top corners. Old colours kept.
- `Editor/CF_MenuSceneBuilder.cs` (new; menu **CargoFlow ▸ Menus ▸ Rebuild Home Scene**): rebuilds
  `Scenes/CargoFlowHome.unity` by copying the Level 01 Lifecycle scene, stripping the gameplay components, renaming the
  root `MenuDiorama`, keeping one parcel model as inactive `ParcelTemplate`, laying three straight belts (x 1..3, z 2),
  and adding the `CargoFlowHome` root. Rerun it after the Level 01 room changes. It replaced the Home scene file (new
  GUID) and re-put it first in Build Settings. The Lifecycle scene is only read.
- `Gameplay/UI/MenuDiorama.cs` (new): runs the belts and loops three parcels source → scanner → receiver at the game's
  belt speed; camera blends between a title pose (factory on the right) and a level-select pose (factory centred), slow
  sway (off under ReducedMotion). Poses are the `_title` / `_levels` fields.
- `Gameplay/UI/HomeMenu.cs` (rewritten): **title** = steel panel on the left with a hazard edge, a wooden CARGO FLOW sign,
  kraft tagline, signs on a post: PLAY (safety yellow, glowing), SOUND ON/OFF, CREDITS (overlay; fonts/particles/sounds
  credited, no personal names). **PLAY** slides the panel off and glides the camera to **level select**: back button,
  "CHAPTER 1 · THE DEPOT" sign, level track on a steel plate (stops 1–4, stars tab, padlocks, gold arrows once travelled),
  caption ribbon, big green PLAY. Android back / Escape closes credits or returns to the title. `HomeMenu.ReturnToLevels()`
  loads the menu straight onto level select (used by the in-level house button, the win card's levels button, and after
  the last level).
- `PlanHud` re-themed by role: wooden tool buttons, selected tool safety yellow with marker ink, kraft UNDO/RESET/ROTATE,
  green RUN / REPLAY, yellow PAUSE, terracotta STOP; kraft header and result cards; tray is a riveted steel plate with a
  hazard strip. Names/paths/layout unchanged.
- `GameFeelDirector`: kraft win card, wooden title ribbon, green NEXT LEVEL, wooden levels/house buttons; sound toggle
  shows a speaker icon instead of "SND"/"OFF". `CozyAtmosphere` grade warmer (temperature 12, warmer filter, brown vignette).
- Tests (`CozyUiTests`, 17): Home scene has the diorama (camera, hidden template, 3 belts, no playable level root);
  title → level select → back; credits open/close; menu fits 1920×1080, 2400×1080, 2340×1080, 2048×1536 with no overlap
  and every control ≥ 96 units.

### Cozy visuals and the level journey (previous task; owner's reference zip `E:\46a4ef9c7cf5ac6091bce8ea07fc031f.zip`)

- References read: chunky rounded buttons with a lip, a cozy cream panel with dashed stitching and a ribbon title, a level
  map with numbered stops and a big PLAY button. Applied in our palette (cream / sage / teal / terracotta + gold).
- Assets imported (owner's archive `D:\Assets_Archive\CargoFlow\`, licences copied beside them):
  `Resources/CargoFlowUI/Fonts/Nunito-ExtraBold.ttf`, `Nunito-Black.ttf` (+ `Nunito-OFL.txt`);
  `Resources/CargoFlowFeel/Textures/CF_Particle_SoftCircle.png`, `CF_Particle_Star.png` (Kenney Particle Pack, CC0; import max 128 px).
  New materials `Resources/CargoFlowFeel/MAT_CF_FeelSoft.mat`, `MAT_CF_FeelSpark.mat` (URP Particles/Unlit, alpha blend).
- `Gameplay/UI/` (new, namespace `CargoFlow.Gameplay.UI`):
  - `CozySkin` — palette, Nunito fonts (built-in fallback), and procedural sprites: lip button (+ pressed), round lip button,
    panel, tiled stitch, ribbon, glow, rays, play/home/lock icons, parcel box, cloud, hills, gradient. Helpers `StyleButton`,
    `StyleRoundButton`, `Card` (rounded shadowed card inset into a panel, optional stitching), `AddStitch`.
  - `PressDepth` — the face drops onto its lip and the label goes down while pressed. `GlowPulse` — breathing ring; use `.On`.
  - `SceneFlow.Load(scene)` — paper cover with a hopping parcel, async load, reveal; one DontDestroyOnLoad instance.
  - `HomeMenu` — *(replaced by the workshop menu above)* level map built in code when a scene root named `CargoFlowHome` loads: sky gradient, sun glow, drifting clouds,
    hills, motes, title + ribbon tagline, 4 stops on a dotted road (gold where travelled), stars per stop, padlocks, a parcel
    marker that hops between stops, caption ribbon, big PLAY, star total. Tap a stop to choose; tap again or PLAY to go.
- `Gameplay/LevelCatalogue.cs` (new) — the journey order and scenes (Lifecycle, Corner, TJunction, CrossJunction), unlock
  rule (next opens with >= 1 star on the previous), `Next`, `Current`, `TotalStars`.
- `Scenes/CargoFlowHome.unity` (new: camera + `CargoFlowHome` root). **Build Settings changed**: Home first, then the four
  level scenes, then the existing SampleScene (the owner's unrelated `com.unity.dt.app-ui` config line was preserved).
- `CargoFlowPlanBootstrap` — also starts on `SceneManager.sceneLoaded` (a level loaded from the map); `EnsureEventSystem` internal.
- `PlanHud` — every button cozy (lip sprite, Nunito Black label, press depth, label side padding); header/tray/result are
  stitched cards (`Card` child; the panel's own Image is transparent but still blocks taps); status line on a darker bubble
  that nudges when the plan message changes; RUN has a play icon and breathes once something is built. Button rows are
  inset 10 px from the tray sides (`RowSideInset`, portrait only: the wide 440 px column needs its full width for three junction ways). Names/paths unchanged, so all layout tests still hold.
- `GameFeelDirector` — win card is a stitched paper card with a terracotta ribbon title, turning sun rays, star rims, a gold
  NEW BEST sticker, **NEXT LEVEL** (glowing; "ALL LEVELS" on the last level / test benches) and a map button; a round
  **MenuButton** (house) beside the sound toggle; Nunito everywhere; attaches `CozyAtmosphere`.
- `Feel/CozyAtmosphere` (new) — runtime global Volume (warmer white balance, softer contrast, colour filter, vignette;
  bloom on non-mobile only) and enables camera post-processing at runtime; slow glowing dust motes over the board.
  RP assets and scene files untouched.
- `FeelParticles` — soft round dust and star-shaped sparks (textured), plus a warm flash on each delivery; confetti stays opaque.
- Asmdefs: Gameplay and EditMode tests now reference `Unity.RenderPipelines.Core.Runtime` and `...Universal.Runtime`
  (already-installed URP; no package change); tests also reference `UnityEngine.UI`.

### Decisions taken this session (owner may revisit)

- **No DOTween / Cinemachine / Splines yet.** The owner allowed them, but the needs so far (punch/pop tweens, shake, FOV kick)
  were ~200 lines in-house with no dependency, Web-safe, and no Asset Store import. Revisit Splines for curved belt paths or
  Cinemachine for menu/level-select camera moves when those features are built.
- **No audio assets downloaded.** Sounds are synthesised; replace individual cues later with licensed recordings if wanted
  (Kenney / Sonniss per the bundle's licence rules) by swapping `FeelAudio` clips.
- Star criteria reward understanding and tidiness, not speed (per bundle doc 08).
- Cozy UI shapes are drawn in code and tinted with the project palette rather than using Kenney's saturated UI PNGs, so
  the look stays on-theme and every colour change is one line. Nunito chosen for the rounded, friendly type.
- Level 01 plays in `Scenes/Dev/CargoFlowPrototype_LifecycleTest.unity` (the landscape, framed scene). The journey uses the
  existing dev scenes until the single gameplay scene + level data exist (item 3); only `LevelCatalogue` needs updating then.

## Next steps (in order)

0. **Owner: play the delight pass by hand and listen.** Music and SFX were never heard by the agent. Play Levels 01–08 from
   the title (gear → settings, gear in a level → pause), judge the drop-in, the intro camera ride and the loading shutter
   on a phone-sized Game view. (Committed locally in checkpoint `d291a5e`, 2026-12-07.)
   **Superseded ordering:** from 2026-12-07 follow the milestones in `PRODUCTION_PLAN\14` (M1 ledger/score next);
   the items below remain as background.

1. **Owner check of the new menu on a phone** (title → level select → level → house button back). Tune camera poses in
   `MenuDiorama` and the chapter name if wanted. Then the hands-on feel pass:
   **Hands-on feel pass by the owner** (sound can't be judged from screenshots): press Play in the Lifecycle scene, place
   belts, run, win, fail once (Run with a gap), toggle the sound. Tune volumes in `FeelAudio` / levels in `ProceduralSfx`.
   Still unseen live: confetti, fail shake, the Deadlock/Cycle failure panels (only EditMode-tested).
2. **G1 remainder**: delivery ledger for the result summary. (Deadlock/cycle detection and Diverter sorting are done.)
   Show the Deadlock/Cycle cell highlight in Play Mode. A real level that teaches sorting needs level data first (item 3).
3. Level data + one reusable gameplay scene (G3/G4). The map / NEXT LEVEL flow already works over the four dev scenes via
   `LevelCatalogue`; move it to level data when that exists, and consider renaming the Level 01 scene.
   Owner to judge the cozy pass hands-on (portrait map and HUD were only test-checked, not screenshot-checked).
4. Landscape manifest panel (left side), tutorial hand pointer (G2).

## Known limitations

- Feel layer seen only through screenshots (no audio check); the Game view has Gizmos on, so an AudioSource/light icon shows
  at the lower left in Editor captures (Editor-only, not in builds).
- Faint geometric seams remain in the factory floor slab mesh (not the joint material); the factory art itself was not edited.
- `CargoFlowPrototype.unity` (old greybox scene) was intentionally left unchanged.
- Legacy uGUI `Text` is still used (no TMP essentials in the project); arrows like ◀ ▶ → come from the OS fallback font
  because Nunito lacks them.
- Bloom is skipped on mobile for cost; the grade/vignette still apply.
