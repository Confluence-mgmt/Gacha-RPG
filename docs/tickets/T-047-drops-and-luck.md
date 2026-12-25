## T-047 Drops and Luck

**User:** Better Luck gives more loot

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 10 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate

**Borrows:** What is there: the change handler, sessions and test server of T-004, the config types of T-002. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Drops/` `server/Game.Server.Tests/Drops/` `shared/Game.Contracts/Drops/` `server/Game.Server/Migrations/0017_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features. `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-043

**Done when:**
1. Extra slots match the table at 1, 99, 100, 119, 120, 200, 250 and 300 → `LuckTests.SlotsTable`
2. 1,000,000 rolls land within 0.05 points of each shown chance → `DropTests.MatchesTable`
3. Co-op: host up to 300, guests up to 100 each, 15 slots at most, the same Luck drops for all → `LuckTests.RoomRules`
4. After 20 clears without the main item the next clear gives it → `DropTests.TwentyFirstClear`
5. The public table is made from the table that rolls → `DropTests.ShownIsRolled`
6. Fusing adds Luck up to the cap of the unit → `LuckTests.FuseAndCap`

**Must-hold:** 5

**Notes:** The pure rules are on main since PR 22 (`server/Game.Server/Drops/`, 50 tests). What is left: service, contract, public odds page, reading from `/config`, storing the clears of each player. Pass `RandomNumberGenerator.GetInt32` in; use `GotMain` to reset or add one. Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Pure rules with their own tests; T-022 calls them when a battle is won. The clears without the item are counted by the caller and passed in.

**Tags in the spec:** [GS] build as written. [OURS] build it, the number may be tuned in config. [CHECK] build it behind a config value.

---

# Copied from docs/GACHA_RPG_SPEC.md, version 3.0

#### 2. Laws

Breaking one of these makes the game wrong, not just unfinished. Each has an automated test.

1. **The server decides everything of value.** Rolls, drops, currency, ownership, battle results. The phone shows and asks.
2. **Combat code exists once.** `Game.Sim` runs in the app and on the server. Nobody writes a second version.
3. **Same input, same result.** The same seed and the same player inputs give the same battle on every device.
4. **No balance number in code.** Every tunable number lives in `/config` and is checked by a validator.
5. **Nothing is granted or charged twice.** Every request that changes something carries a request id. A repeat returns the first answer.
6. **The odds shown are the odds rolled.** The odds screen and the roller read the same config. A test proves it.
7. **No GS files, ever.** No GS art, sound, story text, screenshots or extracted data in the repo, in AI prompts, or as AI reference images. GS terms are allowed only in the strings file, until Phase 9.
8. **Every generated asset has a record.** Tool, model, prompt, date, licence terms, and what a person changed (15.8).

#### 10. Luck and drops

Luck is about loot, not power [GS].

**Extra drop slots from the highest Luck in the party**

| Luck | Extra slots |
|---|---|
| 1 to 99 | That percent chance of 1 |
| 100 | 2 |
| 120, 140, 160, 180, 200 | 3, 4, 5, 6, 7 |
| 250 | 8 |
| 300 | 9 |

- Caps [GS]: 3★ 60, 4★ 80, farmed 5★ 120, summoned 5★ 300. Summoned units start with 1 to 5 Luck.
- Fusing duplicates adds their Luck together. Luck Gems add 1.
- **Co-op:** the host's Luck counts up to 300, each guest's up to 100. The room's slots add up, to 15 at most [GS]. Everyone in the room gets the same Luck drops. Normal drops are rolled separately per player.
- Sources disagree about 80 to 99 Luck. An older English guide says 80 guarantees one drop [CHECK].

Every drop table has a public page in the game with real percentages. After 20 clears of a boss without its main item, the next clear gives it [OURS].
