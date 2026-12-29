## T-238 The robot checks the balances, a lost line and the way out

**User:** I never lose anything, and I never get stuck on a page

**Lane:** serial

**Read:** This file, `docs/playtest/first-week.md`, the review of T-213 (pull request 301)

**Borrows:** The robot of T-213 as it is

**Owns:** `client/Dotnet/RealServer/`

**Stays out of:** prices, rewards, the server

**Blocked by:** T-213, T-235

**Done when:**
1. The robot reads the balances before and after each reward, purchase and refill and compares them with what the page promised -> `ThePageKeepsItsPromise` (a reward given twice, a wrong currency and energy below zero turn it red)
2. It loses the line on each kind of page, taps Retry and gets on; nothing is paid or given twice -> `ALostLineCostsNothing`
3. Every page has a visible way out, not only the back gesture; exceptions have a reason -> `EveryPageHasAWayOut`
4. It opens the Arena fight that was cut off (OpenFightPopUp)

**Must-hold:** 1, 2, 3

**Notes:** Also small and left over from T-235: a test for the order in which element books are dealt.
