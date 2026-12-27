## T-151 The check runs in more parts

**User:** Changes reach the game faster

**Lane:** parallel

**Read:** This file is enough. The four parts of the GitHub check took 11 to 14 of the 15 minutes they may take, and PR 130 went over. The time limit stays; the work is cut finer.

**Borrows:** nothing

**Owns:** `scripts/check.sh`, `scripts/slowest.py`, `scripts/check.d/lib.sh`, `scripts/check.d/15-scripts.sh`, `scripts/check.d/40-server.sh`, `scripts/check.d/50-client.sh`, `scripts/tests/test_check_parts.py`, `.github/workflows/check.yml`

**Stays out of:** every test of the game, `.github/workflows/client.yml`

**Blocked by:** none

**Done when:**
1. Every step is in at least one part that GitHub runs → `test_every_step_is_in_a_part_of_github`
2. The last part of a cut step runs exactly what the others leave, so no test is in neither → `test_the_last_part_is_what_the_others_leave`
3. No part takes more than 10 minutes on GitHub

**Must-hold:** 1, 2
