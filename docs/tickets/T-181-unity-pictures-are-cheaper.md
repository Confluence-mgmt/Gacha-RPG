## T-181 The pictures of the Unity run cost less time

**User:** Every new screen is still looked at in the real engine before it ships

**Lane:** serial

**Read:** This file, `client/ci/pictures.py`, `client/ci/unity-tests.sh`, `.github/workflows/client.yml`, `tools/unity/` if it is there, `docs/LESSONS.md`

**Borrows:** The guard that adds up the times of the pictures

**Owns:** `client/ci/`, `client/Dotnet/Tests/UnityTestsScriptTests.cs`, `client/Dotnet/Tests/UnityJobTests.cs`

**Stays out of:** the game itself, `scripts/check.d/`, limits of what counts as a picture fault

**Blocked by:** T-115

**Done when:**
1. The same pictures as today, in the same sizes, need at most two thirds of the planned time (1,617 of 1,620 seconds are used up now) → measured in one real Unity run, times in the README
2. No picture of today is lost: the list before and after is the same → `UnityJobTests.NoPictureIsLost`
3. The two money pages of T-115 have their pictures in Unity → the list
4. What a next screen costs, and how much room is left, is printed by the run and stands in the README

**Must-hold:** 2

**Notes:** The run counts per start of the engine, per scene and per size. Look for what is done again for each picture without need (scene loads, waiting for fixed seconds, one start per group, compressing pictures). A longer limit is the last way, and needs a reason. The builder never starts a Unity run by hand: a push does.
