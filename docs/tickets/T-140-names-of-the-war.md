## T-140 The first three worlds get their names and lines

**User:** Reads the names of the war from the first stage on: the Burning Gate, the Drowned Crusade, the Walking Wood

**Lane:** serial

**Read:** This file, rulings R74, R76, R78 and R80, `docs/CAMPAIGN.md` parts 1, 4, 6 and 7, `docs/tickets/first-ten.md`

**Borrows:** The tables of part 4, word for word

**Owns:** `strings/names.en.json` `strings/text/quests.en.json` `strings/text/story.en.json` `config/story.json`

**Stays out of:** Ids, levels, waves, goals, rewards and numbers in `config/`; `strings/text/summon.en.json`

**Blocked by:** T-139

**Done when:**
1. Stages, enemies, bosses, items and events carry the names of part 4; every stage has its line → `StringsTests.TheWar`
2. No name a player reads says bell, chime, clapper or choir of the old theme → `StringsTests.NoBells`
3. Dorrin Holt and Rusk Aldergrave everywhere, the old two names nowhere → `StringsTests.TheTen`
4. The game is called Fragments of Infinity on its start page and in the settings of the app → `StringsTests.TheName`
5. Scenes of chapters 1 to 3 are written within the limits: hard, short, no jokes, no speeches. A reader who knows nothing tells the story back in two sentences → report
6. Every new proper name was searched for on the web first; whatever is taken by a known game or book is changed → report

**Must-hold:** 2, 4

**Notes:** The texts are read by a fresh judge for clichés before the review. Names of items that say what they do stay plain. From T-139: speakers without a unit in `config/units.json` bring their name from `strings/text/story.en.json` until T-134 has them; the entry on the Options page that skips all scenes is still open. From the review of T-139, one line in the test `OneTapTooManyDoesNothing`: the breath after a scene has no Close button. Granted on 27 December: `shared/Game.Strings.Tests/StringsTests.cs`, `strings/names/events.en.json`, `strings/names/units.en.json`, the product name in `client/ProjectSettings/ProjectSettings.asset`, old names as text in tests and readmes, line 20 of `MapPage.cs` (signs of the elements), `SceneTests`. From the review of PR 173, two assertions: `TheMapGrowsAndMoves` holds the pictures of chapters 1 to 3 and the place of the emblem on its island; the skip test of the reveal ends with a three-star card and stays silent. Granted too: `FightWords.cs`, `BossPanel.cs` in BattleOverlay and their test, for the short name over a head.
