## T-043 Unit box, equipment box and mailbox

**User:** Everything I win is in my box or my mailbox

**Lane:** serial

**Read:** This file is enough, with `server/README.md`. The spec sections 7.1, 7.5, 9.4, 17.2 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R15: The tier between 5 stars and Ascended is `awakened` in code and config, never `awoken`
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code

**Borrows:** What is there: the change handler, sessions and test server of T-004, the config types of T-002. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Box/` `server/Game.Server.Tests/Box/` `shared/Game.Contracts/Box/` `server/Game.Server/Migrations/0003_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features. `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-042

**Done when:**
1. One class gives any mix of goods, units and equipment inside a change → `GrantTests.OneDoorForEverything`
2. A full box sends units and items to the mailbox, nothing is lost → `GrantTests.FullBoxGoesToMail`
3. Claiming mail twice, or two mails at the same moment, gives each once → `MailTests.ClaimOnce`
4. Mail that does not fit stays, with a clear reason → `MailTests.StaysWhenFull`
5. A duplicate above the last break turns into tokens as in 7.5 → `GrantTests.DuplicateBecomesTokens`
6. Another player's unit, item or mail is `not_found` → `BoxTests.OnlyMine`
7. Lock and unlock a unit. A locked, equipped or team unit is refused wherever units are used up → `BoxTests.LockedIsSafe`
8. `GetState` stays under 100 ms with a full box of 1,000 units → `BoxTests.FullBoxIsFast`

**Must-hold:** 4

**Notes:** Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0003. Teams (`teams`) belong here too: save and read, no unit twice in one team.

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

##### 7.1 What a unit is

Stars (4★ or 5★ when summoned), element, **race** (Human, Beast, God, Demon, Spirit), **damage type** (Physical or Magic), role (Attacker, Sub-attacker, Supporter, Healer, Defender, Breaker), movement style, gauge category if it generates, three equipment slots with types, 2 passives at first and 1 more when Awoken.

Races and damage types matter: equipment, buffs and killer bonuses all use them.

##### 7.5 Duplicates are never wasted

Below 5 breaks (7 for Ascended): a break, and Luck adds. Above that: 1 **Dupe Token** from a 4★, 10 from a 5★, 50 from an Ascended. The Token shop sells a Limit Break Stone for 50, and a 5★ choice ticket for 150.

**Done when:** a new unit can be taken to its final form through real screens with every cost charged by the server, and no step can be repeated by tapping twice.

##### 9.4 Rules

- The banner screen shows the full odds table, the current chance, the counter, and whether the next one is guaranteed.
- Paid and free crystals have identical odds.
- Off-banner Ascended results come from a fixed list shown on the banner.
- If the box is full, units go to the mailbox.
- The reveal can be skipped. Its colors never lie about the result.

**Done when:** a test rolls 1,000,000 pulls through the real server code and lands within 0.05 points of every shown rate; no simulated player needs more than 140; the counter survives a reinstall.

##### 17.2 Database

`players`, `logins`, `units`, `equipment`, `items`, `teams`, `wallet`, `wallet_ledger`, `pulls`, `pity`, `battles`, `stage_progress`, `missions`, `mail`, `friends`, `guilds`, `guild_members`, `arena`, `raid_week`, `purchases`, `requests`, `config_versions`, `admin_log`.

- `wallet_ledger` and `pulls` can only be added to, never edited.
- A balance always equals the sum of its ledger. A nightly job proves it.
- `requests` keeps each request id and its answer for 7 days.

#### 23. Edge cases that apply

**Summon.** Connection drops after paying: the retry returns the same units. Banner ends between tap and arrival: refused, nothing charged. Crystals run out on another phone: refused, balance refreshed. Box full: mailbox. Rates changed while the screen was open: refused, screen reloads.

**Growth.** Fusing a locked, equipped or team unit: blocked with the reason. Level overflow: extra XP is returned as XP items. Double tap: one upgrade.
