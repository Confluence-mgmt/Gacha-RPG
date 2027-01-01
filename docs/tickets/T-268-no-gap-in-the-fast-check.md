## T-268 No gap in the fast check

**User:** I never meet a fault that one of our tests could have seen but did not look at

**Lane:** serial

**Read:** This file, `.github/workflows/check.yml`, `scripts/check.d/69-poses.sh` (how a part fetches its few small pictures), `scripts/merge-group.sh`, R117, R118, R120

**Borrows:** Our own scripts. A skipped test that counts as red in CI, and checks before the long check, are the usual practice

**Owns:** `scripts/check.d/`, `scripts/merge-group.sh`, `scripts/merge-pr.sh` and their tests, `scripts/lint_project.py` and its tests

**Stays out of:** `client/Dotnet/Tests/UnityJobTests.cs` (only run here, T-269 changes it), what the game shows, every limit of a test, `client.yml`, `phone.yml`, `robot.yml`

**Blocked by:** none

**Done when:**
1. On GitHub a skipped test turns its part red, unless it stands on a short list with its reason. Found on 1 January 2027: 20 tests are skipped without a word because Git LFS brings no pictures, among them `KitTests.ThePicturesKeepTheTiers` and `KitTests.NoPlateIsBrighterThanItsColorSays`
2. The pictures these tests need are fetched in the one part that needs them, few and small, and kept between runs, so that the monthly amount of Git LFS is not used up. The ticket says how many megabytes a run takes
3. Before a merge train asks for its long check it joins all its branches here and runs what fails most often in a join, in under three minutes: lint, hygiene, `UnityJobTests`, `EachAssemblyUsesOnlyWhatItMay`, `NoTestGoesAroundIt`, `EveryFolderHasAMeta`. Red stops the train at once and names the test
4. Main can move while a train is checked (a half of an older train did it on 1 January 2027): a train that is stopped takes its halves and their pull requests with it
5. The lint knows the rule for float sums in `AGENTS.md` (Unity's Mono keeps middle results more exact): it names a comparison of an unrounded float sum in logic, and no healthy line of today's code
6. The full check takes no longer than before, measured on two runs each

**Must-hold:** none

**Notes:** Nothing is downloaded but our own pictures. No new tool, no new action.
