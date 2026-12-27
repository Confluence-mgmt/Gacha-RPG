## T-154 The check guards itself

**User:** A red test can never slip through

**Lane:** parallel

**Read:** This file is enough. Left over from the review of PR 152 (T-151), which cut the check into parts.

**Borrows:** T-151

**Owns:** `client/Dotnet/Tests/UnityTestsScriptTests.cs`, `scripts/check.d/lib.sh`, `scripts/tests/test_check_parts.py`, `scripts/slowest.py`, `client/Dotnet/Tests/UnityJobTests.cs`, `client/ci/install-unity.sh`, `client/README.md`

**Stays out of:** what is tested, the cut itself

**Blocked by:** T-151

**Done when:**
1. With a pretend `dotnet` on the PATH that fails, crashes or finds no test, `scripts/check.sh <part>` ends with 1, for the app and for the server → `test_a_red_run_makes_the_part_red`
2. The pretend `dotnet` records its arguments: each part hands over its own filter and no second one; the workflow has no `exclude`, no `--list`, and its last job asks for the result of the parts → `test_the_workflow_hides_nothing`
3. The list of slow classes never decides: without a .trx file the run keeps its result and says "no timing list" → `test_a_missing_list_changes_nothing`
4. Left over from the review of PR 153, three cases in the tests of the Unity scripts, each red when its line is removed: an unpacker that reads everything and ends with 2 gives code 1 and "could not unpack"; an unpacker that dies (curl 23) is not tried again; a red test assembly stays red when a later one hangs early and heals → `AFullDiskIsNoInstall`, `ADeadUnpackerIsNotTriedAgain`, `ARedOneStaysRedWhenALaterOneHeals`

**Must-hold:** 1
