## T-095 Enough crystals for a free player, every month

**User:** A free player earns enough crystals each month to stay interested, and there is always an event

**Lane:** parallel

**Read:** This file, `tools/economy/README.md`, `tools/economy/REPORT.md`, `config/README.md`. The numbers come from the simulator of T-049 and were counted by hand by its reviewer:

- Spec 11.3: a free daily player earns about 220 crystals a month, allowed 200 to 240, and about 600 in the first 30 days
- Shipped: 136 in month 2, 176 in month 3, 418 in month 1. Missing: events (60 a month planned, one event configured) and new story and mail (25 planned, nothing exists yet)
- Two 14-day events a month with 30 crystals each give about 196 to 206. With day 7 of the weekly login track from 2 to 7 crystals: about 216 to 226
- Law 4: every number in `/config`. The dates are examples until the person names real event dates

**Borrows:** T-049, T-055, T-065

**Owns:** `config/events.json` `config/shop.json` `config/missions.json` `config/stages.json` `strings/events.en.json` `tools/economy/REPORT.md` `tools/economy/open-findings.json`

**Stays out of:** `server/`, `client/`, `shared/`, `tools/economy/` apart from the two files above

**Blocked by:** T-049, T-085

**Done when:**
1. Two events a month over the first 90 days, one after the other, each with its own id, shop, line ids and currency, names of our own and stages that drop its currency → `ShippedConfigIsValid`
2. Login track of the week, day 7: 7 crystals. A note says that it stands in for story and mail and comes back down when those exist → `ShippedConfigIsValid`
3. Months 2 and 3 of the free daily player are between 200 and 240, as an average over several start dates; the finding is gone from `open-findings.json` → `FreePlayer`
4. Month 1 moves toward 600 only by gifts that a new account gets once (first steps, story goals), without making the first unit banner free at once; say how far and why → `FreePlayer`
5. `REPORT.md` is written again → `Repeatable`

**Must-hold:** 1

**Notes:** Gold and materials that pile up need new units, which come with the art. Do not invent sinks here.
Numbers of the final T-049 (e49e380): today 438 / 165 / 144 crystals in months 1 to 3. Tried by its builder: two 14-day events in every month plus login week day 7 from 2 to 7 gives 538 / 223 / 218, so month 1 is 2 short of 540; ten crystals more once (start track day 7 from 30 to 40) should close it. Events alone give 517 / 204 / 198. Each event needs its own shop and currency. Repaired findings leave `open-findings.json`, and `REPORT.md` is written again.
From the last review of T-049, small, take them along: a test at the edge of `MostCrystals` (240); the report names things of which fewer than 10 a month come and nobody uses, as information only; README of the simulator: whoever changes what happens after a win on the server changes `Player.Win` too; `config/README.md`: a changed number needs `REPORT.md` written again.
