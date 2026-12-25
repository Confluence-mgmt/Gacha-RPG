## T-065 A change that has begun runs to its end

**User:** nothing to see. Nobody can undo a pull by hanging up, and the log stays readable

**Lane:** serial

**Read:** This file, `server/README.md` and `server/Game.Server/Data/ChangeHandler.cs`. Rulings that apply:

- R11: Strict mode: a reviewer who did not write it. A real Postgres in the tests

**Borrows:** nothing new

**Owns:** `server/Game.Server/Data/ChangeHandler.cs` `server/Game.Server.Tests/Data/` `server/Game.Server/Daily/DailyStore.cs`

**Stays out of:** every other folder

**Blocked by:** T-046, T-048

**Done when:**
1. A phone that hangs up after the lock of the player is held and the request id is found to be new changes nothing any more: the change runs to its end and its answer is stored → `ChangeHandlerTests.HangingUpUndoesNothing`
2. Before that moment hanging up still ends the wait at once, so that a crowd of dead calls holds no connection → `ChangeHandlerTests.HangingUpWhileWaiting`
3. The database still ends a change that takes too long, and says so → `ChangeHandlerTests.TooLongEnds`
4. A phone that hangs up writes no error and no stack trace to the log, also when a stored answer is being read → `ChangeHandlerTests.HangingUpIsNoError`
5. A server whose clock is more than a set time ahead of or behind the database refuses every change with `try_again`, saves nothing and logs it as critical → `ChangeHandlerTests.WrongClockChangesNothing`, just inside and just past the limit in both directions

**Must-hold:** 1, 2

**Notes:** Found by the attack review of T-046. The ids of `box_id` are taken before the commit, so a spy can guess from the gap how good a pull was. Through real calls nobody could use it (0 of 36), but straight at the database 51 of 75 pulls were undone. Fix: run the change and store the answer with `CancellationToken.None`, as the commit does already; the reviewer tried it, 0 of 66 were undone. Reading the first answer (`ChangeHandler.cs:86`) needs the same. The handler hands a token to the features: they must get the one that never ends, or one of them undoes it again.

**The clock (R47):** found by the attack review of T-048: a clock 3 hours behind gave energy for nothing. The daily service has a check of its own (`Daily/DailyStore.cs`); banners, shops, the Arena and login days need the same. One check in the change handler for all, with one setting, and the one in Daily goes. Tests that live in another year raise the setting.
