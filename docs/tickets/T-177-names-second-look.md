## T-177 A bad name cannot hide

**User:** A name that insults me is seen by support, however many others are reported

**Lane:** parallel

**Read:** `docs/tickets/T-174-a-name-can-be-reported.md` (its last note), `server/Game.Server/PlayerNames/README.md`, `docs/handoff/followups.md` (PR 176), ruling R11

**Borrows:** The admin page "Names and reports" and the word filter that we have

**Owns:** `server/Game.Server/PlayerNames/` `server/Game.Server/Admin/NameDesk.cs` `server/Game.Server/Admin/Pages/Names.cshtml` `server/Game.Server.Tests/PlayerNames/`

**Stays out of:** `client/`, `shared/Game.Contracts/`, any automatic punishment

**Blocked by:** T-174, T-175

**Done when:**
1. A report with one reporter is seen although 100 names with two reporters are open: the page shows the total and also the oldest, or has further pages → `NameReportTests.NothingIsPushedOffThePage`
2. Names that pretend to be support in Spanish, French, German and Portuguese, and telephone numbers written in letters, are refused; harmless words stay allowed → `ReservedNameTests.OtherLanguages`, `ReservedNameTests.NumbersInLetters`
3. Each break that no test noticed in the reviews of T-164 and T-174 has a test → named in the pull request

**Must-hold:** 1, 4

**Notes:** Before the first real player from outside.
