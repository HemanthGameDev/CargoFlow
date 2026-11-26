# LICENCE POLICY, COMMERCIAL USE AND RISK REGISTER

**Purpose:** prevent a free prototype download from becoming a commercial release problem.

## 1. What “free” means in this pack

A listing marked FREE can still have a proprietary licence. This pack separates:

- **CC0** — e.g. Kenney asset pages, Poly Haven, ambientCG. Usually best for low-friction commercial embedding.
- **OFL / MIT / ISC / Apache** — fonts, code libraries and icon sets. Preserve required notices and check scope.
- **Unity Asset Store Standard EULA** — free download, but still a proprietary asset licence. Intended for incorporation in a game/product, not standalone repackaging. Publisher terms and restricted/extension asset details matter.
- **File-level CC BY** — commercial use is possible but attribution is required. Record exact creator, title, licence, source and any modifications.
- **CC BY-NC / NC variants** — do not use in a commercial game.
- **Unknown / custom / missing licence** — do not ship until written permission is obtained.

## 2. Licence risks that matter to these projects

### Kenney
The listed pack pages in this shortlist mark the named packs CC0. Download from the official page and save the licence/README in the archive. Do not assume an unrelated mirror or repost has the same contents.

### Quaternius — use current QAL v1.0
The official QAL v1.0 page is dated 28 August 2026. It allows free personal, educational and commercial use, modification and no attribution, but forbids reselling/repackaging the assets as standalone assets. Some older Quaternius FAQ pages or old descriptions may still say CC0. Use the current licence that applies to the asset and retain the actual terms file.

### Poly Haven / ambientCG
Official pages say CC0; commercial use is permitted and no attribution required. Still record the asset's individual page and downloaded date. Avoid third-party uploads claiming to be Poly Haven/ambientCG unless the official source is confirmed.

### Unity Asset Store Standard EULA
A free listing is not CC0. Review https://assetstore.unity.com/browse/eula-faq and https://unity.com/legal/as-terms. In particular:
- Do not redistribute the original package or source files outside the game/product.
- Embed assets in a substantial game/app rather than selling a repackaged asset pack.
- Some packages are classified as Extension Assets and carry seat/user licensing conditions. A single free download does not automatically grant unlimited team seats.
- If more than one developer uses the asset, verify each required seat/license before sharing the package.
- Check supported Unity versions and render pipelines separately from licence permission.

### Mixkit
- Free Sound Effects licence: game/commercial use is explicitly allowed.
- Free Stock Music licence: video games are explicitly listed as not allowed.
- Therefore Mixkit Free SFX may be considered file-by-file, but Mixkit Free Music must not be used in either game under that licence.

### Freesound / OpenGameArt
Each individual submission has a licence. For closed-source commercial games:
- CC0: preferred.
- CC BY: allowed only when exact attribution is included as required.
- CC BY-NC: do not use.
- GPL or other reciprocal licences: do not use unless a qualified review confirms fit for the planned distribution and source obligations.
- No licence / ambiguous uploader statement: do not use.

### Sonniss GDC 2026 Bundle
Official page describes royalty-free, commercially usable SFX, no attribution and use in games/media productions. Do not redistribute the sound library itself. The current licence states AI/ML training restrictions; do not use the recordings for model training. Keep the bundle's exact licence and track metadata. This pack is huge; use selected synchronized effects only.

### Fonts and icon toolkits
- OFL fonts: include OFL.txt and do not strip the reserved font name restriction if the font has one.
- MIT / ISC / Apache icon/code libraries: include their licence notices in third-party notices / legal section.
- Do not assume one Google Fonts font's licence applies to every font found elsewhere on the web.

## 3. Third-party rights beyond copyright

Even where an asset pack is CC0 or commercially licensed, inspect for:
- brand logos / trademarks / real product designs;
- identifiable characters or likenesses;
- trademarked packaging;
- music samples or embedded third-party audio;
- external fonts/textures with distinct licences;
- assets taken from a game or ripped from a game package;
- AI-generated content with unclear training/source rights.

Use original meshes for signature objects. Do not rip geometry or textures from Pixel Flow, Rotate Rings, screenshots, videos or Pinterest images.

## 4. Required asset evidence

For every file/pack used in a release, preserve:
1. Exact product/asset title.
2. Official URL and creator/publisher.
3. Download date (UTC or local with timezone).
4. Exact licence name, version or page text and date.
5. Original downloaded filename and SHA-256 hash.
6. Attribution text and place where it appears, if required.
7. Unity project path and use case.
8. Any edits, conversions or modifications.
9. Whether third-party logos/brands were checked.
10. Build/release version in which it is included.

The provided `ASSET_REGISTER.csv` is the source of truth. Save copies of licences and page snapshots in `Licenses/` and `ThirdPartyNotices/`.

## 5. Risk levels in this research pack

| Risk level | Example | Action |
|---|---|---|
| Low | Official named Kenney pack page says CC0 | Download official pack and preserve page/README proof |
| Low | Poly Haven / ambientCG official licence is CC0 | Preserve source item page and downloaded file name |
| Medium | Unity Asset Store free Standard EULA | Check current EULA, extension seats, publisher changes, Unity version and pipeline |
| Medium | Quaternius pack page says CC0 while current site-wide QAL also applies | Preserve the current applicable licence and page; do not rely on old FAQ copy |
| Medium | Sonniss bundle has custom royalty-free terms | Save exact GDC bundle licence; don't redistribute as sound pack or use for AI/ML training |
| Medium | CC BY file on Freesound/OpenGameArt | Attribute exactly and preserve metadata |
| High / exclude | CC BY-NC, no licence, unclear source, copied commercial game asset, Mixkit Free Music for video game | Do not include in release |

## 6. Legal limitation

This research is not legal advice. Licences can change, asset ownership can be disputed and a platform page can be updated. Re-open the exact official page at download and release time. If a material asset's licence is ambiguous or team usage is unclear, leave it out or ask the creator for written permission.
