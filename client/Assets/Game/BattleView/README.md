# BattleView: a fight on the screen

One real fight, run by `Game.Sim` on the phone and drawn from its state and events. Nothing here decides anything about the fight.
The looks are stand-ins (ruling R58): plain shapes in the frames of the later art, on a plain ground.

- `Logic/`: plain C#, tested here with `dotnet test client/Dotnet/Tests --filter FullyQualifiedName~BattleView`. Everything that can be wrong lives there.
- Beside it: what needs Unity. `Tests/BattleSceneTests.cs` runs it in play mode, on GitHub after a merge into main, and two moments of the test fight are drawn there.

## Open a fight

`BattleScreen.Open(new FightOrder(stage, party, seed))` goes to the Battle scene. The setup is made by `Game.Sim.FromConfig`, as on the server.
A second call while one is loading is ignored and returns false. Without a call the scene says that the fight cannot start.
`BattleScreen.OpenTest()` takes `FightOrder.Test`: the stage `FightOrder.TestStage` and the first units of the config. The button `test-fight` on Home does
that. A development build has it on the start screen as well, because the test fight needs no server.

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
| Where does a unit stand on the screen? | `fight.Place(screen.Layout, fight.Figures[i])`: feet, head, width, height, in units of the canvas from its top left. `i` is the place in `BattleState.Units`, so `Figures[event.Target]` was hit. `figure.OpacityAt(fight.Clock.Time)` is 0 when it is not there. The party keeps almost to the rows of the start, so two of them are always 52 pixels apart in depth, in every fight: only in the picture, `State` has the real place |
| Where may I put things? | `screen.Layout`: the field ends at `FieldHeight`, everything below is free. Ask in each picture, a tablet can be turned into a window of another size. `frame.Menu` begins at the top of the safe area, the canvas at the top of the screen |
| What happened? | `fight.Ticked`: after each tick, with `fight.Events` and `fight.State` of just this tick. At 2x there are two in one picture, so do not look in Update |
| Which hits are shown now? | `fight.Strikes`, with the time since when |
| Draw the hits myself | `screen.HidePlainHits()`, and `screen.Field`: shake it, put sprites under it. `figure.Late`, `AsideX`, `AsideY` hold back or move the picture of one figure, never the unit |
| Once for each picture, before it is drawn | `fight.Passed`. What was pressed while the clock is held: `fight.Waiting` |
| Let something shine | Ask `fight.Flashes` first: `Ask()` for a small light, `AskWhole` for one over a large part of the glass, `AskHere` for a place, light or dark, `Change()` when something large comes or goes in any case, `Open()` and `Close()` when nobody knows yet how long it stays. One guard for hits, cut-ins, words and all that is still to come: at most three flashes in a second, two of them large (spec 15.5) |
| Cover the screen with light or dark | The guard is only the plan. What really lies over the glass goes on a sheet of the last gate: `fight.Gate.Paint(LightSheet...)`, lay it, `Gate.Shows()`. False: show what was there before, or less. Others may use five changes in a second, a cut-in beside which nothing else shone also the sixth, to leave. It never lets a seventh opposing change of a place begin within a second, over an area that counts, whatever was asked. So never draw light past it. It looks at 18 x 18 places, each at its middle; thin things that fly (sparks, splinters) are left out. The dark on the way is `fight.WayDark`, what the gate let through, and not `Moment.DarkAtTime` |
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

## For the art (T-034)

Set `BattleLooks.Art` in the Register method of a feature. `Make(figure, holder)` puts sprites under the holder and returns who shows them. Null: no
art for this one, it stays a plain shape. The holder stands at the feet with the right size and side, if a sprite has 100 pixels per unit, its pivot
at the feet (192, 344 from the top of 384 x 384, twice that for a boss) and looks to the left. `FigureShot.Pose` has the names of
`animation.json` (`Poses.Name`), `Ticks` counts 30 a second since the pose began. A frame at 24 a second is `Ticks / 30 * 24`: then the picture
of the hit falls on the tick of the hit.

## The config

The app reads the shipped `/config`: the editor from the folder, a build from its streaming assets (`Editor/ConfigIntoTheBuild.cs`).
