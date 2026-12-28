## T-190 Again and next, by themselves

**User:** I set my team once and it plays the stage again, or the next one, until I stop it

**Lane:** parallel

**Read:** This file, spec 5.4 and 6.9 (auto-advance), the READMEs of `client/Assets/Game/Results`, `Quests` and `Resume`, R25, R43

**Borrows:** The Auto tick and Again of T-078, the fight that goes on after a closed app (T-092)

**Owns:** `client/Assets/Game/Results/`, `client/Assets/Game/Quests/`, `strings/text/results.en.json`, `strings/text/quests.en.json`

**Stays out of:** `server/`, `client/Assets/Game/BattleOverlay/`, `client/Assets/Game/Home/` (T-189)

**Blocked by:** none

**Done when:**
1. Before a fight and on the result: repeat this stage, or go on to the next one; with how often, and what energy it costs → `ByItselfTests.TheChoice`
2. It stops by itself on a loss, without energy, with a full box, at a rank up, at a new unlock, at the end of the chapter, without a line, and says why in one sentence → `ByItselfTests.EveryStop`
3. One tap stops it, at any moment; the running fight ends as usual → `ByItselfTests.OneTapStops`
4. Between two fights a short result with what came in, and at the end one sum of everything → `ByItselfTests.TheSum`
5. No fight is started twice and no energy paid twice, also when the app is killed between two → `ByItselfTests.OnceEach`
6. The start of a fight asks a registered place for the Auto settings of each unit; without one it sends what it sends today (T-192 fills it) → `QuestFightTests.SettingsOfTheUnits`
7. Judged blind on the small, tall and tablet picture: 12 of 14 or more (R25)

**Must-hold:** none

**Notes:** Found on 28 December 2026 by comparing the spec with the app: nothing covered it. 
