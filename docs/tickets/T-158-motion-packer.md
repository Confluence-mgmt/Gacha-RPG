## T-158 The packer writes sheets, effects and enemy drawings

**User:** Every hero reaches the game exactly as he was approved

**Lane:** parallel

**Read:** This file, `docs/MOTION.md` ("Into the app"), `docs/ABILITIES.md`, rulings R6, R86, R87, R88, R91, R92, `tools/art/post/README.md`

**Borrows:** The packer of T-027 and the tools of T-155

**Owns:** `tools/art/post/`, `tools/motion/`, `docs/MOTION.md`, `tools/art/jobs/artjobs/purse.py`, `tools/art/jobs/README.md`

**Stays out of:** `client/`, buying pictures

**Blocked by:** T-152, T-155

**Done when:**
1. `motion.json` is written out of the score sheets; two runs give the same files → `test_motion_same_twice`
2. What a sheet names (pose, effect, showcase, enemy drawing) is in the pack, or the packer refuses → `test_nothing_is_missing`
3. Effect pictures and enemy drawings are packed in the sizes of the budget → `test_effects_fit_the_budget`
4. Places are turned from the film's into the app's (from the hero, from the enemy, from the weapon) → `test_places`
5. Film and app show a hero equally big: one art pixel is 2 screen pixels at 1080 (R75), today `play.py` draws 2.48; the sheets of u01 are set right after it (reach, numbers, cover) and hold every limit → `test_size_of_the_film`

**Must-hold:** 1, 2

**Notes:** The film and the app must come out of the same sheet, never two that drift apart. From the review of T-152: `tools/art/jobs/README.md:59` still says 20 instead of 39 dollars; `purse.py:19-21` takes the largest sum in the row of a ruling and does not see a newer one: one fixed form for the sum, and refuse when a newer "Money for art" row stands.
