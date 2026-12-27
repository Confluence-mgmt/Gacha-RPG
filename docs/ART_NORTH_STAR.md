# North star: how we make every painted picture

For everyone who briefs, buys, judges or repairs a painted picture of a hero, enemy or boss: showcases, key art, banners, portraits. **No paid picture without this page.** It stands under the rulings R86, R88, R89, R95 and R96. Why it says what it says, with numbers and links: `docs/ART_EVIDENCE.md`. The tool: `tools/art/jobs/README.md`. Pixel figures and motion keep their own way (R75, `docs/MOTION.md`).

**Bought is again when T-170, T-171 and T-172 are on main and the person has said yes to a sum.** Until then: nothing.

## On one screen

1. **Brief.** One action, one feeling, one point both eyes look at, a job for each hand.
2. **Mannequin.** We pose the body ourselves, free, and check it by numbers. The model never invents a body.
3. **The person sees the mannequins of the hero's three pictures and says yes to a named sum.**
4. **Drafts** for cents, one at a time, each judged before the next.
5. **Final.** The model paints the hero on a flat colour. Field, speed lines, loose sparks, aura and name come from our code.
6. **Judging.** Fresh eyes say what they *see*, fixed rules decide. Nobody is asked "does it look right?". A "no" refuses the picture, a "fine" releases nothing.
7. **One repair, one spot, once,** pasted into the untouched original. A wrong limb is never repaired.
8. **The person** sees eyes, hands, forearms and knees enlarged and is asked about them one by one. Only their yes brings it into the game.

**The limit for one picture** (one hero, one step, however often the words change): 2 ideas, 8 drafts, 4 finals, 1 repair, **1 dollar**. Then stop and ask.

**What this can and cannot do.** It makes bad pictures rarer, and cheap when they come. It cannot promise that none ever reaches the person; each one that does goes into the judges' test for good. No case is known of flawless hero art made without any artist. If hands, eyes or lines still fail after this whole way, the next step is a few hours of a freelance illustrator, not more tries. That is money, so the person decides.

## The measure

- **Good:** `showcase_arts_2` of u01 (R96). Every painted hero is laid beside it: body, face, hands, line, finish.
- **Refused:** `showcase_super_3`, `_7`, `_8`, `_9`: legs lying over each other, a leg without a knee, eyes that miss each other, an old thick hand.
- **Good energy, still refused:** `showcase_true_3`: the swing is right, but the eyes have two colours. So much movement is allowed, and wanted.
- **The feel:** the reference recordings outside the repo (R30). Look, never copy, never upload.
- **A new rule is first tried on `showcase_arts_2`.** If that picture fails it, the rule is wrong.

All pictures are in `art-src/units/u01/still/`. The marks below: **[ours]** measured on our pictures, **[source]** published, **[start]** a starting value that we correct by what we measure, never to let a bad picture pass.

## Step 1. The brief

| Line | Holds |
|---|---|
| Hero, step | Who; Arts, True Arts or Super Arts; which ability it announces |
| Action, feeling | One verb, one word for the face |
| Gaze | One named point for both eyes: "at us", "beyond the left edge" |
| Hands | Each holds, grips or rests on something. An open hand that does nothing is not drawn |
| Legs | Showcase: cut at hip or middle of the thigh, never through a joint; the thighs may touch, they do not cross. Key art: whole legs, hip, knee and ankle of each can be pointed at |
| Camera | Level, a little below or above, tilted up to 15 degrees [start]. Nothing comes at the lens |
| Diagonal | One: weapon, hair or cloth |
| Light | One side. No glow and no coloured light on the eyes |
| **What is transformed** | Super Arts only: the named changes of hair, coat, weapon or skin. They take the place of the sheet |
| Told apart by | Pose, face, aura, colour of the field, against the other two (R88) |

Energy comes from the twist of shoulders against hips, the tilt, wind in hair and cloth, the weapon, the face. Never from the lens. **The three pictures of a hero are briefed together.** Sides are always named by the picture ("the hand at the left edge"), because "left hand" was misread [ours].

## Step 2. The hero's card

One page for each hero, `art-src/units/<unit>/card.md`, written from the one approved picture:

- exact colours of eyes, hair, skin; head count; age; build
- **every part that sits on one side only** (shoulder plate, scar, earring), with the side
- the grip and what "right" means for it: both fists on one shaft; or bow (one hand on the bow, one on the string); shield on the arm and a bare fist; chain; staff and a free hand with a job
- legs: seen, or covered (then: the cloth falls from two hips, and feet or hem fit them)
- hands: usual size, or a named exception (u04, R86)
- a creature: its own list of limbs, joints and eyes
- checks that do not fit this hero: "does not apply, because ..."

More views (head from three sides, two faces, costume from behind, weapon alone) are bought one by one under these same steps, only when a picture needs them. **No picture with a fault is ever a reference:** faults are often handed on [ours]. `key_2b` of u01 is out until its hilt and shoulder plate are right.

## Step 3. The mannequin

A posable body, posed by our script, rendered in grey (T-171). Once for each hero fitted to the card, then kept.

| Check, by numbers | Value |
|---|---|
| Forearm to upper arm | .72 to .84 [source] |
| Wrist of a hanging arm | Height of the crotch, 4% of the body more or less [source] |
| Knee, elbow, shoulder | Up to about 140, 150 and 170 degrees; usual ranges of women, no hard ends [source] |
| Wrist | Up to 30 degrees in a weapon grip, up to 80 when it rests on something [start] |
| Hand, wrist to fingertip | .65 to 1.0 of the face from chin to hairline [start]; the card may say otherwise |
| Weapon | One straight line, through the hands as the card says |
| Eyes | Both at the named point |
| Legs | As in the brief; followed one by one from hip to the edge |
| Black shape, 120 pixels high | Hero, action and weapon read at once |

**Then the person sees the three mannequins and the sum.** No yes, no purchase (R95).

## Step 4. Drafts and final

| | Draft | Final |
|---|---|---|
| Model | `blackforestlabs/flux-3.1/fast/edit-image`, 1K, about .015 dollars | `google/nano-banana-3/edit` at 2K or `openai/gpt-image-2.6/sunburst/edit`; the first trial decides, same brief, judged blind |
| How | One, judge, then the next | One, judge, then the next |
| Goes along | Mannequin, 1 to 3 pictures of the hero | The same. A draft only if it passed |
| Back to the brief | The same hard fault twice, or two useless ones | The same |

```
Picture 1 shows pose, framing and proportions only: copy them exactly. Pictures 2 and 3 show who this is:
same face, same body, <same clothes and weapon | clothes and weapon as in picture 3, but: the named changes>.
<Who, in one line>. <One action, one feeling>. Cut at the middle of the thighs.
The hand at the left of the picture <job>. The hand at the right of the picture <job>.
Both eyes look at <point>. <Colour>, the same in both.
<Hands as on the card, such as: young, slim, smooth, tapered fingers>.
Modern anime card illustration: clean ink line, two flat steps of shadow with hard edges, one light from <side>.
Flat <colour> background, nothing else.
```

Say what is wanted, briefly; no list of what must not be. No artist, no other game, none of the words in `sameness_words.json`. Fire or light that is part of weapon, hair or cloth is painted with them.

## Step 5. The judging

A judge never knows prompt, model, price or history, and never briefed or bought the picture. The first "no" ends it.

**The judges did not pass their exam** (T-172, held twice, numbers in `docs/ART_EVIDENCE.md`). So their "no" refuses a picture, for every kind of fault, gaze included, but **their "fine" never releases one**:

| Part | Who can say "fine" |
|---|---|
| Gaze | Only the person |
| Size of hands, length of forearms | The numbers of the mannequin (step 3) and the person |
| Fingers, eye colour, knee, part on the wrong side | The person, after the judges have sorted out |

**What ends in "look" or "unclear" always goes to the person,** whatever the part.

**1. Script.** Hue of the eyes, one against the other (over 15 degrees: no) and against the card (over 15: look, over 25: no) [start]. An iris under 12 pixels wide or high: always "look", the person decides [ours]. After a repair: anything changed outside the spot?

**2. The observer** fills this in, in pixels where possible, without an opinion. The right column decides:

| Seen | `arts_2` | The four refused | No, if |
|---|---|---|---|
| Lowest part of the body (showcase) | thigh | foot, all | below the thigh |
| Does one leg cross over the other? | no, they touch | yes, all | yes |
| Longest side of the largest hand against the face, chin to hairline | .92 | 2.3 to 3.4 | over 1.2, or over the card |
| Does a hand, foot or knee come at the viewer? | no | yes, all | yes |
| Camera: sole of a shoe or underside of the chin seen, horizon curved? | no | yes, all | yes |
| Open hands that hold and touch nothing | 0 | 1 each | over 0 |
| Whole legs: knee seen, or only guessed? | - | only guessed | guessed |

**3. The parts.** Another fresh observer gets eyes, each hand, each joint and the grip, enlarged, beside the same part of `arts_2`. It counts fingers, says where the thumb sits, names wrinkles and tendons, where the wrist bends, and for each eye alone where the iris points. The answers for the two eyes are compared afterwards.

**4. The hero.** Every difference to the card is listed. Allowed is only what the brief names as transformed.

**5. The orchestrator** opens the picture and every enlarged part. Not the report.

**6. The person.** Each eye, hand, forearm and knee is shown enlarged, one after the other, and asked about by itself: "Do both eyes look at the same point?", "Do both have the same colour, and the right one?", "Is this hand right, in size and fingers?", "Is this forearm as long as it should be?", "Is this knee there?" (each knee the picture shows), "Is this part on its side?" (each part the card puts on one side). What a judge or the script left at "look" or "unclear" is named and asked about too. Never one question for all. Then the whole picture. Only the person can say "fine" to gaze. For beauty, and for whether the eyes live, they are the only judge.

**What a "no" means:** a limb, a joint, crossing legs, another face or body: thrown away. One hand, one eye or one ornament, all else sound: may be repaired once. Small things of line, hair or pattern are written down; two of them at face or hands count as a "no".

## Step 6. The repair

Cut out the spot with its surroundings, enlarge to at least 1024 pixels, `google/nano-banana-3/edit` with `mask_url` (white is painted), describe the whole new part and nothing else, scale back, **paste through the same mask with our script**. A mask of the seller is never trusted to leave the rest alone. Then step 5 from the start. A second fault: new picture. **A finished picture is never painted again as a whole.**

## Step 7. Into the game

In the real frame at the size of a phone; mirrored; without colour. The three steps side by side are told apart at once. `asset.json` keeps brief, mannequin, references, every judge's answers and the cost. The stores want to know about pictures made with AI: we say so truthfully (`docs/ART_EVIDENCE.md`).

## Money

Expected for one accepted picture: about .20 to .40 dollars [start]. First one picture of one hero, then his other two, then one hero of quite another build, then the rest. After each: the true cost, written here.

| Picture | Ideas | Drafts | Finals | Repairs | Dollars | Yes of the person |
|---|---|---|---|---|---|---|
| none yet | | | | | | |
