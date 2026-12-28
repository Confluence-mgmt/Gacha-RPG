## T-189 The first twelve minutes on screen

**User:** I tap once, win a great fight, choose my first hero, get my free summon and know what comes next

**Lane:** serial

**Read:** This file, spec 5.1 to 5.4 and 9.4 (summon), `shared/Game.Contracts/Progress/IProgressService.cs`, `server/Game.Server/Progress/FirstSession.cs`, the READMEs of `client/Assets/Game/Boot`, `Story`, `SummonScreens`, `Quests` and `Home`, `docs/VISION.md`, R25, R43, R44, R98

**Borrows:** The server has had every step since T-058, and nothing in the app calls it. Story scenes of T-139, the summon of T-080, T-136 and T-138, the fight of T-078, the age question of T-089, growing of T-079. Look first how the best games of the kind lead a new player (R19); no name of another game goes into the repo

**Owns:** `client/Assets/Game/FirstSession/`, `strings/text/first_session.en.json`, `client/Assets/Game/Home/`, `client/Assets/Game/Boot/`

**Stays out of:** `server/`, `sim/`, chances and amounts in `config/`, painted effects (T-179), pictures that cost money

**Blocked by:** none

**Done when:**
1. Every step of 5.1 has its page and follows the server's step. The app is killed at each step and goes on there → `FirstSessionTests.EveryStepResumes`
2. The opening fight: four grown heroes against a giant, about 90 seconds, cannot be lost. It waits for the player's tap once for a skill, once for Arts and once for a Break, says each in one short sentence, and never covers what it speaks of → `OpeningFightTests`
3. One of three heroes is chosen with figure, element and one line of what they do, and a question "for ever?" before it → `StarterTests`
4. The free summon looks and feels like a real one, shows eleven results, says the chances and how many redraws are left; a draw that was seen once is not played again after a restart; keeping asks once → `FreeSummonTests`
5. Stage 1-1 starts with a team that is made by itself; then one level up and one item to wear, each with one glowing place to tap and nothing else to get lost in; then 1-2 and 1-3 → `GuidedTests`
6. Afterwards Home has one glowing button with the server's next step, for every state of `NextInfo` → `NextButtonTests.EveryState`
7. No line to the server, a refused step, a step done on another phone: the page says it in plain words and goes on → `FirstSessionTests.ABadLine`
8. Nothing is sold and no permission is asked in the first session → `FirstSessionTests.NothingIsSold`
9. Each page is judged by a blind judge on the small, tall and tablet picture: 12 of 14 or more, or the points that only bought art can give are named (R25)
10. A walk through all steps on a server with real data, with the time each takes; target 12 minutes → report
11. Each mission on Home says what to do in its own words with its goal, and GO! leads there: the page looks the words up by the mission's id, but the ids of `config/missions.json` are others than those of the stand-in, so today every row reads "A task for you" → `MissionsPageTests.TheShippedMissions` with the shipped file

**Must-hold:** none

**Notes:** The scenes use the words that are there (chapter 1 waits for the person). Whatever the server lacks is written into the report, not built here.
