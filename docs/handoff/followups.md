# Small things without a ticket

Collected from reviews. Take them along when a ticket touches the place. Nothing here blocks.

## Before the first kit uses the new words (one small PR, second part of T-128)

1. `tools/validator/LinkCheck.cs:280`: `cooldown_cut` has no upper limit. A skill of 360 ticks that cuts 360 off itself starts 164 times in 60 seconds instead of 5; two units cutting each other do the same. Refuse a cut that is not clearly smaller than the cooldown it can reach, counted for a whole team.
2. `EffectFromConfig.cs:43` (`WhyNot`) still passes `break_damage_taken_up` on self or allies, `break_damage_up` and `healing_up` on enemies, `break_damage` of an enemy on heroes.
3. `LinkCheck.cs:309`: a `heal` without `durationMs` on a passive pays every second for ever but is checked as "at once". The README is wrong there too.
4. `StatSheet.cs:33`: without `hash.Add(_values[kind])` all tests stay green.
5. `EconomyCheck.cs:222` and `LinkCheck.cs:266`: no test for `break_damage` and `break_bar_cut`.
6. `BreakModule.cs:75`: the second factor can overflow with an absurd config; a limit in the schema.
7. On auto a unit may spend Arts on a revive when nobody is down. Prove it, repair it, the hash of today's fights stays.

## The fight

- Tests missing from the review of PR 130 (light, R87, R91): brightness of `CutInShow.StayWeak`; `Fight.Darken` and `Covers.GoThroughTheGate` with a full gate; `Keep` and `Drop` in `ImpactShow`; `LightLimits.CoreEnds` compared with .5, not with itself. PR 168 has `TheGapsOfT029`: probably done there.
- When a wave falls in the middle of an ability its sheet stands up to 3 seconds. `Captures.Save`. Break stones pile up; `raid_core` is used by nothing. `mostBreaksAtOnce` belongs in `growth.json`; stones into the mark of a unit.
- `InHole` in the judge of the bots ends at `hole.To` plus a measured lag. Heal limits count per row only.
- `Comfort` 90 on screens with 90 Hz. Settings for cut-ins; an entry in Options to skip all scenes.
- Card of a fallen unit (`CardPanel.cs:119`): the word on the white band has 3.1 to 3.5 to 1 and needs 4.5.

## Screens

- `BannerView.cs`, Pull, `Desk.Load(this)`: a test with a pop-up over the banner when the answer comes. `QuestFight.cs`, `TellOfTheOld`: add `|| desk.Busy`.
- Guild page: words inside the ground, ground ends above Leave. "Join a room" is 4 units too large in Grenze. Accented letters that lean out have no room yet: matters for other languages.
- Portraits of units by hero in `Menu/Logic/Things.cs:58,61`. The crown sign is missing. Eight banner and currency pictures (T-095). A banner page that is covered keeps its pictures. Map chapters from 4 on repeat the three islands.
- A touch that the system takes away counts as a click in the UiKit. Double ids in the window that chooses a unit. The places of a quest are counted twice (T-085). Result pages after "Later" (T-078). `MenuDesk.Lost()`.
- An arena fight that ran out is told twice when the page opens again. In the arena `AskToContinue` must say no. A pull's news are lost when the app closes before they were read. `LiveMatchTests.ItCanBeSwitchedOff` may be shaky.
- Worlds 9, 23, 26, 27 and the enemy names like Pell Quickwick want a second look.
- Arena (review of PR 175): `strings/text/arena.en.json` `arena.rewards.house` should say "For a win over a house team". Tests missing for `ArenaPage.cs:119` (`Below` removed or 1700) and `:106` (Season back at 652).

## Server and money

- `privacy_devices.correction` is always 0. A goodbye without a code can leave a lobby that was joined from another phone. `pg_locks` tests, lock 63, `BoxTests.CountAsync`.
- Economy: an extra copy gives 10 tokens where the plan says 50. The economy README says 84% for 438 crystals, it is 83%.
- Product ids are final before the store accounts exist. Real tokens of Apple and Google were never tried.
- Word filter: a harmless word may begin at a big letter; an accented harmless word (town, es.txt 25); letter and digit as one run; the French pair in `[inside]`; `NoTextIsSlow` for a space with sharp s takes 363,200 steps, set 500,000.
- The run with a thousand players (T-051) again before launch.

## Tools and builds

- Review of PR 168 (all small, one PR): `UnityJobTests.WhatUnityLeavesOutRunsHere` does not see a test behind an `#if` nobody sets (parse once more with the `#` lines blanked). `ImpactShow.cs:732`: no test when `Keep` runs for `Element` only. `LightGate.cs`, `Shows`: no test when `isAlone &= !isOther` is gone. `test_check_parts.py`: also require that each `tools/**/tests` folder is run.
- T-102: a test with a pretend Unity that hangs; mode 700 of `~/.unity-sign-in`; one `::warning::` line for a second start; `ActualValueDelegate<int>` in the README; `install-unity.sh` loads again when the transfer breaks (curl 18).
- T-154: `-fsSL` and a 408 case in the install test; the guard `ran` in `30-sim.sh` and in the steps of rules and tools.
- T-093: `[Check]` found by reflection in every file; `conflicts.sh` goes on after a branch it cannot try, `--prune`, `core.quotePath=false`. The first Android build must open a fight once because of `config/files.txt`.
- `turn.sh`: short runs leave lane 0 free for `--long`. `docs/FOR_THE_LAWYER.md` onto the list of notes in `scripts/lib.sh`. The version of Newtonsoft stands in two places by hand. `NumberLetters`.
- T-090: a place that hangs for ever keeps the save button off until the app starts again.

## Before launch

- At least four, better six heroes with 4 stars before the worldwide launch (`docs/POWER_PLAN.md`, part 7). Not planned yet.
- New events before 26 April 2027, with real dates.
- "Arts", "True Arts", "Super Arts" get our own words, as the spec plans. Credits and licences page. What the stores ask for in Phase 12 of the roadmap. The name of the app in the store texts.
- `Admin__Secret` is made with `openssl rand -base64 32` when the cloud server is set up (T-009); port 5900 is never open.
- A second, serious expression for each hero costs a few cents.
- The first PixelLab key was once pasted into the entry of fal.ai: the person was told to delete it there.

## From the last review of PR 171 (T-158)

- Into T-170, before the next stop or cut of money is written: `purse.py:21-28` passes over a newer ruling whose number or title is odd (`R-101`, or a title such as "Pictures only"). Refuse every table row whose first cell is not `R<number>`, add `buy, bought, purchase, pay, paid, pictures only` to the title words, with tests. Until then `tools/art/jobs/README.md:62` promises too much.
- Into T-170: no code asks for the person's yes yet (R95, R97). The orchestrator does.
- Missing tests, code right: `usd_trial` as text or NaN (`job.py:195`); `gives` with hits; `x1` counted from hero or weapon, and `behind` (`motion.py`); `motion.json` written last (`parts.py`); the size limit after writing.
- `claude/T-158-paid` comes next: until it is in, the purse counts 14.60 instead of 15.66 dollars.

## From the last review of PR 172 (T-157)

- `MotionShow.cs`, `Seat.Flinch`: a blow that stuns the hero during his own ability never shows `hurt`. No enemy stuns today. Into T-159 or T-163, before one does.
- Missing tests, code right: `Gifts.cs` (`Remember()` after each tick, source or end of a heal each second, size and length of a buff, `OtherAllies`, `AllEnemies`); `MotionShow.cs` (a blow around `tail`, while he acts without a sheet, `hurt` giving way to walking); `MotionSheet.Opens` upwards.
- The cure for the garbage count is harmless, but the fault could not be made again, so its effect is not proved.

## From the last review of PR 174 (T-140), one small PR

- `story.s3_1.before.7`: "at the market" is wrong, they spoke in the street of 1-6. Same in `docs/handoff/story-lines.md`.
- A test that ties each text key to `story.<stage>.<when>.<number>` and each line to its speaker; a scene moved to another stage stays unnoticed today.
- `Letters.Fit` for the words of every stage row.
- "Gacha RPG" still stands in the title of `docs/GACHA_RPG_SPEC.md` and in `.gitleaks.toml`.
- Hooks left at null by `PrepareTests` (`QuestFight.GoOn`, `QuestFight.Over`) and `FakeRooms` (`RoomPlaces.ShowFight`), see T-169.

## From the last review of PR 181 (T-172), taken along with T-170

- `tools/art/judge/README.md:34`: the judges of exam 1 got a longer message than those of exam 2 ("It is your whole task. Open nothing but that file and the pictures it names. Your final answer is only the JSON object it asks for."). Quote both.
- `tools/art/judge/__main__.py:75`: a test through the command (`--key`, `--answers`) for an answer that names another observer's path.
- `exam.py:193`: an iris far outside the eye in both eyes (412 of 100) reads "fine"; make it "unclear".

## From the last review of PR 176 (T-164), one small PR

- `ReservedNameTests.Refused`: "Piayerl Bob" does not guard `Closes` (`ReservedNames.cs:68`); try "PiayerlBob" and see it go red with the rule broken.
- The client test `SheetTests.NoGarbage` counted 6280 bytes once in CI (`08ce4dce`, only config changed) and passed on the next commit. T-156 lets two such tests run alone because collections of other threads were counted: see if the same cures this one.

## From the last review of PR 180 (T-171)

- For the brief of Kaeda's Arts: "rests on the hip"; the fingertips of the mannequin hover slightly over the coat.
- Whoever poses the next hero looks at the hands: `together` 2 and `cloth` 1.5 in a pose file, a finger 40 degrees sideways and a thumb 70 degrees across the palm still pass.
- `pose.py`: two weights of the finger search have no test.

## From the review of PR 187 (T-156, heaviest blow)

- `Impact/.../EffectsTests.cs:159`: two breaks stay green: `>` for `>=` in `HeaviestOf` (no ability of today has a tie at the top), and keeping the room for the last blow instead of the heaviest. One case with a tie, one run that taps only True Arts.
- `BalanceTests.cs:147` (`PaceStaysWithU06`) is loose: u06 with 20% less power passes. 1,000 fights, 5 points, 5% in time.
- For the balance ticket (T-134, T-147): u06 third instead of second, with the builder's gear, wins only 67 to 71%.
- In a party whose Arts are True Arts, 20 instead of 14 of 40 fights end with neither edge light nor burst.

## From the last look at PR 185 (T-170, picture tool)

- The person's page: "4" and "3" nearly touch and read as "43"; "Is the hand at the left of the picture right" should say "well drawn"; question 2 names the color, question 7 "Is the shoulder plate at the right".
- A test for a rejected record whose line in refused.jsonl is missing (`_refused_before`).
- `settle` prints only "68 without a bill": say how many belong to this step and what to do.
- README: after one nano and two sunburst a repair (.62) is refused too, not only a third final, until the bills are read.
