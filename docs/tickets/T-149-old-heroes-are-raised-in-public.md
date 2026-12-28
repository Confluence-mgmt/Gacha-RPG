## T-149 Old heroes are raised, on a public calendar

**User:** Reads which old heroes get stronger next and when, and finds the hero stronger on that day, free

**Lane:** serial

**Read:** This file, rulings R24, R82, `docs/POWER_PLAN.md` parts 5 and 9, `client/Assets/Game/Units/README.md`

**Borrows:** The way a config goes live with a date; the news of the menu

**Owns:** `config/raises.json`, `config/schemas/raises.schema.json`, `config/README.md`, `shared/Game.Config/Raises.cs`, `shared/Game.Config/ConfigLoader.cs`, `tools/validator/`, `server/Game.Server/Growth/`, `client/Assets/Game/Units/`, `strings/text/units.en.json`

**Stays out of:** the kits themselves, `sim/`, prices

**Blocked by:** T-069, T-134, T-145, T-147, T-182, T-184, T-192
**Done when:**
1. A raise is a line: hero, date, old and new version of the kit, two lines of text; the validator refuses one that is not over the old and not under the year line → `RaisesTests.OnlyUpToTheLine`
2. At its hour everybody who has the hero has the new kit, nobody pays or pulls → `RaisesTests.FreeForAll`
3. A fight that began before keeps the old kit, also in its check → `RaisesTests.RunningFight`
4. The page of a hero shows "raised" with before and after; the calendar shows the next 60 days → `UnitPageTests.Raised`
5. Lowering a hero is refused, except with the reason `bug` or `red_twice` and a refund line → `RaisesTests.NoSilentCut`

**Must-hold:** 2, 3, 5

**Notes:** Needed for month 4 after the launch, not for the launch.
