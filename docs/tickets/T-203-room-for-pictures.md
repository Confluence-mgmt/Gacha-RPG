## T-203 Room for new pictures in the Unity run

**User:** Every new page is looked at in the real engine before it reaches me

**Lane:** parallel

**Read:** This file, `client/ci/unity-tests.sh`, ruling R33

**Borrows:** `client/Assets/Game/UiKit/Tests/Captures.cs`, small changes there are fine: T-195 does not touch that file

**Owns:** `client/ci/unity-tests.sh`, `client/Dotnet/Tests/UnityTestsScriptTests.cs`

**Stays out of:** the pages themselves, the two limits (1078 s in all, 420 s a call)

**Blocked by:** T-181

**Done when:**
1. The log says where the seconds of a picture go: start, first screen, each size, the gallery
2. There is room for 20 more screens within the same limits → `UnityTestsScriptTests.NoPictureIsLeftOut`
3. The prices in the test are measured ones, with the run beside them
4. No picture that main has today is gone, and `arena-teams` is back

**Must-hold:** 2, 4

**Notes:** On 28 December four tickets hit the limit at once and had to throw old pictures out.

**Waiting for room (28 December):** `arena-teams` (left main with T-187), `room-search`, `room-borrowed` (T-191), `help`, `options-large` (T-195), `first-free`, `first-lesson`, `first-level`, `first-starter`, `first-team` (T-189). Nobody swaps an old picture for a new one: that thins out a check, and only the person decides it.
