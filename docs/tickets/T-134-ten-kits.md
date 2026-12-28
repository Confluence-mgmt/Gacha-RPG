## T-134 The kits of the first ten heroes

**User:** Ten heroes, each with a job one feels in the first fight, and none that makes another one useless

**Lane:** serial

**Read:** This file, `docs/tickets/first-ten.md`, `docs/POWER_PLAN.md` parts 2 to 4, `tools/balance/README.md`, `config/README.md`, spec 6.10, 7.4, rulings R33, R38, R48, R49, R54, R60, R63, R64, R69, R79, R82

**Borrows:** The function of ten kits of the reference game. Never its names, its texts or its wording

**Owns:** `config/units.json`, `config/skills.json`, `config/effects.json`, `config/power.json`, `config/banners.json`, `config/stages.json`, `config/enemies.json`, `config/arena.json`, `config/words/`, `strings/names/`, `strings/names.en.json`, `strings/text.en.json`, `strings/text/units.en.json`, `tools/balance/`, `tools/economy/open-findings.json`, `config/combat.json`

**Stays out of:** `sim/`, `server/`, `client/`

**Blocked by:** T-128, T-129, T-130, T-131, T-132, T-133, T-136, T-140, T-143, T-144, T-146, T-147, T-156, T-165, T-175, T-180, T-185, T-188
**Done when:**
1. u01 to u05, u07, u08, u10, u14, u15 are complete, all awakened, all with Super Arts; u06 is unchanged but awakened; u07, u08, u10 are the starters → `ConfigValidatorTests.ShippedConfigIsValid`
2. Each of the ten has its line in `power.json`, 90 to 105 points, at most 14 effects, one best and one poor kind of fight → `ConfigValidatorTests.PowerFile`
3. In place of the reference hero of its role each one: usual boss 75 to 105% of the pace, one kind of fight or team in which it is the best of its role, one with at most 90% → `HeroTests.TheFirstTen`
4. All limits of the balance tool hold again, the health of enemies untouched by hand → `scripts/check.sh`
5. The three best generators together stay at 8 gauge a second or less, also after three minutes; a new team of three starters reaches 1 → `BalanceTests.GaugeGoals`
6. Every starter with any three of the free draw wins 1-1 to 1-3 → `StoryBalanceTests`
7. The house teams of the arena are made of the ten, level 90 and 5 breaks at most; the median of a fight lies in 40 to 90 s again (R63) → `ArenaCheck`
8. Each True Arts and Super Arts text fits in two lines, and no ability name or sentence equals one of the reference game: checked by a reviewer against a list outside the repo → note in the report
9. The limited and the standard banner open (`closed` goes away): today no hero can be pulled at all. Both keep the promises of T-184 → `ConfigFilesTests.AHeroCanBePulled`

**Must-hold:** 1, 2, 4, 5, 6

**Notes:** Rewritten for R79. The table "Clearly best, clearly weak" in `first-ten.md` comes from a trial in a copy, where the effects of T-129 to T-133 were stood in for by the test program: expect it to move by some points. Two parts if it grows: first the five in config today, then the five new ones.

**From the review of T-131:** in the Arena a defender set to Arts or Super Arts never gets the True Arts that light her, an attacker on auto lights first: decide. Kaeda's passive 2 comes to about 90 characters in its box: look at it in Unity.

**From the review of T-129:** the unit page does not say an effect's question yet; needed before the kits. Missing tests: `SuperCritical` among the allowed bonuses, order of late critical effects, first use counted after the chance roll. **From the review of T-041, for the art of the thirteen:** the ten outlines have wobblier edges, stray specks of light in Veska and Halden, Orsk's front hand is a mitten, Kip's drawing hand cannot be seen, Pell and Garrick are the closest pair when small: colour must part them; Maren's brief has a garbled line.

**From the review of T-176, before any kit:** 14 effect lines on the wrong side still pass the validator. On enemies: `damage_up`, `def_up`, `mitigation`, `critical_up`, `arts_damage_up`, `physical_damage_up`, `barrier`, `gauge_gift`, `cleanse`, `cover`; on the own side: `def_down`, `atk_down`, `damage_taken_up`, `burn`. One list in `EffectFromConfig.WhyNot` says what is for which side; decide there about a drawback on `self`. Absurd sizes pass too (`healing_up` 100,000, `break_damage` 23,999), and some refusals name no hero.

**From the review of T-132:** there are exactly 64 `StatKind`s and one bit for each: a test must stop a 65th.

**From T-133:** `KitWords` does not say "up to", "each second", "in this blow" or "at most two layers" yet: needed before a kit uses them, else the unit page misleads.

**From the review of T-133:** the first kits need the words "up to" for a growing bonus and "each second" for a price; tests that auto play keeps a revive with a price each second and that `StanceFlow.IsWasted` ignores such a price.

**From the review of T-070 (Arena defenders):** 22 pairings are known as lopsided (`NoTeamIsUnbeatable`): house_07 wins every fight, house_08 none; the cheapest Arts lose 35 to 65% when only one side uses them (R104); healing teams defend by running out the clock (142 of 1,000 mirror fights): settle all three with the numbers of the heroes, and add a house team that only the new way of playing refuses, so that `Shown` in `ArenaTerms.cs` has a test.

**From the review of T-185:** Maren counts 56 against 40 planned and a cap of 50: her numbers must come down.

**From the builder of T-147:** the ruler holds the kits of 28 December: after the new ones run `--freeze <day>`, `--rows`, `--write` and change the sum in `RulerIsFrozen`. 200 fights leave 3 to 5 points in boss fights: use `--fights 2000` before a hero is refused over two points. To be cured here or in T-141, not only listed: free daily players who meet the fire giant for the first time are not awakened and win 34% by hand (50% is the least), and they need its drops to awaken; saving for Super Arts ends the giant in 49 of 83 s and the raids in 116 and 128 of 180 s; the last boss of Hard chapter 3 falls in 6 s and is stunned 53% of the time (40% is the most).

**From the review of T-147:** repeat `--freeze` until nothing changes any more (with today's kits it still moved "short" by 10% and "only while Broken" by 5% in health). "Wall" counts only fights that were won. `known-problems.json` compares only the start of a sentence: 53% stunned could become 99% and nobody would see it, so it must hold the number too. `RulerIsFrozen` changes no items, bosses or health of enemies: add them, with the four breaks nobody noticed (rows 30% off, the line "not awakened yet" played awakened, "±" without the four, the other three do not look again beside a hero). An easier giant for those who come for their first awakening belongs to this ticket.
