Mode: away
Heartbeat: 2026-12-26T13:38Z | PR 115: summon scene tests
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
| T-051 a thousand rooms of bots (PR 97, 75c46dc): repairs handed in, second round running | reviewer | - | claude/T-051-roombots | ../Gacha-RPG-T-051 |
| T-078 quests (PR 106): review refused 8646096, repairs running (list with the builder), then the second part, Results | worker | - | claude/T-078-quests | ../Gacha-RPG-T-078 |
| T-079 units, equipment and growing (PR 102): review refused d30900f, repairs running (a stone paid without a question, Reset, team list) | worker | - | claude/T-079-units | ../Gacha-RPG-T-079 |
| T-081 shop, menu, friends and town (PR 103): review refused 1f7c2e0, repairs running. Export row hidden until T-090. No text chat for guilds (spec 13.1) | worker | - | claude/T-081-shop | ../Gacha-RPG-T-081 |
| T-023 battle impact (PR 108): refused at 38d7155, repairs running (too many flashes together with the big words) | worker | - | claude/T-023-impact | ../Gacha-RPG-T-023 |
| T-075 and T-086 follow-ups (PR 114): what else may be open when nobody knows; the alarm in `Privacy.DeleteTests` was the two loops of the guild job, repaired; a test that ended the whole run | orchestrator | - | claude/T-075-lost2 | ../Gacha-RPG-T-075 |
| T-055 part 4 (PR 107): refused at d1ea3a2, repairs running (arena measured with a weak attacker, server does not start with files the validator passes, rewards out of reach). After it T-055 is closed and T-085, T-091, T-049 are free | worker | - | claude/T-055-rest | ../Gacha-RPG-T-055-rest |
| T-085 raid ranking and what the raid screens need, on top of T-055 part 4, migration 0023 | worker | - | claude/T-085-ranking | ../Gacha-RPG-T-085 |
| T-080 follow-up (PR 115): two scene tests red in Unity run 51953735686, repaired | orchestrator | - | claude/T-080-scene | ../Gacha-RPG-T-080 |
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
| The menu screens, T-078 to T-082 | T-077 |
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 40 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
