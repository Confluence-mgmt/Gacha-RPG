## T-260 Seven heroes get drawn poses

**User:** In the fight seven heroes show real drawings when they wind up, strike, leap and are struck, no longer one drawing that is moved and turned

**Lane:** serial

**Read:** This file, rulings R75, R87, R88, R98, R112, R114, R115, R116, `docs/MOTION.md`, `art-src/style.md`, `tools/motion/README.md`, `docs/tickets/T-259-*.md`

**Borrows:** The way of Maren's drawings (`docs/MOTION.md`, "Buying") and the door for drawings in `by_code.py` from T-259

**Owns:** `art-src/units/poses.py`, `art-src/units/tests/`, `art-src/units/u04/poses/` and the same folder of u05, u07, u08, u10, u14, u15, `tools/motion/drawings_u04.json` and those of the other six, `scripts/check.d/69-poses.sh`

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

- **Nothing is bought yet.** The picture tool knows only the units in the purses of `tools/art/jobs/north_star.json`, and only as `main` has them. R116: another unit is opened by a change of its own that somebody else reviews, before anything is bought. That change waits on the branch `claude/T-260-purse`.
- **One drawing on a picture, not four.** None of the seven fits a quarter of a sheet at cells of 8.0, even standing. A picture costs .082 on average (17 of ours, .070 to .101), so six drawings are about .49 and hardly leave room for a second try. Five drawings leave room for one.
- `drawings_u04.json` holds the words for Rusk: coil, jab, air, struck, up, deep, in the order in which they are to be bought.
