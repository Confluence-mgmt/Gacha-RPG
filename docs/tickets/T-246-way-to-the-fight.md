## T-246 The way to a fight looks like an adventure

**User:** I see which stage I choose, who waits there and with whom I go

**Lane:** serial

**Read:** This file, `docs/tickets/round-2-look.md` (the finds named below, with places and sizes), `docs/POLISH_GUIDE.md`, `docs/KIT.md`, R59, R85, R110, R112

**Borrows:** Pictures we already own and parts the kit already has

**Owns:** `client/Assets/Game/Quests/`

**Stays out of:** any purchase, rules, prices, energy

**Blocked by:** none

**Done when:**
1. A stage row says its number, and normal, hard and done differ at a glance -> `StageListTests.NumberAndKind` (find 7)
2. Alone or together: two large painted cards, one title, a help banner (find 9)
3. A stage tells who waits: names, counts, the boss and what he is weak to, from config -> `StagePopUpTests.WhoWaits` (find 12)
4. Prepare has no hole: boss, level it is made for, strength of the team (find 19)
5. Fresh blind judges (pictures only, before and after in changed order): after is better on every changed page, at least 12 of 14 or only an artist's skin missing

**Must-hold:** 1, 3

**Notes:** Round 2 of the test team, 1 January 2027, on commit a5891a12. The sizes in the finds are starting values: the picture decides. Branch `claude/T-206-follow-ups` touches a test here: join it when it is in main.
