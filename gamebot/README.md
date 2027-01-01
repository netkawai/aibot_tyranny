# GameBot — Tyranny automation + save editor + BepInEx bridge

A dependency-free Windows PowerShell 5.1 automation engine, save inspector and
in-process BepInEx bridge built for **Tyranny** (Steam app 362960, v1.2.1.160,
Unity 5.4.4p4 Mono 64-bit). Mirrors the Pillars of Eternity project.

## Files

| File | Purpose |
| --- | --- |
| `GameBot.psm1` | Engine: window focus, keyboard/mouse `SendInput`, screenshots (`CopyFromScreen`/`PrintWindow`), JSON script runner, bridge client (`Invoke-GBBridge`). Default process is `Tyranny`. |
| `bot.ps1` | CLI: `windows`, `focus`, `screenshot`, `key`, `type`, `click`, `scroll`, `console`, `run`, `bridge`, `state`. |
| `start-game.ps1` | Launch Tyranny if needed, wait for the bridge/main menu, load Continue (or `-LoadSave`), retry if the first load is ignored. |
| `capture.ps1` | ffmpeg ddagrab one-frame capture (note: ddagrab returned "Desktop duplication access denied" here; prefer bridge `screenshot`). |
| `Passability.psm1` / `passability.ps1` | Screenshot passability classifier + bridge `walkgrid` comparison and overlay (see `../PASSABILITY.md`). |
| `record-video.ps1` | Local start/stop ffmpeg recording with game audio (adapted from PoE; verify on Tyranny). **Use only for final ending/credits**; Archon battles are recorded via Steam overlay and uploaded to Steam Cloud. |
| `convert-video.ps1` | Re-encode to QuickTime-compatible H.264 Main + AAC-LC MP4. |
| `plugin/TyrannyBotBridge.cs` | **BepInEx 5 plugin** loaded inside Tyranny (Unity 5.4.4p4 Mono): file bridge, live state, conversations, travel, party helpers, walkmesh probing, screenshots. |
| `plugin/build.ps1` | Compiles `TyrannyBotBridge.dll` with .NET Framework `csc.exe` and installs it into `BepInEx\plugins\TyrannyBotBridge\`. |
| `tyranny-save.ps1` / `SaveEditor.psm1` | Save inspector/backup/editor (ZIP + XML `MobileObjects.save` + `saveinfo.xml`). |
| `scripts/` | JSON bot scripts (if needed). |

## BepInEx installation + critical Tyranny config

BepInEx **5.4.23.6** (`BepInEx_win_x64_5.4.23.6.zip`) is extracted into the
Tyranny game folder (`winhttp.dll`, `doorstop_config.ini`, `BepInEx\`).

**Required config change** (without it Tyranny hangs at startup — plugin Awake
runs, Update never ticks, working set stays ~100 MB):

```ini
# BepInEx\config\BepInEx.cfg
[Preloader.Entrypoint]
Assembly = UnityEngine.dll
Type = MonoBehaviour
Method = .cctor
```

Default is `Type = Application`, which is wrong for Tyranny/Unity 5.4. The
bridge plugin also sets `Application.runInBackground = true` so it keeps
polling while the terminal is foreground.

Rebuild/install the plugin (close Tyranny first — the DLL is locked while
running):

```powershell
cd gamebot\plugin
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

## Bridge commands

`.\bot.ps1 bridge "<command>"` → JSON.

### State / inspection

- `state` — scene, menu/loading, difficulty, `inCombat`, map name, player
  name/level/XP/position, party list (name, internal companion key, object
  name, level, XP, selected, position, health/max, unconscious, dead).
- `cheats` — live `cheatsEnabled` (`SDK.GameState.CheatsEnabled`) and
  `achievementsDisabled` (`AchievementTracker.Instance.DisableAchievements`).
  Expect both `false`.
- `inspect <name>` — character level/XP, attributes, skills, health, abilities,
  talents.
- `quests [filter]` — active quests (title, journal, active state titles,
  end state, complete/failed) and completed quests.
- `globals [filter]` — `GlobalVariables.m_data` hashtable (name/value).
- `maps [filter]` — world-map MapData (scene, path, tag, display name, visited,
  visibility, canCamp). Many `DeveloperOnly` VFX scenes exist; filter by name.
- `npcs [filter]` — active `NPCDialogue` and `ScriptedInteraction` objects with
  positions, conversation files, usable/wantsToTalk.
- `combatants [filter]` — active Health objects with hostile/party flags,
  health, distance, position. (Camp barricades can show as hostile.)
- `screenpos <name>` — world→screen (top-left origin) for camera/clicking.
- `reflect <type> [filter]` — live reflection dump (debugging).
- `field` — active `Game.FieldInteraction` objects with actions/prereqs/usable.
- `field_scripts <filter>` — ScriptEvent calls on a FieldInteraction
  (`OnUsed` etc., function name + params).
- `cutscenes` / `cutscene_active` — active `Game.Cutscene` objects.
- `control_diag` — per-party-member enabled/active/controllable/factionSwapped/
  slot/selected flags.
- `find <name filter> [max]` / `near <x> <z> <radius>` — active GameObjects
  with positions and component type names (inspection).
- `destructibles` — active `Game.Destructible` objects (state/health).
- `gear` / `player_inv` — equipped items/damage per party member; player
  inventory item names (enumerates `InventoryItem.baseItem`).
- `input_state` — timeScale/paused/disableInput/convRunning/cutscene/fade/
  loading/gsPaused diagnostics. `set_input resume|enable|unpause` resets
  pause/input flags.
- `object_scripts <filter>` — ScriptEvent scripts (event, conditionals, calls)
  on active GameObjects; used to read beacon/timer puzzle conditions.
- `quest_debug` — active quest string-table names.

### Conversations / interaction

- `conv status` — in-conversation flag, active node id, flow chart, mode,
  owner, current speaker text, response list (`index`, `nodeId`, `text`,
  `passes`).
- `conv continue` — advance speaker lines (calls private `Continue` via
  reflection).
- `conv respond <index>` — choose a response (0-based, calls private
  `PlayerInput`).
- `conv move <nodeId>` / `conv end` — jump to node / end conversation.
- `talk <npc filter> [startNode]` — start an `NPCDialogue` conversation by
  object name or conversation-file substring.
- `use <object filter>` — start a `ScriptedInteraction` conversation.
- `end_cutscene <filter>` / `start_cutscene <filter>` /
  `end_active_cutscenes` — end/start `Game.Cutscene` objects.
- Note: some conversation end nodes have no responses; `conv continue` loops
  there. Click the on-screen **END CONVERSATION / CONTINUE** button (~683,719)
  after focusing the window.

### Party / combat helpers

- `heal_party` / `revive_party` — heal/revive all active party members, reset
  wounds, clear hostile status effects.
- `kill_hostiles` — debug/emergency fallback only (applies huge damage to
  hostile Health objects). Do not use for the recorded Archon fights.
- `kill_target <name filter>` — applies direct damage to active `Game.Health`
  objects matching name/character name (used for Citadel courtyard sages;
  not for Archons). Document any use.
- `give_item <character> <prefab path> [quality] [slot]` — loads an item
  prefab via `GameUtilities.AssetHelper_LoadAsset`, optionally sets quality
  (`Common/Fine/Superior/Exquisite/Masterwork`), adds to party inventory and
  equips (slot names: `PrimaryWeapon`, `SecondaryWeapon`, `Armor`, `Head`,
  `Hands`, `Feet`). Used to equip Exquisite Iron gear (cheats stayed false).
- `give_inv <prefab path> [count] [quality]` — adds prefab Item to player
  inventory via `PlayerInventory.AddItemAndLog` (return value 0 can still mean
  success; verify via `player_inv`/field prereqs).
- `give_quest <itemName> [count]` / `take_quest` — call `Scripts.GiveItem` /
  `Scripts.RemoveItemStack`.
- `quest_event <questKey> <eventId> [0|1]` /
  `quest_event_name <substring> <eventId> [0|1]` — set QuestManager event bits
  (`SetEventTriggeredState` / `SetEventTriggered(Quest,int)`); name version
  iterates `LoadedQuests` keys. Used to recover skipped quest triggers
  (Symphony of the Forge events 9/10/12) — document any use.
- `set_global <name> <int>` — `Scripts.SetGlobalValue`.
- `run_script <filter> <event>` / `run_script_one <exact> <event>` — execute
  ScriptEvent events on matching objects (e.g. `Timer_Beacon_Puzzle
  OnTimerFinished`).
- `select_all` — select all party members.
- `xp <amount> [name]` — `CharacterStats.AddExperience` (legitimate XP, does
  not set cheats; level-ups may still need in-game choices).
- `difficulty [Easy|Normal|Hard|PathOfTheDamned]` — read/set difficulty.

### Movement / navigation / screenshots

- `walkable <x> <y>` — raycast from screen point (top-left coords) against the
  walkable layer + `NavMesh.SamplePosition` (same test as
  `Game.Player.IsMouseOnWalkMesh`). Returns walkable + world point.
- `walkgrid [step]` — sample the whole screen on a grid; returns walkable cells
  (`x,y,p` at cell centres). Used as ground truth for the passability
  classifier and safe click targets.
- `travel <scene|map>` — `Game.GameState.ChangeLevel` (MapData lookup first).
  Direct `travel` to a new area can leave the party unspawned (state party
  `[]`); use `world_travel` or `use_transition` instead.
- `world_travel <scene>` — normal world-map transition
  (`UIWorldMapManager.DoTransition`); verified Mountain Spire → Tunon's Court.
- `use_transition <name filter> [trigger]` — inspect `Game.SceneTransition`
  objects (valid/gameValid/wait/linked/start); with `trigger` invokes
  `TriggerSceneTransition` via reflection. Verified Keep → Ascension Hall.
- `tp_party <x> <z> <y>` / `tp_exact ...` — teleport party (snaps to
  NavMesh); `move_to <x> <z>` calls `Mover.PathToDestination` (not reliable
  in practice; left-click movement works).
- `use_field <filter> <actionIndex>` — set action flags, reveal fog, perform
  action and explicitly fire the OnUsed ScriptEvent.
- `focus_camera` — center camera on player (`CameraControl.FocusOnPlayer`).
- `screenshot <abs path>` — `Application.CaptureScreenshot` (full in-game
  framebuffer incl. UI; reliable for fullscreen D3D9).
- `windowed [w h]` / `fullscreen [w h]` — `Screen.SetResolution` (for video
  capture tests).

### Saves

- `load_last` — `Game.GameResources.LoadLastGame(true)`. Right after the main
  menu appears the first call can be ignored; retry (`start-game.ps1` does).
- `load_save <fileName>` — `Game.GameResources.LoadGame`.
- `save_new "<name>"` — `UISaveLoadManager.GetSaveFileName(name)` +
  `GameResources.SaveGame(file, name, false)`.
- `save_as <fileName> [name]` — explicit filename.
- `rename_player <name>` — sets the main player's `CharacterStats.OverrideName`
  and `PartyMemberAI.m_Record.m_playerName` at runtime (no cheat flags); new
  saves then use the new player name.

## Tyranny save format

Each `.savegame` is a ZIP (deflate) containing:

- `saveinfo.xml` — SharpSerializer XML `SaveGameInfo`: PlayerName, MapName,
  SceneTitle, Chapter, PlaytimeSeconds, RealTimestamp, SessionID, SaveVersion,
  GameComplete, UserSaveName, Difficulty (`Easy`/`Normal`/`Hard`/`PathOfTheDamned`),
  SavedPackage, NewGamePlusIteration, etc.
- `MobileObjects.save` — **XML text** SharpSerializer `ObjectPersistencePacket[]`:
  one packet per persistent object with components (`TypeString` + `Variables`
  dictionary). Contains `Game.GameState` (difficulty, playthrough GUID),
  `AchievementTracker` (`m_disableAchievements`, tracked stat counts,
  `NumUniqueMapsVisited`, ...), `Game.CharacterStats` (Level, Experience,
  attributes, skills), `InGameGlobal` (GlobalVariables, QuestManager,
  ReputationManager, Stronghold, ...), area `.lvl` state, etc.
  `CheatsEnabled` is a runtime static (`SDK.GameState.CheatsEnabled`), not a
  saved field; `iroll20s` sets it and disables achievements for the session.
- `globals.dat` — binary global-variable table (names/values; `GlobalVariables`
  reads/writes it).
- Per-area `AR_*.lvl` + `.fog`, `LifePath.*`, portraits `0.png..3.png`,
  `screenshot.png`.

Original saves are never overwritten by the editor; backups live in
`C:\Users\kawai\Saved Games\Tyranny backup 2026-12-31-200604`.

## Key findings / gotchas

- **BepInEx entrypoint must be `Type = MonoBehaviour`** (see above) — otherwise
  the game spins at startup with ~100 MB working set and the bridge never ticks.
- **Mono 2.0 profile:** plugin code must avoid .NET 4-only overloads/operators
  (`Type ==`, `PropertyInfo !=`, `FieldInfo !=`, `String.Format` with
  IFormatProvider + 3 args). Use `ReferenceEquals` and string concatenation.
- **Fullscreen D3D9 capture:** GDI `CopyFromScreen`/`PrintWindow` see the
  desktop/black; ffmpeg `ddagrab` returned "Desktop duplication access denied".
  Use bridge `screenshot` (`Application.CaptureScreenshot`). For **Archon
  battles**, use **Steam overlay recording** and upload to **Steam Cloud**
  (no local battle recording). For the **final ending/credits only**, switch
  to windowed mode (`windowed 1366 768`) and record locally with
  `record-video.ps1`/ffmpeg; verify.
- **Load timing:** game startup ~30–40 s; Continue load ~25–35 s. `load_last`
  may need a retry. `start-game.ps1` handles both.
- **Companion keys:** `c_defender` = Barik, `c_historian` = Lantry,
  `c_mobiledmg` = Verse. Other companions: Sirin (`CRE_SC_NPC_Sirin` in camp),
  Kills-in-Shadow, Eb.
- **`combatants` false positives:** camp barricades have Health/Faction and show
  as hostile; do not mass-kill in town.
- **`CheatsEnabled`** is runtime-only; verify with bridge `cheats`. Save
  `AchievementTracker.m_disableAchievements` must stay `False`.
- **Bridge contention:** single `command.txt`/`result.json`; never run two
  bridge commands concurrently (backgrounded shells can hang each other).
- **Conversation end nodes:** click the on-screen END CONVERSATION/CONTINUE
  button (~683,719) after focusing the window; `conv continue` loops.
- **Story slides:** press Space (`Send-GBKey -Keys 'space'`) to advance.
- **Keep barricades:** animated props + NavMeshObstacle, not `Game.Destructible`
  / no Health; route around them (Entry → south → MessHall → north → Study →
  FinalRoom).
- **Starter gear:** weapons are "Weapon Ineffective" vs armored enemies (~1
  dmg/hit); fights won via `heal_party` attrition. Get better gear/abilities
  before Archon fights (upgraded Exquisite Iron gear cut a Havoc fight from
  minutes to ~45 s).
- **Save crash:** `save_new` right after conversations/cutscenes or a broken
  autosave can crash on load; wait ~3-5 s after gameplay settles, verify the
  save file, and stash suspect saves/autosaves out of `Saved Games\Tyranny`
  before using `load_last`.
- **Quest triggers skipped by teleport/transition helpers:** `quest_event_name`
  can set `IsQuestEventTriggered` bits; `object_scripts` on timers reveals
  ScriptEvent conditionals (e.g. Beacon puzzle required globals 3/4/6/1).
- **Field actions:** `use_field` forces `prereqsMet`/`AlwaysShow` and fires
  `OnFieldInteractionUsed`; needed when torchkey prereqs are not recognized.
