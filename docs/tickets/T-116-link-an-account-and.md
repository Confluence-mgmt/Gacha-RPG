## T-116 Link an account and get it back on a new phone: server

**User:** When my phone is lost, I sign in on a new one and everything is there

**Lane:** serial

**Read:** `docs/PURCHASES_AND_LINKING.md` 3.6; `server/Game.Server/Accounts/`; `server/README.md` (lock order); `server/Game.Server/Privacy/README.md` ("For later"); spec 18.3, 18.4

**Borrows:** OpenID Connect as Apple and Google describe it; Microsoft's `Microsoft.IdentityModel.JsonWebTokens` (8.26.0 seen on 27 Dec 2026)

**Owns:** `server/Game.Server/Linking/`, `server/Game.Server.Tests/Linking/`, `shared/Game.Contracts/Linking/`, `server/Game.Server/Migrations/0025_links.sql`, `docs/decisions/<number>-linking.md`

**Stays out of:** the case that the login has another account (T-117), deletion (T-118), the app

**Blocked by:** none

**Done when:**
1. A token passes only with the right signature, sender, receiver, time and our one-time number; each forgery is refused → `LinkTokenTests.RefusesEveryForgery`
2. The one-time number works once and for a short time → `LinkTokenTests.NumberWorksOnce`
3. Keys of Apple and Google are fetched anew when they change; when the provider is down, linking says so and playing goes on → `LinkTokenTests.KeysChange`
4. One login leads to one account, and one account has at most one login of each provider, also when two phones link at once → `LinkTests.OneToOneInARace`
5. On a new phone the sign-in gives a secret of its own; the account and all it has are there → `LinkTests.NewPhoneSameAccount`
6. The other phones get a message, and any phone can sign out the others: their sessions end at once → `LinkTests.LocksTheLostPhone`
7. The last way in cannot be removed → `LinkTests.NeverTheLastWayIn`
8. Under 13 no link; the stricter age of account and phone counts → `LinkTests.AgeCounts`
9. Kept are provider and user number, nothing else; no token, name or email in a table, answer or log → `LinkTests.KeepsOnlyTheNumber`
10. Trying many logins is slowed down; the answer does not tell a stranger whether an account exists before the login is proven → `LinkTests.TellsStrangersNothing`

**Must-hold:** 1, 2, 4

**Notes:** Tests use a login provider of our own on 127.0.0.1 with keys made at run time. No account yet for a proven login: the call says "none", and the app goes on as a guest. Tables join `AddPlayerTables`. A few lines in `Accounts/`. Strict review (R11), attack tests only against 127.0.0.1.
