# Handoff, 29 December 2026

From the second orchestrator to the next one. Written because the weekly usage limit is close. Read parts 1 to 5 before you touch anything; the rest when you need it. It says what other documents do not.

**When sources disagree:** GitHub and the code are right, then `docs/RULINGS.md`, then this page. Marks: **[seen]** I looked myself, **[told]** a builder or reviewer reported it, **[think]** my opinion.

## 1. Where we are, in one minute

- **The game:** Fragments of Infinity, a mobile gacha RPG for Android first, Apple later (R99). Side view fights with a big boss, raids for up to four, painted menus, pixel figures. Function and feel follow one reference game; look, names, story and texts are our own.
- **Done:** 204 of 242 tickets are on main: the fight, server, accounts, wallet, summons, growth, equipment, quests, raids, arena, guilds, friends, missions, mail, first week, ten hero kits, Kaeda with drawn moves and painted fire, a robot that plays the first seven days, an installable Android file and a server that runs on a Windows PC.
- **Not done:** drawn moves for the other heroes, drawn enemies, human-made menu skin, sounds, music and Japanese voices, real payments, cloud server, store builds.
- **Main is healthy again [seen]:** group away-32 (318, 321, 309, 310, 313, 320, 311, 315) was merged on 29 December. The red part "art" is cured.
- **Group away-33** (316, 314, 317) the repair of the first wall (326) and T-239 (323) are on main too. Nothing approved is waiting.
- **The goal now:** the third files for the person's test in BlueStacks, then a loop of human testing and repair.

## 2. How to start (ten minutes)

1. Make sure you are the only orchestrator: ask the person whether the old chat is stopped, if they have not said so. Never two at once.
2. `cd` into the checkout, `git fetch`, `git log -5 origin/main`, read `AGENTS.md`, `PROGRESS.md`, this page.
3. `git lfs pull`, `bash scripts/setup.sh`, `export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet`.
4. Look at every open pull request and compare its head with the table in part 3. A head that differs was pushed after this page: find out what changed before you merge.
5. Check the limit: nobody can see the percentage from a session. `get_session` shows only `status` (`allowed_warning` means close) and when it resets.
6. Tell the person in five lines what you understood and what you do first. Then begin, without waiting.

## 3. First work, in this order

**Steps 1 and 2. Done:** groups away-32 and away-33 are on main; T-236, T-218, T-237, T-238, T-225 and T-206 are merged. Approvals are given in chats, not on GitHub: tables like these in this page are their record.

**Step 3. Unity.** The merge starts a client run (40 to 60 minutes). It must be **wholly** green. The run of `b3ee0224` (52464834571): **all tests passed**, the effects too; red only in "Measure the pictures", 132 layout faults on units, equip, equip-columns, prepare, unit-enhance and unit-evolve (tap areas of the four members 300 wide on a step of 271, level plates outside them, "Team 1", "MAX", Bar on Tag). The page looks right [seen]. The repair, PR 328, is on main since 08:04 (`98805711`); run 52478111395 is the first that contains it: 0 layout faults, no test failed, but red, because Unity's own build program broke off ("Internal build system error") before the tests of Story began. No cause found; PR 331 (one more start for exactly that, with a warning) is approved or in review. Since then PR 329 is on main; its run 52490246151 (`72426f54`) is the one to wait for. **Merge nothing that touches `client/**` until it is wholly green and the files for the person are being built.** Repair the pages, never the meter.

**Step 4. The third files for the person.** Both files must come from that same green commit. A start with `ref=main` builds whatever main is at that moment, so save no notes in between and compare `git rev-parse origin/main` first; afterwards the `head_sha` of both runs has to be that commit.

```
gh api -X POST repos/confluence-mgmt/gacha-rpg/actions/workflows/phone.yml/dispatches -f ref=main
```

```
gh api -X POST repos/confluence-mgmt/gacha-rpg/actions/workflows/playtest.yml/dispatches -f ref=main
```

 Send links and the short steps from `tools/phone/README.md`. They hold the second files (commit `3de60dda`, runs 52426636764 server and 52426631639 app, until 5 January) and have not said whether they tried them. **What they report comes before everything else.**

**Step 5. Drawings (money: part 6).** Buying is open. T-241: go on with the hound, then knight, shield bearer, mage (part 4). Look at each sheet yourself before the next is bought. T-240: Maren's bodies first. One branch buys at a time: let one finish its order before the other begins.

**Step 6. Then:** the small pull request of part 4; T-242; T-145, then T-226, T-141, T-196; T-231 (pass), T-232 (expedition), T-233 (hand-over folder for hired people); T-217, T-220 to T-223; T-193, T-148, T-149, T-153, T-166; second round of the test team (`docs/tickets/test-loop.md`); new side-by-side pictures with the reference, of matching moments and from a real fight.

## 4. Unfinished branches

| Branch | State | What is next |
|---|---|---|
| `claude/T-240-maren`, PR 327 | All 18 bodies bought, mended, packed and kept [seen]; named exceptions of the hair measure: raise, hip, float, sweep, hurt, win, recoil, bring. The water column is bought (both tries used) [told] | Look at painted water against code water with two blind judges; lantern must hang on the crook; full check green; then review. The reviewer says whether the comparison with the still's face replaces the hair measure (its search step was made finer after a near miss: `command`). A hero of one's own with a body but no painted effects still counts as the painter: settle it here. All of T-240 below 1 dollar |
| `claude/T-241-enemies`, PR 322 (draft) | Hound complete and accepted [seen]: `stand_2`, `moves_a_2`, `moves_b`, packed in five elements, seen in a fight drawn by the test renderer. Kaeda stands before him now, accepted [seen]. Knight: both tries used; `stand` has the good helmet, `stand_2` the good hands and body: joined by code (`stand_joined`), accepted [seen]. The rule that lets it go along is on main (PR 330): it has to be recorded with `--script` and approved with a `--why` naming for each try which fault is gone. Plans for his two sheets and guides for shield bearer and mage accepted [seen]; ordered on 29 December, 09:07: knight A, knight B, shield bearer stand, mage stand, one by one. Their moves only after a look at the stands. Never work round the lock. Red on purpose until all 17 pictures exist: `EveryEnemyHasAFigure`. Unity has never compiled it | At most 4 dollars, 0.54 spent by 07:25. **The way:** an accepted stand plus a pose plan of single outlines (`art-src/worlds/README.md`); the generator copies the guide's shapes. Labels on faces (29 allowed) are being repaired in BattleOverlay. Then shield bearer, mage, captain's crest, blind judges, review. Paid commands need `FAL_KEY=proxied` in front |
| Auto equip behind the glowing button (no branch yet) | The first-wall repair itself is on main (PR 326): after a defeat the button leads to the Practice Yard until the team is 5 levels higher. 199 of 200 new players got past 1-10 before the review's repairs, 50 of 50 after them [told]. Later walls not measured | Auto equip as a small pull request of its own; measure the walls after 1-10 |

Follow-ups of the approved ones, none of them stops a merge:

- **316:** its exception for the missing power number goes with T-242. Energy +1 always allowed in Purse; Forge without Back; "and 13 more" by amounts; energy below zero reached; the robot as its own part of the check; a comment on chance. If the first wall is ever red by chance alone, the least goes from 45 to 44 of 50, with the numbers written down.
- **317:** no test notices results on the bright ground (must-hold 12), a friend count kept for the next player, `SoftAtRest` of the ranking, words of Options in the middle; `RankingList` loses a place when a player leaps out of the loaded pages (about 1 of 10 lists); on the map the dark end covers part of the "Smaller" button; `AutoSettings/README.md` names an old folder.
- **314:** a test that `EvolvePage` opens on the price somebody was led to; one that a material still to come does not count as earnable.
- **313:** stages 18 and 39 are outdated in a text; `AfterTheStory` counts story fights; a test for the button below the waking level; `SidesTests` with Arts; a comment in `Fights.cs`; `hitMinBp` 300 only for two bosses.
- **323:** its builder saw three sparks differ by 2% in one of 50 pictures of Kaeda alone, the reviewer none in 6,120; "Optimize" (tests compiled optimised) can come with times before and after.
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
- **Money:** only the fal.ai credit that is there: 36.63 dollars, read on 29 December, 07:48 UTC. No top-up, no subscription, no other seller. One branch buys at a time, the ledger is kept, `docs/ART_NORTH_STAR.md` binds before every purchase, one try before a series.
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

You are ready when you can answer without looking: What has to be green before the third files, and where do you look? What must be true before the third files are built? What may be bought without asking, how much is left, and what must be on main before? Which two tests are red on purpose? What do you do if a head differs from the table?
