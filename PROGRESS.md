Mode: away
Heartbeat: 2026-12-25T14:18Z | T-045 in its attack review
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it
- Next up, one per free place: correctness review of T-045, reviews of T-056, then the second parts of T-062, and T-063
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-045 (PR 47, ce4662c, second part, attack review, round 1; the correctness review needs the next place) | reviewer | attack-T-045 | claude/T-045-equipment-service | ../Gacha-RPG-T-045 |
| T-056 (second part: contract, service, storage) | worker | worker-T-056b | claude/T-056-friends-service | ../Gacha-RPG-T-056 |
| T-047 (second part: contract, service, storage) | worker | worker-T-047b | claude/T-047-drops-service | ../Gacha-RPG-T-047 |
| T-050 (PR 44, 348837a, first part, the rules, approved, merging after T-044) | orchestrator | main session | claude/T-050-raid-room | ../Gacha-RPG-T-050 |
| T-060 (second part: contract, service, storage) | worker | worker-T-060b | claude/T-060-service | ../Gacha-RPG-T-060 |
| T-044 (PR 41, 1fdc9fc, approved, merging) | orchestrator | main session | claude/T-044-growth-service | ../Gacha-RPG-T-044 |
| T-059 (PR 37, a7c8990, the pure rules, findings fixed, GitHub green, last check) | orchestrator | main session | claude/T-059-matching | ../Gacha-RPG-T-059 |
| T-065 | worker | worker-T-065 | claude/T-065-runs-to-end | ../Gacha-RPG-T-065 |
| T-052 (PR 46, round 1: findings of the attack review being fixed, correctness review of 13ec25f still running) | worker, reviewer | worker-T-052, review-T-052 | claude/T-052-battle-check | ../Gacha-RPG-T-052 |
| T-019 (PR 45, 0f2bf44, review round 1; to decide after it: what new units do on auto, first of four settings with 70% wins) | reviewer | review-T-019 | claude/T-019-first-fight | ../Gacha-RPG-T-019 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-068 |
| Ruling | R48 |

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
