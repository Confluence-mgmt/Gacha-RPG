"""The jobs for the four bodies of world 1 (T-241), by R116 and docs/MOTION.md, "Buying". It buys nothing: tools/art/jobs/run.sh does.

python3 -I art-src/worlds/jobs.py hound stand > job.json        first the still, drawn over the size guide
python3 -I art-src/worlds/jobs.py hound moves_a > job.json      then the sheets, after the still
A second try of some drawings: jobs.py hound moves_a_2 strike   only these drawings
"""
import json
import sys

HOME, MEASURE = "art-src/units/en_{}/still/{}", "art-src/units/u01/still/battle/level-0-4/generated.png"
STAND = """True pixel art: one battle figure of a game for phones, a grid of 256 by 256 large flat squares, seen from the side and a little from the front. It faces RIGHT.
Picture 1 is a rough plan of colored blocks. It says only the size, the place, the proportions and the direction: copy these exactly, the feet on the same line, nothing larger and nothing smaller, and redraw every part as a finished figure. Picture 2 is another figure of the same game. Take from it only the finish: the size of the squares, the dark outline one square wide, three clear steps of shading for each material, few calm shapes. Take nothing else from it: no face, no hair, no clothes, no weapon.
The figure: {person}
{poses}
Light comes from above and a little from the left. It must be read at once when it is small and on a dark ground: the large shapes are lighter than black and a thin lighter edge lies just inside the outline.
Every square is one flat color, hard edges, no blur, no half squares, at most 40 colors. The background stays the flat green of picture 1 everywhere.
No light and no effects: no glow around it, no flame that leaves the body, no smoke, no sparks, no slash, no trail, no shadow on the ground, no ground, no text."""
SHEET = """Picture 1 is the finished figure, true pixel art. Draw {many}
They are key drawings of one fight animation, so all of them show exactly the same figure at exactly the same size as in picture 1, {size}. It is the same one each time: {person}
{poses}
Each drawing is seen from the side and faces RIGHT, strong clear silhouette, big readable pose, {manner}. Do not make the figure smaller to make room; {room}
The same kind of square pixel grid as in picture 1 over the whole picture: every pixel is one flat square of the same size, hard edges, no blur, no half pixels, dark outline.
The background is the same flat green as in picture 1 everywhere, no lines, no frames.
No light and no effects: no glow, no slash, no trail, no smear, no flame that leaves the body, no sparks, no shadow, no ground, no text, no numbers."""
ROWS = ("TWO drawings of this one figure on one picture, one in the upper half and one in the lower half, each as wide as it needs, with empty background between them, nothing crosses the middle line.", ("UPPER HALF", "LOWER HALF"))
SIDES = ("TWO drawings of this one figure on one picture, one in the left half and one in the right half, both with the feet on the same line low in the picture, with empty background between them, nothing crosses the middle line.", ("LEFT HALF", "RIGHT HALF"))
UNEVEN = ("TWO drawings of this one figure on one picture, one at the left and one at the right, both with the feet on the same line low in the picture, placed as in picture 2: the left one takes a little more than half, with empty background between them, nothing touches the other.", ("LEFT", "RIGHT"))
HIGHER = ("TWO drawings of this one figure on one picture, one above and one below, placed as in picture 2: the upper one takes more than half of the height, with empty background between them, nothing touches the other.", ("ABOVE", "BELOW"))

# shows, where the weapon is, where hips and feet are.
# What the drawings of a body start from, when it is no longer the first try: the size guide, and the still that all sheets are drawn after.
GUIDES, STANDS = {"hound": "guide_2", "knight": "guide_3", "shield": "guide_3", "mage": "guide_3"}, {"hound": "stand_2/level-0-1/generated.png", "knight": "stand_joined_2/stand_joined_2.png"}

# A rough plan of the poses of a sheet, where words alone gave a tame one: it goes along as the second picture.
PLANS = {("hound", "moves_a"): "guide_moves_a", ("hound", "moves_b"): "guide_moves_b", ("knight", "moves_a"): "guide_moves_a_3", ("knight", "moves_b"): "guide_moves_b_2",
         ("shield", "moves_a"): "guide_moves_a", ("shield", "moves_b"): "guide_moves_b", ("mage", "moves_a"): "guide_moves_a", ("mage", "moves_b"): "guide_moves_b"}
PLAN = "Picture 2 is a rough plan of colored blocks for both poses. Copy from it only the pose, the outline of the limbs and the place on the picture. The figure itself, its head, its armor or fur, its hands or paws, its materials and its finish are those of picture 1.\n"

BODIES = {
    "hound": {
        "person": "a large lean war dog, dark smoke grey coat, three riveted crimson steel plates with a thin lighter edge along the back, a crimson steel mask from brow to nose, dark grey pointed ears, a dark nose, a broad collar of glowing orange embers, bright orange eyes, strong jaws, a long tail. One muscular animal, legs taper, no segments, no machine: heavy shoulder and thigh, the elbow close to the chest, the hock bent back, a narrow lower leg, a rounded paw with toes, short fur over the muscles and no line across a leg where it bends.",
        "size": "about 155 squares long and 78 high", "manner": "fast and dangerous, a real dog with exactly four legs and one tail", "room": "let the tail be shorter or bent instead.",
        "stand": ("the dog stands ready to spring, head a little lowered, ears up, lips drawn back", "the closed jaws point to the right", "hips and shoulders level, all four paws flat on one ground line"),
        "sheets": {"moves_a": (ROWS, {
            "wind_up": ("the dog crouches very deep before the leap, the back slopes steeply down from the high rump to the low shoulders, head low just above the front paws, teeth bared, ears laid flat back", "the jaws point to the right, slightly open", "the chest nearly touches the ground, the rump is high, the weight lies on the folded hind legs, the front legs lie stretched flat to the right"),
            "strike": ("the dog lunges and bites, body stretched long to the right, jaws wide open, plates and tail streaming back", "the open jaws reach far to the right", "hind paws push off the ground at the left, front paws are in the air and reach forward")}),
            "moves_b": (ROWS, {
            "struck": ("the dog is struck hard from the right, head thrown back and up, eyes squeezed shut, back arched", "the jaws are open in pain and point up", "the body leans back to the left, hind legs buckle, one front paw is off the ground"),
            "down": ("the dog lies beaten on its side, flat on the ground, eyes closed, head to the right on the ground", "the jaws lie half open on the ground", "hips and shoulders lie on the ground line, all four legs limp, the front legs stretched flat to the right under the head")})}},
    "shield": {
        "person": "a stocky siege soldier behind a tower shield as high as his chin, a dark iron kettle hat with a round bowl and a broad flat crimson brim, a crimson cloth around the neck, the face in shadow with one orange slit of eyes under the brim, dark padded coat with a crimson front and a black belt, one crimson shoulder plate, heavy boots with heel and toe, a short mace in the hand at the left, its steel head has four broad blunt flanges around a short core and lies wholly inside the picture. That hand is a closed fist in a dark grey glove, thumb and four fingers wrap all around the black handle. One real man, no doll, no ball joints, no stacked tubes: the upper arm is thick, the wrist narrow with a cuff. The shield is crimson steel with a dark frame and one broad stripe of red hot orange down its middle.",
        "size": "about 108 squares high", "manner": "heavy and stubborn, exactly two arms and two legs", "room": "mace and shield are exactly as large as in picture 1 in every drawing and lie wholly inside the picture.",
        "stand": ("the soldier stands braced behind his shield and looks over its edge to the right", "the shield stands upright on the ground at the right, the mace hangs low at the left", "feet wide apart and flat on the ground, hips low behind the shield"),
        "sheets": {"moves_a": (HIGHER, {
            "wind_up": ("the soldier leans back and swings the mace up behind his hat for a blow, the shield drawn close to his body", "the fist at the left holds the mace high, its head points up to the left, the shield stands close before him", "knees deeply bent, both boots flat on the ground"),
            "down": ("the soldier lies beaten flat on his back, head at the left, the eyes gone dark, the iron hat still on his head", "the shield lies lengthwise on top of him, the mace lies flat on the ground before him, still in his closed fist, its head to the right", "back, hips and legs lie on the ground line, both boots at the right, toes up")}),
            "moves_b": (ROWS, {
            "strike": ("the soldier rams the shield forward to the right with his whole weight, his body slanted behind it", "one arm pushes the shield from behind, the shield leans forward, the mace trails low at the left in the other fist", "a long step to the right, front knee bent, back leg stretched, both boots on the ground"),
            "struck": ("the soldier is struck hard from the right, hat and body thrown back to the left", "the shield is knocked up and tilts back towards him, one arm still behind it, the mace hangs down at the left in the other fist", "he stumbles back on one leg, the other boot is off the ground")})}},
    "mage": {
        "person": "the ghost of a mage who burned, floating without legs, a torn long robe of violet grey cloth with a crimson stole, a deep round hood that falls back in one soft fold, nothing inside it but shadow and two orange eyes, long wide sleeves that hang open from the wrist, two small thin grey hands, the one that holds the staff closed around it with thumb and four fingers, the other a loose closed fist at the end of its sleeve, the hem of the robe torn in broad blunt rags of plain cloth, no points, no teeth, no orange, a tall black staff with one cut orange crystal with flat facets in a plain dark holder on top, no flame. One flowing figure of cloth, no doll, no stacked tubes.",
        "size": "about 104 squares high from hood to hem", "manner": "light and eerie, exactly two arms, one staff", "room": "the staff and its crystal are exactly as long and as large as in picture 1 in every drawing and lie wholly inside the picture.",
        "stand": ("the mage hovers upright, the hood bent a little forward, the sleeve at the left hanging", "the staff stands upright at the right in his front hand", "there are no legs, the hem of the robe hangs free in the air above the ground line"),
        "sheets": {"moves_a": (HIGHER, {
            "wind_up": ("the mage rears back and gathers his strength, the hand at the right lifted as a fist, the sleeves hang wide", "the hand at the left holds the staff drawn far back, the crystal points up to the left", "there are no legs, the robe curls forward to the right under him and hangs free in the air"),
            "down": ("the mage has fallen, a flat heap of robe on the ground, the hood sunk at the left with nothing inside but shadow, the eyes gone out", "the staff lies flat on the ground in front of the heap, the crystal to the right, one closed hand still on it", "the whole robe lies on the ground line, nothing floats any more")}),
            "moves_b": (ROWS, {
            "strike": ("the mage thrusts forward to the right with his whole body, robe and sleeves stream back to the left, the free arm flung back", "the staff is thrust out level, the crystal points far to the right", "there are no legs, the robe trails behind to the left, free in the air"),
            "struck": ("the mage is struck hard from the right, bent backwards, the hood thrown back, both arms flung wide", "the staff sinks in his hand, the crystal points down to the right", "there are no legs, the robe is blown to the left, free in the air")})}},
    "knight": {
        "person": "an imperial knight in full crimson plate, tall and broad, closed helmet with one orange slit and a low narrow black crest swept back, the dark neck seen between helmet and shoulders, round heavy shoulder plates with a thin orange trim, a smooth chest plate, a dark belt, a dark crimson short cloak with a ragged hem, armored boots, one great sword with a broad plain steel blade, a gold guard, a black grip and a round gold pommel. Both hands are closed fists in dark grey gauntlets, lighter than the grip: where a hand holds the sword its thumb and four fingers wrap all around the black grip, no hand is open and none is hidden. One strong man in armor made to his body, no machine, no doll, no ball joints, no stacked tubes: the upper arm is thick, the forearm tapers to a narrow wrist with a short flared cuff, the thigh is thick, the calf is curved, the ankle narrow, the boot has a heel and a toe.",
        "size": "about 122 squares high", "manner": "heavy and proud, exactly two arms and two legs, one sword", "room": "the blade is exactly as long and as broad as in picture 1 in every drawing, never shortened, and lies wholly inside the picture.",
        "stand": ("the knight stands upright and looks to the right, chest out, cloak at his back", "both fists are closed around the grip before the belly, the blade rests over the shoulder and points up to the left", "feet wide apart and flat on the ground, both armored legs clearly seen"),
        "sheets": {"moves_a": (UNEVEN, {
            "wind_up": ("the knight lifts the sword over his head for a great blow, chest stretched, both elbows high, both arms seen up to the fists", "both fists hold the grip above and before the helmet, the long blade lies back over his head and points to the left and a little up", "he stands wide with bent knees, both boots flat on the ground"),
            "down": ("the knight is beaten and has sunk on both knees, helmet hanging forward, the slit gone dark", "one fist leans on the grip of the sword, which stands upright before him with its tip on the ground at the right, the other fist rests on his thigh", "both knees and boots are on the ground line, hips on the heels")}),
            "moves_b": (ROWS, {
            "strike": ("the knight has brought the blow down with his whole body, bent forward to the right, both arms stretched and seen up to the fists", "both fists hold the grip before his chest, the long blade points down to the right and its tip nearly touches the ground", "a deep lunge to the right, front knee bent, back leg stretched, both boots on the ground"),
            "struck": ("the knight is struck hard from the right, helmet and chest thrown back to the left, the free arm flung up at the right", "one fist still holds the grip at the left, the long blade is dragged behind him and points down to the left", "he staggers back to the left on one leg, the other boot off the ground")})}},
}


def job(body, name, only=()):
    about, unit = BODIES[body], f"en_{body}"
    if name.split("_")[0] == "stand":
        drawings, places = {"stand": about["stand"]}, ("The pose",)
        words, along = STAND, [HOME.format(body, "{0}/{0}.png".format(GUIDES.get(body, "guide"))), MEASURE]
        more = {}
    else:
        base = "_".join(name.split("_")[:2])
        layout, drawings = about["sheets"][base]
        if only: drawings = {k: v for k, v in drawings.items() if k in only}
        words, along = SHEET, [HOME.format(body, STANDS.get(body, "stand/level-0-1/generated.png"))]
        if (body, base) in PLANS:
            along.append(HOME.format(body, "{0}/{0}.png".format(PLANS[body, base])))
            words = words.replace("They are key drawings", PLAN + "They are key drawings")
        many, places = layout
        if len(drawings) == 1: many, places = "ONE drawing of this one figure, alone in the middle of the picture.", ("The drawing",)
        more = {"many": many, **{k: about[k] for k in ("size", "manner", "room")}}
        if len(drawings) not in (1, len(places)): raise SystemExit("one drawing, or all of the sheet")
    poses = "\n".join(f"{place}: {'. '.join(texts)}." for place, texts in zip(places, drawings.values()))
    return {"kind": "still", "unit": unit, "name": name, "prompt": words.format(person=about["person"], poses=poses, **more), "references": along, "model": "google/nano-banana-3/edit", "resolution": "2K", "shape": "1:1", "trial": "motion", "level": 0,
            "drawings": [{"name": n, "shows": a, "weapon": b, "stands": c} for n, (a, b, c) in drawings.items()]}


if __name__ == "__main__": print(json.dumps(job(sys.argv[1], sys.argv[2], sys.argv[3:]), indent=1))
