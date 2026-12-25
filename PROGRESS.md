Mode: away
Heartbeat: 2026-12-25T17:00Z | T-058 second part started
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it
- Next up, one per free place: T-055 (after T-045), T-068 (after T-065), T-050 part 2 (after T-047, T-052, T-065), T-057 part 2 (after T-052), T-063 part 2 (after the review), T-067
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-045 (PR 47, d1b73d3, approved, goes in after T-052; its red check is the thread pool fault that T-052 fixes) | orchestrator | - | claude/T-045-equipment-service | ../Gacha-RPG-T-045 |
| T-062 (second part: contract, service, storage, deletion job) | worker | worker-T-062b | claude/T-062-privacy-service | ../Gacha-RPG-T-062 |
| T-056 (PR 48, friends: last points of the correctness review of 083eb96 being fixed, then my own check) | worker | worker-T-056b | claude/T-056-friends-service | ../Gacha-RPG-T-056 |
| T-056, guilds (PR 52, migration 0018, stacked on friends, first version there) | worker | worker-T-056b | claude/T-056-guilds | ../Gacha-RPG-T-056g |
| T-047 (PR 49, round 1: findings on fdd934a being fixed, with R50) | worker | worker-T-047 | claude/T-047-drops-service | ../Gacha-RPG-T-047 |
| T-060 (PR 50, dbab8d4, review round 1; with the fixes: "ub" in GrowthContent.cs from an event reward, not a stage drop, because T-047 refuses it) | reviewer | review-T-060 | claude/T-060-service | ../Gacha-RPG-T-060 |
| T-065 (PR 51, fde051b, review round 1) | reviewer | review-T-065 | claude/T-065-runs-to-end | ../Gacha-RPG-T-065 |
| T-052 (PR 46, 120757f, round 1 fixed, my own check) | orchestrator | - | claude/T-052-battle-check | ../Gacha-RPG-T-052 |
| T-058 (second part: contract, service, storage, migration 0012; stands on T-052) | worker | worker-T-058b | claude/T-058-progress-service | ../Gacha-RPG-T-058 |
| T-063 (PR 53, aeb3666, first part: login, log, find a player, gifts; review round 1; then switches, names, numbers with migration 0019) | reviewer | review-T-063 | claude/T-063-admin | ../Gacha-RPG-T-063 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-069 |
| Ruling | R52 |

## Waiting

| Ticket | Waiting on |
|---|---|
| T-006 in part, T-007, T-039, all screens | Unity sign-in: blocked by the session's permission check, the person must approve it here (QUESTIONS 1). Files in /home/user/held-T-006-licence |
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key, the choice of direction (T-039) |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 6 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
