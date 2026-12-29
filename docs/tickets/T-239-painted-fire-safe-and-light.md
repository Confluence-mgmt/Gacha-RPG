## T-239 Painted fire: the flash guard counts it right, and a room of four stays light

**User:** The fire never flickers so that it hurts, and my phone keeps up when four of us burn

**Lane:** serial

**Read:** This file, R85, the review of pull request 274, `docs/tickets/T-179*.md`

**Borrows:** The painted fire of T-179, the gate and the flash guard as they are

**Owns:** `client/Assets/Game/Effects/`

**Stays out of:** the measure and the limits of R85, the look of a fight with one Kaeda, the sim

**Blocked by:** T-179

**Done when:**
1. A planted flicker of 5 a second in the painted fire is counted by the gate as the independent eye counts it (today 65,100 against 148,283) and held back -> `ThePlantedFlickerIsHeld`; `LightPainter` lays painted pieces with their real parts from `PaintedBook`
2. `PaintedTests.Budget` asserts how often the field is filled (3 on average, 8 at the peak) and the time per picture, for one, two and four Kaedas at a normal pace (today 1.0 and 10.2 for one, 3.9 and 18.1 for four)
3. When several paint, the fire of the others takes the small shapes; one's own stays as it is
4. No garbage while painting beyond the limit of the shapes (today about 37 bytes per picture, limit 8)
5. The film of T-179 is not weaker: `Film7Tests` as they are

**Must-hold:** 1, 2, 5

**Notes:** Real fights stay far inside the flash limit today (36,167 of 97,000); the hole shows only with a planted flicker. Not yet measured on a phone. `EnemyShow.LowerBy` will put the first drawn enemy about 98 to 160 units too low: for the ticket that brings one (T-033). `PlaceView.Above`, `Beside` and `Below` repeat `FieldLayout.GoesOn`: keep one.
