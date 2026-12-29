# Handoff, 29 December 2026

From the second orchestrator to the next one. Written because the weekly usage limit is close. Read parts 1 to 5 before you touch anything; the rest when you need it. It says what other documents do not.

**When sources disagree:** GitHub and the code are right, then `docs/RULINGS.md`, then this page. Marks: **[seen]** I looked myself, **[told]** a builder or reviewer reported it, **[think]** my opinion.

## 1. Where we are, in one minute

- **The game:** Fragments of Infinity, a mobile gacha RPG for Android first, Apple later (R99). Side view fights with a big boss, raids for up to four, painted menus, pixel figures. Function and feel follow one reference game; look, names, story and texts are our own.
- **Done:** 205 of 242 tickets are on main: the fight, server, accounts, wallet, summons, growth, equipment, quests, raids, arena, guilds, friends, missions, mail, first week, ten hero kits, Kaeda with drawn moves and painted fire, a robot that plays the first seven days, an installable Android file and a server that runs on a Windows PC.
- **Not done:** drawn moves for the other heroes, drawn enemies, human-made menu skin, sounds, music and Japanese voices, real payments, cloud server, store builds.
- **Main on 29 December [seen]:** group away-34 (332, 334, 333, 336, 335) is on main since 10:49 (`1207fc20`); its Unity run is 52504455146. Main's plain check is green; **Unity's run is not yet wholly green** (step 3).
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

**Step 3. Unity: one wholly green client run.** A merge that touches `client/`, `sim/` or `shared/` starts one by itself (40 to 75 minutes). Three things have stood in its way today, in this order:

1. `b3ee0224`: 132 layout faults on six pages. Cured (328, 329), 0 faults on 108 screens since [seen]. A plain test, PlacesTests, now sees such faults before Unity. Repair the pages, never the meter.
2. `98805711`: Unity's own build program broke off ("Internal build system error") before the tests of Story began. No cause found. PR 335 starts once more for exactly that, with a warning, and then writes what else was running: **if that warning appears, have the log read.**
3. `72426f54` (run 52490246151): `Game.Impact.Tests` over its 240 seconds on a slow machine. No test failed. Cause: the second light count of T-239 costs about 1.2 ms a picture under Unity's Mono (218 s instead of 165). (a) PR 338 takes four tests of pure arithmetic out of Unity into the plain check, about 90 s expected, approved at `db73ea1e`; (b) from session `zfa49MAUsgKTejfRRu`: the count itself becomes cheap, measured under Mono, because a phone pays it too. The next groups near the limit are BattleOverlay (158 s) and ArenaScreens (113 s): session `zdm1PhAC4HgaPbDBJY` shortens them. **The limit of 240 s stays.**

After (a) is merged its client run is the one to wait for. Merge nothing that touches the client from the moment it is green until the files of step 4 are being built.

**Step 4. The third files for the person.** Both files must come from that same green commit. A start with `ref=main` builds whatever main is at that moment, so save no notes in between and compare `git rev-parse origin/main` first; afterwards the `head_sha` of both runs has to be that commit.

```
gh api -X POST repos/confluence-mgmt/gacha-rpg/actions/workflows/phone.yml/dispatches -f ref=main
```

```
gh api -X POST repos/confluence-mgmt/gacha-rpg/actions/workflows/playtest.yml/dispatches -f ref=main
```

 Send links and the short steps from `tools/phone/README.md`. They hold the second files (commit `3de60dda`, runs 52426636764 server and 52426631639 app, until 5 January) and have not said whether they tried them. **What they report comes before everything else.**

**Step 5. Drawings (money: part 6).** One branch buys at a time. First the four water shapes of T-240 (about .03 each, everything prepared), then finish the review of T-241. Look at each picture yourself before the next is bought.

**Step 6. Then:** T-145, then T-226, T-141, T-196; T-231 (pass), T-232 (expedition), T-233 (hand-over folder for hired people); T-217, T-220 to T-223; T-193, T-148, T-149, T-153, T-166; second round of the test team (`docs/tickets/test-loop.md`); new side-by-side pictures with the reference, of matching moments and from a real fight.

## 4. Unfinished branches

| Branch | State | What is next |
|---|---|---|
| `claude/T-240-maren`, PR 327 | All 18 bodies bought, mended, packed, kept [seen]. Named exceptions of the hair measure: raise, hip, float, sweep, hurt, win, recoil, bring. The painted water column and the jet are in and good [seen]; two blind judges preferred painted to code water, one gave it 6.5 of 10. Still code water, and it looks cheap beside it: floor rings, crescents, waves, ribbons. Two parts of the check were red at `b20ebbe5` | Cure the red. Buy `water_burst`, `water_wave`, `water_slash_a`, `water_pool` (`tools/motion/shapes_water.json`, free check passed; how: `tools/motion/README.md` and the text of the pull request), one try each, a second for a named fault. Then measure the light limits again (a stand-in broke them in Arts and Super), new film, blind judges beside Kaeda, review. The reviewer says whether the comparison with the still's face replaces the hair measure (its search step was made finer after a near miss, `command`). A hero of one's own with a body but no painted effects still counts as the painter: settle it. .448 of 1 dollar spent |
| `claude/T-241-enemies`, PR 322 | **All 17 pictures of the five enemies are there**: hound, knight, shield bearer, mage, captain. The stands and the knight's moves were looked at and accepted [seen]; the moves of shield bearer and mage, the captain's comb and the strips of the fights not yet [told]. Check was wholly green at `611b81c6`; later commits place numbers and blows | Look at `strip_*.png`, or draw them again (`art-src/worlds/README.md`); blind judges; independent review; Unity has never compiled it. 1.16 of 4 dollars spent |
| Impact tests and light count, two pull requests from session `zfa49MAUsgKTejfRRu` | Ordered 29 December, 10:40 (step 3) | Review, merge (a) first |

Follow-ups of the approved ones, none of them stops a merge:

- **Auto equip (332, 334):** 200 simulated new players: 1.0 worn items before, 2.6 now; 1-10 at the first try 7 before, 24 now; within three tries 199 [told]. The walls after 1-10 are not measured.
- **330:** a `why` that is a list in hand-written papers ends in a TypeError, not in a refusal with words.
- **316:** Energy +1 always allowed in Purse; Forge without Back; "and 13 more" by amounts; energy below zero reached; the robot as its own part of the check; a comment on chance. If the first wall is ever red by chance alone, the least goes from 45 to 44 of 50, with the numbers written down.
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
- **Never merge these old branches:** `claude/T-063-admin`, `claude/T-006-*`, `claude/T-072-try-red`, `claude/T-039-directions`, the first T-036 branch, `claude/unity-build-program-broke-off` (a made-up serial in it turns the search for keys red for good; 335 replaces it).
- **Money:** only the fal.ai credit that is there: 36.02 dollars, read on 29 December, 09:25 UTC, before the last sheets of the enemies (about .3). No top-up, no subscription, no other seller. One branch buys at a time, the ledger is kept, `docs/ART_NORTH_STAR.md` binds before every purchase, one try before a series.
- **One-way doors wait for the person:** other spending, legal terms, publishing, deleting data, accounts and keys, messages to others. Accepted so far: Google's terms for the Android SDK and NDK only (R101).
- **The repo is public:** no keys, no personal data, no name of the reference game's characters or players, no picture or recording of it, also not in a prompt, a generator or an upload. Cloud machines never get those files.
- Nothing by strangers as skill, plugin, prompt pack or MCP server (R24). Attack tests only against 127.0.0.1.
- A ruling whose title names money must be matched in `tools/art/jobs/settings.json` (`usd_trial_ruling`) in the same step, or main turns red.

## 7. How the work runs

- **Merge one:** out of draft (`gh api -X POST repos/confluence-mgmt/gacha-rpg/pulls/<n>/ccr/ready_for_review`), then `bash scripts/merge-pr.sh <n> <full commit>` in the background with two hours of time. **Merge several:** `scripts/merge-group.sh <name> <n>:<commit> ...`, joined left to right. Exit 0 done, 1 red, 2 refused or clash (nothing pushed), 3 no answer. One merge at a time, and no notes pushed to main while it runs.
- **After a merge:** fast-forward main, set the tickets to `merged` in `docs/tickets/README.md`, fix `PROGRESS.md` (under 80 lines), then `bash scripts/save-notes.sh "<text>"`.
- **Only `gh api` (REST) works.** News of a pull request reach only one chat.
- **Unity queue:** one run at a time, only the newest waits; a merge starts one only if it touches `client/`, `sim/` or `shared/`. The build for the phone took 45 to 65 minutes on 28 and 29 December.
- **Builders on cloud machines** (the person allowed them): made with `create_session`, read with `list_events` (kinds `result`), continued with `send_message`. Reviewers do not always write back: read their last result.
- **Reviews earn their cost.** The reviewer plants faults and sees whether a test turns red. Give the exact commit. What is pushed after an approval is looked at again.
- **Pictures of pages without Unity:** `dotnet test client/Dotnet/Tests --filter "FullyQualifiedName~PreviewTests"`, then `client/Assets/Game/UiKit/Preview~/preview.mjs`.
- Numbers are handed out only by you. Next: ticket T-243, ruling R117, migration 0051.
- Heroes in config: u01 Kaeda fire attacker, u02 Maren water supporter, u03 dark attacker, u04 earth breaker, u05 light healer, u06 fire sub attacker, u07 earth defender, u08 fire sub attacker, u10 water attacker, u14 light supporter, u15 dark supporter. Kaeda's drawn moves are in the app; Maren's bodies are drawn (PR 327).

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

You are ready when you can answer without looking: What has to be green before the third files, and where do you look? What must be true before the third files are built? What may be bought without asking, how much is left, and what must be on main before? What do you do if a head differs from the table?
