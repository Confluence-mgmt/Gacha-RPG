Mode: away
Heartbeat: 2026-12-25T11:50Z | T-043 merged, T-058 and T-064 in review, list for the lawyer
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it
- Next up, one per free place: review of T-058 with T-064, then of T-059, T-060, T-062; after T-043 the second parts of T-045, T-047, T-048, T-056, T-060; after T-018 T-019, T-052, T-050
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-046 (second part: contract, service, storage; stands on T-043, 0f98950) | worker | worker-T-046 | claude/T-046-summon-service | ../Gacha-RPG-T-046 |
| T-060 (PR 32, round 1 findings being fixed; service and storage in a second PR after T-043 and T-048) | worker | worker-T-060 | claude/T-060-shops | ../Gacha-RPG-T-060 |
| T-057 (PR 35, round 1 findings being fixed; service and storage in a second PR after T-052) | worker | worker-T-057 | claude/T-057-arena | ../Gacha-RPG-T-057 |
| T-058 (PR 36, 803a445, the pure rules, round 1) | reviewer | review-T-058 | claude/T-058-progress | ../Gacha-RPG-T-058 |
| T-044 (second part: contract, service, storage; stands on T-043, 0f98950) | worker | worker-T-044 | claude/T-044-growth-service | ../Gacha-RPG-T-044 |
| T-059 (first the pure rules; the service in a second PR after T-050) | worker | worker-T-059 | claude/T-059-matching | ../Gacha-RPG-T-059 |
| T-062 (PR 38, 1ad91ba, the pure rules, waits for a reviewer) | orchestrator | main session | claude/T-062-privacy | ../Gacha-RPG-T-062 |
| T-018 (PR 29, round 1 findings being fixed: config mapper, its proof, replay limit) | worker | worker-T-018 | claude/T-018-battle | ../Gacha-RPG-T-018 |
| T-037 (PR 34, round 1 findings being fixed) | worker | worker-T-037 | claude/T-037-retime | ../Gacha-RPG-T-037 |
| T-064 (PR 40, c81b46d, one test, in review together with T-058) | reviewer | review-T-058 | claude/T-064-log-test-names | ../Gacha-RPG-T-064 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-056 |
| Ruling | R38 |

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
