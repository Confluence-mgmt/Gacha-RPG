## T-196 The giants of Water and Dark, and their higher levels

**User:** There is a giant to beat for each of my heroes, and a harder one after it

**Lane:** serial

**Read:** This file, spec 12 (3 bosses, Advanced, Pro, Awoken), `config/README.md` line 293, T-019, T-058 ("Is a stage out", "Each new stage is measured"), T-141, R54

**Borrows:** The Fire Giant and his stage, the balance tool

**Owns:** `config/enemies.json`, `config/bosses.json`, `config/skills.json`, `config/stages.json`, `config/raids.json`, `config/drops.json` and the tests of these files

**Stays out of:** pictures: they fight as plain shapes until their art is allowed

**Blocked by:** T-134, T-141, T-145, T-284

**Done when:**
1. Water and Dark at Advanced, and all three at Pro and Awoken as far as launch goes (R79), each measured with the balance tool: win rate, time, work for each tick → `GiantTests.EachIsMeasured`
2. Every fragment a hero needs has a source → `ConfigFilesTests.EveryFragmentHasASource`
3. Each giant asks for another answer: one own thing that a player learns to beat → report with the fights

**Must-hold:** none

**Notes:** Found on 28 December 2026 by comparing the spec with the app: nothing covered it. 
