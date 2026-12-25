## T-042 Wallet, ledger and what a player holds

**User:** Crystals, gold and materials are counted right, always

**Lane:** serial

**Read:** This file is enough, with `server/README.md`. The spec sections 11.1, 17.2 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code

**Borrows:** What is there: the change handler, sessions and test server of T-004, the config types of T-002. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Wallet/` `server/Game.Server.Tests/Wallet/` `shared/Game.Contracts/Wallet/` `server/Game.Server/Migrations/0002_*.sql` `server/Game.Server/Hosting/` `server/Game.Server/Configs/` `server/Game.Server.Tests/Configs/` `server/README.md` `server/Game.Server/Game.Server.csproj` `server/Game.Server.Tests/StateTests.cs` `server/Game.Server.Tests/TestServer.cs`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features. 

**Blocked by:** T-002, T-004, T-053

**Done when:**
1. Paid and free crystals are counted apart, free ones are spent first, and an answer shows both → `WalletTests.PaidAndFree`
2. Every balance equals the sum of its ledger after 10,000 random changes by many players at once, and a balance can never go under zero → `WalletTests.LedgerAlwaysAddsUp`
3. Ledger rows cannot be changed or deleted, not by our own code either: the database refuses it → `WalletTests.LedgerIsAppendOnly`
4. The same request twice, also at the same moment, charges once and gives the first answer → `WalletTests.RepeatChargesOnce`
5. Two changes at once can never spend the same crystal twice → `WalletTests.NoDoubleSpend`
6. The nightly proof finds one wrong balance among 1,000 players and names it → `WalletTests.NightlyProofFindsIt`
7. The server reads and validates `/config` at the start, refuses a bad one and answers `GetConfigVersion` → `ServerConfigTests.BadConfigRefused`
8. A new feature folder registers itself; no shared file is edited → `FeatureTests.RegistersItself`

**Must-hold:** 4, 5

**Notes:** Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0002. One table for everything countable (crystals paid and free, gold, energy items, materials, tokens), one ledger with reason and request id. Other features take and give through one small class inside a change, never with SQL of their own. Purchases are not here (Phase 7).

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

##### 11.1 Currencies at launch

| Currency | From | Spent on |
|---|---|---|
| Crystals, paid and free counted apart | Purchases, play | Pulls, continues, energy, box space |
| Gold | Everything | Growth |
| Energy | Time, items | Stages |
| Awoken Souls | Bosses, missions | Awaken, Ascend |
| Fragments and raid cores | Giant Bosses, Weekly Raid | Awaken, Ascend |
| Evolution and enhance materials | Daily stages | Evolve, equipment |
| Limit Break Stones, unit and equipment | Arena, events, tokens | Limit Break |
| Arena Medals | Arena | Arena shop |
| Dupe Tokens | Extra copies | Token shop |
| Guild Marks | Guild goals | Guild shop |
| Event currency | Events | Event shop, open 7 days after the event |

Every other GS currency waits until the feature that uses it ships.

##### 17.2 Database

`players`, `logins`, `units`, `equipment`, `items`, `teams`, `wallet`, `wallet_ledger`, `pulls`, `pity`, `battles`, `stage_progress`, `missions`, `mail`, `friends`, `guilds`, `guild_members`, `arena`, `raid_week`, `purchases`, `requests`, `config_versions`, `admin_log`.

- `wallet_ledger` and `pulls` can only be added to, never edited.
- A balance always equals the sum of its ledger. A nightly job proves it.
- `requests` keeps each request id and its answer for 7 days.

#### 23. Edge cases that apply

**Money.** Purchase finishes while the app is closed: granted at next start. Store is down: clear message, no crystals promised. Player deletes the account with crystals left: warn, then delete.
