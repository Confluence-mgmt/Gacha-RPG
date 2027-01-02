## T-264 An Arts looks finished

**User:** I let an Arts go and nothing on the glass looks cut, flat or like a mistake: the fire has no edges, the place stays there, and one thing at a time is the big one

**Lane:** serial

**Read:** This file, `docs/VISION.md`, `docs/POLISH_GUIDE.md`, R85, R87, R98, R107, R114, R120, `client/Assets/Game/Impact/README.md`, `client/Assets/Game/Effects/README.md`

**Borrows:** What is there: painted fire and its tool (`tools/art`), the layers of `EffectShow`, the places of `Casting`, the flood of T-258. A rule of thumb of the trade: one clear main effect and the rest quieter (the public effect guide of Riot Games)

**Owns:** `client/Assets/Game/Impact/`, `client/Assets/Game/Effects/`, `client/Assets/Art/Effects/` with the tool that packs it; single places in `BattleOverlay` (sparks for balls, buttons and names step back), `BattleView` (`Place`, `FigurePlace`, `Figure.DrawnLower`, `Goes`, `Hops`, `KeepsOff`, `StandsStill`, `Veil`), `Motion/Logic/Play/BodyShow.cs`, `FramePlayer` (`PlaySheet.PlayRoom`, `FighterFrames.RoomOf`) and the rim in `SummonScreens/StagePainter.cs`

**Stays out of:** the calculation of the fight, the painted heroes of the cut-ins (T-217), the ways of the heroes inside an ability (T-259), balls and numbers (T-221), drawings of enemies (T-241), the look of Kaeda's fire apart from its border (R98, R114)

**Blocked by:** T-258, T-259, T-269

**Done when:**
1. No picture of an effect shows its border on the glass: it fades there, or it runs out past the glass. A test looks at the border of every effect picture we have -> `BorderTests`
2. No pale see-through squares, on nobody and not on the ground: the cause is found and gone -> a test for the cause
3. No hard white, grey or standing bars. Streaks of speed taper, fade and lie behind the figures, or there are none -> `StreakTests`
4. While an Arts runs the place stays visible, dimmed and in the color of the element, with a glow that comes from the caster. Nowhere one flat color and nowhere a black hole -> `TheGroundHasTheColorOfTheElement`
5. While a big effect is on, those of others stay small or wait -> `NewestFirstTests`
6. Who waits stands apart from the next one and wholly on the glass with his weapon, and whoever strikes at close quarters goes home when he does nothing -> `CastingTests`
7. The band of a cut-in is solid over the whole glass in the color of the attack with a texture (the judges took back the shaped edge), and nothing dark and square lies at the foot of the portrait -> `CutInTests`, pictures of it at full size
8. No limit of light is loosened. Three blind judges with the same three sheets as T-258 give 7 of 10 at least
9. At every moment one leads, and he, the enemy and the others are seen; nothing of before hangs behind a cut-in -> `StagingTests`, `CutInTests`

**Must-hold:** 3, 5

**Notes:** Three blind judges preferred T-258 to the state before, in 5 of 6 pairs, and gave it 4.5 to 5.5 of 10. All three named the same seven things, and they are what the person calls blocky and rough.

**Closed, January 2027:** The black place of build 6d4a0fe5 (an Arts that had struck was carried over the way to the next battle), and the gray paintings of the fifth build: a painting waits for its light now and is whole from its first picture. `VeilTests` holds both. The pale grey flash in the first picture of every fight (sixth build): the stage was made in the middle of a picture and drawn only in the next one, and until then its dark for the way to the next battle is a white sheet over the field, behind the card that already fades. In the robot's picture the light under the card is .93 to .94 of full white. It is drawn once before the card goes now (`TheStageIsDrawnBeforeTheCardGoes`, in Unity `NoPictureIsPaleWhenTheFightBegins`). No drawn texture was at fault: cut-in, hero page, summon and the overlay start switched off, or paint themselves in the moment in which they are made. **Name and painting** (sixth build): at 2x the name of an Arts stood alone in 10 of 16 cut-ins, and came once more with the painting. The flash guard had no room for her light yet, and the name did not wait. Now both wait together while the fight goes on at an eighth of its speed, and come in one picture. In rows of four with Auto the name stood alone in up to 47 of 95 cut-ins, now in none; 1 to 2 of about 32 Arts there stay without a painting, and then without their name too (`RowTests`, `EachOfFourInARowIsSeenInHisPainting` with 16 seeds, of which nine were red). **One empty picture** after a cut-in that ends by itself: its band closes to a line at full strength, and everybody stayed hidden until it was gone. They are hidden only while it is open.
