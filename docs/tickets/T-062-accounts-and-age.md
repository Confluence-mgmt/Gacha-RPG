## T-062 Age band, regions, export and deletion

**User:** My progress is mine, and children are protected

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 18.3, 18.4, 5.1 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code

**Borrows:** What is there: the change handler, wallet and box, the config types, the rules in `Drops`, `Growth` and `Equipment` for shape and names. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Privacy/` `server/Game.Server.Tests/Privacy/` `shared/Game.Contracts/Privacy/` `server/Game.Server/Migrations/0015_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features, `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-043

**Done when:**
1. The age question takes month and year without a hint; only the band is stored, never the date, not in a log either → `AgeRulesTests.OnlyTheBand`
2. Bands at the exact month: under 13, under 16, under 18, older; a missing answer counts as the youngest → `AgeRulesTests.Edges`
3. Under 13: no linking, no friends, guild, co-op with strangers, no purchase. Under 16: no paid pull, in no way, crystals bought by gift or card included → `AgeRulesTests.EveryGate`
4. `regions` switches paid random items off for a country without an update; an unknown country gets the strictest rules → `RegionRulesTests`
5. Nobody raises their band by asking again or with a new install on the same account; making it younger is always possible → `AgeRulesTests.NoWayUp`
6. `ExportData` gives a player all we hold on them, and nothing on others → `ExportTests.AllAndOnlyMine`: a test finds every table with a player id, so that a new one cannot be forgotten
7. `DeleteAccount` warns with crystals left, waits a time from the config in which it can be undone, then removes or makes nameless every table; the ledger still adds up → `DeleteTests.EveryTable`
8. The optional monthly spending limit is kept by the server; raising it takes effect later, lowering at once → `SpendingLimitTests`

**Already on main (PR 38):** the pure rules in `server/Game.Server/Privacy/` with their tests. What is left: contract, service, storage, the deletion job and both reviews.

**From T-056:** friends stay closed until this feature registers `IPlayersWho`; see `server/Game.Server/Social/README.md`.

**Deletion and friends (T-056):** when a player starts the deletion, call the entry that ends friendships, requests and codes for good, also if they change their mind; the page of deletion says so. Coming back later would tell others why somebody was gone.

**Order of a deletion (T-056):** call `PlayerFriends.AccountLeavesAsync(change)` in the same change that saves the start of the deletion. When the account goes at last, delete its row in `logins` first: the guards of the friends tables take it as the sign that an account lives.

**From T-047:** `logins` is deleted before `drop_counters`, the database refuses it the other way round. `drop_fights` and `drop_clears` are append-only: what happens to them at a deletion is decided here (no name in them, only the player id).

**From T-058:** register an `IAgeAnswer`, or the age step of the first session passes without a saved answer. Tables `progress`, `progress_stages`, `progress_goals`, `progress_features` (0012) need entries, whoever is second.

**Must-hold:** 5

**Notes:** First part: the pure rules with their tests, no database, no service, no shared file; they may start before the tickets this one is blocked by. Second part: contract, service, storage and an attack review. Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0015. Linking with Apple and Google needs their accounts and is a ticket of its own: leave the place for it. This is a build list, not legal advice: a lawyer looks at it before launch (18.4), so name in the report what they should look at.

**From part 1, for part 2 and the config:** the store and the service ask `AccessTable` before every closed feature; a test goes over all calls and finds one that does not ask. Whoever is refused because of the other player gets the same answer as for an unknown or blocking player. Everyone starts with a made-up name, or a made-up name marks children. Free, gift and gift-card crystals, and tickets bought with paid ones, are counted so that the law on paid pulls holds. All linked devices are told of a deletion request. A payment under way when the account closes is still counted and granted. Apple gives 3-letter country codes: translate them. Google also wants a deletion link on the web. A child who turns 13 and an adult who typed a wrong month need support (the admin page). Missing in the config: three ages and the oldest age, the row of each feature with its youngest band, the days a country keeps counting (sample 3), the waits for a raise, for deletion and for an open payment. `regions.json` is empty: paid pulls are closed everywhere until a lawyer has filled it.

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

##### 18.3 Accounts

Guest by default. Link with Apple or Google to save progress. If the account to link already has progress, show both and let the player choose. Never merge or overwrite silently. Account deletion is inside the app, as Apple requires.

##### 18.4 Age and region rules

This is a build list, not legal advice. Have a games lawyer review it once before launch.

| Rule | What we build |
|---|---|
| Apple requires odds to be shown before purchase | Odds on every banner |
| Brazil bars paid random items for under 18s since March 2026 | Not sold in Brazil at launch |
| Belgium and the Netherlands are reported to treat them as gambling | Not sold there at launch |
| Europe rates new games with them 16 or higher since June 2026 | Rate and advertise for 16+ |
| The US case against Genshin's publisher: parent consent under 16, truthful odds, and pulls buyable directly with dollars | Paid pulls blocked under 16 everywhere. Direct buy exists (11.4) |
| US states and others have app store age laws starting at different dates | Use Apple's Declared Age Range and Google's age signals where offered. Region behavior lives in `regions` config |

- Ask for a birth month and year with no hint about what is allowed. Store only the age band.
- Under 13: guest play only, no linked account, no social features, no purchases at launch.
- Optional monthly spending limit in settings, for everyone.
- `regions` can switch off paid random items per country without an app update.

##### 5.1 First session, target 12 minutes

| Step | What the player sees | Rule |
|---|---|---|
| 1 | Logo, then one tap to start. No account form | Guest account made silently |
| 2 | Age question, neutral wording | Section 18.4 |
| 3 | A fight at full power: 4 maxed units against a giant boss | Teaches skill, then Arts, then Break. 90 seconds. Cannot be lost |
| 4 | Story scene, 5 lines, skippable | |
| 5 | Choose 1 of 3 starters (Fire, Water, Earth) | Kept forever. All three remain obtainable |
| 6 | Free 10+1 summon | One 5★ or better guaranteed. Can be redrawn up to 10 times, then one result is kept |
| 7 | Auto-built team, story stage 1-1 | |
| 8 | Level up one unit, equip one item | |
| 9 | Stages 1-2 and 1-3 | |
| 10 | Home screen with one glowing button: Continue | |

Nothing is sold in the first session. Notification permission is asked only after the first time energy would run out.

#### 23. Edge cases that apply

**Money.** Purchase finishes while the app is closed: granted at next start. Store is down: clear message, no crystals promised. Player deletes the account with crystals left: warn, then delete.

**Social.** Blocked player joins by code: refused. Guild leader gone for 30 days: the most active officer becomes leader. Rude name: filtered, reportable, resettable by admin.
