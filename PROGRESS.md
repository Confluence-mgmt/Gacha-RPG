Mode: away
Heartbeat: 2026-12-26T05:20Z | T-021 begun
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it. T-039 parked on 2026-12-26 (R58), T-076 brings the look back later
- Next up, one per free place: T-083 after the Unity repair and T-040; T-085, then T-069 after T-050, T-055, T-059; T-078 to T-082 after T-077
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-040 plain look and parts (PR 83) approved at e720769. Merge only after the Unity repair of T-028 (its scene tests load the same scene) | - | - | claude/T-040-parts | ../Gacha-RPG-T-039 |
| T-020 battle on screen (PR 84) approved at c651b03. Order of the client merges: Unity repair of T-028, T-040, T-020 | - | - | claude/T-020-battle-view | ../Gacha-RPG-T-020 |
| T-059 public matchmaking part 2 (PR 87): strict review refused 4af6624, a rush of joins stops the server for 15 s and four more: builder | worker | - | claude/T-059-matching | ../Gacha-RPG-T-059 |
| T-084 selling items (migration 0022) | worker | - | claude/T-084-selling | ../Gacha-RPG-T-084 |
| T-051 a thousand rooms of bots | worker | - | claude/T-051-roombots | ../Gacha-RPG-T-051 |
| T-077 menu frame and Home, begun on top of T-040 and T-020 (both approved) | worker | - | claude/T-077-menu | ../Gacha-RPG-T-077 |
| T-021 battle controls and overlay, begun on top of T-040 and T-020 | worker | - | claude/T-021-controls | ../Gacha-RPG-T-021 |
| T-050 earnings in rooms, part 2 (PR 82, 6d745c5 green): three fixes read, breaks running, then merge | orchestrator | - | claude/T-050-earnings | ../Gacha-RPG-T-050 |
| T-055 parts 1 and 2 on main. Part 3 (giant drops, banners, Luck, shops, events) being built | worker | - | claude/T-055-goods | ../Gacha-RPG-T-055-story |
| Unity still hangs in ArtLabSceneTests.ClearWhileFiguresLive (run 51900046065), behind Clear, inside of the next frame. The next PR takes the stacks of the hung Unity, one call for each test assembly, the case in small tests, no renderer keeps a destroyed sprite. T-040 and T-020 wait for it | worker | - | claude/T-028-hang | ../Gacha-RPG-T-028 |
| Shaky test ReadLimitTests.Bystander: PR 88 approved, merging | orchestrator | - | claude/T-068-waits | scratchpad |
| T-075 parts 1 and 2 on main. Its last half (rank XP from rooms) is in PR 82 of T-050. Also: server/README lock row "A battle is won" gets rank_xp, players, energy, progress_features | - | - | - | - |

## Order into main

See `docs/ROADMAP.md`, Phase 0 and Phase 1.

## Next free numbers

Only the orchestrator hands these out.

| What | Next free |
|---|---|
| Ticket | T-086 |
| Ruling | R63 |

## Waiting

| Ticket | Waiting on |
|---|---|
| The menu screens, T-078 to T-082 | T-077 |
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 40 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
