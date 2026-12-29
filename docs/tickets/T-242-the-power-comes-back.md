## T-242 After a lost line the team's power comes back

**User:** When the line was gone for a moment and I press Retry, my team's strength is shown again

**Lane:** serial

**Read:** This file, `docs/MUST-HOLD.md`, `client/Assets/Game/Units/Logic/TeamPower.cs`, the robot's exception for the missing sentence "Power" (T-238, `client/Dotnet/RealServer/`)

**Borrows:** How the other parts of the page ask again after "No connection"

**Owns:** `client/Assets/Game/Units/`, `client/Assets/Game/Equip/`, `client/Dotnet/RealServer/`

**Stays out of:** the server, how power is counted

**Blocked by:** T-206, T-218, T-225, T-238

**Done when:**
1. `TeamPower.AskAsync` lost its answer, Retry is pressed, and the number stands there again without leaving the page, on Units and on Equip -> `ThePowerComesBackAfterRetry`
2. The robot's exception for the one missing sentence is taken out, and its walk with a lost line is green without it -> `ALostLineLosesNothing`

**Must-hold:** 1, 2

**Notes:** Found by the robot of T-238 on 29 December. No wrong number is ever shown today; opening the page again brings it back.
