## T-205 The server's check has room again

**User:** Finished work goes in at once and does not stop at a clock

**Lane:** parallel

**Read:** This file, `docs/tickets/T-151*.md`, `docs/tickets/T-167*.md`, `scripts/tests/test_check_parts.py`

**Borrows:** The cutting into parts of T-151

**Owns:** `scripts/check.sh`, `scripts/check.d/40-server.sh`, `scripts/check.d/times.txt`, `scripts/tests/test_check_parts.py`, `.github/workflows/check.yml`

**Stays out of:** the tests themselves, every limit of time

**Blocked by:** none

**Done when:**
1. The server's tests run in more parts side by side, cut by measured time, the longest near 400 s and none over 480 s on GitHub → `test_check_parts.py`
2. Every test runs in exactly one part; a new folder falls into a part by itself, and a test proves both → `test_check_parts.py`
3. No limit is raised (15 minutes a part, 540 s for `times.txt`), no test leaves the check
4. The report names what made `server-4` grow from about 450 s to over 890 s: more tests, or slower machines

**Must-hold:** 2, 3

**Notes:** On 28 December `server-4` stopped at the limit of 15 minutes twice (jobs 161843821484 and 161860104643) with all 1,724 and 1,735 tests passed.
