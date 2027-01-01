# Motion: the score sheet of an ability, on the clock of the fight

Reads the `motion.json` of a unit and says in each picture which second of which sheet is to be seen, and which of its lines. It draws nothing and
changes nothing in the fight. The format: `docs/MOTION.md`, "The data of an ability". Only the packer (`tools/art/post`) changes it.

## Use it

```csharp
var u01 = MotionSheets.Read(json, "u01");                    // once, before the fight. FormatException says in words what is wrong, and where
var show = new MotionShow(fight, config, id => id == "u01" ? u01 : null, Debug.LogWarning);   // config: the one the fight was made from. null: a unit without sheets

// In each picture, after fight.Pass. Of and Leaving take the place in fight.Figures.
var play = show.Of(i);                                       // null: no sheet, it stands or walks as Figure.Pose says
if (play != null)
{
    var seconds = play.SecondsAt(fight.Figures[i].Late);     // the body, held back by a hit-stop
    var at = play.Sheet.BodyAt(seconds);                     // Body[at] counts, and he comes from Body[at - 1]
    var pictures = play.Sheet.Body[at].Drawing?.Of(play.Sheet.WeaponAt(seconds));     // null: he is not to be seen
    foreach (var line in play.Sheet.Effects)
        if (play.Shows(line, out var age)) Paint(line, age, play.TargetOf(line), play.Strength);
}
var old = show.Leaving(i);                                   // the same for what still flies of the action before: Strength falls to 0 in .2 s

show.Stop();                                                 // when the screen goes
```

| Question | Answer |
|---|---|
| Is this line to be seen? | `play.Shows(line, out age)`, for effects, enemy, lean, camera, dark and flood alike. Never look at `At` yourself: a line that waits for a hit comes with it, already as old as it should be, and never after a miss, nor without the gift it shows |
| Who is "enemy"? | `play.TargetOf(line)`, a place in `fight.Figures`. When several are struck: `play.Struck(line.Hit, i)` for each |
| Something sinks back longer than the file says? | `play.Shows(line, out age, longer: .45f)` |
| Two actions at once? | At most: one that is played and one that burns out. The body belongs to `Of` alone |
| Keep a `SheetPlay`? | No. It is used again for the next action. Lines, sheets and drawings may be kept |
| Garbage? | Reading makes some, once. Asking makes none, nor does following the fight |

## The bodies (`Logic/Play`, `Play`)

`BodyShow` turns the line that counts into a place on the glass: where the feet are, how high, which drawing, how stretched, how many after-images, how strong the shadow. `Play/` only draws that.
Rules and numbers are those of the film (`tools/motion/play.py`: `body`, `draw_body`, `pose`): change both. `MotionFeature` sets `BattleLooks.Art`; whoever has no `Resources/Motion/<unit>/` stays a plain shape and moves as ever.

```csharp
var motion = frame.GetComponent<MotionScreen>();   // after BattleScreen.WhenReady. Show: the sheets. Bodies: this
if (motion.Bodies?.Of(i) is { } shot)              // null: no drawings. Ask anew in each picture
{
    // shot.X, shot.Y the soles, shot.Ground the floor under them, units of the canvas. shot.Picture is null while he is out of the glass
}
```

- **Where is she drawn?** Not at `Fight.Place`: that is where she waits, also while she strikes at the enemy. Three values, the first is almost always the one you want:

  | Value | What it is |
  |---|---|
  | `Fight.PlaceSeen(layout, figure)` | **Where she is drawn, on the ground.** For whatever hangs on her or comes from her: numbers, plates, light, effects. Works for everybody, also for those without drawings |
  | `Bodies.Of(i)`: `shot.X`, `shot.Y`, `shot.Ground` | The same X on whole pixels and with her trembling, and her soles when she leaps. For what clings to the body or the sword |
  | `Fight.Place(layout, figure)` | Where she waits. For the row (`Order`), and for whoever reckons ways |

  `PlaceSeen` = `Place` + `Figure.Drawn`, which `BodyShow` writes when the figures are drawn. Whoever asks in `Fight.Ticked` gets the one of the picture before. `HungTests` measures the real overlay, hits and effects against `shot.X`.
- **T-160 (effects)**: `play.Shows(line, out age)` for what and when, `BodyShow.Width` for a length of the sheet, `shot.X` and `shot.Y` for whatever clings to him. In front of him: his order (`Fight.Place(...).Order + shot.Order`) and one more.
- **T-161 (camera, darkness)**: the bodies stand in the space of the camera like every figure, so zoom and shake take them along. Shadows are at order 0.
- **The run-up.** In the sim he stands at arm's length, where film 7 has him strike. So `BodyShow` writes `Figure.RunUp` (units of the canvas, only for the picture; the sim never hears of it), and while an enemy lives he waits
  where the film has him: .28 of the field from the edge of a boss, .7 of that from somebody of a hero's size. He is there between the blows already, because `skill` and `basic` begin when the film is on its way: a hop back would have no time. When
  an enemy comes suddenly he hops back in .18 s (longer for a longer way), as at the end of a blow. `Fight.Place` has it in it: **do not add it again**.
  - Less of it, but never under `LeastOfRunUp` (.6): at the edge of the glass, where another hero would hide him, and before somebody who runs up himself (arena: half each). A boss who presses the party to the edge is struck deeper inside for it.
  - Thrown back by a boss he stays 120 from the end of the glass, as far as the sim has him there: the run-up gives way.
  - He turns round only when the enemy is behind him and the glass has no room on this side; not on his hop home, and not back again within .25 s, unless he strikes.
  - The place of a blow is where both stood when it began. `WayTests` measures all of it in every stage and raid and in the arena.
- **Before a drawn enemy** (T-241) she stands on his line of the ground, 6 units nearer, as before a giant, and is there before she is beside him (.05 s). His edge is that of his drawing in the pose he shows and her own shoulder beyond it. In the Arena both have drawings and would trade rows, so there everybody keeps his own (`WayTests.SheSharesTheGroundOfWhomSheStrikes`).
- **Her holder stays in her own row** meanwhile: BattleStage puts it at `Fight.Place`. So whatever hangs on it, body, after-images and shadow, is laid with `BodyShot.FromHolder`, never counted from `Ground`, which is the line she stands on. Until run 53124614302 it was, and she struck up to a row away from her own fire (`WayTests.HerBodyHangsWhereSheStands`).
- **Where the app has to differ from the film**: the edge is that of the enemy who is meant, however wide. He keeps the place of his blow until `tail`, then the rest of the sheet leads him to where the sim has him by now, also when the sheet gave way to
  walking. Where the sheet knows no way he slides there in .12 s. **The last blow of a battle is seen to its end** like every other; only a sheet with a blow still to come lets him walk along to the next battle. In the rows at the back
  **a leap in which he hangs in the air is lower**, so that his head stays on the glass, and the way out at the top ends at the edge of the glass when it does in the film: there he is gone for .23 s, here for .22 to .24 s on every glass and in every row.
  Before a boss he is always in front.
- **After-images are light** and ask the last gate (`LightSheet.Bodies`). In the second before a painted blow, and in a quick row, they have .35 of their light (`BodyShow.Faint`, `BodyShot.GhostShare`): else they use up the turns that the blow needs (T-179). "Fewer flashes": none.
- **Colors**: the film mixes the numbers of a picture, the project adds up light (Linear). `BodyLight` turns one into the other, for the shader, the shadow and the gate. Over the field an after-image is at most .04 (of 1) beside the film. `LightTests`
  reads the numbers of the film out of `play.py`.
- **Whole pixels**: `BodyPixels` doubles or leaves out whole rows and columns, and moves hair and coat by whole pixels. `Resources/MotionBody.shader` does the same, `BodyTests.TheShaderReadsTheSame` compares the two texts.
- **Memory**: 4.5 MB for a hero, without loss. ASTC 6x6 would take .5 MB and gives 23 of 100 pixels another color, ASTC 4x4 1.1 MB and 3 of 100. So four heroes
  cost 18 MB, an arena of eight different ones 36 MB, and all ten at once would cost 45 MB. **Only the heroes of the running fight may be loaded**: never a list of all, and nothing kept from one fight to the next. `MotionPictures` frees them with the scene.
- **A sheet that does not fit the config** is left out. Whoever looks on gets a warning, a test run does not, but `MotionScreen.Unfit` lists it.

### Five moments, film and app

Boss of the test fight, canvas 1080 x 1920, back half of the field. "Up" in units of the canvas. The pictures side by side are with the ticket and not here: the film shows art that is not in this repo.

| Moment | Drawing in both | Rows x columns in both | Up: film | Up: app |
|---|---|---|---|---|
| `skill`, 1.40 s, second swing | `sm_over` | 273 x 248 | 52 | 52 |
| `arts`, 1.07 s, first dash has struck | `hit` | 264 x 252 | 0 | 0 |
| `true_arts`, 1.62 s, the dive begins | `fall`, tint of fire, 4 after-images | 272 x 248 | 453 | 335, lower because of the row |
| `super_arts`, 3.30 s, the blade is pressed in | `press`, freed | 256 x 256 | 0 | 0 |
| `super_arts`, 5.25 s, stands free | `free`, freed | 256 x 256 | 0 | 0, already on his way home |

What the film has and this has not: effects, numbers of the hit (T-160), camera, darkness and color behind them (T-161), and the art of an enemy (T-033). The first .06 to .16 s of the run in `basic` and `skill` lie before `start`: here he covers them in the bridge of .12 s. Hit-stop is caught up again, so he is home .1 to .3 s earlier. It holds him in the drawing of the blow, .02 s after the hit, and not in the one before it (`BodyShow.HeldAt`).

## The enemy (`Logic/Enemy`, `Enemy`)

His drawings, the wind-up, how he takes a blow: `Enemy/README.md`.

## How the time runs

- **The start and each hit lie on their tick of the sim**, and all between two of them is stretched evenly. The moment is that of `fight.Ticked`, so the blow is
  seen with its number, its shake and its sound. After the last hit a second is a second (at 2x half of one).
- **Up to the last hit the sim alone says how far the sheet is.** When no tick comes (pause, call, cut-in, the way to the next battle, a server that is late), it stands, just before the
  next blow at most. Afterwards nothing is left that might not happen, so the tail runs on with `fight.Clock.Time`, also when the fight is over.
- **Skipped ticks and a fight that is joined in its middle** come out right, because everything is reckoned from the state and the events of the sim. When it is joined, nobody knows what
  earlier hits did: their lines stay away.
- **Cut off** (stunned, fallen, another action, the end of the fight): the body goes at once, what had begun burns out, nothing new comes.
- **The tail gives way** to a new action, a stun or a fall at once, to walking, to being struck and to the victory from `tail` on. `ko` and `victory` stay in their last drawing.
- **Whoever fights at arm's length walks home as soon as the sim is done** (`play.IsFinished`), and that is before `tail`: the feet already move while the sheet still
  shows the held blow. Whoever draws the body keeps its place until `tail` and then lets it catch up.
- **On the way to the next battle** a sheet with blows still to come stands for up to three seconds, because the sim strikes the next enemy with them.
- **A miss** and a hit on somebody immune have no lines, as in `Impact`. The body swings all the same.
- **Struck and fallen (`hit`, `ko`) begin with the drawing after `start`** when it comes within one tick: the line at `start` is still the stance before the blow, and a hit-stop
  would hold him in it. So he shows `hurt` in the very picture of the blow. Each blow begins it anew, but not within 7.5 ticks of the last one.
- **`gives`** shows only when the ability brought somebody something, in the tick of its last hit or, without hits, at the second `gives` of the action, which lies on the tick of the sim
  as a single hit would. A burn that was resisted, a heal for somebody who was whole, a gift to a full gauge: not seen.

### How it knows that something was given

The sim has no word for it, so `Gifts.cs` compares the events and the state of that tick with the effects of the ability, by kind and by who gets them. An older heal of the same hero that
pays in that tick is no gift, nor is an ailment that ends by itself. If two heroes cleanse the same one in the same tick, both show it. **Refused in words, and then the ability has no sheet**,
only when a line says `gives` and the ability

| Brings | Why |
|---|---|
| nothing besides damage, or only what it costs | there is nothing to show |
| something before the last hit (R92) | the picture would show it with the last one |
| a shorter cooldown; break damage beside that of the hit; gauge for the weakest; gauge or a heal each second without an end; a heal or gauge at once that comes only sometimes; two heals at once, one of them for the weakest | no event, or one that looks the same comes from elsewhere |

No ability of the config is among the last row today.

## Against the config

`sheets.FaultsAgainst(config)` compares each ability with the config, as the sim gets it: another ability (`for`), another number of hits, a `gives` that nobody could tell, or a sheet that would run faster than 1.6 or slower than .6 times. Empty: all
of it fits. In a fight `MotionShow` asks the very same, `say` hears it, and only that action has no sheet.
The shipped sheets fit the shipped config, and `SheetTests.TheShippedSheetsFitTheShippedConfig` keeps it so: whoever changes the times of an ability changes its sheet too. The other tests here bring times of their own.

## Tests

`dotnet test client/Dotnet/Tests --filter FullyQualifiedName~Game.Motion`. `Tests/Sheets~/u01.json` is a copy of the file that T-158 wrote; `broken.json` beside it holds what the
reader must refuse. The packer of T-158 reads the same list and never writes any of it. Unity passes over the folder.
