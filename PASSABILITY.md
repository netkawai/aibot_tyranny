# Passability patterns — from Pillars of Eternity screenshots to Tyranny

User request (2026-12-31): PoE dungeon exploring was very slow because clicks
landed on walls/obstacles. Categorize the graphical images from PoE
screenshots: what parts are passable and what parts are not. Create graphical
image patterns and apply them to Tyranny.

Tool: [`gamebot/passability.ps1`](gamebot/passability.ps1) +
[`gamebot/Passability.psm1`](gamebot/Passability.psm1) (PowerShell 5.1 + C#,
System.Drawing). Outputs an annotated overlay PNG with green (walkable), red
(blocked), yellow (uncertain) cells and numbered candidate click targets.

## Graphical patterns learned from PoE scenes

Examples used (in `C:\Users\kawai\repos\aibot_pillars_of_eternity\scenes\`):

- `125-tower1-start.png` — dark Heritage Hill tower dungeon: lit cobblestone
  floor patches surrounded by black unexplored void, rock/rubble, machinery,
  tables, pillars.
- `142-tower2-entry.png` — circular patterned stone chamber with bookshelves,
  desks, pillars, combat clutter and character/enemy circles.
- `1005-mausoleum2.png` — tomb floor around a sarcophagus, dialogue panel
  covering the lower ~60% of the screen, black void corners.
- `1016-burial-walk.png` — wooden bridge planks over bright blue water, grassy
  shore, bridge posts/braziers.
- `07-game-printwindow.png` — Hearthsong passage.

### Passable (walkable) patterns

| Surface | Visual signature | Examples |
| --- | --- | --- |
| **Stone / cobblestone / flagstone floor** | Gray / blue-gray / gray-brown; moderate, even luminance; low-to-moderate saturation; regular tile/cobble texture; local edge density low-to-moderate; broad connected region. | PoE tower 1 & 2, mausoleum, Tyranny camp ground |
| **Wooden planks / bridge** | Brown/orange planks; medium saturation; strong directional line texture but smooth overall; bounded by water/void. | Burial Isle bridge |
| **Dirt / grass / sand path** | Earthy brown/green; low saturation; smooth-to-moderate texture; broad connected region. | Burial Isle shore, wilderness paths |
| **Stairs / doorways** | Lighter stone strip with repeating step edges, connected to floor regions. | PoE tower stairs |
| **Dark ground (night scenes)** | Low luminance (25–60) but smooth and textured; not near-black. Tyranny's Scarlet Chorus Camp is a night scene — most of the camp ground falls here. | Tyranny camp |

### Blocked (non-walkable) patterns

| Obstacle | Visual signature |
| --- | --- |
| **Black void / unexplored / out-of-bounds** | Near-black cells (luminance < ~18–22), uniform, large areas. |
| **Walls / cliffs / rock / rubble** | Very dark brown/gray, high local edge density and high local variance; chaotic texture; usually borders rooms/paths. |
| **Water** | Blue/cyan dominant (B > R, B > G), saturated, moderate brightness with ripple texture. Note: dark blue-tinted night ground is **not** water — water requires brighter blue pixels. |
| **Fire / torches / magic glow** | Very bright (lum > ~212) and saturated orange/yellow/magenta; small hot spots. |
| **Props / furniture / barricades / tents / bookshelves / pillars / braziers** | High edge density + warm/saturated clutter or high local variance; small disconnected blobs inside walkable areas. |
| **Characters / selection circles** | Green/red circles and bright character silhouettes; exclude from obstacle decisions (party anchors). |
| **UI / dialogue panels** | Bottom action bar/portraits, minimap, top banner, right-side buttons (Tyranny); bottom bar/combat log/top portraits (PoE); large dark-brown dialogue panel covering the lower screen. |

### Classifier rules (cell features)

For each grid cell (default 24 px; 1366×768 → 57×32 cells):

- Pixel features: luminance, saturation, hue, dark fraction (lum < 22), bright
  fraction (lum > 212 & sat > 0.42), water fraction (B > 1.25R, B > 1.08G,
  sat > 0.30, lum > 55), warm/green fractions, Sobel edge magnitude.
- Cell features: mean luminance/saturation, std-dev, mean edge, fractions.
- Labels:
  - `blocked` if UI cell, or dark > 0.80 & lum < 18, or water > 0.42,
    or bright > 0.16, or edge > 55 & (sat > 0.50 | warm > 0.35 | std > 45).
  - `walkable` if edge < 48 & std < 48 & water < 0.35 & dark < 0.88 & lum > 10.
  - `blocked` if edge > 45 & dark > 0.35; else `unknown`.

### Validation against Tyranny ground truth

Tyranny exposes its real walkmesh/navmesh through the bridge
(`walkable <x> <y>` / `walkgrid <step>`, using the same
`Physics.Raycast` + `NavMesh.SamplePosition` test as `Game.Player.IsMouseOnWalkMesh`).
The analyzer compares its image-based labels with `walkgrid` cells:

- Scarlet Chorus Camp (night scene, 1366×768, step 24):
  **precision 0.855, recall 0.829, F1 0.842** over 1,552 non-UI cells
  (bridge walkable 1,325; classifier walkable 1,286). The overlay shows
  green = both walkable, red = both blocked, **yellow outline** = image says
  walkable but navmesh says blocked (false positive, e.g. props/characters),
  **blue outline** = image says blocked but navmesh says walkable (false
  negative, e.g. dark ground/torch light).
- PoE scenes have no live bridge; overlays were checked visually: tower
  floors/bridge planks/shore are green; black void, water, rubble, furniture,
  dialogue/UI are red.

## Applying it to Tyranny exploration

1. Capture the current view: `.\bot.ps1 bridge 'screenshot C:/.../view.png'`.
2. Run the analyzer with bridge ground truth:
   ```powershell
   cd gamebot
   .\passability.ps1 -Image ..\scenes\view.png -Bridge -Out .\passability\out\view-overlay.png
   ```
   The numbered magenta targets are safe click points (erosion-filtered:
   walkable cells with walkable 4-neighbours, 90–520 px from the party,
   spaced ≥ 90 px apart). In bridge mode targets come from the navmesh
   ground truth, so they are guaranteed clickable walkable points.
3. Click one of those points (or a point from `walkgrid`) instead of guessing;
   re-capture after moving. Prefer the in-game map (`M`) for route planning and
   use normal walking/transitions.
4. For PoE-style image-only use (no bridge): `.\passability.ps1 -Image
   <poe-screenshot> -Game poe -Out <overlay.png>`.

## Notes / limits

- The classifier is a heuristic, not a trained model; it is tuned for PoE/Tyranny
  palette and the 1366×768 layout. UI masks assume that layout.
- Night/dark scenes (Tyranny camp) have low contrast; the navmesh `walkgrid` is
  the authoritative source when the game is live. The image classifier is the
  fallback and cross-check.
- Dialogue panels / full-screen menus are not fully auto-detected; do not run
  exploration while a dialogue/menu is open.
- The tool is read-only: it does not click or change game state.
