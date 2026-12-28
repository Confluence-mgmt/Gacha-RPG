## T-209 The app's check has room again

**User:** The check of the app never stops for lack of time, and leaves nothing out

**Lane:** parallel

**Read:** This file, `docs/tickets/T-205*.md`, `scripts/check.d/50-client.sh`, `scripts/check.d/times.txt`

**Borrows:** The cut into parts of T-205

**Owns:** `scripts/check.d/50-client.sh`, `scripts/check.d/times.txt`, `scripts/tests/test_check_parts.py`, `scripts/check.sh`, `.github/workflows/check.yml`, `client/Dotnet/Tests/LargeTextTests.cs`, `client/Dotnet/Tests/ShapeTests.cs`, `client/Dotnet/Tests/EveryPage.cs`, `client/Dotnet/Tests/StandIns.cs`

**Stays out of:** every time limit, `client/ci`, the pages themselves

**Blocked by:** T-205

**Done when:**
1. Every test of `client/Dotnet` runs in exactly one part, and a new one falls into a part by itself → `test_check_parts.py`
2. Every part of the app's check stays under 480 s on the slowest machine seen, with room for the pages that wait. `client-3` took 831 s of 900 on 28 December (job 161912319825)
3. The dearest tests are measured and named, and made cheaper where they do the same work twice. Nothing is checked less: same pages, same sizes, same text sizes
4. A test holds the 15 minutes of each part and the read-only rights of the check to their exact values → `test_check_parts.py`
5. `times.txt` holds measured seconds of named runs

**Must-hold:** 1, 3

**Notes:** Taken out of T-206, because it became urgent.
