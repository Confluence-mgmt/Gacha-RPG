## T-168 Support ends a login on the admin page

**User:** When a thief keeps coming back into my account, support can shut them out for good

**Lane:** parallel

**Read:** Ruling R93 in `docs/RULINGS.md`; `server/Game.Server/Linking/README.md` (`LinkDesk.EndForGoodAsync`); `server/Game.Server/Admin/README.md`, `PlayerPanels.cs`

**Borrows:** Our own player panels and the admin log

**Owns:** `server/Game.Server/LoginDesk/`, `server/Game.Server.Tests/LoginDesk/`, `server/Game.Server/Admin/Pages/Logins.cshtml`, `server/Game.Server/Admin/Pages/Logins.cshtml.cs`

**Stays out of:** the rules of R93, anything a player can call, the app

**Blocked by:** T-150

**Done when:**
1. The page of a player shows each login, linked or kept: provider, day of linking, days of taking off and coming back, until when it is kept; never the number at Apple or Google, a mail address or a token → `LoginDeskTests.ShowsNoSecrets`
2. Support ends one login for good, with a reason and a second question; the phones that came in by it are signed out, and the line in the admin log says who, when and why → `LoginDeskTests.EndsForGood`
3. The last way into an account cannot be ended: the page says so → `LoginDeskTests.NeverTheLastWay`
4. Without the sign-in of the admin page nobody reaches any of it → `LoginDeskTests.OnlyForAdmins`

**Must-hold:** 1, 3, 4

**Notes:** A short guide on the page: how support tells the owner from a thief (first login of the account, receipts of purchases, the day the account began), and that in doubt nothing is ended. Strict review (R11). Also one line in the tests of T-150: three kept logins, `LinkWaitsUntilMs` names the day on which all but one have run out.

**From T-118:** 0034 still has the old lock line; harmless behind 0033 in one change, alone it could end in a deadlock. Migrate at a quiet hour: 0033 waits up to 35 s for its lock.
