## T-073 Unity runs after every change to the app

**User:** Every finished change to the app is tested in the real Unity, without anybody starting it

**Lane:** serial

**Read:** This file, `client/README.md` "The Unity job", `.github/workflows/client.yml`, `client/ci/`, `client/Dotnet/Tests/UnityJobTests.cs`. Rulings that apply:

- R8, R24, R32: Unity on GitHub's machines, only GitHub's own actions, the founder's licence
- R53: The person allowed Unity runs for the whole development on 25 December 2026. The safety rules of R32 stay
- R11: Strict mode: a reviewer who did not write it

**Borrows:** The job of T-006 as it is: sign-in, tests, licence back, `handover.py`

**Owns:** `.github/workflows/client.yml`, `client/ci/`, `client/README.md`, `client/Dotnet/Tests/`

**Stays out of:** `client/Assets/`, `server/`, `sim/`, `shared/`, `config/`

**Blocked by:** T-006

**Done when:**
1. A merge into main that changes something Unity builds from (`client/`, and what `client/ci/link_shared.py` links in) starts one run. A merge that does not, such as server, notes or tickets, starts none → `UnityJobTests.StartsForTheApp`
2. Never for a pull request, another branch or a copy of the repo. One run at a time, none is cut off, and when several merges wait, only the newest one runs → `UnityJobTests` as today, extended
3. Before every run: if the last run ended with a sign-in that Unity refused, the next one does not sign in until a reviewed commit says so. So nothing keeps knocking on a locked account → `UnityJobTests.StopsAfterARefusal`
4. `client/ci/run-number.txt` and the words "at most three attempts" are gone, and `client/README.md` says how it is now
5. `scripts/` can tell the orchestrator the result of the Unity run of a commit in one call: not started, running, green, red, refused → `UnityStateTests`

**From the leak review of T-006, all small, fix them here:**
- `client/ci/handover.py`, `personal`: skip values with fewer than 4 different characters. "00000000" would match Unity's own ids and stop the handover for nothing
- `show`: also hide the values of `personal`, or a file name with one of them stands in the public log
- `ACCOUNT`: add `unityUserId`, `genesisUserId`, `organizationForeignKeys`, `accountId`, `deviceId`, `refreshToken`
- `UnityTestsScriptTests.TheReportsStay`: the red case has to end with 2, as the real Unity does

**Must-hold:** 2, 3

**Notes:** Secrets stay in the steps that need them. A branch cannot run Unity before its merge, because every branch could then read the login. So a red run on main is fixed first, before the next change to the app is merged. Leaving out docs in `client/` is fine if the rule stays simple. Installing Unity took 3.5 of 6.5 minutes in the first run: a cache is fine if it holds nothing but the checked download.
