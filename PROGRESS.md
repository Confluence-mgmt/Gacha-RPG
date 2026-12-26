Mode: away
Heartbeat: 2026-12-26T16:07Z | PR 119 and 120 approved
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it. T-039 parked on 2026-12-26 (R58), T-076 brings the look back later
- Next up, one per free place: T-088 after T-085, T-029 after T-023, T-092 after T-078 and T-023, T-049 after T-055, T-082 after T-085 and T-078, then T-069 and T-090
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-078 quests: first part (PR 106) is on main; second part, Results (PR 116): refused at d476549, three ways to lose a win, being repaired. Then second and last round, and join of main | worker | - | claude/T-078-results | ../Gacha-RPG-T-078 |
| T-079 leftovers (PR 117): approved at fb5e32f, being merged. Then one small PR for ColumnsPage: `_resets` goes back for every exception, an old Reset ends in Left(), a test for a Reset that ends by a refusal ("update needed"); MenuDesk.Say is silent while signed out | orchestrator | - | claude/T-079-units | ../Gacha-RPG-T-079 |
| Small repairs from the reviews of PR 117, 119, 120: Reset in ColumnsPage, UnitPicture waits for Top/Gold on a page without it, no new Unity call after 15 minutes of pictures and a trap that stops Unity, one spelling of the picture category | worker | - | claude/T-079-small | ../Gacha-RPG-T-079-small |
| T-089 first start and the start after a deletion | worker | - | claude/T-089-first-start | ../Gacha-RPG-T-089 |
| T-023 impact and cut-ins (PR 108): at 8a9eeb6, green, second review. Follow-up decided: the last hit of a fight gets its light before others in the same second; the small flare on a burning card asks the guard too | reviewer | - | claude/T-023-impact | ../Gacha-RPG-T-023 |
| T-055 part 4 (PR 107): approved at 67aaa77, but red after joining main: its config meets the quest screens (the giants' list is empty). Being repaired; then a short look at the change, then PR 112, 118 and T-091 | worker | - | claude/T-055-rest | ../Gacha-RPG-T-055-rest |
| T-080 follow-up: the summon test lends a unit under its right name; the pictures of the screens get one Unity call per test assembly (PR 119), approved at 7ddaf37, being merged | orchestrator | - | claude/T-080-lent | ../Gacha-RPG-T-080 |
| T-083 follow-up: the finger of the scene tests sees only the newest screen of each layer (PR 120), found by Unity run 51964819676, approved at 3bcd2b5, being merged | orchestrator | - | claude/T-083-finger | ../Gacha-RPG-T-083 |
| T-085 raid ranking and what the raid screens need (PR 118): at 57ee476, green, in review. Joins main after PR 107 | reviewer | - | claude/T-085-ranking | ../Gacha-RPG-T-085 |
| T-091 a real word list for names, on top of T-055 part 4 | worker | - | claude/T-091-words | ../Gacha-RPG-T-091 |
| T-049 economy simulator, on top of T-055 part 4 | worker | - | claude/T-049-economy | ../Gacha-RPG-T-049 |
| T-087 several breaks in one tap (PR 112): approved at 6923826, merges after PR 107. Follow-ups: stones into the mark of a unit, `mostBreaksAtOnce` in growth.json | orchestrator | - | claude/T-087-breaks | ../Gacha-RPG-T-087 |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-092 |
| Ruling | R65 |

## Waiting

| Ticket | Waiting on |
|---|---|
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 40 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
