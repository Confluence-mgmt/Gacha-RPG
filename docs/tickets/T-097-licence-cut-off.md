## T-097 The Unity licence always comes back

**User:** The app tests go on by themselves, also after somebody stopped a run in the middle

**Lane:** parallel

**Read:** This file, `client/ci/licence.sh`, `client/ci/sign_in.py`, `client/ci/unity-tests.sh`, `.github/workflows/client.yml` (steps for the licence), rulings R32 and R53

**Borrows:** T-073, PR 123 (how `unity-tests.sh` ends its Unity when it is cut off)

**Owns:** `client/ci/licence.sh` `client/Dotnet/Tests/UnityJobTests.cs` `client/Dotnet/Tests/UnityTestsScriptTests.cs`

**Stays out of:** `client/Assets/`, the serial and how it is masked

**Blocked by:** T-073

**Done when:**
1. A cancel in the middle of the sign-in leaves no licence taken: the return first ends any Unity still running from the sign-in, waits for it, then gives back. Red before, with a pretend Unity, a sign-in of 16 s, a return of 2 s and GitHub's timing (INT, TERM after 7.5 s, the end after 2.5 s more) → `UnityJobTests.ACancelledSignInIsGivenBack`
2. Pictures left out because the time is over turn the run red by themselves, without a test that hangs → `UnityTestsScriptTests.LeftOutPicturesAreRed`
3. When `NoUnityLivesOnWhenTheStepIsCutOff` fails, it fails within a minute: the leftover ends before its output is read → `UnityTestsScriptTests.NoUnityLivesOnWhenTheStepIsCutOff`
4. The serial is in no output, also after a cut-off → `UnityJobTests.TheSerialIsNeverPrinted`

**Must-hold:** 1, 4

**Notes:** Found in the review of PR 123, was there before. Until it is done nobody cancels a client run on GitHub. Merges only after PR 123.
