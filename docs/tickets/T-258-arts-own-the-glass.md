## T-258 An Arts answers at once and owns the glass

**User:** I swipe up, and in the same picture something happens. The hero who does it stands out from the crowd and his light fills the glass

**Lane:** serial

**Read:** This file, `docs/VISION.md`, `docs/POLISH_GUIDE.md`, R85, R87, R98, R107, R114, `client/Assets/Game/Impact/README.md`, `client/Assets/Game/Effects/README.md`

**Borrows:** What the fight already has: the clock with its holds, the one guard and the one gate for light, the run-up of Motion. Rules of thumb of the trade: an answer under a tenth of a second feels caused by one's own hand (Nielsen Norman Group), one clear main effect and the rest quieter (the public effect guide of Riot Games)

**Owns:** `client/Assets/Game/BattleOverlay/Logic/Hands.cs`, `client/Assets/Game/BattleOverlay/Logic/Gestures.cs`, `client/Assets/Game/Impact/`, `client/Assets/Game/Effects/Logic/EffectShow.cs`, `config/impact.json`; single places in `BattleOverlay` (the card), `BattleView` (place and order of a figure), `Motion/Logic/Play/BodyShow.cs`

**Stays out of:** the calculation of the fight (not one step changes), the pictures of the cut-in (T-217), balls and numbers (T-221), pictures of the enemies (T-241), warm-up (T-243), sound (T-257), the ways of the heroes inside an ability (T-259), length of a cut-in, size of a shake

**Blocked by:** T-217, T-221

**Done when:**
1. A swipe counts at a distance and not when the finger lifts. Card and field answer in the same picture, the cut-in of the first level starts at once and is raised in place by the second and third swipe; 95% show something on the field within 50 ms, all within 100. The gauge is never spent for a level that was not asked for, no swipe is lost -> `SwipeTests`
2. Short, long, slow and slanted swipes, by finger and by mouse, are understood 50 of 50, by real touch events -> `SwipeTests.FiftyOfFifty`, `SwipeSceneTests` in Unity
3. Whoever plays an Arts stands before the boss and before all idle heroes, at most 15% of him hidden; a boss hides at most 15% of a hero; casters are at least 120 units apart; the large light lies behind its caster, sparks and impact over him -> `CastingTests`
4. The newest effect owns the glass: 100%, 60%, 30% instead of weaker the more there are. The ground takes the color of the element, slowly. R85, R87 and R107 hold -> `NewestFirstTests`, and the tests of light that are there
5. In a chain the clock never runs between two cut-ins that wait; after the last one the casters hold a pose; climaxes are at least 300 ms apart; nobody catches up at double speed -> `ChainBeatTests`
6. All of that for one, two, three and four swipes within .75 s and for Auto, in fights of the story and with a giant
7. Blind judges, two rounds at most, prefer the film after

**Must-hold:** 3, 5

**Not met to the letter:** Of point 3: with the ways of T-259 a caster is hidden by more than 15% in 10.9% of the pictures (27.1% on main before). Of 1,000 paintings that were called 35 are never seen, most of them u14 and u05 (91 on main before). Both go to T-264.

**Notes:** The person played the real app on 1 January 2027: the swipe feels horrible, heroes overlap themselves on each other's abilities, nothing is in flow. The overlap as such is wanted: several abilities at once stay possible. Real delay and real smoothness only Unity and a phone can show.
