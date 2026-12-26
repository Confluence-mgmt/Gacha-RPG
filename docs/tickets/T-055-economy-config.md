## T-055 Everything countable in the config

**User:** Every material, medal and token has a name, a use and a source

**Lane:** serial

**Read:** `config/README.md`, and spec sections 7.3, 7.5, 8, 9, 11 and 12 in `docs/GACHA_RPG_SPEC.md`. Rulings R15 (`awakened`) and R4

**Borrows:** the config types and the validator as they are

**Owns:** `config/` `shared/Game.Config/` `shared/Game.Config.Tests/` `tools/validator/` `sim/Game.Sim.FromConfig/`

**Stays out of:** `sim/Game.Sim/`, and `server/` except for the methods named under "Who reads the new values", with their tests

**Blocked by:** T-019, T-044, T-045, T-048

**Done when:**
1. All currencies and materials of 11.1 are rows with an id, a kind and a limit; gold and crystals too, so that no item name stands in code → `ConfigValidatorTests.EverythingCountableIsListed`
2. Costs of 7.3, equipment levels and breaks of 8, energy of 11.2, rewards of 11.3 and packs of 11.4 are in the config with the numbers of the spec → `EconomyConfigTests.SpecNumbers`
3. The validator refuses an item that nobody can earn, one that nobody can spend, and a cost or reward that names an unknown item → `ConfigValidatorTests.EarnedAndSpent`
4. The banners of 9.1 to 9.3 are there with test units, and their chances add up to 100% → `EconomyConfigTests.BannersAddUp`
5. Luck and drops of section 10: Luck steps, chance per Luck point, the 80 to 99 rule, host and guest caps, room slots, Luck caps by stars (summoned, farmed, awakened, ascended), start Luck, Luck per gem, clears until the main item is sure, which drop line is the main item, which table Luck slots roll, which units are farmed → `EconomyConfigTests.LuckNumbers`
6. Banners can say "no guarantee" (the standard banner) and how many pulls give the choice (60). The validator refuses a featured unit that is also in the pool, a limited banner without other Ascended units, and a rise without `softFrom` → `ConfigValidatorTests.Banners`
7. The most guests in a room and at most one main drop table for each stage → `ConfigValidatorTests.Drops`
8. Growth of 7.2 to 7.5: XP curve, XP items and the +50%, the level limit for items (90), cap, breaks and bonus of each tier, last tier and tokens of each type, stat line, bonus per break, boost items and room, stone and token ids, fragment of each unit. A step can cost "material of the unit's element" or "this unit's fragment" and can have a second way to pay → `EconomyConfigTests.GrowthNumbers`
9. Equipment of section 8: level table for each star count (stats, strength, price), breaks and their 3%, stones of each type and for each break, slot count, breaks at which slots are full, slots of a unit before and after awakening, recipes (chapter, price), most crafted at once, the two values of R42. The validator checks that a 3-star item has 60% of a 5-star one → `EconomyConfigTests.EquipmentNumbers`
10. The sizes of the neutral XP items divide each other, so that leftover XP comes back in full; the validator refuses others → `XpItemTests.SizesDivide`
11. Daily things of 11.2 and 11.3 (R43): hour at which a day starts and first day of the week; energy cap at rank 1, for each rank and highest; points, price and number of refills; free story days; login tracks (new type); for each mission its period, event and goal; how long a reward can still be claimed (0 to 4), `retired` for each mission; the list of event kinds. A free daily player gets about 30 + 34 + 21 crystals a month from them → `EconomyConfigTests.DailyNumbers`

**README lines nobody owned (T-065):** `server/Game.Server/Daily/GameCalendar.cs:9`, `Daily/README.md` and `server/README.md` still speak of the clock check in Daily; it is in the change handler now, `Game:MostSecondsApart`. Also link the README of the box from `server/README.md`.

**Drops (T-047):** Luck table and main item for each stage, all Luck numbers, clears until the main item is sure (20), when an event stage opens, start Luck of dropped units, unit XP for each stage. The server refuses drops on a stage without them. `GrowthTerms` has its own copy of the Luck numbers: make both read one source.

**Shops and events (T-060):** shops with line order and times, prices of several items, goods with counts and box places, stock and period, most at once and most held. Events: template, times, shop, currency, leftover gold, currency for each stage or energy, co-op boss, unit, shop days, levels, bosses, copies; gold worth of each stage; start Luck. See `server/Game.Server/Shops/README.md`.

**Halved rewards (R50):** the chance with which each drop of an idle player stays (one half), and the wins with full reward each day (3).

**Two small things left by T-019:** no test goes red when `SetupFromConfig.Refusals` no longer builds the stages (a stage with too many waves must be refused by the validator with its name); `sim/README.md` line 156 describes only `NewUnitMode`, and there is `newUnitSlots` now (R48).

**From T-047:** `HalvedKeepsBp` (5,000), the Luck table and main item of each stage, `MainAfterClears`, all numbers of `LuckRules`.

**From T-056:** `guild_mark` as a currency and all values of `GuildTerms` and `FriendTerms`; many of them are start values of the builder. Guilds stay closed until then.

**Privacy (T-062):** three band ages and the oldest age, the youngest band for each feature, the rows of `regions.json` (all closed until the lawyer answers), how long a country counts, the waits for a raise, a deletion and an open payment, the export interval, how long a device remembers a band.

**Stages and first session (T-058), arena (T-057), rooms (T-050):** still being built. Their READMEs will list what is missing; a later part of this ticket brings it.

**Drops of enemies and items that exist only for tests** never stand in the shipped config. Names stay working names in /strings.

**From T-058:** for each stage of the story its chapter, `hardOf`, after which stages it opens and its goals with rewards; the table of unlocks; units with `starter`; the stages of the first session; the banner of the free summon (without `hardAt`) and its redraws; daily stages with their elements and those of each day. Until then a real server refuses every battle with `progress_closed`. List: `server/Game.Server/Progress/README.md`.

**Must-hold:** 5

**Part 4, raid (from T-061):** the eight groups in `WeeklyRaid/README.md` with `mostRiseBp` 10000, `mostCutBp` 5000, at least 3 crystals for a full win and 7 a week; the boss is an enemy of kind `weekly_raid`; a raid never leaves `raids.json`, only the list of weeks.

**Part 4, matchmaking (from T-059), start values:** 4 seats; an offer stands 20 s; steps after 0, 5 and 10 s with 10, 15 and 25% difference in power and 50, 100 and 150 ms delay; a borrowed unit within 25% of the power, from fights of the last 7 days; 5 free leaves and 8 free losses within 5 minutes, then a pause of 30 s; at most 200 blocked players looked at; 10 s to gather. Also: weights of the stats for power (as in the arena), the regions, and for each raid its boss and level, so that levels of one boss are told apart. List: `server/Game.Server/Matching/README.md`.
