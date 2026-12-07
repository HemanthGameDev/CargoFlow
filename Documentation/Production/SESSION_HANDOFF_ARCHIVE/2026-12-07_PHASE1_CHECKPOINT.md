# Phase 1 — Safe Git checkpoint and push

**Date:** 2026-12-07
**Branch:** `production/checkpoint-2026-12` (existing working branch preserved)
**Commit:** `5c986ab380374461c40cf5ad31d1ceadd5beca4c` — `Checkpoint: gameplay fixes, monetization and visual polish`
**Remote:** `origin` (existing configured GitHub remote)
**Push:** succeeded; branch now tracks `origin/production/checkpoint-2026-12`. 106 LFS objects (8.2 MB) uploaded.
**Working tree:** clean immediately after checkpoint commit; handoff updates are being recorded separately.

## Included work

The checkpoint contains 114 files: gameplay and planning fixes; levels 18–25 and scene adjustments for levels 5–17; playability and monetization tests; route probe, coin purse/reward popup and 3D skin preview; obstacle FBX assets and Unity metadata; AdMob and IAP integration/configuration; package lock and Android build configuration; and the prior session handoff. The complete path list is the file list of commit `5c986ab` (`git show --name-only 5c986ab`). All newly introduced Unity assets have their corresponding `.meta` files. The three obstacle FBX files are 76–134 KB each.

Production AdMob app/ad unit identifiers are public publisher identifiers, not credentials. The Google Mobile Ads settings asset is left with Google's test App ID. No private keys, tokens, service-account files, keystores, Library, Temp, Logs, Obj, Build or UserSettings content was included. The previous-session backup remains at `D:\CargoFlow_Reports\backups\2026-12-07_pre_admob_polish\` with the tracked patch, untracked archive, status/HEAD snapshots and level-scene copies.

The Android application ID in `ProjectSettings/ProjectSettings.asset` remains the template value because `com.hemanthgamedev.cargoflow` is still marked pending owner approval in `AGENTS.md` and the handoff. The separate Purchasing cloud-services setting is included.

## Verification evidence and pending checks

Previously recorded results: 50 EditMode test classes / 898 tests passed for the chapter/economy/shop work; earlier M1 verification recorded 46 classes / 850 tests passed, plus Level 07 Play Mode inspection. These are historical session results, not tests rerun for this checkpoint. The latest handoff records compilation with 0 errors, but its regression result is still `REGRESSION_PLACEHOLDER`; the new LevelPlayability and Monetization suites have not been confirmed as run in that latest session. No Android, WebGL or physical-device build/test is claimed. Play Console billing/IAP verification and production ad serving remain pending.

`git diff --check` was run. It reports trailing spaces in Unity-generated scene YAML, metadata and empty serialized fields; these were preserved rather than manually editing `.meta` files. The earlier PackageManagerSettings whitespace finding was removed. Ignored cache/build folders were confirmed ignored by `.gitignore`.

## Known visual issues and next tasks

- Owner play-through still needed for Levels 1–25, especially Levels 11 and 12; the chapter 3 timers are initial guesses.
- Inspect the coin reward popup and shop's 3D parcel previews hands-on; review the updated tutorial/RUN guidance.
- Existing visual notes: faint geometric seams remain in the factory floor slab; OS fallback glyphs render arrows because Nunito lacks them; bloom is skipped on mobile; an Editor Gizmo icon appears in captures; audio quality has not been listened to/verified.
- Run the new LevelPlayability and Monetization EditMode suites in the already-open Unity Editor, then broader regression one class at a time with memory checked.
- After owner review, address approved visual/playability notes. Confirm the Android application ID before setting it. Verify Play Console product setup, Android build/device matrix, WebGL dependency exclusion, privacy/consent and monetization gates before any release milestone.

Phase 1 is complete as a Git checkpoint and push. This is not release readiness or approval to start the next production milestone. Stop here until the owner begins Phase 2.

## Files included
Assets/GoogleMobileAds.meta
Assets/GoogleMobileAds/Resources.meta
Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset
Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset.meta
Assets/Plugins.meta
Assets/Plugins/Android.meta
Assets/Plugins/Android/gradleTemplate.properties
Assets/Plugins/Android/gradleTemplate.properties.meta
Assets/Plugins/Android/mainTemplate.gradle
Assets/Plugins/Android/mainTemplate.gradle.meta
Assets/Resources.meta
Assets/Resources/BillingMode.json
Assets/Resources/BillingMode.json.meta
Assets/_Game/CargoFlow/Art/CF_Obstacles_v001.meta
Assets/_Game/CargoFlow/Art/CF_Obstacles_v001/Resources.meta
Assets/_Game/CargoFlow/Art/CF_Obstacles_v001/Resources/CargoFlowObstacles.meta
Assets/_Game/CargoFlow/Art/CF_Obstacles_v001/Resources/CargoFlowObstacles/CF_Obstacle_Barrier_v001.fbx
Assets/_Game/CargoFlow/Art/CF_Obstacles_v001/Resources/CargoFlowObstacles/CF_Obstacle_Barrier_v001.fbx.meta
Assets/_Game/CargoFlow/Art/CF_Obstacles_v001/Resources/CargoFlowObstacles/CF_Obstacle_Cones_v001.fbx
Assets/_Game/CargoFlow/Art/CF_Obstacles_v001/Resources/CargoFlowObstacles/CF_Obstacle_Cones_v001.fbx.meta
Assets/_Game/CargoFlow/Art/CF_Obstacles_v001/Resources/CargoFlowObstacles/CF_Obstacle_Drums_v001.fbx
Assets/_Game/CargoFlow/Art/CF_Obstacles_v001/Resources/CargoFlowObstacles/CF_Obstacle_Drums_v001.fbx.meta
Assets/_Game/CargoFlow/Editor/Levels/CF_LevelSceneBuilder.cs
Assets/_Game/CargoFlow/Gameplay/CargoFlowPlanBootstrap.cs
Assets/_Game/CargoFlow/Gameplay/Economy/CargoSkins.cs
Assets/_Game/CargoFlow/Gameplay/Economy/StoreServices.cs
Assets/_Game/CargoFlow/Gameplay/Feel/FeelParticles.cs
Assets/_Game/CargoFlow/Gameplay/Feel/GameFeelDirector.cs
Assets/_Game/CargoFlow/Gameplay/LevelCatalogue.cs
Assets/_Game/CargoFlow/Gameplay/LevelDefinition.cs
Assets/_Game/CargoFlow/Gameplay/Levels/AuthoredLevels.cs
Assets/_Game/CargoFlow/Gameplay/ObstacleDresser.cs
Assets/_Game/CargoFlow/Gameplay/PlanBoardView.cs
Assets/_Game/CargoFlow/Gameplay/PlanHud.cs
Assets/_Game/CargoFlow/Gameplay/PlanTimer.cs
Assets/_Game/CargoFlow/Gameplay/RouteProbe.cs
Assets/_Game/CargoFlow/Gameplay/RouteProbe.cs.meta
Assets/_Game/CargoFlow/Gameplay/Tutorial/PieceLesson.cs
Assets/_Game/CargoFlow/Gameplay/Tutorial/TutorialOverlay.cs
Assets/_Game/CargoFlow/Gameplay/UI/CoinPurse.cs
Assets/_Game/CargoFlow/Gameplay/UI/CoinPurse.cs.meta
Assets/_Game/CargoFlow/Gameplay/UI/CoinRewardPopup.cs
Assets/_Game/CargoFlow/Gameplay/UI/CoinRewardPopup.cs.meta
Assets/_Game/CargoFlow/Gameplay/UI/ShopPanel.cs
Assets/_Game/CargoFlow/Gameplay/UI/SkinPreviewStudio.cs
Assets/_Game/CargoFlow/Gameplay/UI/SkinPreviewStudio.cs.meta
Assets/_Game/CargoFlow/Monetization.meta
Assets/_Game/CargoFlow/Monetization/AdMobAdService.cs
Assets/_Game/CargoFlow/Monetization/AdMobAdService.cs.meta
Assets/_Game/CargoFlow/Monetization/AdUnits.cs
Assets/_Game/CargoFlow/Monetization/AdUnits.cs.meta
Assets/_Game/CargoFlow/Monetization/CargoFlow.Monetization.asmdef
Assets/_Game/CargoFlow/Monetization/CargoFlow.Monetization.asmdef.meta
Assets/_Game/CargoFlow/Monetization/Editor.meta
Assets/_Game/CargoFlow/Monetization/Editor/CF_AdMobBuildConfig.cs
Assets/_Game/CargoFlow/Monetization/Editor/CF_AdMobBuildConfig.cs.meta
Assets/_Game/CargoFlow/Monetization/Editor/CargoFlow.Monetization.Editor.asmdef
Assets/_Game/CargoFlow/Monetization/Editor/CargoFlow.Monetization.Editor.asmdef.meta
Assets/_Game/CargoFlow/Monetization/MainThread.cs
Assets/_Game/CargoFlow/Monetization/MainThread.cs.meta
Assets/_Game/CargoFlow/Monetization/MonetizationStartup.cs
Assets/_Game/CargoFlow/Monetization/MonetizationStartup.cs.meta
Assets/_Game/CargoFlow/Monetization/UnityIapPurchaseService.cs
Assets/_Game/CargoFlow/Monetization/UnityIapPurchaseService.cs.meta
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel05_TwoDoors.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel06_SideRoad.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel07_SortItOut.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel08_RushHour.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel09_LongHaul.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel10_SplitShift.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel11_TwoLines.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel12_TopShelf.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel13_ThreeOfAKind.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel14_CratesInTheWay.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel15_Stockroom.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel16_RushOrder.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel17_NightShift.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel18_WideOpen.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel18_WideOpen.unity.meta
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel19_LongWayRound.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel19_LongWayRound.unity.meta
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel20_SortTheFloor.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel20_SortTheFloor.unity.meta
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel21_MeetingPoint.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel21_MeetingPoint.unity.meta
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel22_ThreeBays.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel22_ThreeBays.unity.meta
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel23_DetourAhead.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel23_DetourAhead.unity.meta
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel24_BothEnds.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel24_BothEnds.unity.meta
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel25_FullHouse.unity
Assets/_Game/CargoFlow/Scenes/Levels/CargoFlowLevel25_FullHouse.unity.meta
Assets/_Game/CargoFlow/Simulation/Planning/PlanFeedback.cs
Assets/_Game/CargoFlow/Simulation/Planning/PlanSession.cs
Assets/_Game/CargoFlow/Tests/EditMode/AuthoredLevelsTests.cs
Assets/_Game/CargoFlow/Tests/EditMode/CargoFlow.EditModeTests.asmdef
Assets/_Game/CargoFlow/Tests/EditMode/ChapterLevelsTests.cs
Assets/_Game/CargoFlow/Tests/EditMode/ChapterThreeRulesTests.cs
Assets/_Game/CargoFlow/Tests/EditMode/CozyUiTests.cs
Assets/_Game/CargoFlow/Tests/EditMode/EconomyTests.cs
Assets/_Game/CargoFlow/Tests/EditMode/LevelPlayabilityTests.cs
Assets/_Game/CargoFlow/Tests/EditMode/LevelPlayabilityTests.cs.meta
Assets/_Game/CargoFlow/Tests/EditMode/MonetizationTests.cs
Assets/_Game/CargoFlow/Tests/EditMode/MonetizationTests.cs.meta
Documentation/Production/SESSION_HANDOFF_LATEST.md
Packages/manifest.json
Packages/packages-lock.json
ProjectSettings/EditorBuildSettings.asset
ProjectSettings/ExternalDependencyManagerResolverSettings.asset
ProjectSettings/ExternalDependencyManagerSettings.json
ProjectSettings/GvhProjectSettings.xml
ProjectSettings/PackageManagerSettings.asset
ProjectSettings/ProjectSettings.asset
