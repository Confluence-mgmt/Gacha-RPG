"""Writes the job files of Kaeda's showcase paintings. usage: make.py <folder>   Then: tools/art/jobs/run.sh run <file> --send"""
import json
import sys
from pathlib import Path

KEY = "art-src/units/u01/still/key_2b/level-0-1/generated.png"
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

if __name__ == "__main__":
    out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True)
    jobs = [(name, prompt, [KEY]) for name, prompt in PICTURES.items()]
    jobs += [(name, prompt + END, [KEY, FIRST.format(first)]) for name, (first, prompt) in AGAIN.items()]
    for name, prompt, pictures in jobs:
        job = {"kind": "still", "unit": "u01", "name": name, "trial": "still", "prompt": prompt, "references": pictures,
               "model": "google/nano-banana-3/edit", "resolution": "2K", "shape": "1:1"}
        (out / f"{name}.json").write_text(json.dumps(job, indent=2) + "\n", encoding="utf-8")
