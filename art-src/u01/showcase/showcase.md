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

Twelve pictures. The person wants her slim, feminine and light on her feet; from the third round on the words say so.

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
| **`showcase_super_7`** | sunburst | **Taken.** Idea 1, number 3 with its faults mended: five fingers, her face, eleven towers |

## For the other nine

- The model `openai/gpt-image-2.6/sunburst/edit` holds light, line and foreshortening best. It takes square references only: `key_2b_square` is the key art with a wider border.
- Give each step its own **light** (day, dusk, own light in the dark) and its own **direction of the blade**. The steps are told apart by that before anybody looks at details.
- Say in the second step what must not happen yet ("real hair, real cloth, nothing of her burns"). Otherwise it eats up the third.
- Wings, fire and towers are nothing without the face: large, from the front, surely hers.
- Count fingers. Mend by naming each fault in a numbered list, with the finished picture as picture 1.
- `sheet.py` lays the three side by side, at 1200 and at 430 pixels, with the band of light the app will draw behind the Arts figure.
- White: 5.5% of the Super Arts picture is nearly white, 1.7% of the True Arts picture (R87 wants no blinding).
