## T-269 Unity's run is whole again and quick

**User:** The app does not crash when I summon, and nothing that only Unity can see reaches me unseen

**Lane:** serial

**Read:** This file, `client/ci/unity-tests.sh`, `client/ci/pictures.py`, `client/Dotnet/Tests/UnityJobTests.cs`, `AGENTS.md` (float sums in Unity's Mono), the logs of the runs 53098679432 (6114ce3c, green), 53124614302 (9aa3f191), 53144817603 (5a811b34) and 53160447976 (8e2a4181)

**Borrows:** Our own scripts. A test runner that names what it did not run is the usual practice

**Owns:** `client/ci/unity-tests.sh`, `client/ci/pictures.py` and their tests, `client/Dotnet/Tests/UnityJobTests.cs` (the list), `client/Assets/Game/SummonScreens/`, `client/Assets/Game/Impact/Tests/`

**Stays out of:** the look of an Arts (T-264), every limit of a test, `client.yml` but for its time limits with a reason

**Blocked by:** none

**Done when:**
1. `PlayMode-Game.SummonScreens.Tests` ends with 139 (a crash of Unity inside `DoRenderLoop_Internal`, called once within itself) in both runs since 5a811b34 and was whole at 9aa3f191. The cause is found from the code between the two, and said in one sentence: can it happen in the app, or only in the test. If it can happen in the app, it is repaired there, and a test holds it
2. `PlayMode-Game.Impact.Tests` is cut off after 240 s four times over, 17 minutes for nothing, and all after `ImpactTests.CutInQueue` never ran: since 5a811b34, before that it was whole. What only counts and needs no Unity runs in the fast check only (the list in `UnityJobTests`, no test lost); what needs Unity runs here in at most half its limit
3. A call that is slow and not hanging is not started again four times: two times cut off at work is red at once, and the run goes on with the next suite
4. A crash names the last test that began and shows the first frames of its stack
5. The last lines of a run name every suite that did not run to its end and how many tests passed of how many there are. On 1 January 2027 the orchestrator read "one red" from a run in which two suites had not finished
6. The whole run stays below 60 minutes, by the times of the runs above, so that the pictures are always measured (at 8e2a4181 the run was cut off at 75 minutes and measured none)

**Must-hold:** none

**Notes:** Unity runs only on main (R53), so the proof comes after the merge. Read the code for compile faults with Unity's own libraries as T-254 did.
