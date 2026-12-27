## T-144 The banner of one hero

**User:** Sees one hero on the banner, how likely that hero is and after how many summons at the latest; never gets "the wrong best one"

**Lane:** serial

**Read:** This file, ruling R83, `docs/POWER_PLAN.md` part 7, spec 9.1, 9.4 and 18.2, `server/Game.Server/Summon/` and its README

**Borrows:** A best tier that holds only the featured one (`featuredShareBp` 10,000) works in the summon already; the counters and the table of pulls stay

**Owns:** `config/banners.json`, `config/stages.json`, `config/schemas/banners.schema.json`, `config/schemas/stages.schema.json`, `config/README.md`, `shared/Game.Config/Content.cs`, `shared/Game.Config/Enums.cs`, `shared/Game.Config/CombatRules.cs`, `shared/Game.Config/Economy.cs`, `shared/Game.Config/Goods.cs`, `shared/Game.Config/Story.cs`, `shared/Game.Contracts/Summon/`, `tools/validator/`, `server/Game.Server/Summon/`, `client/Assets/Game/SummonScreens/`, `strings/text/summon.en.json` and the tests of these

**Stays out of:** real money, prices in crystals, `sim/`

**Blocked by:** T-133, T-136, T-143, T-169

**Done when:**
1. The best line of a limited banner is "the hero of this banner": 1.0%, from summon 80 on 6 points more each, sure at 90. Other 5-star heroes 6.0%, 4-star 93% → `BannerRulesTests.TheHeroOfTheBanner`
2. Exact expectation 57 summons, worst case 90, worked out from the config and not typed → `BannerRulesTests.ExactAverage`
3. A million rolls agree with the shown chances for each count since the last one → `SummonOddsTests.AsShown`
4. The hero of the banner is a 5-star hero that awakens like all others; the validator refuses a banner that promises a stronger tier → `ConfigValidatorTests.NoBetterByBirth`
5. The page of chances says when this hero comes to the standard banner (182 days after its banner ends) and that it is not stronger than other 5-star heroes → `RatesPageTests.SaysWhenItComes`
6. Six months later the standard pool has the hero without a new config: a date in the unit → `BannerTests.JoinsTheStandard`
7. Pulls and counters from before the change stay readable and keep their count → `SummonBookTests.OldCounters`
8. The free draw of the first session gives 5-star heroes of the standard pool → `FirstSessionTests.StandardHeroes`

**Must-hold:** 1, 2, 3, 7

**Notes:** Before this, the best class was "Ascended", half of it another hero; 60 summons on average and 140 at worst. The banner stays `closed` until there are 4-star heroes: 93% of the summons need somebody to give. From the review of T-143: `tools/validator/GoodsCheck.cs:74` (tier comparison) has no test that notices it; add a pool with only 4-star heroes.
