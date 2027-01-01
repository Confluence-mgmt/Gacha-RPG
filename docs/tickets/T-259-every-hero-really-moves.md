## T-259 Every hero really moves

**User:** In the fight each hero has moves of his own: he gathers, crosses the field, leaps, hangs in the air and comes home, and every blow is another one

**Lane:** parallel

**Read:** This file, rulings R66, R75, R86, R87, R90, `docs/MOTION.md`, `docs/ABILITIES.md`, `docs/tickets/T-212-*.md`

**Borrows:** The way of `client/Assets/Game/Motion` (lines with a place, a height, a lean and after-images, hung on the hits of the sim), the grammar of a blow from `docs/MOTION.md`

**Owns:** `art-src/units/by_code.py`, `art-src/units/plays.py`, `art-src/units/film.py`, `client/Assets/Game/FramePlayer/`, `client/Assets/Art/Units/u02` to `u15` (`animation.json`, `atlas_0.png`, `asset.json`)

**Stays out of:** any purchase, any generator, Kaeda, `client/Assets/Game/Effects/`, `client/Assets/Game/Impact/`, `client/Assets/Game/BattleView/` (who stands where and in what order: T-258), the numbers and ticks of the rules

**Blocked by:** none

**Done when:**
1. The eight heroes without drawings of their own, and Maren until hers are in, have a way and a rhythm of their own for plain blow, Skill, Arts, True Arts and Super Arts, as data for each hero -> `PlayTests.EveryHeroHasHisOwnPlays`
2. In an Arts a hero moves over at least 30 % of the glass or rises by half a body; True Arts goes higher or further than Arts, Super Arts leaves the glass and comes back -> `PlayTests.TheyCrossTheGlass`
3. The picture of a blow is there in the tick of each hit of the sim, and no two blows in a row are alike -> `PlayTests.ABlowInTheTickOfEachHit`, `NoTwoBlowsAlike`
4. The tank is heavy: he runs and stamps, and never leaves the ground -> `PlayTests.TheTankNeverHops`
5. Nobody is cut off at the edge of the glass, whoever he strikes and wherever he stands -> `PlayTests.NobodyIsCutOff`
6. Face and hands stay those of the approved figure in every picture (refused by the tool) ; with the setting for less movement the ways are short, without after-images and nobody leaves the glass -> `PlayTests.CalmIsCalm`
7. Strips and films before and after, out of the real atlases; blind judges prefer after and find no broken body

**Must-hold:** 1, 3

**Notes:** Found by the person in a real fight: the heroes slid a few steps and repeated one swing. Not one cent. The way is laid on whatever place the fight gives him. When the drawings of a hero are bought, his class in `plays.py` goes.
