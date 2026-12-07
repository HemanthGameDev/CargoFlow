# CargoFlow — Latest Session Handoff (read this first in a new session)

**Last updated:** 2026-12-07 (Opus 5.5; latest task: **M1 ledger/score verified in the Editor — awaiting owner review/commit**; M0 checkpoint done)
**Project:** `D:\CargoFlow` · Unity 6000.3.9f1 · URP 17.3.0 · Android-first, landscape-only, Web later
**Roadmap (approved 2026-12-07):** `D:\CargoFlow_Reports\PRODUCTION_PLAN\00–15` — milestones and gates in doc 14.
Older planning bundle: `E:\CargoFlow_Opus55_Production_Handoff_FINAL_v003.zip` (no v004 exists).

## How to start a new session

Paste this into a fresh Claude Code session opened on `D:\CargoFlow`:

> Read `AGENTS.md`, `CLAUDE.md`, then `Documentation/Production/SESSION_HANDOFF_LATEST.md` and
> `D:\CargoFlow_Reports\PRODUCTION_PLAN\14_MILESTONE_BACKLOG_AND_APPROVAL_GATES.md`. Verify git status and `unity status`,
> The Unity Editor must be open. M1 is verified (see section M1); if I have approved it, commit M1 (scripts + 4 .meta
> files + `ProjectSettings/EditorBuildSettings.asset`), then start **M2 (level data pipeline)** per doc 14.
> Update the handoffs at the end.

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
