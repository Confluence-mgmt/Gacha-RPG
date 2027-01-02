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

**Several at once** (T-258): the newest has all of its size and light, the one before 60%, then 30% and 10%, the fifth none (`EffectShow.ByAge`). All blows of one moment share. The heaviest blow of an Arts also has a shape as large as half
the glass beside and behind the struck one (`EffectLayer.Great`), and if the guard has no room for it, it comes without light. A hero with a film of his own brings his own instead.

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
- **As strong as the film** (ruling R103): `Film7Tests.AsStrongAsTheFilm` measures her fire at a giant with the size, the place and the outline of the giant in film 7 (ruling R105). The outline is a grid of numbers, `Tests/Logic/film7_giant.json`, made from the score by `tools/motion/run.sh check.py --giant`. Every blow has at least .9 of what the film covers and of its light, a whole ability .85; the exceptions are below.
- **He can be made out.** Of a giant at most .3 may lie behind the fire (`PaintedShow.Shield`, `LeaveHim`: a hair less). `PaintedShow.Giant` is his outline (`FoeOutline`); without one he is an egg in his box. The bosses of today are stand-ins half as high as the giant of the film, so the same fire is thinner before them. That is right, and no reason to measure her strength there. What stays from the picture before gets thinner too when he is pushed under it.
- **Where the film flashes too often the app does not follow it** (ruling R107). Film 7 breaks the flash rule R85: a fourth flash within a second comes to 80 to 113 of its 324 places in `Arts`, `TrueArts` and `SuperArts`, and 26 may have one. The rule stays, and the surplus is taken out of the whole fire at once, never place by place.
  - **One longer glow instead of two flashes.** The fires of a row of blows stay bright until the last one of the row has come and go out together (`PaintedShow.StaysFor`). New cuts come under those that burn already, a great blow over them. A comet fades. What glows round her stays where she stood while she breathes. With three or more who paint at once there is no room for that: then no fire is held, and all of it is paler.
  - **One answer for the whole fire.** `PaintedLimit` lays all that wants to be there on the 18 x 18 places of the last gate, together with what lies behind and before it, and asks its question with its numbers and its memory. If the fire is too much, all of it cools first: from pale over orange to red, and as closed as it was (`_glow`, `PaintedQuad.Glow`, `Effects.shader`). Only when that does not help does it get thin (`_share`), and only then the whole fire of the picture before stays. It comes back step by step. Only loose sparks and glints answer place by place.
  - **A cooler row before a great blow** (`PaintedShow.OfARow`). When a pause and a great blow follow a quick row of cuts, the whole row is at .71 of its light, the same from the first cut to the last (at .72 the great blow has .69 of the film's light instead of 1.05, at .70 the first cut is below .9): so the great blow of `Arts` has its turns. To cool only from the third cut on was one more turn and cost that blow a quarter of its light. Letting the old cuts of a row tear while new ones come, as in the film, was tried in six ways and cost the great blow half of its light each time.
  - **No squares.** Two pieces of one painted picture are equally strong where they meet, also where the giant is left visible, and no piece is left out: `PaintedTests.NoSquares`.
  - **Rings that wind round the giant** (`PaintedShow.PassesBehindHim`). Of the cuts of a row two pass before him and the next two behind him, on the sheet where the bursts lie, each from its first moment on. With all of them before him he stood in a mist of thin rings. To change over on the way was a turn of the light on him for each cut, and to fade them round him left blurred boxes, for a piece is as large as a place.
  - **What that costs:** some blows come closed but red and are as pale as in the film a tenth of a second later. In that tenth their light is .82 of the film's (second blow of the `Skill` and first one of `TrueArts`), and over the whole .67 (`Skill`), .80 (`TrueArts`) and .83 (`SuperArts`). What they cover is above .9 everywhere. The numbers stand in `Film7Tests.Late` and `LessOfTheWhole`, with what was measured without the rule. The `Skill` would come to .88 and .73 then: it also stands at the limit of the light over a half of the field.
  - The gate holds no picture back in a fight of hers against the giant: `LightLimitsTests.TheFilmPassesTheGateAsItIs`. The gate and the limits of `Impact` hold without this.
  - **It must see what the gate sees, to the last hair.** Each time the fire was thin or stood still, the two had seen different things: the after-images of a leap under the camera of the picture after, a long line that got thinner and not paler, fire that stays and wore away in each picture, a hair more light after a step of the camera (`EffectQuad.AHairLess`). Look for that first, and leave the shares alone.
  - **What the gate counts besides** (T-239): the planner and the gate look at the middle of each place, and a long line such as the cut of a blade can lie between the middles. So `LightPainter` also lays every light with its real share in each place, and the gate counts that a second time, only by the rule itself: no fourth flash on more than its area. The planner knows nothing of it and need not: a fight of hers reaches 22 of the 26 places at most. `FlickerTests` plants fire that somebody switches on and off, and an eye of its own judges it. Only the maps of the gate itself get the real shares (`LightMap.HasShares`), and what is too faint for a place is left out: a phone pays for this in every picture. `LightCountTests` holds the work, counted in looks and not in time. Whoever makes it cheaper with a coarser grid finds `FlickerTests` red.
  - **Places that turn whatever the fire does** count for the gate also when the fire stands still. So it need not stand still because of them. Five are left for what `Impact` lays there after the fire (`Others`), three at the very least (`Spare`).
  - **The rim of the struck gives way** (ruling R105): with painted fire it does not come anew with each blow but stands still for the whole ability, which takes no turn (`Impact`, `StruckShow.Strike`, isPainted).
  - **When the gate held back something behind the fire,** the fire is laid once more over what is really there and asks again (`ImpactShow.IsFireOverWhatIsThere`). When the camera had to wait, what the gate had let through stays where it was on the glass (`EffectShow.StayOnTheGlass`).
- **The body of a cut stays closed** (T-179), as in the film: `Film7Tests.ItsBodyIsClosed` measures how much of the fire of each hit lies in places where hardly anything shows through. A cut keeps its last closed drawing until its row is over and then tears from the tail (`ClosedCut`). Before a giant, where at most .3 of him may be hidden, a cut gets thin from its rim inwards and its heart stays (`PaintedShow.Leaves`, `PaintedPicture.DeepAt`).
- **It stands with a hit-stop** as she does, closed, and goes on when she does (`PaintedTests.TheFireStandsWithAHitStop`).
- **What is over goes out in half of its time** (`GoesOut`), before the dark behind it leaves: both together would turn in the same places.
- **What is thin gets holes, not mist.** The alpha of the painted atlases is no plain alpha: a quarter of its numbers is the soft edge, the rest says which pixel comes first, evenly everywhere, along the flames. `Effects.shader` and `shown` in `Tools~/painted.py` read it with the same numbers. Thin fire shines a little more than it hides (`EffectSheet.StillShines`): pale fire with only its share of light would be gray over a dark giant.
- **Calmer than the film:** the ring of fire round her changes its picture 1.5 times a second and not 15 times. With three or more who paint at once each has a third of the sparks and larger pieces, and with four still larger ones: since T-264 each burns at a place of his own, and nothing hides them.
- **Only one player's heroes are painted** (T-239): on each phone one's own, or if none of those has a sheet, those of the first friend who has (`PaintedShow.ChooseThePainter`). The friends have the small shapes. It stays so for the whole fight, for a fire that changes in the middle of a blow would be a flash of its own. While one's own ability burns, what a friend begins is at .7 of its size and has no light over the field (`PaintedShow.Outshines`).
- **What has not one pixel is not laid** (`IsNothing`): parts of a picture whose four numbers are 0 in `painted.json` are empty in the atlas too, and to fill the field with them costs as much as with fire.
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
light back in the same picture. `EffectsTests.ItStaysCheapAndMakesNoGarbage` has the budget: at most 96 + 320 pieces of shapes, and how often they fill the field. `PaintedTests.Budget` has it for four painted heroes and a boss, and `PaintedTests.BudgetOfARoom` for one, two and four friends at a normal pace, with the time of a picture. Only what lies in the field counts there.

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
