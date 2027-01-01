## T-260 Seven heroes get drawn poses

**User:** In the fight seven heroes show real drawings when they wind up, strike, leap and are struck, no longer one drawing that is moved and turned

**Lane:** serial

**Read:** This file, rulings R75, R87, R88, R98, R112, R114, R115, R116, `docs/MOTION.md`, `art-src/style.md`, `tools/motion/README.md`, `docs/tickets/T-259-*.md`

**Borrows:** The way of Maren's drawings (`docs/MOTION.md`, "Buying") and the door for drawings in `by_code.py` from T-259

**Owns:** `art-src/units/poses.py`, `art-src/units/take.py`, `art-src/units/strip.py`, `art-src/units/film.sh`, `art-src/units/tests/`, `art-src/units/u04/poses/` and the same folder of u05, u07, u08, u10, u14, u15, `tools/motion/drawings_u04.json` and those of the other six, `scripts/check.d/69-poses.sh`

**Stays out of:** Kaeda, Maren, Veska (u03: a new look comes first, in another ticket), `client/Assets/Game/Effects/`, `client/Assets/Game/Impact/`, `client/Assets/Game/BattleView/`, the numbers and ticks of the rules

**Blocked by:** T-240, T-259

**Done when:**
1. Rusk, Garrick, Dorrin, Halden, Oriel, Sable and Pell have 4 to 6 drawings each, and each is there, of the right size, on the ground line, clean at its edge and within 48 colors -> `test_what_is_in_the_project_is_sound`, `test_wrong_drawings_are_refused_in_words`
2. Whoever is struck shows his drawing for it -> `test_struck_is_shown_when_he_is_struck`
3. A hero without drawings plays as before, and with six more the atlas stays in its budget -> `test_without_drawings_nothing_changes`
4. Nobody and no weapon is cut off at the edge of the glass -> `PlayTests.NobodyIsCutOff`
5. Strips and films before and after out of the real atlases; two blind judges give 8 of 10

**Must-hold:** 1, 2

**Notes:** At most .55 dollars a hero, 4 in all, two tries for a drawing. Rusk alone first, to the end, then the others in this order: u10, u07, u14, u05, u15, u08.

- **All seven heroes are in the fight** with drawings of their own. Proof: `docs/pictures/T-260/`.

| Hero | Pictures bought | Used | Dollars | Two blind judges each, after / before |
|---|---|---|---|---|
| u04 Rusk | 5 | 5 | .4439 | 7.5 and 7 / 3.5 and 3 |
| u10 Garrick | 6 | 5 | .5046 | 6.5 and 6.5 / 3 and 2.5 |
| u07 Dorrin | 5 | 5 | .4654 | 6.5 and 6.5 / 2.5 and 2.5 |
| u14 Halden | 5 | 5 | .4459 | 6 and 6 / 2.5 and 2 |
| u05 Oriel | 5 | 5 | .4332 | 6.5 and 6 / 2 and 2 |
| u15 Sable | 6 | 4 | .5413 | 7 and 6 / 3 and 2.5 |
| u08 Pell | 6 | 4 | 0.5386 | 6 and 6.5 / 3 and 3 |
| All | 38 | 33 | 3.3730 | |

- After the judges, free, and not judged again for the first six: no Skill ends in a drawing that a plain blow shows (`test_no_skill_ends_like_a_plain_blow`), Rusk's comes out of a leap; Halden's spear swings back in the wind-up and forward in the throw (`turn` in his briefs); Pell steps in so that the ball arrives.
- **For the next round of money:** a last blow of the Super for Rusk (`later` in his briefs: an uppercut), Garrick, Sable and Pell; an Arts of its own for Dorrin (shield lifted high), Oriel and Halden; Pell in the air.
- **Why no 8:** all four say it in the same words. The drawings are good, there are too few: a Skill looks like a plain blow, and the highest point like the last blow. Wanted first: a last blow of the Super for Rusk, Garrick and Sable, a shield lifted high for Dorrin, a staff that comes down for Oriel, an arm that comes down for Halden.
- **Thrown away, by the maker** (the tool lets only the founder or a reviewer say so, the pictures have no verdict yet): `u10/still/motion_dive/level-0-1`, `u15/still/motion_back/level-0-1`, `u15/still/motion_final/level-0-1`, `u08/still/motion_hook/level-0-1` and `level-0-2`. Each a fifth to a quarter too small: squares of 10.24 in place of 8. All five are floating or leaping poses. "The figure is never made smaller, the weapon comes close to the edge" mended one of them; three had those words and came small all the same. Next time a plan of blocks in the right size goes along (`docs/MOTION.md`, Buying).
- **Taken although the numbers said no**, with the reason in `poses/asset.json`: Dorrin's last blow (the hair flies up), Sable struck (six in a hundred small).
- **He came out too long in some**, head and hands right. `shorter` takes whole rows out, free, and no pixel is changed.
- **The sum is used up:** the tool holds .65 before each picture, so no more begins once about 3.35 of the 4 dollars are spent.
- **The purse** is on main since pull request 370.
- **One drawing on a picture, not four.** None of the seven fits a quarter of a sheet at cells of 8.0, even standing. A picture costs .082 on average (17 of ours, .070 to .101), so six drawings are about .49 and hardly leave room for a second try. Five drawings leave room for one.
- **40 jobs are ready**, `tools/motion/drawings_<unit>.json`, in the order in which they are to be bought: u04, u10, u07, u14, u08 six each, u05 and u15 five. They passed every check of the picture tool but the one that it is the tool on main.
- **One drawing serves several poses.** T-259 changes between 8 and 18 poses for a hero. `serves` in the briefs says which of them show the same drawing, so that a drawing does not flicker against a moved still. Two blows in a row never show the same one: `poses.py` refuses it, because the test of the app compares only the names.
- Still moved by code on purpose: the hop, the landing, Pell's whirl (the ball goes round him in five places), Dorrin's second step and his way home.

**From a picture into the fight**, one after the other:
1. `python3 tools/motion/drawings.py tools/motion/drawings_u04.json motion_coil > job.json`, then `tools/art/jobs/run.sh check` and `run --send`
2. `tools/motion/run.sh ../../art-src/units/take.py u04 coil --look look.png` (Halden and Oriel: `--tip`), look at it at full size
3. `python3 -I art-src/units/by_code.py u04`, then the tests of `PlayTests`
4. `art-src/units/strip.py` for the judges, `art-src/units/film.sh` for the film. The film from before has to be made before the files change

Tried on six of Maren's drawings, outside the project: cells of 8.0, on the ground line, in the moves of T-259. What it taught: the number of pixels says little about his size (her approved drawings have .47 to .96 of the still, a shorter staff counts too), the hair does (.87 to 1.02); and a drawing that stands on the ground is not turned as well, or one foot hangs in the air.
