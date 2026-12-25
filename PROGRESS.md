Mode: away
Heartbeat: 2026-12-25T07:40Z | T-053 approved, T-042 started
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
| T-014 (PR 14, 75b2c64, round 1) | reviewer | reviewer-T-014 | claude/T-014-gauge | ../Gacha-RPG-T-014 |
| T-015 (PR 16, df4531f, round 1) | reviewer | reviewer-T-015 | claude/T-015-damage-break | ../Gacha-RPG-T-015 |
| T-053 (PR 15, approved, merging) | orchestrator | main session | claude/T-053-one-messagepack | ../Gacha-RPG-T-053 |
| T-042 (built on T-053) | worker | worker-T-042 | claude/T-042-wallet | ../Gacha-RPG-T-042 |
| T-006 (PR 17, 4d5c44a; part without Unity, review next) | none yet | - | claude/T-006-unity-project-b (never merge the branch without -b) | ../Gacha-RPG-T-006 |
| T-016 | worker | worker-T-016 | claude/T-016-status | ../Gacha-RPG-T-016 |
| T-012 (PR 12, round 1 changes) | worker | worker-T-012 | claude/T-012-movement | ../Gacha-RPG-T-012 |
| T-027 (PR 7, round 1 changes) | reviewer | reviewer-T-027 | claude/T-027-art-pack | ../Gacha-RPG-T-027 |
| T-036 (PR 18, 81fab9d, round 2; never merge the branch without -b) | reviewer | reviewer-T-036 | claude/T-036-own-art-client-b | ../Gacha-RPG-T-036 |
| T-038 (PR 11, approved, merging) | orchestrator | main session | claude/T-038-ui-tools | ../Gacha-RPG-T-038 |
| T-017 | worker | worker-T-017 | claude/T-017-auto | ../Gacha-RPG-T-017 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-055 |
| Ruling | R36 |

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
