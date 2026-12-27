## T-139 Story scenes that can be skipped

**User:** Sees two heroes speak in a few short lines before a fight, and skips it with one tap if they like

**Lane:** parallel

**Read:** This file, ruling R78 and R80, `docs/CAMPAIGN.md` parts 1, 6 and 7, `client/Assets/Game/Quests/README.md`, `client/Assets/Game/Menu/README.md`

**Borrows:** The usual scene of the kind: two large figures, one name, one line, tap for the next; `MenuPage.Stands` and `Covered` of T-101

**Owns:** `client/Assets/Game/Story/` `config/story.json` `config/schemas/story.schema.json` `strings/text/story.en.json` and a few lines in `client/Assets/Game/Quests/` that open a scene

**Stays out of:** `sim/`, `server/`, `strings/names.en.json`

**Blocked by:** T-138

**Done when:**
1. A scene is data: stage, before or after the fight, speakers and lines from the strings file. A new scene needs no code → `SceneTests.FromData`
2. One tap shows the next line, Skip ends the scene, one setting skips all. Auto-advance never stops for a scene → `SceneTests.Skips`
3. The limits of part 7 hold for every scene in the files: at most 10 lines, 12 words a line, two scenes for each group of stages, 60 lines a chapter → `SceneTests.ShortEnough`
4. A scene is shown once by itself; it can be read again from the page of its stage → `SceneTests.Once`
5. A scene never costs a player anything: energy, a paid fight or a reward are the same with, without and in the middle of it, also when the app closes → `SceneTests.CostsNothing`
6. The scene before stage 1-4 of `docs/CAMPAIGN.md` is in, with the portraits there are; pictures of it on three phones → `client/Assets/Game/Story/README.md`

**Must-hold:** 2, 5

**Notes:** A missing portrait shows the element sign and the name, never an empty place. No voice yet.
