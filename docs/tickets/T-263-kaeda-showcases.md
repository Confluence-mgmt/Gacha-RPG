## T-263 Kaeda has three paintings of her own

**User:** Before her True Arts and her Super Arts the player sees Kaeda herself, each time another picture, and sees without reading which one is the strongest

**Lane:** serial

**Read:** `docs/ART_NORTH_STAR.md`, rulings R88, R89, R91, R95, R112, R115, R116, R120, R121, `art-src/u01/showcase/showcase.md`, `docs/tickets/T-171-the-mannequin.md` (the poses)

**Borrows:** Her grey poses from T-171, the picture tool of T-170, the clean cut-out of T-265, the cut-in of T-217

**Owns:** `tools/art/jobs/artjobs/showcases.py`, the part "showcases" of `tools/art/jobs/north_star.json`, `art-src/units/u01/brief/`, `art-src/units/u01/still/pose_true/`, `pose_super/`, `showcase_true_4/`, `showcase_super_10/`, `art-src/u01/showcase/`, `client/Assets/Art/Units/u01/Resources/Showcase/`

**Stays out of:** `client/Assets/Game/Impact/` (T-264), `docs/RULINGS.md`

**Blocked by:** T-171, T-217, T-265

**Done when:**
1. The picture tool buys these two pictures of Kaeda and nothing beside them, with the reviewed words only, for 2 dollars at most; reviewed and on main before the first purchase -> `test_exactly_this_is_open`, `test_nothing_beside_them`, `test_other_words_of_the_same_hero`, `test_two_dollars_for_both`
2. True Arts: like a knight, both hands on the grip, sword pointing down, close cut. Super Arts: sword drawn back over her head. Both by R95, the same woman as `showcase_arts_2`
3. Both are cut out without leftover ground and lie where the app looks for them, each with its aura; what R120 asks has a test
4. The three side by side, and each in a picture of a fight at 1080 x 2400
5. Somebody who did not make the painting looks enlarged at both eyes, each hand and each joint, and at True Arts small: if the sword is not seen at once, it is refused. A fresh judge finds the anatomy right, the same person three times, and Super Arts the strongest. A judge's "fine" releases nothing (R121)
6. The person has seen them and was asked about eyes and hands one by one. They go into the game before that word, and the person can refuse them afterwards (R121)

**Must-hold:** 2

**Notes:** Bought from one place only, and the ledger is pushed after each purchase. Two pull requests: first the opening of the tool, then the pictures. The words are made from the briefs; `art-src/u01/showcase/job.py` shows them. No Blender here, so the poses are cut from `tools/art/mannequin/pictures/kaeda.png`, the picture of the poses the person chose.

**What was bought (1 January 2027):** four tries with Sunburst, 1.3822 dollars held of 2. All tries of Super Arts are used.

| Picture | Verdict |
|---|---|
| `showcase_true_4/level-0-1` | Stands. One blind judge, enlarged: nothing serious in eyes, hands, joints. Small: the first judge saw the sword after hair and coat, two fresh ones on the red field both named it in the first second. Blade and coat are close in colour |
| `showcase_super_10/level-0-1` | Refused: the rear arm has its elbow right at the cuff, its forearm is far too short |
| `showcase_super_10/level-0-2` | Refused for the same fault, and for a patch like a bare navel under the buckle. So back to brief and pose: the third try is not spent on the same words |
| `showcase_super_10/level-0-3` | Stands. New pose and words. Two blind judges: nothing serious; eyes, fingers, thumb, sword and legs sound. Small: the rear forearm still reads a little short, the guard touches the hair at the brow, the waist is narrower and the cuffs are slimmer than in the other two |

**Cause:** in the grey pose the rear forearm is seen at .73 of the upper arm, and the painted cuff hides most of it.

**True Arts in the app:** `art-src/u01/showcase/bought.py true` does all of it, without a model:
- cuts her off the blue and ends the coat, which flew out of the painting, in a drawn hem
- lays our own light over the blade as a layer of its own: an even glow through the shell, bright edges, shade beside it
- sets her smaller with clear room below, for since T-264 the name lies on a closed bar that hid the blade
- writes the lines in `showcase.json` and the record

`test_bought_showcases.py` holds R120, each with its planted fault: no blue anywhere in her, nothing missing and nothing left over against the bought file, no light that begins, ends or is cut off hard, none in steps. The one hard line that is there, where the painting ends below, lies behind the bar of the name. Checked on the code of T-264.

| First glance at the game picture, two fresh judges each | The sword in the first second |
|---|---|
| Framed as the others are | Neither |
| Smaller, the whole blade over the bar | Neither: pale blade beside a pale coat |
| The blade glows (this one) | Both |

Still said by judges: the even glow round her looks a little like a sticker (that is the aura of all heroes, in Impact); guard, pommel and the two gold bands of the sword differ from the Arts picture; the name "Out of the Shell" is not explained by the picture. One of the ten judges of this painting was loosely reminded of a character of another game, the others named none.

Joined with T-264 on main: the tests say that two steps have a painting, and `KaedaEndsBehindTheBar` holds that her lower edge is never seen.

Pictures: `docs/pictures/T-263/`. The glass of the fight is drawn, 1080 x 1483 of a tall phone; the panel below it is not.

**Super Arts in the app:** `bought.py super`. The glow round her flames was painted over blue and stayed behind as mauve smoke; it is taken out as light (`shining`), and the test plants that fault too. The whole sword is on the glass from pommel to tip on every screen, and her lower edge lies behind the bar.

| The three in the fight, one fresh judge, in mixed order | |
|---|---|
| Same person | Yes, at once |
| From calm to strong | Arts, True Arts, Super Arts; 95% sure of the strongest |
| Super Arts on a small phone, another judge | The burning sword in the first second |

Also said: the name "White Blade" beside an orange fire, few flecks below the bar, the aura a little like a sticker. These are names and effects of Impact, for all heroes.

**After the review of the cut (2 January 2027), nothing paid:**
- The step that turns glow into light took gold on her clothes for fire. So dark cloth in a hole of the coat became a pale brown spot, the field shone through her belt beside the buckle, and pale cloth at sleeve, waist and hip had orange stains. Now it works only where she burns (`burns`, marked by hand), and never on what is darker than any glow. New measure `faded`: 1690 pixels before, 0 now, at most 60 (True Arts has 35, in slim gaps between locks), with its planted faults. `mauve` rose from 524 to 797 of 800, because the real shade on her coat is back; there is no smoke in it.
- `KaedasWholeSwordIsOnTheGlass`: pommel, guard and point, on three screens, in every moment she stands there. Of the sword that points down, half of the painted blade is asked for.
- R121 is closed in the tool: every further try is refused.

Pictures: `super-cloth-before-and-after.jpg`, `fight-three-steps.jpg`, `super-in-the-fight-tall.jpg`, `super-moments-and-screens.jpg`, `super-cut-light-and-dark.jpg`.
