Mode: here
Heartbeat: 2027-01-01T21:08Z | T-271 is in review
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`), up to eight agents: the person, 27 December, "we can spin up more agents, work on more tasks", as long as correctness and quality hold.

## Now

- **New here? Read `docs/HANDOFF.md` first.** It has the state, the order of work, the reasons and the traps (29 December).
- 225 of 261 tickets are merged. No phase is closed: every finish line needs a phone (T-008, T-009).
- R102: up to 15 pull requests. What is approved goes into main first. Art: R115, R116; the frame is R89.
- Cap for one run: 60 merged tickets or 300 turns

## Agents at work

The person's playtest of 1 January leads (R117). Ticket files from T-254 on lie on their branches; their lines come into the index when they are merged.

| Work | Pull request | State |
|---|---|---|
| T-254 a robot plays the real app, film and sound | tools merged (389), 403 reads the last page of the session (reviewer gtCLLaJRw9UJzQdqH) | builder ghTfmweVCHNvvoqCY plays run 53183689940 (b51a2fd7): first swipe, then fifteen minutes; crash hunt at the summon |
| T-264 an Arts looks finished, and the line uses the stage | 385 at 22aebb89. Two blind judges: better in all six pairs, 6.5 and 6.0, goal 7. Step A (places with weapons, leftovers) goes in, step B (the actor has the stage, one ability after the other, closer camera) is a second pull request | local worker, then a reviewer |
| T-271 the town and the length of a summon | 404 at 6fd62412: eleven new heroes 36 s -> 11 s. Reviewer konH5nsuMPmCFn9zS; samples must show heroes who exist | builder jaGeXuWLAphtVBx7a |
| T-270 the first swipe of a fight | merged (399, second part 402); a third, small part is being built | builder gh2ckLd7XJti15bCB, reviewer j99ZV9HCYV4Kf8Jgb |
| T-269 Unity's run is whole again and quick | merged (396, b0ff3a15). To prove in the next Unity run on main: summon suite without 139, Impact under 120 s, PlayMode-Together green, no suite "NOT to its end", under 60 minutes | nobody; the orchestrator reads the run |
| T-263 Kaeda's paintings for True Arts and Super Arts | 400 opens the tool for 2 dollars (R121), round two: pin the briefs; nothing bought before the reviewer's yes | builder gVR7Z6FKAjMAi2uBk, reviewer hCMyyQzHkkaJ1DWni |
| T-145 (344), T-231 (346), T-232 (354) | | finished, no review yet, do not merge before the slice passes |
| To write: T-261 painted item pictures in the style of horn and vial; T-262 a look of her own for Veska (u03: four blind judges' answers name a known character), shown to the person before it goes in; T-263 paintings for True and Super cut-ins and Halden's raised hand | | after T-260, one buys at a time |

Freeze of a fight (endless loop in Unity when numbers stacked): repaired, proved by Unity run 53124614302 (331 of 331). Three other play mode tests were red there: repaired and proved by Unity run 53144817603. That run found a real dead end in the Arts lesson (cut-in and lesson held the time against each other, since T-258): repaired by PR 388 and proved by Unity run 53160447976. Lesson: a test without Unity must join ImpactShow with the overlay (LessonCutInTests). A server test stood still once (PlayerNameTests.ExportAndDeletion): cause not found in 1,200 runs; StoodWatch (PR 387) says where the next one stands. Unity keeps the middle of a float sum more exact than a field: cast to `(float)` and bound each loop that compares sums. To write: a lint for it, and the layout check before a merge train starts.

Not started before the slice passes: T-141, T-148, T-149, T-196, T-226, T-248.
Cloud sessions cannot message the orchestrator: list ALL of them (`list_sessions`, children, limit 60) and read the last result with a limit of 60; with 1 it comes back empty. The person played `a5891a12` (phone run 53084123992, server run 53084125933).

## Order into main

See `docs/HANDOFF.md`, part 3, then `docs/ROADMAP.md`.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-270 (up to T-269 are given, see above) |
| Ruling | R121 |
| Migration | 0053 (0051 T-231, 0052 T-232, 0048 T-191, 0047 T-192, 0046 T-074, 0045 T-071, 0044 T-115, 0043 T-109, 0042 T-070, 0041 T-112, 0040 T-144, 0039 T-111, 0038 T-110, 0036 is T-108, 0037 is kept for T-177, 0035 is T-175, 0033 is T-118, 0034 is T-168, 0031 is T-174, 0024 is T-104, 0026 is T-105, 0029 is T-164, 0030 is T-148; 0027 and 0028 are on main) |

## Waiting

| Ticket | Waiting on |
|---|---|
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |

## Numbers

| Tickets merged | Bugs found after a merge |
|---|---|
| 222 | The first three, all in Unity: `docs/archive/handoff-2026-12-27.md`, part 4 |

## For the person's report

fal.ai: the person saved the key again on 1 January, and it works: 35.61 dollars of credit read, about .45 spent since. One branch buys at a time.
