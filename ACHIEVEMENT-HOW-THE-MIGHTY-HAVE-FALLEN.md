# Achievement: How the Mighty Have Fallen

**Requirement:** "Defeat each of the Archons in a single playthrough of the
game."

The four Archons that count:

| Archon | Title | Location / confrontation |
| --- | --- | --- |
| **Graven Ashe** | Archon of War | **Iron Hearth** (Disfavored seat). You always confront him in Act 3; choose to attack him. Can be attacked even if allied with the Disfavored (breaks that alliance). |
| **The Voices of Nerat** | Archon of Secrets | **Cacophony** (Scarlet Chorus seat). You always confront him in Act 3; choose to attack him. Can be attacked even if allied with the Scarlet Chorus (the Chorus does not mind). |
| **Bleden Mark** | Archon of Shadows | **Tunon's Court** in Act 3 (he attacks you on non-Anarchy paths) or the **Ashweald** meeting if arranged earlier. On the Anarchy path he can be fought too. |
| **Tunon the Adjudicator** | Archon of Justice | **Final Judgment** at Tunon's Court in Act 3. He summons you for trial; you can attack him right away or after the trial. |

Sirin and Cairn do **not** count.

## Rules / pitfalls

- **Must be a fight.** Convicting an Archon at the trial and having Bleden Mark
  execute them does **not** count — fight and kill each one yourself.
- **Single playthrough.** All four kills must happen in the same playthrough
  (same save lineage). The achievement tracker is stored in the save
  (`AchievementTracker` packet in `MobileObjects.save`).
- **Any path works.** Easiest is the Rebel path, but the existing save has
  already burned Echocall Crossing (rebel-friendly outcome missed), so we
  continue on the **Scarlet Chorus** path. The guide notes for every path:
  - Tunon: always summoned; attack him (before or after the trial).
  - Graven Ashe: always confronted at Iron Hearth; choose attack.
  - Voices of Nerat: always confronted at Cacophony; choose attack.
  - Bleden Mark: attacks you in Tunon's Court on non-Anarchy paths regardless
    of approval (or fight him at Ashweald earlier).
- **Related achievements (not the goal, but note the conflict):**
  - *Final Judgment* requires gaining Tunon's fealty instead of killing him —
    mutually exclusive with this objective.
  - *From the Shadows* requires Bleden Mark's loyalty turning on Tunon —
    mutually exclusive with killing him.
  So do not try to earn those in this playthrough.
- **Ending:** after all four are dead and the Act 3 questline is complete,
  finish *The Armies in the North* / the ending slides and credits to "clear
  the game".

## Recording requirement (updated user request, 2027-01-01)

Record each of the four Archon battles with **video + game audio via the
Steam overlay** (Steam Game Recording / clip capture), with the party visible,
through the victory / quest-update scene, and **upload the clips to Steam
Cloud**. Do **not** record the Archon battles locally. See `AGENTS.md`.

- Bleden Mark — Steam overlay clip uploaded to Steam Cloud
- Tunon the Adjudicator — Steam overlay clip uploaded to Steam Cloud
- Graven Ashe — Steam overlay clip uploaded to Steam Cloud
- The Voices of Nerat — Steam overlay clip uploaded to Steam Cloud

**Local recording is only for the final ending and credits** — use
`gamebot/record-video.ps1` and keep e.g.
`recordings/ending-credits-quicktime.mp4` (H.264 Main yuv420p + AAC-LC stereo
48 kHz +faststart; verify with ffprobe/volumedetect).

## Progress tracker

| Archon | Location | Defeated? | Recorded? | Notes |
| --- | --- | --- | --- | --- |
| Bleden Mark | Ashweald / Tunon's Court | No | No | |
| Tunon the Adjudicator | Tunon's Court | No | No | |
| Graven Ashe | Iron Hearth | No | No | |
| The Voices of Nerat | Cacophony | No | No | |

## Sources

- RPG Site achievement guide; Steam Community 100% Achievements Guide;
  Tyranny Wiki (The Final Hunt, Against All Odds, Final Judgment, A Trial of
  Archons); Tyranny Fandom.
