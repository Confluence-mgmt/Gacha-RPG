Mode: away
Heartbeat: 2026-12-26T08:25Z | First pictures of every kit screen, outline fault found
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it. T-039 parked on 2026-12-26 (R58), T-076 brings the look back later
- Next up, one per free place: T-085, then T-069 after T-050, T-055, T-059; T-078 to T-082 after T-077
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-086 one connection at a time | worker | - | claude/T-086-connections | ../Gacha-RPG-T-086 |
| T-051 a thousand rooms of bots (PR 97, 7e35d5c green): 994 of 996 finished, 239,938 hashes equal; fresh review running | reviewer | - | claude/T-051-roombots | ../Gacha-RPG-T-051 |
| T-077 menu frame and Home (PR 93): review refused b9736fe, two high (endless reload after a refused read, gifts box locks the player in), four medium; builder fixes | worker | - | claude/T-077-menu | ../Gacha-RPG-T-077 |
| T-079 units, equipment and growing, begun on top of T-077 (b9736fe) | worker | - | claude/T-079-units | ../Gacha-RPG-T-079 |
| T-080 summon screens, begun on top of T-079 (fcf42d9: long lists) | worker | - | claude/T-080-summon | ../Gacha-RPG-T-080 |
| T-081 shop, menu, friends and town, begun on top of T-079 (ae16ca6: long lists) | worker | - | claude/T-081-shop | ../Gacha-RPG-T-081 |
| T-021 battle controls (PR 95, 3eea863 green): fresh review running, with the recording | reviewer | - | claude/T-021-controls | ../Gacha-RPG-T-021 |
| T-055 part 3 (PR 91): strict review refused ab0622d, two medium (a closed event with drops stops the server; rooms give no unit XP) and seven low: builder fixes them before part 4 | worker | - | claude/T-055-goods | ../Gacha-RPG-T-055-story |
| T-055 part 4 (missions, arena, rooms, raid, privacy, unit XP, matchmaking last), cut from ab0622d | worker | - | claude/T-055-rest | ../Gacha-RPG-T-055-rest |
| T-083: Unity draws all 102 pictures, all Unity tests green (run 51919935511, 14 min 26 s). Red only in measuring: 310 real faults of the look. Cause of 196: the outline of menu words (`ToolkitSurface.cs:207`, `unityTextOutlineWidth`) grows inward and eats small letters, the canvas makes the letters thicker first (`KitArt.LettersMaterial`, FaceDilate). Next free place: the builder repairs it, and looks at the 114 others and the time | next | - | - | ../Gacha-RPG-T-083 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-087 |
| Ruling | R63 |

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
