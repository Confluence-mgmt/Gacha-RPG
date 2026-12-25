## T-004 Server: login and safe requests

**User:** The app signs in by itself with no form

**Lane:** parallel

**Read:** This file is enough. The spec sections 17.2, 17.3, 18.3 and the laws are copied below. Rulings that apply:

- R3: Unity 6000.3.31f1, .NET SDK 10.0.405, MagicOnion 7.12.0, LogicLooper 1.7.0, MasterMemory 4.0.0, Npgsql 11.0.0. A MagicOnion call was run on .NET 10 before choosing. No previews
- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R7: Each ticket adds its own file in `scripts/check.d/`. Nobody edits `scripts/check.sh`
- R11: Private repo and strict review (`docs/STRICT-MODE.md`) apply to wallet, summon, purchase and account code from its first ticket

**Borrows:** MagicOnion 7 (MIT), Npgsql (PostgreSQL licence), a maintained migration library (DbUp, MIT, or better)

**Owns:** `server/` `shared/Game.Contracts/` `scripts/check.d/40-server.sh`

**Stays out of:** `sim/`, `config/`, `client/`

**Blocked by:** none

**Done when:**
1. First `Login` makes a guest account silently. The same device secret returns the same player → `LoginTests.GuestIsStable`
2. `GetState` returns a value stored in Postgres (player rank and server time), and `GetConfigVersion` answers → `StateTests.ReturnsServerValue`
3. The same request id sent twice, also at the same moment from 20 connections, changes things once and returns the first answer → `RequestIdTests.RepeatReturnsFirstAnswer`
4. A failure in the middle leaves nothing half done → `RequestIdTests.FailureRollsBack`
5. Player A can never read or change player B → `OwnershipTests.OtherPlayerIsRefused`
6. Tests run on a real temporary Postgres 16 that the test starts and removes → `PostgresFixture`
7. A stored secret is only ever a hash → `LoginTests.SecretIsHashed`

**Must-hold:** 1, 4

**Notes:** Build only `players`, `logins`, `requests`, `config_versions` of 17.2 and only `Login`, `GetState`, `GetConfigVersion` of 17.3 now, with a migration system so later tickets add tables as new files. Every changing call goes through one shared handler: request id, one transaction, new state back. Postgres programs are at `/usr/lib/postgresql/16/bin`. They refuse to run as root, so start them as the `postgres` user.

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

##### 17.2 Database

`players`, `logins`, `units`, `equipment`, `items`, `teams`, `wallet`, `wallet_ledger`, `pulls`, `pity`, `battles`, `stage_progress`, `missions`, `mail`, `friends`, `guilds`, `guild_members`, `arena`, `raid_week`, `purchases`, `requests`, `config_versions`, `admin_log`.

- `wallet_ledger` and `pulls` can only be added to, never edited.
- A balance always equals the sum of its ledger. A nightly job proves it.
- `requests` keeps each request id and its answer for 7 days.

##### 17.3 Calls

| Area | Calls |
|---|---|
| Account | `Login`, `LinkAccount`, `SetAgeBand`, `ExportData`, `DeleteAccount` |
| Player | `GetState`, `GetConfigVersion` |
| Battle | `StartBattle` returns seed and token, `FinishBattle` takes inputs and returns rewards, `ContinueBattle` |
| Units | `LevelUp`, `Evolve`, `Awaken`, `Ascend`, `LimitBreak`, `Boost`, `Lock` |
| Equipment | `Equip`, `Enhance`, `LimitBreakItem`, `Craft` |
| Summon | `GetBanners`, `Pull`, `ClaimChoice` |
| Shop | `BuyWithCurrency`, `VerifyPurchase` |
| Social | `Friends*`, `Guild*`, `Report` |
| Arena | `ListOpponents`, `StartArena`, `FinishArena`, `SetDefense` |
| Misc | `ClaimMission`, `ClaimMail`, `EventShopBuy` |
| Live room | `Create`, `Join`, `Leave`, `SetUnit`, `Ready`, `Start`, `Input`, `Resync`, `Sticker` |

Every changing call takes `requestId`, runs in one database transaction, and returns the new state of what it changed.

##### 18.3 Accounts

Guest by default. Link with Apple or Google to save progress. If the account to link already has progress, show both and let the player choose. Never merge or overwrite silently. Account deletion is inside the app, as Apple requires.
