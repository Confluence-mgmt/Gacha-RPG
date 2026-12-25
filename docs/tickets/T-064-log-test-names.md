## T-064 The log test only asks for names that Unity can print

**User:** nothing to see. A long test name in the server no longer stops the work of others

**Lane:** parallel

**Read:** This file is enough

**Borrows:** nothing new

**Owns:** `client/Dotnet/Tests/PublicLogTests.cs`

**Stays out of:** `client/ci/redact.py`: the filter itself does not change

**Blocked by:** none

**Done when:**
1. The names come from the tests under `client/Assets`, the only ones Unity runs, plus long fixed ones that keep the test strict → `PublicLogTests.ShowsWhatIsWrong`

**Must-hold:** 1

**Notes:** PR 40, written by the orchestrator, so somebody else reviews it. Found on T-018: `ASkillGivenBackOnAFallIsReadyInTheNextTick` was taken for random text.
