## T-237 The way on after the first wall

**User:** Growing always makes me stronger, and I always know what to do next

**Lane:** serial

**Read:** This file, `docs/playtest/first-week.md` points 3 to 5 (T-213), ruling R111, `tools/balance/README.md`

**Borrows:** The robot's `FollowTheGlow` and its evenings, the balance tool

**Owns:** `config/stages.json`, `config/combat.json`, `client/Assets/Game/Home/Logic/`

**Stays out of:** the kits, prices, chances of a summon, the giants that do not exist yet (T-196)

**Blocked by:** T-216, T-235

**Done when:**
1. A normal new player (the robot's four players, 20 minutes each evening) wins 2-10 at about level 18 to 24 and 3-10 at about 39 to 44 within 4 tries in the middle and never needs more than 8 -> `TheChapterEndsFitTheirLevels`
2. The balance tool measures the chapter ends at the levels that the robot has measured (18 and 39), no longer at the guessed ones (28 and 50)
3. Waking a hero never makes a team clearly weaker on Auto: for each of the ten, awake is at least as good as asleep, within the noise of the measurement -> `WakingMakesNobodyWeaker`
4. The waking page says for each fragment where it comes from, and says it openly when its giant does not exist yet, with the way by Waking Embers -> `EachFragmentHasASource`
5. After the story the glowing button leads to what helps most next, and never to the same fight more than three times in a row -> `TheGlowMovesOn`

**Must-hold:** 1, 3, 5

**Notes:** Measured by the robot on 28 December. 3-10: won after 20, 1, 14 and 7 tries, 4 of 42 fights. First giant with Dorrin in the team: asleep 19 of 20 won, awake 9 of 20, awake with Auto on "Arts" 20 of 20; cause `newUnitArts` in `config/combat.json`. 8 of 11 heroes ask for fragments of giants that are not there. With three heroes at level 70 the button stood at 2-1 for 35 fights in a row.
