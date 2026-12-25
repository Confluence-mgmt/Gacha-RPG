Mode: away
Heartbeat: 2026-12-25T08:55Z | T-016 approved, T-018 started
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
| T-046 (PR 25, bd2d168, round 1, only the pure rules; service, storage and attack review in a second PR after T-043) | reviewer | reviewer-T-046 | claude/T-046-summon | ../Gacha-RPG-T-046 |
| T-042 (PR 21; attack findings fixed locally in dce3348, pushed when the correctness review is in) | reviewer | reviewer-T-042 | claude/T-042-wallet | ../Gacha-RPG-T-042 |
| T-006 (part without Unity and guards are on main; third PR: last gaps of the log filter) | worker | worker-T-006 | claude/T-006-filter (never merge the first branch claude/T-006-unity-project) | ../Gacha-RPG-T-006 |
| T-016 (PR 20, approved, merging after PR 19) | orchestrator | main session | claude/T-016-status | ../Gacha-RPG-T-016 |
| T-018 (stands on the approved T-016 and T-017) | worker | worker-T-018 | claude/T-018-battle | ../Gacha-RPG-T-018 |
| T-044 (PR 26, 7ea8d02, round 1, only the pure rules; service and storage in a second PR after T-043) | reviewer | reviewer-T-044 | claude/T-044-growth | ../Gacha-RPG-T-044 |
| T-045 (PR 27, round 1: preview of lost breaks and tests, then the orchestrator checks and merges; service in a second PR after T-043) | worker | worker-T-045 | claude/T-045-equipment | ../Gacha-RPG-T-045 |
| T-048 (first the pure rules; service and storage in a second PR after T-043) | worker | worker-T-048 | claude/T-048-daily | ../Gacha-RPG-T-048 |
| T-054 (PR 23, a774315, round 1) | reviewer | reviewer-T-054 | claude/T-054-ui-gaps | ../Gacha-RPG-T-054 |
| T-027 (PR 7, approved, merging) | orchestrator | main session | claude/T-027-art-pack | ../Gacha-RPG-T-027 |
| T-017 (PR 19, approved, merging after PR 7) | orchestrator | main session | claude/T-017-auto | ../Gacha-RPG-T-017 |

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
