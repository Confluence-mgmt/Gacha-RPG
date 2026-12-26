# Effects: attacks explode with light

Six layers for each Arts, in the shapes of five elements (spec 15.5). A shape says which element it is, the color only says it again.

| Element | Shapes | How they move |
|---|---|---|
| Fire **curls** | flames that roll in at the tip, a swirl, embers | bursts open, turns, rises |
| Water **arcs** | crescents, broken rings, drops | sweeps, widens, falls |
| Earth **breaks** | spikes with flat faces, jagged cracks, rocks | up at once and a little too far, then hard stop; rocks fly and fall. Stone is no light: it hides what is behind it |
| Light **rays** | straight beams, a star, a halo, glints | there at once, then only thinner |
| Dark **smears** | dry brush strokes, a blot, flecks | pulled across, one over the other; takes light away, only its torn rim shines |

| Layer | Where | When |
|---|---|---|
| `charge` | round the one who attacks | from its picture on, until the hit |
| `travel` or `slash` | to the target, or across it | the same |
| `impact` | on the target | in the tick in which the fight says "hit" |
| `floor` | on the ground, under the figures | the same |
| `screen` | over the field, .42 s on a real clock | the same, if the guard has room |
| `glow` | on the target | after the hit, by the distance of the two pictures |

## Who asks for one

`effects` in `animation.json` of the unit (docs/GACHA_RPG_SPEC.md): `{ "frame": 14, "id": "fx_fire_impact_m", "at": "pivot" }`. The id is
`fx_{element}_{layer}_{size}`, sizes `s`, `m`, `l`, `xl`. What belongs to a hit waits for that hit of the fight: a miss has none. A unit without art gets
the list in `client/Assets/Art/Effects/Resources/StandInEffects/{element}/`. An id that nobody can draw is said once and left out. Hits without an effect (the
basic attack) keep the plain sparks of `Impact`.

## Parts

- `Logic/`: plain C#. `EffectBook` reads the lists, `EffectShow` knows what runs, `EffectMoves` where each piece is at each moment, `EffectShapes` and `EffectAtlas` paint the shapes, `EffectQuads` works out the corners.
- `EffectPainter`: two meshes, under and over the figures, one material, one texture of 2048 x 768 with two channels (how much, how hot): 3 MB. `Effects.shader` adds light, and for the dark and for stone it takes some away first.
- `Impact` owns the moment: `ImpactShow` calls `Hit` with the light that `Fight.Flashes` gave, and `Draw`.

**Why no particle system.** The ticket allows Unity's particles, flipbooks and shaders. Meshes of our own are cheaper and can be tested: all
that burns is at most two draw calls, nothing is made while a fight runs, `dotnet` tests see the very corners the phone gets, and the guard can take a
light back in the same picture. `EffectsTests.ItStaysCheapAndMakesNoGarbage` has the budget: at most 96 + 320 pieces, and how often they fill the field.

**Light and the guard.** With a light from the guard an impact is there at once, white in its middle. Without one it grows for four ticks, weaker and with no
white. What lies over the whole field never moves: each piece only goes, so it is one flash and not several.

**Real pictures later.** Paint the atlas anew with the same cells (`EffectAtlas.PlaceOf`), as a file or in `EffectAtlas.Paint`. Nothing else changes.
Record of the stand-ins: `client/Assets/Art/Effects/asset.json`.

**To look at them.** `ScreenshotTests` in `Impact/Tests` writes pictures into `client/Build/effects` (not in git), without Unity.
