## T-167 The check is short again

**User:** Finished work reaches the main version sooner

**Lane:** serial

**Read:** `scripts/check.d/README.md` if there, `scripts/check.d/lib.sh`, `.github/workflows/check.yml`, `scripts/slowest.py`, `scripts/tests/test_check_parts.py`, T-151 and T-154 with their reports (PR 152, 160)

**Borrows:** The list of slowest tests that each part prints

**Owns:** `.github/workflows/check.yml`, `scripts/check.sh` (the lines that name the parts), `scripts/check.d/`, `scripts/tests/test_check_parts.py`, `client/Assets/Game/Impact/Tests/Logic/`, `client/Dotnet/Tests/UnityJobTests.cs`

**Stays out of:** what a test proves: no test is skipped, no limit widened, no case or seed dropped without a proof that another catches the same break

**Blocked by:** T-029

**Done when:**
1. Each part ends on GitHub within 9 minutes, measured on three runs written into the report → `test_each_part_has_room`, which compares the last printed times with the limit of the job
2. The measuring of whole fights (`OneLimitForTheWholeScreen`, 213 s) works out a fight once and looks at it in several ways, or runs in parallel; the breaks it caught before are all still caught, listed in the report → `ImpactTests.OneLimitForTheWholeScreen`
3. A new test folder can never be left out by a split → `test_no_test_is_left_out`
4. `ran` in the parts rules and tools is guarded as in the app and the server parts → `test_a_red_run_makes_the_part_red`
5. The install of Unity is asked with `-fsSL`, and 408 is asked again → `UnityJobTests.AsksWithTheRightSigns`
6. Five gaps from the review of T-029 are closed: the white of a cut-in over the whole field (R87), the gate's "no" for the dark on the way and the overlay, `Keep` for target and dark and `Drop` at the end, the end of the core as .5 (R91), "alone" for a leaving cut-in → `LightLimitsTests.TheGapsOfT029`

**Must-hold:** 3, 4

**Notes:** On 27 December 2026 server-2 took 10:47, server-1 9:57, client-2 about 12 of 15 minutes with T-029. GitHub's machines for a public repo cost nothing, so one more part is allowed.
