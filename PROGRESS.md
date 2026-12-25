Mode: away
Heartbeat: 2026-12-25T12:48Z | T-066 started, first finding on T-044
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it
- Next up, one per free place: review of T-059, correctness review of T-048, T-065, then the second parts of T-045, T-047, T-056, T-060, T-062, and T-063
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-046 (PR 39, 2e6bee2, second part: attack review approved, correctness review running) | reviewer | review-T-046 | claude/T-046-summon-service | ../Gacha-RPG-T-046 |
| T-048 (PR 42, 4ca2ee1, second part: attack review, round 1) | reviewer | attack-T-048 | claude/T-048-energy-service | ../Gacha-RPG-T-048 |
| T-058 (PR 36, a5466e1, the rules, last check of round 2) | orchestrator | main session | claude/T-058-progress | ../Gacha-RPG-T-058 |
| T-050 | worker | worker-T-050 | claude/T-050-raid-room | ../Gacha-RPG-T-050 |
| T-044 (PR 41, 6cdc2db, second part: attack review asks for `DuplicateSeen`, the mark of the used-up copy; correctness review running) | reviewer | review-T-044 | claude/T-044-growth-service | ../Gacha-RPG-T-044 |
| T-066 | worker | worker-T-066 | claude/T-066-arts-chain | ../Gacha-RPG-T-066 |
| T-059 (PR 37, 015518a, the pure rules, waits for a reviewer) | orchestrator | main session | claude/T-059-matching | ../Gacha-RPG-T-059 |
| T-052 | worker | worker-T-052 | claude/T-052-battle-check | ../Gacha-RPG-T-052 |
| T-062 (PR 38, approved, merging) | orchestrator | main session | claude/T-062-privacy | ../Gacha-RPG-T-062 |
| T-019 | worker | worker-T-019 | claude/T-019-first-fight | ../Gacha-RPG-T-019 |
| T-037 (PR 34, round 1 findings being fixed) | worker | worker-T-037 | claude/T-037-retime | ../Gacha-RPG-T-037 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-067 |
| Ruling | R47 |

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
