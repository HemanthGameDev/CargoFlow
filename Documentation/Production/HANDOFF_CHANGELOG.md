# Handoff changelog

## 2026-12-07 — Shop preview and celebration visibility

- Branch: `production/checkpoint-2026-12`; base commit: `ea1151c3e9d90a539e4b07544c2437c810cea592`. Follow-up changes are local, uncommitted and unpushed.
- Added a large live 3D parcel preview using the real model. Gameplay finds `PF_CF_Parcel`; Home finds its inactive real model `ParcelTemplate`. Selecting another skin changes the model dye; preview selection remains separate from buying/equipping. No generated substitute box is used.
- Tightened the featured panel and tile-grid spacing to clear the footer, and made canvas scaling fit narrower landscape ratios.
- Kept win confetti visible under Calm Motion as a smaller, slower board burst; receiver cannons remain disabled in Calm Motion. All campaign levels use the shared win director.
- Files: `Assets/_Game/CargoFlow/Gameplay/UI/ShopPanel.cs`, `Assets/_Game/CargoFlow/Gameplay/UI/SkinPreviewStudio.cs`, `Assets/_Game/CargoFlow/Gameplay/Feel/GameFeelDirector.cs`, `Assets/_Game/CargoFlow/Gameplay/Feel/FeelParticles.cs`.
- Verification: `git diff --check` passed. Unity compilation and visual inspection are pending because `unity status` could not identify the running Editor. No tests were run. Prior test counts are historical only.
- Known visual issues: latest shop layout and confetti have not yet been inspected in the Editor; narrow landscape scaling needs review.
- Next task: connect to the already-open Unity 6000.3.9f1 Editor, compile, inspect the shop at landscape resolutions, exercise preview/buy/equip actions, and win levels with Calm Motion on and off. Do not start new feature work until this validation is done.
