## T-253 Maren fights with her own moves in the app

**User:** Maren raises her lantern, and it is water, not blue fire

**Lane:** serial

**Read:** This file, `docs/MOTION.md`, the text of pull requests 327 and of T-179, R85, R87, R98, R103, R107, R114, R116

**Borrows:** All that Kaeda has in the app: sheets, painted effects, guard, tests

**Owns:** `client/Assets/Art/Units/u02/`, `client/Assets/Art/Effects/`, `client/Assets/Game/Effects/`, `client/Assets/Game/Motion/`, `tools/motion/painted.py`

**Stays out of:** any purchase, any other hero, the rules of the fight

**Blocked by:** T-240, T-241, T-258, T-264

**Done when:**
1. Her five abilities play in the app from her own sheets with her own water -> `MarenTests.PlaysHerOwn`; tests that read the sheet of u01 today read hers too
2. One set of painted effects for each element, two elements in one fight, memory and draw calls inside the budget -> `PaintedSetsTests.TwoInOneFight`
3. Nothing of fire is left in her: water's jet and horizon, drops instead of stones, ghosts and glow in the color of the element -> `MarenTests.NothingBurns`
4. An own hero with a body but without painted effects does not take the painter's place from a friend -> `PainterTests.ABodyAloneIsNotEnough`
5. R85, R87, R103 and R107 hold for her and for her beside Kaeda
6. Kaeda's pictures stay as they are, bit for bit
7. The app beside her film, two fresh blind judges: the same moves, no worse

**Must-hold:** 1, 3, 5, 6

**Notes:** From the review of PR 327, 1 January 2027. Her sheet never goes in alone: it would show as blue fire. What is built here carries the eight other heroes.
