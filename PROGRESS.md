Mode: away
Heartbeat: 2026-12-26T04:12Z | T-059 part 2 in review, its start values noted
Add-ons: recovery, github, many-agents, visual. Strict from the first wallet, summon or account ticket (R11)

# Progress

Current state only. Under 80 lines. A new session must be able to continue from this file alone.
Dial: medium (`docs/addons/MANY-AGENTS.md`).

## Now

- Phase: 0, running since 2026-12-25
- Design add-on built into the plan on 2026-12-25. T-025 parked, T-039 and T-040 replace it. T-039 parked on 2026-12-26 (R58), T-076 brings the look back later
- Next up, one per free place: T-051 (free now), T-077 and T-083 as soon as T-040 is on main, T-069 after T-055 and T-050
- Cap for one run: 60 merged tickets or 300 turns
- If the loop stands still, why:

## Agents at work

Enough to pick each one up again after a crash.

| Ticket | Role | Agent | Branch | Work folder |
|---|---|---|---|---|
| T-040 plain look and parts (PR 83) approved at e720769. Merge only after the Unity repair of T-028 (its scene tests load the same scene) | - | - | claude/T-040-parts | ../Gacha-RPG-T-039 |
| T-020 (PR 84): approved at a79b326, but with the story on main two tests are red (which fight is the test fight, two heroes over each other): builder | worker | - | claude/T-020-battle-view | ../Gacha-RPG-T-020 |
| T-059 public matchmaking part 2 (PR 87, 4af6624 green), strict fresh review running | reviewer | - | claude/T-059-matching | ../Gacha-RPG-T-059 |
| T-084 selling items (migration 0022) | worker | - | claude/T-084-selling | ../Gacha-RPG-T-084 |
| T-051 a thousand rooms of bots | worker | - | claude/T-051-roombots | ../Gacha-RPG-T-051 |
| T-061 weekly raid part 2 (PR 85): strict review refused c458ce1, five points, one can lose a reward during a deploy: builder | worker | - | claude/T-061-raid | ../Gacha-RPG-T-061 |
| T-050 earnings in rooms, part 2 (PR 82): fresh attack refused 057f797, money right, but a server can cancel its own fights after a database outage: builder | worker | - | claude/T-050-earnings | ../Gacha-RPG-T-050 |
| T-055 parts 1 and 2 on main. Part 3 (giant drops, banners, Luck, shops, events) being built | worker | - | claude/T-055-goods | ../Gacha-RPG-T-055-story |
| Unity hangs with T-028 (run 51890174084, ends by itself about 04:25Z). Time limit is on main (PR 86); the next run, 6707307, names the test. Likely cause `Resources.UnloadUnusedAssets` during a scene change; repair being built | worker | - | claude/T-028-unload | ../Gacha-RPG-T-028 |
| Shaky test ReadLimitTests.Bystander: counted by pg_locks now, PR 88 (410dc12), short review running | reviewer | - | claude/T-068-waits | scratchpad |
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
| The menu screens, T-077 to T-082 | T-040, then T-077 |
| T-008 | Apple Developer account and key |
| T-009 | AWS account, budget approval |
| T-030 | fal.ai key |

## Numbers

| Tickets merged | Check failures before a merge | Bugs the reviewer caught | Bugs found after a merge |
|---|---|---|---|
| 40 | 1 | about 60 findings (T-001 6, T-002 6, T-003 9, T-004 10, T-025 6, T-026 10, T-027 9, earlier ones not split) | 0 known |
