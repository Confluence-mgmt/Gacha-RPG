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

- **Rusk is in the fight**, five drawings for .4439 dollars, each right at the first try. Proof: `docs/pictures/T-260/`. Two blind judges, one strip each way round: 7 and 6.5 of 10, before 2.5 and 2.5. Both want one thing first: a rising blow of its own, so that the biggest attack does not end as the Skill does. That is the sixth drawing (`later` in `drawings_u04.json`).
- **The sixth does not fit by .0039 dollars:** `each` .55 less `sheet` .11 lets a hero begin a picture only below .44. None of ours has cost more than .101, so `sheet` .105 would let it through and still hold .55. That number is changed in `north_star.json` by a reviewed change, not here.
- **He came out too long in three of five**, head and hands right. `shorter` takes whole rows out of legs or trunk, free, and no pixel is changed. From the second picture on the brief says "short stocky legs as in picture 1".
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
