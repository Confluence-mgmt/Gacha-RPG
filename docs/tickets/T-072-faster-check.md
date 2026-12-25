## T-072 The check runs in parts

**User:** nothing to see. Finished work gets into the game in half the time

**Lane:** serial

**Read:** This file, `scripts/check.sh`, `scripts/lib.sh` (`check_state`). Rulings that apply:

- R19: Look the standard way up first and name the source. The built-in answer wins over our own code

**Borrows:** GitHub's `strategy: matrix` and `needs`

**Owns:** `.github/workflows/check.yml` `scripts/check.sh` `scripts/check.d/40-server.sh`

**Stays out of:** everything else

**Blocked by:** none

**Done when:**
1. Every step and every server test still runs, once: the sum of the parts is the number of tests of a whole run → numbers from GitHub's logs in the PR
2. The job `check` is green only if every part is green: a red, a cut off and a left out part make it red → tried on a branch with a red test
3. `scripts/check.sh` without a word does all, as before
4. No part takes more than 8 minutes on GitHub → measured, in the PR

**Must-hold:** 1, 2

**Notes:** On 25 December the check of PR 58 was cut off at 15 minutes with everything green so far. It had grown from 9 to 14 in one evening.
