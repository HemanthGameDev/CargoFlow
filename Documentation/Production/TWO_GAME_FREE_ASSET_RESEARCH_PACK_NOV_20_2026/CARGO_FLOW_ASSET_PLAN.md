# CARGO FLOW — ASSET AND PRESENTATION PLAN

**Design goal:** a warm, handcrafted miniature parcel depot / tabletop delivery workshop. The conveyor network, parcel identity and dock destinations remain the readable centre of the puzzle.

## 1. Art pillars

1. Tactile miniature mechanics — painted-metal belts, rollers, switches and bevelled board.
2. Warm parcel identity — small cardboard packages, paper labels, embossed / printed destination glyphs.
3. Calm workshop atmosphere — warm cream background, muted sage/olive, teal board, soft sunlight.
4. Legible logistics — entry/exit ports, directional arrows and dock glyphs must stay obvious.

## 2. Ranked asset acquisitions

### Download and inspect first

**A. Kenney Factory Kit — rank 1 (10/10 fit)**  
https://kenney.nl/assets/factory-kit  
CC0, 140+ models; official tags explicitly include conveyor belt, industrial, warehouse and factory. Inspect the exact meshes and materials; do not assume every model is suitable for mobile. Likely use: rollers, machines, factory/depot detail, belt supports, structural props.

**B. Kenney Conveyor Kit — rank 2 (9.5/10 fit)**  
https://kenney-assets.itch.io/conveyor-kit  
CC0 1.0 stated on the pack page; 60+ models. Likely use: straight and corner belt visual variants, modular segments and mechanical fittings. Confirm topology and port visibility against our entry/exit rules. Create the sorter ourselves if no matching branch geometry is present.

**C. Kenney Prototype Kit — rank 3 (8/10 blockout)**  
https://kenney.nl/assets/prototype-kit  
CC0. Use temporarily for board dimensions, walls, source/dock positions and camera validation, then replace it.

**D. Kenney UI Pack + Board Game Icons + Input Prompts**  
https://kenney.nl/assets/ui-pack  
https://kenney.nl/assets/board-game-icons  
https://kenney.nl/assets/input-prompts  
All are listed CC0 on their official pages. Use as wireframe building blocks, not the finished brand. Parcel destination glyphs must remain distinguishable on a phone, and the glyph must always accompany colour.

**E. Material sources**  
Poly Haven Wood Table: https://polyhaven.com/a/wood_table  
Poly Haven Wood Table 001: https://polyhaven.com/a/wood_table_001  
ambientCG: https://ambientcg.com/  
Both libraries are CC0. Use only a few 1K/2K maps and grade them into a stylised art direction; avoid photoreal detail density.

## 3. Model list: what to source versus custom-build

| Asset family | Source strategy | Reason |
|---|---|---|
| Straight conveyor | Start with Conveyor Kit; custom-adjust port markers | Must communicate direction and cell-to-cell connectivity |
| Corner conveyor | Start with Conveyor Kit; custom-adjust arrow/roller flow | 90-degree turn must be visually unmistakable |
| Sorter junction | Prefer custom mesh/mesh combination | Two outputs and destination mapping are signature interactions |
| Parcel | Custom 3D models (3–5 silhouette types) | Hero object and destination identity; needs original style |
| Source dock | Custom mesh | Distinct intake silhouette and parcel spawning location |
| Destination dock | Custom mesh | Should accept only its matching glyph; clear success light |
| Buildable board cells | Custom tray/cell mesh | Establish the miniature tabletop quality and exact cell footprint |
| Walls/obstacles | Kenney Factory Kit or custom variants | Keep obstacle collision shape obvious |
| Workshop dressing | Kenney Factory Kit + limited Quaternius Furniture | Low-priority background-only props |
| HUD icons | Kenney UI/Board Game Icons; optionally Lucide for generic settings | Use a consistent line/filled treatment and custom colour/shape |

## 4. Cargo Flow VFX set

Build in Unity Particle System / simple Shader Graph rather than importing heavy VFX Graph assets:

- `BeltPlace_Puff`: tiny dust/soft puff; one short burst, very low particle count.
- `BeltRotate_Glint`: one brief small edge highlight when a belt rotates.
- `RoutePreview_Flow`: directional arrows animate or pulse along the planned route; no trail that hides cell ports.
- `RunStart_Motor`: restrained motor status light and optional 1–2 frame gear/roller motion.
- `ParcelTravel`: no large particles; perhaps subtle under-parcel shadow and low-intensity movement accent.
- `DockDelivery`: small local dock glow + 2–5 tiny paper/soft star particles + parcel settle.
- `LevelWin`: dock confirmations in sequence; one modest local celebratory particle burst.
- `RouteError`: highlight the exact parcel and incorrect port/cell; no explosion, red screen flash or harsh camera shake.

Particle Pack and Light Masks are CC0 texture sources, not complete effect prefabs. Use these only if they improve clarity and pass the Android profiler.

## 5. Cargo Flow audio shopping list

Use:
- Kenney Interface Sounds (CC0) for UI base.
- Selected Sonniss GDC 2026 files for low-volume conveyor roller, switch, package set-down, cardboard rub, short mechanism and success chime. Keep source metadata/licence.
- Optional Mixkit SFX where the exact selected file is marked under the Free Sound Effects licence (explicit game/commercial use).

Avoid loud industrial loops and repetitive conveyor drone. The game should feel like a tiny tabletop workshop, not a factory simulation.

## 6. First Unity import structure

```text
Assets/
  _Game/
    CargoFlow/
      Art/
        Models/Conveyors/
        Models/Parcels/
        Models/Docks/
        Materials/
        Textures/
        Environment/
      Audio/
        UI/
        Gameplay/
        Music/
      VFX/
        Placement/
        Routing/
        Delivery/
        Completion/
      UI/
        Fonts/
        Icons/
        Screens/
      Data/
      Prefabs/
      Scenes/
      Scripts/
  ThirdPartyNotices/
  Licenses/
```

Store original downloaded archives outside `Assets` (for example `/Assets_Archive/CargoFlow/`). Import only selected optimised FBX/texture/audio files.

## 7. Cargo Flow acceptance pass

- Belt ports and flow arrows are readable at 320×640 and 360×800.
- The Sorter mapping can be understood without repeatedly opening a modal.
- Parcels remain clearly distinct from source/dock pieces.
- Delivery effect does not hide the next parcel or route.
- The board looks tactile but no prop is decorative noise inside the grid.
- All imported assets have source+licence entries in `ASSET_REGISTER.csv`.
