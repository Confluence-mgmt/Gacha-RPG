Mode: away
Heartbeat: 2026-12-26T01:21Z | R58: the game first, its look later. T-039 parked, T-040 is one plain look, T-076 new
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it. T-039 parked on 2026-12-26 (R58), T-076 brings the look back later
- Next up, one per free place: second review of T-067, T-051 (after T-050), T-061 second part (after T-050, first part is on main)
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-007 the app starts and logs in (PR 70, review of feb56c6: 7 points, being fixed, second round by orchestrator. Merge after T-073) | worker | - | claude/T-007-boot | ../Gacha-RPG-T-007 |
| T-040 one plain working look with parts, exchangeable later (R58; T-039 parked) | worker | - | claude/T-040-parts | ../Gacha-RPG-T-039 |
| T-068 (PR 57, review of 2221ca1 found a lost connection after a stuck call. Being fixed, then second round) | worker | review-T-068-attack | claude/T-068-limits | ../Gacha-RPG-T-068 |
| T-050 raid rooms (PR 58, cabfb60, fresh attacker running. Then a small part: EventEarnings and rank XP in rooms) | reviewer | review-T-050-attack | claude/T-050-room-service | ../Gacha-RPG-T-050 |
| T-055 part 2: story, unlocks, first session, built on part 1 | worker | - | claude/T-055-story | ../Gacha-RPG-T-055-story |
| T-075 players go up a rank, part 1 (PR 73, 0be9c0f, fresh review running). Part 2 (battle, rooms, FreeAgain) when T-067 and T-050 are on main; may touch Shops/ and Progress/ | reviewer | review-T-075 | claude/T-075-player-rank | ../Gacha-RPG-T-075 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-077 |
| Ruling | R59 |

## Waiting

| Ticket | Waiting on |
|---|---|
| All other screens | the first screens of T-007 |
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 40 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
