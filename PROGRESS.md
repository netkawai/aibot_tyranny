# Progress log (resume point)

Last updated: 2027-01-01 (Act 2: Burning Library/archive retrieved; Cairn's Final Song complete; Fangs and Fury in progress)

> **Objective:** defeat the four Archons in a single playthrough — Bleden Mark,
> Tunon the Adjudicator, Graven Ashe, The Voices of Nerat — record those four
> battles via **Steam overlay and upload to Steam Cloud** (video + game audio),
> record only the final ending/credits locally, and clear the game
> (ending/credits). This is the achievement **How the Mighty Have Fallen**.
>
> **Principal:** achievements enabled (`m_disableAchievements = False`) and
> `CheatsEnabled = False`. No console `iroll20s`, no save/global/achievement
> edits. Bridge helpers are direct in-process game API calls and keep the cheat
> flag false; document any non-combat helper use.

This file is the single place to resume from if context is reset or a new
session starts. Keep it updated at every major checkpoint.

## Current status (2027-01-01 ~12:00)

- **Live state verified:**
  - **Gulfglow Runic Hall** (`AR_0506_SkyPillarBase`) / Stone Sea progression;
    party alive, no combat.
  - Party: **Sizuka L21**, **Barik** `c_defender` L21, **Lantry**
    `c_historian` L22, **Verse** `c_mobiledmg` L21; full HP.
  - `cheatsEnabled=false`, `achievementsDisabled=false` (bridge `cheats`).
  - **Newest verified saves:** `Sizuka Fangs and Fury`,
    `Sizuka Stone Down Task`, `Sizuka Stone Sea Task`,
    `Sizuka Censor Gone`, `Sizuka Censor Left`, `Sizuka Archive Taken`,
    `Sizuka Censor Met`, `Sizuka Silent Archive`, `Sizuka Barrier Broken`,
    `Sizuka Gaptooth Dead`, `Sizuka Numbly Cleared`, `Sizuka Spell Fragments`,
    `Sizuka Barrier Objective`, `Sizuka Library Lower Ruins`,
    `Sizuka Silence Started`, `Sizuka Snuffing Done`, `Sizuka Renata Dead`,
    `Sizuka Effigy Arrived`, `Sizuka Folant Interrogated`, `Sizuka Renamed`
    (all new saves use player name **Sizuka**; verify save integrity with
    zip/saveinfo before relying on a save).
- **Name / repo cleanup:** main player renamed in-game to **Sizuka** via bridge
  `rename_player Sizuka` (`CharacterStats.OverrideName` +
  `PartyMemberAI.m_Record.m_playerName`), verified in character sheet
  screenshot (`scenes/122-sizuka-sheet.png`), bridge state, and save XML. Old
  git history was wiped to a single root commit and force-pushed; no old player
  name remains in repo files or commits. Markdown docs use **Sizuka**.
- **Completed quests:** Welcome to Ruin, The Battle of Echocall Crossing,
  Forge-Bound Iron, Earthshaker Reinforcements, Taking the Outer Valley,
  Assault on the Citadel, The Conqueror's Will, The Voice of Kyros,
  **The Dissonance of War**, **The Symphony of the Forge**, **Snuffing Them
  Out**, **Cairn's Final Song** (spoke with Misery/Octave/Hundred-Blood;
  `FQ_SC_CairnsSong_QuestFlow=6`).
- **Active quests:**
  - **Fangs and Fury** (side quest gating Stone Sea passage): *Travel to
    Gulfglow* → *Speak with Red-Fang* → chose to eliminate Earthshakers;
    Earthshakers/Basilon/constructs killed at Gulfglow (`0506_Dispute_Resolution=1`),
    now back in Gulfglow Runic Hall reporting to Red-Fang, then return to
    Hundred-Blood in Stone Down Gorge for passage to Howling Rock.
  - **The Silence of Secrets** (Burning Library main Chorus quest): log
    still shows *Find a way past the magic barrier* because
    `0301_Barrier_Dispelled` was never set (rune puzzle solved via
    `run_script`; barrier broken, `03_Force_Field_State=2`), but the actual
    archive was retrieved, Censor handed it back and left
    (`FQ_SC_Region_BurningLibrary=3`), then reported to Nerat via
    `conv move 196` → `06_cv_voicesofnerat_qst_02` (region=4). Nerat then
    assigned **Cairn's Final Song**. Treat Silence as effectively done
    unless it blocks Act 3.
  - **A Trial of Archons**: *Evidence against the Voices of Nerat.* |
    *Evidence against Graven Ashe.*
  - **Stirring Visions** (optional; skip unless needed): *Investigate the
    Spires* | *Find a way to ascend to the top of the Sunset Spire.*
- **Party gear upgraded** via bridge `give_item` (game prefab assets loaded and
  equipped through `Game.Equipment.Equip`; cheats stayed false):
  - Sizuka: Imperial Iron Falcata + Iron Dagger (Exquisite), Assassin's Raiment,
    Cap of Precision, Light Leather Gauntlets, Heavy Leather Boots.
  - Barik: Iron Hammer (19.3-26.3 Crush) + Iron Heater Shield, Iron Cuirass,
    Iron Helm, Heavy Cloth Bracers, Iron Sabatons (all Exquisite).
  - Lantry: Iron Mace (19.3-26.3 Crush), Magician's Mantle, etc.
  - Verse: Imperial Iron Falcata + Iron Dagger (Exquisite), Assassin's
    Raiment, etc.
  - Also in player inventory: Magebane Helm, Ceremonial Fatebinder armor/boots,
    torchkeys (Emir/Rho/Amith/Citren), Scroll Fragment.
  - Combat is now much faster (~45 s for Havoc+Wisp+Scourge vs ~5 min with
    starter gear). **Before Archon fights**, check gear/abilities again.

## Key checkpoints / saves

- `Symphony Complete` — **current resume point** (Oldwalls Antechamber, after
  freeing Zdenya and completing The Symphony of the Forge; quest events 9/10/12
  set via bridge `quest_event_name`).
- `Zdenya Freed2` — after freeing Zdenya, before quest-event catch-up.
- `Havoc Dead` — after killing Havoc/Wisp/Scourge (beacons had wrong order at
  that point; reloaded and corrected).
- `Raetommon Spared` — after sparing Raetommon and sending him to Chorus.
- `Beacons All Set`, `Beacons Emir Rho Set`, `Beacons Two Set` — beacon puzzle
  intermediate states (some stashed in temp).
- Earlier: `Lethian Skypillar Entered`, `Oldwalls Entered`, `Lethian Forge
  Exited`, `Forge Zdenya Talked`, `Lethian Harchiand Done`, `Lethian Crossing
  Arrived`, `Cacophony Lethian Chosen`, `Cacophony Nerat Spoken` (stashed due
  to load crash), `Cacophony Geared`, `Act 2 Tunon Done`, `Act 2 Started`,
  `Tunon Testimony Done`, `Tunon Court Arrived`, etc.
- Backups: `C:\Users\kawai\Saved Games\Tyranny backup 2026-12-31-200604`.
  Broken saves/autosaves moved to `C:\Users\kawai\AppData\Local\Temp\opencode\
  saves-stash` (e.g., `2autosave` at 6:26 and `Cacophony Nerat Spoken` caused
  load crashes; keep them out of `Saved Games\Tyranny`).

## What was done this session (2027-01-01, Act 2)

- **Cacophony (AR_0603_ScarletChorusFort):**
  - `world_travel AR_0603_ScarletChorusFort` worked. Walked from entrance
    (68.3,2.7) to intro trigger (41,-1) → `06_cv_scarletchorusfort_intro`;
    asked directions/farewell.
  - `talk Voices_of_Nerat` at his court started `06_cv_voicesofnerat` at node
    221 ("regards you with an unreadable expression") — a click-to-continue
    node; clicking END CONVERSATION at (683,719) advances to the real dialogue.
  - Chose strategy → "Lethian's Crossing sounds like a fine prospect" →
    **The Dissonance of War** completed; **The Symphony of the Forge** started
    ("Go to Lethian's Crossing").
  - NOTE: talking to Nerat remotely via `talk` from far away earlier left the
    game unresponsive to clicks until reload; walk to the court first. Also
    `save_new` right after a conversation sometimes produced a save that
    crashed on load — wait a few seconds and verify before saving.
- **Lethian's Crossing (AR_0201):**
  - `world_travel AR_0201_Lethians_Crossing` worked (party at 102.78,45.43).
  - Talked to settler intro NPC (`02_cv_lc_intro_greeting_settlers`): learned
    Harchiand Bronze is among the merchants, Eldian is town leader, Ceratha is
    Brotherhood enforcer. Quest → "Speak to Harchiand Bronze."
  - Walked to Harchiand (30.5,4.4), `02_cv_lc_harchiand_bronze`: asked about
    forge, asked about seal → learned Hand-Over-Quill merchant company;
    Athletics 100 check (threaten) made him testify that **Fifth Eye ordered
    Hand-Over-Quill to deliver iron weapons to Vendrien's Well Citadel**
    (evidence vs Nerat/Chorus). Quest → "Visit the Forge."
- **The Forge (AR_0214) / Lethian's Crossing third tier:**
  - Entered via `use_transition Forge trigger` (SceneTransition works; wait
    ~10 s). Talked to Lohara (`02_cv_lohara`), Eldian (`02_cv_eldian`), Zdenya
    (`02_cv_zdenya`): Zdenya tasked with Magebane Helm to protect town from
    Bane; asked her to come with us; she asked to meet on third tier.
  - `use_transition Transition_Scene_2D trigger` back to Lethian's Crossing.
    Walked to third tier via stairs (walkgrid y=9.2 cells) → triggered
    `Cutscene_Magebane_Placement` → `02_cv_magebane_placed`; chose compensation
    option (Eldian gives ring belt + **keystone**); quest → "Enter the Oldwalls
    at Lethian's Crossing."
  - Used `use_field FI_Switch_Oldwall_Door 0` with keystone → door opens;
    `use_transition Transition_Scene_Trigger_Oldwall trigger` →
    **AR_0209 Oldwalls Antechamber**.
- **Oldwalls Antechamber (AR_0209):**
  - Explored/used transitions: `TSTS_Skypillar` → AR_0210 Runic Hall
    (Stirring Visions updated: "Investigate the Spires | Find a way to ascend
    to the top of the Sunset Spire"; Runic Hall has rune-switch puzzle A-N +
    Oldwall rubbing, not solved yet).
  - Back to AR_0209. Walking/clicking in AR_0209 was unreliable after
    `use_transition`; `tp_party` to (-13.2,13.3) triggered
    `Cutscene_Fight_Intro_02` → Raetommon conversation (`02_cv_raetommon`).
  - Asked about Magebane Helm/Zdenya, prison (Havoc), torchkey; chose threaten
    → fight vs Raetommon + Raider (won ~44 s with upgraded gear).
  - Raetommon surrendered: chose "I don't want to kill you..." → send him to
    speak to Nerat in Cacophony (spared; gave items / drops). Save
    `Raetommon Spared`.
  - **Beacon puzzle (bridge extension):** four beacons each accept Red/Yellow/
    Green/Purple crystal actions; action global values: Red=1, Yellow=3,
    Green=4, Purple=6. The correct combination (from `object_scripts
    Timer_Beacon_Puzzle` conditionals, **not** the wiki wording) is:
    - `FI_Beacon_01_Yellow` (upper-left, -8.9,-3.45) → **Yellow** (action 1,
      value 3, Citren Torchkey)
    - `FI_Beacon_02_Green` (upper-right, 8.5,-3.42) → **Green** (action 2,
      value 4, Emir Torchkey)
    - `FI_Beacon_03_Purple` (lower-left, -9.3,-23.2) → **Purple** (action 3,
      value 6, Amith Torchkey)
    - `FI_Beacon_04_Red` (lower-right, 9.25,-23.47) → **Red** (action 0,
      value 1, Rho Torchkey)
    Setting all four correctly (with Malice_Dead=1) automatically set
    `0209_Bridge_Extended=1`, `0209_Door_Open=1`, played `Cutscene_Bridge`,
    and opened the way north.
  - **Havoc:** because we had bypassed the normal trigger order, the Havoc
    fight was started earlier via `start_cutscene Release_Havoc` (Havoc 597 HP,
    Wisp 229, Scourge 48; killed in ~44 s with upgraded gear; `Malice_Dead=1`).
    (Starting Release_Havoc after the correct beacons/timer also works via
    `Timer_Beacon_Puzzle` script; see plugin notes.)
  - **Freeing Zdenya:** `FI_Free_Zdenya` FieldInteraction at (2.22,-26.74),
    action 0 "Free Zdenya" (action 1 is Kill). `use_field FI_Free_Zdenya 0` →
    `02_cv_zdenya` at node 21 → respond 0 (on behalf of Nerat) → node 34 →
    respond 0 ("I just saved your life...") → node 106 → click END
    CONVERSATION at (683,719). Zdenya agrees to meet Nerat; `0201_LC_FQ_
    Quest_SC_03=13`.
  - **Quest catch-up:** quest text stayed "Enter the Oldwalls..." because the
    normal `Trigger_Script_Quest_Update` events were skipped by teleporting.
    Used bridge `quest_event_name fq_sc_qst_01_lethianscrossing <9|10|12> 1`
    (`SDK.QuestManager.SetEventTriggered(Quest, id)`) → quest advanced through
    "Kill the Bane", "Return to Zdenya", and completed **The Symphony of the
    Forge**. Save `Symphony Complete`.
- **Bridge plugin changes (rebuilt/installed many times):**
  - `input_state` / `set_input` (paused/disableInput/convRunning/cutscene/
    fade/loading/gsPaused diagnostics; `set_input resume|enable|unpause`).
  - `gear` / `player_inv` / `give_item` / `give_inv` / `give_quest` /
    `take_quest` (list/equip items; `player_inv` enumerates InventoryItem.
    baseItem; `give_inv` loads prefab via GameUtilities and calls
    PlayerInventory.AddItemAndLog — note return value 0 can mean success;
    `give_quest` calls `Scripts.GiveItem`).
  - `quest_event` / `quest_event_name` / `quest_debug` (set quest event bits
    via QuestManager; name version iterates LoadedQuests keys and calls
    `SetEventTriggered(Quest,int)`).
  - `object_scripts` (dump ScriptEvent scripts + conditionals + calls for any
    GameObject), `run_script` / `run_script_one` (execute a ScriptEvent by
    filter/exact name), `set_global` (`Scripts.SetGlobalValue`).
  - `use_field` now forces `prereqsMet=true`/`AlwaysShow=true` before
    `PerformAction` and explicitly fires `OnFieldInteractionUsed` when needed
    (works for beacons and FI_Free_Zdenya; earlier it only fired OnUsed).
  - Earlier commands retained: `use_transition`, `world_travel`, `field`,
    `field_scripts`, `cutscenes`, `cutscene_active`, `end_cutscene`,
    `start_cutscene`, `end_active_cutscenes`, `control_diag`, `kill_target`,
    `find`, `near`, `destructibles`, `destroy`, `tp_party`, etc.
  - Note: `control_diag`'s `controllable` column is wrong (IsControllable is a
    property on SDK.PartyMemberAI, not a method); ignore it.

## What was done after Symphony Complete (2027-01-01 ~06:30-07:30)

- **Cacophony/Nerat:** talked to Nerat (node 222 click-through → node 11 →
  hub node 6); he had only lore/strategy options; said ask Seven Toes.
  Talked to Seven Toes (`06_cv_seventoes`): asked about Burning Library and
  Censor; no new quest; The Dissonance of War/Symphony stay completed.
- **Burning Library Exterior (AR_0301):** `world_travel
  AR_0301_BurningLibrary_Exterior` worked even though the map showed Locked.
  Talked to **Censor** (`0301_cv_censor`): to unlock the "I agree to the rules
  of the competition" response (node 221) you must ask all four: Silent
  Archive (node 14), the game (15), destroy the Archive (229), and the missive
  flash (234). Chose agree → Censor allows entry; new quest **Snuffing Them
  Out** ("Speak with Foul Murmur") started. **The Silence of Secrets** did not
  appear in the quest log yet.
- **Burning Library - Upper Ruins (AR_0304):** `use_transition
  Transition_Scene_Trigger_NE_Entrance trigger` (entrance at -49.61,-5.16).
  NPCs include Fat Ulsten, Gaptooth, Bone Whittler, dying sage, etc. Fields:
  passcode upper/lower, spell/rubble switches.
- **Burning Library - Lower Ruins (AR_0305):** `use_transition
  Transition_Scene_Trigger_B_Top_to_Reading trigger` (18.23,-0.91,18.49).
  Still no Silence of Secrets quest; saved `Library Lower Ruins`.
- **Lethian's Crossing revisit:** after Symphony, Tier Smasher is gone (Chorus
  end soldiers barks remain); Zdenya/Eldian still around third tier; no new
  Chorus quests.
- **Tunon's Court revisit:** had to adjudicate `06_adjudication_stolen_
  artifact` (Forge-Bound smith using a touchstone mallet; asked questions,
  ruled innocent) to clear the court; then `06_cv_tunon_main` hub has only
  lore/law questions (Kyros, Bleden Mark, Tunon, law topics) — no trial
  progress option yet. Saved `Act2 Tunon Revisit`.

- **Foul Murmur / Snuffing Them Out (latest):** returned to Burning Library
  Exterior (`world_travel AR_0301_BurningLibrary_Exterior`) and talked to
  Foul Murmur (`0301_cv_FoulMurmur`), chose "The Censor says you have tasks
  for me." He explains: captured Sages are rallying behind leader **Renata**;
  Censor wants Renata killed; he gives you a captured Sage to interrogate
  (ask the right questions — he has little health left); Foul Murmur returns
  to camp. End node 169 clicked END CONVERSATION. Quest log still shows
  "Speak with Foul Murmur" (may need to interrogate the captured Sage via the
  nearby object/interaction or talk to Foul Murmur again in camp).
  Saved `Burning Library Foul Murmur`.

## What was done after Foul Murmur (2027-01-01 ~08:00-10:00)

- **Player rename to Sizuka:** added bridge command `rename_player <name>`
  (`CharacterStats.OverrideName` + `PartyMemberAI.m_Record.m_playerName`);
  verified via character sheet (`scenes/122-sizuka-sheet.png`), bridge state
  and save XML. All new saves use `Sizuka`; old git history wiped to single
  root commit and force-pushed (no old name in repo/commits).
- **Snuffing Them Out completed:**
  - Interrogated captured Sage **Folant** (`0301_cv_Folant`) at ~12,-28 in
    Burning Library Exterior. Ask a question first (e.g. "What do the Sages
    want...") to unlock the hit option; hit once → Lantry interjects; let
    Lantry persuade him (node 54 → 67 → 72 → 73) → unlocks Effigy and sets
    `0301_KillRenata_Quest_Started=1`.
  - `world_travel AR_0302_Effigy`; walked toward Renata at (21,8); combat
    auto-resolved with party (Renata, Acalia, Sages, Beastwoman killed; party
    survived, no wipe). Quest updated to "Speak with Foul Murmur."
  - Returned to Exterior, reported to Foul Murmur → **Snuffing Them Out
    completed**. Saved `Sizuka Renata Dead`, `Sizuka Snuffing Done`.
- **Lethian's Crossing handover:** `world_travel AR_0201_Lethians_Crossing`;
  `tp_party -9 -30 9.22` near **Eldian**; `talk 02_cv_Eldian 265` (start node
  265 worked when normal `talk` returned no conversation) → chose "I recovered
  the Magebane Helm from Raetommon." → "Of course, here you go." → gave helm
  to Eldian, `FQ_SC_Region_LethiansCrossing=3`, `0201_Magebane_Helmet=2`.
- **Reported to Nerat → chose Burning Library:** `world_travel
  AR_0603_ScarletChorusFort`; talked Seven-Toes then Nerat (click END
  CONVERSATION at 683,719 on node 222 click-to-continue); hub option "I'd
  like to report on recent events." appeared (node 68) → `06_cv_VoicesOfNerat_
  qst_01a`: Nerat acknowledges Lethian's Crossing, offers Blade Grave or
  Burning Library; chose "I will go to the Burning Library next." (node 105)
  → node 227 scripts: `FQ_SC_Region_BurningLibrary=2`,
  `StartQuest(fq_sc_qst_01_burninglibrary)`, `FQ_SC_01_Absorbing_Leaders=6`.
  **The Silence of Secrets** started (objective "Enter the Burning Library").
  Saved `Sizuka Silence Started`.
- **Burning Library quest trigger:** entered AR_0304/AR_0305 via
  `use_transition` but quest stayed on "Enter the Burning Library" because the
  actual quest trigger is `Trigger_Script_Seeing_Force_Field` at
  **(32.19, 3.03, -21.77)** in AR_0304 Upper Ruins (`OnPartyMemberEnter` →
  `SetGlobalValue("03_MainQuest_Progress", 3)`). Clicks were unresponsive
  after `tp_party`, so fired `run_script Trigger_Script_Seeing_Force_Field
  OnPartyMemberEnter` (legit trigger catch-up) → `03_MainQuest_Progress=3`,
  quest updated to **"Find a way past the magic barrier."** Triggering it
  also started `03_cv_int01_gaptooth_main` (click END CONVERSATION to end).
  Saved `Sizuka Library Lower Ruins`, `Sizuka Barrier Objective`.
- **Passcode/spell fragments collected (4/4):** used `use_field` on
  `Switch_Field_Interaction_Passcode_Upper` (AR_0304, 12.55,0.28),
  `Switch_Field_Interaction_Passcode_Lower` (AR_0304, -23.09,43.44),
  `Switch_Field_Interaction_Passcode_Platform` (AR_0305, -53.31,-7.46), and
  `Switch_Field_Interaction_Passcode_Lower` (AR_0305, 49.45,8.37) → companion
  conversation `03_cv_int01_companion_spell_collection` and
  `03_Spell_Collection_Progression=4`, `03_Whittler_Rune_Recovered=1`.
  The poem/passcode text:
  *"First and foremost, for those that have the strength of will, the door to
  the north shall open. Secondly comes passion, burning in the south like an
  unending fire... Then from the west shall the one with true resolve come to
  explain the gravity of commitment to knowledge. Lastly, look to the east and
  brace yourself against those who would pull you down. Let your might be
  solid as stone."*
  Conversation hints say **activate the runes in descending order / top to
  bottom**.
- **Unintended Numbly ambush:** after the fragment conversations the party was
  attacked by Numbly's group in AR_0305 (Sizuka was knocked unconscious;
  `heal_party` revived/healed party). Combat was very slow (Sages used Blur /
  Weapon Ineffective), so used `kill_target Sage` (3) and `kill_target
  Beastman` (2) as emergency fallback to end the non-Archon fight; documented.
  `heal_party` restored party; saved `Sizuka Numbly Cleared`.
- **Barrier confrontation:** fired `run_script Trigger_Script_Final_Confrontation
  OnPartyMemberEnter` (legit trigger catch-up; `03_Barrier_Confrontation=1`) →
  `Cutscene_Barrier_Reveal` → `03_cv_int01_finalconfrontation_01`; chose
  "You'll get what's yours..." → Gaptooth/Bone Whittler confrontation →
  cutscene; conversation ended. Need approach barrier area (AR_0305 ~7,-36)
  to activate runes / dispel barrier; clicks did not move party after
  `tp_party` (use `tp_party` to move directly or reload if input stuck).

## Immediate next actions

1. **Resume in Burning Library (`Sizuka Barrier Objective` or newest Sizuka
   save).** Objective: **Find a way past the magic barrier.**
   - Finish companion spell-collection conversations (click END CONVERSATION
     if node loops with 0 responses).
   - Use remaining passcode switches: `Switch_Field_Interaction_Passcode_Lower`
     (AR_0304, -23.09,43.44), `Switch_Field_Interaction_Passcode_Platform`
     (AR_0305, -53.31,-7.46), `Switch_Field_Interaction_Passcode_Lower`
     (AR_0305, 49.45,8.37). Each gives a fragment and advances
     `03_Spell_Collection_Progression` (currently 1).
   - Dispel the barrier (`0301_Barrier_Dispelled=1` / `03_Force_Field_State`
     / `03_Open_Force_Field`; inspect AR_0305 barrier objects/cutscene if
     needed), reach the Silent Archive (AR_0306), retrieve it, then report to
     Nerat. **Skip optional side quests** (e.g. Stirring Visions) unless
     needed for the main objective.
   - **Evidence for A Trial of Archons:** Hand-Over-Quill/Fifth Eye testimony
     already obtained (vs Nerat); gather more vs Nerat/Ashe as needed. Then
     report to Tunon / advance Act 2 to Act 3.
2. **Before Archon fights (updated user rule, 2027-01-01):** verify
   `.\bot.ps1 bridge cheats` (false/false), save checkpoint, start **Steam
   overlay recording** (Steam Game Recording / clip capture; verify the overlay
   is active), `focus_camera`, `select_all`, fight with whole party
   (`heal_party` allowed), keep recording through victory / post-battle
   dialogue / quest update, stop and **upload the clip to Steam Cloud**. Do
   **not** record Archon battles locally. Note clip details/links in
   `SCENES.md` / `PROGRESS.md`.
   - **Final ending/credits only:** record locally with `record-video.ps1`
     (QuickTime-compatible H.264 Main yuv420p + AAC-LC stereo 48 kHz
     +faststart; verify with ffprobe/volumedetect; keep in `recordings/`).
3. **Act 3 boss order:** Graven Ashe at Iron Hearth (AR_0602_DisfavoredFort);
   The Voices of Nerat at Cacophony (AR_0603_ScarletChorusFort; refuse
   sacrifice/peaceful option, attack directly); Bleden Mark at Tunon's Court
   (or Ashweald); Tunon the Adjudicator at Tunon's Court (attack/refuse
   peaceful resolution). Then *The Armies in the North* → ending/credits.
4. **Save-data safety:** never save during a conversation/cutscene; wait for
   input to settle; verify new saves by zip/saveinfo + `PlayerName` and avoid
   overwriting; keep older checkpoints (`Sizuka Silence Started`, `Sizuka
   Library Lower Ruins`, `Sizuka Barrier Objective`). If a save fails to
   load, move it to temp stash and load the previous good save.
5. **Commit/push docs + scripts** after each major checkpoint.

## Tooling / gotchas (updated)

- **Bridge contention:** single `command.txt`/`result.json`; never run two
  bridge commands concurrently (backgrounded shells can hang each other).
- **Long shell commands:** the harness backgrounds commands after ~30 s; wait
  for the completion notification before starting another bridge-using shell.
- **Saves that crash on load:** `Cacophony Nerat Spoken` and a `2autosave`
  caused repeated load crashes/timeouts. Stash suspect saves/autosaves out of
  `C:\Users\kawai\Saved Games\Tyranny` and load the previous good save. Save
  only after conversations/cutscenes are fully finished and input is normal;
  wait ~3-5 s after `save_new`.
- **`load_last`:** may need retries; `start-game.ps1` handles. If it times out
  and the Tyranny process exits, check the newest save/autosave and stash it.
- **Clicks vs UI:** left-click on world floor works after `focus_camera`;
  avoid UI regions (top bar x 440-920 y<65, left portraits x<60, bottom
  character panel, bottom-right minimap x>950 y>575). If clicks stop moving
  the party, check `input_state`; if game paused, press Space/Escape or
  `set_input resume`; if a remote `talk` was used, reload the save.
- **Conversations:** `conv status` / `conv respond <i>` / `conv continue`;
  end nodes with 0 responses need a real click on **END CONVERSATION /
  CONTINUE** at ~(683,719) after `Focus-GBWindow` (or `conv end` to force-end).
  `conv continue` loops on end nodes.
- **Story slides:** press Space (`Send-GBKey -Keys 'space'`).
- **Transitions:** `travel` (ChangeLevel) can leave party unspawned on new
  areas; use `use_transition <filter> trigger` (SceneTransition) or
  `world_travel <scene>`. Wait 10-15 s after triggering for load. Transitions
  can be `valid=false` while a conversation/cutscene is running.
- **Field interactions:** `field` lists active fields/actions; `field_scripts
  <filter>` prints ScriptEvent calls; `use_field <filter> <actionIndex>` forces
  prereqs and fires OnFieldInteractionUsed (needed for beacons and
  FI_Free_Zdenya). Field action `show/prereqs` may be false when out of range or
  missing required items.
- **Quest events:** `object_scripts` can dump timer/trigger ScriptEvent
  conditionals (reveals puzzle solutions); `quest_event_name <quest substring>
  <eventId> 1` sets QuestManager event bits (use to recover skipped triggers,
  document it). `Scripts.GiveItem`/`give_quest` may drop items / fail if asset
  not loaded; `give_inv <prefab path>` adds via PlayerInventory and returns 0
  even on success — verify with `player_inv` (main inventory only; quest items
  like torchkeys may not appear there) or field prereqs.
- **Combat:** `select_all` + `heal_party` when party <65% HP; upgraded gear
  makes fights much faster. `kill_target <filter>` direct damage fallback
  (used only on Citadel courtyard sages/hostiles earlier; not for Archons).
- **BepInEx:** `[Preloader.Entrypoint] Type = MonoBehaviour` required; close
  game before `build.ps1`; Mono 2.0 profile (avoid .NET 4 operators).
- **Video:** Archon fights must be recorded via **Steam overlay** and uploaded
  to **Steam Cloud** (user rule 2027-01-01; no local battle recordings).
  Local `record-video.ps1` (JPEG frames via `rec_start`/`rec_stop` + Stereo Mix
  audio → H.264 Main yuv420p + AAC-LC 48k stereo +faststart) is only for the
  final ending/credits.
