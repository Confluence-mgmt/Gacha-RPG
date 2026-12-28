## T-175 The button that reports a name

**User:** Who sees a bad name taps it and reports it, and support loses none

**Lane:** parallel

**Read:** This file, the last paragraphs of T-165 and T-174, `client/Assets/Game/Menu/Logic/PlayerNames.cs`

**Borrows:** `INameReportService` (T-174), `PlayerNames` (T-165)

**Owns:** `client/Assets/Game/Menu/`, `client/Assets/Game/MenuPages/`, `client/Assets/Game/RoomScreens/`, `client/Assets/Game/RaidScreens/`, `client/Assets/Game/ArenaScreens/`, `server/Game.Server/PlayerNames/`, `strings/text/report.en.json`

**Stays out of:** `sim/`, the battle screen

**Blocked by:** T-165, T-174

**Done when:**
1. From friends, guild, room, results, raid and Arena a name can be reported in at most three taps; the raw name is sent, not the cleaned one; no button on a nameless player → `NameReportScreenTests.FromEveryPlace`
2. Each refusal code has its text: no name, oneself, too many, not found (the list loads again) → `NameReportScreenTests.EveryRefusalIsTold`
3. A crowd that reports harmless names cannot push a bad one off the desk: the oldest are shown too, or a second page, and the total → `NameReportTests.NothingIsPushedAway`
4. Closed because the name had changed is not "nothing wrong", and a name found fine by mistake comes back to the desk → `NameReportTests.ThreeWaysToClose`
5. While names are switched off, a child sees neither button nor rule → `NameTests.TheAgeComesFirst`
6. The breaks named in T-165 and T-174 that no test noticed are noticed

**Must-hold:** 1, 4

**Notes:** From the reviews of PR 186 and 188, 28 December. Before the first outside player, not before the first Android build.
