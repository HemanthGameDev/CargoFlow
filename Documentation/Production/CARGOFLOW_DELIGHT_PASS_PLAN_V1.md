# CargoFlow — Delight Pass Plan v1 (2026-12-06)

Owner request (summary): show players how the game works first (tutorial); pieces drop into place from above; an
icon-first, self-explanatory HUD; much better SFX and real cozy-game music; use Cinemachine and Splines; more levels;
Blender assets where needed; more UI polish; apply what the handoff bundles ask for; "wow", with attention to detail.

Sources this plan follows: `CARGO_FLOW_GAME_DESIGN_BRIEF_V1.md`, handoff FINAL v003 docs 03 (roadmap), 08 (content,
audio, VFX, feel, tutorial, accessibility) and 11 (decision register), and this session's handoff.

## Ground rules kept

- Simulation stays deterministic and frame-rate independent; everything below is presentation that follows accepted
  events (doc 08 §5). No new rules hidden in the tutorial (doc 08 §8).
- No IAP, ads, analytics, login, timers or online services. No downloads: music, SFX and art are made here (code,
  offline synthesis, Blender). Packages added only where the owner asked: **Cinemachine** and **Splines** (Unity's own,
  versions picked by the Package Manager for 6000.3).
- Machine models are the owner's design: no geometry changes to them (memory: machine-art decisions).
- Meaning never by colour alone: icon + shape + short word (doc 08 §9).
- Each phase ends compiled, tested in EditMode, checked in Play Mode, and written into the handoff.

## Phases (in order)

### 1. Placement that drops in from above
A placed piece falls from ~1.2 m straight down onto its cell (ease-in, small squash on landing), a dust puff and a
soft wooden "thock" on touchdown, a slight board shake only for the first piece. Removing lifts it up and away; rotating
spins on the spot with a click. Ghost preview hovers above the cell. Reduced motion: appear in place.

### 2. Icon-first HUD (landscape column)
- Tool tiles show a drawn picture of the piece (straight, corner, T, cross, diverter, merger) with a count badge
  ("×3"); the chosen tile lifts and glows; empty tiles grey out with "0".
- Undo / Reset / Rotate / Run / Pause / Stop become icon buttons (↶, ⟲, ↻, ▶, ❚❚, ■) with a small word under each.
- Header becomes a goal strip: level number badge + parcel icon(s) → depot icon, with the short goal text.
- Status line keeps one short sentence, led by an icon (✓ / ! / i).
- Existing object names and layout contracts are kept so the 40 test classes still hold.

### 3. Tutorial ("how it works", Level 1 first, then one tip per new mechanic)
Event-driven state machine (doc 08 §8) with a hand pointer that points at real targets and waits for the real action:
1 tap the Straight tile → 2 tap the glowing cell (×3, the cells pulse in order) → 3 press RUN → 4 watch the parcel
reach the depot → done card. Dim mask with a hole around the target, short captions, **Skip**, never blocks Undo/Reset,
no softlock (if the player does something else the step re-targets). Saved as done; replay from Settings.
Later levels show a one-card "New piece" tip the first time a mechanic appears (corner, T, cross, diverter, merger).

### 4. Sound and music
- **Music**: three original cozy loops made here (offline synth → WAV in Resources): *Menu* (warm Rhodes/marimba,
  soft bass, brushed shaker, ~80 bpm), *Planning* (sparser, same key), *Run* (adds a light rhythm layer). Cross-fade
  between them; ducks under the win jingle. Seamless loop points.
- **SFX library** rebuilt as recorded-quality synthesis with variations: UI tap/back/confirm, tile select, piece
  drop/rotate/remove/invalid, motor start/loop/stop, parcel emerge/roll/bump/settle, scanner sweep+beep, diverter
  servo, merger gate, depot accept chime/reject buzz, fall + bonk, star dings (rising), win jingle, level-clear fanfare.
  Pitch variation + voice limits (doc 08 §6).
- **Settings**: Music and SFX sliders/toggles, saved. App focus loss pauses audio.

### 5. Cinemachine and Splines
- Menu camera: Cinemachine cameras for Title and Level Select with a blended move (replacing the hand-written blend),
  gentle noise for life.
- Level intro: a short fly-in along a Cinemachine Spline Dolly from the depot door to the play view (skippable by tap,
  off under reduced motion), then the normal framed camera.
- Win: a slow push-in on the depot while the card shows.
- Splines: menu diorama parcels ride a spline (the same path language as the board), and the level intro dolly path.

### 6. More levels (Chapter 1 grows from 4 to 8)
Using the six working conveyors, one new idea per level (doc 08 §1):
5 *Two Doors* — first Diverter (one parcel type, pick the side);
6 *Side Road* — first Merger (two sources join);
7 *Sort It Out* — Diverter sorting by package type (A left, B right);
8 *Rush Hour* — combine: merge two sources, then sort.
Each level: definition in code (same pattern as 01–04), a solution checked by an EditMode test that runs the real
simulation, and a scene dressed by an editor builder from the Level 01 room (machines placed from the level data).
Final campaign design stays a later gate (decision register); these are playable, tested chapter levels.

### 7. UI polish and art
Pause menu (resume, restart, levels, settings), Settings panel (music, SFX, reduced motion, replay tutorial), level intro
card (number, name, the new piece's icon), smoother screen transitions, button sounds everywhere, a second depot marker
(B) and small Blender props only where a new level needs them (crate stacks, wall lamp) — exported versioned, sources
kept outside the repo.

### 8. Verify and hand off
Full EditMode regression class by class, Play Mode screenshots of every new screen, the user's open scene restored,
`SESSION_HANDOFF_LATEST.md` updated after every phase.

## Open owner decisions (not needed to start)
Final level count and worlds; whether haptics should be added (needs device testing); music style sign-off after
listening.

## Outcome (2026-12-06)
All eight phases were carried out; `SESSION_HANDOFF_LATEST.md` has the evidence per phase. Where the result differs from
the plan above:
- Levels 5–8 scenes are built from the diverter bench scene (it already holds the scanner and a receiver), not the
  Level 01 room; the builder places the owner's machines from the level data.
- The level intro card is the loading shutter's sign (LEVEL n / name); a NEW PIECE card follows for a new piece, and a
  one-time SORTING card on the first level that sorts by tag.
- No new Blender props were needed: the new levels reuse the owner's source, scanner and receiver machines. The second
  depot marker is a floating A/B sign on each typed receiver's roof.
- The settings card also replaces the separate pause menu: in a level it holds the run and offers RESUME, RESTART, LEVELS.
