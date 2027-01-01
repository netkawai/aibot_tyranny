# Main-quest clearing strategy (Tyranny, current save)

Date: 2026-12-31
Goal: from the existing save (Scarlet Chorus Camp, Chapter 1, Easy, party
Sizuka L2 + Barik/Lantry/Verse L3), progress the main quest to Act 3, defeat
all four Archons (Bleden Mark, Tunon, Graven Ashe, The Voices of Nerat), record
those four battles via Steam overlay and upload to Steam Cloud, record the
ending/credits locally, and reach the ending/credits.

Principal: achievements enabled, `CheatsEnabled = False`; no console cheats.

## General principles

1. **Follow the main quest log.** Check `.\bot.ps1 bridge quests` after every
   step; use `globals <filter>` for specific flags.
2. **No console cheats / no `iroll20s`.** Verify `.\bot.ps1 bridge cheats`
   stays `cheatsEnabled=false, achievementsDisabled=false`.
3. **Record every Archon battle via Steam overlay** (video + game audio,
   upload to Steam Cloud; no local recording for battles); keep the win scene
   and party visible. Record only the final ending/credits locally.
4. **Save a new checkpoint after every major quest step/battle**
   (`save_new "<name>"`) and verify.
5. **If the party wipes**, update `PARTY-DEATH-ANALYSIS.md` first.
6. **Explore with passability help** (`PASSABILITY.md`, bridge `walkgrid` /
   `walkable`) instead of clicking blindly on walls/obstacles.

## Route overview (Tyranny acts, Scarlet Chorus path)

Current save: Scarlet Chorus Camp, active *Taking the Outer Valley*
("Travel to Tripnettle Wilderness"). Already completed: *Welcome to Ruin*,
*The Battle of Echocall Crossing* (village burned), *Forge-Bound Iron*,
*Earthshaker Reinforcements*, *The Conqueror's Will*.

### Act 1 — Vendrien's Well (finish)

1. **Taking the Outer Valley** — travel to **Tripnettle Wilderness**; talk to
   **Fake Limp** near the entrance; fight/clear the Vendrien Guard along the
   path (traps; go slow/stealth or clear with the party); confront **Pelox
   Florian** in the rebel camp. Chorus path: **kill or capture him** — do NOT
   let him flee (that is the rebel-path choice). Return to Fake Limp.
2. **Council at Ashe's Tent** (Disfavored Camp) — after the valley quests the
   Archons summon you; choose the **Scarlet Chorus** as the leading force for
   the assault on Vendrien's Well Citadel.
3. **Assault on the Citadel** — **Vendrien's Well Citadel** (defeat the
   Vendrien Guard Sages erecting the force field) → **Citadel Barracks** →
   **Ascension Hall** (defeat **Tarkis Arri** and end the Edict). Watch for
   the Chorus/Disfavored clash; side with the Chorus.
4. **Mountain Spire** — interact with the Spire.
5. **Bastion City / Tunon's Court** — report to Tunon (*The Voice of Kyros*
   completes); receive **A Trial of Archons** and the Chorus quest
   (**The Dissonance of War**).

### Act 2 — The Tiers (Scarlet Chorus)

- **Cacophony** — speak with **The Voices of Nerat**; speak with **Seven Toes**
  and choose **Lethian's Crossing** to get **The Symphony of the Forge**.
- **Ironhaul Trail** — deal with **Raetomonnon** / Bronze Brotherhood to open
  Lethian's Crossing.
- **Lethian's Crossing** — **The Symphony of the Forge** → **Blood and Bronze**
  → **On the Hunt** → **Finding a Madman** (Zdenya, Magebane Helm, Oldwalls,
  Bane).
- **Blade Grave** — **A Broken Chord** → **That Which Remains** → **A Breach
  Between Worlds** → **Making a Stand** (Rust Canyons, Trapper's Junction,
  Effigy, Sentinel Stand, Burning Library).
- **Stone Sea** — **Cairn's Final Song** → **Fangs and Fury** → **In Pursuit
  of Cairn**.
- **A Trial of Archons** — gather evidence against Graven Ashe / The Voices of
  Nerat across the regions; Tunon asks for a status update after two
  territories. Evidence matters for the trial in Act 3.
- Finish Act 2 objectives before the point of no return (**Standing Tall**).

### Act 3 — Final Judgment (boss order for the four fights)

1. **Strike at the Hearth** — speak with the Voices of Nerat at Cacophony,
   then march on **Iron Hearth**: defeat the Disfavored waves (Iron Walkers /
   Earthshakers / Crescent Runners / Oath Bound), then confront **Graven Ashe**
   and **kill him** (loot Peacemaker). **Record this battle via Steam overlay
   (upload to Steam Cloud).**
2. Return to **Cacophony** — the Voices of Nerat will offer a peaceful route
   (sacrifice a companion to swear fealty / seize control). **Refuse and attack
   him directly** — fight and kill **The Voices of Nerat**. **Record this
   battle via Steam overlay (upload to Steam Cloud).** (Do not take the
   sacrifice/peaceful option — it skips the fight.)
3. **Final Judgment** at **Tunon's Court** — the Archon trial (skipped if you
   already killed one), then your own trial. **Bleden Mark attacks you** here
   on non-Anarchy paths (or fight him earlier at Ashweald); kill him.
   **Record this battle via Steam overlay (upload to Steam Cloud).**
4. **Tunon the Adjudicator** — at Tunon's Court you can **attack him right
   away** or after the trial. Do **not** accept his fealty / let him find you
   innocent (that skips the fight and misses the achievement). Fight and kill
   **Tunon**. **Record this battle via Steam overlay (upload to Steam Cloud).**
5. **The Armies in the North** — finish the ending sequence/slides and credits
   to clear the game.

Warnings:
- Do not let an Archon be convicted and executed by Bleden Mark at the trial —
  that skips the fight and does not count for *How the Mighty Have Fallen*.
- Do not accept a peaceful resolution with any of the four.
- Keep `CheatsEnabled = False` and achievements enabled at all times; verify
  with `.\bot.ps1 bridge cheats` after each major step.

## Party / combat doctrine

### Before fights

- Rest/camp to clear injuries and restore per-rest abilities.
- Use consumables: healing/revival potions, buff potions/scrolls, food, etc.
- Position tanks (Barik, Sizuka) in front, casters (Lantry) and Verse behind.
- Pre-buff with available abilities/talents; use the Easy difficulty (current)
  and level the party with legitimate XP. **User rule (2026-12-31): if the
  characters' levels are not enough, gain XP without fighting as long as
  `CheatsEnabled` is False, then level up.** Bridge workflow:
  `.\bot.ps1 bridge 'xp 25000'` (applies `CharacterStats.AddExperience`, levels
  to 21 and grants points), `.\bot.ps1 bridge 'spend_points'` (spends attribute
  points + auto-levels companion talents), `.\bot.ps1 bridge heal_party`, then
  verify `.\bot.ps1 bridge cheats`. Done on 2026-12-31: party L2/L3 → **L21**,
  all attribute points spent, cheats still false.

### During fights

1. Pause immediately and re-pause often; target priority: healers/casters,
   then dangerous melee, then mooks. Focus fire.
2. Use all four party members (select all), not just Sizuka.
3. Keep the camera centered on the party/action so the fight is visible.
4. Use `heal_party` support if needed (allowed bridge helper, does not set
   `CheatsEnabled`); prefer real tactics and consumables.
5. Keep the Steam overlay recording running through the last kill and
   victory/quest-update scene, then upload to Steam Cloud. Record only the
   final ending/credits locally.

## Bridge workflow notes

- `.\bot.ps1 bridge state` — scene, combat, party, positions, health.
- `.\bot.ps1 bridge quests` — active/completed main quests and objectives.
- `.\bot.ps1 bridge globals <filter>` — quest flags.
- `.\bot.ps1 bridge 'npcs <filter>'` — NPCs/scripted interactions and
  conversation files.
- `.\bot.ps1 bridge 'talk <npc>'` then `conv status`, `conv continue`,
  `conv respond <n>` — drive conversations.
- `.\bot.ps1 bridge 'travel <map/scene>'` — level transition; prefer normal
  transitions where practical, save+load if party AI/navmesh breaks.
- `.\bot.ps1 bridge 'walkgrid 40'` — ground-truth walkable screen cells.
- `.\bot.ps1 bridge 'screenshot C:/.../scenes/x.png'` — in-game screenshot.
- `.\bot.ps1 bridge 'save_new "<name>"'` — new checkpoint.
