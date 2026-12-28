## T-212 The ten heroes stand in the app as they are

**User:** In every fight and every menu I see the ten heroes, not plain shapes

**Lane:** parallel

**Read:** This file, rulings R66, R67, R86, R90, R95, `docs/MOTION.md`, `docs/tickets/T-158-*.md`, `art-src/units/`

**Borrows:** `tools/art/post`, the player for figures that is there

**Owns:** `client/Assets/Art/Units/`, `client/Assets/Game/Units/`, `client/Assets/Game/FramePlayer/`, `art-src/units/`

**Stays out of:** any purchase, any new picture of a generator, Kaeda's own drawings, `client/Assets/Game/Effects/`, `client/Assets/Game/Impact/`

**Blocked by:** none

**Done when:**
1. `EveryHeroHasAFigure`: the approved figures (`art-src/units/<unit>/still/pixels/pixels.png`; Rusk with bare fists, Pell with the spiked ball on a chain) of u02, u03, u04, u05, u07, u08, u10, u14 and u15 stand in the fight, sharp to the pixel, in the size of R67 beside Kaeda, with a shadow, feet on the ground → a test for each unit
2. Until their own drawings are bought they move by code alone: they breathe, step forward to strike, cast, are pushed back when hit, fall and cheer. Nothing is bent so that a face or a hand looks wrong; whole pixels only → a film of each, looked at
3. (went to T-215: the menus show the painted heroes. Here only the place that asks for the figure itself, such as a team on its platforms, gets the pixel figure) -> no hero ever wears the figure of another
4. Heroes and enemies without a figure keep the plain shape, and nothing breaks → a test
5. Memory and size of the app stay inside 19.3 of the spec
6. Two blind judges name at least nine of ten from a picture of a fight on a phone's size, and see no fault of anatomy that is not in the approved figure

**Must-hold:** 1, 3

**Notes:** Not one cent. Each file has its record (law 8). If `client/ci` has too little room for new Unity pictures, say so and leave them out.
