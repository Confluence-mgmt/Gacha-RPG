# Impact: what makes a hit heavy

Pause, shake, light, sparks, cut-ins and sounds of a fight. It listens to `fight.Ticked` and draws. It changes nothing in the fight: `ImpactTests.NoEffectOnResult`
plays whole fights with everything on, off, short and calm, and with taps in the middle of cut-ins, and compares the hash (law 3).

- `config/impact.json` has every number (add-on 7.2 and 7.3), `combat.cutIn` the lengths of the cut-ins.
- `Logic/`: plain C#. `ImpactShow` says for each picture what is where. `HitShow` has the hits, `CutInShow` the steps of a cut-in, `SeenCutIns` how often the player saw which, `Painter` the pictures, `Sounds` the sounds.
- The limit of flashes is `Fight.Flashes` in `BattleView`: one for the whole screen, for the words of the overlay ask it too.
- `ImpactScreen`, `FieldPainter`, `CutInPainter`, `Speaker`, `ImpactPictures`: the thin part that needs Unity.

## How it behaves

| What | How |
|---|---|
| Pause | Only the picture of the two lags (`Figure.Late`), at most 200 ms, and catches up at double speed. The fight, everybody else and the clock go on, together too |
| Which row | Last enemy falls, Break, heaviest hit of an Arts or of a boss attack (of equals the last), critical, skill or item, basic. The strongest one of a tick gives the light, the shake and the sound |
| Many blows | Within a second before the heaviest blow of an Arts of the party, whatever others begin leaves room for its light over the field (`EffectShow.Keeps`), and in the last .4 s lighter hits come without light: a core may burn only so often, and that one shall have it |
| 2x | Pause, shake, sparks and floor light twice as fast. Light, dark and cut-ins on a real clock: eyes do not care about 2x |
| At most 3 flashes in a second | Everything asks `Fight.Flashes`, the words LAST BATTLE and Victory too. A basic hit flashes only if there was none, a skill or critical if there was at most one, so that a Break still can. Without light the rest stays. A cut-in counts too |
| At most 2 of them over a large part of the glass | Counted as WCAG 2.3.1 does it: a flash is brighter and darker again, whatever the reason. So a panel or a band that comes and goes is one too, and so is the dark between two battles. Light over the field leaves room for a cut-in that comes. `ImpactTests.OneLimitForTheWholeScreen` measures how bright each place of the glass is, through whole fights with the overlay |
| One budget for light and dark | Whoever changes a large place, brighter or darker, asks the same guard before it is drawn, with its place: the dark, the effects, large stars, light over the field, panels, figures and the white of a cut-in. The guard counts both edges in every place of the glass. Places with three flashes in a second stay below 97,000 square units together, three quarters of WCAG's share, whoever asks. Without room: the effect comes small, then not at all (the plain sparks stay); the dark waits; the cut-in gives up its white, then its colors, then its panel, then its figure, and what had no room comes later in the same cut-in if there is some. Its name comes always, and its length and place never change. `LightBudgetTests` |
| The last gate | Under all that planning lies `Fight.Gate` (`BattleView`, `LightGate`, ruling R85): what really covers the glass goes through it, picture by picture, whoever made it. It remembers the last second of each place and holds back, or shows weaker, what would begin a fourth flash. An effect goes down to 70, 50, 35 and 20% and then away, a cut-in loses its white, its panel, its figure. Hits whose effect it refuses throw their plain sparks. The rules above it only serve the looks: they choose what gives way. `LightGateTests` with made-up light, `RealFights` with real ones |
| Effects never blind | `LightLimits` has all the numbers (ruling R87), to be tuned by film. `config/impact.json` may ask for more, it does not get it. `LightLimitsTests` measures on the painted glass |
| Cut-ins that follow each other too fast | The panel of the one before stays, without fading in between, and the next figure stands there at once in its own colors. Coming in pale each time would be two flashes a second by itself |
| The dark behind an Arts | Asks the guard too. It comes together with the panel of the cut-in, or with a light over the field, for that is one change for the eye. Not any more when the way to the next battle has begun: that one is dark by itself. Otherwise it needs room for its coming and its going, and it stays dark until there is room to go. Half dark and then black is one change. `EffectsTests.OneGuardForAllLight` taps one Arts after the other for that, on four grounds |
| The place stays | The dark covers .9 of itself for a score sheet and .75 for everybody else, in the color of who leads (`SheetCovers`, `PlainCovers`); the gate counts all of it. So the place is seen whenever no cut-in lies over it. `TallGlassTests.TheStageIsUsed` plays whole fights on Auto on 1080 x 2400 and measures that, the line of the heroes and the width of the stage they use |
| The light of the last blow | A round, soft rim in the color of the blow, larger than the glass, so that no strip is free while the camera shakes. `TallGlassTests.TheLastBlowLeavesNoBox` |
| Effects of the elements | `Effects/README.md`. Where a hit has one, it takes the place of the star, the sparks and the light on the floor, and its light over the field that of the white one |
| At most 2 layers over the whole field | The cut-in first, then the dark, then light. Light that had to give way does not come back: that would be one more flash |
| Score sheets | A hero with one (`Motion/README.md`) brings his own camera, dark and flood: see "What a score sheet brings" |
| Reduced flashes | While a cut-in holds the clock, no star of the blow before it. No light over the field, no white in a cut-in and a dark band, a quarter of the light on a target, half dark instead of black |
| Reduced shake | No shake, no camera move |
| Cut-in | Alone it holds the clock (`Hold.CutIn`), together nothing waits: the own one is whole and begins with its Arts, whatever name is there. Of somebody else's only the name, after the own ones. The pause button and an open text stop it |
| The swipe answers | `Hands.Called` comes in the picture in which the swipe is long enough: the cut-in of the first step begins at once, before the sim has heard of it, and a second and third swipe raise it in its place. The order goes out when the picture goes on, for the step that was asked for and no other. If nothing comes of it (`Hands.Dropped`), the cut-in goes |
| Holds | A cut-in ends by itself as soon as the player lets go (pause, open text), also while the taps are kept (`Hold.Saving`). It waits for its light .4 s at most and never for an order. Whoever holds the time until something happens listens to the finger (`Hands.LevelOf`) and not to the order, for that one waits for the cut-in: `HoldsTests`, `LessonHoldsTests` |
| Standing | However somebody swipes, the fight stands at most 2.5 s in a row for cut-ins (`MostStandsMs`), and then goes on for half a second at least. Those that wait share the time, and who finds none left has his Arts without a cut-in. None is lost: `HoldsTests.TheFightNeverStandsForLong` |
| Another one waits | One that began in the same tick, or an Arts that a finger called meanwhile. The first stops at 0.45 s without its exit and still beat, and its picture stays until the next one stands. Between two that wait the clock does not run, and after the last one everybody holds his pose for a moment |
| Two climaxes | At least 300 ms apart (`Climax`, `ChainBeatTests`): `Hands.IsItsTurn` gives the order a little later, and `Fight.Pace` slows the picture when Auto or the sim brought them together. The sim decides the same as ever. What a hit held up is caught up in at a quarter more speed, by heroes with a score sheet at double speed, for their films were made so |
| Who stands where | `Casting`, drawing only. At every moment one leads (`Lead`): of all who work on an Arts the one whose heaviest blow falls next, else who strikes first. He goes before the one he strikes, free and whole, over everybody. All others stand on places of their own in the half of the party, a little darker (`ShadeOf`, drawn by `StruckShow`), and their leaps are a tenth as far (`Figure.Hops`). Who strikes from afar or heals never leaves his place. Enemies keep out of the half of the party. The large light lies behind him, sparks and impact over him. Tests: `StagingTests`, `CastingTests` |
| Seen ten times | Half as long from then on. `ImpactFeature.CutIns` has `Mode` (`Full`, `Short`, `Off`) and `HalfAfterTen` for the page with the settings, and is kept in `cut-ins.json` on the phone. The counts lie in `cut-ins/times.json` and go with the account |
| It cannot start, or fails later | What was made is taken back once, the field stands in its place again, and the fight goes on with the plain hits (`Beside`) |
| Nobody looks | If the fight passes twice without a picture (tests, jumps), nothing begins and nothing waits |

## Paintings: three steps, each above the last

A hero with a `showcase.json` has a painted cut-in for each step that has a line in it (rulings R88, R95). **A step without a line, a picture that is missing and a hero without the file keep the cut-in of everybody.** A file that is wrong says so in words and counts as none.
All ten painted heroes have one (T-217, `HeroCutInTests`). Kaeda has three paintings of her own, all bought: `art-src/u01/showcase/bought.py` cuts the two for her `trueArts` and `superArts` and leaves clear room below her, so that her sword is seen over the bar of the name (`KaedaEndsBehindTheBar`, `KaedasWholeSwordIsOnTheGlass`). The refused ones must not be used, and `app.py` and `ShowcaseTests.OnlyApprovedPaintingsAreShipped` refuse them.
The nine others have all three from the key picture that the menus show too, cut out by code: `art-src/u01/showcase/heroes.py` has the crops, found by eye, and writes picture, shape of light, lines and record. Halden's raised hand has no thumb (T-215), so a star of his light burns there.

| Step | What one sees | Alone |
|---|---|---|
| Arts, "this is me" | A band opens like an eye, she slides in in her own colors and stands, cut at the belt, her head above the edge. Hardly moves. She fades on the band, then it closes | .8 s |
| `trueArts`, "now I do something" | An edge of fire runs over the field, behind it the whole picture, 1.6 times too large and red. It snaps to its place, goes on growing, lines rush, an aura in her own shape. The next edge takes it away | 1.2 s |
| `superArts`, "my final form" | A pane between two burning lines. All of her for a moment, dark red; close, from the grip along the weapon up to the face; then the jump to all of her in her own colors, all else night, sparks rise. Grows and is gone | 2.0 s |

- **A new painting**: `python3 -I art-src/u01/showcase/app.py u01 true figure <picture> <face x> <face y>` writes the picture and its line. Up to four layers, from the back to the front; one figure on a clear ground is enough, the field, the lines and the aura are code. Then a line in `asset.json` of the unit, and the test that counts which steps have one.
- **The band says the ability, not the hero** (`CutInNames`), and the small word on the plate the step. The name falls, goes 7% too far and lies still; it rests at 1.12, 1.28 and 1.45 of its size.
- **Lines of a step**: `near` (how large, if there is room), `sign` (what the hero fights with: lantern, blade, fist or shield), `look` (where the close look of the `superArts` begins, if not at the sign), `aura` (the shape of light; without it copies of the figure shine, as for Kaeda). Colors of the five elements: `Hue` in `ShowcaseShow`.
- **Face and weapon are framed together** (`Framed`, `TheWeaponIsOnTheGlass`), on every glass and in every step. The three differ by what they are about: Arts the face, close, on a band; `trueArts` the whole figure in the brightest field; `superArts` the largest, at night, with the light from below.
- **Each picture is the one whose sum stands in the `asset.json` of its hero** (`EachPaintingIsItsOwn`).
- **What moves how fast**: the lines of the field slowly toward the head, the hero a little faster, lines and splinters the fastest. In the `superArts` the hero breaks out of the frame, which burns behind. Nothing lies over a face (`TheFaceIsNeverCovered`).
- **On a page without a fight** (T-220): `await CutInStage.MakeAsync(over, unit, config, texts, art, layout)`, `Play(level)`, `Step(seconds)` once for each picture, `Dispose()`. In plain C#, for previews and tests: `CutInReel.At(ms)`. Nothing else may flash beside it, and `CutInReel.RestMs` lies between two of them, for no gate of light is there.
- `ShowcaseShow` says where all is, `Showcase` reads the file, `ShowcasePictures` loads it (only for the player's own heroes), `CutInPainter` draws. Ways from the film (`tools/motion/play.py`), lengths from `combat.cutIn`: the film shows the Arts 1.6 s long, the config .8.
- Layers go farther than the one behind them only by `moves` of their line, and the painting is 8% larger than its place, so no edge shows.
- **Shortened**: half as long, all in the same order. The hero then comes in the own colors at once, and the `superArts` has no close look: eyes would have to bear all of it within a second.
- **A tap** where nothing can be pressed ends it on its usual way out (`ImpactShow.EndCutIn`, `Overlay.FieldTapped`). When so much light changed just before that one more change would be too many, the gate keeps the picture up to .4 s.
- **In a fight together** only a band, over all heads and the first row of numbers. It gets smaller when somebody goes farther back, and below 130 units nothing comes. A step without a painting has the cut-in of everybody there too, over the whole field.
- **Light**: the file has the light of each layer in 16 x 16 places, for the gate. One dark red over all of the close look, an aura of two copies that are together always as strong, a frame that hardly flickers: so the gate has nothing to hold back (`ShowcaseTests.TheGateLetsThemThroughInAFight`). When another cut-in ran just before and there is no room yet, neither she nor her name is there: both come a little later in one picture, whole and at once, and go at once too. She never stands in the bare field, and nothing half open stays (`RightAfterAnotherOne`, gaps from 0 to 1 s). Whoever is called in the same moment before a painting has no white disc, or the painting would have to wait for its light
- Memory: 1 MB for a layer of 1500 x 1500 in ASTC 6x6, .1 MB for a shape of light. Only the heroes of the fight are loaded. In the app all ten are about 10 MB.

**A judge without words** (28 December 2026) got the three as strips of moments, without name, level or order, with the same drawing in all: band, whole picture, close then wide, as it should be (90, 75 and 75% sure). They found the gold line across her hair, a dull night in the last one and a close look that began at the belt; all three were changed afterwards. Not seen by them: speed.

**Judges of T-217** (1 January 2027), two fresh ones each time, 7 rows of add-on 12.1 (a cut-in has no controls): 9 and 10 of 14, after the first repair 10 and 10, after the second 10 and 10. The goal was 12. What holds it back, in the words of all six: one drawing for three steps, so the `superArts` shows no new action, and a look around it that could be of any game. The first ends only with the bought showcases (R95). Full marks each time for order and character. After that the independent review found weapons cut off and three steps too alike; both are repaired, and no judge has seen that state.

To look at all ten: `HERO_CUTINS=all HERO_SCALE=1 dotnet test client/Dotnet/Tests --filter Name~OfEachHero` (also `HERO_MS`, `HERO_PHONE`), then `art-src/u01/showcase/words.py client/Build/effects/heroes` lays the words over them.

To look at Kaeda in a fight: `SHOWCASE_FILM=1 SHOWCASE_PHONE=0 dotnet test client/Dotnet/Tests --filter Name~OfEachStep` (0 small phone, 1 tall, 2 tablet), pictures in `client/Build/effects/showcase`. There her Arts picture stands in all three steps, whatever is shipped (`Paintings.AllThree`). Her real ones: `HERO_CUTINS=u01`, as above.

## What a score sheet brings

`ImpactShow.Follow(MotionShow, BodyShow)` gives it the sheets, `ImpactScreen` does it as soon as they are read. Without them, and for every hero without a sheet, all stays as it was (`CameraTests.WithoutASheet`).
The numbers are those of the film; `CameraTests.TheNumbersOfTheFilm` reads them out of `tools/motion/play.py`.

| What | How |
|---|---|
| Whose | Zoom, dark and flood only for the player's own Arts and above, one at a time (`SheetCamera.Leader`). Whoever begins while another one strikes has none, also not later. In the tail of the first one the next may have it. A Skill has no zoom. The dark of its sheet it has only when the player's own hero strikes a giant, as in film 7, and it gives way to any Arts (`SheetCamera.Skill`, T-179). It comes while the first cut goes out, for before the cut it would be one more turn of the light and the great cut would come red |
| Zoom | Around one place of the field that stays where it is, so nothing beside the field can come into sight. Only before a giant the field is moved, so that he stands where the film has him: so much above the field and beside it is seen then: 210 and 47 where the film has them, 351 and 293 in other fights. The place goes on further than he can ever stand away (`FieldLayout.GoesOnAbove`, `GoesOnBeside`, ruling R105). At most 1.35 with everything. The heaviest blow throws the camera at the enemy by .13 for a moment, as in the film |
| Cut off, or another one leads | It goes there within .2 s. The pause and a cut-in hold it |
| `Fight.Gate.View` | How the field is seen, for all. The gate and the limits find every light on the glass with it: painted in places of the field, counted where it is seen. Numbers, names and bars go along, as large as ever: `Fight.PlaceOnGlass` |
| Whoever plans light in places of the gate | Finds them with `Fight.Gate.View`, too: it is set before `EffectShow.Draw`. A planner that counts places of the field plans for others than the gate sees, and then the gate holds its light back |
| The gate says no | A light that has to stay as it was would be larger after a step of the camera. So the camera stands still for that picture and catches up in .2 s |
| Who owns the ground | While an Arts of another element runs, the ground has its deep color and not black, and it changes slowly: 80% at most, so the place shows through (`Flood`) |
| The place stays visible | The dark of a score sheet is drawn with `SheetCovers` (.9) of what the film says. The gate still counts all of the film's, and what shows through as light: a place is never brighter than `Place.Brightest` (`PlacesTests`) |
| One is the big one | While the painted fire of one is on the glass (`EffectShow.Big`) the effects of the others are about half as large and none of them has a large light (`NewestFirstTests`) |
| Everybody is seen in his painting | No room for its light: it waits with the fight standing still, 1.2 s at most, and comes again when its way in was cut short (`ChainBeatTests.WhoBeginsAnArtsIsSeenInHisPainting`: 480 Arts at any moment) |
| Nobody stands in anybody | Who waits stands apart from the others and wholly on the glass, enemies as well (`Casting`, `CastingTests`). Only in the picture: the sim knows nothing of it |
| Behind a cut-in | Alone, the fight stands still: in .07 s the fire, the sparks and the figures go before the panel is there, and the figures come back in .1 s (`ClearTheStage`, `EffectShow.Hush`, `Figure.Veil`). Light that went does not come back. In a fight together nothing goes. `CutInTests.NothingHangsBehindACutIn` |
| The bar of a name | One solid piece over the whole glass in the color of the attack, a darker strip on it for the small word, two lines. Name and bar stay whole until the picture has gone, and then go together. `CutInTests.TheSmallWordIsPartOfTheBar` |
| No room for a painting | It waits for its light for .6 s at most, behind the painting before or while the fight goes on at an eighth of its speed, and then it comes whole, in one picture with its name. A name never stands alone (`RowTests`: rows of four by hand and with Auto). It never comes with less light: gray, with the field shining through it, it looked like a fault. `VeilTests.APaintingIsWholeFromItsFirstPicture` |
| Nothing has a cut edge | Streaks taper, bands are brushed, every small shape fades before its frame (`BorderTests`, `StreakTests`, `CutInTests`) |
| Dark and flood | One color for the glass, `Piece.Shade`, so they are one layer. The film mixes colors, the glass light: `FilmColor.Over`. A dark comes in .05 s at least, with the panel of a cut-in if there is one, and waits when the guard has no room. The rushing lines of the flood would flicker in each place if they ran: so they stand (`ImpactPicture.Rush`), dark lines over red, and each band of them is as bright as the next one. At most 35% |
| Struck enemy | `StruckShow`: his own shape over him (.46 of his color goes), eight times behind him as a rim of 6 units on the side of the party and above him and of 2 on the other, for an even line all round looks like a marker, in the light of whoever strikes, for a score sheet in the cool one of the film, half white, .12 s, after the heaviest blow .30 s, then .25 s to go. While the field is dark every enemy has a weak rim. For everybody's hits, if the one who strikes has a sheet. With painted fire the rim comes once and stays as long as he or the field is dark: a new one with each blow would take turns that the fire needs in the last gate (ruling R105). For the same reason he stays dark between two such blows that are less than a second apart (`Together`). A stand-in does not flash white then (`Figure.IsDark`) |
| Fire behind him | As long as a `burst`, `pillar` or `cone` of the sheet stands behind him (`under`), a soft dark lies between it and him; a third of it where the field is light |
| Reduced flashes | No flood, no color, at most half dark, half of the dark shape, and that comes in .25 s. No camera with reduced shake |
| Who draws him | `StruckPainter` lays the picture that he shows once more over and behind him. His body is the last sprite under his holder (`BattleScreen.HolderOf`). Whoever draws an enemy anew keeps that so |

**R91 with a dark enemy.** On a light ground the look stays as it is, and a drawn rim counts as his outline (the orchestrator, 28 December 2026). On a light ground (a Skill) he is just as light as the gray ground for a moment, on his way to dark and back: by lightness alone 28 to 31% of his outline would stand out. No strength of the dark
avoids that (darker was worse: 22%). What shows him is the rim, a line at least 10 L* brighter than both sides; with it 94% and more, in all sheets, phones and the crowd (`LightLimitsTests.InEverySheetTheBossStandsOut` writes both numbers).

Pictures of all four abilities on three phones: `CameraPictures`, in `client/Build/effects/camera`.

## How strong light may be

What covers a place counts, whether it brings light or only hides. At most 35% outside of the core. The core is at most 12% of the field, may be nearly white
for 0.1 s, then has at most 60%, never over a whole boss, and is back at 35% after 0.5 s. One hit has one core.

Why `NoConfigCanBlind` measures the outline of the boss by lightness and color together (ruling R91): he is red on gray, and an even veil takes the step in
lightness away long before it takes the step in color. Share of his outline that stands out behind an even white veil, without any effect:

| Veil | 10 L* | 5 L* | 10 in CIE Lab, lightness and color |
|---|---|---|---|
| 10% | 87% | 100% | 96% |
| 20% | 78% | 91% | 88% |
| 35% | 37% | 85% | 88% |

So 35% and "60% of the outline by 10 L*" cannot both hold. The test wants 60% in CIE Lab, and at least 45% by 5 L* for whoever sees no colors. The effects of the
five elements keep the stricter ruler (10 L*).

The gate and the limits know the colors of the look as numbers, `ImpactRows.LightOf`. `ImpactTests.TheLightOfEachColorIsThatOfTheLook` goes red when the look changes.

## Measured in the recording, and what we do

30 pictures a second, 1080 units wide, field 1085 high. Seconds from the first streak. Ruling R59: places and times are those of the recording, the
lengths 0.8, 1.2 and 2.0 s those of the spec.

| | Recording | Ours |
|---|---|---|
| Arts: streaks, then the band | 0 to 0.13, then full | 0 to 0.08 (add-on 7.3), then full |
| Arts: the band | y 296 at the left, 414 at the right, down to 783 | the same, from the foot of the field, so that taller phones have more above |
| Arts: figure | from the right as red, green and blue shadows, together after 0.13 to 0.16; y 125 to 783 | 0.16, the same way, shadows and place |
| Name band | y 800 to 916, letters about 56 high | 800 to 916, role `title` (60) |
| Name | slides in from the left, 0.07 | the same way, settled at 0.30 (add-on 7.3) |
| White disc | from 0.37, radius 314, covers at 0.47, gone 0.57 to 0.63 | from 0.24, radius 314, gone after 0.23. Earlier because ours is half as long |
| Leaves | a band of streaks, 0.27 | to the left, toward the enemy, 0.12 (add-on 7.3) |
| Still beat after `arts`, `trueArts`, `superArts` | 0.13 to 0.17, 0.63, 0.2 | 0.2, 0.3, 0.4 (add-on 7.3) |
| `trueArts` | whole field, comes 1.6x large, name 2.2x; own colors at 0.45; leaves in 0.2 as shadows | the same |
| `superArts` | panel 180 to 900, at rest 50 to 1030, bright borders; own colors at 0.53; name at 0.47; leaves in 0.17, larger and fainter; white 0.07 before it | the same |
| Next one waits | cut at 0.37 to 0.47, the next picture follows directly | 0.45, the same |
| Dark while an Arts works | half (mean 71 to 34) until the card stops burning; black within 0.07 from its hit on, back in 0.3 | the same. The figures stay lit |
| Shake | only the field, the bars and cards stand still; a new point each 1/15 s, right-up and left-down; 6 to 10, stronger up to 25, strong 32 to 51 units | 1/15 s, the same way; 14 for a skill, 26 critical, 50 Arts and Break, none for a basic hit (add-on 7.2) |
| Normal hits | no light over the field, a star of sparks for 0.1 to 0.15 | light only on the target, sparks for up to 0.26 |

Left as T-021 has them: win letters, burning cards, words at a Break. The recording has up to five flashes in one second. We stop at three.

## Sounds

Files in `Resources/Blows`, built out of free recordings by `tools/sounds/make.py` (how, and how to put a better one there: `tools/sounds/README.md`). Nothing is made by code any more, and there is no bell (rulings R74, R112).

- `Sounds.cs` has the kinds of blow, `BlowSounds.cs` which file each takes: by what strikes (steel, magic, a body), by the element for a Skill and an Arts. Of each there are two to six, never the same twice in a row, up to
  4% higher or lower and up to 16% softer. The light blows of a series begin softer and climb.
- `BlowDesk` (in the same file) decides which voice plays it: twelve of them, an Arts takes one from a small blow and never the other way round, and of the same kind two at most within 50 ms. Who makes room for whom:
  "The mix" in `client/Assets/Game/Sound/README.md`.
- **On time**: a sound starts in the picture of its contact, because both come from the same hit of the fight. Nothing is counted from the swipe. Before the heaviest hit of an Arts something swells, louder and higher **by how near the
  hit is** (`ImpactShow.Rise`), so a pause, another cut-in or double speed moves it along. 70 ms before the hit all is still, then the one built sound of the Arts.
- At a Break everything drops out for 120 ms, then the Break alone. Hits in that time make no sound, a cut-in that begins then is heard after it. `Sound.Portal` belongs to the summon pages.
- Measured in the whole first fight: `FightMixTests` (in FirstSession). Measured in each file: `BlowFileTests` (there too). **Nobody has heard them yet but the person**: a machine measures, it has no ear.

## For others

- **Art of a cut-in**: `ImpactPicture.FigureBack`, `FigureBody`, `FigureFront` are the three layers, drawn by `CutInPainter`. A person with a bell staff in the color of the element, for everybody who has no painting.
- `ImpactShow.Struck` says each hit with its row. `BattleScreen.Field` is the place to draw in: it shakes along.
- **The enemy's drawings and his leaning** (`enemy`, `lean` of a sheet) are not here: T-163.
- To look at one: `ImpactShow.Strike` and `Call` let a hit or a cut-in happen without a fight.
