# The look of our figures

The person picked it on 2026-12-27 (rulings R70, R71): **key art `key_2b` of u01 for the look, and finish B, 104 pixels high, for every figure in the game** ("the source of truth for our entire app"). This page says how both were made, so that the next figure comes out the same.

The measure: `units/u01/still/key_2b/level-0-1/generated.png`, `units/u01/still/pixels/pixels.png` for normal bodies and `units/u07/still/pixels/pixels.png` for big ones ("Tank is perfect"). Lay every new unit beside them before it is shown.

## 1. Key art

| Part | How it is |
|---|---|
| Line | Clean, dark, flowing, thin inside and a little thicker outside |
| Shading | Cel shading with sharp edges, a few soft gradients on hair, metal and large cloth |
| Face | Anime: large bright eyes with highlights, small nose, sharp chin, a clear feeling (daring, proud, sly, gentle) |
| Body | Seven to eight heads tall, an adult. Men look masculine, women feminine. **The body tells the role at first sight**: the tank is huge, the witch slender, the hunter wiry |
| Weapon | **Oversized.** At least as long as the body, or its head or blade wider than the chest. Nothing small in one hand. The tank has a shield as high as his chin and a fist |
| Clothes | One strong main color and one second color. Large calm shapes, long cloth that streams. Gold and fine ornament only at the face, collar, belt and weapon |
| Light | Warm from above and in front, deep cool shadow, a bright rim light in the color of the element, a few sparks |
| Pose | In motion or full of force, seen slightly from below, whole body and weapon in the picture |
| Background | Plain pale grey, no place |
| Among the ten | As black shapes no two may look alike |

**The words that did it** stand in `u01/jobs/make.py`: `HERO` (2b), `TEN` (the later ones). What mattered:

- "polished anime illustration", "sharp cel shading", "one strong main color", "rim light". Words such as "worn", "scratched", "used every day" gave a grounded western comic, and the person refused all eight.
- Say what every hand does and "exactly two arms and two hands". One picture came with three hands.
- "tailored, thick cloth", not "fitted", which clings.
- No game, artist or character is ever named, and no picture of others is sent (law 7, R28).
- No bells (R74) and no signs of a story yet.

Model: Flux 3.1 text to image, 2K, 3:4, 0.06 dollars. A change to a finished picture: Nano Banana edit, 2K, about 0.08. "Draw exactly the same picture again with one change" keeps everything else.

## 2. The battle figure (finish B)

| Measure | Value |
|---|---|
| Rows from the soles to the top of the hair, standing, weapon not counted | Ruling R77: normal hero **104**, big men (u10, u14) about 110, breaker u04 about 125 (drawn: 136, with a mane that stands up), tank u07 about **146** with his shield as high as his shoulders or higher. The number of each unit is in `units/<unit>/figure.json`, and the reader checks it. Where a staff, ring or hat rises above the head, `crown` there marks the top of the hair in the still, by eye |
| Pixel size | One for all. **A figure is never scaled to another height, it is drawn again** |
| Canvas | 256 x 256, feet on 128,232. The tank has 320 x 320, feet on 160,296, in every pose. In `figure.json` as `frame` and `feet` |
| Head | 38 of 104 rows: two and three quarter heads tall. A big body does not get a bigger head in step: the tank has 42 of 146, so he is three and a half heads tall and looks huge |
| Colors | At most 48, chosen by our reader from the picture |
| Outline | Dark, one pixel, in a dark tone of the part it surrounds. About three quarters of it are darker than L 45 |
| Shading | Three steps for a material, light from above and slightly in front. Folds and ornament become a few clear shapes. An eye is about four pixels wide |
| Direction | Faces left, seen a little from the front, weapon on the shoulder or ready |
| Never in it | Glow, fire, slashes, loose pieces, a shadow on the ground. The app adds them |
| On the screen | Only whole pixels: 2 screen pixels for each at 1080 wide |

**How it is made**

1. First try: key art as the only reference, words of `BATTLE` in `make.py`. The model draws a good figure, but too tall and with too many rows (u01: 209, then 157). Words alone do not set the size.
2. **A size guide of our own** (`u01/guide/`): that first try, shrunk by script to 104 rows with a head of 38, or a later try with its weapon painted larger. On the canvas of 256 x 256, enlarged exactly eight times, on one flat color that the figure does not wear.
3. Next try: key art as picture 1, guide as picture 2, "in exactly the size, proportions and place of picture 2, every pixel redrawn clean". That gave exactly 104 rows.
4. `tools/art/post/run.sh grid <picture> --out .../still/pixels/pixels.png`. It reads the grid, picks the colors and warns when the figure leaves the family: rows, dark outline, number of colors. It cannot see beauty: look at 100% and 400%, and as a black shape.

**Shorter for the next ones:** steps 1 and 2 fall away when the guide is drawn as plain blocks of color by a script (`u01/guide/tank_guide.py`): body, head, weapon and fist in the right size and place. Send three pictures: key art, blocks, and u01's battle still "only for the finish". The tank came out right at the first try, for 0.096 dollars.

Cost for u01: four tries, 0.31 dollars.

**The other eight**, 2026-12-27: blocks by `u01/guide/heroes_guide.py`, words `FIGURE` in `make.py`, 11 pictures for 0.90 dollars. All eight had the right size at the first try. Three needed one small edit of the finished picture (`MENDS`). What was learned:

- The model copies the blocks faithfully, also their faults: a crystal drawn floating stays floating, a round fist becomes a ball, a blade drawn as a beam becomes a beam. Draw the blocks as they shall be.
- "Exactly the same picture again, only this is different" with the finished figure as picture 1 changes just that, for about 0.08 dollars.
- Runes come out as real letters (some looked like old Germanic ones). Our seal has three upright strokes, the middle one longer, on every disc.
- Black cloth is asked for as dark cool grey, the witch in middle violet grey with light violet edges: so both can be read on dark stone.
- `units/line_up.py <out.png>` puts all ten side by side at two screen pixels each, on dark and on light ground.

**Second round after the blind judge**, five pictures for 0.42 dollars (`SECOND` in `make.py`, plans with a `b` or `c`):

- **A grown woman reads as one** with a head of 33 rows instead of 38, a neck that is seen, a waist, narrow eyes three pixels high, and "a woman of thirty four, never a girl". With 38 rows and large round eyes she looked like a child. No woman of ours shows bare thighs or an open neckline in the battle still.
- The third reference carries the build: with the sturdy mage or the hunter in place of the first Kaeda, legs, boots and hands became as strong as theirs. Not for Kaeda herself: her sturdier version was refused, she stays slim (R86).
- A plan is not always met: Pell came out 8 rows too tall and was right with a plan 8 rows lower.
- **A weapon the person refuses:** first the painting is edited ("the same person, only this is different"), then the figure is drawn from the new painting, with the old figure as the third picture so that he stays the same man. Third round: 7 pictures, 0.63 dollars.
- Blocks stay blocks: gauntlets planned as boxes came out as drums. One edit with the painting beside it made real fists of them.
- **Hands belong to arms.** A fist, armored or not, is at most 60% of the head (hair to chin) and at most 1.3 times as wide as the forearm. The first gauntlets of u04 broke this and the person saw it at once.
- A size is not changed by words. Doctor the picture by script (`u01/guide/smaller_fists.py`, `smaller_fist_painting.py`), then let the model finish it.
- Dark figures get a lighter pixel just inside the outline (`units/touch_up.py`, u03).


## 3. Poses

Every pose is an edit of the finished still, never of another pose. What was learned stands in `u01/trial.md`. The most important: say how the body bends and that "she is as large as in picture 1". Numbers such as "22 pixels lower" make the model shrink her.

Fixed checks for every row of poses, taken over from the blind judge of the trial:

1. The weapon is one and the same object in every pose: same length, same parts, nothing torn or added.
2. Shoes keep their side: the foot seen from the side and the one seen from the front do not swap between two poses.
3. Both hands can be read: which hand holds what, forearms not crossed in front of the head.
4. Hair and cloth keep their length and swing against the movement, never by magic to the front.
5. Between the weapon raised and the weapon on the ground there is one pose more, or a smear of the blade. Two poses alone look like a jump.

These hold whatever way the movement is made. **The movement of the trial (few held poses) was refused by the person on 2026-12-27.** A new way is being worked out, so do not order poses by this section alone.

## 4. The first ten: who comes near

Looked at on 2026-12-27 by the agent that made them, for law 7. A web search for each found no character with the same marks, and that proves nothing for sure. Names of others are kept outside this project. The blind judge still has to look at each.

| Unit | Picture | Nearest known | What sets ours apart, and what to watch |
|---|---|---|---|
| u01 | `key_2b` | A tall heroine with long red hair, fire and a great sword | See `u01/brief.md` |
| u02 | `key_u02` | Hooded mages with violet hair | Driftwood staff with a great water lantern, no dagger, face free. Keep the light blue white |
| u03 | `key_u03` | A dark swordsman with a huge black slab of a sword; dark swordswomen of many games | A woman, red threads from her own arm into the blade, no cape, both arms her own |
| u04 | `key_u04d` | Lion warriors with a mane | A man's face with ears and tail, bronze, no weapon: strong bare arms and two fists in cracked stone and bronze with lava cracks (R86) |
| u05 | `key_u05b` | A blond priestess in white and blue with a ringed staff | Winged crystal in place of a ringed staff, braid, large mantle. In the battle still: Crystal in a gold setting between the wings |
| u07 | `key_b4b` | A strong shield man with a moustache, the wish of the person as a type | Long hair and full beard, earth and green, a rock wall as shield. Never bald, no moustache alone, no tattoos, no ice, no door, no ram |
| u08 | `key_u08c` | At least one known heroine with a spiked ball on a chain; a lone spiral is the sign of a clan | A sly dark haired man in a red coat, handle and chain run through both hands, three burning strokes on the ball, tattoos in the same color, no spiral (R86) |
| u10 | `key_u10` | A wild fighter with teal hair and a wide grin | Fur, scars, harpoon glaive. One blade only, the small hook at the other end goes. In the battle still: Done: a plain cap |
| u14 | `key_u14` | Officers in white with long pale hair; time mages with a clock ring | A sundial without hands of a clock or numbers. The spear longer than he is |
| u15 | `key_u15c` | Witches with hat and scythe are a common type | Lantern grown into the scythe, magenta fire. A grown woman in a closed dress, a socket joins blade and pole |

u01 and u03 both carry a broad great sword. They differ by the pale clay shell against the bare black blade, white against black, and must stay that far apart.

## 5. Portraits

`face` in `units/<unit>/figure.json` is the centre and the height of the head in `key_art`, in its own pixels: from the top of the hair (or hood) to the chin. A hat is not counted. Menus cut portraits by it.
