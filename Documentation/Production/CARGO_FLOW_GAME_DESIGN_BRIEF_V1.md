# CARGO FLOW — Original Game Design Brief V1.0

**Date:** 16 November 2026  
**Status:** Proposed MVP baseline — review before production implementation  
**Platform:** Android first, portrait  
**Engine:** Unity 6 LTS + URP  
**Reference studied:** Pixel Flow (user-provided gameplay recording)  
**Product promise:** **Plan the route. Start the flow. Deliver every parcel without a jam.**

> This is our original design proposal. Pixel Flow observations are used only to understand the category and its presentation; none of its signature mechanics or creative expression are to be copied.

## 1. Product identity and differentiation

Cargo Flow is a compact logistics-planning puzzle. The player configures a small conveyor network, configures destination-aware sorter junctions, and then starts a deterministic cargo simulation. The puzzle is solved when every parcel reaches its correct destination dock.

**The core player decision is made before movement begins:** “How should I connect and configure this network so each parcel reaches the correct dock without a route error or traffic deadlock?”

It is not a colour-shooting or board-clearing game. Avoid all of the following Pixel Flow signatures:
- Pig-shaped or animal launch tokens.
- A closed oval conveyor loop around a pixel board.
- Firing projectiles at colour-matched blocks.
- Numbered ammunition tokens or a five-slot waiting tray.
- Pixel-grid clearing as the level objective.
- Copying its UI composition, characters, tutorial wording, art, logo, animations or sounds.

## 2. Target session and audience promise

- Short, readable mobile puzzle sessions: one board, one planning phase, one simulation, one clear result.
- The player should understand the objective in a few seconds and learn the first control by doing it.
- Early levels teach one new logistics rule at a time; later levels combine them.
- No timer pressure in the MVP. The challenge comes from the network configuration, not reflex speed.

## 3. Core gameplay loop

### Phase A — Plan
1. Inspect the fixed sources, destination docks, obstacles and buildable cells.
2. Read each parcel's destination glyph and label.
3. Place or rotate the available conveyor pieces on highlighted build cells.
4. Configure each sorter junction so the destination glyphs are sent to the correct exits.
5. Inspect the route preview. It should show clear directional arrows and any obviously disconnected route.
6. Press **RUN** when ready.

The player can Undo the last plan edit and Reset the board to the original level configuration. There is no cost for correcting a mistake.

### Phase B — Simulate
- Parcels travel through the configured network one cell at a time.
- The simulation is deterministic and uses fixed ticks, not frame-rate-dependent physics.
- Parcels can wait behind another parcel that occupies the next cell. A normal temporary queue is not a failure.
- The simulation stops on a true route error, wrong dock, deadlock or detected route cycle.
- The player can Pause or Stop. Stopping returns to Plan with the original parcel positions, preserving the current route edits.

### Phase C — Resolve
- **Win:** every parcel has entered its matching destination dock.
- **Route error:** a parcel reaches a missing, disconnected or invalid route continuation.
- **Wrong dock:** a parcel enters a dock that does not match its destination ID.
- **Deadlock:** no active parcel can move and the board is not complete.
- **Cycle:** the complete logical simulation state repeats before all parcels are delivered.

A fail state explains the cause using a highlighted parcel and the relevant cell/connection. Buttons: **EDIT ROUTE** and **RESTART LEVEL**. Never demand currency or an ad to recover.

## 4. MVP board and piece rules

### Board
- Begin with a 7×7 logical grid. Use smaller boards for the first tutorial levels when a larger grid would add empty visual noise.
- Each cell is one of: Empty Build Cell, Fixed Wall, Source, Destination Dock, Fixed Conveyor, or Player-Buildable Conveyor.
- The level file defines which cells are editable. The player cannot place a belt over a source, dock, wall or fixed belt.
- All source/dock locations and the available piece inventory are visible before Run.

### Parcel data
Each parcel has:
- Unique Parcel ID.
- Destination ID.
- Destination glyph (shape/symbol) and readable short label.
- Accent colour, paired with the glyph so colour is never the sole identifier.
- Fixed start/source cell.

MVP levels contain one to three parcels. Each source contains one parcel at the start; no timed source queues are required.

### Conveyor pieces
1. **Straight Belt:** one entry side and one exit side on opposite edges.
2. **Corner Belt:** one entry side and one exit side on adjacent edges.
3. **Sorter Junction:** one entry side and two possible output sides. During Plan, the player assigns each destination glyph to one of the two outputs. The tile then routes a parcel by its destination ID/glyph.

Belt pieces are directional. Their entry/exit ports are shown with a small arrow/flow marker. Rotation changes the orientation in 90-degree steps. A piece cannot accept a parcel through a non-entry side.

**Not in MVP:** timed gates, automatic switch cycles, overpasses, moving belts, belt upgrades, resource economy, multiple floors, random board generation and online daily levels. These can be evaluated only after the first release loop is proven.

### Dock rules
- A dock accepts only the parcel whose Destination ID matches that dock.
- A correctly delivered parcel is removed from active simulation and the dock visibly confirms delivery.
- A wrong parcel entering a dock causes an immediate explainable failure. Do not silently reroute it.
- Each dock accepts one parcel in the MVP.

## 5. Deterministic simulation contract

Use a discrete board model. Rendering is only an interpolation of logical state.

At each fixed simulation tick:
1. Snapshot active parcel positions and route states.
2. Resolve the next cell for each active parcel from its current tile and destination mapping.
3. Process parcels in stable Parcel ID order. A target cell can be claimed by only one parcel during the tick.
4. A parcel moves one cell only when the next cell is a valid continuation and is not occupied in the tick snapshot or claimed earlier in the tick.
5. If the next cell is occupied by another parcel, the parcel waits. If the route continuation is invalid, report the route error.
6. Correct dock entry marks the parcel delivered.
7. Check for all-delivered win, no-progress deadlock and repeated full-state cycle.

**Important implementation choice:** For MVP simplicity and predictable player understanding, a parcel does not move into a cell that was occupied at the start of the same tick, even if the other parcel is leaving it during that tick. It can advance on the next tick. This creates a small visible spacing delay but avoids overlapping or ambiguous simultaneous swaps.

- Tick interval: start at approximately 0.42–0.50 seconds per cell, tune through playtests.
- Travel animation: approximately 260–360 ms per cell, followed by a short readable settle/spacing interval.
- The simulation pauses between ticks; Pause/Resume cannot duplicate or skip a logical move.
- Store a canonical full-state hash for cycle detection. A repeated state before completion is a loop.
- No random routing, random parcel order or hidden difficulty changes.

## 6. First 8-level teaching plan

| Level | Name | New idea | Design intent |
|---|---|---|---|
| 1 | First Delivery | Straight belt | One parcel, one source, one dock; place/rotate a straight route and Run. |
| 2 | Around the Corner | Corner belt | A single 90° turn; teach rotation and directional ports. |
| 3 | Two Destinations | Two parcel glyphs and two docks | Read destination identity; configure two uncomplicated paths. |
| 4 | Blocked Bay | Fixed wall | Route around an obstacle without creating a dead end. |
| 5 | Sort It | Sorter junction | Configure destination glyph → output mapping. |
| 6 | Shared Track | Two parcels share a short route | Teach that a parcel may wait behind another; the queue then advances. |
| 7 | Limited Parts | Piece inventory constraint | Solve with a smaller belt kit; introduce plan/undo discipline. |
| 8 | Depot Master | Combined challenge | Two sources, three parcels, sorter, wall and shared route; reinforce all core rules. |

These are teaching briefs, not finished board layouts. Each exact board must be authored, replay-tested and run through the validator before it is included in a build.

## 7. Visual direction

### Theme
A warm, handcrafted miniature parcel depot / tabletop delivery hub. The board should feel like a tactile logistics toy: crisp, friendly and practical. Do not make it resemble a military factory, industrial simulator or another game's visual identity.

### Palette roles
- Background: warm cream / very light warm grey.
- Board surface: muted deep teal or slate blue.
- Belt modules: soft steel, desaturated blue-grey or warm stone.
- Parcels: coral, marigold, cobalt, sage and lavender; every parcel also has a unique glyph.
- Destination docks: high-contrast surface, large symbol and short text label.
- Success: mint/green; warning: amber; route error: restrained coral red.

### Camera and environment
- Fixed orthographic 3/4 top-down/isometric framing.
- Keep the whole board visible; no camera orbit while planning or simulating.
- Use subtle depth/bevels and soft contact shadows. Board clarity outranks environmental decoration.
- A small camera emphasis on delivery is optional, but should not shift cells enough to harm spatial memory.
- Use a static miniature depot background with only restrained environmental accents. Do not put animated decoration behind routes.

### Materials and rendering
- Matte painted board and belt modules, slightly bevelled edges, satin parcel surfaces.
- One broad soft key light and restrained ambient fill.
- URP with baked/static lighting where possible; minimal real-time shadow casters.
- No required bloom, depth of field, motion blur or expensive reflections.

## 8. UI and screen flow

1. Boot/loading.
2. Home: Play / Continue, Level Select, Settings. No shop/currency.
3. Level Select: simple path or compact grid, completed state and lock state.
4. First-run tutorial: short instruction, highlighted cell, animated hand only when needed; player performs the action.
5. Plan HUD: level title, parcels delivered/total, Undo, Reset, Run, Pause.
6. Conveyor tool tray: Straight, Corner, Sorter; remaining piece count; selected state.
7. Sorter configuration: destination glyph on one side, branch direction on the other; preview the mapping before closing.
8. Route preview: directional arrows, valid/uncertain connection feedback.
9. Simulation HUD: delivered count, Pause, Stop / Edit Plan.
10. Route error / wrong dock / deadlock card: show exact parcel and cause; Edit Route / Restart.
11. Win card: all docks lit, concise completion statement, Next Level / Replay.
12. Pause and Settings: Resume, Restart, Music, SFX, Haptics, Reduced Motion, Home.

No fake controls. Use familiar icons only for common actions; label game-specific routing controls.

## 9. Interaction, animation, VFX and audio

Recommended starting targets; tune in the actual Unity build:
- Belt placement: 120–160 ms snap to grid; subtle scale/settle.
- Belt rotation: 100–140 ms quarter turn; update the route arrows immediately.
- Sorter mapping: crisp 120–180 ms state change; show a persistent mapping legend.
- Run start: 180–240 ms miniature motor-start cue, then first cell movement.
- Parcel travel: 260–360 ms per cell with a clear stop/settle.
- Correct delivery: 180–260 ms dock illumination, parcel settle and short chime.
- Route error: stop movement, amber/coral cause outline and a short muted clunk; avoid punitive shaking.
- Win: 500–900 ms dock-by-dock confirmation, a small local particle burst and result panel.

Audio identity: soft mechanical clicks, tiny motor start, restrained rolling, warm two-note delivery chime, muted deadlock clunk and a short original completion sting. No repetitive loud conveyor loop. Provide separate Music/SFX controls and optional haptics. Game remains clear with audio muted.

VFX budget: local particles, short highlights and small scale/colour changes. Never obscure a route arrow, parcel glyph, dock or connection. Pool transient particles and support Reduced Motion.

## 10. Unity architecture proposal

### Data assets
- `CargoLevelDefinition` ScriptableObject: dimensions, cell map, sources, parcels, docks, build cells, initial belt pieces, piece inventory, intended plan and tutorial steps.
- `ConveyorTileDefinition`: tile type, entry side, output side(s), allowed orientations and view prefab.
- `CargoParcelDefinition`: parcel ID, destination ID, glyph ID, accent colour, start cell.

### Runtime systems
- `CargoBoardModel` — authoritative logical grid.
- `CargoBoardView` — board rendering and touch-to-cell mapping.
- `BeltPlacementController` — place, rotate, configure sorter, undo and reset.
- `RouteGraphBuilder` — resolve cell connections and destination-aware branches.
- `RoutePreviewController` — display route arrows and disconnections.
- `CargoSimulationController` — fixed tick, pause, resume, stop and restart.
- `CargoParcelState` — logical cell, destination and delivery state.
- `CargoTickResolver` — stable deterministic movement and cell claims.
- `CargoFailureDetector` — wrong dock, missing connection, deadlock and cycle.
- `CargoLevelValidator` — verify intended route and full delivery for authored levels.
- `CargoSaveService`, `CargoAudioEvents`, `CargoUIController`.

Puzzle logic must not depend on animation callbacks, Rigidbody forces or frame rate. UI and presentation read the committed logical state.

## 11. MVP boundaries and acceptance criteria

**Target content:** 8 authored levels. If the deadline or quality gates slip, ship fewer levels rather than unverified ones; aim for at least 5 fully tested levels only as a documented fallback.

Required:
- First-run tutorial with a player-performed first placement.
- Plan / Run / Pause / Edit Plan / Undo / Reset loop.
- Straight, Corner and Sorter pieces only.
- One to three parcels per level; destination glyph + label + colour.
- All win/fail conditions above; every failure explains its cause.
- Local progress and settings persistence.
- Music/SFX/reduced-motion settings.
- 100% of shipped levels pass editor-time validation and a playthrough smoke test.
- UI fits 360×800 and 320×640 logical portrait test frames with safe areas respected.
- Android build tested on at least one lower/mid-range device and one higher-end device where available.
- Target 60 fps where hardware permits; no gameplay correctness dependency on FPS.
- Asset register complete for every third-party asset.

**Not required for MVP:** online accounts, ads, IAP, currency, daily challenges, multiple depot themes, level editor, procedural generation, leaderboards, timed gates, moving belts, bridges/overpasses or analytics backend.

## 12. Risks and validation questions

1. Does configuring a destination-aware sorter feel intuitive on a phone? Test the glyph-to-exit interaction in a small paper/prototype test before creating many levels.
2. Is the route error language understandable without a text-heavy modal? Test one missing-connection case and one wrong-dock case.
3. Does the shared-track queue remain readable at the proposed speed? Adjust tick interval and parcel spacing after a device test.
4. Confirm the Cargo Flow title is available for store use; no trademark/store-name clearance has been completed.

## 13. Definition of done

A build is not “done” because a board looks attractive. It is done when a new player can learn the loop, every control works, all authored routes validate, every failure is recoverable, progress persists, and the game behaves consistently on target Android devices.
