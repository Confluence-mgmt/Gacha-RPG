## T-125 The web page for deleting an account

**User:** I can ask for deletion although I no longer have the app

**Lane:** serial

**Read:** `server/Game.Server/Privacy/README.md`; Google's page on deletion; `docs/FOR_THE_LAWYER.md`

**Borrows:** Google's list of what the page must say

**Owns:** `server/Game.Server/DeletionWeb/`, `server/Game.Server.Tests/DeletionWeb/`

**Stays out of:** other web pages

**Blocked by:** T-118, T-124, T-009, a web address, the lawyer's text

**Done when:**
1. A linked player proves who it is by sign-in and starts the same deletion as in the app → `DeletionWebTests.SameAsInTheApp`
2. A guest without a link learns what is possible with the player number and through support; nobody can delete somebody else's account → `DeletionWebTests.NobodyElse`
3. The page says what is deleted, what is kept and for how long → `DeletionWebTests.SaysWhatIsKept`
4. It works without scripts of others and sets no cookie that needs consent → `DeletionWebTests.NothingForeign`

**Must-hold:** 1, 2, 4

**Notes:** Strict review (R11).
