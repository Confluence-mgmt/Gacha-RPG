#!/usr/bin/env python3
"""Writes the job files of Kaeda (T-030) from one list of words, so that one change reaches every way of the trial.

  python3 art-src/u01/jobs/make.py          the eight designs, and everything after them for design 1
  python3 art-src/u01/jobs/make.py 7        the same after the person has chosen design 7

Sends nothing. The jobs are run with tools/art/jobs/run.sh, see ../trial.md."""
import json
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
UNIT = "art-src/units/u01"
STILL = f"{UNIT}/still/pixels/pixels.png"
EDIT, SECOND, LAB = "google/nano-banana-3/edit", "openai/gpt-image-2.6/sunburst/edit", "pixellab/edit-image-pro-flash"

# What each design is. words: person, clothes, weapon, attitude. detail: the third place that may be busy, besides face and weapon.
# weapon, end, never: how the poses speak of a weapon that is held by its shaft or grip. None: the poses must be written anew.
DESIGNS = {
    1: dict(colors="soot blue #232838, madder red #B83A2E, raw linen #E6D5B0, old bronze #B07A3C, brown skin #A9694A",
       words="A woman of 34 who casts bells for a living: broad shoulders, strong forearms, sturdy hips, brown skin, a straight nose and a calm wide mouth. Black hair cut blunt at the jaw, one lock at the front burned pale. "
                  "A plain soot blue work coat to the knee, closed to the neck, with a wide linen apron panel in front and flat heavy boots. Her left arm wears one huge quilted heat glove of madder red cloth that reaches up to the shoulder and is held by a strap across the chest. The right sleeve is plain. Round leather and bronze ear guards hang around her neck. "
                  "Her weapon is the tongue of a great bell: one straight dark iron shaft, as long as she is tall up to her eyes, with a smooth bronze head in the form of a pear at its far end and five thick iron rings along the upper half of the shaft. It lies over her shoulder, the gloved hand holds the shaft in front of her chest, the bronze head is up behind her. "
                  "She tilts her head a little toward the iron, as if it were about to say something, and is in no hurry at all.",
            detail="the seams of the big glove", weapon="the bell tongue, one straight iron shaft with five rings and one smooth bronze head in the form of a pear", end="the bronze head", never="a hammer, a sword, an axe, a spear, a chain or a ball that hangs loose"),
    2: dict(colors="dry clay #D3BE9C, brick red #A3452F, ink black #26242B, bright steel #C9D2D6, pale skin #EFC9AE",
       words="A woman of 27, very tall and thin, long neck, pale freckled skin, sharp chin, eyebrows always slightly raised. Copper red hair cropped to short curls. "
                  "A long canvas coat the color of dry clay, buttoned on one side from collar to calf, narrow like a column, ink black trousers and boots, brick red lining that shows only at the turned up collar and the cuffs. "
                  "Her weapon is a broad two handed sword that was never taken out of its casting mould: a long blunt slab of rough baked clay in place of the blade, tied with three turns of wire, with one corner chipped off where dark bright steel looks out. The grip is plain black leather. The sword is a little shorter than she is. She holds it in one hand with the slab over her shoulder. "
                  "She looks like somebody who has been told to wait and finds it amusing.",
            detail="the chipped corner of the clay", weapon="the sword in its clay mould, one long blunt slab of pale clay tied with three turns of wire on a black grip", end="the blunt end of the clay slab", never="a clean sharp blade, a club with spikes, a hammer or two swords"),
    3: dict(colors="rust red #A8482C, coal grey #35353D, raw linen #E4D3AE, bronze #B98A3E, olive skin #C08F63",
       words="A woman of 41, short and very stocky, thick neck, wide back, round face with a broken nose and a wide grin, olive skin. Dark brown hair rolled up in a knotted linen headscarf with two short ends. "
                  "Wide work trousers with a high bib, a thick knitted jumper of rust red with long sleeves, short boots with iron toes. "
                  "Her weapon is half of a broken bell worn on her right arm like a giant fist: a heavy bronze shell from the elbow past the hand, as wide as her chest and half as long as she is tall, open side toward the arm, a leather harness over the shoulder that carries its weight. The jagged broken edge of the bell faces forward. Her other hand is a bare fist wrapped in linen. "
                  "She stands low and square, leans forward, and is about to laugh.",
            detail="the harness buckles", weapon=None),
    4: dict(colors="plum #4A2A4D, chalk white #ECE6DA, marigold #E9A12F, dark iron #2A2C33, dark brown skin #6E432F",
       words="A woman of 23, small and light, long legs, narrow shoulders, dark brown skin, big front teeth in an open smile. Very short black hair under a deep pointed hood. "
                  "A short plum colored hooded cape that ends at the ribs, a fitted chalk white long sleeved shirt, trousers with wide vertical stripes in plum and chalk, soft laced shoes made for roofs. A coil of wick hangs at the belt. "
                  "Her weapon is a lamplighter's pole a little longer than she is tall: a thin dark wooden pole with an iron hook like a question mark at its far end and a small iron cage with five shutters hanging fixed inside the hook. She holds the pole across the back of her shoulder with one hand, cage up behind her. "
                  "She stands on the balls of her feet and is already late for the next lamp.",
            detail="the iron cage", weapon="the lamplighter's pole, one thin straight wooden pole with one iron hook and a small iron cage fixed inside the hook", end="the hook with the cage", never="a scythe, a spear, a bow, a rope or a lantern that hangs on a chain"),
    5: dict(colors="saffron #E39A26, aubergine #3B2238, bright bronze #CF9A48, cream #F0E2C4, deep brown skin #5E3827",
       words="A woman of 30 with the body of a stage dancer: strong thighs, wide hips, straight back, deep brown skin, high cheekbones, heavy eyelids, chin up. Dark locs to the shoulder blades, gathered low with a wide cloth band. "
                  "Very wide saffron trousers gathered at the ankle, a long sleeved wrapped jacket of dark aubergine that crosses over the chest and closes at the neck, a broad flat sash, bare unadorned hands, soft leather shoes. "
                  "Her weapon is a round bronze gong with a sharpened rim, seven tenths of her height across, slightly domed, with five notches in the rim and one leather wrapped handle bar behind its center. She holds it upright at her side with one straight arm, and it hides part of one leg like a second moon. "
                  "She stands in profile like a performer who waits for the hall to become silent.",
            detail="the hammered rings on the gong", weapon=None),
    6: dict(colors="wine red #6A1F2F, iron grey #3E434D, pale steel #AEB6BD, bronze #A9773A, light brown skin #C99872",
       words="A woman of 45, tall and upright, long arms, light brown skin, long face with deep lines beside the mouth, thin eyebrows. Black hair with grey at the temples, rolled into one tight smooth roll at the back of the neck. "
                  "A wine red half cape that hangs from the left shoulder to the hip, stiff as felt, over a narrow dark iron grey tunic with a high collar and long sleeves, slim trousers and riding boots. One plain bronze pin holds the cape. "
                  "Her weapon is a folded iron fan as long as from her feet to her armpit: five long flat blades lying exactly on one another like a closed ruler, joined by one large bronze rivet above a two handed grip. Closed it looks like one thick narrow slab. She carries it closed over her shoulder with one hand. "
                  "She looks down her nose like a judge who has already decided and lets the other side finish speaking.",
            detail="the bronze rivet and the cape pin", weapon="the closed iron fan, five long flat blades lying on one another as one narrow slab, joined by one bronze rivet above the grip", end="the square end of the closed blades", never="an open fan, a paper fan, a thin sword, a saw or loose separate blades"),
    7: dict(colors="charcoal #33333A, warm orange #D9702E, silver #C7CBD1, saddle brown #7A4B2C, tanned skin #C68A62",
       words="A woman of 58, lean and wiry, straight shoulders, tanned skin with laugh lines, deep set eyes, a small smile. Silver hair in one thick braid that hangs to the waist. "
                  "A long sleeveless coat of heavy charcoal wool, open at the front, over a high collared shirt of warm orange with long sleeves, plain loose trousers, flat boots, a narrow belt with one wooden peg. "
                  "Her weapon is a tuning fork slightly longer than she is tall: one round steel shaft with a leather grip that divides into two long straight parallel prongs, a clear gap between them, the prongs taking up almost half of the length. She carries it over her shoulder with one hand, the prongs up behind her. "
                  "She stands loosely, eyes nearly closed, humming one note, kind and a little frightening.",
            detail="the braid", weapon="the tuning fork, one straight steel shaft that divides into two long straight parallel prongs with a clear gap", end="the two prongs", never="a trident, a pitchfork with three points, a sword, a pair of scissors or a spear"),
    8: dict(colors="mustard #D9A520, charcoal #34323A, brick red leather #A33D2B, dark wood #5B3A28, rosy skin #EDB596",
       words="A woman of 25, tall and heavy, round shoulders, soft belly, big arms and big hands, rosy skin, full cheeks, a gap between her front teeth. Thick straw blond hair in two short fat tufts tied behind the ears. "
                  "Mustard yellow overalls with rolled up legs, one large plain patch on the knee, a charcoal shirt with long sleeves pushed under thick cuffs, wooden clogs with iron edges, a leather belt that carries a poker loop. "
                  "Her weapon is a long handled hammer whose head is a furnace bellows: two thick teardrop boards of dark wood with folded brick red leather pleats between them and a short bronze nozzle at the front. The pleats are nearly closed, the head is flat. The whole hammer reaches from the ground to her chin. It lies over her shoulder, one hand on the handle, the head up behind her. "
                  "She has puffed up her cheeks, holding back a joke.",
            detail="the leather pleats", weapon="the bellows hammer, one straight wooden handle whose head is a flat furnace bellows of two dark boards with red leather pleats and a short bronze nozzle", end="the bellows head", never="an ordinary metal hammer, an axe, an accordion with keys, a drum or a bag"),
}

KEY = ("Painted character picture for a game, one adult woman, whole figure from the top of the hair to the soles, natural proportions of an adult, seven and a half heads tall. {words} "
       "She stands on the ground, turned to the left side of the picture, face in three quarter view, both hands visible, and every strap and belt is fastened to something. "
       "About seven tenths of the figure are large calm areas of plain cloth. Fine detail only at the face, at the weapon and at {detail}. Worn cloth and scratched metal, used every day. "
       "Main colors: {colors}. Firm dark outline, three clear steps of shading, light from above and slightly in front. Plain light grey background without a pattern. The whole weapon is inside the picture with space on every side. "
       "No glow, no fire, no sparks, no other person, no writing, no frame.")

REFINE = ("Picture 1 is the chosen design. Keep this woman exactly: face, hair, body, clothes, weapon and colors. The only change: {change} "
          "The whole figure and the whole weapon stay inside the picture. No glow, no writing.")

BATTLE = ("Picture 1 shows a woman and her weapon. Draw the same woman as a small battle figure in true pixel art: the same face, hair, clothes, weapon and colors. "
          "She is about two and three quarter heads tall, so the head is large and hands and weapon are a little larger than life. Strict side view, she faces the left side of the picture. She stands with soft knees, feet a shoulder width apart, both soles flat on one ground line, the front foot to the left. "
          "She holds {weapon}. It rests on her shoulder, one hand on it in front of the chest, {end} up behind her at the upper right. Its length compared with her height is the same as in picture 1. "
          "The whole figure is about 104 square pixels high from the soles to the top of the hair, all pixels are flat squares of one size on one grid, hard edges, no blur, no half pixels, at most 40 colors. Small folds, seams and buttons become a few clear shapes. "
          "Dark colored outline, three steps of shading, light from above and slightly in front. The figure stands in the lower middle and takes up seven tenths of the height of the picture, with free space above and on both sides. "
          "One flat pure green background without ground, shadow or gradient. No glow, no fire, no slash, no writing.")

# name, frames it is held, what is different from the still. {w} the weapon, {e} its far end.
IDLE = [
    ("settle", 8, "she has breathed out. Shoulders, head and {w} on her shoulder sit 1 square pixel lower, the knees are a little softer. {e} stays up behind her at the upper right."),
    ("rise", 4, "she begins to breathe in. Chest and shoulders are 1 square pixel higher, the head has not moved yet. {w} rests on her shoulder as before, {e} up behind her at the upper right."),
    ("tap", 7, "she is full of breath and counts the beat. Chest, shoulders and head are 2 square pixels higher, the first two fingers of the hand on the weapon are lifted off it, the other fingers still hold it. {w} rests on her shoulder, {e} up behind her at the upper right."),
    ("sink", 5, "she lets the breath go. All fingers of the hand on the weapon are down again, the chin is 1 square pixel lower, the front of the front foot is lifted 1 square pixel while its heel stays down. {w} rests on her shoulder, {e} up behind her at the upper right."),
]
SKILL = [
    ("lift", 2, "she takes {w} off her shoulder with both hands, the hands one above the other in front of the chest. It points straight up, {e} is above her head. Her weight moves to the back foot at the right, both soles stay on the ground."),
    ("coil", 2, "her body turns away and leans to the right, away from the enemy. Both hands are beside the ear at the right, {w} points to the upper right, {e} is behind her, higher than her head. The front knee is slightly bent."),
    ("wind_up", 3, "the strongest wind-up, held still. The whole body leans far to the right, away from the enemy, the back knee is deeply bent and carries all the weight, the front leg to the left is stretched and only its heel touches the ground. Both hands are behind her head at the right, {w} points down to the lower right behind her back, {e} is behind her at the height of her hip. Her face still looks to the left over the front shoulder."),
    ("strike", 1, "the moment before the hit. She has stepped to the left into a wide stance, the hips are ahead of the shoulders, the back heel is lifted. Both arms are stretched up in front of her forehead, {w} points up and slightly to the left, {e} is high above her and in front of her."),
    ("hit", 4, "the hit, held like a statue. A deep wide lunge to the left: the front knee is bent over the front foot, the back leg is one straight line to the ground at the right, back, neck and back leg form one slope. Both arms are straight, both hands in front of her at the height of her hip. {w} points straight to the left and slightly down, {e} is the farthest point at the left, about two thirds of her height in front of her hands, at the height of her knee. Head up, eyes on {e}. It stays well inside the left edge of the picture."),
    ("press", 3, "the weight still goes into the blow. The same deep lunge to the left, but shoulders and hands are lower, at the height of the front knee. {w} points to the lower left, {e} rests on the ground line in front of her front foot. The hair and the loose cloth have swung forward to the left."),
    ("haul", 3, "she pulls herself back. She has half risen, both knees are bent, the weight is in the middle, the front foot is still ahead at the left. Both hands are in front of her belly, {w} points up and to the left like the hand of a clock at eleven, {e} is in front of her at the height of her forehead."),
    ("rest", 2, "she stands almost as in picture 1. {w} is just coming back to her shoulder: one hand holds it in front of the chest, the other hand has just let go and is open beside it. {e} is above and behind her head at the upper right."),
]
NOT = " The weapon is one single piece and must not become {n}. The fingers that hold it close around it. No line, light, arc or slash shows where it moved."
# What a video model is asked for: only where arms and legs go, for way c.
MOTION = {
    "idle": "The woman stands still with her weapon on her shoulder, breathes in and out slowly once, and taps two fingers on the weapon.",
    "skill": "The woman lifts the weapon off her shoulder with both hands, leans far back to the right, then lunges to the left and brings the weapon over her head down in front of her, stops there for a moment, and pulls it back to her shoulder.",
}


def write(folder, name, job):
    (HERE / folder).mkdir(parents=True, exist_ok=True)
    (HERE / folder / f"{name}.json").write_text(json.dumps(job, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def still(name, prompt, model, shape, references=()):
    return {"kind": "still", "unit": "u01", "name": name, "trial": "still", "prompt": prompt, "references": list(references), "model": model, "resolution": "2K", "shape": shape}


def main():
    pick = int(sys.argv[1]) if len(sys.argv) > 1 else 1
    if pick not in DESIGNS: sys.exit(f"a design is 1 to {len(DESIGNS)}")
    for n, d in DESIGNS.items():
        write("key", f"key_{n}", still(f"key_{n}", KEY.format(**d), "blackforestlabs/flux-3.1/text-to-image", "3:4"))
    d = DESIGNS[pick]
    if not d["weapon"]: sys.exit(f"the eight designs are written. Design {pick} has a weapon without a shaft: write its poses anew first (IDLE, SKILL, BATTLE)")
    chosen = f"{UNIT}/still/key_{pick}/level-0-1/generated.png"
    write("still", "refined", still("refined", REFINE.format(change="WRITE HERE what the person asked for."), EDIT, "3:4", [chosen]))
    write("still", "battle", still("battle", BATTLE.format(**d), EDIT, "1:1", [f"{UNIT}/still/refined/level-0-1/generated.png"]))
    for action, poses in (("idle", IDLE), ("skill", SKILL)):
        for n, (pose, _, change) in enumerate(poses, 1):
            words = (change + NOT).replace("{w}", "{weapon}", 1).replace("{w}", "the weapon").replace("{e}", "{end}").replace("{n}", "{never}").format(**d)
            words = words[0] + re.sub(r"(?<=[.] )[a-z]", lambda m: m.group().upper(), words[1:])  # A sentence may begin with the name of the weapon.
            job = {"kind": "pose", "unit": "u01", "action": action, "pose": pose, "trial": "a", "still": STILL, "change": words, "model": EDIT, "resolution": "2K"}
            name = f"{action}_{n}_{pose}"
            write("a", name, job)
            if pose in ("wind_up", "hit"): write("a2", name, {**job, "trial": "a2", "model": SECOND})
            write("b", name, {k: v for k, v in {**job, "trial": "b", "model": LAB}.items() if k != "resolution"})
            write("c", name, {**job, "trial": "c", "guide": f"{UNIT}/guide/{action}_{pose}/{action}_{pose}.png"})
        write("c", f"clip_{action}", {"unit": "u01", "action": action, "trial": "c", "still": STILL, "motion": MOTION[action], "seconds": 3, "model": "alibaba/wan-3.0/image-to-video", "resolution": "720p"})
    (HERE / "holds.json").write_text(json.dumps({"about": "Frames each pose is held, 24 a second. The hit begins on frame 9 of skill (spec 15.6, add-on 9.2).",
        "idle": {p: h for p, h, _ in IDLE}, "skill": {p: h for p, h, _ in SKILL}, "hit": [p for p, _, _ in SKILL].index("hit") + 1}, indent=2) + "\n", encoding="utf-8")
    print(f"written for design {pick}")


if __name__ == "__main__": main()
