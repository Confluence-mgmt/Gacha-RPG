"""Writes the job files of Kaeda's showcase paintings. usage: make.py <folder>   Then: tools/art/jobs/run.sh run <file> --send"""
import json
import sys
from pathlib import Path

KEY = "art-src/units/u01/still/key_2b/level-0-1/generated.png"
SQUARE = "art-src/units/u01/still/key_2b_square/key_2b_square.png"
WHO = ("Picture 1 shows the hero, a grown woman of 27. Paint the same woman in a new picture: the same face with large green eyes, freckles and strong brows, the same copper red curls to the shoulder, "
       "the same ivory white long coat with gold edges and scarlet lining, scarlet and black jacket closed up to the neck, wide belt, black trousers, black boots with gold tips and one black and gold shoulder plate. "
       "The same manner: polished anime illustration, clean flowing dark line art, sharp cel shading with a few soft painted gradients, clean saturated colors, crisp highlights in eyes, hair and metal. "
       "New are only pose, camera, light and place. ")
SWORD = "Her weapon is one giant two handed greatsword, as long as she is tall: broad straight blade, gold guard, a short black grip that ends in a gold pommel directly below her hand, nothing sticks out beyond the pommel. "
END = " Correct hands with five fingers. One person only, one sword only, no writing, no letters, no frame."

PICTURES = {
    "showcase_arts": WHO + SWORD + (
        "The first, calm picture of three: simply her, cool and sure of herself. Seen from the top of her hair down to the middle of her thighs, at eye level, the figure fills the height of the picture and stands in its middle. "
        "She faces slightly to the left, chest up, chin a little raised, and looks at us with a small closed half smile and one raised eyebrow. The sword rests lazily on her shoulder at the right, the blade runs up behind her to the upper right corner, one hand holds the grip in front of her chest, the other hand hangs loose with the thumb hooked into the belt. "
        "The shell of pale clay with two golden bands covers the blade whole, with only a few thin dark orange cracks. The coat hangs calmly, hair hardly moves. Even warm daylight from the upper left, soft cool shadows, a thin warm rim light. No fire, no sparks, no stones in the air, no aura. "
        "The background is one flat even bright blue, #0047FF, without any gradient or shadow, so that she can be cut out. No blue on her.") + END,
    "showcase_true": WHO + SWORD + (
        "The second picture of three, a clear step up: she DOES something. Dynamic action, camera close and strongly tilted, the figure from the hair to the knees fills the whole picture. "
        "She tears the sword out of a deep swing across the picture: both hands on the grip at the lower right, her shoulders twisted, one shoulder toward us, and the giant blade sweeps in one strong diagonal from her hands at the lower right to the upper left corner, passing in front of her, large and close to us, but leaving her whole face free. "
        "She looks along the blade to the left, eyes wide awake and sharp, teeth showing in a fierce grin. The clay shell is bursting right now: big pale shards fly off toward us, between them the steel glows orange and white hot. "
        "A hot wind blows from the lower right to the upper left: her curls and the long coat tails with their scarlet lining whip out in big clear shapes. An aura of real flames curls around blade and arms. "
        "Strong light: orange fire light from the blade on her face and chest, dark cool shadows on the far side, a sharp bright rim light on hair and shoulders. Background: dark wine red dusk with broad diagonal streaks of orange light and embers, simple and darker than her, so that her outline is clear. "
        "The lowest sixth of the picture holds only dark coat and shadow, nothing important.") + END,
    "showcase_super": WHO + (
        "The third and mightiest picture of three: her final form. The power inside her has broken out and changed her, yet the face is surely hers. "
        "Extreme camera from far below with a wide angle, as seen from the street of a city: she comes down out of the sky toward us, gigantic. Nearest to us and very large her open left hand with spread fingers reaching at us at the lower left, and one bent knee and boot; then her body, turned, then her face above, looking down at us, proud and merciless with a slight smile. Her whole figure is inside the picture and in its middle. "
        "Her right arm is thrown back high and holds the sword above and behind her: the clay shell is gone for ever, the blade is now pure white gold fire, twice as long as before, a burning pillar that runs in a steep diagonal out of the upper right corner. Only gold guard and black grip are still metal. "
        "Her long red curls have turned into living flame that streams upward, deep red at the root, gold, then white at the tips. Her eyes glow bright green with a white hot ring and leave a short trail of light. Fine cracks of golden light run over her cheek, neck and the reaching hand like the cracks in the clay. "
        "Her long white coat burns from its hem and has become two colossal wings of ember feathers and burning cloth, white and gold near her, scarlet at the ends, spread from the left edge of the picture to the right edge and beyond. She is fully clothed: jacket closed to the neck, trousers, boots, the shoulder plate glowing at its edges. "
        "Behind and below her a night city: eleven tall slender stone towers stand in a wide ring and all lean in toward her by the wide angle, each one burning at its top. The black sky behind her breaks like dark glass into huge sharp shards with white gold light in the cracks. Broken stones float upward. "
        "Light: she herself is the brightest thing, white gold, everything behind her nearly black, deep violet and dark crimson, so that wings, blade and body are one clear giant shape. Bright does not mean washed out: face, hand and clothes keep their full colors and dark lines. The lowest sixth of the picture is dark ground and smoke.") + END,
}

# Second try: the first one goes along as a sketch. What was wrong with it stands in showcase.md.
FIRST = "art-src/units/u01/still/{}/level-0-1/generated.png"
SKETCH = "Picture 2 is only a first sketch of the new picture. Keep its idea and its manner of drawing, but paint it anew, far stronger, with these differences: "
AGAIN = {
    "showcase_true_2": ("showcase_true", WHO + SWORD + SKETCH + (
        "In the sketch she only holds the sword. Now she is in the middle of a mighty swing and one feels the weight: a deep lunge toward the left, hips low, upper body thrown forward and twisted, both arms stretched out, head low between the shoulders. "
        "The giant blade rushes through the front of the picture from the right edge to the lower left, its broad burst tip very large and close to us at the left, strongly foreshortened, and behind it hangs one huge bright curved trail of fire, yellow white at its inner edge, orange, then deep red, that sweeps from the upper right behind her head around to the tip. "
        "Her face is free above the blade, larger than in the sketch, in the upper middle of the picture, eyes fixed on her enemy at the left, teeth clenched in a fierce grin. The clay shell explodes away in big sharp shards that fly at us, the steel between them is white hot. "
        "Curls and coat tails are torn back to the right by the speed, in long pointed shapes. Strong contrast: glowing yellow orange fire light on her face, chest and the front of the coat, deep cool violet shadows on the far side, a crisp bright rim on hair and shoulders. "
        "Background: deep violet blue night with few fast diagonal streaks, no brown, much darker than she is. The lowest sixth of the picture holds nothing important.")),
    "showcase_super_2": ("showcase_super", WHO + SKETCH + (
        "She is far larger: her body from the flaming hair to the knees fills the picture from top to bottom, her face is in the upper middle and more than twice as large as in the sketch, the reaching open hand at the lower left is as large as before and close to us, with golden cracks of light. The camera looks up at her from far below. "
        "She has no bird wings and no feathers. Her own long white coat has caught fire and has grown into two colossal wings: the ivory cloth with its gold embroidered edges spreads out from her shoulders and back, tears into long pointed burning strips, turns white hot, then gold, then scarlet flame and flying embers, and fills the whole width of the picture to both edges. One sees that wings and coat are the same cloth. "
        "Her hair is no longer hair but living fire that streams high up: deep red at the forehead, then orange, gold and white tips. The eyes blaze green with white light and draw two short trails of light. Golden glowing cracks run over one cheek, the neck and the hand. The black and gold shoulder plate and the edges of the jacket glow like metal in a forge. "
        "The sword in her raised right hand is enormous: a pillar of blinding white gold fire as broad as her body, rising steeply behind her head and out of the upper right corner; only guard and grip are metal. Her face is calm, proud and terrible, lips closed, looking down at us. "
        "The sky behind is a black mirror that shatters: a few huge sharp clean shards with thin edges of white gold light, tilted against each other, no blotches. Below, small and far, a ring of eleven slender burning towers of a night city lean in toward her. Stones float upward. "
        "She is the only light: white gold, gold and scarlet against black, deep violet and midnight blue. Face, hand, jacket, belt and trousers keep full color and clear dark lines, nothing is washed out. The lowest sixth of the picture is dark smoke.")),
}

# Third round: the three ideas against each other, on two models, without a sketch. The person: slim, feminine, light on her feet, never stocky.
BUILD = "She is tall, slim and feminine: long legs, narrow waist, slender arms and hands, a graceful long neck, a fine beautiful grown face, light on her feet. Never stocky, never childlike. "
FORM = ("This is her FINAL FORM, the ultimate moment. She herself has become fire. Her hair is no longer hair: a huge mane of living flame, longer than her body, deep red at the forehead, then orange, gold and white at the tips. "
        "Her green eyes blaze with white light. Fine cracks of molten gold run over one cheek, her neck and her hands. The clay shell of the sword is gone for ever: the blade is a colossal beam of pure white gold fire, only gold guard and black grip are metal. "
        "Her long ivory coat burns: from the shoulders its cloth with the gold embroidered edges tears into long sweeping ribbons of white hot, golden and scarlet flame that spread like two gigantic wings to both edges of the picture. They are burning cloth, not a bird's wings: no feathers. "
        "She stays fully clothed: high closed collar, scarlet and black jacket with gold clasps, belt, black trousers, black boots, the shoulder plate glowing at its edges like metal in a forge. ")
LIGHT = ("Colors and light: she is the only light, white gold, gold and scarlet, against deep black, violet and midnight blue. Strong contrast, one clear giant shape that one reads at the size of a stamp. Only the core of the blade is white, face, hands and clothes keep full color and crisp dark lines. "
         "Dramatic, majestic, like the most precious picture of the whole game. The lowest sixth of the picture is dark and calm. ")
IDEAS = {
    1: ("Camera from far below, wide angle, the picture tilted. She dives down toward us out of the sky, large: her face in the upper middle, looking down at us calm and merciless, her slender open left hand reaches toward us at the lower left, very large and near, with cracks of gold. Her right arm swings the burning blade back over her head, it cuts the whole upper picture as one diagonal and leaves it at the upper right corner. Body and legs trail away behind her into the depth. "
        "Far below and behind her, small, eleven slender black stone towers in a ring, all bent toward her by the wide angle, each burning at the top like a candle; no houses. The black sky behind her is broken like a mirror into a few huge sharp shards with thin white gold edges. "),
    2: ("She thrusts the sword straight at us. Extreme foreshortening: the point of the burning blade is nearest to us, huge, at the lower left, the blade runs back along a steep diagonal to both her slender hands at the guard in the middle of the picture, and right above the guard is her face, large, lit from below by the blade, eyes blazing, lips slightly parted in a daring smile. Her burning coat and hair explode away behind her in all directions like a sun. "
        "Behind her in the dark eleven slender black stone towers stand in a ring and lean away from the blast, each burning at the top. The night sky breaks like a black mirror into a few huge sharp shards that fly outward from her. Everything in the picture runs to the point of the blade. "),
    3: ("Seen from below, exactly in the middle, almost symmetrical: she floats upright high above the ground, one slender leg slightly bent, feet pointed, chin raised, looking down at us, calm and terrible like a queen of fire. Both hands rest on the grip of the sword that stands point down in front of her, a beam of white gold fire that runs down to the ground and splits it. Her figure fills the height of the picture. "
        "Behind her stands an enormous dark sun with a blazing white gold rim, so that her outline is clear against it. The wings of burning cloth spread to both edges, the mane of fire streams upward out of the picture. Eleven slender black stone towers stand in a half circle around her, small, each burning at the top. Broken stones float upward. "),
}
NANO, SUN = "google/nano-banana-3/edit", "openai/gpt-image-2.6/sunburst/edit"
THIRD = {"showcase_super_3": (1, SUN), "showcase_super_4": (2, NANO), "showcase_super_5": (3, NANO), "showcase_super_6": (2, SUN)}

# Fourth round: the first two steps on the model that won, each with a blade that runs another way; and the fall with its faults mended.
FOURTH = {
    "showcase_arts_2": ([SQUARE], WHO + BUILD + SWORD + (
        "The first, calm picture of three: simply her, cool, beautiful and sure of herself, nothing more. Seen from the top of her hair down to the middle of her thighs, at eye level, large in the middle of the picture. "
        "She stands relaxed, body turned slightly to the left, weight on one hip, chin a little raised, and looks at us with a small closed half smile and one raised eyebrow. The great sword lies lazily over her shoulder: her slender hand at the left holds the short grip in front of her shoulder, the blade runs up behind her head to the upper right corner. Her other hand rests on her hip. "
        "The blade is wrapped whole in its shell of pale clay with two golden bands and only a few hair thin dark orange cracks. The coat hangs calmly open, the curls lie on her shoulders. Clear warm daylight from the upper left, soft cool shadows, a thin warm rim light on hair and shoulder. Normal green eyes. No fire, no sparks, no stones in the air, no aura, no magic. "
        "The background is one flat even bright blue, #0047FF, without any gradient, floor or shadow, so that she can be cut out. No blue on her.") + END),
    "showcase_true_3": ([SQUARE], WHO + BUILD + SWORD + (
        "The second picture of three, a clear step up from calm, but not yet the ultimate: she DOES something. One mighty rising slash toward her enemy at the left. "
        "Camera close, tilted and a little below her; she fills the whole picture from her flying hair to her knees. Her body twists like a spring, one slender leg far forward, both hands on the short grip at the lower right near her hip, and the giant sword sweeps up in front of her: the blade runs in one strong diagonal from the lower right to the upper left corner, wide and close to us, and leaves her whole face free in the upper right half. "
        "She looks along the blade to the left with sharp normal green eyes and a fierce daring grin with teeth. The clay shell cracks open right now under the force: orange light glows in the wide cracks, big pale shards fly off toward us, at the tip the bare steel shines. Behind the blade follows one single broad curved trail of orange fire. An aura of warm light and embers around her arms. "
        "Hot wind: her red curls and the long ivory coat tails with scarlet lining whip out to the right in large clear shapes. Her hair is real hair and her coat real cloth, nothing of her burns, no wings. "
        "Light: warm orange from the blade on face and chest, cool violet shadows on the far side, a crisp bright rim light. Background: simple dark teal and violet dusk with fast diagonal streaks of wind, no buildings, much darker than she is. The lowest sixth of the picture holds nothing important.") + END),
    "showcase_super_7": (["art-src/units/u01/still/showcase_super_3/level-0-1/generated.png", SQUARE], (
        "Make a square picture. Picture 1 is a finished painting. Paint it again with the same composition, pose, camera, flames, light, colors and manner. Picture 2 shows who the woman is. Only these faults are mended: "
        "1. The large open hand toward us at the lower left has exactly five slender fingers: a thumb at its right side and four long fingers, graceful and natural, with the same golden cracks. "
        "2. Her head is bowed a little toward us, so that we see her whole face from the front and not her chin from below: the fine beautiful face of picture 2 with freckles and strong brows, blazing green eyes, a calm merciless hint of a smile, slightly larger than now. "
        "3. The black and gold shoulder plate sits on the other shoulder, on the raised sword arm at the right; the shoulder of the reaching arm has only the ivory coat with gold edges. "
        "4. Her legs are both clearly visible, long and slender, one stretched, one bent. 5. Exactly eleven slender black burning towers stand in the ring below. "
        "She is tall, slim and feminine. Everything else stays. One person only, one sword only, no writing, no frame.")),
}

# After the blind judge: the final form again, quieter around face and blade.
BETTER = {
    "showcase_super_8": (["art-src/units/u01/still/showcase_super_7/level-0-1/generated.png", "art-src/units/u01/still/showcase_true_3/level-0-1/generated.png"], (
        "Make a square picture. Picture 1 is a finished painting. Paint it again: the same fall out of the sky, the same pose, camera, clothes, colors, light and manner, the same hand with glowing golden cracks, the ring of eleven slender black burning towers below, the black sky that breaks like a mirror. Picture 2 shows the same woman's face and freckles. Only these things are better: "
        "1. The whole sword is inside the picture, from the pommel to the sharp point, with dark sky around the point. Her raised hand at the upper right holds it nearly level above her head, the blade runs to the left and ends clearly before the left edge. It is ONE clean, straight, broad blade shape of solid white light with a sharp outline and a narrow golden rim, only a few short flames at its edge, nothing covers it. "
        "2. The fire behind her is calmer by a third: fewer and larger ribbons of burning cloth and hair in long clear curves, deeper red and orange, much less white and yellow in them, dark sky between them. Directly around her face and along the blade it is dark and quiet, so that face and blade are the first things one sees. "
        "3. Her face is exactly the woman of picture 2: the same fine nose, mouth and strong brows, clearly visible freckles over nose and both cheeks, green eyes that glow, a small daring smile. A few golden cracks on one cheek beside the freckles. "
        "4. She wears flat black boots with golden toe caps and a flat low sole, no high heels at all. "
        "5. The reaching hand is relaxed and alive: five slender fingers in different curves, the index finger a little ahead, the small finger bent, natural joints. "
        "She is tall, slim and feminine, fully clothed. One person only, one sword only, no writing, no frame.")),
    "showcase_super_9": (["art-src/units/u01/still/showcase_super_8/level-0-1/generated.png", "art-src/units/u01/still/showcase_super_7/level-0-1/generated.png"], (
        "Make a square picture. Picture 1 is a finished painting. Paint it again with exactly the same drawing: her face with freckles, smile and cracks, body, clothes, the reaching hand with glowing cracks, flat boots, sky, cracks in the sky, eleven towers, all in the same place. Only the fire is too weak: she must BE fire. Picture 2 shows how her hair and coat burn; take about two thirds of that fire. "
        "1. Her hair: red around the face and at the crown as now, but from the ears on the long strands turn into living flame, orange, then gold, then white hot at the tips, streaming far to the left in long clear curves. "
        "2. Her coat: the two long tails and the ribbons behind her burn. From the gold edges the ivory cloth tears into broad ribbons of scarlet, orange and golden flame that spread like two gigantic wings to both edges of the picture, white hot only at a few edges, with dark sky between the ribbons. Sparks and burning scraps fly off. "
        "3. The sword: the same place, whole inside the picture with its point visible, one clean blade shape, but nearly twice as broad at the guard and tapering to the point like the blade of a great sword, white in the middle, golden toward its sharp edges, with a lively fringe of flames streaming off its upper edge. It does not look like a tube or a lamp. "
        "4. Directly around her face it stays dark and quiet, so that face and blade are seen first. Golden rim light from the fire on shoulders, arms and legs. "
        "One person only, one sword only, no writing, no frame.")),
}

if __name__ == "__main__":
    out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True)
    jobs = [(name, prompt, [KEY], NANO) for name, prompt in PICTURES.items()]
    jobs += [(name, prompt + END, [KEY, FIRST.format(first)], NANO) for name, (first, prompt) in AGAIN.items()]
    jobs += [(name, WHO + BUILD + FORM + IDEAS[idea] + LIGHT + END, [KEY if model == NANO else SQUARE], model) for name, (idea, model) in THIRD.items()]
    jobs += [(name, prompt, pictures, SUN) for name, (pictures, prompt) in {**FOURTH, **BETTER}.items()]
    for name, prompt, pictures, model in jobs:
        if model != NANO and not prompt.startswith("Make a square"): prompt = "Make a square picture. " + prompt
        job = {"kind": "still", "unit": "u01", "name": name, "trial": "still", "prompt": prompt, "references": pictures,
               "model": model, "resolution": "2K", "shape": "1:1" if model == NANO else "auto"}
        (out / f"{name}.json").write_text(json.dumps(job, indent=2) + "\n", encoding="utf-8")
