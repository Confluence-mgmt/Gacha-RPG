## T-153 A word while the line is lost in a fight together

**User:** Sees why a fight together stands still, and that it goes on

**Lane:** serial

**Read:** This file is enough. In a fight together the server leads. When the line breaks, the field stands still and says nothing (found in the review of PR 149, T-082).

**Borrows:** T-082, T-083

**Owns:** `client/Assets/Game/BattleOverlay/`, `client/Assets/Game/BattleView/`, `client/Assets/Game/RoomScreens/Logic/ServerFight.cs`, `strings/text/rooms.en.json`

**Stays out of:** the server, the sim, fights alone

**Blocked by:** T-082, T-134, T-135, T-137

**Done when:**
1. `IFightSource` says whether the line is lost; a fight alone never says so → `LostLineTests.AloneNeverLost`
2. After one second without a line a short, calm word stands over the field and goes when the line is back; it does not cover the units and does not flash → `LostLineTests.ComesAndGoes`
3. Buttons that could not reach the server look waiting, no tap is played late → `LostLineTests.NoLateTap`

**Must-hold:** 3
