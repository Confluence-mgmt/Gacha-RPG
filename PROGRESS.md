Mode: away
Heartbeat: 2026-12-26T00:54Z | order of merges: 74, 71, 69
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it
- Next up, one per free place: second review of T-067, T-051 (after T-050), T-061 second part (after T-050, first part is on main)
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-007 the app starts and logs in (PR 70, review of feb56c6: 7 points, being fixed, second round by orchestrator. Merge after T-073) | worker | - | claude/T-007-boot | ../Gacha-RPG-T-007 |
| T-039 three directions for the look (first pictures, then Unity) | worker | - | claude/T-039-directions | ../Gacha-RPG-T-039 |
| T-073 Unity after every change to the app (PR 71, approved, merging. This merge starts a Unity run by itself: look at it) | orchestrator | - | claude/T-073-unity-auto | ../Gacha-RPG-T-073 |
| T-068 (PR 57, review of 2221ca1 found a lost connection after a stuck call. Being fixed, then second round) | worker | review-T-068-attack | claude/T-068-limits | ../Gacha-RPG-T-068 |
| T-050 raid rooms (PR 58, review of 0717de0: 1 critical, 1 high, 3 medium. Being fixed, joins main, closes the hole for all jobs at once: R45) | worker | - | claude/T-050-room-service | ../Gacha-RPG-T-050 |
| T-055 part 2: story, unlocks, first session, built on part 1 | worker | - | claude/T-055-story | ../Gacha-RPG-T-055-story |
| T-075 players go up a rank (rules, table, config first; battle and rooms when T-067 and T-050 are on main) | worker | - | claude/T-075-player-rank | ../Gacha-RPG-T-075 |
| T-067 a battle uses everything (PR 69, approved, merges after PR 74 (repair of the guild test) and PR 71) | orchestrator | - | claude/T-067-battle-wiring | ../Gacha-RPG-T-067 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-076 |
| Ruling | R58 |

## Waiting

| Ticket | Waiting on |
|---|---|
| All other screens | the first screens of T-007 |
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key, the choice of direction (T-039) |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 40 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
