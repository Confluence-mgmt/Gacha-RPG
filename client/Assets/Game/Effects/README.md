# Effects: attacks explode with light

Six layers for each Arts, in the shapes of five elements (spec 15.5). A shape says which element it is, the color only says it again.

| Element | Shapes | How they move |
|---|---|---|
| Fire **curls** | flames with pointed, forked tips that roll in, a swirl, embers as dots and streaks | goes up from the ground, hot below |
| Water **arcs** | one breaking wave with torn foam, a splash crown, crescents, rings on the ground, large drops | thrown up, opens, sinks |
| Earth **breaks** | spikes taller than the target, cracks in the ground (dark inside, light at the edge), rocks | up at once and a little too far, then hard stop; rocks fly, fall and lie there. Stone is no light: it hides what is behind it |
| Light **rays** | a few wide shafts and many thin ones, all with hard edges, a star, a halo, glints | there at once, then only thinner |
| Dark **smears** | a black hole with claws and a thin bright rim, dry brush strokes | swallows the target, draws the strokes in and closes; drips off him afterwards |

| Layer | Where | When |
|---|---|---|
| `charge` | round the one who attacks | from its picture on, until the hit. The first blow of the fight says when: `charge` and `travel` wait, or are shorter, so that they end in its tick |
| `travel` or `slash` | to the target, or across it | the same |
| `impact` | on the target | in the tick in which the fight says "hit" |
| `floor` | on the ground, under the figures | the same |
| `screen` | over the field, .42 s on a real clock | with the heaviest blow of an Arts, if the guard has room |
| `spray` | on the target | at a hit without an effect of its own: a few pieces of the element instead of the plain sparks. Nobody writes it into a list |
| `glow` | on the target | after the hit, by the distance of the two pictures |

## Many blows, one hit in the pictures

An Arts has up to twelve blows with shares of their own (ruling R92). The list of a stand-in knows one hit, and it stands for all of them. So each blow comes
as large as it is heavy: the lightest .55 of what is written, the heaviest all of it (`EffectShow.Hit`, `weight`). Each has its `impact`. `floor` and `glow` are lit anew
by a light blow only when those of the same attacker on the same target are half over: before that, ten floors lay on each other, filled the sheet and hid the
boss. Art whose list has an effect for every hit is drawn as it is written.
What fire and water raise behind somebody is faint, deep in color and without a white heart: his outline is seen against them. Those before a giant stand beside him.

## The painted fire of a score sheet

Who plays a score sheet (`Motion/README.md`) has the painted pictures of the film instead of the shapes, for each action whose sheet names effects: arcs, bursts,
columns, comets, cracks, rings of fire, towers and stones, with their sparks, rings and glints. Everybody else keeps his shapes.

- **The rules are those of the film.** `PaintedShow` is `effect()` of `tools/motion/play.py` in C#: which picture, how large, how it grows. Change both. When: `SheetPlay.Shows`. Where: the place of the one who is struck, the body, the tip of the weapon in this drawing, or the middle of the field, never a number of its own. On somebody who is no giant it is .62 as large.
- **Before and behind.** `back`, `floor` and `under` lie under all figures, `mid` and `over` before the enemy and one step behind the one who strikes (`PaintedShow.Between`).
- **As strong as light may be.** In the film the fire covers all behind it. Here `PaintedLimit` lays it on the 18 x 18 places of the last gate first and gives each place what the limits of `Impact` leave (R87, R91), a little less than they allow: the core of the last great blow is strong for a moment, all else is see-through. Broad flames give way before bright hearts and lines, each with its own share at each corner. A place that turned from bright to dark and back too often within a second only goes on the way it goes. So `ImpactShow` need not weaken all effects at once, and nothing is held back: that would flicker. The limits themselves stay in `Impact` and hold without this.
- **Where little of it may be there, pale fire goes over into orange of the same lightness** (`Effects.shader`): thin yellow over a violet sky is gray.
- **Other elements** show the same pictures in lights of their own (`PaintedBook.PaintLights`) until they have series of their own.
- **New pictures:** `tools/art/post/run.sh motion u01 --out <pack>`, then `Tools~/painted.py <pack>`. It writes the atlases and `painted.json`, with what the limits must know of each picture in 16 x 16 parts: a texture cannot be read on the phone.
- **To compare with the film,** let `PaintedStage` (in the tests) play an action and draw the corners of `EffectSheet.Write` with the atlases in linear light.

## Who asks for one

`effects` in `animation.json` of the unit (docs/GACHA_RPG_SPEC.md): `{ "frame": 14, "id": "fx_fire_impact_m", "at": "pivot" }`. The id is
`fx_{element}_{layer}_{size}`, sizes `s`, `m`, `l`, `xl`. What belongs to a hit waits for that hit of the fight: a miss has none. A unit without art gets
the list in `client/Assets/Art/Effects/Resources/StandInEffects/{element}/`. An id that nobody can draw is said once and left out. Hits without an effect (the
basic attack) get the `spray` of their element; without an element they keep the plain sparks of `Impact`.

## Parts

- `Logic/`: plain C#. `EffectBook` reads the lists, `EffectShow` knows what runs, `EffectMoves` where each piece is at each moment, `EffectShapes` and `EffectAtlas` paint the shapes, `EffectQuads` works out the corners.
- `PaintedBook` reads the painted pictures, `PaintedShow` lays them, `PaintedLimit` says how strong each place may be.
- `EffectPainter`: three meshes, under, between and over the figures, one material, one texture of 2048 x 768 with two channels (how much, how hot): 3 MB. The four painted atlases (ASTC 6x6, 5.9 MB) are only loaded when somebody in the fight has a score sheet. `Effects.shader` adds light, and for the dark and for stone it takes some away first.
- `Impact` owns the moment: `ImpactShow` calls `Hit` with the light that `Fight.Flashes` gave, and `Draw`.

**Why no particle system.** The ticket allows Unity's particles, flipbooks and shaders. Meshes of our own are cheaper and can be tested: all
that burns is at most three draw calls, nothing is made while a fight runs, `dotnet` tests see the very corners the phone gets, and the guard can take a
light back in the same picture. `EffectsTests.ItStaysCheapAndMakesNoGarbage` has the budget: at most 96 + 320 pieces of shapes, and how often they fill the field. `PaintedTests.Budget` has it for four painted heroes and a boss.

**Light and the guard.** With a light from the guard an impact is there at once, white in its middle. Without one it grows for four ticks, weaker and with no
white. What lies over the whole field never moves, also when the one who was hit does: each piece only goes, so it is one flash and not several.

Before it comes, each effect tells the guard its place and how much of the glass it changes (`EffectShow.AreaOf`, measured on four grounds, and
`LightBudgetTests.AnEffectIsNoLargerThanItSays` holds it to that). Where the place flashed twice already it comes at .7 of its size, and where that is too
much as well the hit has its plain sparks. Whoever makes a shape larger or brighter sees that test go red, and writes the new area down.

`EffectSheet.HidesAtMost`: no shape takes away more than 85% of what is behind it, the hole of the dark and the stones neither. `Effects.shader` has the same number.
How bright all of it together may be is in `Impact/README.md`, "How strong light may be".

**Whoever is hit stays in sight.** `ScreenshotTests.CrowdedFight`: one Arts after the other from everybody, for each element. A figure counts as gone when
fewer than a third of its places look as they do without effects, as the eye counts light and dark (CIE L*). Never longer than .3 s. What gathers or leaves in the hand of
somebody is small there and grows on its way (`EffectMoves`, Fire): while a hit holds the picture he would else be gone behind his own ball.

**Real pictures later.** Paint the atlas anew with the same cells (`EffectAtlas.PlaceOf`), as a file or in `EffectAtlas.Paint`. Nothing else changes.
Record of the stand-ins: `client/Assets/Art/Effects/asset.json`.

**To look at them.** `ScreenshotTests` in `Impact/Tests` writes pictures into `client/Build/effects` (not in git), without Unity.
