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

## Who asks for one

`effects` in `animation.json` of the unit (docs/GACHA_RPG_SPEC.md): `{ "frame": 14, "id": "fx_fire_impact_m", "at": "pivot" }`. The id is
`fx_{element}_{layer}_{size}`, sizes `s`, `m`, `l`, `xl`. What belongs to a hit waits for that hit of the fight: a miss has none. A unit without art gets
the list in `client/Assets/Art/Effects/Resources/StandInEffects/{element}/`. An id that nobody can draw is said once and left out. Hits without an effect (the
basic attack) get the `spray` of their element; without an element they keep the plain sparks of `Impact`.

## Parts

- `Logic/`: plain C#. `EffectBook` reads the lists, `EffectShow` knows what runs, `EffectMoves` where each piece is at each moment, `EffectShapes` and `EffectAtlas` paint the shapes, `EffectQuads` works out the corners.
- `EffectPainter`: two meshes, under and over the figures, one material, one texture of 2048 x 768 with two channels (how much, how hot): 3 MB. `Effects.shader` adds light, and for the dark and for stone it takes some away first.
- `Impact` owns the moment: `ImpactShow` calls `Hit` with the light that `Fight.Flashes` gave, and `Draw`.

**Why no particle system.** The ticket allows Unity's particles, flipbooks and shaders. Meshes of our own are cheaper and can be tested: all
that burns is at most two draw calls, nothing is made while a fight runs, `dotnet` tests see the very corners the phone gets, and the guard can take a
light back in the same picture. `EffectsTests.ItStaysCheapAndMakesNoGarbage` has the budget: at most 96 + 320 pieces, and how often they fill the field.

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
