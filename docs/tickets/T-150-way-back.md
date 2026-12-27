## T-150 A way back after a link was taken off

**User:** Gets the account back when somebody with the open phone took the Apple or Google login off it

**Lane:** serial

**Read:** This file, rulings R68 and R81, `docs/PURCHASES_AND_LINKING.md`, `server/Game.Server/Linking/README.md`, decision 0116

**Borrows:** `LinkDesk`, `SignInService` and the news of T-116; `AccountEraser` for what goes with an account

**Owns:** `server/Game.Server/Linking/` `server/Game.Server.Tests/Linking/`, one new migration

**Stays out of:** `client/`, `sim/`, purchases

**Blocked by:** T-116

**Done when:**
1. For 14 days after it was taken off, a sign-in with that login opens the same account, puts the link back and tells all phones → `WayBackTests.OpensTheAccountAgain`
2. In that time the login can be bound to no other account; afterwards it is free → `WayBackTests.HeldThenFree`
3. The same login signed out all others right before: the owner still gets in and can sign the thief out → `WayBackTests.StolenPhone`
4. A deleted account leaves no way back, and the export names it while it lasts → `WayBackTests.GoesWithTheAccount`
5. Two servers, way back and new link at the same moment: one wins, no fault → `WayBackTests.OneWins`
6. The days stand in config with a check → `ConfigTests.WayBackDays`
7. Ruling R93, with the two ways of the review and the two of the builder as tests: a second login taken off with the older one comes back; a login hidden on day 0 throws nobody out on day 13 → `WayBackTests.TheOwnerStaysTheOwner`

**Must-hold:** 1, 5, 7

**Notes:** Done before T-124 and before real client ids are set. Names of tables and calls are the builder's. From T-117: if an unlinked login still opens its account, `LinkDesk.OwnerAsync` and `LinksAsync` must say so, or `Look` answers "no account".
