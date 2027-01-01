# The test team: how we find what a player would find

The person's order of 28 December 2026: "create an internal test flow where u can TEST all the in game systems yourself with a team of testing agents". Finish line: ruling R110. One round after the other until a whole round finds nothing above "small".

## The testers

| Tester | Plays or looks at | Where |
|---|---|---|
| Growth | Units, levels, evolving, awakening, limit break, equipment, summoning | cloud, real server on 127.0.0.1 |
| Fights | Story, giants, raids, rooms for two to four, Arena, results, a break in the middle | cloud, real server |
| Days | A new player's first seven days: missions, gifts, energy, shop with crystals, calendar, events; where nothing is left to do | cloud, real server with its own clock |
| Look | Every page beside the recording: same place, same size, same first glance; empty, plain or unfinished spots | here only, because the recording stays on this machine |
| Feel | How things move and answer: tap, change of page, list, reward, cut-in, hit, win; against the times in `docs/REFERENCE_TOUR.md` | here only |
| Fresh eyes | Blind judges who know nothing: what is this page for, what would you tap, what looks unfinished | anywhere, only our own pictures |

## One round

1. All testers get the same commit. They change nothing and only report.
2. Each find has: page or system, steps, what happens, what a player expects, how bad (**blocks**, **annoys**, **small**), and the smallest repair. No find without steps or a picture.
3. Each system gets a grade from 0 to 10: **works** (no fault), **clear** (understood without help), **feel** (as good as the recording), **look** (as good as the recording). Below 9 is not done.
4. The orchestrator checks each find that blocks, throws out doubles, and makes tickets, worst first. What needs money or the person goes to `QUESTIONS.md`.
5. Repairs go the usual way: test first, independent review, group. Then the same tester looks again, and a fresh one beside it.
6. When the person plays in BlueStacks, their words come first, before every find of the team.

## Rounds

| Round | Commit | State | Finds: blocks, annoys, small | Tickets |
|---|---|---|---|---|
| 2 | `a5891a12`, run 52506875908 | Look done: 6.4 on the pages with a partner (round 1: 5.5); Feel done, by reading: menus 7, fight 6, rewards 7, summon 5, growing 8 | Look: 1, 16, 8. Feel: 0, 8, 8 | T-244 to T-252 |
| 1 | `5c842b94` on, pictures of run 52335204487 | running since 28 December, 19:00 | | |

## What the orchestrator saw first, on 20 pages beside the recording

- Same already: which pages there are, where things stand, the way from page to page, the colors' meaning.
- The fight: plain figures on a grey field (T-212 brings the heroes; enemies and places are missing).
- The town: four icons on the common backdrop, where the recording shows a painted town with houses to tap.
- Chapters, events, missions, raid: one and the same picture in every banner.
- Home: no changing banners, no event card, no round buttons at the left; the figure stands still.
- One backdrop behind nearly every page makes lists restless; the recording keeps the ground dark and quiet behind lists.
- Missions: "Claim all" and "Back" lie over the last row.
- A stage list or shop with few entries leaves half the page empty.

## Round 1, Look (28 December, 19:00)

26 pages beside the recording, average about 5.5 of 10, none at 9. Best: details of the results 8, Home, map, gifts, equipment columns, menu 7. Worst: fight 2, cut-ins 2, town 2, chapters 3, exploring 3. **Most of the gap closes without buying anything:** paintings of all ten heroes, fight grounds, the town and scenes were ours already and unused. Tickets T-214 to T-220, lines 12 and 13 of T-206. What has to be bought: `picture-list.md`.

## Round 1, Feel (28 December, 19:05)

Read from the code against the film, 30 pictures a second; not seen moving. Menus 6, fight 4, rewards 5, summon 5, growing 6. **Order and timing are mostly right; the show is thin:** no energy balls, no loot, numbers all at once, weak shake, flat victory. The film is silent, so sound cannot be compared; ours has 11 sounds for the fight and the portal only. Tickets T-221 to T-223, new lines in T-197, T-206, T-216, T-218, T-219.

## Round 1, Fights and Growth (28 December, 19:20)

Real server, about 1,100 fights and 12,320 summons. **Held:** no wallet fault, nothing paid twice or lost, chances as written, server and phone always agree, no fight without end. **Two blockers:** the giant cannot be fought alone (T-224); every new player gets stuck at 1-10 (T-134). Works 8 to 10 almost everywhere, clear 5 to 9, fun 4 to 6: that is the next work. Tickets T-224, T-225, ruling R111, new lines in T-134, T-141, T-145, T-216, T-223.

## Round 1, Days (28 December, 19:45)

A bot played 30 days on the real server with a moved clock, 15, 60 minutes and everything. Works 7, clear 5, **"I want to come back tomorrow" 3.** The 60 stages are over on day 1 (everything), 2 (60 minutes) or 5 (15 minutes); after that about a crystal a day and little to do; the first awakened hero on day 11, 6 or 4. The same giant blocker as Fights (T-224). Ticket T-226, new lines in T-206 and T-216. **Round 1 is complete: 13 new tickets, 2 blockers.** Round 2 when T-134, T-206, T-214 to T-217 and T-224 to T-226 are in.
