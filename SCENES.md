# Game scene log (2026-12-31)

Running record of what was on screen, captured with the `gamebot` engine /
bridge (`gamebot/bot.ps1`, screenshots in `scenes/`).

## State of play

- **Save loaded:** verified saves `Sizuka Library Lower Ruins`,
  `Sizuka Silence Started`, `Sizuka Snuffing Done`, `Sizuka Renata Dead`,
  `Sizuka Effigy Arrived`, `Sizuka Folant Interrogated`, `Sizuka Renamed`
  (2027-01-01), **Burning Library** ruins (`AR_0304` / `AR_0305`), Easy
  difficulty.
- **Party:** Sizuka (Fatebinder, L21; renamed in-game to **Sizuka** via bridge
  `rename_player`), Barik (`c_defender`, L21), Lantry (`c_historian`, L22),
  Verse (`c_mobiledmg`, L21). Full HP; upgraded with Exquisite Iron
  weapons/armor via bridge `give_item`.
- **Active quests:** *In Pursuit of Cairn* (Howling Rock — Attack the
  Earthshakers / Disrupt the Earthshaker's Ritual); *The Silence of Secrets*
  (log stale at barrier; archive retrieved/reported); *A Trial of Archons*
  (evidence vs Nerat / Ashe); *Stirring Visions* (optional; skip unless needed).
- **Completed:** Act 1 cleared; Act 2: The Dissonance of War (Cacophony),
  The Symphony of the Forge (Lethian's Crossing/Oldwalls), Snuffing Them Out
  (Renata eliminated at Effigy), Cairn's Final Song, Fangs and Fury
  (`0504_FangsAndFury=10`). Latest save: **`Sizuka Howling Rock Assault`**
  (Howling Rock, Chapter 2, Easy, verified zip/saveinfo).
- **Principal check:** `cheatsEnabled=false`, `achievementsDisabled=false`
  (bridge `cheats`).

## Scenes captured

| # | File | What it shows |
| --- | --- | --- |
| 1 | `scenes/01-scarlet-chorus-camp.png` | In-game capture (`Application.CaptureScreenshot` via bridge) at the Scarlet Chorus Camp: party of four with green selection circles, campfires/torches, the Fatebinder and companions, bottom-left party portraits, bottom-right minimap ("Scarlet Chorus Camp"), top location banner "Warriors' Day, 21 Span of Swords". |
| 2–18 | `scenes/02-tripnettle-arrival.png` … `18-ashes-tent.png` | Tripnettle Wilderness arrival/exploration, Kosmus/Fake Limp conversation, walk attempts, rebel camp & Pelox Florian encounter/report, Ashe's Tent council. |
| 19–32 | `scenes/19-citadel.png` … `32-climb-keys.png` | Vendrien's Well Citadel arrival, Fifth Eye conversation, west wall/climb switch attempts, wall-top and courtyard views (includes earlier broken-state diagnostics). |
| 33–39 | `scenes/33-after-end-cutscene.png` … `39-keep-entered.png` | Healthy wall-climb retry from a good save: `Cutscene_FI_ClimbUp`, party selected, courtyard combat/cutscene, Keep entered. |
| 40–56 | `scenes/40-keep-now.png` … `56-keep-barricade-click.png` | Citadel Barracks/Keep: Entry room fight, entry cleared, barricade exploration (barricades not destructible), south corridor. |
| 57–66 | `scenes/57-keep-south.png` … `66-keep-exit.png` | MessHall/kitchen fight cleared, Study fight cleared, FinalRoom fight cleared, exit gate/transition to Ascension Hall. |
| 67–70 | `scenes/67-ascension-travel.png` … `70-edict-node35.png` | Ascension Hall arrival (healthy `use_transition`), Tarkis Arri end node, post-fight Fifth Eye/Edict conversation node. |
| 71–80 | `scenes/71-spire.png` … `80-vision-end.png` | Story slides after Edict broken, Mountain Spire platform, Spire device interaction/visions of Lethian's Crossing/Oldwalls, Act 2 intro conversation end. |
| 81–82 | `scenes/81-tunon-court.png` … `82-tunon-ascend.png` | Tunon's Court arrival and post-testimony state (Tunon private audience via `talk CRE_SK_Tunon_Throne`). |
| — | `scenes/49-minimap-crop.png`, `59-minimap-crop.png`, `61-minimap-crop.png` | Zoomed minimap crops used to read explored rooms/red dots. |
| 83–89 | `scenes/83-cacophony.png` … `89-nerat-close.png` | Cacophony (Scarlet Chorus fort) arrival/exploration, Nerat's court, walking to Nerat for the strategy dialogue. |
| 90–92 | `scenes/90-lethian-arrived.png` … `92-forge.png` | Lethian's Crossing arrival (night town), Harchiand Bronze conversation, The Forge interior. |
| 93–99 | `scenes/93-lethian-third-tier.png` … `99-skypillar.png` | Third-tier Magebane Helm placement, Oldwalls door, Oldwalls Antechamber, Lethian's Crossing Runic Hall/Spire. |
| 100–118 | `scenes/100-antechamber.png` … `118-interact.png` | Antechamber exploration, Raetommon conversation/fight, beacon puzzle setup, Havoc fight, freeing Zdenya, post-quest state. |
| 119–120 | `scenes/119-burning-library.png`, `120-library-ruins.png` | Burning Library Exterior camp (Censor, Chorus teams, Boltok) and Burning Library - Upper Ruins after entering via NE entrance. |
| 121–122 | `scenes/121-sizuka-renamed.png`, `122-sizuka-sheet.png` | Burning Library Exterior after runtime rename; character sheet confirms player name **Sizuka** (L21). |
| 123–125 | `scenes/123-effigy-arrived.png`, `124-effigy-combat.png`, `125-eldian.png` | Effigy arrival/combat vs Renata and Sages, and Eldian at Lethian's Crossing (Magebane Helm handover). |
| 126–128 | `scenes/126-censor-end.png` … `128-censor-end.png` | Burning Library Censor handover/exit, archive reported to Nerat (Cairn's Final Song assigned). |
| 129–135 | `scenes/129-basilon-loot.png` … `135-octave-attack-choice.png` | Gulfglow Basilon loot bag (Shard of Pure Azurelith) and loot panel; Howling Rock Octave "We attack now." choice; Earthshaker breach warning. |
| 136–150 | `scenes/136-rockbridge.png` … `150-click-test2.png` | Howling Rock rock bridge: examine/raise interaction, `Cutscene_Rock_Bridge`, Earthshaker form-up cutscene, post-cutscene party state, and movement-lock diagnostics. |

## How captures work in Tyranny

- Tyranny is fullscreen D3D9 (Unity 5.4.4p4). GDI `CopyFromScreen` /
  `PrintWindow` capture the desktop or black instead of the game, and ffmpeg
  `ddagrab` returned "Desktop duplication access denied" in this session.
- The reliable still capture is the bridge command
  `.\bot.ps1 bridge 'screenshot C:/absolute/path.png'`, which calls
  `Application.CaptureScreenshot` in the game process (full framebuffer with
  UI). The file appears ~1 s later.
- **Archon battles:** record via **Steam overlay** (Steam Game Recording /
  clip capture) with video + game audio and upload the clips to **Steam
  Cloud**; do not record Archon battles locally.
- **Final ending/credits only:** use local `gamebot/record-video.ps1`; if
  fullscreen blocks capture, switch to windowed mode first (bridge
  `windowed 1366 768` or `Screen.SetResolution`). Verify with
  ffprobe/volumedetect.

## Verification history

- BepInEx 5.4.23.6 loads with Tyranny 1.2.1.160 (Unity 5.4.4p4).
- **Critical config:** `BepInEx\config\BepInEx.cfg` `[Preloader.Entrypoint]
  Type = MonoBehaviour` (default `Application` makes Tyranny hang at startup:
  plugin Awake runs, Update never ticks, working set stays ~100 MB).
- Bridge loaded: `TyrannyBotBridge 0.2.0`, `state` reports `MainMenu` then
  `AR_0803_ScarletChorusCamp`; party enumeration, `quests`, `globals`, `maps`,
  `npcs`, `combatants`, `talk`/`conv`, `screenpos`, `walkable`/`walkgrid`,
  `screenshot`, `cheats` all verified live.
- `walkgrid 40` at the camp: 410 walkable cells; `screenpos Sizuka` = (683.0,
  305.8) matching the capture; `combatants` lists party + camp barricades.
- Conversation driver verified on Lantry's hub: `talk Lantry` → `conv status`
  (node 1, text, 0 responses) → `conv continue` → node 2 with 6 responses →
  `conv respond 5` → node 14 → `conv end`.
