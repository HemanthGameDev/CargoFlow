# Cargo Flow — Phase 1 follow-up

## Follow-up — local records, AdMob mapping, shop and celebration (2026-12-07)

- User supplied the exact AdMob production identifiers. `AdUnits.Production` matches all four values: App ID `ca-app-pub-9179665325040324~3151563789`; interstitial `/4351422828`; rewarded undo `/6834115937` (`CargoFlow_Rewarded` in the dashboard); rewarded double coins `/4016380905`. The undo offer is paid only on the reward callback; the coin popup uses its separate rewarded placement. Interstitial pacing occurs only when leaving a won level, subject to chapter/tutorial, wins and time caps.
- Release Android builds select the production IDs. Editor/Development/`CARGOFLOW_TEST_ADS` builds use Google's test IDs. `GoogleMobileAdsSettings.asset` stays on the test App ID at rest; the build hook writes the selected Android App ID before the plugin's manifest step and restores the test ID after a successful build. Local project config is correct; AdMob dashboard setup, Play listing approval and live serving were not verified.
- The AdMob App ID is not the Android package identifier. Player Settings remain at the Unity template identifier because `com.hemanthgamedev.cargoflow` is still pending owner approval. The stale MonetizationTests assertion was corrected to preserve this gate.
- The existing CARGO SHOP is already implemented with eight coin-earned cosmetic skins, Remove Ads status/pending store handling, privacy options and 3D parcel previews. No cash currency bundles or paid gameplay offers were added from the visual references.
- Added a local-only `DEPOT RECORDS` board to the Home menu. It ranks this device's recorded campaign level best scores and stars. The `GLOBAL · LATER` tab is disabled; online ranking remains gated on audience/account decisions and M12. No remote player names or scores are fabricated.
- Receiver confetti is already shared by every campaign level win through `CargoFlowPlanBootstrap` / `GameFeelDirector`; it fires two volleys from both sides of every receiver when Reduced Motion is off. No scene edits were needed.
- Changed files: `Assets/_Game/CargoFlow/Gameplay/UI/HomeMenu.cs` and `Assets/_Game/CargoFlow/Tests/EditMode/MonetizationTests.cs`. The checkpoint branch was `ea1151c` before these uncommitted changes. No commit or push was made.
- `git diff --check` is clean. The reported CS0117 was fixed by replacing unsupported `HorizontalWrapMode.Truncate` with `HorizontalWrapMode.Wrap`; no remaining horizontal `Truncate` enum use was found. Unity CLI `unity status` could not determine which Editors are running, so the Editor compile, EditMode tests and Play Mode inspection remain unverified. Historical 50-class/898-test and M1 46-class/850-test results remain historical only.

### Next tasks

1. In the already-open Unity Editor, inspect the new Records button and panel at landscape aspect ratios; verify empty-state and long-list scrolling. Then run `CozyUiTests` and `MonetizationTests` one class at a time after confirming the Editor connection.
2. Play Levels 1–25, especially 11/12, inspect the shop's 3D previews and reward popup, and view receiver confetti with Reduced Motion off. Owner play-through is still required to judge level fun.
3. Test AdMob using a Development Build first. Verify production placements in the AdMob dashboard and Play listing before any release build; do not tap live ads.
4. Keep global online leaderboard disabled until audience and account decisions are approved for M12. Confirm the Android package ID separately from the AdMob App ID.

## Follow-up — shop visibility and win confetti (2026-12-07)

- Shop issue traced: the Home scene has no loaded parcel model, so the old studio could not create previews there. Added a large featured 3D parcel view with skin preview selection separated from buying/equipping, plus an original procedural 3D box fallback when the source model is absent. Existing coin-only skin purchases, Remove Ads and privacy controls remain.
- Confetti issue traced: `GameFeelDirector.Celebrate()` skipped all win confetti when Calm Motion was on. It now emits a smaller, slower board burst in Calm Motion; receiver cannons remain suppressed. The shared director is attached by `CargoFlowPlanBootstrap` for campaign levels.
- Files: `Gameplay/UI/ShopPanel.cs`, `Gameplay/UI/SkinPreviewStudio.cs`, `Gameplay/Feel/GameFeelDirector.cs`, `Gameplay/Feel/FeelParticles.cs`; no scene/prefab/project settings edits.
- `git diff --check` is clean. Unity CLI could not identify a running Editor, so compile, visual inspection and Play Mode checks remain pending. No tests run. Existing historical test counts do not cover these changes.
- Next: connect to the existing Editor, compile, inspect shop sizing in landscape, verify preview/select/purchase actions, and win levels with Calm Motion on/off. If `unity status` still cannot connect, open Unity 6000.3.9f1 on this project and retry. Current branch is `production/checkpoint-2026-12`, HEAD `ea1151c3e9d90a539e4b07544c2437c810cea592`; all follow-up changes remain uncommitted and unpushed.

## Owner clarification — real parcel and alignment

- Replaced the proposed generated parcel fallback with the actual owner parcel model. The Home scene stores that model inactive as `ParcelTemplate`; gameplay scenes use `PF_CF_Parcel`. The studio now searches both, clones the loaded scene model and applies the selected skin to it. If neither is present, it shows a visible missing-model message and logs a warning instead of presenting a substitute.
- Refined featured-panel and tile sizing to clear the footer; the canvas chooses width-based scaling on narrower landscape screens so the card fits.
- Still pending: Unity compile and actual visual inspection. `unity status` could not find an Editor; no tests run. Branch and HEAD remain unchanged, and all work remains uncommitted/unpushed.
