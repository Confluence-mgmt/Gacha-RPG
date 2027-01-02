## T-153 A word while the line is lost in a fight together

**User:** Sees why a fight together stands still, and that it goes on

**Lane:** serial

**Read:** This file is enough. In a fight together the server leads. When the line breaks, the field stands still and says nothing (found in the review of PR 149, T-082).

**Borrows:** T-082, T-083

**Owns:** `client/Assets/Game/BattleOverlay/`, `client/Assets/Game/BattleView/`, `client/Assets/Game/RoomScreens/Logic/ServerFight.cs`, `strings/text/rooms.en.json`

**Stays out of:** the server, the sim, fights alone

**Blocked by:** T-082, T-134, T-135, T-137, T-180, T-191, T-193, T-198, T-207, T-214, T-221, T-224, T-230, T-236, T-241, T-248, T-252, T-258, T-274, T-261, T-285
**Done when:**
1. `IFightSource` says whether the line is lost; a fight alone never says so → `LostLineTests.AloneNeverLost`
2. After one second without a line a short, calm word stands over the field and goes when the line is back; it does not cover the units and does not flash → `LostLineTests.ComesAndGoes`
3. Buttons that could not reach the server look waiting, no tap is played late → `LostLineTests.NoLateTap`

- From the review of T-207: an app restarted after the server saved the end of a fight together seems to show no result window, though the loot is given. Look, and show it → a test on the real server. And a server test whose fight ends between two messages (`TellSteps` in `LiveRoom.Over`); today only luck notices it missing

**Must-hold:** 3

**From the repair of the first frame (PR 156):** a display that skips ticks in the middle of an Arts misses those hits, so the sum at its end is too small: read the hits of skipped ticks for the sum, without drawing them. After the glass changed, the boss panel begins anew (rules shown again, bar runs down from full, orbs flash): keep what it knew. Tests that are missing (review of PR 156): no `Hits/` group is on that is not in `Shown` (Numbers.cs:189, 252); the glass changes under a resting finger (Overlay.cs:139, 198).
