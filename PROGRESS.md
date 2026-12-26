Mode: away
Heartbeat: 2026-12-26T10:06Z | T-077 references approved
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it. T-039 parked on 2026-12-26 (R58), T-076 brings the look back later
- Next up, one per free place: T-051 repairs, T-085 and T-087 after T-055 and T-086, then T-088 and T-069; T-078 to T-082 after T-077
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-086 one connection at a time (PR 100): approved at 76bd28c, merging | orchestrator | - | claude/T-086-connections | ../Gacha-RPG-T-086 |
| T-051 a thousand rooms of bots (PR 97): review refused 7e35d5c, builder repairs the points at the end of the ticket | worker | - | claude/T-051-roombots | ../Gacha-RPG-T-051 |
| T-078 quests, stages and Prepare first (criteria 1 to 4), begun on top of T-077; results after T-021 | worker | - | claude/T-078-quests | ../Gacha-RPG-T-078 |
| T-079 units, equipment and growing, begun on top of T-077 (b9736fe) | worker | - | claude/T-079-units | ../Gacha-RPG-T-079 |
| T-080 summon screens (PR 99, b9843ec green): fresh strict review running, with the recording | reviewer | - | claude/T-080-summon | ../Gacha-RPG-T-080 |
| T-081 shop, menu, friends and town, begun on top of T-079 (ae16ca6: long lists) | worker | - | claude/T-081-shop | ../Gacha-RPG-T-081 |
| T-021 battle controls (PR 95, 18fe031 green): my second round, reading good, breaks running | orchestrator | - | claude/T-021-controls | ../Gacha-RPG-T-021 |
| T-023 impact: pause, shake, flash, cut-ins, sound. Begun on top of T-021 (18fe031) | worker | - | claude/T-023-impact | ../Gacha-RPG-T-023 |
| T-055 part 4 (missions, arena, rooms, raid, privacy, matchmaking): parts 1 to 3 are on main, builder joins main and goes on | worker | - | claude/T-055-rest | ../Gacha-RPG-T-055-rest |
| T-083: letters on main (PR 101). Unity did not compile Home for want of two references: guard and repair in PR 104 (90c12a3, ../Gacha-RPG-T-077), merges after PR 100. T-083 is closed when a Unity run is green with all pictures | orchestrator | - | claude/T-083-letters | ../Gacha-RPG-T-083 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-089 |
| Ruling | R64 |

## Waiting

| Ticket | Waiting on |
|---|---|
| The menu screens, T-078 to T-082 | T-077 |
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 40 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
