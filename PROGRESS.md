Mode: away
Heartbeat: 2026-12-25T09:48Z | T-048 round 1 to the builder
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it
- Next up, one per free place: T-042 (opens T-043 to T-052), T-016, T-017, T-037 after T-027, T-018 after T-012 to T-017
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-046 (PR 25, d4ce89b, round 1 done, the orchestrator checks and merges; service, storage and attack review in a second PR after T-043) | orchestrator | main session | claude/T-046-summon | ../Gacha-RPG-T-046 |
| T-042 (PR 21, a364b28, all findings closed, the orchestrator checks and merges) | orchestrator | main session | claude/T-042-wallet | ../Gacha-RPG-T-042 |
| T-043 (stands on T-042, ae58141) | worker | worker-T-043 | claude/T-043-box | ../Gacha-RPG-T-043 |
| T-056 (first the pure rules; service and storage in a second PR after T-043) | worker | worker-T-056 | claude/T-056-social | ../Gacha-RPG-T-056 |
| T-060 (first the pure rules; service and storage in a second PR after T-043 and T-048) | worker | worker-T-060 | claude/T-060-shops | ../Gacha-RPG-T-060 |
| T-006 (PR 28, round 1 findings being fixed) | worker | worker-T-006 | claude/T-006-filter (never merge the first branch claude/T-006-unity-project) | ../Gacha-RPG-T-006 |
| T-018 | worker | worker-T-018 | claude/T-018-battle | ../Gacha-RPG-T-018 |
| T-037 | worker | worker-T-037 | claude/T-037-retime | ../Gacha-RPG-T-037 |
| T-048 (PR 30, round 1 findings being fixed, then the orchestrator checks and merges; service, one-time lists of 5.3 and storage in a second PR after T-043) | worker | worker-T-048 | claude/T-048-daily | ../Gacha-RPG-T-048 |
| T-054 (PR 23, round 1: false alarms on outlined text) | worker | worker-T-054 | claude/T-054-ui-gaps | ../Gacha-RPG-T-054 |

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
