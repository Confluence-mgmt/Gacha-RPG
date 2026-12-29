## T-229 The server's check has room again

**User:** The check of the server never stops for lack of time, and leaves nothing out

**Lane:** parallel

**Read:** This file, T-209, `scripts/check.d/times.txt`, `scripts/setup.sh`

**Borrows:** The cut into parts of T-205 and the way of T-209

**Owns:** `.github/workflows/check.yml`, `scripts/check.d/40-server.sh`, `scripts/check.d/times.txt`, `scripts/tests/test_check_parts.py`, `scripts/setup.sh`, `server/install-postgres.sh`, `scripts/check.sh` (its list of parts)

**Stays out of:** every time limit, what a test looks at

**Blocked by:** T-209

**Done when:**
1. Each server test runs in exactly one part, and a new one falls into a part by itself → `test_check_parts.py`
2. Each part of the server stays under 360 s of tests on the slowest machine seen, so that a slow set-up of nine minutes still fits into the 15 → report with the numbers of named runs
3. The set-up is quicker and steadier: installs only what a part needs (a client part needs no database), without upgrades and restarts of the machine that nobody asked for. Every download is still held to its version and checksum → `test_check_parts.py`
4. The 15 minutes and the read-only rights stay as they are

**Must-hold:** 1

**Notes:** Job 162001873508 on 28 December: the set-up took from 20:12 to 20:21, then `server-6` was cut off by the limit after six minutes. The same part took 574 s on another day. Running it again is not a fix.
