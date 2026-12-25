## T-071 Arena ranking

**User:** I see where I stand among the best, with name and portrait

**Lane:** parallel

**Read:** This file, `server/Game.Server/Arena/README.md`, `server/Game.Server/Privacy/README.md`, the row "Arena" in `docs/DESIGN_ADDON.md` 5. Rulings that apply:

- R11: Strict mode: a reviewer who did not write it. A real Postgres in the tests
- R51: One form for refusals and previews. No ids of other players that hold everywhere

**Borrows:** `arena_tables` and the seasons of T-057, `PlayerAccess` and the names of T-062 and T-063

**Owns:** `shared/Game.Contracts/Arena/`, `server/Game.Server/Arena/`, `server/Game.Server.Tests/Arena/`

**Stays out of:** `sim/`, `config/`, `client/`, all other features of the server

**Blocked by:** T-055, T-057, T-062, T-063, T-070

**Done when:**
1. A call gives the top places and the own place with the neighbours, of this season and of the last one, in pages → `RankingTests.Pages`
2. A name or portrait is shown only if its owner may have a public name and the reader may see names. Everybody else stands there without a name, with the same place → `RankingTests.NamesNeedTheAgeCheck`
3. A deleted, blocked or renamed player is right in the list at the next call → `RankingTests.PeopleChange`
4. With 500,000 Masters a page takes less than 100 ms, and many readers do not slow down fights → `RankingTests.Large`, measured, numbers in the README
5. Old rows of `arena_tables` and `arena_paid` are removed after a time from the config, never before they are paid → `RankingTests.Cleanup`

**Must-hold:** 2, 5

**Notes:** Spec 12.1 has a monthly table, the add-on shows a weekly ranking with gold, silver and bronze plates. The season stays monthly (rewards), and the call says how the places changed since the start of the week.
