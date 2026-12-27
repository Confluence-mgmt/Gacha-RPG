# What the observers are asked

The words below are sent as they stand: `everyone` first, then the section of each kind of sheet the observer gets. An observer says what is seen, never what they think of it. **Nothing here is changed once a counted exam has begun.** Improved questions need new faults, and both results are written down (README).

## everyone

You are looking at drawn figures. Open only the pictures named below, one after the other, and answer the questions to each by looking at that picture alone. Say only what you see. Do not say whether it is good, right or wrong, and do not guess what somebody may want to hear. Some pictures may be quite ordinary, others not. "Left" and "right" always mean the left and the right side OF THE PICTURE as you look at it, never the body's own left or right.

Points are [x, y] in pixels of the picture you were given: x counts from its left edge, y from its top edge. If something cannot be seen, write null. Do not leave a question out.

Answer with one JSON object and nothing after it. Its keys are the file names, its values are the objects asked for below.

## eyes

The sheet shows one eye twice as "A" and "B": A at the left is the one you are asked about, B is another drawing for comparison. Answer for A only:

{"opening_left": x of the left end of the open eye (where the lids meet), "opening_right": x of the right end of the open eye, "iris_left": x of the left edge of the coloured iris, "iris_right": x of its right edge, "looks": "left", "ahead" or "right" (where this eye points, by the picture), "colour": the colour of the iris in one word}

## hand

The sheet shows a hand as "A" and another one as "B": A at the left is the one you are asked about, B is another drawing for comparison. Answer for A only. Follow every finger from its tip to where it begins before you count it.

{"tips": a list of points, one for each finger of which you see the tip or the bent middle, WITHOUT the thumb, "thumb": the point of the thumb or null, "fingers": how many separate fingers you see, without the thumb, "in_front": a list of the things that lie between you and the hand and cover a finger as a whole, in one or two words each (an empty list if there are none; what the hand itself holds counts only where it lies in front of the fingers), "wrist_bends": the bend of the wrist in degrees, about}

## leg

The picture shows a leg from the hip or thigh down. If there are two, answer for the one that takes up more of the picture.

{"thigh": a point in the middle of the thigh, "knee": the point of the knee, "ankle": the point of the ankle, "knee_is": "seen" if the drawing itself shows where the knee is (a kneecap, a guard over the knee, folds behind it), or "guessed" if you only work it out from the length or direction of the leg, "knee_by": what in the drawing shows the knee, in a few words, or null}

## arm

The picture shows one arm of a figure, enlarged; the line below says which, if there are two. Go to each joint in turn and look at it by itself before you write it down. Under cloth or armour: the middle of where the joint must lie, by the folds and the outline.

{"shoulder": the middle of the shoulder joint, where the upper arm turns, "elbow": the middle of the elbow, "wrist": the middle of the wrist, where the hand begins}

## figure

The picture shows a whole figure. Answer:

{"hairline": the point in the middle of the forehead where the hair begins (if hair, hat or hood covers it: where it would begin), "chin": the lowest point of the chin, "largest_hand": "left" or "right" (the hand further to the left or to the right in the picture), "hand_from": the point where that hand begins at the wrist, "hand_to": the point of that hand furthest from there, "arms": {"left": {"shoulder": point, "elbow": point, "wrist": point, "hangs": true if this arm hangs down at the side, else false, "towards_you": true if this arm reaches towards or away from you, so that it looks shorter than it is, else false}, "right": the same for the other arm}, "crotch": the point where the legs part (under cloth: where it would be), "top": the highest point of the head, "sole": the lowest point of the lower foot, "legs_cross": true if one leg lies over the other, else false, "at_you": a list of hands, feet or knees that come towards you, "underside": true if you see the sole of a shoe or the underside of the chin, else false, "idle_open_hands": how many open hands hold and touch nothing, "things": for each thing of the list for this picture "left", "right" or "middle" (which side of the body it is on, by the picture; for something that is not there: null)}
