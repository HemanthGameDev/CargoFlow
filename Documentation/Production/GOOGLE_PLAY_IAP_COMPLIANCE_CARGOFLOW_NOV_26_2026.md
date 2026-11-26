# Cargo Flow — Google Play, IAP and Release Compliance Checklist

**Research date:** 26 November 2026  
**Platform:** Android / Google Play  
**Status:** Planning checklist; verify again immediately before submission.

## 1. Android build baseline

- [ ] Unity 6.3 LTS latest installed patch is pinned in `ProjectVersion.txt` and committed.
- [ ] Android Build Support, SDK, NDK and OpenJDK installed.
- [ ] Android SDK Platform 36 installed and selected; verify generated AAB reports `targetSdkVersion=36`.
- [ ] Target API 36 or higher. Google Play's new-app/update deadline is 31 Aug 2026.
- [ ] Set minimum API based on intended device reach and current Unity support; API 26 is a proposed baseline to evaluate, not a Play requirement.
- [ ] Use IL2CPP / ARM64 for release; include ARMv7 only if required and tested.
- [ ] Build Android App Bundle (`.aab`) and enable Play App Signing.
- [ ] Increment `versionCode` on each uploaded build.
- [ ] Keep signing key / upload key securely backed up; never commit it or credentials into Git.

## 2. Google Play Console account/testing gate

- [ ] Confirm developer account is Personal or Organisation.
- [ ] If Personal and created after 13 Nov 2023: plan a Closed Test with at least 12 testers opted-in continuously for at least 14 days before applying for production access.
- [ ] Keep testers opted-in for the entire 14-day period; opt-out/opt-in resets continuous tenure for that tester.
- [ ] After testing, apply for Production access and answer the Play Console testing/app readiness questions honestly.
- [ ] Production access review commonly takes seven days or less, but can take longer; no public-launch date is guaranteed.

## 3. IAP products and Play Billing

- [ ] Use Google Play Billing for all Play-distributed digital content/features, unless a documented policy exception/program applies.
- [ ] Use current Unity IAP compatible with Unity 6.3; IAP 5.5+ uses the `PurchasingController` API, while 5.4 uses `StoreController`.
- [ ] Inspect the generated Gradle dependencies to confirm the app uses Google Play Billing Library 8 or newer. Billing Library 7's extension deadline was 1 Nov 2026 and has passed as of this research date.
- [ ] Configure product IDs in Play Console before testing the product flow.
- [ ] Fetch localized product titles/descriptions/prices from Play; never hardcode a currency price.
- [ ] Do not grant content for a pending, cancelled or failed transaction.
- [ ] Process confirmed purchase fulfilment idempotently.
- [ ] Fetch owned purchases on startup/foreground and provide recovery/restore for non-consumables.
- [ ] Handle network failure, duplicate callbacks, refunds, pending purchases, billing unavailable and product not found.
- [ ] Securely verify purchase tokens/receipts. Google strongly recommends a secure backend for verification/entitlement protection, especially for consumables and cross-platform entitlements.
- [ ] Ensure virtual currency (if ever introduced) is usable only in Cargo Flow and not transferable to another title.
- [ ] Display accurate product terms; avoid random paid loot boxes unless odds are clearly disclosed as policy requires.
- [ ] Test purchases using internal/closed Play tracks and license testers before production.

### Proposed product list (not yet created)

| Product ID | Type | Entitlement |
|---|---|---|
| `cargo_chapter_02` | Non-consumable | Permanent access to Chapter 2 |
| `cargo_chapter_03` | Non-consumable | Permanent access to Chapter 3 |
| `cargo_supporter_pack` | Non-consumable | Cosmetic workshop theme / belt / parcel skins |
| `cargo_remove_ads` | Non-consumable | Only if ads are introduced later; do not create otherwise |

No subscriptions or consumable currency planned for first release.

## 4. App content and privacy

- [ ] Publish a privacy policy on a public HTTPS webpage, globally accessible, not a PDF and not behind login.
- [ ] Link the privacy policy in Play Console and inside the app (Settings/About screen).
- [ ] Complete Data Safety for app code and every third-party SDK; keep it consistent with privacy policy.
- [ ] Declare whether the app contains ads accurately. Recommendation for the first release: no ads unless intentionally designed and audited.
- [ ] Complete Target Audience and Content accurately. Do not select children solely because the game is cozy; if children are in the target audience, Families rules apply to content, SDKs, ads and monetisation.
- [ ] Complete the content-rating questionnaire accurately.
- [ ] Provide App Access instructions if any part of the app is gated behind login or other access restrictions. Recommended baseline: no login.
- [ ] Request no sensitive Android permissions unless there is a clear core-game reason. Cargo Flow should work offline without contacts, location, microphone or storage permissions.
- [ ] Audit third-party SDK privacy/security details before adding analytics, ads or attribution.
- [ ] If account creation is added later, provide in-app and external account deletion flows and delete associated data per policy.

## 5. Store listing graphics and metadata

- [ ] App icon: 512×512 PNG, 32-bit with alpha, max 1 MB.
- [ ] Short description: maximum 80 characters.
- [ ] Feature graphic: 1024×500 JPEG or 24-bit PNG, no alpha.
- [ ] Phone screenshots: prepare 2–8 real phone screenshots. Strongly recommended for games: at least 3 screenshots in 9:16 portrait at 1080×1920 or 3 in 16:9 landscape at 1920×1080, showing actual gameplay.
- [ ] Do not misrepresent gameplay or use competitor screenshots/assets.
- [ ] Keep store title, description and imagery free of false ranking, pricing or promotional claims.
- [ ] Confirm game title, package ID, developer name and trademark availability.

## 6. Release smoke tests

- [ ] Fresh install, tutorial and first level work.
- [ ] App starts and plays offline; no blank screen if store service is unavailable.
- [ ] Pause/resume and Android app background/foreground work.
- [ ] Local progress and settings survive restart/update.
- [ ] All levels in the release manifest validate and are playable.
- [ ] IAP price query failure does not block the free game.
- [ ] Purchase complete, pending, cancel, fail, duplicate callback, restore, refund/revoke paths tested.
- [ ] Safe areas, text scaling and screen sizes tested.
- [ ] Crash/ANR and performance tested on representative Android devices.
- [ ] Privacy policy and Data Safety match the shipped SDK set.
- [ ] Play Console pre-launch report and closed testing feedback reviewed.

## 7. Official source pages reviewed 26 Nov 2026

- Target API: https://support.google.com/googleplay/android-developer/answer/11926878
- Unity 6.3 Android compatibility: https://docs.unity.cn/6000.3/Documentation/Manual/android-requirements-and-compatibility.html
- Personal account testing: https://support.google.com/googleplay/android-developer/answer/14151465
- Payments: https://support.google.com/googleplay/android-developer/answer/9858738
- Billing library deprecation: https://developer.android.com/google/play/billing/deprecation-faq
- Unity IAP setup: https://docs.unity.com/en-us/iap/set-up-in-app-purchasing
- Unity IAP restore purchases: https://docs.unity.com/en-us/iap/restore-purchases
- Privacy / Data Safety: https://support.google.com/googleplay/android-developer/answer/10144311
- Prepare app for review: https://support.google.com/googleplay/android-developer/answer/9859455
- Listing assets: https://support.google.com/googleplay/android-developer/answer/9866151

This is a practical engineering checklist, not legal advice or a guarantee of Play approval. Recheck live policy pages and Play Console warnings before each submission.
