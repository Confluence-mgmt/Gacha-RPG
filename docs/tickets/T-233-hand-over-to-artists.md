## T-233 Everything an artist, a sound designer and a voice studio need

**User:** I can hand one folder to a person I hire, and what they deliver is in the game the same day

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md`, R110, R112

**Borrows:** What is there; pictures and sounds a person delivers later take the place of ours without a change in code

**Owns:** `docs/handover/`, `tools/handover/`

**Stays out of:** any purchase

**Blocked by:** T-218, T-230

**Done when:**
1. `HandOverListTests.EveryPictureHasALine`: one list, made from the repo itself, of every picture on screen: name, size, safe area, corners that stretch, where it is seen, who makes it (us, or a person)
2. `HandOverListTests.EverySoundHasALine`: the same for sounds: moment, length, loudness, how often it is heard
3. `HandOverListTests.EveryVoiceLineHasALine`: eight lines for each hero (spec, voices), in English as meaning and with the hero's character, for recording in Japanese
4. `DropInTests.AFileTakesThePlace`: a file with the right name and size takes the place of ours without a change in code; a wrong size is named in plain words
5. A style page of our own for the menus: colors, metals, letters, buttons in all states, with our screens, and one test task (Home, the team page, the fight) to compare people by
6. Nothing of the reference game is in the folder

**Must-hold:** 1, 4, 6

**Notes:** R112. Free. The person hires; we write to nobody.
