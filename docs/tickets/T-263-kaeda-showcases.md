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

**What was bought (1 January 2027):** three tries with Sunburst, 1.0340 dollars held of 2.

| Picture | Verdict |
|---|---|
| `showcase_true_4/level-0-1` | Stands. One blind judge, enlarged: nothing serious in eyes, hands, joints. Small: the first judge saw the sword after hair and coat, two fresh ones on the red field both named it in the first second. Blade and coat are close in colour |
| `showcase_super_10/level-0-1` | Refused: the rear arm has its elbow right at the cuff, its forearm is far too short |
| `showcase_super_10/level-0-2` | Refused for the same fault, and for a patch like a bare navel under the buckle. So back to brief and pose: the third try is not spent on the same words |

**Cause:** in the grey pose the rear forearm is seen at .73 of the upper arm, and the painted cuff hides most of it.

**True Arts in the app (ready but for the joining):** `art-src/u01/showcase/bought.py true` cuts her off the blue, lays our own light along the blade as a layer of its own (the painted picture is not changed), makes the aura, and writes the lines and the record. `test_bought_showcases.py` holds R120: no blue on the outline, no light with an edge or steps. She stands at `near` 1.25, for since T-264 the name lies on a closed bar and would hide the blade.
Left for after PR 385: `git apply art-src/u01/showcase/next/impact-tests.patch` (four lines of tests that count which steps have a painting) and the two sentences about Kaeda in `Impact/README.md`. Until then these tests are red on this branch, and no others.

**Super Arts, the last try, as a proposal:** `art-src/u01/showcase/next/u01_super.json` is the pose with one number changed, `hands.R.elbow` 40 instead of 74: the rear forearm is then seen at .88 and every check holds. `next/super_arts.json` is the brief with words for both elbows, narrow cuffs and a closed vest. To do: draw the pose (needs Blender, which waits for the founder's word), crop it into `pose_super`, put the brief in its place, pin both fingerprints in `north_star.json`, review, buy.
