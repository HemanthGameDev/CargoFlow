# Cargo Flow — Prototype Visual & Game-Feel Audit

**Review date:** 20 November 2026  
**Source:** `WhatsApp Video 2026-11-20 at 2.06.44 PM.mp4`  
**Duration:** 2:33.3  
**Source frame:** 478×850 at 30 fps (phone-recorded view of a desktop browser preview)  
**Scope:** Cargo Flow only. Gravity Grid is not shown in this recording.

## 1. Executive review

The recording shows a functioning Cargo Flow prototype with a coherent first visual direction and a teaching sequence through at least Levels 1–7. The current layout is understandable: a light warm page, a large teal puzzle board, readable parcel/dock symbols, a clear RUN button, piece controls, progress count and level-completion cards. The tutorial, route planning, sorter setup, shared-track routing and limited-parts challenge are all visible.

**Recommendation:** keep the information architecture and core mechanic. Do not restart the design. The next Unity pass should upgrade the same structure into a crafted, tactile miniature depot: better board depth, physically convincing conveyor pieces and parcels, clearer interaction states, richer delivery feedback, and a distinctive audio identity. The current prototype is already a useful logic/flow reference; it is not yet the final art direction.

## 2. What is directly visible in this recording

| Approx. time | What appears | Review note |
|---|---|---|
| 0:00–0:05 | Cargo Flow home screen; `0/8 Depots Cleared`, settings icon, Cargo Flow Depot logo, tagline, illustrated route, Play · Level 1, Level Select and Settings | Strong foundation and a clear primary action. |
| 0:10 | Level 01 — First Delivery; delivered 0/1; instruction to place three straight belts; tutorial progress strip says ready to start | Good progressive tutorial guidance. |
| 0:15 | Level 01 win card; delivery 1/1; completed in 4 ticks; Next Level, Replay and Levels | Success state is clear but visually static/simple. |
| 0:20–0:25 | Level 02 — Around the Corner; player configures a right-angle route; Run/Pause and Stop/Edit Plan appear | Core directional-routing language is visible. |
| 0:30–0:40 | Level 03 — Two Destinations; circle/A and diamond/C destinations, separate routes and a central obstacle/build cell | Glyphs supplement colour, which is good for accessibility. |
| 0:45–0:55 | Level 04 — Blocked Bay; route around two central concrete pillars; Rotate/Flip and piece inventory visible | Obstacle and available pieces are readable, though the board and components are flat. |
| 1:20 | Level 04 win card; delivery 1/1; completed in 7 ticks | Same result-card pattern persists. |
| 1:25–1:30 | Level 05 — Sort It; Configure Sorter modal, Dock A → North, Dock B → South, Routing Preview and Confirm Mapping | This is a particularly important interaction and should receive more visual attention. |
| 1:35 | Level 06 — Shared Track; three parcels share a bottleneck and split to different destinations; Level 05 completion is shown | The level progression introduces a meaningful new planning challenge. |
| 1:40–1:50 | Sorter configuration for Level 06; A North and C South; Routing Preview visible | Retain the persistent mapping preview; it helps explain the branch. |
| 1:50 | Level 06 win card; delivered 3/3; completed in 9 ticks | Useful result facts; can be presented with more delight. |
| 1:55–2:30 | Level 07 — Limited Parts; instruction to reuse fixed belts to connect Triangle B and Hexagon D within a parts budget; board contains fixed routes and obstacles | Good synthesis/challenge. Recording ends while this level is still active. |

The home screen indicates eight depots in total, but Level 08 is not shown. No level-select screen, settings screen, pause overlay, explicit failure state or Gravity Grid screen is captured.

## 3. What is working — preserve this

1. **Brand promise:** “Plan the route. Start the flow. Deliver every parcel without a jam.” explains the game quickly.
2. **Home hierarchy:** logo and tagline, one prominent Play action, then Level Select and Settings. Keep this simple hierarchy.
3. **Gameplay hierarchy:** level name and objective at the top, delivery count near it, board in the centre, tools/actions below. This is a sound mobile composition.
4. **Board readability:** the teal board contrasts with the light page. Cell layout and route pieces are understandable in the recording.
5. **Glyph-based parcel identity:** circle, triangle, diamond and hexagon-style symbols make destination identity more robust than colour alone.
6. **Teaching order:** First Delivery → Around the Corner → Two Destinations → Blocked Bay → Sort It → Shared Track → Limited Parts. This is a strong progression from simple routing to branching, queues and constrained inventory.
7. **Sorter UX concept:** showing dock assignment and a Routing Preview is good. It makes the branch rule explicit.
8. **Result information:** delivery count and completion ticks are useful, relevant puzzle feedback. Keep them, but do not turn the result into a heavy scoring economy.
9. **Control language:** the video shows Run during planning and Pause / Stop-Edit Plan during simulation, which makes the phases legible.

## 4. Highest-impact improvements for the Unity production version

### P0 — Board and object art (largest visual return)

The current screen is primarily a flat 2D UI: cream page, teal rounded board, low-relief cells, pale square modules, small arrows and parcel/dock symbols. The actual game should feel like a tiny handcrafted delivery workshop without losing the exact grid clarity.

- Build a shallow, raised tabletop board with softly bevelled edges and a clean cell rhythm.
- Give buildable cells a subtle inset surface; use a restrained highlight for the currently selected cell.
- Make straight belts, corner belts and sorter junctions visually distinct even before reading their arrows.
- Convey belt direction with large, high-contrast directional markings, plus small animated rollers/tread only during simulation.
- Make parcels look like tiny cardboard packages with a visible destination stamp/glyph; keep shape/glyph and colour together.
- Make source and dock structures clearly different from ordinary parcels and buildable pieces.
- Render fixed obstacles as chunky depot objects (for example, concrete/painted plinths or stacked cargo blocks) with distinct material and height.
- Keep a fixed orthographic, gently tilted top-down view. Do not use a dramatic isometric angle that makes ports or cells hard to read.

### P0 — HUD hierarchy and touch states

The hierarchy is good, but many controls and labels look like prototype-grade generic buttons. In Unity:

- Header: compact level number + title, delivered `x/y`, pause. Use consistent alignment and comfortable spacing.
- Objective: place the short instruction in a small, well-contrasted objective card; retain destination glyph chips where relevant.
- Board: give it the largest stable area. Keep all cells and ports visible while planning and running.
- Tool tray: present Straight / Corner / Sorter as distinct tactile tool cards with icon, short label and remaining count. Make selected, disabled, exhausted and placed states unmistakable.
- Context controls: Rotate and Flip should be close to the selected tool or tile and visibly enabled/disabled. Avoid tiny secondary text labels.
- Primary action: RUN should remain the clearest action in Plan mode. During simulation, replace it with Pause and a clearly labelled Stop / Edit Plan action.
- Use generous touch targets and spacing, not merely mouse-friendly hit areas. Test actual Android touch input.
- Remove the temporary `TaskFlow` shell label from the final game if it is not an intentional publisher/brand identity; the home screen currently says Cargo Flow Depot.

### P1 — Sorter configuration

At approximately 1:25 and 1:40, the sorter modal covers a large portion of the board. Its North/South mapping and Routing Preview are useful, so keep the information, but improve the presentation:

- Use a polished bottom sheet or compact contextual panel while leaving the selected sorter visible behind it.
- Highlight the selected junction on the board and show the entry direction.
- Show each dock glyph mapped to a large directional arrow (not just colour/word selection).
- Keep the Routing Preview persistent and update it immediately when the mapping changes.
- Make Confirm Mapping the clear primary action; Cancel/close stays secondary.
- Animate the branch arrow gently when a mapping changes.

### P1 — Delivery and win feel

The current win card is readable and informative, but the repeated plain checkmark card does not yet feel like a memorable reward.

Suggested sequence:
1. Final parcel reaches the dock and settles into place.
2. Dock illuminates with the parcel's matching glyph.
3. Other completed docks give a brief quiet confirmation.
4. Board dims slightly; a small local paper/parcel-themed particle burst appears near the delivered dock (not over the whole screen).
5. Result card rises/fades in with `Level Cleared`, parcels delivered and ticks used.
6. Depot progress indicator advances (for example, 4/8 depots cleared).
7. Next Level is the obvious primary action; Replay and Levels remain secondary.

Avoid adding coins, forced ads, energy or an unnecessary star economy. A calm “Clean Delivery” or “No Jams” descriptor is enough if the level outcome supports it.

### P1 — Animation and VFX language

The sampled still frames cannot establish frame-rate smoothness or precise animation quality. A direct screen capture is needed for timing review. For the Unity target, use a consistent motion vocabulary:

| Event | Suggested response | Starting duration |
|---|---|---:|
| Tool selected | Gentle lift/outline and pressed state | 100–140 ms |
| Belt placed | Snap to cell, tiny scale settle, ports/arrows appear | 120–160 ms |
| Belt rotated/flipped | Crisp quarter-turn/flip and settle; arrows update immediately | 100–150 ms |
| Sorter mapping changed | Branch arrow and glyph assignment update with short ease | 120–180 ms |
| Run begins | Controls transition; brief motor-start cue | 180–240 ms |
| Parcel moves | Smooth cell-to-cell glide with small settle; don't bounce excessively | 260–360 ms per cell |
| Conveyor active | Subtle rollers/tread movement only while running | Loop, low contrast |
| Correct delivery | Dock pulse + parcel settle + few tiny particles | 180–260 ms |
| Route error | Stop cleanly and highlight the exact parcel/cell/port | 180–260 ms |
| Win card | Soft dim + panel rise + short dock confirmation sequence | 500–800 ms |

Keep VFX local and pooled: small placement dust/spark, brief path-trace pulse on validation, restrained dock glow, a few parcel-paper confetti pieces on win, and a clear route-error outline. Effects must never cover arrows, glyphs, ports or cell boundaries. Add Reduced Motion support.

### P1 — Cozy environment and lighting

- Use a warm, gently lit parcel-workbench environment: ivory paper/wood backdrop, muted sage accents, teal board, soft sunlight-like key light and low-contrast contact shadows.
- Place only a few environmental accents at the margins (a shelf silhouette, tiny depot sign, parcel labels or a subtle plant). The puzzle board remains the hero.
- Use painted metal for conveyors, matte tabletop/board, cardboard for packages and softly coloured enamel for docks.
- Keep reflections and bloom restrained. Do not make the environment photoreal or cluttered.
- Maintain board contrast and cell legibility at small phone sizes.

### P2 — SFX and music

The audio analysis detected no spoken commentary. It classified the sound as UI/game clicks and chime-like tones, plus physical mouse clicks and faint ambient background noise. This camera-recorded audio is not clean enough to judge the exact mix or confirm a complete music system; no clearly identifiable music bed is evident.

Recommended original event map:
- Tool select: soft tactile click.
- Valid placement: compact mechanical snap.
- Rotation/flip: short mechanical tick.
- Sorter mapping: switch/lever click.
- Run: brief motor-start cue.
- Parcel movement: quiet rolling/belt sound, varied subtly; do not use an irritating constant loop.
- Queue/wait: usually silence or an extremely low idle bed.
- Delivery: warm two-note chime.
- Route error: muted clunk with restrained warning tone.
- Level clear: short musical resolution.

Use separate Music/SFX/Haptics controls. Keep gameplay understandable while muted. Capture a clean direct export for final sound-mix review so physical mouse clicks and room noise are not part of the evaluation.

## 5. Important validation gaps

- The video is a phone camera recording of a desktop browser preview, not a direct Android capture. Browser chrome, tabs, Windows taskbar, screen angle and glare are capture artefacts, not in-game UI.
- Touch usability has not been verified. The recording shows a mouse cursor; test finger placement, drag, rotate and button hitboxes on an actual phone.
- Smoothness cannot be judged reliably from frames sampled every five seconds. Capture a direct 60 fps screen recording or Unity profiler evidence.
- No explicit failure state, pause overlay, level-select screen or settings screen is shown. These remain unaudited, not necessarily missing from the prototype.
- No Gravity Grid gameplay is included. Gravity Grid needs a separate recording and review.

## 6. Recommended next work package

1. Freeze current Cargo Flow logic unless tests reveal a real usability or correctness problem.
2. Create a style-frame set for Cargo Flow: home, gameplay, sorter sheet, win, and object/material sheet.
3. Approve the board, parcel, dock and conveyor visual language before creating large asset quantities.
4. Build a complete Unity 6 vertical slice for Level 1–3 plus one representative sorter/branch level. Include all first-session screens and production-quality game feel.
5. Test on a real Android phone; measure touch target comfort, frame pacing, board readability, battery/heat and audio mix.
6. Once approved, apply the production style system to the rest of the level set.
7. Review Gravity Grid separately after its prototype recording is shared.

## 7. Decision summary

**Keep:** game loop, home hierarchy, centred board, delivery counter, glyph-based parcel IDs, Run/Pause/Stop phase controls, level-teaching sequence, sorter Routing Preview, ticks and concise win data.

**Upgrade:** 2D board into tactile stylised 3D, belt/parcel/dock materials, lighting, tool tray, selection states, sorter sheet, win animation, placement/movement/delivery VFX, event-based SFX and cozy environmental framing.

**Do not add yet:** currencies, shop, forced ads, daily rewards, leaderboards, extra mechanics, excessive score/stars or a complicated environment. Polish the proven loop first.
