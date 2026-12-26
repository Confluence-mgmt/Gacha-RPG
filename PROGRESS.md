Mode: away
Heartbeat: 2026-12-26T14:28Z | T-081 last repairs
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it. T-039 parked on 2026-12-26 (R58), T-076 brings the look back later
- Next up, one per free place: T-088 after T-085, T-029 after T-023, T-049 after T-055, T-089 after T-081, T-082 after T-085 and T-078, then T-069 and T-090
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-051 a thousand rooms of bots (PR 97): approved at 75c46dc, merging after PR 115 | orchestrator | - | claude/T-051-roombots | ../Gacha-RPG-T-051 |
| T-078 quests: first part (PR 106) is on main; second part, Results, being built as PR 116 on claude/T-078-results | worker | - | claude/T-078-results | ../Gacha-RPG-T-078 |
| T-079 units, equipment and growing (PR 102): approved at a6daa92, merging after PR 97; leftovers (double tap buys a level, Reset stops silently, LEVEL UP height) being built on claude/T-079-after | worker | - | claude/T-079-units | ../Gacha-RPG-T-079 |
| T-081 shop, menu, friends and town (PR 103): second round refused 1533351 for three small faults around deleting the account; repairs running, the orchestrator checks exactly these. Joins main after PR 102 | worker | - | claude/T-081-shop | ../Gacha-RPG-T-081 |
| T-023 battle impact (PR 108): refused at 38d7155, repairs running (too many flashes together with the big words) | worker | - | claude/T-023-impact | ../Gacha-RPG-T-023 |
| T-055 part 4 (PR 107): repaired at 67aaa77, green, second review running. After it T-055 is closed; T-085, T-087 and T-091 stand on it, T-049 is free | reviewer | - | claude/T-055-rest | ../Gacha-RPG-T-055-rest |
| T-085 raid ranking and what the raid screens need, on top of T-055 part 4, migration 0023 | worker | - | claude/T-085-ranking | ../Gacha-RPG-T-085 |
| T-080 follow-up (PR 115): two scene tests red in Unity run 51953735686, repaired, approved at 434b00f, merging after PR 106. Follow-up for UiKit: Captures.Save reads the screens again after its wait | orchestrator | - | claude/T-080-scene | ../Gacha-RPG-T-080 |
| T-091 a real word list for names, on top of T-055 part 4 | worker | - | claude/T-091-words | ../Gacha-RPG-T-091 |
| T-087 several breaks in one tap (PR 112, 6923826 green): built, waits for a fresh reviewer; merges after PR 107 | reviewer | - | claude/T-087-breaks | ../Gacha-RPG-T-087 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-092 |
| Ruling | R65 |

## Waiting

| Ticket | Waiting on |
|---|---|
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 40 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
