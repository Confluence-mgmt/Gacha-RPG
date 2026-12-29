# Handoff, 29 December 2026

From the second orchestrator to the next one. Written because the weekly usage limit is close. Read parts 1 to 5 before you touch anything; the rest when you need it. It says what other documents do not.

**When sources disagree:** GitHub and the code are right, then `docs/RULINGS.md`, then this page. Marks: **[seen]** I looked myself, **[told]** a builder or reviewer reported it, **[think]** my opinion.

## 1. Where we are, in one minute

- **The game:** Fragments of Infinity, a mobile gacha RPG for Android first, Apple later (R99). Side view fights with a big boss, raids for up to four, painted menus, pixel figures. Function and feel follow one reference game; look, names, story and texts are our own.
- **Done:** 197 of 242 tickets are on main: the fight, server, accounts, wallet, summons, growth, equipment, quests, raids, arena, guilds, friends, missions, mail, first week, ten hero kits, Kaeda with drawn moves and painted fire, a robot that plays the first seven days, an installable Android file and a server that runs on a Windows PC.
- **Not done:** drawn moves for the other heroes, drawn enemies, human-made menu skin, sounds, music and Japanese voices, real payments, cloud server, store builds.
- **Eleven pull requests are approved; the merge of the first eight was started on 29 December, 06:16 UTC.** Look at `git log origin/main` first: if "away-32" is there, go to step 2. That is the first work (part 3).
- **Main is red in one part, "art".** My mistake: I wrote ruling R115 without setting the matching entry in `tools/art/jobs/settings.json`. PR 318 cures it. Every branch shows that red until then.
- **The goal now:** the third files for the person's test in BlueStacks, then a loop of human testing and repair.

## 2. How to start (ten minutes)

1. Make sure you are the only orchestrator: ask the person whether the old chat is stopped, if they have not said so. Never two at once.
2. `cd` into the checkout, `git fetch`, `git log -5 origin/main`, read `AGENTS.md`, `PROGRESS.md`, this page.
3. `git lfs pull`, `bash scripts/setup.sh`, `export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet`.
4. Look at every open pull request and compare its head with the table in part 3. A head that differs was pushed after this page: find out what changed before you merge.
5. Check the limit: nobody can see the percentage from a session. `get_session` shows only `status` (`allowed_warning` means close) and when it resets.
6. Tell the person in five lines what you understood and what you do first. Then begin, without waiting.

## 3. First work, in this order

**Step 1. The group.** Trial join showed no clash. All are out of draft and aim at main. Unless it is on main already, run in the background, with two hours of time (if the pull request "Group away-32" is open and red, find the cause first, close it, and use a new name):

```
bash scripts/merge-group.sh away-32 318:13b583ec39391007bd6047167a4da93a467495b9 321:38e4bfe11cad4d1cbd976fbf762de2e6d968631a 309:07ba515264e6fa691de22cb58e218bfb85bd7d08 310:5ca937e251f99a88248b97c739e2c23cb05ffa50 313:d04e7dce1f77df08751532a3c1fad655b8b62fa3 320:fce2265fd672de64db6be0762099557fd2a71b7d 311:4e9a5ff6be8663a043ae041564cd0bc105c489c9 315:15c121502300f1021a2e1fc4b42f23df8e5e20e9
```

| PR | What | Approved commit | Good to know |
|---|---|---|---|
| 318 | The purse names R115 (`usd_trial_ruling`); cures main | `13b583ec39391007bd6047167a4da93a467495b9` | Green |
| 321 | The test clock waits until all timers rang | `38e4bfe11cad4d1cbd976fbf762de2e6d968631a` | Approved. Red only through "art" |
| 309 | T-236, tests that failed by themselves | `07ba515264e6fa691de22cb58e218bfb85bd7d08` | Head `a620551f` is that commit plus a clean join of main; the script accepts it |
| 310 | T-218, team page on lit platforms | `5ca937e251f99a88248b97c739e2c23cb05ffa50` | Green |
| 313 | T-237, the way on after the first wall | `d04e7dce1f77df08751532a3c1fad655b8b62fa3` | Green |
| 320 | Tests of the effects fit into Unity's 240 seconds | `fce2265fd672de64db6be0762099557fd2a71b7d` | Red only through "art" |
| 311 | The check in twenty parts | `4e9a5ff6be8663a043ae041564cd0bc105c489c9` | Green |
| 315 | Pixel sheets may be bought (R116) | `15c121502300f1021a2e1fc4b42f23df8e5e20e9` | Green. Nothing can be bought before it is on main |

Approvals were given in chats, not on GitHub: this table is their record. Group away-31 (PR 319, closed) was red through the clock fault that 321 cures and one part that ran out of time, which 311 cures. After the group: tickets T-236, T-218, T-237 are merged; count and rows in `PROGRESS.md` and `docs/tickets/README.md`.

**Step 2. The next three.** Approved for a merge whose joined commit is green. All eleven together joined without a clash in a trial on 29 December, 06:12 [seen]:

```
bash scripts/merge-group.sh away-33 316:056ee72bbb95d7f05506dc082ed32d17ae703f8f 314:bbeebdd6a5400777970b10d5a3e9634d54072d0c 317:6324228cc9977974d023cabbd141acbe12f7f0e1
```

| PR | What | Approved commit | Good to know |
|---|---|---|---|
| 316 | T-238, the robot checks balances, a lost line, the way out | `056ee72bbb95d7f05506dc082ed32d17ae703f8f` | Joined with 311 already, the one line decided by hand is approved. Look at the time of part client-5 |
| 314 | T-225, the pages for growing say what is true | `bbeebdd6a5400777970b10d5a3e9634d54072d0c` | The content was reviewed at `df482039`; the approval at this commit covers the join with group away-31 and the choices made by hand in it. The commit after `df482039` is a repair of the first wall and its revert (it lives in the branch of part 4). If `TheGlowingWayGetsPastTheFirstWall` is red, look closely: about 3 of 100 new players still fail (part 4) |
| 317 | T-206, the menus, second look | `6324228cc9977974d023cabbd141acbe12f7f0e1` | Joins with 314 without a clash; the two were never tested together |

**Step 3. Unity.** The merge starts a client run (40 to 60 minutes). It must be **wholly** green. Before 320 the one red left was the suite of the effects running over its 240 seconds.

**Step 4. The third files for the person.** Both files must come from that same green commit. A start with `ref=main` builds whatever main is at that moment, so save no notes in between and compare `git rev-parse origin/main` first; afterwards the `head_sha` of both runs has to be that commit.

```
gh api -X POST repos/confluence-mgmt/gacha-rpg/actions/workflows/phone.yml/dispatches -f ref=main
```

```
gh api -X POST repos/confluence-mgmt/gacha-rpg/actions/workflows/playtest.yml/dispatches -f ref=main
```

 Send links and the short steps from `tools/phone/README.md`. They hold the second files (commit `3de60dda`, runs 52426636764 server and 52426631639 app, until 5 January) and have not said whether they tried them. **What they report comes before everything else.**

**Step 5. Drawings (money: part 6).** With 315 on main: T-241, first sheet the war hound. Look at it yourself before the next is bought. Then finish T-239 (part 4), and only when it is on main T-240, Maren's bodies first.

**Step 6. Then:** the small pull request of part 4; T-242; T-145, then T-226, T-141, T-196; T-231 (pass), T-232 (expedition), T-233 (hand-over folder for hired people); T-217, T-220 to T-223; T-193, T-148, T-149, T-153, T-166; second round of the test team (`docs/tickets/test-loop.md`); new side-by-side pictures with the reference, of matching moments and from a real fight.

## 4. Unfinished branches

| Branch | State | What is next |
|---|---|---|
| `claude/T-239-painted-fire`, `0f54b6e5`, PR 323 (draft) | Flash guard and four Kaedas in one room. One Kaeda: 0 pixels differ [told]. Not reviewed; the last commit with a wholly green check is `a0b50600` | 320 is joined [seen]. Join 309 once it is on main (it makes the count of garbage exact) and drop what doubles it. The builder also thought of compiling the tests optimised ("Optimize"): not on the branch [seen]; take it only with the time of the whole suite before and after. Then a final commit and an independent review |
| `claude/T-240-maren`, `61330a1d` | Everything but the drawings: moves and water as code; bodies are stand-ins | At most 1 dollar. Buy `motion_a` alone first, all five bodies before any water, then ONE water shape and compare it blind with the water made by code. Needs 315, and T-239 on main |
| `claude/T-241-enemies`, `d9894fed`, PR 322 (draft) | Ten job files, cutting, palettes, tests. Red on purpose: `EveryEnemyHasAFigure` and `FigureSizes` wait for drawings. Unity has never compiled it | At most 4 dollars. Buy `hound_stand`, then `hound_moves_a`, stop and look. The exact commands stand in the pull request. The hound has 78 rows, hits aim at a body of 104: show a real fight of Kaeda against him; if a blow misses to the eye, its place follows his true height |
| `claude/T-235-same-team-same-wall`, `584b65e0` | The glowing button leads to the Practice Yard until the team is 5 levels higher, instead of into the same fight with the same team. 199 of 200 new players got past the first wall, before 97 of 100 [told] | After 314: join 313 (same file, three lines), add Auto equip behind the glowing button, one small pull request, review |

Follow-ups of the approved ones, none of them stops a merge:

- **316:** its exception for the missing power number goes with T-242. Energy +1 always allowed in Purse; Forge without Back; "and 13 more" by amounts; energy below zero reached; the robot as its own part of the check; a comment on chance. If the first wall is ever red by chance alone, the least goes from 45 to 44 of 50, with the numbers written down.
- **317:** no test notices results on the bright ground (must-hold 12), a friend count kept for the next player, `SoftAtRest` of the ranking, words of Options in the middle; `RankingList` loses a place when a player leaps out of the loaded pages (about 1 of 10 lists); on the map the dark end covers part of the "Smaller" button; `AutoSettings/README.md` names an old folder.
- **314:** a test that `EvolvePage` opens on the price somebody was led to; one that a material still to come does not count as earnable.
- **313:** stages 18 and 39 are outdated in a text; `AfterTheStory` counts story fights; a test for the button below the waking level; `SidesTests` with Arts; a comment in `Fights.cs`; `hitMinBp` 300 only for two bosses.
- **For T-141 (balance):** Pell, Sable, Oriel and Dorrin lose at the first wall; in the arena Sable is too strong, Oriel too weak. Teams of u08, u05, u07 with u14 or u15 are the ones that still fail at 1-10.
- **Others without a ticket:** `docs/handoff/followups.md`, and: portal and blow sounds are stand-ins; a lent hero in Anyone ignores roles; a phone cut off at the end of a room fight says "Defeat"; the lock ring hangs over a leaping hero on a tablet; town houses all look the same; `EnemyShow.LowerBy` is 98 to 160 units too low (T-033); three tests for `NewsWatch.cs` (T-231); the 40 ability names must be compared with the reference's names before launch (T-134, point 8; the site is outside the allowed network).

## 5. What the person wants

The long version is `docs/VISION.md`. What decides in practice:

1. **Order: correctness, then top quality, then speed** (R100). Launch readiness means the game itself, not servers and tooling.
2. **The finish line** is the full recording of the reference app: same quality and feel, plus our own ideas.
3. **Stop asking.** Go on with the list. What an independent reviewer approved, green and in scope, is merged without asking. fal.ai is used without asking for what is on the list, as long as credit is there (R115).
4. **Who makes what (R112):** we build the game. Hired people make the skin of menus and fight panel, logo, sounds, music, Japanese voices and the last hand on paintings. Voices are Japanese only.
5. **Kaeda is the measure:** film 7 is "PERFECT" (R98), her painted fire is the standard for all effects (R114), `showcase_arts_2` is the measure for showcases. Her poses are fixed: Arts sword on the shoulder, hand on the hip; True Arts knight, close cut; Super Arts sword drawn back over the head.
6. **Their list of 28 December:** Arts bar was boring, card icons too close, item buttons with picture and name, team page (red for Ascended, level, element light, Material list, Crests (a page of the team menu), Sell), Home needs expedition, events, pass, banner, mail; all sounds "generic and awful". T-230, T-218, T-216, T-197 answered parts; T-231, T-232, T-233 are open.
7. **How to write to them:** not a programmer. Short, plain, result first, faults said openly, pictures and films best first. They test in BlueStacks on a Windows PC, later on an iPhone. There is no company yet.

## 6. Limits nobody crosses

`AGENTS.md`, `docs/MUST-HOLD.md` and the rulings hold. The ones that matter most now:

- **Only merge a commit an independent reviewer approved, exactly that one.** Never weaken or skip a test. Running it again is not a fix. Never `git stash`, force push or rewrite history. Never re-run or cancel a Unity run (the licence stays out).
- **Never merge these old branches:** `claude/T-063-admin`, `claude/T-006-*`, `claude/T-072-try-red`, `claude/T-039-directions`, the first T-036 branch.
- **Money:** only the fal.ai credit that is there: 37.31 dollars, read on 29 December, 04:27 UTC. No top-up, no subscription, no other seller. One branch buys at a time, the ledger is kept, `docs/ART_NORTH_STAR.md` binds before every purchase, one try before a series.
- **One-way doors wait for the person:** other spending, legal terms, publishing, deleting data, accounts and keys, messages to others. Accepted so far: Google's terms for the Android SDK and NDK only (R101).
- **The repo is public:** no keys, no personal data, no name of the reference game's characters or players, no picture or recording of it, also not in a prompt, a generator or an upload. Cloud machines never get those files.
- Nothing by strangers as skill, plugin, prompt pack or MCP server (R24). Attack tests only against 127.0.0.1.
- A ruling whose title names money must be matched in `tools/art/jobs/settings.json` (`usd_trial_ruling`) in the same step, or main turns red.

## 7. How the work runs

- **Merge one:** out of draft (`gh api -X POST repos/confluence-mgmt/gacha-rpg/pulls/<n>/ccr/ready_for_review`), then `bash scripts/merge-pr.sh <n> <full commit>` in the background with two hours of time. **Merge several:** `scripts/merge-group.sh <name> <n>:<commit> ...`, joined left to right. Exit 0 done, 1 red, 2 refused or clash (nothing pushed), 3 no answer. One merge at a time, and no notes pushed to main while it runs.
- **After a merge:** fast-forward main, set the tickets to `merged` in `docs/tickets/README.md`, fix `PROGRESS.md` (under 80 lines), then `bash scripts/save-notes.sh "<text>"`.
- **Only `gh api` (REST) works.** News of a pull request reach only one chat.
- **Unity queue:** one run at a time, only the newest waits; a merge starts one only if it touches `client/`, `sim/` or `shared/`. The build for the phone takes about 22 minutes.
- **Builders on cloud machines** (the person allowed them): made with `create_session`, read with `list_events` (kinds `result`), continued with `send_message`. Reviewers do not always write back: read their last result.
- **Reviews earn their cost.** The reviewer plants faults and sees whether a test turns red. Give the exact commit. What is pushed after an approval is looked at again.
- **Pictures of pages without Unity:** `dotnet test client/Dotnet/Tests --filter "FullyQualifiedName~PreviewTests"`, then `client/Assets/Game/UiKit/Preview~/preview.mjs`.
- Numbers are handed out only by you. Next: ticket T-243, ruling R117, migration 0051.
- Heroes in config: u01 Kaeda fire attacker, u02 Maren water supporter, u03 dark attacker, u04 earth breaker, u05 light healer, u06 fire sub attacker, u07 earth defender, u08 fire sub attacker, u10 water attacker, u14 light supporter, u15 dark supporter. Only Kaeda has drawn moves.

## 8. What was tried and did not work

| Tried | What happened | So |
|---|---|---|
| Group away-31 | Red: `ClockTests.OneLineAMinute`. The fake clock came back before a timer had rung when another thread set one (6 to 61 of 20,000 tries, 0 after the repair) | PR 321, not a second run |
| Buying enemies and Maren at once | The tool stopped them: it knew only painted showcases | R116 and PR 315, not a way around |
| Lowering the first-wall test to 35 of 40 | Refused: it would hide a real weakness | T-237 and the branch of part 4 repair the game |
| Asking the person three times about one dollar | They were annoyed, rightly | R115 |
| Comparing our pages with the reference at different moments | Gave a wrong picture | Matching moments, real fights |

## 9. Open questions for the person

Do not press; bring one only when work truly waits for it. T-183 proposes that while the price of a refunded direct pull is owed, no other pull can be bought directly: yes or no; chapter 1 of the story (`docs/handoff/story-lines.md`); terms of Google's sign-in library (T-120) and Unity's purchasing package (T-121); Arts painting 0.8 or 1.6 seconds; drawn signs over fighters (T-135); heroes of lower rarity (today every summon has five stars); "3 refunds in 90 days" (T-204, before T-127); the 13 proposed heroes have no yes for painting. Parked with them: T-008, T-009, T-025, T-039.

## 10. Ready? Check yourself

You are ready when you can answer without looking: Why is main red, and what cures it? Which pull requests go in first, and which come right after? What must be true before the third files are built? What may be bought without asking, how much is left, and what must be on main before? Which two tests are red on purpose? What do you do if a head differs from the table?
