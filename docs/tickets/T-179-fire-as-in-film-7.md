## T-179 The fire of film 7, as strong as there

**User:** Kaeda's abilities in the app look like her film 7, not like a thin copy of it

**Lane:** serial

**Read:** This file, rulings R85, R87, R88, R91, R98, R103, R105, `client/Assets/Game/Impact/README.md`, `client/Assets/Game/Effects/README.md`

**Borrows:** T-160 (painted effects), T-161 (camera and dark), the gate of R85

**Owns:** `client/Assets/Game/Effects/`, `client/Assets/Game/Impact/`, `tools/motion/check.py`, and only as far as R105 needs it `BattleStage.cs`, `FieldLayout.cs` and `BodyShow.cs`

**Stays out of:** `sim/`, `config/`, `Motion/` but for her place in front of the boss, the gate of R85 (`BattleView`, `LightGate`)

**Blocked by:** T-160, T-162, T-163

**Done when:**
1. Side by side with film 7, picture by picture at the same moment, each ability of hers has the same fire: at the moment of each hit at least 90% of the film's covered area and of its brightness, over the whole ability at least 85% of both → `Film7Tests.AsStrongAsTheFilm`
2. Film 7 itself passes the limits unchanged, but where the gate of R85 counts a fourth flash in a second → `Film7Tests.TheFilmPasses`
3. No nearly white screen, the boss can be made out in every picture (R91), at most three flashes in a second, reduced flashes as calm as today → `LightLimitsTests`, `ImpactTests.OneLimitForTheWholeScreen`
4. She stands on the ground in front of his feet as in the film, not beside his hand; camera and his size as there → `Film7Tests.HerPlace`
5. A blind judge who sees both, without knowing which is which, finds no clear loser in at least 4 of 5 abilities

**Must-hold:** none

**Notes:** The film and her sheet are not in the repo. What the numbers of the film are goes into a file of numbers for the test (area and brightness per moment), not the film.
