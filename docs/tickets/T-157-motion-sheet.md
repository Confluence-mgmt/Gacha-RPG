## T-157 The score sheet of an ability: reader and clock

**User:** Each blow is seen at the very moment it counts

**Lane:** parallel

**Read:** This file, `docs/MOTION.md` ("Into the app"), `docs/ABILITIES.md`, rulings R6, R86, R87, R88, R91, R92

**Borrows:** `fight.Clock` and `PoseSince` of the battle view; the sheet of `docs/MOTION.md`

**Owns:** `client/Assets/Game/Motion/Logic/`, `client/Assets/Game/Motion/Tests/`

**Stays out of:** `sim/`, `client/Assets/Game/BattleView/`

**Blocked by:** T-155

**Done when:**
1. Each hit of a sheet lies on the tick of the sim, evenly between two of them, at 1x and 2x → `SheetTests.HitsLieOnTheTick`
2. Pause, a call, a miss, a cancel, a death in the middle: nothing plays on that did not happen → `SheetTests.OnlyWhatHappened`
3. A sheet with another number of hits than the config, too fast (1.6) or too slow (.6), or that names something unknown is refused in words → `SheetTests.WrongSheets`
4. A fight that skips ticks lands in the right picture of the sheet → `SheetTests.AfterASkip`
5. Reading makes garbage once, playing none → `SheetTests.NoGarbage`

**Must-hold:** 1, 2

**Notes:** Plain C#, runs without Unity. A small example sheet stands in until T-158 writes the real ones.
