## T-063 Admin page

**User:** I see how the game is doing and help a player

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 17.4, 17.2, 19.4 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code

**Borrows:** What is there: the change handler, wallet and box, the config types, the rules in `Drops`, `Growth` and `Equipment` for shape and names. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Admin/` `server/Game.Server.Tests/Admin/` `shared/Game.Contracts/Admin/` `server/Game.Server/Migrations/0016_*.sql` `server/Game.Server/Migrations/0019_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features, `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-043

**Done when:**
1. Find a player by id or code, see box, ledger and mail → `AdminTests.FindPlayer`
2. Send a gift by mail to one player or to all, once each on any number of servers; a gift over a limit from the settings needs a second confirmation → `AdminTests.GiftOnce`
3. Turn features on and off and start maintenance, with a text for the players; what is running finishes → `AdminTests.Switches`
4. Reset a rude name, see the reports → `AdminTests.Names`
5. The numbers of 19.4 for each day, each with a sentence that says what it means → `AdminTests.Numbers`
6. Every action, also a refused one, is a row in `admin_log` that nobody can change or delete → `AdminTests.EverythingLogged`
7. Off unless a secret is set; its own port that the game never shows to the internet; a login with limited tries, short sessions, protection against foreign pages that send forms (CSRF) and against scripts in player names (XSS) → `AdminSecurityTests`
8. No player call ever reaches an admin function, and the page can never write a balance other than through the ledger → `AdminSecurityTests.TwoWorlds`

**Events (T-060):** whoever uploads a config live compares the promises of running events first (`EventPromises`, `server/Game.Server/Shops/README.md`).

**Second part:** 3 switches and maintenance, 4 names and reports, 5 the numbers of 19.4, with migration 0019 (0016 belongs to the first part, PR 53).

**Emergency (R52):** switching off one event, shop or banner is one of the switches; the page says that its end must then be moved later by that time.

**Banners (R52):** nothing on main keeps the shown end of a banner, so a new config could still make it shorter. The second part compares it with the config that was live before (`config_contents`, T-052), when the server starts and when a config goes live; the check itself belongs in `server/Game.Server/Summon/` and is allowed there.

**Branch:** `claude/T-063-admin-2` (PR 56) replaces `claude/T-063-admin` (PR 53, closed). Never merge the old one: one of its commits holds a made-up test value that looks like a key.

**Where the switches are asked (orchestrator, second part):** `ICallGate` in `server/Game.Server/Hosting/`, called in `PlayerServiceBase.ChangeAsync` after the look-up of the request id. That one edit in `Hosting/` is allowed. Never closed: finishing or giving up what has begun, the age question, deleting an account, taking that back, the export.

**From the review of part 1, for part 2:** a test that an account deleted while its gift is on the way gets no mail. Taking `WHERE EXISTS (SELECT FROM logins ...)` out of `AdminJob.cs` turned no test red.

**Must-hold:** 4, 5

**Notes:** First part: the pure rules with their tests, no database, no service, no shared file; they may start before the tickets this one is blocked by. Second part: contract, service, storage and an attack review. Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0016. Plain pages made by ASP.NET itself, without a JavaScript framework. Plain English for a founder who does not program. Scheduling banners and events is a config upload with the validator, shown before it goes live. The real secret is set by the founder: ask for it in the report, never make one up in a file.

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

##### 17.4 Admin page

A private web page for the founder: find a player, see their ledger, send mail and gifts, turn flags on and off, schedule banners and events, start maintenance, view key numbers. Every action is logged.

##### 17.2 Database

`players`, `logins`, `units`, `equipment`, `items`, `teams`, `wallet`, `wallet_ledger`, `pulls`, `pity`, `battles`, `stage_progress`, `missions`, `mail`, `friends`, `guilds`, `guild_members`, `arena`, `raid_week`, `purchases`, `requests`, `config_versions`, `admin_log`.

- `wallet_ledger` and `pulls` can only be added to, never edited.
- A balance always equals the sum of its ledger. A nightly job proves it.
- `requests` keeps each request id and its answer for 7 days.

##### 19.4 Numbers we collect

First session steps, stage results, team choices, room fill time, room finish rate, disconnects, pulls, purchases, crash reports, day 1, 7 and 30 return. No personal data. No tracking across other apps.

#### 23. Edge cases that apply

**Social.** Blocked player joins by code: refused. Guild leader gone for 30 days: the most active officer becomes leader. Rude name: filtered, reportable, resettable by admin.

**Config.** Bad config upload: validator refuses it and the last good version stays. A unit is removed from banners: owned copies always keep working.
