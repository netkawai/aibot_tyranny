# Tyranny — save data, gamebot & progress notes

Status (2026-12-31): **IN PROGRESS — tooling ready, playthrough started.**

Goal: defeat the four Archons in a single playthrough —
**Bleden Mark (Archon of Shadows)**, **Tunon the Adjudicator (Archon of Justice)**,
**Graven Ashe (Archon of War)** and **The Voices of Nerat (Archon of Secrets)** —
record those four battles with game audio, and clear the game (ending/credits).
This is the Steam achievement **How the Mighty Have Fallen**.

Principal rule (same as the Pillars of Eternity project):
**achievements enabled (`m_disableAchievements = False`) and cheats off
(`CheatsEnabled = False`)** — no console `iroll20s`, no save/global/achievement
edits. Bridge helpers call the game's own APIs directly (like PoE's
`heal_party` / `travel` / `start_conversation`), which does not flip the cheat
flag.

## Documents

- [`PROGRESS.md`](PROGRESS.md) — resume point / current status / next actions.
- [`AGENTS.md`](AGENTS.md) — project rules (achievement, recording, camera,
  whole party, death analysis, passability, BepInEx config gotcha).
- [`SCENES.md`](SCENES.md) — recorded game scenes and verification history.
- [`gamebot/README.md`](gamebot/README.md) — automation engine, save editor,
  BepInEx bridge API and Tyranny-specific gotchas.
- [`ACHIEVEMENT-HOW-THE-MIGHTY-HAVE-FALLEN.md`](ACHIEVEMENT-HOW-THE-MIGHTY-HAVE-FALLEN.md)
  — achievement details, the four Archons and how each fight is reached.
- [`MAIN-QUEST-CLEAR-STRATEGY.md`](MAIN-QUEST-CLEAR-STRATEGY.md) — route and
  combat/consumable doctrine.
- [`PARTY-DEATH-ANALYSIS.md`](PARTY-DEATH-ANALYSIS.md) — wipe analysis rule.
- [`PASSABILITY.md`](PASSABILITY.md) — screenshot passability patterns learned
  from Pillars of Eternity and applied to Tyranny exploration.

## Where progress is saved

Windows (Steam):
```
%USERPROFILE%\Saved Games\Tyranny
```
On this machine: `C:\Users\kawai\Saved Games\Tyranny`
Backup taken before any edits:
`C:\Users\kawai\Saved Games\Tyranny backup 2026-12-31-200604`

Game install:
`C:\Users\kawai\AppData\Local\Programs\Steam\steamapps\common\Tyranny`
(Steam app 362960, v1.2.1.160, Unity 5.4.4p4 Mono 64-bit, with DLC bundles).

## Current save state

| Save | Scene | Ch. | Difficulty | Party | Notes |
| --- | --- | --- | --- | --- | --- |
| `Sizuka 3fe9c639975a4b53ac9399cad0e1035b .savegame` (**newest**, 2019-04-19) | Scarlet Chorus Camp | 1 | Easy | Sizuka L2, Barik L3, Lantry L3, Verse L3 | **current working save**; active quest *Taking the Outer Valley* ("Travel to Tripnettle Wilderness"); completed Welcome to Ruin, The Battle of Echocall Crossing, Forge-Bound Iron, Earthshaker Reinforcements, The Conqueror's Will |
| `Sizuka 2e0b6f9311554e219543ed6f7cb03edf .savegame` (2018-09-21) | Scarlet Chorus Camp | 1 | Easy | same lineage | older manual save |
| `Sizuka 17502ef883c94a659df3f54eb0f45e07 .savegame` (2018-01-16) | Scarlet Chorus Camp | 1 | Easy | same lineage | oldest manual save |
| `Sizuka 9a707a2e7a3246b3aebc786a4c3d5831 0/1/2autosave.savegame` (2018-01-15) | Rebel Ambush / Chorus Camp / Disfavored Camp | 1 | Easy | same lineage | old autosaves |

- Player **Sizuka**, Easy difficulty, party of 4: Sizuka (Fatebinder), Barik
  (`c_defender`), Lantry (`c_historian`), Verse (`c_mobiledmg`). Sirin is present
  in the camp (`CRE_SC_NPC_Sirin`) but not yet in the active party.
- Achievements enabled (`m_disableAchievements = False`), `CheatsEnabled = False`
  (verified live via bridge `cheats`).
- Save format: ZIP with `saveinfo.xml`, `MobileObjects.save` (**XML text**,
  SharpSerializer), `globals.dat` (binary global-variable table), per-area
  `.lvl`/`.fog`, portraits and `screenshot.png`.

## Next steps

1. Keep the game running with the bridge; use `gamebot\start-game.ps1` to
   launch + Continue after a restart.
2. Continue the main quest chain from *Taking the Outer Valley* to Act 3,
   keeping all four Archon fights reachable (see
   `ACHIEVEMENT-HOW-THE-MIGHTY-HAVE-FALLEN.md`).
3. Before each Archon fight: save a checkpoint, start **Steam overlay
   recording** (video + game audio; verify overlay active), center the camera,
   fight with the whole party, keep recording through the victory scene, then
   upload the clip to **Steam Cloud**. Do not record Archon battles locally.
4. Record only the final ending/credits locally with `record-video.ps1`
   (QuickTime-compatible MP4; verify), reach the ending/credits, and verify
   *How the Mighty Have Fallen*.
