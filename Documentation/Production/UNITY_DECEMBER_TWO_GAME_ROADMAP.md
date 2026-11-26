# Unity 6 December Production Roadmap — Cargo Flow first, Gravity Grid second

**Updated:** 26 November 2026  
**Active games:** Cargo Flow and Gravity Grid.  
**Current implementation priority:** Cargo Flow only until its core, level pipeline and first polished vertical slice are stable. Gravity Grid remains active but queued.

## 1. Updated strategic order

1. Confirm Play Console account/testing gate and commercial assumptions.
2. Create Cargo Flow Unity 6.3 LTS URP project; initialise Git.
3. Create `AGENTS.md` / `CLAUDE.md`, Unity command-line test scripts and level-content schemas.
4. Implement the deterministic Cargo Flow simulation and Level 01 greybox.
5. Build the level editor and batch validator before expanding level count.
6. Add selected Kenney models and create custom Cargo Flow hero objects.
7. Polish HUD, environment, animations, VFX, SFX and settings.
8. Add Google Play Billing IAP behind a service abstraction; configure actual products after app identity and Play Console setup are ready.
9. Produce a validated launch catalogue (30 target, 50 stretch) with the pipeline capable of supporting 1,000+ levels.
10. After Cargo Flow passes its Android and release gates, begin Gravity Grid's separate Unity production sequence.

## 2. Cargo Flow production gates

| Gate | Deliverable | Exit criteria |
|---|---|---|
| C0 | Project + Git baseline | Unity 6.3 LTS URP project, Android modules, portrait, Visible Meta Files, Force Text, initial Git commit |
| C1 | Pure puzzle core | Deterministic grid, port direction model, parcel state, fixed-tick resolver, route errors/win/deadlock/cycle tests |
| C2 | Level 01 greybox | Source → 3 straight belts → matching dock, playable in Editor and Android test build |
| C3 | Level authoring | `CargoLevelDefinition`, reusable scene, Level Editor, manifest and batch validation |
| C4 | Tutorial/content | First 8–10 teaching levels; every level replay-validates with runtime simulation |
| C5 | Visual vertical slice | Cozy miniature depot, selected Kenney Factory/Conveyor assets, custom parcel/dock/sorter, polished HUD, animations/VFX/SFX |
| C6 | Monetisation | Unity IAP adapter, Google Play Billing product catalogue, non-consumable chapter/Supporter products, restore/pending/error testing |
| C7 | Content/release candidate | 30 validated levels minimum; 50 stretch if quality permits; Android performance, data safety/privacy, store listing and closed test |

Do not start all gates at once. Finish and checkpoint each gate.

## 3. Level scale strategy

- Build content architecture for 1,000+ levels now, not 1,000 authored release levels now.
- One reusable gameplay scene loads data-only level definitions.
- Create an in-Editor level authoring workflow and batch validator.
- Launch proposal: 30 fully validated levels minimum, 50 stretch; grow by 25–50 curated updates after launch.
- Remote Addressables/content delivery is a later gate; first release remains locally playable/offline.

## 4. Monetisation / platform compliance

- IAP is now planned from the beginning; this supersedes the older “no IAP in MVP” line in the first design brief.
- Initial purchase direction: optional non-consumable chapter pack(s) and cosmetics Supporter Pack. No subscriptions or virtual currency for first release. `Remove Ads` only if ads are added in a future release.
- Use Google Play Billing via current Unity IAP. Ensure resolved native Billing Library is version 8 or newer (Billing 7's extension deadline passed 1 Nov 2026).
- New Google Play apps/updates must target API 36+ since 31 Aug 2026; Unity 6.3 supports API 36. Check SDK Platform 36 is installed and verify the AAB.
- Check Play Console account type. Personal accounts created after 13 Nov 2023 need 12 continuous closed-test testers for 14 days before applying for production access.
- Privacy policy, Data Safety, target audience, content rating, ads declaration, app access and store graphics are release gates.

## 5. Unity and agent tools

- Pin latest available Unity 6.3 LTS patch in `ProjectVersion.txt`.
- Use the Unity Editor CLI for repeatable tests/builds. The standalone Unity CLI is experimental and optional.
- Unity Test Framework command uses `-runTests`, `-testPlatform EditMode/PlayMode` and `-testResults`; do not pass `-quit` while tests are running.
- Codex reads `AGENTS.md`; Claude uses `CLAUDE.md` and should be directed to read `AGENTS.md`. One agent writes, the second reviews read-only.
- Keep prompts narrow, test once per task, inspect Git diff, and commit only after passing.

## 6. Gravity Grid queue

Do not forget Gravity Grid. It remains the second game, with its existing 6×6 four-direction gravity design brief and separate visual identity. Start its production only after Cargo Flow's core architecture/content pipeline is stable enough that shared, genuinely generic infrastructure can be reused without coupling the games.

## 7. Submission caveat

The second week of December 2026 is an aggressive planning aspiration, not a guaranteed launch date. If a personal developer account requires the 14-day closed test, the calendar may make mid-December or later the earliest feasible production-access application. Do not bypass Play testing or quality gates to meet a date. A Play submission is not approval or public rollout.
