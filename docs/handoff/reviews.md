# Open review reports, word for word

Both changes were repaired afterwards. The second round goes through these lists.

## PR 171, T-158, round 1

REFUSED bb3a6521acacef91963cce9a8577381582cfbcb7 (PR 171, T-158). GitHub is green. Kaeda's real pack is sound; what blocks is what the packer lets through for the next hero.
**Blocks**
1. **Without `--parts` the packer checks almost nothing a sheet names** (`motion.py`, `sheet_of`, `drawings`, `write`; must-hold 2, and MOTION.md says it "refuses a sheet that names something unknown"). That is the documented command after every change. The effect `blitz` and the drawing `dance` are written with exit 0. PR 172 refuses `blitz` but accepts `dance`. A look `gold` or an unknown body key disappears silently. Fix: check names, words and keys in `motion.write`, with one known list per kind.
2. **The packer writes files the app refuses.** I read its output with PR 172 (33f5a43): of 34 altered sheets it wrote, the reader refused 29. Three can easily happen by accident:
   - last hit less than .5 s before the end: `tail` is longer than `length`
   - a camera line wholly before `start`: `for` is negative (dark and flood are guarded, the camera is not)
   - two drawings of the enemy closer than their in-between drawing: `for` is negative

   Also: NaN is written into the file, two body lines at one time, a line that is over before its hit, a comet without a goal. Fix: apply the reader's rules before writing, each with a test.
3. **`gives` is not held by a test.** I dropped it from the written file and all 10 tests stayed green. It works today (hit 6 arrives as `Gives` in PR 172), but R92 hangs on it. Fix: assert it in the output.
**Fix in the same commit**
4. Broken input often ends in a stack trace and "a fault in the art tools" (exit 3), not in words: no body, unknown enemy drawing, weapon state 9, hit without `cut`, no `length`, damaged .npy or .npz. The old pack did stay whole each time, and hidden code in a picture file never ran.
5. An empty showcase layer, an empty stones file (although `rocks` and `crater` need it) and a hero drawing of 512 instead of 256 (breaks R75) are packed. 100,000 effects in one sheet pass too: there is no limit on size.
6. If `--out/enemy` is a link, the packer writes through it and deletes `motion_*.png` there. This was the only way I found to write outside `--out`, apart from a temporary folder beside it that is removed again.
7. Four more breaks no test noticed: weapon tip not mirrored, camera not cut at `start`, old pictures left lying, `tones` and `soles` wrong (counted as two). So 14 of 20 breaks were noticed; restored code green (10, 24 and 6 tests).
**Purse:** I found no wording that allows more than 39 dollars without someone editing both the ruling and the settings. A newer ruling is missed if its row is indented, its number is bold, or its title differs; the old 39 then still holds. **Not every payment counts:** 24 paid requests of 27 December (about 1.07 dollars: sheets a to d, three tries of the fall, `giant_hurt`, 16 effects) lie only in the scratchpad ledger `motion/paid`, on no branch I found. The purse here shows about 14.4 by my rough count. Bring those ledger lines in before anything else is bought; `sheet_e` also names `sheet_a` as its source, which is not in the project.
**Good:** `motion.json` is identical to PR 172's copy, and its 17 tests pass with it. Three packs from real parts gave the same bytes. Budgets hold (.5, 5.92, 1.66 and 8.0 MB). All 8 sheets pass `check.py` (worst half .32). Both paid drawings match their records and ledger lines. No key, no path of ours, no name of another game found; joins main without conflict.
**Not checked:** the film itself (only the still comparison, small), `prep.py`, Unity, ASTC on a phone, the terms pages of the seller, T-156's ticks against these sheets. Worktrees removed; nothing pushed or commented.

## PR 172, T-157, round 1

**REFUSED 33f5a434509d967cd5cbf15384502cb3bc7767b0** (PR 172, T-157). The clock and the reader are sound. Finding 1 breaks the rule above all, and it is small to fix.

1. **Blocking: a blow on the hero is shown about half a second late, or never.** In `Tests/Sheets~/u01.json` (byte for byte the packer's file on `claude/T-158-packer`) `hit` and `ko` have `start: 0`. But the blow lies at .54 and .44: until then he stands in `idle`, then come `burst` and `hurt`. So he who was struck stands calm for .55 s and then burns; he who fell stands for .45 s. `MotionShow.Seat.Flinch` also begins anew from .2 s on, so with a blow about every .4 s (46 in 20 s) he showed `idle` in all 1,189 pictures of the sheet, never `hurt`. `StruckWhileHeStands` and `ADeathInTheMiddle` do not see it: they only ask for `Seconds < .1`.
   Fix: `start` at the blow (.54 and .44) in the packer (PR 171, tell its reviewer), with a `body` line valid there; take the new file here. First a test: in the picture of the hit he shows `hurt`, and also when struck every 12 ticks.
2. **Medium: `gives` can be wrong both ways** (`MotionShow.Tick`, `SheetPlay.Brings`). It shows although nothing was given when an older heal of the same hero pays in the tick of the last hit (seen in 1 of 40 runs, every burn resisted); passives probably do the same. It never shows for `gauge_gift` (u02_skill, u02_super, u06_skill) and `cleanse` (u05_skill, u05_true), because their events (`GaugeChanged`, `StatusEnded`) are not in the list. The sim's events carry no action serial there. Fix without touching the sim: compare with the effects of the ability, by kind and target; what cannot be told apart is refused in words. No sheet of u01 uses `gives` yet.
3. **Small:** in a fight `ClocksOf` does not compare `for` with the ability, though the README says "the same is asked again". Ask `FaultsAgainst` there, or correct the README.
4. **Missing tests, code right:** `_struck` not cleared between two actions (the same ability twice); a hit on somebody immune; `Lands` on a sheet that is leaving; several targets, the first one counts; `Amount > 0` for the flinch; a skip after the last hit (`Math.Max` in `Follow`); an enemy with sheets at the victory.

**Tried by hand:** 1,200 random fights, 1.8 million pictures: 1 to 4 times u01, up to 3 battles, stuns, blindness, deaths, Continue, 1x and 2x changing, holds, frames up to .5 s, a server up to 80 ticks late. About 2.5 million times an action was compared with the sim: no hit before or after its tick, none after a cancel, no line without its hit, never back in time, nobody dead who acts. When the tail ends before the sim lets go, there is no sheet; that is right.
**Hostile files:** 9,510 broken ones (odd numbers, cut off, wrong characters, 100,000 levels deep): all read or refused with `FormatException`, no crash.
**No garbage, no float into the sim:** their test is sound, and nothing here writes to the fight. Memory is fixed: two plays for each figure.
**Breaks:** 37 tried, 25 noticed, 12 not (the ones that matter are in 4). The run on restored code was green (16 tests). GitHub is green, only owned files (and the module's README and asmdef) were touched.
**Not checked:** Unity, IL2CPP, a phone; the pictures by eye; the hits of T-156, which are not on main (`config/skills.json` there still has one hit for each ability, so only `basic` plays); sheets of other heroes; the packer itself. Heroes and enemies of the random fights came from a changed config. Worktree removed, nothing pushed or commented.
