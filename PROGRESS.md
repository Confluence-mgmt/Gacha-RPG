Mode: away
Heartbeat: 2026-12-25T22:16Z | T-067 and the first part of T-061 started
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
| T-056 guilds (PR 52, cabb090 approved, merging) | orchestrator | - | claude/T-056-guilds | ../Gacha-RPG-T-056g |
| T-006 (PR 65, 2e87852 approved, merges after T-056; the merge itself starts Unity run 2) | orchestrator | - | claude/T-006-first-run | ../Gacha-RPG-T-006 |
| T-068 (PR 57, review of 2221ca1 found a lost connection after a stuck call. Being fixed, then second round) | worker | review-T-068-attack | claude/T-068-limits | ../Gacha-RPG-T-068 |
| T-050 (PR 58, 0717de0 green, attack and correctness review running) | reviewer | - | claude/T-050-room-service | ../Gacha-RPG-T-050 |
| T-057 (PR 59, 9b22f45 approved, merge right after T-006) | orchestrator | - | claude/T-057-arena-service | ../Gacha-RPG-T-057 |
| T-055 part 1 of 4 (PR 64, 318ae2f green, review running) | reviewer | - | claude/T-055-config | ../Gacha-RPG-T-055 |
| T-055 part 2: story, unlocks, first session, built on part 1 | worker | - | claude/T-055-story | ../Gacha-RPG-T-055-story |
| T-067 a battle uses everything, built on T-055 part 1 | worker | - | claude/T-067-battle-wiring | ../Gacha-RPG-T-067 |
| T-061 weekly raid, first part: only the pure rules | worker | - | claude/T-061-weekly-raid | ../Gacha-RPG-T-061 |
| T-063 part 2 (PR 63, 99301a0 green, attack and correctness review running) | reviewer | - | claude/T-063-admin-part2 | ../Gacha-RPG-T-063 |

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
| T-073, T-007, T-039, all screens | T-006 merged: every Unity test green on GitHub |
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key, the choice of direction (T-039) |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 6 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
