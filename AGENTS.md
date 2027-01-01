# AGENTS.md — Tyranny gamebot & save notes

Project-specific instructions for AI coding agents working in this repository.

## What this repo is

Windows PowerShell 5.1 automation, save inspection/editing and a BepInEx
in-process bridge for **Tyranny** (Steam app 362960, v1.2.1.160, Unity 5.4.4p4
Mono 64-bit). It mirrors the Pillars of Eternity project
(`C:\Users\kawai\repos\aibot_pillars_of_eternity`): gamebot engine, save
editor, BepInEx bridge plugin, video recording, and progress/scene docs.

Start by reading:

- `README.md` — current save state, party, next steps.
- `PROGRESS.md` — resume point; keep it updated at every major checkpoint.
- `gamebot/README.md` — engine, save editor, BepInEx bridge API and gotchas.
- `ACHIEVEMENT-HOW-THE-MIGHTY-HAVE-FALLEN.md` — the objective and the four Archons.
- `MAIN-QUEST-CLEAR-STRATEGY.md` — route and combat doctrine.
- `SCENES.md` — recorded scenes and verification history.
- `PASSABILITY.md` — screenshot passability patterns and exploration rules.

## Objective (user request, 2026-12-31)

Defeat the four Archons in a **single playthrough** and **record those four
battles via Steam overlay** (video + game audio, uploaded to Steam Cloud),
then clear the game (ending/credits; record only the ending/credits locally):

1. **Bleden Mark (Archon of Shadows)** — Ashweald meeting or Tunon's Court.
2. **Tunon the Adjudicator (Archon of Justice)** — Final Judgment at Tunon's Court.
3. **Graven Ashe (Archon of War)** — Iron Hearth.
4. **The Voices of Nerat (Archon of Secrets)** — Cacophony.

This is the Steam achievement **How the Mighty Have Fallen** ("Defeat each of
the Archons in a single playthrough"). Sirin and Cairn do not count. Killing
an Archon peacefully / convicting them does **not** count — each of the four
must be fought and defeated.

## Principal rule: Achievement is True, Cheat remains False

- Keep **achievements enabled** (`AchievementTracker.m_disableAchievements =
  False` in saves; live `AchievementTracker.Instance.DisableAchievements` false).
- Keep **`CheatsEnabled = False`** (`SDK.GameState.CheatsEnabled`). Never run
  the console command `iroll20s` and never use console cheats (`Game.CommandLine`).
- Do **not** edit saves/globals/achievement counters to skip quests or unlock
  the achievement. Only legitimate gameplay (plus the bridge helpers below)
  may progress the game.
- **Allowed bridge helpers** (same precedent as Pillars of Eternity, user rule
  2026-12-31): direct in-process game API calls such as `heal_party`,
  `revive_party`, `world_travel`, `travel`, `talk`, `conv` (conversation
  driver), `xp` (legitimate XP application via
  `CharacterStats.AddExperience`), `levelup` / `spend_points`, `focus_camera`,
  `walkgrid`. They do not set `CheatsEnabled`. `kill_hostiles` exists only as a
  debug / emergency fallback and must not be used for the four recorded Archon
  fights or to skip content silently; document any use.
- **Level / XP rule (user request, 2026-12-31):** "If characters levels are not
  enough, gain exps without fighting as long as cheat is False, then level up."
  Use the bridge `xp <amount>` command (calls `CharacterStats.AddExperience`,
  which levels the party and grants attribute/talent points) and `spend_points`
  (spends attribute points and auto-levels talents via the game's own APIs).
  Verified: `xp 25000` took the party from L2/L3 to **L21** (25,000 XP
  threshold), `spend_points` spent all attribute points and companion talents,
  and `cheats` stayed `cheatsEnabled=false, achievementsDisabled=false`.
  Keep using this whenever the party is under-levelled for a fight.
- Verify with `.\bot.ps1 bridge cheats` (expect
  `cheatsEnabled: false, achievementsDisabled: false`) and inspect saves.

## BepInEx / bridge critical gotcha (Tyranny + Unity 5.4)

BepInEx 5.4.23.6 must be configured for Tyranny or the game **hangs at
startup** (plugin Awake runs, Update never ticks, working set stays ~100 MB):

```
[BepInEx\config\BepInEx.cfg]
[Preloader.Entrypoint]
Assembly = UnityEngine.dll
Type = MonoBehaviour
Method = .cctor
```

`Type = Application` (the default) is wrong for Tyranny. Keep `Type =
MonoBehaviour`. The bridge plugin also sets `Application.runInBackground =
true` so commands work while the terminal is foreground.

Also note: Tyranny is fullscreen D3D9; GDI `CopyFromScreen` and `PrintWindow`
show the desktop/black instead of the game. Use the bridge `screenshot <abs
path>` (`Application.CaptureScreenshot`) for stills. For **Archon battles**,
record via **Steam overlay** and upload to **Steam Cloud** (do not record them
locally). For the **final ending/credits only**, use the local recorder in
`gamebot/record-video.ps1` (switch to windowed mode if needed; see
`gamebot/README.md`).

## Verify before changing anything

```powershell
cd gamebot
.\bot.ps1 bridge state
.\bot.ps1 bridge cheats
.\bot.ps1 bridge quests
.\bot.ps1 bridge globals <filter>
.\tyranny-save.ps1 list
```

Expected: live `cheatsEnabled=false, achievementsDisabled=false`; current save
Sizuka L2/L3 at `AR_0803_ScarletChorusCamp` (Easy).

## Video recording requirement (updated user request, 2027-01-01)

- **Each of the four Archon battles must be recorded with video + game audio
  via the Steam overlay** (Steam Game Recording / clip capture) and **uploaded
  to Steam Cloud**. Do **not** record Archon battles locally.
- Start the Steam overlay recording before the fight actually begins; verify
  the overlay/recording is active; keep recording through the victory /
  post-battle dialogue / quest update; then upload/save the clip to Steam Cloud.
- **The last part / winning moment is more important than the beginning.**
  Never keep a clip that lacks the win scene or where characters are not
  visible.
- **All party members must be visible** during fights: center the camera on the
  party/action before and during the fight. Double-click a party portrait or
  use the bridge to focus.
- Use **all active party members** in battle (select all), not just the player.
- Delete clips where the party died, the fight was skipped, or characters were
  not visible.
- **Local recording is only for the final ending and credits:** use
  `gamebot/record-video.ps1` (QuickTime-compatible H.264 Main yuv420p +
  AAC-LC stereo 48 kHz +faststart); verify with ffprobe/volumedetect and keep
  in `recordings/`. Note clips/links in `SCENES.md` / `PROGRESS.md`.
- If Steam overlay/Steam Cloud recording cannot be used, report the blocker
  before an Archon fight rather than falling back to local recording.

## Party-death analysis rule (same as PoE)

Whenever the party dies/wipes in a battle, create/update
`PARTY-DEATH-ANALYSIS.md` with: what happened/enemies, why the party lost, and
the cheat-free next strategy (tactics, buffs, potions, positioning, target
priority, etc.).

## Main-quest / exploration rules

- **Only progress real main quests**; keep the route in
  `MAIN-QUEST-CLEAR-STRATEGY.md` and `ACHIEVEMENT-HOW-THE-MIGHTY-HAVE-FALLEN.md`.
- **Passability / exploration (user request 2026-12-31):** PoE dungeon
  exploring was slow because clicks landed on walls/obstacles. Before moving,
  use the screenshot passability patterns (`PASSABILITY.md`) and the bridge
  `walkgrid` / `walkable` ground-truth check to choose walkable click points.
  Do not guess navigation blindly; prefer the in-game map (`M`) and normal
  travel.
- **Camera:** keep the party/action on screen before unpausing or looping a
  fight; the user watches the game.
- **No blind teleporting into encounter triggers** where it can break
  AI/navmesh/triggers; use normal walking/transitions when practical, and
  `save_new` + `load_save` to repair off-mesh state. `travel` is a convenience
  for world-map/dungeon transitions when safe.
- **Save a new checkpoint after every major step/battle** (`save_new "<name>"`)
  and verify via bridge/save inspector.
- **Rest/camp** to clear injuries and restore per-rest abilities before major
  fights. Shop/craft consumables where available.

## Context-reset progress rule (same as PoE)

When context is nearly full (~95%) or at every major checkpoint, write current
progress, save filenames, quest/global state, open blockers, tooling gotchas
and next actions into `PROGRESS.md`, commit/push it, then start a fresh session
and continue from `PROGRESS.md` until the ending is reached.

## Safety rules

- Never modify or delete the original saves; the save editor always writes a
  new `.savegame`. Backups live in `C:\Users\kawai\Saved Games\Tyranny backup *`.
- Keep `CheatsEnabled = False` and achievements enabled.
- BepInEx plugin source: `gamebot/plugin/TyrannyBotBridge.cs`; rebuild/install:
  `powershell -ExecutionPolicy Bypass -File .\gamebot\plugin\build.ps1`.
  The game must be closed when copying the DLL (file is locked while running).
- `scenes/`, `recordings/`, `gamebot/shots/` and `gamebot/passability/out/`
  are gitignored scratch captures.

## Useful commands

```powershell
cd gamebot
powershell -ExecutionPolicy Bypass -File .\start-game.ps1   # launch + Continue
.\bot.ps1 bridge state
.\bot.ps1 bridge cheats
.\bot.ps1 bridge quests
.\bot.ps1 bridge 'globals <filter>'
.\bot.ps1 bridge 'npcs <filter>'
.\bot.ps1 bridge 'talk <npc>'
.\bot.ps1 bridge 'conv status'
.\bot.ps1 bridge 'conv continue'
.\bot.ps1 bridge 'conv respond <0-based index>'
.\bot.ps1 bridge 'walkgrid 40'
.\bot.ps1 bridge 'screenshot C:/Users/kawai/.../scenes/shot.png'
```

## Style / workflow

- PowerShell 5.1 compatible; no Python/Node/Java dependencies.
- Keep changes consistent with existing scripts and docs; update `README.md`,
  `SCENES.md`, `PROGRESS.md` when game progress or state changes.
- Do not claim a battle/quest/level change without verifying via bridge
  `state`/`quests`/`cheats` and/or the save inspector.
