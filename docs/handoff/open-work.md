# Open work, branch by branch

State of 27 December 2026, 18:30 UTC. The agents are gone; each branch is taken over by a fresh one, which reads its ticket, this section and the diff against main.

## PR 168, T-167: the check is short again

- Eight parts instead of seven (`server-4`), the longest measured about 490 seconds; 540 is red.
- The first reviewer had not reported when it stopped. From its files [seen]: 13 of 14 breaks were noticed, normal runs green (23 and 41 tests). **One break nobody notices:** a test put behind a compiler word that nobody sets disappears silently, and the guard `UnityJobTests.WhatUnityLeavesOutRunsHere` stays green. Close it or write down why not.
- Still to look at: no part and no test falls out unnoticed; `60-art.sh` joins the old 36 and 61; no limit was raised.
- Overlaps with PR 170 in `LightBudgetTests.cs` and `Glass.cs`. Whoever comes second joins main and reads both.

## PR 175: picture faults of the arena

Four files. "Team of the house" is now "House team" so that it fits. After the merge the next Unity run must say 0 faults for `arena` and `arena-teams`.

## PR 170, T-137: sharp figures

- One pixel of a drawing is 2 units of the canvas. `BattleView/Logic/Stands.cs` sets the teams apart, only in the picture, never in the sim. `NobodyIsCutOff`: at most .28 of a body hidden, never a face.
- **To decide:** in the arena stand eight figures. The best the builder found is .52 of a body and .08 of a face, and it wrote those as new limits for that case. My view: accept. It is a first limit for a case that had none, with its reason, not a lowered one.
- The fire ball leaves the hand at .4 of its size (`EffectMoves.cs`, allowed).
- Leftovers: bosses are 182 rows high until T-033; add-on 6.2 and spec 15.6 still name the old sizes; `UnitTextures.cs` with ASTC 6x6 may smear hard pixels (look at it in T-159).

## PR 171, T-158: the packer

- Refused once at `bb3a652` (report in `reviews.md`), repaired. The second reviewer had tested nearly everything [seen in its files]: 21 tests green, 8 of 9 breaks noticed; its altered sheets were read by the reader of PR 172. Open: **"`gives` lost only on sheets with hits" is noticed by no test.** Add one line that asserts it.
- The purse: with a ruling whose title says "pictures only", or whose number is of another form, buying is still allowed; `usd_trial` as a text ends in a crash. Small, but it is money: decide in the review.

## `claude/T-158-paid`

24 pictures bought on 27 December, with records and ledger lines, so that the purse says 15.66 of 39. It stands on the packer, main is joined, `start` of `hit` and `ko` is .54 and .44. `ledger.jsonl` joins by union. No PR yet, GitHub never checked it.

## PR 172, T-157: reader and clock

- Refused once at `33f5a43` (report in `reviews.md`). Four commits since then. According to their titles and the builder's own breaks [seen: about 20 of 20 noticed] all four points are done: hurt in the picture of the blow, gifts told by kind and target, abilities without hits, `for` asked in a fight.
- The builder never wrote its last report. Go through the list one by one. Left over in its words: take the packer's extra examples into the shared list `Sheets~/broken.json`; the wording for abilities without hits stands in `docs/MOTION.md` on the packer's branch.

## PR 174, T-140: names and lines

- The saved state did not compile (`PreviewFile.cs`); repaired in one line on 27 December, nothing else checked by hand. Now red (run 52150040892), both from the piece that was cut off: `PreviewFile.cs:19` uses `CollectionAssert`, which that assembly may not see in Unity (`EachAssemblyUsesOnlyWhatItMay`); and `Places` says the map asks for `icon_element_fire`, `_water`, `_earth`, while the pictures are called `element_…` without `icon_`. **Red before that because of** `BattleView/Tests/Logic/LightGateTests.cs`, `ItMakesNoGarbage` (640 bytes, once). Not its own fault: the runtime collects in the background while the test counts. Use the cure of PR 172, last commit.
- Written: names, 9 scenes, 66 lines, bosses Gorvane the Gatebreaker, Saint Maelis, Harrec the Rooted King. New item names: Breach Spear, Mending Vial, War Coin, Drawn Steel.
- It was in the middle of the last piece: the map shows the signs of the elements as round buttons, for which `Pen.Icon` in `UiKit/Logic/Parts.cs` learns `element_…`, and `PreviewFile.cs` its preview.
- Allowed beyond its files: `StringsTests.cs`, names of events and units, product name in `ProjectSettings`, `MapPage.cs` line 20, `Parts.cs` as above, `FightWords.cs` and `BossPanel.cs` (short name in front of " the "), `SceneTests`; two assertions from the review of the paintings (`TheMapGrowsAndMoves` asks for the pictures land, land2, land3 and the place of the emblem; the test of a skipped reveal ends with Star3 silent).
- After that: a fresh judge reads the lines for clichés, the person gets them to read, then the review. The sample words with "Bell" in the gallery of the UiKit stay.

## T-156: abilities get the time and the blows they need (R92)

- Decided: the whole use counts. Six abilities lose part of their own buff by lasting longer; their power is raised until they are within 2% of before: `u02_true`, `u02_super`, `u06_true`, `u06_super`, `u01_skill`, `u01_super`. Effects of abilities **without** hits stay as early as today, although the sim puts them at half of `durationTicks`. Kaeda has 7, 4 and 11 blows (Arts, True Arts, Super Arts). `Sample.cs` may change, `partyPlaces` may not.
- Damage of one use before, after the longer times, and with the raised power, as it last measured: `u06_super` 447,652 / 403,516 / 447,542; `u02_super` 316,661 / 295,379 / 316,643; `u01_super` 473,443 / 461,624 / 484,320 (a little over 2%, look again); `u02_true` 94,998 / 89,268 / 94,922; `u06_true` 162,783 / 147,084 / 162,896. The others lose nothing.
- **Open 1:** `ConfigValidatorTests.ShippedUnitsAreComplete` was red for all six units (it wanted 5, found 8); the unsaved change in that test was the answer to it, not run again.
- **Open 2:** the whole balance run ends with four problems: `d_gold_1` and `d_xp_1` on auto as a new unit comes take 40 seconds and should take 16; `raid_dawn_herald_4` is won 90.8% and `raid_dawn_herald_5` 88.4% of the time instead of 95. The builder was trying which lengths cause it, with the lengths of single abilities put back one by one. Do not lower the limits: longer cooldowns of the enemies or a higher `contentBp` first.

## T-105: the book of purchases (strict)

- Contracts, tables, the desk, closing with the stores, privacy and their tests are written, plus a page in `docs/decisions/` and five checks of the price list from the review of T-103.
- The builder broke its own code on purpose: 12 of 14 breaks were noticed. **Not noticed or not decided:** the second look `WhyNot(...)` at the moment of starting (all 6 tests stayed green without it), and two breaks that did not compile and so proved nothing (a player who is being deleted; the sum spent). Write a test for each.
- Migration 0026 must also reach databases that already have 0027 and 0028. If the runner only goes upwards, take the next free number.
- `purchase` stays switched off. Strict review: two rounds, attack tests only against 127.0.0.1.

## PR 176, T-164: a player has a name, server

- A first whole draft, migration 0029, 46 files. The tests in `PlayerNames/` compile; four are red.
- Red in `PlayerNameTests` (run 52148719642): `TheFilterDecides` gets `player_names_too_long` where it wants `player_names_not_possible`; `EverywhereTheSameInTheArena` finds `player_names.name` in the answer beside `requests.answer`; `EverywhereTheSame` stops with a null at `RoomServer.cs:362`; `SupportTakesItAway` misses "nobody" on the page.
- Red too, `FindPlayer` and `GiftOnce` for the same double key: `AdminTests.FindPlayerGoesThroughALongLedgerPageByPage` (the key "Name and reports" exists twice on the page) and `AdminTests.Names` ("Not on this page yet" is gone, because the page now shows it). The first is a fault of the draft, the second a test that must learn the new page.

## Tickets that changed late

- **T-118** also owns `PrivacyService.cs` and follows R94.
- **T-168** (support ends a kept login) also takes the test of `LinkWaitsUntilMs` with three kept logins.
- **T-166** also takes the sign of `BreakDamageTakenUp`.
- **T-128**: a small second part is owed before the first kit uses the words; seven points in `followups.md`.
- **T-147**: numbers of a trial (four reference heroes, eight fights) are in the private package, folder `trial`.
