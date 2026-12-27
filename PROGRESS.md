Mode: away
Heartbeat: 2026-12-27T00:45Z | T-082 part 1 approved
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it. T-039 parked on 2026-12-26 (R58), T-076 brings the look back later
- R65: with more than five pull requests open, nothing new starts; first finish and merge. Then next up, one per free place (small follow-ups of T-087: stones into the mark of a unit, `mostBreaksAtOnce` in growth.json; of T-093: `[Check]` found by reflection in every file, conflicts.sh goes on after a branch it cannot try, `--prune`, `core.quotePath=false`): T-098 after T-029, T-096 free, then T-069 after T-088. Whichever of T-029 and T-092 merges second adds "Game.Effects" to Game.Resume.Tests.asmdef (guard, red together) Before 26 April 2027 new events are needed (ticket with the launch dates); economy README says 84% for 438 crystals, it is 83%. T-100 after T-090 and T-092, T-101 after T-090 and T-099. Word filter later (review of T-096): a harmless word may begin at a big letter; an accented harmless word matches exactly (town, es.txt 25); letter and digit as one run (`HasBadWord`); plural of the French pair in `[inside]`; `NoTextIsSlow`: space + sharp s takes 363,200 steps, give it and `s 5 ` the limit 500,000. T-090 later: a place that hangs for ever keeps the save button off until the app is started again; harness for the Java tests of T-100 in `/tmp/gacha-T-090-reviewer/java`.
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-029 effects for five elements (PR 130): 4c08bee refused: too much flashing in co-op with cut-ins off (also short cut-ins on main); repair with ONE budget for all light, wider tests, honest measure of cover, spray tested. Second round by a7b65878f221bd8f3; after two rounds the orchestrator decides. Judge: docs/style/judge.md | worker | - | claude/T-029-effects | ../Gacha-RPG-T-029 |
| T-030 Kaeda: brief, eight designs in words, trial prepared (9a12616, first eight pictures 0.48 USD); paid part waits until the person has time to set up fal.ai: do not ask again, look for the key at check-ins | waits | claude/T-030-kaeda | `/home/user/Gacha-RPG-T-030` | prepared without tools of T-094 on main: only text files |
| T-092 saved taps (PR 137): 74ba8d2 refused for one fault (on a full phone a half block stays in the file and the fight cannot go on), the rest held (240 closes of the app, same hash as the server); a1819a504d5745124 repairs, second look by a7762040220918752; joins main with T-090 in it and settles the three Boot files | worker | - | claude/T-092-saved-taps | ../Gacha-RPG-T-092 |
| T-101 pages left by going forward (Auto equip) | worker | - | claude/T-101-forward-pages | ../Gacha-RPG-T-101 |
| T-102 full test of the app: leftovers of T-099; after the merge of T-099 look at the Unity run: 23 Boot tests, 21 faults, time | worker | - | claude/T-102-check-leftovers | ../Gacha-RPG-T-102 |
| T-116 link an account and get it back on a new phone: server (first of T-103 to T-127) | worker | - | claude/T-116-linking | ../Gacha-RPG-T-116 |
| T-082 part 1 co-op rooms (PR 136): d7a47cd approved, merging. Part 2 begins with the two faults of the second review (Retry opens or joins again after the line came back; leaving on a dead line leads back in) and six missing tests, see `/tmp/gacha-T-082-reviewer/r2`. Then part 2 raid with a view that shows a fight run by the server (steps fed by the server, joining in the middle, only own units, hash, end into the room), part 3 arena, then strangers and changing the boss in a room | orchestrator | - | claude/T-082-raid-arena-rooms | ../Gacha-RPG-T-082 |
| T-088 raids hold on a bad line (PR 135): a9c1c72 refused twice, both small (server: no bug, one unsteady test and missing ones; bots: judge blames a right server); builder repairs all and adds: auto counts only requests and answers as a sign of life, the end of the connection every message. Second look: a67d0c0b7c3308067 (server), a228d8347f2687c34 (bots) | worker | - | claude/T-088-bad-lines | ../Gacha-RPG-T-088 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-128 |
| Ruling | R69 |
| Migration | 0027 (0024 is T-104, 0025 is T-116, 0026 is T-105) |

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
