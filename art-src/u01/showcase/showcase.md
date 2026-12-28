# Kaeda (u01): the three showcase paintings

The picture that comes before an ability (R88). Three steps, three paintings; the same picture twice is a fault. All three are made from `key_2b`, the picture the person picked, with the words in `make.py`.

| | Arts | True Arts | Super Arts |
|---|---|---|---|
| Says | This is me | Now I do something | This is my final form |
| She | Stands calm, chest up, sword at rest | Tears the sword through the picture | Has become fire |
| Camera | At eye level, straight | Tilted, close | From far below, wide angle |
| Light | Even and warm, no effects | Orange from the cracks of the blade, wind | White gold out of herself, all else nearly black |
| Sword | Clay shell whole, thin cracks | Shell bursting | No shell: blade of pure fire |
| Fills | A band over the fight | The whole picture | More than the picture: wings and blade leave it |

## Three ideas for the Super Arts

1. **The fall on the city.** Seen from the street. She comes down out of a sky that breaks like black glass, one open hand and one boot nearest to us, the burning blade behind her in both the height and the light of a tower. Her coat has become two wings of embers from edge to edge. Eleven burning towers lean in toward her.
2. **The point of the sword.** She thrusts straight at us. The tip is as large as her body, her face behind it, everything runs to one point.
3. **The still sun.** She floats upright and calm, blade down, a white sun behind her, the eleven towers in a half circle. Quiet, like a figure on an altar.

**Taken: 1.** It has the largest shape at the size of a phone (wings, blade, one figure between them), it shows all that has changed at once, and the camera is the opposite of the calm first picture. In 2 the blade hides coat, hair and towers, so the change is hardly seen. 3 is beautiful but still, and so too close to the Arts picture.

The eleven towers are the eleven cities she opened (`docs/CAMPAIGN.md`).

## What was painted

Fourteen pictures. The person wants her slim, feminine and light on her feet; from the third round on the words say so.

| Picture | Model | Verdict |
|---|---|---|
| `showcase_arts` | nano-banana-3 | Good, but another hand than the two below |
| **`showcase_arts_2`** | gpt-image-2.6 sunburst | **Taken.** Calm, asymmetric, sure of herself. `showcase_arts_cut` is the same without background |
| `showcase_true` | nano-banana-3 | She holds the sword, she does not swing it. Brown on brown |
| `showcase_true_2` | nano-banana-3 | A real swing, but small face and an empty ground |
| **`showcase_true_3`** | sunburst | **Taken.** Rising slash, shell cracking, hair and coat torn by wind |
| `showcase_super` | nano-banana-3 | Idea 1. Too small, bird wings, broken sky as blotches |
| `showcase_super_2` | nano-banana-3 | Idea 1. Larger, still bird wings and harmless houses |
| `showcase_super_3` | sunburst | Idea 1. Huge composition; a hand with four fingers, face from below, plate on the wrong shoulder, 9 towers |
| `showcase_super_4` | nano-banana-3 | Idea 2. Stiff, ordinary legs |
| `showcase_super_5` | nano-banana-3 | Idea 3. Dignified, but still, as feared |
| `showcase_super_6` | sunburst | Idea 2. Very strong, the reserve. Its blade is a white beam over a quarter of the picture |
| **`showcase_super_7`** | sunburst | **Before the person.** Idea 1, number 3 with its faults mended: five fingers, her face, eleven towers. Blade runs out of the picture, fire crowds the face, heels |
| `showcase_super_8` | sunburst | Number 7 mended: whole blade, freckles, flat boots. Fire far too calm, blade like a lamp |
| **`showcase_super_9`** | sunburst | **Before the person, my advice.** Whole blade as one clean shape, dark sky between the flames, freckles and grin of the other two, flat boots, easy hand |


## Layers for the app

`layers.py` takes a painting apart, without a model. Every layer is as large as the painting; laid on each other from the back they give it again.

| Painting | Layers, from the back |
|---|---|
| Arts | `showcase_arts_cut`: the figure alone, the app draws a band of light behind it |
| True Arts | `showcase_true_layer_back`, `_fire`, `_figure`, `_blade` (with the stones that fly in front) |
| Super Arts, `showcase_super_9` | `showcase_super_layer_back`, `_figure` (with blade, wings and fire), `_hand` |

- Tried with a shift of 14 pixels to the left and 7 down from layer to layer. The figure may move about 30 of 2048 pixels against the background; blade or hand only about 10 against the figure, for what they hide is only a soft guess.
- Coat, wings and flames end at the border of the painting. Draw the layers about 5% larger than the screen, or the cut shows.
- Laid together, 1.0% (True Arts) and 2.3% (Super Arts) of the pixels differ by more than 12 of 255, all of it glow around fire.
- `showcase_super_7` has no layers. If the person prefers it, its outlines have to be drawn too.

## In the app

`app.py` makes the picture and the line that the app reads (`client/Assets/Game/Impact/README.md`, "Paintings"); it refuses the pictures that the person has refused. `app/` has films and stills made by the logic of the app, without Unity (T-162). In `true_stand_in.mp4` and `super_stand_in.mp4` her Arts picture only stands in for the ones that are painted later: they show the movement, not the picture. Players see today's cut-in there.

## For the other nine

- The model `openai/gpt-image-2.6/sunburst/edit` holds light, line and foreshortening best. It takes square references only: `key_2b_square` is the key art with a wider border.
- Give each step its own **light** (day, dusk, own light in the dark) and its own **direction of the blade**. The steps are told apart by that before anybody looks at details.
- Say in the second step what must not happen yet ("real hair, real cloth, nothing of her burns"). Otherwise it eats up the third.
- Wings, fire and towers are nothing without the face: large, from the front, surely hers.
- Count fingers. Mend by naming each fault in a numbered list, with the finished picture as picture 1.
- `sheet.py` lays the three side by side, at 1200 and at 430 pixels, with the band of light the app will draw behind the Arts figure.
- White: 5.5% of `showcase_super_7` is nearly white, 3.0% of `showcase_super_9`, 1.7% of the True Arts picture (R87 wants no blinding).

## Ideas for the other nine

Words only; nothing is painted before the person has said yes to Kaeda. The kits are in `docs/tickets/first-ten.md`. In each step: what she or he does, light and camera, and the line that must not be crossed yet.

### u02 Maren Sol, water, gives the team its Arts
- **Arts.** She stands barefoot on still water and lifts her staff to eye level, the lamp lights her face. / Even blue morning light, eye level. / Cape hangs, water is flat.
- **True Arts.** She draws the staff in a wide arc and a ring of water rises around her, hundreds of small lights in it. / Cold light from below out of the ring, camera tilted, cape blown upward. / The water is a ring, not yet a sea; she is dry.
- **Super Arts.** She hangs in the middle of a standing wave as high as a tower, hood gone, hair and cape one with the water, the lamp a small moon in her two hands. / Light only from the lamp, black deep sea around, camera from below. / Now it is allowed: her outline is water, only her face and hands are flesh. She smiles sadly, for she knows the price.

### u03 Veska Morrow, dark, pays with her blood
- **Arts.** She leans on the great sword and looks down at us, one glove off. / Grey evening, eye level. / One thin red line runs down the edge, no more.
- **True Arts.** She lays the bare arm along the edge and rips the sword sideways through the picture, a crescent of thin dark red threads behind it. / Red light from the blade on half her face, camera close and tilted. / Her coat is still cloth, her eyes are her own.
- **Super Arts.** She kneels no longer: she rises, the red threads hold her like the strings of a harp from edge to edge, the sword over her shoulder longer than she is and black with one red line. / Black and one red, a pale moon exactly behind her head, camera from the ground. / Coat and hair run out into threads. Never flames, never an open wound.

### u04 Rusk Aldergrave, earth, breaks what stands
- **Arts.** He knocks his two stone fists together in front of his chest and grins. / Warm noon sun, eye level. / Cracks of the gauntlets dark, fists no larger than his arms can carry.
- **True Arts.** He drives one fist into the ground, slabs rise around him. / Ochre dust, light from the cracks in the stone, camera low and near the fist. / Slabs up to his knee, mane still hair.
- **Super Arts.** He breaks through a wall as high as a house and comes straight at us, one fist forward, half the wall in the air. / Sun behind him through the hole, mane as a crown of gold, all else dark rock. / Camera from below, wide angle. The fist is near because of the lens, not because it grew.

### u05 Oriel Dawnmere, light, heals
- **Arts.** She holds the staff in both arms like something dear and looks up, friendly. / Soft morning through a window, eye level. / No wings, no halo.
- **True Arts.** She steps forward and spreads one hand, feathers of light run from it over the ground toward us. / Light from her hand, the shadow falls behind her, camera slightly from above. / Only feathers in the wind, she herself stands on the ground.
- **Super Arts.** She floats over a dark field and two wings of thin dawn light close around everyone below, small figures looking up. / The first sunrise behind her, night blue at the edges, camera from far below. / The wings are light through which one sees the sky, pale gold and never a white sheet (R87). Her face is tired and firm.

### u07 Dorrin Holt, earth, holds the gate
- **Arts.** He sets down the shield and looks over its rim. / Cloudy northern day, eye level. / Shield in front of him, no light on it.
- **True Arts.** He has let the shield stand and throws his bare fist, the whole weight of his body behind it. / Side light, snow bursts off his beard and fur, camera tilted at the height of the fist. / Only strength: no stone, no magic.
- **Super Arts.** He plants the shield and it becomes a gate of green stone from edge to edge, he the pillar in its middle, a storm of arrows and fire breaking on it. / Storm red outside, calm green light in front of the gate where we stand. / We see him from behind the gate, over his shoulder: the only one of the ten who has his back to danger for us, face turned to us.

### u08 Pell Quickwick, fire, puts seals on you
- **Arts.** He leans on nothing, spins the ball of the morning star on its chain and winks. / Lantern light in an alley, eye level. / Tattoos dark, ball cold.
- **True Arts.** The ball flies at us, the chain draws one burning stroke in the air. / Orange from the stroke, camera close, he small behind the ball with one hand open. / One seal, not more.
- **Super Arts.** Every seal at once: he stands upside down in the air, arms wide, a wheel of burning strokes around him, the chain runs through all of them. / Light from the seals, black smoke, camera turned with him. / Ember lines run from his tattoos into the seals. The grin stays.

### u10 Garrick Tolm, water, makes wounds
- **Arts.** He rests the harpoon on his shoulder, salt wind in the torn fur. / Grey sea light, eye level. / Harpoon clean, sea behind him calm.
- **True Arts.** He throws himself forward with the harpoon in both hands, a cut of spray behind the point. / Cold light from the left, camera along the shaft, drops on the glass. / Water is spray only, no beast.
- **Super Arts.** The whale strike: he stands on the brow of a whale of dark water that breaks out of the sea, harpoon raised to throw down at us. / Lightning far behind, the whale lit from inside in deep teal, camera from the water. / One eye of the whale beside him, as calm as his own.

### u14 Halden Rook, light, commands the moment
- **Arts.** He lifts one hand: wait. The ring behind him stands still. / High clear day, eye level. / Ring of plain metal, its pointer at rest.
- **True Arts.** He strikes down the hand, the ring turns, its shadow sweeps over us like a hand of a clock. / Hard sunlight with one sharp shadow, camera tilted along the spear. / Ring as large as before, only quick.
- **Super Arts.** The hour is now: the ring has become the sky, twelve beams run to him, everything around him stands still in the air, drops, dust, birds. / Night blue with silver gold beams from behind, camera from below, very straight and even. / He alone moves: spear pointing at us, hair and coat in wind.

### u15 Sable Wick, dark, winter of the witch
- **Arts.** She sits on the shaft of her scythe, hat low, lantern on one finger. / Dusk in a bare wood, eye level. / Small magenta flame in the lantern only.
- **True Arts.** She swings the scythe half around herself and the flame runs along its edge. / Magenta from the blade, dark violet around it, camera close and tilted. / One stroke of fire, dress and hat of cloth.
- **Super Arts.** Winter of the witch: she stands above a frozen wood, the scythe a new moon behind her, magenta fire locked in clear ice in every tree. / Cold white violet from the ice, her face lit by the lantern, camera from the ground. / Her hat throws a shadow over the whole sky. She looks at us, amused: burn me again. Dress closed as on `key_u15c`.
