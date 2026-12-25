Mode: away
Heartbeat: 2026-12-25T22:48Z | T-050: review, R45 closes the hole for every job
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it
- Next up, one per free place: T-073 (after Unity run 2), T-051 (after T-050), T-061 second part (after T-050)
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-006 (Unity run 2 green, 29 of 29. what Unity wrote: PR 67 is replaced by a new branch, three points fixed; its merge starts run 3) | orchestrator | - | claude/T-006-unity-files-2 | ../Gacha-RPG-T-006 |
| T-007 the app starts and logs in | worker | - | claude/T-007-boot | ../Gacha-RPG-T-007 |
| T-068 (PR 57, review of 2221ca1 found a lost connection after a stuck call. Being fixed, then second round) | worker | review-T-068-attack | claude/T-068-limits | ../Gacha-RPG-T-068 |
| T-050 raid rooms (PR 58, review of 0717de0: 1 critical, 1 high, 3 medium. Being fixed, joins main, closes the hole for all jobs at once: R45) | worker | - | claude/T-050-raid-rooms | ../Gacha-RPG-T-050 |
| T-055 part 1 of 4 (PR 64, review of 318ae2f: 8 small findings, being fixed, then my second round) | worker | - | claude/T-055-config | ../Gacha-RPG-T-055 |
| T-055 part 2: story, unlocks, first session, built on part 1 | worker | - | claude/T-055-story | ../Gacha-RPG-T-055-story |
| T-067 a battle uses everything, built on T-055 part 1 | worker | - | claude/T-067-battle-wiring | ../Gacha-RPG-T-067 |
| T-061 weekly raid, first part: only the pure rules | worker | - | claude/T-061-weekly-raid | ../Gacha-RPG-T-061 |
| T-063 part 2 (PR 63, review of 99301a0: 5 medium, 5 small. Being fixed, joins main, takes in the guild names) | worker | - | claude/T-063-admin-part2 | ../Gacha-RPG-T-063 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-070 |
| Ruling | R53 |

## Waiting

| Ticket | Waiting on |
|---|---|
| T-073, T-039, all other screens | T-006 merged, T-039 also needs the first screens of T-007 to run |
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key, the choice of direction (T-039) |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 6 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
