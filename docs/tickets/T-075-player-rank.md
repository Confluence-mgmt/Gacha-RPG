## T-075 Players go up a rank

**User:** Every battle brings me closer to the next rank, and a new rank fills my energy and opens something

**Lane:** serial

**Read:** This file, `server/README.md` (lock order), `config/README.md`, the READMEs of `Daily/`, `Progress/`, `Battles/` and `Rooms/` in `server/Game.Server/`. Rulings that apply:

- R11: Strict mode: a reviewer who did not write it. A real Postgres in the tests
- R50: Half of a drop: rank XP counts half too
- R56: How much XP, and how fast the ranks come
- R57: What a free battle gives

**Borrows:** `IPlayerEnergy.RankUpAsync` (it alone writes `players.rank`), `IPlayerUnlocks.SettleAsync`

**Owns:** `server/Game.Server/Ranks/` `server/Game.Server.Tests/Ranks/` `config/player_ranks.json` with its schema and check, migration `0020`, and the one line where a battle and a room pay their rewards

**Stays out of:** `sim/`, `client/`, all other config files, the rules of other features

**Blocked by:** T-050, T-055, T-067

**Done when:**
1. A won battle gives rank XP from the energy of its stage, once, in the same change as the drops. A free one counts the first win of the stage only (R57) → `RankTests.OnceForAWin`, with a repeat, two phones at once and a database error at the end
2. A won room gives each player the same XP, host or guest, half for a halved win → `RankTests.Rooms`
3. Enough XP for several ranks at once gives them all: energy filled once, everything that these ranks open is settled in the same change, the rest of the XP is kept → `RankTests.SeveralAtOnce`
4. At the last rank XP still adds up and nothing breaks → `RankTests.LastRank`
5. The table says how much each rank needs. The server refuses one with a hole, a rank that needs less than the one before, or an unlock whose rank is not in it → `RankConfigTests`
6. The reply of the battle and of the room says XP before and after, rank before and after and the new energy, why a free repeat gave neither rank XP nor event currency (R57, the result screen says it), and the app can ask for its rank and the way to the next one → `RankTests.WhatTheAppSees`
7. The pace of R56 holds, worked out from the table → `RankConfigTests.Pace`

**Must-hold:** 1, 2, 3

**Notes:** Found by the builder of T-067: rank XP had neither a number nor a column, so Arena (10), guilds (15) and the Weekly Raid (20) could never open. A lost or given up battle, an Arena fight and a mail give no rank XP. The new table for players belongs in `AddPlayerTables`. T-069 tests that a new rank opens things.
