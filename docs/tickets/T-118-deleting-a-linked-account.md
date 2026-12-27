## T-118 Deleting a linked account: server

**User:** When I delete my account, the link to Apple or Google ends too

**Lane:** parallel

**Read:** `docs/PURCHASES_AND_LINKING.md` 2.1, 3.6; `server/Game.Server/Privacy/AccountEraser.cs`, `DeletionJob.cs`, `ILeavingAccount.cs`; Apple's TN3194

**Borrows:** Apple's TN3194 and its page on changes to accounts

**Owns:** `server/Game.Server/Privacy/PrivacyService.cs`, `server/Game.Server/LinkEnding/`, `server/Game.Server.Tests/LinkEnding/`, `server/Game.Server/Migrations/<number>_link_ending.sql`

**Stays out of:** the length of the wait and the other rules of deletion

**Blocked by:** T-116, T-150

**Done when:**
1. Ruling R94: while a login is linked or kept, a deletion takes the 14 days, for every way of asking, also when the thief takes the logins off first or links his own; every linked or kept login opens the account in that time and takes the deletion back, and none runs out before → `LinkEndingTests.NeverAtOnceWithALogin`, red before
2. Apple's fresh code is traded and revoked at once; nothing of it is stored → `LinkEndingTests.RevokesAndKeepsNothing`
3. If Apple does not answer or the player has no login any more, the account is deleted all the same and the player reads how to end the link by hand → `LinkEndingTests.DeletionNeverHangs`
4. After the deletion the login is free, and signing in makes no old thing come back → `LinkEndingTests.LoginIsFreeAgain`
5. Apple's signed notices "consent revoked" and "account deleted" remove the link, tell the player's phones, and never delete the game account by themselves → `LinkEndingTests.NoticesOfApple`
6. All phones of the player are told of a planned deletion → `LinkEndingTests.AllPhonesKnow`
7. Export says which providers are linked → `LinkEndingTests.ExportNamesTheLink`

**Must-hold:** 1, 2, 4

**Notes:** The notices need the web door of T-109. If T-109 is not on main yet, line 5 is tested behind an interface and connected later: say so in the report. If the removed link was the only way in besides this phone, the player is told to link another. Strict review (R11). Line 1 also corrects the sentence for T-118 in `Linking/README.md` ("accept any login") and the line on linking in `Privacy/README.md`. The next free migration is 0031 (ask the orchestrator).
