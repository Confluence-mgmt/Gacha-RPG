## T-165 Choosing a name: screen

**User:** I choose my name, see it at the top and can change it later

**Lane:** serial

**Read:** `docs/tickets/T-164-player-names-server.md`, `client/Assets/Game/Menu/Logic/TopBar.cs`, the player page of the menu, how a guild gets its name

**Borrows:** The field and the refusals of the guild's name

**Owns:** `client/Assets/Game/PlayerNameScreen/`, `client/Assets/Game/Menu/Logic/TopBar.cs`, `strings/text/player_name.en.json`

**Stays out of:** `server/`, the pages of friends, guild, raid and arena beyond showing the name that comes with the answer

**Blocked by:** T-164, T-136

**Done when:**
1. The upper bar shows the name; without one it shows "Player" and the number, never an empty plate → `PlayerNameScreenTests.ThePlateIsNeverEmpty`
2. The player page opens the field, says the rule and the day of the next change → `PlayerNameScreenTests.SaysTheRule`
3. Each refusal of the server is told in plain words and the typed name stays in the field → `PlayerNameScreenTests.ARefusalKeepsTheWords`
4. A name of 12 wide letters fits everywhere it is shown, on all three phone sizes → `PlayerNameScreenTests.TheWidestNameFits`
5. Signs that style or steer text are shown as plain letters → `PlayerNameScreenTests.ANameIsOnlyText`
6. A child's account sees no field → `PlayerNameScreenTests.ChildrenSeeNoField`

**Must-hold:** 3, 5

**Notes:** The first opening of the game must not be held up by this: the name is offered on the player page and never asked for before the first fight.

**From the last strict review of T-164:** the mail after support took a name away has the reason `Admin.NameReset` and shows as "A gift from us" (`Menu/Logic/Things.cs:46`): it needs a text of its own, `home.gift.admin_namereset`, for guilds too. Names belong also on the account card and on the pages of a room; the old comments "no names yet" go.

New refusal of T-164 that needs a text: `player_names_too_many_digits` (at most 5 digits in a name, so that nobody spreads a telephone number).

**From the review (PR 188, 28 December), for the follow-up together with the report button of T-174:** 1. While names are switched off, a child sees the grey "Choose a name" and the rule: `PlayerNameService.NowAsync` must ask the age before the switch. 2. Run one steering name through `Everywhere` in `ANameIsOnlyText`; tests for the digits in the second line, the UTC day in another time zone, half a sign when cut. 3. Close while Save is on its way: a refusal is not told. 4. The Arena shows a name without its digits. 5. A server without `GetMyName` fails the whole loading: the server goes out before the app. 6. Report button: friend and guild windows have room (at most four choices); raid rows, Arena rows and seats have no window yet.
