Mode: away
Heartbeat: 2026-12-26T03:14Z | T-075 part 2 on main, T-028 approved
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it. T-039 parked on 2026-12-26 (R58), T-076 brings the look back later
- Next up, one per free place: T-051 (free now), T-077 and T-083 as soon as T-040 is on main, T-069 after T-055 and T-050
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-040 plain look and parts (PR 83): review of de480a7 found eleven points, being fixed. Then second round | worker | - | claude/T-040-parts | ../Gacha-RPG-T-039 |
| T-020 battle on screen (PR 84, 94c7d8e), fresh review running. Follow-up: units of the party that stand on one spot get a small offset in the picture by their place in the team | reviewer | - | claude/T-020-battle-view | ../Gacha-RPG-T-020 |
| T-028 approved (PR 79, d17e02f), merging | - | - | claude/T-028-frame-player | ../Gacha-RPG-T-028 |
| T-059 public matchmaking, second part (migration 0021) | worker | - | claude/T-059-matching | ../Gacha-RPG-T-059 |
| T-051 a thousand rooms of bots | worker | - | claude/T-051-roombots | ../Gacha-RPG-T-051 |
| T-061 weekly raid, second part | worker | - | claude/T-061-raid | ../Gacha-RPG-T-061 |
| T-050: rooms are on main. Second part (events and rank XP in rooms, four fixes; PR 82, 057f797 green), fresh attack running | reviewer | - | claude/T-050-earnings | ../Gacha-RPG-T-050 |
| T-055 part 2: story, unlocks, first session (PR 75): review of e58a418 refused, six points being fixed, then second round. Part 3 (giant drops, banners, Luck, shops, events) begun on claude/T-055-goods, goes on after | worker | - | claude/T-055-story, claude/T-055-goods | ../Gacha-RPG-T-055-story |
| T-075 parts 1 and 2 on main. Its last half (rank XP from rooms) is in PR 82 of T-050. Also: server/README lock row "A battle is won" gets rank_xp, players, energy, progress_features | - | - | - | - |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-084 |
| Ruling | R61 |

## Waiting

| Ticket | Waiting on |
|---|---|
| The menu screens, T-077 to T-082 | T-040, then T-077 |
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 40 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
