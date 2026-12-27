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

# Round two (2026-12-27): the same women as heroes to be wished for. Why: trial.md, "Round two".
HERO = ("Key art of a collectible hero for a Japanese style fantasy role playing game, polished anime illustration: clean flowing line art, smooth luminous cel shading with soft painted gradients, clean saturated colors, crisp bright highlights in eyes, hair and metal. "
        "One adult woman of {age}, clearly grown up, tall and athletic, seven and a half heads tall, whole figure from the hair to the shoes. {face} "
        "{costume} {weapon} {pose} "
        "The figure is turned to the left side of the picture, both hands visible. {main} is the one strong main color. {colors}. Accents of glowing fire orange. "
        "Fine ornament is gathered around the face, the collar and the weapon, all other cloth is smooth, clean and calm in large shapes. "
        "Strong warm key light from above and in front, deep cool shadows, a bright orange rim light along the back, a few drifting embers. Simple smooth background, pale warm grey fading to white. The whole weapon, all cloth and both feet are inside the picture with space around them. One person only, no writing, no frame.")
HEROES = {
    "1b": dict(age="28", face="A beautiful, warm and confident face with large expressive amber eyes, defined lashes, strong brows and a knowing half smile. Radiant brown skin. Glossy black hair cut in a sharp line at the jaw, blown back by the wind, one bright ember orange lock at the front that glows at its tip.",
        costume="She is a master bell founder dressed like a champion: a fitted deep blue long coat, closed to the neck, with a high collar, gold trim and two long split coat tails that stream far out behind her in the wind; a white sash with a gold bell shaped clasp; slim dark trousers; tall blue boots with gold edges. Her whole left arm wears a magnificent scarlet gauntlet of quilted silk and layered gold plates, from a large rounded shoulder plate down to the fingers, the largest shape of her costume. Polished gold ear guards rest around her neck like a jewel.",
        weapon="Her weapon is enormous and magnificent, the iron tongue of a giant sky bell, a two handed war maul as long as she is tall: a thick straight dark steel shaft with a massive smooth round golden bell clapper at its end, larger than her head, solid and heavy like a teardrop with a rounded end. Five broad steel rings sit in a row on the shaft below it, all five visible, and glow from red to white hot.",
        pose="She stands in a wide powerful stance with one hip forward and her back slightly arched, the maul swung up behind her shoulders in a long diagonal across the picture, the scarlet gauntlet gripping the shaft near the glowing rings, the other hand gripping its lower end.",
        main="Scarlet red", colors="Deep royal blue, bright gold and clean white support it"),
    "2b": dict(age="27", face="A beautiful sharp face with large bright green eyes, long lashes, a light dust of freckles and an amused smile with one raised eyebrow. Glowing fair skin. Voluminous copper red curls to the chin, lit like flames at the tips.",
        costume="She wears a splendid long coat of ivory white with a tall collar, gold embroidered edges and a flaming scarlet lining; its long tails stream out behind her in the wind and show the scarlet inside. Under it a tailored high necked jacket of thick scarlet and black cloth with gold clasps, a wide black belt, slim black trousers and tall black boots with gold tips, one ornate gold shoulder plate on the sword arm.",
        weapon="Her weapon is a gigantic two handed greatsword as long as she is tall and as broad as her thigh, still half inside its casting mould: thick pale clay plates with glowing orange cracks cover the lower half of the blade next to the guard, and burst off in floating pieces toward the tip, where the bare blade shines mirror bright and white hot at its edge. Three golden bands hold the clay. The guard is gold.",
        pose="She stands in a proud twisting stance, weight on the back leg, shoulders turned, one hand holds the long hilt low at her hip and the huge blade rises in a long diagonal behind her, the other open hand catches a floating piece of clay.",
        main="Scarlet red", colors="Ivory white, bright gold and black support it"),
    "4b": dict(age="28", face="A beautiful joyful face with high cheekbones, large bright golden eyes, long lashes and a daring grin. Radiant dark brown skin. Glossy black hair in an elegant short cut that sweeps back, small gold earrings.",
        costume="She has the long legs, full height and mature figure of a grown stage acrobat. She wears a majestic violet hooded cape with a gold hem and a flame patterned orange lining, the hood lies back on her shoulders, the cape streams far behind her in the wind in two long points; under it a tailored high necked white jacket of thick cloth with gold buttons and long sleeves, a wide orange sash with a golden buckle, slim violet trousers with one broad golden stripe down the side and tall laced white boots with gold soles.",
        weapon="Her weapon is a grand lamplighter's polearm as long as she is tall: a straight dark lacquered shaft with gold fittings, crowned by a great golden crescent hook that is firmly joined to an ornate lantern head larger than her own head, with five gold shutters standing open like petals around a blazing orange flame.",
        pose="She stands balanced on the front foot in a sweeping stance like a dancer at the end of a turn, the polearm held in both hands in a long diagonal across the picture, the burning lantern high behind her.",
        main="Royal violet", colors="Fire orange, bright gold and clean white support it"),
    "5b": dict(age="30", face="A beautiful regal face with high cheekbones, full lips, large glowing amber eyes with heavy lids, long lashes and a proud calm look. Radiant deep brown skin. Long black locs with gold rings, tied high, swinging out behind her in the wind.",
        costume="She is a temple dancer and warrior in full splendor: a tailored long sleeved jacket of thick crimson cloth that closes at the neck, with a layered gold collar and one golden shoulder plate; very wide flowing saffron silk trousers gathered at the ankle; a broad violet sash whose two long ends stream far out behind her like ribbons of flame; golden bracers and elegant pointed golden shoes with closed toes.",
        weapon="Her weapon is a colossal round golden battle gong, a full disc as wide as from her shoulder to her feet, much larger than her body, held like a giant throwing shield by a grip at its center back. Its rim is a sharp polished blade with five deep notches, and rings of glowing fire run outward over its hammered face.",
        pose="She stands in a strong wide dancer's stance, front knee bent, back leg long, the colossal gong held upright beside and behind her by one straight arm so that her whole body and face are free in front of it, the other hand stretched forward with open fingers.",
        main="Saffron gold", colors="Crimson red, violet and white hot orange support it"),
}

# Round two, second part (2026-12-27): classic fantasy heroes in an anime look, for the taste of the person. a: fighter, b: tank, c: healer, d: witch.
ANIME = ("Japanese anime character art for a fantasy hero collecting game, 2D hand drawn cel animation look: crisp thin dark ink lines that taper, flat colors with hard edged cel shading in two or three steps, sharp white highlights, no airbrush, no realistic skin, no 3D rendering. "
         "An anime face: large bright eyes with layered irises and white highlights, small simple nose, small mouth, sharp chin. {who}, {age} years old, clearly an adult, slim and tall with long legs, seven and a half heads tall. "
         "{looks} {costume} {weapon} {pose} "
         "Dark elegant fantasy clothing, matte leather, dark steel and heavy cloth, practical boots, with few bright metal parts. {colors}. "
         "The body is turned to the left side of the picture. Whole figure from hair to boots with the whole weapon inside the picture, both hands visible. {aura} "
         "Plain very light grey background. One person only, no writing, no frame.")
CLASSICS = {
    "a": dict(who="A cool young swordswoman of fire", age="24",
        looks="Wild raven black hair to the shoulder blades in long pointed strands, whipped to one side by the wind, the undersides glowing ember orange. Narrowed amber eyes and a cold, daring half smile.",
        costume="A long black battle coat with a tall stiff collar and a ragged crimson lining, open below the waist and streaming behind her in torn points; under it a high necked black tunic with crossed belts, black trousers and knee high armored boots. One dark steel pauldron with three overlapping spikes and a clawed gauntlet on her sword arm only.",
        weapon="A huge two handed greatsword as long as her body, sealed in a jagged shell of black stone; the shell is splitting open along glowing crimson cracks, a few shards float off, and a bright steel edge shows underneath. A normal two handed leather grip ends in a plain pommel just below her hands.",
        pose="A low twisting stance seen slightly from below: hips to the left, shoulders turned back, the sword drawn behind her in both hands with the blade pointing up to the upper right, one knee bent.",
        colors="Black and crimson with ember orange light", aura="Ribbons of sharp stylized flame curl around the blade and her feet."),
    "b": dict(who="A proud young knight, a man who shields the others", age="25",
        looks="Short tousled dark brown hair with sharp uneven strands over the forehead, one strand between the eyes, a thin scar across the bridge of the nose. Steady deep green eyes and a calm, defiant look.",
        costume="Heavy angular armor of nearly black steel with bronze edges, worn over dark cloth: a high gorget, one very large layered shoulder guard on the shield arm and a small one on the other, narrow waist, long armored skirt plates, pointed greaves. A tattered moss green half cape hangs from the right shoulder and blows behind him. No helmet, the face is free.",
        weapon="A gigantic tower shield almost as tall as he is, built like a castle gate: dark iron bound planks with thick studs, a barred window slit and a great ring in the middle, the lower edge cut into teeth that bite into the ground. In the other hand a short heavy flanged mace held low.",
        pose="A braced wide stance, body turned behind the shield, the shield planted at the left in front of him at an angle so that his face, chest and both legs can be seen, the mace drawn back at the right.",
        colors="Black steel and bronze with moss green light", aura="Broken slabs of stone hang in the air around the shield with a green glow in their cracks."),
    "c": dict(who="A gentle young healer of light, a woman", age="24",
        looks="Very long flowing honey blond hair to the knees in soft waves and fine strands, a thin braid around the crown of the head, lifted by the wind. Large kind sky blue eyes, a quiet tender smile.",
        costume="A layered long robe of ivory cloth under a midnight blue mantle with a high collar, wide pointed sleeves, a narrow belt with a hanging prayer cord, a long split hem that shows dark blue under layers and laced boots; closed to the neck, thin gold lines at the edges only.",
        weapon="A tall slender staff longer than her body: dark wood, crowned by an open golden ring in which one small silver bell floats free, with thin light rays standing off the ring like a half opened wing.",
        pose="She steps forward on the tips of her boots with a soft turn of the waist, the staff upright in her right hand, the left hand stretched out to the left with open palm, hair and robe swinging in one long curve.",
        colors="Ivory and midnight blue with pale golden light", aura="Thin circles of golden light and small feathers of light float around her open hand."),
    "d": dict(who="A sly young witch of darkness, a woman", age="26",
        looks="Long straight black hair with a dark teal sheen, blunt bangs, two thin silver strands at the front, ends cut in points. Half closed bright magenta eyes and a sly crooked smile.",
        costume="A very large black witch hat with a bent tip and a wide torn brim, held by a silver crescent pin; a long dark dress closed to the throat with a high lace collar, long sleeves that widen at the wrist, a laced waist, a long skirt in uneven pointed layers of black and deep violet to the ankle, narrow laced boots.",
        weapon="A scythe as long as her body: a crooked black wooden shaft like a branch, a long thin crescent blade of dark silver, and a small iron lantern grown into the joint, with a cold magenta flame in it.",
        pose="She leans back in an elegant curve with one hip to the left, the scythe resting across her shoulders behind the neck, She has exactly two arms: the far arm is bent over the shaft and holds it, the near arm is raised beside her face with one crooked finger, and a small flame floats above that finger.",
        colors="Black and deep violet with cold magenta light", aura="Three small magenta flames with sharp stylized shapes circle around her."),
}

# The person wants the knight with "a way cooler mace, bigger" (27 December): an edit of our own key_b.
MACE = ("Picture 1 shows a knight with a gate shield and a small mace. Draw the same picture again with one change: the small mace is gone, and in its place he carries one colossal war mace. "
        "Everything else stays exactly as in picture 1: his face, dark brown hair, scar, green eyes, black armor with bronze and gold edges, torn green cape, wide stance, and the gate shield with its rocks and green glow at the left. The same Japanese anime drawing style with crisp ink lines and hard cel shading. The same plain light grey background. "
        "The war mace is as long as he is tall. Its thick black iron shaft with gold rings lies over his shoulder at the right side of the picture. His one hand on that side is raised in front of that shoulder and grips the shaft firmly, all fingers around it, the elbow bent; the shaft ends in a gold pommel just below that hand. "
        "The shaft goes up behind the shoulder to the upper right, and there, high above and beside his head and well away from it, is the gigantic mace head: wider and higher than his whole chest, a block of rough dark stone held in a black iron cage with two heavy gold bands and six massive pointed flanges. The stone is cracked open, and the same bright green light as at the shield glows in the cracks. Five small rocks float around the mace head. "
        "It looks immensely heavy and magnificent. The mace does not touch or overlap the shield. There is exactly one mace and one shield, he has exactly two arms and two hands. The picture is wider than picture 1, with free space at the right and above, so that the whole knight, the whole shield and the whole mace are inside it. No writing.")

# After that the person wanted the tank "way buffer, a big Viking-looking guy". A new picture from words in the manner of 2b.
GIANT = ("Key art of a collectible hero for a Japanese style fantasy role playing game, polished anime illustration: clean flowing dark line art, sharp cel shading with hard edged shadows and a few soft gradients, clean saturated colors, crisp bright highlights in eyes, hair and metal, an anime face. "
         "A giant of a man, 35 years old, a northern warrior who shields the others. He is enormously broad and muscular, twice as wide as an ordinary man: a mountain of a body with a bull neck, massive round shoulders, a huge deep chest, bare arms as thick as tree trunks with old scars, big fists, thick strong legs planted wide like pillars. His head is small against his shoulders. Seven heads tall. "
         "Wild long ash blond hair blown back by the wind, a big full beard in two thick braids with gold rings, heavy brows, bright green eyes, a proud fearless grin. "
         "A thick dark fur mantle lies around his neck, over it on one shoulder a single heavy black iron shoulder plate with gold edges; a dark leather harness crosses his chest and leaves only part of it open; a very broad belt with a gold buckle, black iron bracers with gold edges, heavy dark trousers, a torn moss green waist cloth and a long torn moss green cloak that streams behind him, fur topped iron boots. "
         "In his one hand at the right side of the picture he carries a colossal war mace as if it weighed nothing: the arm is bent, the fist closed firmly around the thick black iron shaft in front of his shoulder, the shaft rests on that shoulder and goes up behind it to the upper right. The mace is as long as he is tall. Its gigantic round head stands high above and beside his head, wider than a man's chest: rough dark stone in a black iron cage, two heavy gold bands, eight massive pointed flanges all around, the stone cracked open with bright green light glowing in the cracks. Small rocks float around the mace head. "
         "His other hand, at the left side of the picture, holds the top edge of a thick iron bound shield like a small castle gate, only as high as his hip, that stands on the ground beside his leg; it covers neither his body nor his legs. "
         "Exactly two arms, two hands, one mace and one shield; mace and shield are far apart. His face and chest are turned a little to the left. "
         "Black iron and moss green with gold accents and bright green light of the earth: a green rim light along his back, a few rocks and glowing green sparks rising around his feet. Large calm shapes, fine ornament only at the shoulder plate, the belt and the mace. Strong warm key light from above and in front, deep cool shadows. Simple smooth background, pale warm grey fading to white. "
         "Seen slightly from below. The whole figure from hair to boots and the whole mace are inside the picture with free space around them. No helmet, no horns, no lightning, no axe, no hammer, no writing, no frame, one person only.")

# The giant with the weapon of key_b2, which the coordinator chose.
GIANT_MACE = ("Picture 1 shows a giant bearded warrior. Picture 2 shows another man with a war mace. Draw picture 1 again with one change: the round spiked ball on his shaft is replaced by the mace head of picture 2. Take nothing else from picture 2. "
              "The mace head: a thick barrel of rough grey stone blocks with two gold bands with rivets, a black iron crown of short pointed flanges at both ends, a long iron spike in the middle of each crown, and more iron spikes standing out of the stone all the way round between the bands, so that it is a mace with spikes in every direction and not a hammer with flat faces. A star shaped crack in the middle of the stone glows bright green. Small rocks float around it. "
              "It is gigantic, a little larger than the ball in picture 1: wider than his chest, high above and beside his head. The shaft stays where it is, thick black iron with gold rings, held firmly by the same hand. "
              "Everything else stays exactly as in picture 1: his face, braided beard, blond hair, scars, huge muscles, fur, shoulder plate, belt, green cloth, boots, the small gate shield under his other hand, the pose, the green light, the background and the anime drawing style with crisp dark lines and hard cel shading. "
              "He has exactly two arms and two hands, there is one mace and one shield. The whole mace with all spikes is inside the picture with free space around it. No writing.")

# The person's decision: this man, no weapon, a fist and one massive shield. No door in it, nothing blue, no ram.
WALL = ("Picture 1 shows a giant bearded warrior. Draw the same man again: exactly the same face, proud grin, long ash blond hair, beard with two braids and gold rings, black fur, black iron shoulder plate, harness, belt, bracers, torn moss green cloth, fur topped boots, enormous scarred muscles, green rim light, and the same anime drawing style with crisp dark lines and hard cel shading. Two things change. "
        "First, he has no weapon at all: the mace is gone, no shaft, no ball. His arm at the right side of the picture is drawn back and bent, the fist raised to the height of his shoulder, ready to punch: a huge clenched fist, larger than his face, in a heavy black iron gauntlet with gold edges. Cracks of bright green light run over the gauntlet and small rocks float around the fist. "
        "Second, the small shield is gone, and in its place stands one colossal shield, the largest thing in the picture: it reaches from the ground up to his chin, it is wider than his whole body and as thick as a fortress wall. It is planted in the ground at the left side of the picture beside and slightly in front of him, turned a little so that its broad front and its thick edge are seen; it covers his arm and leg on that side, but his face, his chest, his raised fist and his other leg stay free. His other hand lies firmly on its upper rim. "
        "The shield is a slab of living rock, rough dark grey stone, framed in thick black iron with heavy rivets; its upper edge has square battlements like a castle wall, two broad gold bands run across it, a round plain gold boss sits in the middle, and glowing bright green cracks spread from the boss over the stone. Moss grows in the corners. There is no door, no window, no face and no animal on it. "
        "The ground is split open where the shield stands, with green light in the cracks and rocks flying up. "
        "He stands wide and heavy like a mountain. Exactly two arms and two hands. The picture is wider than picture 1; the whole man, the whole shield and the whole fist are inside it with free space around. Simple smooth background, pale warm grey fading to white. No blue, no ice, no tattoos, no horns, no writing.")

BANDS = ("Picture 1 shows a giant warrior with a colossal shield. Draw exactly the same picture again with one small change on the shield: the two crossing gold bands and the round gold boss are gone. Instead two broad level gold bands with rivets run straight across the shield from its left iron frame to its right iron frame, one in the upper third and one in the lower third, both parallel. There is no band from top to bottom and nothing that looks like a cross. Between the bands is plain dark cracked rock, and the bright green cracks spread from its middle. "
         "Everything else stays exactly as it is: the man, his face, beard, fur, fist, clothes, the pose, the iron frame with battlements, the moss, the split ground, the rocks, the light, the background and the drawing style. No writing.")

# The first ten (rulings R69 to R71): who has no key art yet, in the manner of 2b.
TEN = ("Key art of a collectible hero for a Japanese style fantasy role playing game, polished anime illustration: clean flowing dark line art, sharp cel shading with a few soft painted gradients, clean saturated colors, crisp bright highlights in eyes, hair and metal, an anime face. "
       "{who} {looks} {costume} {weapon} {pose} "
       "{colors} Fine gold ornament only around the collar, the belt and the weapon, all other cloth in large calm shapes. {aura} "
       "Strong warm key light from above and in front, deep cool shadows, a bright rim light along the back. Simple smooth background, pale warm grey fading to white. "
       "Seen slightly from below, turned to the left side of the picture. Exactly two arms and two hands with whole fingers, one weapon only. The whole figure from hair to boots and the whole weapon are inside the picture with free space around them. No writing, no frame, one person only.")
FIRST_TEN = {
    "u02": dict(who="A calm, mysterious young woman of the water, 25 years old, slender and tall, seven and a half heads tall.",
        looks="Long wavy violet hair that floats as if under water, large calm silver blue eyes, a quiet knowing smile, a feminine elegant face.",
        costume="A deep purple hooded cape with gold edges and a pale blue lining, the hood loosely up, the huge cape floating and spreading behind her in long waves like a sea animal; under it a closed high collared dress in dark indigo with gold clasps, a wide belt, a long skirt open at the side over dark leggings, tall boots.",
        weapon="A tall staff, longer than she is, of dark twisted driftwood with gold rings; at its top hangs a huge lantern of gold and glass, larger than her head and shoulders together, in which a cold blue white light of water swirls like a small ocean.",
        pose="She floats just above the ground, one knee bent, the staff upright in one hand, the other hand open and stretched out low to the left, and three streams of blue white light and water flow from it.",
        colors="Deep purple and indigo with cold blue white light.", aura="Drops of water and small bubbles of light hang in the air. No fire, nothing orange."),
    "u04": dict(who="A broad beast man who breaks walls, 30 years old, very muscular with enormous shoulders and arms and a lean waist, seven heads tall, a proud masculine anime face.",
        looks="A wild rust red mane of hair to his shoulders with two pointed lion ears of the same color, clean shaven, sharp golden eyes, a fierce grin with one fang, dark stripes on his forearms, a lion tail with a dark tip.",
        costume="Bronze armor: a heavy bronze collar plate and layered bronze shoulder plates with gold edges, broad bronze bracers, a rust red sleeveless coat with torn tails, a very broad belt, dark trousers, bronze plated boots.",
        weapon="A colossal two handed maul, as long as he is tall: a thick black iron shaft and a gigantic square head of cracked dark stone in a bronze cage, wider than his chest, with glowing amber cracks.",
        pose="He leaps into a mighty swing with his legs wide apart, the maul raised high over his shoulder in both hands, its head up behind him at the upper right, the body wound up like a spring.",
        colors="Bronze and rust red with amber light of the earth.", aura="The ground below him is split open, slabs of rock and amber sparks fly up. No shield, no beard."),
    "u08": dict(who="A cunning young man who curses his enemies with fire, 27 years old, tall, lean and athletic with defined muscles, seven and a half heads tall, a handsome masculine anime face with a sharp jaw.",
        looks="Swept back jet black hair with burning orange tips and one loose strand, narrow crimson eyes, a sly crooked grin, small gold earrings, glowing ember tattoo lines on chest and neck.",
        costume="A long dark red coat with a high collar and gold edges, worn half open over his bare chest, one sleeve torn off, a black sash, black trousers with gold side seams, pointed boots, fingerless black gloves.",
        weapon="A very long heavy black iron chain that whirls around his whole body in one great spiral; on it hang six burning iron seals, round plates each as large as a dinner plate with a simple raised spiral and red hot rims.",
        pose="A relaxed, dangerous stance leaning back with crossed legs like a dancer, one arm stretched out to the left with the end of the chain wound around the wrist and the palm open, the other hand holding the chain high behind his head.",
        colors="Dark red and black with orange embers.", aura="Trails of fire follow the seals, ash and embers drift around him."),
    "u10": dict(who="A dangerous hunter from the ice sea, 28 years old, wiry and strong with hard lean muscles, seven and a half heads tall, a masculine anime face.",
        looks="Wild spiky teal hair, a long scar over one eye, pale ice blue eyes, a hungry predatory grin, stubble on the chin.",
        costume="A torn dark sealskin coat with a thick white fur collar, open over a tight dark leather vest with crossed straps, one bare scarred arm with a steel bracer, a belt with gold buckle and carved bone hooks, dark trousers, heavy fur boots.",
        weapon="A giant harpoon glaive, clearly longer than his body: a dark steel shaft with gold rings and an enormous curved blade of pale blue steel with three backward hooks, as long as his arm and as wide as his chest; a chain runs from the shaft end around his arm.",
        pose="A deep crouch like a beast before the leap, one hand touching the ground, the glaive swept back behind him in the other hand, its blade up at the upper right, eyes fixed on the prey at the left.",
        colors="Dark steel blue and teal with white fur.", aura="Splinters of ice and a spray of sea water burst up around his feet, with cold blue light."),
    "u14": dict(who="A noble commander, 32 years old, very tall with broad shoulders, upright and athletic, eight heads tall, a handsome masculine anime face with a strong jaw.",
        looks="Long straight silver blond hair that flows in the wind, calm golden eyes, a confident slight smile.",
        costume="A long open officer's coat, white outside and night blue inside, with gold edges, a high collar and gold shoulder pieces, over a night blue uniform with gold clasps, a broad sash, white gloves, high dark boots.",
        weapon="Behind his back turns a gigantic floating golden sundial ring, wider than his arm span, with twelve plain marks and one long shadow of light; in one hand he holds a pointer spear longer than his body, a slender golden shaft with a long blade shaped like the hand of a clock.",
        pose="He stands proud with his legs apart, one arm raised high with an open hand to give the command, the spear lowered at his other side with its blade to the lower left, coat and hair streaming to the right.",
        colors="White and night blue with gold and warm sun light.", aura="Rays of warm light and thin circles of gold dust turn slowly around him. No crown, no stars, no scepter, no wings."),
}
RED = ("Picture 1 shows a swordswoman with a burning great sword. Draw exactly the same picture again with one change: all fire is gone. No flames, no fire around the blade, at her feet or in the air, nothing burning, no orange. "
       "The stone shell on the sword is gone too. The great sword is now one naked blade of very dark, almost black steel, a little wider than her chest and just as long as before, with a jagged thin edge that shines blood red. Thin smooth threads of dark red light rise from the clawed gauntlet on her sword arm and are drawn into the edge of the blade, as if the sword drinks from her. "
       "The undersides of her hair glow dark crimson instead of orange and her eyes are crimson. A faint dark red mist lies low around her boots. Everything else stays exactly the same: her face, black hair, black coat with crimson lining, spiked shoulder plate, gauntlet, belts, boots, pose, the plain light background and the anime drawing style with crisp ink lines and hard cel shading. She has exactly two arms and holds one sword with both hands. No writing.")

HEALER = ("Picture 1 shows a gentle healer with a staff. Draw exactly the same picture again with two changes. "
          "First, the picture has a mistake: she has three hands, and two come out of the same sleeve at the left. The open hand with the palm up at the left is gone, its wrist and fingers are gone, and the wide sleeve closes there in a clean fold. The other hand of that arm holds the staff as before. Her second arm, at the right side of the picture, is bent, and that hand is held open in front of her at the height of her waist with the palm up; the golden ring of light and the small light feathers float above that palm. So she has exactly two arms and two hands. "
          "Second, the small ring with the tiny bell at the top of the staff is gone. In its place hangs one great golden bell, as large as her upper body, from a curved golden crook, with two broad folded wings of gold on its shoulders; warm light falls from its mouth. "
          "Everything else stays exactly the same: her face, blue eyes, smile, very long blond hair with the braid, blue mantle, ivory dress, belt, boots, the walking pose, the plain light background and the anime drawing style with crisp ink lines and hard cel shading. The whole staff and bell are inside the picture. No writing.")

# No bells in the game (ruling R74).
CRYSTAL = ("Picture 1 shows a gentle healer with a staff. Draw exactly the same picture again with one change: the golden bell and its golden crook at the top of the staff are gone. In their place a great crystal of light floats above the end of the staff: a tall many faceted golden white crystal, pointed at both ends, as large as her head and shoulders together, "
           "between two large golden wings that rise from a gold setting at the end of the shaft, half opened to both sides. The crystal glows warmly from inside, and soft warm rays fall down from it. There is no bell, no ring and no hook anywhere. "
           "Everything else stays exactly the same: her face, blue eyes, smile, very long blond hair with the braid, blue mantle, ivory dress, belt, boots, the walking pose, one hand on the staff, the other open with the ring of light above it, exactly two arms and two hands, the plain light background and the anime drawing style with crisp ink lines and hard cel shading. The whole staff with crystal and wings is inside the picture. No writing.")

# Two more finishes of the same still for ruling R67: as coarse as the reference, and smooth without a grid.
COARSE = ("Picture 1 is a small battle figure in pixel art. Picture 2 is the same figure in much larger square pixels, made by shrinking, so it is muddy. Redraw picture 2 clean, the way an experienced pixel artist draws a figure only 62 square pixels high by hand: "
          "exactly the size, place, pose, proportions and pixel size of picture 2, a picture of 128 by 128 large flat squares, all of one size on one grid, hard edges, no blur, no half pixels, at most 24 colors, a dark outline, few clear shapes. "
          "Face, green eyes, smile, red hair, white coat with gold edges, scarlet jacket, black trousers and the very broad sword in its cracked clay shell can still be told at this size; small ornament is left out. One flat pure blue background, no shadow, no glow, no writing.")
SMOOTH = ("Picture 1 is a small battle figure in pixel art. Picture 2 is the key art of the same woman. Draw the battle figure of picture 1 as a smooth clean anime illustration without any pixels: exactly the same size, place in the picture, pose, large head, short body, broad sword and outline as in picture 1, "
          "but with fine smooth dark ink lines, soft edges and crisp cel shading in the drawing style of picture 2. The same face, green eyes, daring smile and clothes. No square pixels, no steps at the edges. One flat pure blue background without ground, shadow or gradient, no glow, no fire, no loose pieces, no writing.")

# How the battle still and the poses speak of a design of round two: only what differs from round one.
IN_BATTLE = {
    "2b": dict(weapon="the great sword, one broad straight blade of bright steel with a short black two handed grip, a gold guard and a small gold pommel; a thick cracked shell of pale clay with orange cracks and two gold bands sits on the lower two thirds of the blade, the last third is bare steel with a pointed tip",
               end="the bare steel tip", never="two swords, a curved sword, a staff, a spear, a pole that goes on below the hands, or a sword with loose pieces around it", screen="blue",
               keep="Keep these marks: short to middle long curly copper red hair, green eyes, daring smile, ivory white long coat with gold edges and a standing collar, scarlet lining that shows in the two coat tails behind her, one dark and gold shoulder plate, scarlet jacket with gold clasps, black belt, black trousers, black boots with gold tips. "
                    "The sword is colossal: as long as she is tall from pommel to tip and nearly as broad as her chest, the clay shell is clearly seen on both sides of her head; the grip and pommel together are only half as long as her head is high. Nothing floats in the air: no loose pieces of clay, no embers. The cracks are only drawn lines of flat orange. "),
}

REFINE = ("Picture 1 is the chosen design. Keep this woman exactly: face, hair, body, clothes, weapon and colors. The only change: {change} "
          "The whole figure and the whole weapon stay inside the picture. No glow, no writing.")

BATTLE = ("Picture 1 shows a woman and her weapon. Picture 2 is the battle figure of this woman, nearly finished: size, proportions, place in the picture, pose, face, green eyes, size of the square pixels and the very broad sword are right and stay. Only the sword was pasted in roughly, and hand, guard and collar are untidy there. Draw the same woman as a small battle figure in true pixel art: the same face, hair, clothes, weapon and colors as in picture 1, in exactly the size, proportions and place of picture 2, every pixel redrawn clean and sharp by hand. "
          "She is about two and three quarter heads tall, so the head is large and hands and weapon are a little larger than life. Strict side view, she faces the left side of the picture. She stands with soft knees, feet a shoulder width apart, both soles flat on one ground line, the front foot to the left. "
          "She holds {weapon}. It rests on her shoulder, one hand on it in front of the chest, {end} up behind her at the upper right. {keep}"
          "The whole figure is only 104 square pixels high from the soles to the top of the hair: the picture is a grid of 256 by 256 large flat squares, all of one size, hard edges, no blur, no half pixels, at most 40 colors. Small folds, seams, ornament and buttons are left out or become a few clear shapes: at this size an eye is four pixels wide. "
          "Dark colored outline, three steps of shading, light from above and slightly in front. The figure stands in the lower middle and is small: she takes up only two fifths of the height of the picture, with much free space above and on both sides. "
          "One flat pure {screen} background without ground, shadow or gradient. No glow, no fire, no slash, no writing.")

TANK = ("Picture 1 shows a giant warrior and his shield. Picture 2 is a rough plan of blocks for his battle figure: it only says how tall and broad he is, how large head, fist and shield are and where they stand. Picture 3 is a finished battle figure of the same game: it shows the finish, the size of the square pixels, the dark outline, the three steps of shading and how a face is drawn. Take nothing else from picture 3. "
        "Draw the giant of picture 1 as such a battle figure in true pixel art: the same face with long blond hair, full beard with two braids, bare broad chest with leather strap, black fur collar, black iron shoulder plate and gauntlet, wide belt, torn green cloth, fur boots, and the same shield of rock and black iron with battlements, two gold bands, moss and green cracks. "
        "He is a mountain of a man: enormous shoulders, arms as thick as a waist, a huge chest, heavy legs. He stands exactly in the size, proportions and place of picture 2: 146 square pixels from the soles to the top of the hair, the head only 42 of them. "
        "Side view turned a little to us, he and his face look to the left side of the picture. The shield stands in front of him at the left, held by the strap behind it with the arm that is hidden by it, its lower tip on the ground, its top as high as his mouth. The other hand is empty, a big closed iron fist beside his hip, ready to punch. Exactly two arms and two hands. Knees a little bent, feet wide apart, both soles flat on one ground line. A calm sure smile in the beard. "
        "The picture is a grid of 256 by 256 large flat squares, all of one size, hard edges, no blur, no half pixels, at most 40 colors. Small folds, stones and ornament become a few clear shapes: an eye is four pixels wide. Light from above and slightly in front. The green cracks are only drawn lines of flat green. "
        "One flat pure blue background as in picture 2, without ground, shadow or gradient. No loose stones, no glow, no writing, no weapon.")

# The other eight as battle figures: key art, plan of blocks (guide/heroes_guide.py), u01's still for the finish only.
FIGURE = ("Picture 1 shows {who}. Picture 2 is a rough plan of blocks for the battle figure of this person: it only says how tall and broad the figure is, how large head and hands are, the stance, and where the weapon is. Picture 3 is a finished battle figure of the same game: it shows the finish, the size of the square pixels, the dark outline, the three steps of shading and how a face is drawn. Take nothing else from picture 3. "
          "Draw the person of picture 1 as such a battle figure in true pixel art, with the same face, hair, clothes, weapon and colors as in picture 1: {marks} "
          "The figure stands exactly in the size, proportions and place of picture 2: {rows} square pixels from the soles to the top of the {crown}, the head alone {head} of them, so it is a chunky figure with a big head, not a slim one. "
          "Side view turned a little to us: face, eyes and body look to the left side of the picture. {pose} Exactly two arms and two hands, each hand clearly seen, closed fingers around what it holds. Both soles flat on one ground line, the front foot at the left. "
          "The picture is a grid of 256 by 256 large flat squares, all of one size, hard edges, no blur, no half pixels, at most 40 colors. Small folds, seams and ornament become a few clear shapes: an eye is four pixels wide, with a bright color. A dark outline of one pixel runs around the whole figure. Light from above and slightly in front. "
          "One flat pure {screen} background as in picture 2, without ground, shadow or gradient. Nothing floats in the air: no water, no sparks, no flames, no smoke, no rays, no glow, no writing.")
FIGURES = {
    "u02": dict(art="u02", rows=104, crown="hood", head=38, screen="green", who="a young sorceress with violet hair and a hooded cape", marks="long light violet hair, light eyes, deep violet hood and cape with thin gold edges and a pale blue lining that is clearly seen, violet tunic, dark tights and boots.",
                pose="She stands calm and proud. Her front hand holds the staff of dark driftwood upright in front of her at the left; it is longer than she is tall, its foot stands on the ground, its top bends to the left and carries one great gold lantern with pale blue water inside, as large as her head. The other hand hangs open at her side. The cape opens behind her to the right."),
    "u03": dict(art="u03", rows=104, crown="hair", head=38, screen="blue", who="a dark swordswoman with a black great sword", marks="long wild black hair with a few dark red strands, pale face, bright red eyes, long torn black coat with a clearly seen scarlet lining, high red collar, one steel shoulder plate, steel knee plates, black boots. Draw black cloth in dark cool grey tones, so that arms, legs and coat are told apart.",
                pose="She stands wide and low, ready to swing. Both hands hold the grip of the great sword beside her hip. The sword is as long as she is tall, the blade as broad as her chest, black steel with one dark red edge: it points back to the right, away from the enemy, and slopes down so that its tip is low behind her. One thin flat red cord winds from her forearm around the grip."),
    "u04": dict(art="u04", rows=125, crown="hair", head=42, screen="blue", who="a mighty lion man with a giant hammer", marks="a wild red mane, two lion ears, a man's face with amber eyes and a wide fighting grin with fangs, tanned bare arms with thick muscles, bronze breast and shoulder plate, red sleeveless tunic, wide gold belt, dark trousers, bronze boots, a lion tail with a red tuft.",
                pose="He is broad and heavy, much larger than other heroes. He stands wide. Both hands hold the long black shaft over his shoulder: the front hand low at the left, the other hand high beside his head at the right. The hammer head is behind him at the upper right, a block of dark stone with bronze bands and orange cracks, larger than his own head. The cracks are only drawn lines of flat orange."),
    "u05": dict(art="u05b", rows=104, crown="hair", head=38, screen="green", who="a gentle healer with a winged crystal staff", marks="long blond hair with a braided crown, one thick strand falling behind her, blue eyes, soft smile, deep blue mantle with gold edges, long white dress, gold belt, brown boots.",
                pose="Her rear hand at the right holds the staff upright; it is much longer than she is tall, its foot stands on the ground. On its top sits one large pale yellow crystal, held in a gold socket, with two gold wings spread to both sides, together as wide as her shoulders. The front hand is stretched open to the left, palm up, as if she gives something. There is no bell anywhere."),
    "u08": dict(art="u08", rows=104, crown="hair", head=38, screen="blue", who="a sly young man with a chain of seals", marks="short black hair swept back with a few orange tips, orange red eyes, crooked smile, red tattoo lines on the neck and the bare chest, long open red coat with black collar and gold edges, black sash, black trousers, black gloves and boots.",
                pose="He stands with soft knees, sure of himself. One long steel chain runs from his front hand at the left, down and around in front of his shins and up at the right into his raised rear hand. On the chain hang exactly five round dark clay seals, each half as large as his head. On every seal is one plain rune of two or three short straight orange strokes, like cuts of a knife: no spirals, no rings, no curls, no eye."),
    "u10": dict(art="u10", rows=110, crown="hair", head=38, screen="magenta", who="a wiry sea hunter with a harpoon glaive", marks="wild teal hair swept back, icy blue eyes, bared teeth in a hungry grin, a scar on the face and scars on bare muscular arms, thick pale fur collar, dark leather vest, torn slate blue coat, belts, dark trousers with pale fur at the knees, heavy boots.",
                pose="He stands wide with bent knees and leans forward like a hunter before the throw. Both hands hold the long steel shaft across his body: the rear hand high at the right behind his shoulder, the front hand low at his hip. At the lower left end is one huge curved ice blue blade with one barb, longer than his head is high, pointing at the enemy. The upper right end of the shaft is a plain round cap: no hook, no second blade there."),
    "u14": dict(art="u14", rows=110, crown="hair", head=38, screen="green", who="a noble commander in white with a golden spear", marks="long pale silver blond hair, calm face, light golden eyes, long white coat with gold shoulder pieces and gold edges, navy uniform with gold clasps, white gloves, navy trousers and boots.",
                pose="He stands upright and tall. His rear hand at the right holds a golden spear upright, its foot on the ground; it is much longer than he is tall, with a large leaf shaped blade as long as his head. The front hand is stretched to the left and gives a command. Behind his shoulders he wears one plain golden ring, a sundial with short notches, fastened to his back, as wide as twice his head: no hands of a clock, no numbers."),
    "u15": dict(art="d", rows=104, crown="head without the hat", head=38, screen="yellow", who="a young witch with a scythe", marks="large pointed hat with a small silver moon and a broad light violet band, long black hair with teal and silver strands, bright magenta eyes, sly smile, dress with long torn sleeves, corset, lace boots. So that she is seen on a dark ground her black cloth is painted in middle violet grey, the lining and the ruffles in light violet, and a thin light violet rim lies along hat, shoulders, sleeves and skirt just inside the dark outline.",
                pose="The hat rises 24 square pixels above her head. Her front hand at the left clearly grips the scythe, which stands upright in front of her with its foot on the ground; it is longer than she is tall. At its top the great pale silver violet blade curves to the left and down, as long as half her height. A small black lantern with a flat magenta light hangs right under the blade. The other hand is raised beside her, one finger up."),
}

MEND = ("Picture 1 is a finished battle figure in true pixel art, a grid of 256 by 256 large flat squares.{also} Draw exactly the same picture again: the same face, body, clothes, colors, size, place and pose, every square where it is. Only this is different: {change} "
        "The same square pixel grid, hard edges, no blur, a dark outline of one pixel. The flat {screen} background stays. No glow, no writing.")
MENDS = {
    "u03": dict(key="u03", screen="blue", also=" Picture 2 shows the same woman and her sword as a painting.", change="First, the sword: now it looks like a beam. Make it a real flat great sword blade as in picture 2, seen from its flat side: thin, broad at the guard, tapering in two straight lines to one sharp point, one dark red cutting edge, a narrow groove along the middle, a clear black cross guard. Same length, same direction, tip low at the right. Second, she is clearly a woman, as in picture 2: a softer slimmer face with large red eyes and lashes, a slender waist, narrower shoulders, long wild hair down to the middle of her back."),
    "u05": dict(key="", screen="green", also="", change="the big yellow crystal no longer floats. It moves down until its lower third sits firmly in a gold setting right between the roots of the two wings, where wings and staff meet: crystal, setting, wings and staff are one solid piece without any gap of background between them. And the shoes are two small brown boots with toes that point to the left."),
    "u08": dict(key="", screen="blue", also="", change="First, all five round seals carry the very same simple sign: three short upright straight strokes side by side, not touching, the middle one longer than the other two, in flat orange. No other letters or signs, nothing slanted, no zigzag. Second, the hands are real closed fists in black gloves without fingertips: bare fingers are seen, closed around the chain. Third, the feet are well drawn black boots with a sole, a heel, a buckle and toes that point to the left, in dark grey tones that show their form; the trousers end above them."),
}

# A repair the blind judge asked for in way A: the pose taken is picture 1, her still picture 2. One was sent, then the person refused
# the movement and pose repairs stopped (trial.md).
MEND_POSE = ("Picture 1 is a pose of a battle figure in true pixel art, a grid of 256 by 256 large flat squares. Picture 2 shows the same woman standing. Draw exactly picture 1 again: the same pose, face, hair, clothes, sword, colors, size and place, every square where it is. Only this is different: {change}. "
             "The same square pixel grid, hard edges, no blur, a dark outline of one pixel. The flat magenta background stays. No line, light or slash.")
MEND_POSES = {
    "lift": (1, "the clay shell of the sword right above the gold guard. Now a torn, crumpled piece hangs out below the lower gold band. The shell ends there in one smooth straight edge, as broad as the band, close above the guard, with nothing torn, crumpled or hanging"),
}

# name, frames it is held, what is different from the still. {w} the weapon, {e} its far end.
IDLE = [
    ("settle", 8, "she has breathed out and sinks into her stance. Both knees are clearly bent, so that hips, shoulders and head all sit a little lower, the shoulders are rounded, the chin is down. The two coat tails hang close to her legs and the curls hang straight down. {w} rests on her shoulder. She is as large as in picture 1, her head exactly as large."),
    ("rise", 4, "she begins to breathe in. The knees straighten, the chest lifts, the chin comes up. The coat tails begin to swing out to the right and the curls lift a little at the right. {w} rests on her shoulder. She is as large as in picture 1."),
    ("tap", 7, "she is full of breath and stands tall: legs straight, chest far out, chin up. The coat tails are blown wide to the right, the longest curls stream to the right. The first two fingers of the hand on the weapon are lifted off it. {w} rests on her shoulder. She is as large as in picture 1."),
    ("sink", 5, "she lets the breath go. The knees begin to bend, the shoulders drop. The coat tails swing back to the left, their tips curl forward, the curls fall forward beside her cheek. Mouth, eyebrows and eyes stay exactly as in picture 1: the same daring smile. One hand holds the weapon, exactly as in picture 1. The other arm hangs straight down at her side with an open hand, exactly as in picture 1, far away from the weapon. {w} rests on her shoulder. She is as large as in picture 1."),
]
SKILL = [
    ("lift", 2, "she takes {w} off her shoulder with both hands, the hands one above the other in front of the chest. It points straight up, {e} is above her head. Her weight moves to the back foot at the right, both soles stay on the ground."),
    ("coil", 2, "her body turns away and leans to the right, away from the enemy. Both hands are beside the ear at the right, {w} points to the upper right, {e} is behind her, higher than her head. The front knee is slightly bent."),
    ("wind_up", 3, "the strongest wind-up, held still. The whole body leans far to the right, away from the enemy, the back knee is deeply bent and carries all the weight, the front leg to the left is stretched and only its heel touches the ground. Both hands are behind her head at the right, {w} points down to the lower right behind her back, {e} is behind her at the height of her hip. Her face still looks to the left over the front shoulder."),
    ("strike", 1, "the moment before the hit. She has stepped to the left into a wide stance, the knees bent, the hips are ahead of the shoulders, the back heel is lifted. Both arms are stretched up in front of her forehead, {w} points up and slightly to the left, {e} is high above her and in front of her."),
    ("hit", 4, "the hit, held like a statue. She has thrown her whole weight forward and down. She is as large as in picture 1, her head exactly as large; she only bends. A very deep wide lunge to the left: the hips are nearly as low as the front knee, the front thigh is level with the ground, the upper body leans far forward over it, so the head is low and ahead of the front knee; the front knee is bent over the front foot, the back leg is one straight line to the ground at the right, back, neck and back leg form one slope. Both hands are together close in front of her belt, the elbows slightly bent. The blow has landed: {w} points down to the left like the hand of a clock at eight, it slopes from her hands DOWN to the ground, the guard is the highest part of the sword and {e} is its lowest part and the farthest point at the left, about three quarters of her height in front of her hands. Head up, eyes on {e}. It stays well inside the left edge of the picture."),
    ("press", 3, "the weight still goes into the blow. A wide deep lunge to the left: the front thigh is level with the ground, the back leg is stretched to the right. The upper body is bent far forward over the front thigh, the head is down and looks along the sword, the shoulders are above the front knee. Both hands are low beside the front knee. {w} points down to the left like the hand of a clock at eight, {e} rests on the ground line far in front of her front foot. The hair and the coat tails have swung forward to the left. She is exactly as large as in picture 1: the same large head, the same long sword with the same two gold bands around its shell."),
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
    which = sys.argv[1] if len(sys.argv) > 1 else "1"
    if which not in [*map(str, DESIGNS), *HEROES]: sys.exit(f"a design is {', '.join([*map(str, DESIGNS), *HEROES])}")
    pick = int(which.rstrip("b"))
    for n, d in DESIGNS.items():
        write("key", f"key_{n}", still(f"key_{n}", KEY.format(**d), "blackforestlabs/flux-3.1/text-to-image", "3:4"))
    for n, d in HEROES.items():
        write("key", f"key_{n}", still(f"key_{n}", HERO.format(**d), "blackforestlabs/flux-3.1/text-to-image", "3:4"))
    write("key", "key_b2", still("key_b2", MACE, EDIT, "1:1", [f"{UNIT}/still/key_b/level-0-1/generated.png"]))
    write("key", "key_b2_giant", still("key_b2_giant", GIANT, "blackforestlabs/flux-3.1/text-to-image", "3:4"))
    write("key", "key_b3", still("key_b3", GIANT_MACE, EDIT, "3:4", [f"{UNIT}/still/key_b2_giant/level-0-1/generated.png", f"{UNIT}/still/key_b2/level-0-1/generated.png"]))
    write("key", "key_b4", still("key_b4", WALL, EDIT, "1:1", [f"{UNIT}/still/key_b2_giant/level-0-1/generated.png"]))
    write("key", "key_b4b", still("key_b4b", BANDS, EDIT, "1:1", [f"{UNIT}/still/key_b4/level-0-1/generated.png"]))
    for n, d in FIRST_TEN.items(): write("key", f"key_{n}", still(f"key_{n}", TEN.format(**d), "blackforestlabs/flux-3.1/text-to-image", "3:4"))
    write("key", "key_u03", still("key_u03", RED, EDIT, "3:4", [f"{UNIT}/still/key_a/level-0-1/generated.png"]))
    write("key", "key_u05", still("key_u05", HEALER, EDIT, "3:4", [f"{UNIT}/still/key_c/level-0-1/generated.png"]))
    write("key", "key_u05b", still("key_u05b", CRYSTAL, EDIT, "3:4", [f"{UNIT}/still/key_u05/level-0-1/generated.png"]))
    small = f"{UNIT}/still/battle/level-0-4/generated.png"
    write("still", "coarse", still("coarse", COARSE, EDIT, "1:1", [small, f"{UNIT}/still/coarse_guide/coarse_guide.png"]))
    write("still", "smooth", still("smooth", SMOOTH, EDIT, "1:1", [small, f"{UNIT}/still/key_2b/level-0-1/generated.png"]))
    write("still", "tank", {**still("battle", TANK, EDIT, "1:1", [f"{UNIT}/still/key_b4b/level-0-1/generated.png", "art-src/units/u07/still/battle_guide/battle_guide.png", f"{UNIT}/still/battle/level-0-4/generated.png"]), "unit": "u07"})
    for n, f in FIGURES.items():
        write("still", n, {**still("battle", FIGURE.format(**f), EDIT, "1:1", [f"{UNIT}/still/key_{f['art']}/level-0-1/generated.png", f"art-src/units/{n}/still/battle_guide/battle_guide.png", f"{UNIT}/still/battle/level-0-4/generated.png"]), "unit": n})
    for n, f in MENDS.items():
        first = f"art-src/units/{n}/still/battle/level-0-1/generated.png"
        write("still", f"{n}_mend", {**still("battle", MEND.format(**f), EDIT, "1:1", [first] + ([f"{UNIT}/still/key_{f['key']}/level-0-1/generated.png"] if f["key"] else [])), "unit": n})
    for n, (t, change) in MEND_POSES.items():
        write("still", f"pose_{n}", still(f"pose_{n}", MEND_POSE.format(change=change), EDIT, "1:1", [f"{UNIT}/poses/a-skill-{n}/level-0-{t}/generated.png", small]))
    for n, d in CLASSICS.items():
        write("key", f"key_{n}", still(f"key_{n}", ANIME.format(**d), "blackforestlabs/flux-3.1/text-to-image", "3:4"))
    d = DESIGNS[pick]
    d = {"screen": "green", "keep": "Its length compared with her height is the same as in picture 1. ", **d, **IN_BATTLE.get(which, {})}
    if not d["weapon"] or which in HEROES and which not in IN_BATTLE: sys.exit(f"the designs are written. Design {pick} has a weapon without a shaft: write its poses anew first (IDLE, SKILL, BATTLE)")
    chosen = f"{UNIT}/still/key_{which}/level-0-1/generated.png"
    write("still", "refined", still("refined", REFINE.format(change="WRITE HERE what the person asked for."), EDIT, "3:4", [chosen]))
    write("still", "battle", still("battle", BATTLE.format(**d), EDIT, "1:1", [chosen, f"{UNIT}/still/battle_guide_2/battle_guide_2.png"]))  # The person approved 2b as it is, so not from "refined".
    for action, poses in (("idle", IDLE), ("skill", SKILL)):
        for n, (pose, _, change) in enumerate(poses, 1):
            words = (change + NOT).replace("{w}", "{weapon}", 1).replace("{w}", "the weapon").replace("{e}", "{end}").replace("{n}", "{never}").format(**d)
            words = words[0] + re.sub(r"(?<=[.] )[a-z]", lambda m: m.group().upper(), words[1:])  # A sentence may begin with the name of the weapon.
            job = {"kind": "pose", "unit": "u01", "action": action, "pose": pose, "trial": "a", "still": STILL, "change": words, "model": EDIT, "resolution": "2K"}
            name = f"{action}_{n}_{pose}"
            write("a", name, job)
            if pose in ("wind_up", "hit"): write("a2", name, {**job, "trial": "a2", "model": SECOND})
            short = words.replace(d["weapon"], "the great sword in its clay shell")  # PixelLab takes 2000 signs.
            write("b", name, {k: v for k, v in {**job, "change": short, "trial": "b", "model": LAB}.items() if k != "resolution"})
            write("c", name, {**job, "trial": "c", "guide": f"{UNIT}/guide/{action}_{pose}/{action}_{pose}.png"})
        write("c", f"clip_{action}", {"unit": "u01", "action": action, "trial": "c", "still": STILL, "motion": MOTION[action], "seconds": 3, "model": "alibaba/wan-3.0/image-to-video", "resolution": "720p"})
    (HERE / "holds.json").write_text(json.dumps({"about": "Frames each pose is held, 24 a second. The hit begins on frame 9 of skill (spec 15.6, add-on 9.2).",
        "idle": {p: h for p, h, _ in IDLE}, "skill": {p: h for p, h, _ in SKILL}, "hit": [p for p, _, _ in SKILL].index("hit") + 1}, indent=2) + "\n", encoding="utf-8")
    print(f"written for design {which}")


if __name__ == "__main__": main()
