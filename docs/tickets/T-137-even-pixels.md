## T-137 Every pixel of a figure is the same size

**User:** Sees crisp little heroes in the fight, equally sharp in every row and on every phone

**Lane:** serial

**Read:** This file, rulings R66, R67, R75, R77, `client/Assets/Game/BattleView/README.md`, `art-src/style.md` when it is on main

**Borrows:** The usual way of pixel games: enlarge by whole numbers first, then bring to the exact size with a soft filter of less than one pixel

**Owns:** `client/Assets/Game/BattleView/Logic/FieldLayout.cs` `client/Assets/Game/BattleView/BattleStage.cs` `client/Assets/Game/BattleView/Shaders/`, `client/Assets/Game/BattleView/Fight.cs`, `client/Assets/Game/BattleView/Figure.cs`, `client/Assets/Game/BattleView/PlainPictures.cs`, `client/Assets/Game/BattleView/IFigureLooks.cs`, `client/Assets/Game/BattleView/Logic/Bodies.cs`, `client/Assets/Game/BattleView/README.md` and their tests

**Stays out of:** `sim/`, `config/`, `client/Assets/Game/BattleOverlay/`

**Blocked by:** T-029, T-030, T-082

**Done when:**
1. All figures share one scale. Depth comes from the place, the order and the shadow, no longer from sizes between 180 and 220 → `FieldTests.OneScaleForAll`
2. At 1080 wide one art pixel is exactly two screen pixels, a normal hero of 104 rows is 208 high → `FieldTests.TwoAt1080`
3. At other widths (720, 750, 828, 1170, 1290, 1440, tablet) a figure keeps the same share of the screen: enlarged by whole numbers, then softened to size; no pixel is more than one screen pixel wider than its neighbour → `FieldTests.EveryWidth`
4. Feet stand on whole screen pixels, also while a figure moves; pixel textures are read without a filter → `FieldTests.FeetOnPixels`
5. The big bodies have more rows, never larger pixels: tank 146 to 104 of a normal hero, breaker 125 (R77) → `FieldTests.BigHasMoreRows`
6. Frame, feet and rows come from the data of each unit (`art-src/units/<unit>/figure.json`, carried into the app): 256 x 256 as a rule, 320 x 320 for the tank → `FieldTests.FrameOfR66`
7. Pictures of the fight at three widths, looked at in threefold size → report
8. Every figure stands wholly inside the picture on every phone and tablet, weapon and shield too, at its place in the row; no figure hides more than a third of another when they stand → `FieldTests.NobodyIsCutOff`

**Must-hold:** 1, 3, 5, 8

**Notes:** Hit areas and distances of the fight are the sim's and do not change. The stand-in figures may look different until they are replaced. A shake or zoom of the camera may break whole numbers for its short time. Single lines elsewhere: `Effects/Logic/EffectBook.cs` (hand points), `Impact/Tests/Logic/Glass.cs`. If the picture alone cannot keep the third of point 8: `partyPlaces` in `config/combat.json`, before T-156. Granted on 27 December: `client/Assets/Game/Effects/Logic/EffectMoves.cs`, only how large a shape is on its way (it covered its own caster).
