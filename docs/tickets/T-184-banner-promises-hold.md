## T-184 The banner keeps what it promises, whatever the config says

**User:** The hero I was promised for "always" really joins on that day

**Lane:** serial

**Read:** This file, `docs/tickets/T-144*.md`, `tools/validator/README.md`

**Borrows:** The checks of T-144

**Owns:** `tools/validator/GoodsCheck.cs`, `server/Game.Server/Summon/BannerTimes.cs`, `client/Assets/Game/SummonScreens/`

**Stays out of:** chances, prices, the roller

**Blocked by:** T-144, T-146

**Done when:**
1. An open limited banner needs an open standard banner → `ConfigValidatorTests.TheStandardIsOpen`
2. A promised day of joining cannot move later or vanish after the banner has ended → `ConfigValidatorTests.APromiseStays`
3. The standard banner has a 5-star hero today, not only later → `ConfigValidatorTests.APoolToday`
4. The sentence about an old promise is not shown on the banner of a hero → `ChancesTests.NoOldPromise`
5. The four breaks nobody noticed in the review of PR 219 have tests

**Must-hold:** 1, 2, 3
