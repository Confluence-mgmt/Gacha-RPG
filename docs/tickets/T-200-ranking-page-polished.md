## T-200 The ranking page looks like ours

**User:** The arena ranking is as good to look at as the best pages of the game

**Lane:** parallel

**Read:** This file, `docs/tickets/T-187*.md`, rulings R77, R95, R106, `docs/ART_NORTH_STAR.md`

**Borrows:** The page of T-187

**Owns:** `client/Assets/Game/ArenaScreens/`

**Stays out of:** the server, the shared header of the pages (name what it needs), paid pictures without the person's yes

**Blocked by:** T-187

**Done when:**
1. A player who may not be shown and "no place yet" have a sign of their own, not the helmet of Units and the swords of Equip → `RankingPageTests.OwnSigns`
2. Numbers in a column have digits of one width → `RankingPageTests.OneWidth`
3. One list never asks the server more than 40 times, however restless it is, and shows nobody twice after its last pass → `RankingPageTests.CallsAreCapped`
4. The line of the header does not run through "Rank 42" on a small phone or a tablet → pictures
5. Unity draws `arena-teams` again, beside `arena-ranking`, once there is time for it
6. A fresh judge gives at least 12 of 14. The first three as large figures need painted art: only after the person said yes

**Must-hold:** none

**Notes:** Both blind judges of T-187 gave 10 of 14, with nothing visibly wrong: type, icons, character and "ours" got 1 each.
