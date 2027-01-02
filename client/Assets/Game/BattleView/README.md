# BattleView: a fight on the screen

One real fight, run by `Game.Sim` on the phone and drawn from its state and events. Nothing here decides anything about the fight.
The looks are stand-ins (ruling R58) until their art comes: plain shapes in the frames of the later art, and the giant we own for every boss. The ground and the enemies of the first three chapters are drawn.

- `Logic/`: plain C#, tested here with `dotnet test client/Dotnet/Tests --filter FullyQualifiedName~BattleView`. Everything that can be wrong lives there.
- Beside it: what needs Unity. `Tests/BattleSceneTests.cs` runs it in play mode, on GitHub after a merge into main, and two moments of the test fight are drawn there.

## Open a fight

`BattleScreen.Open(new FightOrder(stage, party, seed))` goes to the Battle scene. The setup is made by `Game.Sim.FromConfig`, as on the server.
A second call while one is loading is ignored and returns false. Without a call the scene says that the fight cannot start.
`BattleScreen.OpenTest()` takes `FightOrder.Test`: the stage `FightOrder.TestStage` and the first units of the config. It needs no
server, and it is only in the editor and in a test build (`GAME_TEST_BUILD`), which offers it on its start screen: `Assets/Game/TestBuild`.

**A fight that somebody else runs**, as the server does with a raid: give the order a `Together` with an `IFightSource`, the player's slot and the rules of the room. Then only the ticks that the source knows are played,
with the taps that the source says. `fight.Press` hands a tap to the source. No pause, no text, no cut-in and no way between two battles holds it. A display that is behind hurries
(1.25 and 2 times), and from 27 ticks on it skips: at most 120 ticks in one picture, without `Ticked`, strikes or sounds. Whoever adds something up listens to `fight.Skipped` too. When the state is not the one that the source knows,
`Differs` is called once and nothing goes on. Without a source nothing of this happens. `RoomScreens/ServerFight.cs` is the one there is.

## For the controls and the overlay (T-021)

Register a feature with an `Order` above 0. Then `BattleScreen` is on the scene frame already:

```csharp
var screen = frame.GetComponent<BattleScreen>();
screen.HidePlainControls();              // buttons, box at the end, bars over the figures, line between the battles
screen.WhenReady(() => Build(screen));   // at once, or when the fight is loaded
```

| Question | Answer |
|---|---|
| Who moves a figure only in the picture? | `Figure.StageX`, `StageY`, `Front`, `Poised`, `Goes` (how far he is on his way to the enemy), `Hops` (how much of his own leaps he does), `KeepsOff` and `StandsStill`, written by `Impact.Casting` alone. `Fight.Place` has the first three in it. `Veil` hides him behind a cut-in (`ImpactShow`) |
| Where does a unit stand on the screen? | `fight.Place(screen.Layout, fight.Figures[i])`: feet, head, width, height, in units of the canvas from its top left. `i` is the place in `BattleState.Units`, so `Figures[event.Target]` was hit. `figure.OpacityAt(fight.Clock.Time)` is 0 when it is not there. A team waits further apart than in the sim (`Logic/Stands.cs`) and keeps almost to its rows, so in depth two of them are always at least 48 pixels apart, in every fight (56 where no team stands on the other side). That is only in the picture, `State` has the real place. Whoever has walked 4.5 units, or has an enemy within 2.5, is drawn there: from 9 units on he goes there step by step, no faster than he walks (in the Arena up to 1.5 times), so the picture never swaps the sides of two who fight (`SidesTests`). Whoever strikes keeps his ground, unless somebody runs at him and would else be drawn behind his back. A hero with drawings waits a run-up further away (`Figure.RunUp`, set by `Motion`); it is in this place already. **To hang something on him ask `fight.PlaceSeen`**, the same with the way that he is drawn from there while he strikes |
| Where may I put things? | `screen.Layout`: the field ends at `FieldHeight`, everything below is free. Ask in each picture, a tablet can be turned into a window of another size. `frame.Menu` begins at the top of the safe area, the canvas at the top of the screen |
| What happened? | `fight.Ticked`: after each tick, with `fight.Events` and `fight.State` of just this tick. At 2x there are two in one picture, so do not look in Update |
| Which hits are shown now? | `fight.Strikes`, with the time since when |
| Draw the hits myself | `screen.HidePlainHits()`, and `screen.Field`: shake it, put sprites under it. `figure.Late`, `AsideX`, `AsideY` hold back or move the picture of one figure, never the unit |
| Once for each picture, before it is drawn | `fight.Passed`. What was pressed while the clock is held: `fight.Waiting` |
| Let something shine | Ask `fight.Flashes` first: `Ask()` for a small light, `AskWhole` for one over a large part of the glass, `AskHere` for a place, light or dark, `Change()` when something large comes or goes in any case, `Open()` and `Close()` when nobody knows yet how long it stays. One guard for hits, cut-ins, words and all that is still to come: at most three flashes in a second, two of them large (spec 15.5) |
| Cover the screen with light or dark | The guard is only the plan. What really lies over the glass goes on a sheet of the last gate: `fight.Gate.Paint(LightSheet...)`, lay it, `Gate.Shows()`. False: show what was there before, or less. Others may use five changes in a second, a cut-in beside which nothing else shone also the sixth, to leave. It never lets a seventh opposing change of a place begin within a second, over an area that counts, whatever was asked. So never draw light past it. It looks at 18 x 18 places, each at its middle; thin things that fly (sparks, splinters) are left out. The dark on the way is `fight.WayDark`, what the gate let through, and not `Moment.DarkAtTime` The sheet has two numbers for each place (T-239): what is found in its middle, where the gate plans ahead, and the real share of all light in it (`LightMap.LayShare`), where it only keeps the rule. `Lay` writes both; whoever has thin lines writes them apart, as `LightPainter` does. |
| A tap | `fight.Press(new BattleInput(...))`. It counts in the next tick. Never change `State` |
| The taps for the server | `fight.Inputs`. A Continue is not in there: it costs crystals, so the server writes it itself and refuses a list with one. Press it (`InputAction.Continue`) only when the server has said yes. It counts after a defeat and nowhere else |
| Speed | `fight.Clock.NextSpeed()`, `Speed`. The steps come from the config |
| Pause | `screen.Pause()`, `screen.GoOn()`. Not with a source. The phone pauses by itself in a call, also while the fight loads |
| Stop for a cut-in or for something to read | `fight.Clock.Set(Hold.CutIn, true)`, `Hold.Reading`. Holds add up: it goes on when nobody holds. What a slow picture had left over is dropped |
| Time for own animations | `fight.Clock.Time`, in ticks. It stands still in a pause and runs twice as fast at 2x |
| Leave, again | `screen.Leave()`, `screen.Again()` |

**Moments** (`fight.Moment`): the sim waits while the party comes in (`Opening`) and on the way to the next battle (`Between`). Order and times
follow docs/REFERENCE_TOUR.md. This folder draws the circles of light, the dark and a plain line with a mark. The words START, LAST BATTLE and
the name of the stage belong to T-021: `LeadsToTheLast`, `LineAtTime`, `MarkAtTime` say when, `fight.WayDark` how dark it is. `fight.SkipMoment()` ends one, and everybody is there.
A tap during a moment is kept and counts in the first tick after it.

Layers: `frame.Background` and `frame.Menu` lie over the figures. The sorting orders of the sprites are the constants at the top of `BattleStage.cs`.

## How large figures are (rulings R66, R75, R77)

One pixel of the art is `FieldLayout.ArtPixel` = 2 units of the canvas, for every hero, enemy and boss in every row: two pixels of the glass at 1080 wide,
1.33 at 720 and 2.39 at 1290. So a figure has the same share of the screen on every phone. Nobody is smaller because he stands further back: his place, the
order and the shadow say that. Large bodies have more rows. `Logic/Body.cs` has the numbers of `art-src/units/<unit>/figure.json`; **a new `figure.json` that is not
104 rows on 256 x 256 needs a line there**, and `FieldTests.FrameOfR66` says so. `BattleStage` puts the feet on whole pixels of the glass, also while somebody walks.

The material of the art is `Shaders/Resources/Figures.shader`: enlarged by the next whole number, then brought to size with an edge of less than one pixel.
Whatever filter a texture has, it reads only the middles of its pixels. The same steps stand in `Logic/PixelFilter.cs`, where dotnet tests them: change both.

**Nobody hides another.** `Logic/Stands.cs` has the places of a team before it goes to fight, only for the picture. `FieldTests.NobodyIsCutOff` puts every finished
hero in every place of every kind of wave: wholly on the glass, at most a third of him hidden, never the face. It reads `Tests/Logic/silhouettes.json`; after a new
figure run `Tests/silhouettes.py`. The same limits hold for the eight figures in the Arena: `FieldTests.TwoTeamsFaceEachOther`.

`FigurePlace.Scale` is for pixels of the art, `PlainScale` for those of a stand-in's frame of 384 (a boss 768).

## The places (T-214)

Every fight stands on a painted place: `Place.Of(config, stage)` says which one, by the chapter of the story, else by the element. The arena and every stage that nobody knows get `Place.Safe`, the dark one.
`Logic/Places/PlaceView` says where the three layers lie and how far each stays back when the camera moves; `PlacePainter` draws them, over the plain ground, which stays when a picture is missing. Beside and above a picture lies its mirror
image, for the camera of an ability (`Above`, `Beside`: the numbers of `FieldLayout.GoesOn...` in PR 274).

- **Another place**: three pictures `<name>_far`, `_middle`, `_ground` from `Assets/Art/Places/Paint~/places.py`, a line in `Place.All`, and its stages in `Place.Of`. The script also writes `Tests/Logic/places.json`, what a machine without Git LFS measures.
  `PlaceTests` (Impact) then holds it to R87 and R91: everybody stands out before it, at rest and behind the effects. So keep it darker and softer than whoever fights, above all behind the heads: about 400 units above the ground.
- **The giant** (`PaintedGiant`, `GiantLook`) stands for every boss without drawings of his own. A boss with an `enemy_parts.json` (Motion/Enemy) never sees it.
- **The card** (`StageCard`, T-266): the place of the fight, slowly moving, who waits there as a dark shape, then the stars and the name, while it loads. A tap goes on. It stands at least 2 s when a player chose the stage, half a second when the fight follows by itself (`FightOrder.FollowsByItself`), and only as long as it loads when the server runs the fight. It goes softly over the field, and nothing is black in between. The stage is drawn once before it goes (`TheStageIsDrawnBeforeTheCardGoes`, `NoPictureIsPaleWhenTheFightBegins`): whatever is made in the middle of a picture stands there as it was made until the next `Update`, and a plain piece is made white. Its pictures: `Preview~/card.py`. While it fades the first finger belongs to the field already (`FirstTouchTests`, T-270). Only a second tap on "Tap to begin", quick or while the card still fades, spends nothing there (`SecondTap`).
- **See it**: `FIGHT_PICTURES=1 dotnet test client/Dotnet/Tests --filter Name~PicturesOfRealFights`, then `node client/Assets/Art/Places/Paint~/fights.mjs <new folder>`: three real fights and their cards on three phones. It needs `git lfs pull`.

## The enemies

`Logic/Enemies/EnemyFigures` says from the id in the config which body an enemy has (hound, shield bearer, mage, knight) and which picture: `Assets/Art/Enemies/Resources/Enemies/<body>_<element>.png`, six drawings, true pixels. `EnemyMoves` chooses
the drawing from the state of the fight, never from a time of its own: up as long as the last orb is full and before each hit, down with the hit, struck, fallen. `EnemyLook` shows it. Nobody with a body of ours is without a picture (`EnemyFigureTests`); a boss has the giant.

- **The captain** is the knight of the fifth stage of every chapter (`EnemyFigures.HasCaptain`): the config has no row for him. He is the same picture with an ivory comb on his helmet. `Figure.Kind` says who somebody is.
- **They look to the right** in their pictures, unlike heroes. The holder turns enemies, and `EnemyLook` turns them back, so their light comes from the side from which that of the heroes comes.
- **Nothing of them is cut off.** `EnemyFigures.WholeOf` is all that is drawn in a pose, with staff, blade and mace, and `Body.Needs` the most of it with his steps: that much glass `FieldLayout.Place` keeps on both sides of him, all the time and not only when he lifts his weapon, so nothing jumps. Everybody who asks for his place gets this one; the sim does not know it. `TheWholeWeaponStaysOnTheGlass` plays fights on every size of glass, `NobodyIsCutOff` has all poses at the start.
- **What is loaded and drawn**: at most four pictures a stage and four draw calls at once (`PicturesAndDrawCallsOfThreeWaves`), 1.05 MB a picture.
- **Another element, or a drawing changed**: `art-src/worlds/pack.py`. It paints the crimson cloth and the orange light in the lights of each element and writes `Tests/Logic/enemies.json` and `enemy_silhouettes.json`. Another body: `EnemyBody`, `BodyOf`, `RowsOf`, `EdgesOf`, `WholeOf`, and its drawings (`art-src/worlds/README.md`).

## For the art (T-034)

Set `BattleLooks.Art` in the Register method of a feature. `Make(figure, holder)` puts sprites under the holder and returns who shows them. Null: no
art for this one, it stays a plain shape. The holder stands at the feet with the right size and side, if a sprite has 100 pixels per unit, its pivot
at the feet (`figure.Body.FeetX`, `FeetY`, from the top left of its picture) and looks to the left. The sprites that are there when `Make` returns get the
material of the figures; one that comes later takes `sharedMaterial` from them. A look that leaves its place (Motion) is an `IOwnShadow`: then the stage draws no shadow. `FigureShot.Pose` has the names of
`animation.json` (`Poses.Name`), `Ticks` counts 30 a second since the pose began. A frame at 24 a second is `Ticks / 30 * 24`: then the picture
of the hit falls on the tick of the hit.

## The config

The app reads the shipped `/config`: the editor from the folder, a build from its streaming assets (`Editor/ConfigIntoTheBuild.cs`).
