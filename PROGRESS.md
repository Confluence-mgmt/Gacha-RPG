Mode: away
Heartbeat: 2026-12-25T09:25Z | T-043 started, T-048 ready for review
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
| T-042 (PR 21, ae58141, round 2: attack found one hole, nightly jobs may give twice, being fixed; correctness still runs; then I check it myself) | worker | worker-T-042 | claude/T-042-wallet | ../Gacha-RPG-T-042 |
| T-043 (stands on T-042, ae58141) | worker | worker-T-043 | claude/T-043-box | ../Gacha-RPG-T-043 |
| T-006 (PR 28, bd7e42d, round 1 is in: random tokens of small letters pass as names, a lost test case, a test for `unity-tests.sh` with a fake Unity; the builder goes on with the next free place) | orchestrator | main session | claude/T-006-filter (never merge the first branch claude/T-006-unity-project) | ../Gacha-RPG-T-006 |
| T-018 | worker | worker-T-018 | claude/T-018-battle | ../Gacha-RPG-T-018 |
| T-037 | worker | worker-T-037 | claude/T-037-retime | ../Gacha-RPG-T-037 |
| T-044 (PR 26, round 1: tests, then the orchestrator checks and merges; service in a second PR after T-043) | worker | worker-T-044 | claude/T-044-growth | ../Gacha-RPG-T-044 |
| T-048 (PR 30, b55d8c1, the pure rules; review starts with the next free place; service, one-time lists of 5.3 and storage in a second PR after T-043) | orchestrator | main session | claude/T-048-daily | ../Gacha-RPG-T-048 |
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
