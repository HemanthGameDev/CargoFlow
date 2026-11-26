# Cargo Flow — 1,000-Level Content Pipeline V1

**Updated:** 26 November 2026  
**Purpose:** Design a level production system capable of maintaining 1,000+ levels without one scene or one-off code path per level.

## 1. Non-negotiable rule

A level is **data**, not a scene. One reusable gameplay scene loads a `CargoLevelDefinition`. The grid, fixed structures, conveyor inventory, parcels, docks, sorter mappings, tutorial events and intended solution come from the level record.

## 2. Level data schema (proposed)

Each `CargoLevelDefinition` should contain:

- `schemaVersion`
- `levelId` (stable, never reused)
- `chapterId`, `sequenceIndex`, `displayName`
- `gridWidth`, `gridHeight`
- fixed cell map (empty, wall, source, dock, fixed belt, buildable)
- source definitions and permitted output direction
- parcel definitions (parcel ID, destination ID, glyph ID, accent ID, start/source)
- dock definitions (destination ID, glyph ID, accepted entry side, capacity)
- buildable cell list
- player piece inventory (straight, corner, sorter counts)
- fixed conveyor configurations
- sorter destination-to-exit mapping constraints
- tutorial step(s)
- `intendedSolution` (player edits/configuration and/or final route representation)
- difficulty metadata and tags
- `contentRevision`

Stable IDs let progress saves, IAP chapter entitlements, analytics (if later added) and content updates refer to the same level even if display names change.

## 3. Authoring workflow

1. Designer opens `CargoLevelEditorWindow`.
2. Selects board dimensions and paints walls, sources, docks and buildable cells.
3. Adds parcels and assigns matching destination glyphs.
4. Adds allowed belt inventory and sorter mapping rules.
5. Uses a built-in preview to place belts and run the actual simulation.
6. Saves the level data.
7. `CargoLevelValidator` runs automatically.
8. Level cannot be marked `Approved` unless structural, route, simulation and review gates pass.
9. Batch validator runs the entire chapter and produces machine-readable test results plus a human-readable exceptions report.

## 4. Validation gates

### Structural checks
- grid dimensions within configured min/max;
- every coordinate inside the board;
- no forbidden overlapping objects;
- unique IDs;
- source/dock capacity and parcel inventory consistent;
- piece inventory non-negative and placement cells valid.

### Routing checks
- entry/exit ports face valid neighbouring cells;
- a parcel cannot enter a belt from a non-entry side;
- sorter maps every possible destination in that level to a valid branch;
- a dock accepts only its matching destination from a valid side;
- fixed structures do not create impossible collisions or inaccessible docks.

### Simulation checks
- replay the intended solution using the exact runtime `CargoSimulationCore`;
- verify every parcel is delivered;
- detect invalid route, wrong dock, deadlock and repeated complete-state cycle;
- ensure two parcels never overlap;
- ensure deterministic results for repeated identical starting states;
- test undo/reset of plan configuration independently from parcel simulation.

### Content quality checks
- near-duplicate board layout detection;
- duplicate solution pattern detection where meaningful;
- verify that each level teaches or combines a named concept;
- check chapter progression: no mechanic appears before its tutorial;
- human review for clarity, satisfaction and reasonable solve time.

## 5. Difficulty metadata

Track, but do not reduce difficulty to one number:
- parcels count;
- destination count;
- sorter count;
- shared-path / bottleneck count;
- number of required turns;
- wall density;
- available pieces vs minimum solution pieces;
- number of meaningful route decisions;
- expected planning steps;
- alternate solution count (where solver can establish it);
- manual playtest solve time and first-attempt completion rate.

Avoid using a raw obstacle count as a proxy for difficulty. A small board with a critical sorter decision can be harder than a visually dense one.

## 6. Content structure proposal

A 1,000-level long-term target could be organised as 10 worlds × 10 chapters × 10 levels, or another chapter system that is easy to communicate. Keep the actual content ID independent of its world/chapter display name.

Suggested long-term bands:
- 001–020: first-session teaching (straight, direction, corner, route preview, undo/reset).
- 021–050: obstacles and alternate routes.
- 051–100: multiple destinations, sorter mapping and shared tracks.
- 101–250: limited parts, multiple parcels, branch planning and combined concepts.
- 251–500: deeper combinations, denser boards, more complex networks, more than one sorter where the base rules support it.
- 501–1,000: mastery and post-launch mechanic expansions only after separate design/tutorial/solver work. Do not increase complexity merely by hiding information or making routes visually confusing.

This is a design scaffold, not a commitment that 1,000 launch levels should be hand-authored before public release.

## 7. Generated levels: controlled use

Use template-assisted generators to produce candidates such as:
- rotate/mirror a board layout while preserving entry/exit directions;
- move obstacles while keeping a validated solution;
- change the parcel destination pairing and sorter mapping;
- reduce/increase piece inventory around a known solution;
- create alternate valid route variants.

Every generated level must pass the same validator and be reviewed for duplicate feel. Never ship raw random levels without deterministic replay and human approval.

## 8. Chapter distribution and content downloads

- First release: bundle the initial level set locally so core play works offline.
- Use a manifest with versioned level IDs and chapter IDs.
- Do not add remote content delivery until the user-facing need is clear.
- When chapter downloads are introduced, use Addressables or an equivalent content-delivery pipeline with versioned catalogs and content-state files. Keep the core game and initial chapter locally available.
- IAP unlocks access rights; it must not be used as a substitute for downloading content correctly. A purchased chapter must be available offline after a successful download, and the entitlement must be recoverable from the Play purchase history.

## 9. Launch-count recommendation

- Level editor + validator first.
- 8–10 high-quality tutorial and proof-of-loop levels for internal vertical-slice testing.
- 30 fully authored and validated levels as the public launch minimum target.
- 50 as a stretch target after measured authoring throughput and human QA prove quality remains high.
- Expand in curated batches (e.g. 25–50) with the same test gates.

The scalable achievement is the content pipeline and quality controls. A thousand low-quality or repetitive levels do not create a strong puzzle game.
