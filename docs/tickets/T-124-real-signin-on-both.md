## T-124 Real sign-in on both platforms

**User:** Apple's and Google's sign-in work on real phones, also from iPhone to Android

**Lane:** serial

**Read:** T-116 to T-120; the makers' pages on set-up

**Borrows:** Apple's web flow for other devices; Google's Credential Manager

**Owns:** `server/Game.Server/LinkingWeb/`, `server/Game.Server.Tests/LinkingWeb/`, `docs/stores/sign-in.md`

**Stays out of:** the rules of linking

**Blocked by:** T-118, T-119, T-120, T-008, T-009, the founder's Apple and Google accounts, T-150, T-168

**Done when:**
1. On real phones: link, lose the phone, sign in on a new one, two accounts, sign out the lost phone; recorded with pictures → `RealSignInTests.TokensOfBothPass`
2. Apple on Android works through the web, and its return address accepts only our own requests → `LinkingWebTests.OnlyOurRequests`
3. Deleting really ends the link in Apple's list of apps → `RealSignInTests.LinkIsGone`
4. Google shows the name of the game when signing in, after its check of the brand → `RealSignInTests.ConfigurationIsComplete`

**Must-hold:** 1, 2, 4

**Notes:** The name of the game must be fixed before Google checks the brand. Strict review (R11).

**From the review of T-118:** ending a link at Google needs an access or refresh token, sign-in gives only an ID token: another flow, or by hand. For subscriptions Apple wants an "at once" option beside a later date; "at once" through support (R94) has no button yet.
