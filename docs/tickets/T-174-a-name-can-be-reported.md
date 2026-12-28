## T-174 A bad name can be reported

**User:** I report a name that insults me, and support looks at it

**Lane:** serial

**Read:** `docs/tickets/T-164-player-names-server.md`, `server/Game.Server/PlayerNames/README.md`, `docs/STRICT-MODE.md`, ruling R11

**Borrows:** The way of blocking a player and the admin page "Names and reports" that we have

**Owns:** `server/Game.Server/PlayerNames/` `server/Game.Server/Admin/NameDesk.cs` `server/Game.Server/Admin/Pages/Names.cshtml` `shared/Game.Contracts/NameReports/`

**Stays out of:** the screen for choosing a name (T-165), chat, any automatic punishment

**Blocked by:** T-164

**Done when:**
1. A player reports the name of another one from every place that shows it; the second report of the same name by the same player changes nothing → `NameReportTests.OnceEach`
2. Reports have a limit a day, and nobody learns who reported → `NameReportTests.LimitAndSilence`
3. Support sees open reports, the most reported first, and takes the name away or closes the report; both are logged → `NameReportTests.TheDesk`
4. Export and deletion know the reports → `NameReportTests.ExportAndDeletion`

**Must-hold:** 1, 4

**Notes:** Must be there before the first real player from outside. Strict review (R11). The stores ask for a way to report what players write.

From the reviews of T-164: names that pretend in other languages ("Spieler", "Soporte") and telephone numbers written in letters are not caught by the filter; they are for this ticket.

**From the attacker's review (PR 186, 28 December), for the follow-up after the merge, first two before real players:** 1. `NameReports.OpenAsync`: 100 names with 2 reporters each push a bad name with one report off the page (about 20 accounts can do that in a day through the raid ranking): also show the oldest, or a second page, and the total. 2. Tests for breaks nobody noticed: `FindInGuildAsync` (hidden asker, hidden invitation, plain member and invited, expired invitation, wait after leaving), `CloseAsync` closing also the report about the newer name, the hidden `report` field in `Names.cshtml`, job counting from the report instead of the closing, wrong id in the admin log, only one of two raid rankings searched. 3. Going back to an older server refuses every deletion and export (`PlayerTables`): note it for the way back.
