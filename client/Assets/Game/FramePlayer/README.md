# Frame player and ArtLab

Shows the frames that `tools/art/post` packs: 24 a second for a unit, 12 for a boss. No Animator, no clip assets, no list of units.

## Show a unit

```csharp
var pictures = UnitLibrary.Load("u01");              // null: no art yet. Do it while the screen loads
var figure = FigureView.Create(pictures, field);     // its transform stands on the ground between the feet
figure.Player.Happened += e =>
{
    if (e.Kind == FrameEventKind.Hit) ShowNumbers();                                        // the picture of the strike is there now
    if (e.Kind == FrameEventKind.Effect) StartEffect(e.Effect, figure.PlaceOf(e));          // such as "fx_fire_slash_m", at the weapon
    if (e.Kind == FrameEventKind.End) figure.Player.Play("idle");                           // what is left of the time goes on into idle
};
figure.Player.Play("skill");                          // false: this figure has no such action, nothing changes

figure.Advance(Time.deltaTime);                       // once for each picture of the screen, and nothing moves without it
UnitLibrary.Clear();                                  // when the battle is over, best in OnDestroy: frees all units at once
```

`Game.FramePlayer` in the asmdef is enough.

| Want | Do |
|---|---|
| Twice as fast, slow motion | `Player.Speed = 2` |
| Stand still for a cut-in or a hit stop (ruling R6) | `Player.Paused = true`, also from inside an event. Nothing is made up for afterwards |
| A strike lands when the sim says | `Player.Speed = action.StartOf(action.Hits[0]) / secondsUntilTheHit`, with `action = Player.Action` |
| Face right | `figure.FacesRight = true`. The files face left |
| Size | The transform's scale. One pixel of the art is 0.01, so a unit is about 2.6 high and a boss 5.2 |
| In front of others | `figure.SortingOrder`. The parts of a boss stay together |
| Flash, fade | `figure.Color` |
| On a page (uGUI, UI Toolkit), where a `FigureView` would lie behind it | An `ActionPlayer` of your own, and `pictures.SpriteOf(part, action, frame)` for each part of `pictures.Figure.Parts`. Each frame has another size: place it by `sprite.pivot`, the ground point |
| Only the timing, without pictures | `new ActionPlayer(...)`: plain C#, tested without Unity |

- **`UnitLibrary.Clear()` is right at any time**: in `OnDestroy`, while scenes change, twice, and with a `Load` in the same frame. Nobody waits for it. It frees
  every unit, so only the screen that owns the figures calls it. A figure that still lives is empty then and its clock goes on. A sprite of your own page is gone: ask for it again.
- **Never call `Resources.UnloadUnusedAssets()`**, a test looks for it. It looks through everything and goes on while a scene changes. Free what you loaded:
  `Destroy` for what you made, `Resources.UnloadAsset` in a player for what came from Resources.
- **Nobody holds a sprite that goes.** `Clear` empties every `FigureView` before it destroys the sprites, and the atlases go last. A page that shows a sprite itself
  (`SpriteOf`) takes it off before `Clear`.
- An `IUnitSource` of your own (tests) frees in `Free` what its `Load` made.
- **It decides nothing.** Damage and its moment come from the sim. `Hit` only says that the picture of the strike is there.
- Frames count from 1 (ruling R26). An action without a loop stays on its last frame: a `ko` lies there until the next `Play`.
- A long step skips pictures, never events. All come in their order, each while `Player.Frame` is its frame.
- The events of frame 1 come with the next `Advance`, not inside `Play`.

## Add a unit

Put the folder that the packer made into `client/Assets/Art/Units/`: `u01/animation.json` and its `atlas_0.png`, `atlas_1.png` ... That is all. It is in
ArtLab at the next Play, in the next build, and `UnitLibrary.Load("u01")` finds it. The packer's other files may lie there too, they never go into the app.

A boss may be in 2 or 3 parts (ruling R21), each packed by itself:

```
boss_fire/parts.json
boss_fire/boss_fire_body/animation.json, atlas_0.png
boss_fire/boss_fire_arm/animation.json, atlas_0.png
```

```json
{ "parts": [
  { "set": "boss_fire_body", "offset": [0, 0], "depth": 0 },
  { "set": "boss_fire_arm", "offset": [-60, -20], "depth": 1 }
] }
```

- `offset`: where the ground point (`pivot`) of the part lies, seen from that of the boss. Pixels, y goes down as in `animation.json`. Drawn on the same canvas: `[0, 0]`.
- `depth`: the higher one is in front.
- All parts run on one clock, so each needs the same actions with as many frames. A hit that several parts name lands once. An effect belongs in one part only.

`Assets/Editor/ArtImport` makes every atlas ASTC 6x6 for both phones, without mipmaps. It writes a warning when a unit takes over 14 MB or a file is wrong,
and a wrong unit stops a build. For a build it writes `Generated/`, one file for each unit, and takes it away afterwards. After a failed
or cancelled build it can lie there until the next build or the next start of the editor. The editor itself never reads it. Never commit it.

## Heroes who move by code (T-212)

Nine heroes have only their approved figure. `art-src/units/by_code.py` cuts it into pieces and moves them by whole pixels: `client/Assets/Art/Units/u02` and so on. When the drawings of one are bought, the packer writes the same files,
or he gets score sheets (`Motion`): then delete his folder's `animation.json` and `atlas_0.png`.

- **In a fight**: `Fight/FrameLooks.cs` is `BattleLooks.Second`, asked after `Motion`. `FighterFrames` says which action and frame, `BlowClock` puts the picture of the strike on the tick of **each** hit of the config, holds the wind-up until
  then and has him home when the action ends. So a change of the kits needs no new picture. An ability without hits plays `cast`, whoever is stunned `dazed`. Who has fallen is darker.
- **`"pixels": true`** in animation.json: true pixels, so its atlas goes to the phone without loss (`UnitTextures`), 4 bytes for a pixel: 3.6 to 6.8 MB for a hero, only for those of the running fight.
- **`"path"`** of an action, one `[x, up]` for each frame: how far his feet are from his place. The pictures have it in them already; the shadow, the bars and the effects follow it.
- **Laws, refused by the tool**: the face of the still is in every picture, pixel by pixel. Nobody who stands slides: he hops or he stays.
- `python3 -I art-src/units/by_code.py u02 --look <folder>` draws a sheet of all poses. A film of a fight: `HERO_FILM=<file> HERO_LOOKS=u03,u07,u08,u14 dotnet test client/Dotnet/Tests --filter Name=Film`, then `art-src/units/film.py`.
- **Plays** (T-259): each ability of each of the nine has a way and a rhythm of its own, written in `art-src/units/plays.py` and put in animation.json as `plays`, the pictures as the action `play` (one frame is one pose). A line says: from tick
  `at` show `pose` and go to `way`, `x`, `up` in `go` ticks. `way` 0 is his place in the fight, 1 the near edge of whom he strikes, 2 the far one; `x` below 0 is to the enemy, `rot` above 0 leans forward; `ghosts`, `flip`, `arc`, `wide`, `high`,
  `out` (off the glass: `up`, `left`, `right`), `ease`. `PlaySheet` lays that on the room he has (`FighterFrames.RoomOf`), so nobody is cut off, and stretches it when a tick of the config moves. Another **number** of hits: run `by_code.py` again,
  until then he moves by `BlowClock` as before. Less shaking in the settings: short ways, no turning over, no after-images. Less flashing: no after-images. Only the picture goes: numbers and rules do not know of it.
  `FighterShow` says what lies where in a picture, `FrameLook` only copies it. It counts the ticks of the **sim**: a stop of the hits holds him in the picture of his blow, never before it, and between two battles he waits at home and then goes on.
  `shapes`: the outermost points of each pose, so that nobody leans into the ground. After-images and bolts pass the last gate of light (`GhostLight`, sheets `Afterimages` and `Bolts`, ruling R85). `PlayedFightTests` plays whole fights with all of it.
  `bolts`: what Oriel and Halden throw, the action `bolt` with one picture of their own pixels. It leaves `from` at `at` and is at the enemy (or over all of them: `up`) after `go` ticks, in the tick of the hit. In a blow the weapon has a rim in the colour of his element.
  **A real drawing for one pose**: put it at `art-src/units/<unit>/poses/<pose>.png` (true pixels, size and feet as the still) and run `by_code.py`. The names of the poses are in his class in `plays.py`. Nothing else changes.
  `poses/struck.png` is no pose of his plays: he shows it in `hit`, for the first four pictures. `art-src/units/poses.py` refuses a drawing of another size, off the ground line, with too many colors, loose pixels or a white edge, before a file is written.
  `poses/poses.json` says what the pixels do not: `serves` (other poses that show this drawing), `x` (so far he is moved aside), `tip` (where a bolt leaves him). `art-src/units/take.py` writes all of it from a bought picture.
  To take a hero out (his own drawings are in): his class in `plays.py` and his folder's two files.
- **On a page of the menus**: `PageFigure.Of("u04")` (`Pages/`), for all ten. Kaeda breathes there in her own drawings (`StandingDrawings`), the others can do every action. Null for whoever has no figure, never that of somebody else.
- **What code cannot do**: a new face, a raised arm, a bent back. Four blind judges named all ten heroes and found nothing broken in the fights, and gave the struck and the cheering pose 2 of 10. Those need drawings.

## ArtLab

Open the scene `ArtLab` and press Play. In a development build: the small button at the left edge of Home. A build for players does not contain it: the
assembly `Game.FramePlayer.ArtLab` is only compiled for the editor and development builds, and its scene is an empty frame there.

Pick unit and action, five speeds, pause, frame by frame, onion skin (blue is the frame before, red the one after), light or dark ground, thumb size (a
figure 132 high on a canvas 1080 wide). It shows memory, the hit and smear frames, and in words what is wrong with a unit.

## Tests

`Tests/Logic` runs in `dotnet` and in Unity. `Tests/*.cs` and `Assets/Editor/ArtImport/Tests` need Unity. `Tests/Drawn~` holds texts only: the puppet of
`tools/art/post/tests/draw.py`, packed by the real packer (`u_drawn` as `ascended` with all 13 actions, both parts of `boss_drawn` as `boss` with `idle` and
`basic_1`, each attack with an effect on frame 2). When the packer changes what it writes, make them again with `draw.write_unit` and `artpost.run.run`.
