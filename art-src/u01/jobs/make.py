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

# How the battle still and the poses speak of a design of round two: only what differs from round one.
IN_BATTLE = {
    "2b": dict(weapon="the great sword, one broad straight blade of bright steel with a short black two handed grip, a gold guard and a small gold pommel; a cracked shell of pale clay with orange cracks and two gold bands sits on the lower half of the blade, the upper half is bare steel with a pointed tip",
               end="the bare steel tip", never="two swords, a curved sword, a staff, a spear, a pole that goes on below the hands, or a sword with loose pieces around it", screen="blue",
               keep="Keep these marks: short to middle long curly copper red hair, green eyes, daring smile, ivory white long coat with gold edges and a standing collar, scarlet lining that shows in the two coat tails behind her, one dark and gold shoulder plate, scarlet jacket with gold clasps, black belt, black trousers, black boots with gold tips. "
                    "The sword is 0.95 of her height from pommel to tip: the grip and pommel together are only as long as her head, the blade is as broad as her upper arm is long. Nothing floats in the air: no loose pieces of clay, no embers. The cracks are only drawn lines of flat orange. "),
}

REFINE = ("Picture 1 is the chosen design. Keep this woman exactly: face, hair, body, clothes, weapon and colors. The only change: {change} "
          "The whole figure and the whole weapon stay inside the picture. No glow, no writing.")

BATTLE = ("Picture 1 shows a woman and her weapon. Picture 2 is a rough muddy sketch in the right size: the large head, the short body, the length of the weapon, the place in the picture and the size of the square pixels are right in it, its details are spoiled. Draw the same woman as a small battle figure in true pixel art: the same face, hair, clothes, weapon and colors as in picture 1, in exactly the size, proportions and place of picture 2, every pixel redrawn clean and sharp by hand. "
          "She is about two and three quarter heads tall, so the head is large and hands and weapon are a little larger than life. Strict side view, she faces the left side of the picture. She stands with soft knees, feet a shoulder width apart, both soles flat on one ground line, the front foot to the left. "
          "She holds {weapon}. It rests on her shoulder, one hand on it in front of the chest, {end} up behind her at the upper right. {keep}"
          "The whole figure is only 104 square pixels high from the soles to the top of the hair: the picture is a grid of 256 by 256 large flat squares, all of one size, hard edges, no blur, no half pixels, at most 40 colors. Small folds, seams, ornament and buttons are left out or become a few clear shapes: at this size an eye is four pixels wide. "
          "Dark colored outline, three steps of shading, light from above and slightly in front. The figure stands in the lower middle and is small: she takes up only two fifths of the height of the picture, with much free space above and on both sides. "
          "One flat pure {screen} background without ground, shadow or gradient. No glow, no fire, no slash, no writing.")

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
    ("hit", 4, "the hit, held like a statue. A deep wide lunge to the left: the front knee is bent over the front foot, the back leg is one straight line to the ground at the right, back, neck and back leg form one slope. Both hands are together close in front of her belt, the elbows slightly bent. {w} points straight to the left and slightly down, {e} is the farthest point at the left, about three quarters of her height in front of her hands, at the height of her knee. Head up, eyes on {e}. It stays well inside the left edge of the picture."),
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
    for n, d in CLASSICS.items():
        write("key", f"key_{n}", still(f"key_{n}", ANIME.format(**d), "blackforestlabs/flux-3.1/text-to-image", "3:4"))
    d = DESIGNS[pick]
    d = {"screen": "green", "keep": "Its length compared with her height is the same as in picture 1. ", **d, **IN_BATTLE.get(which, {})}
    if not d["weapon"] or which in HEROES and which not in IN_BATTLE: sys.exit(f"the designs are written. Design {pick} has a weapon without a shaft: write its poses anew first (IDLE, SKILL, BATTLE)")
    chosen = f"{UNIT}/still/key_{which}/level-0-1/generated.png"
    write("still", "refined", still("refined", REFINE.format(change="WRITE HERE what the person asked for."), EDIT, "3:4", [chosen]))
    write("still", "battle", still("battle", BATTLE.format(**d), EDIT, "1:1", [chosen, f"{UNIT}/still/battle_guide/battle_guide.png"]))  # The person approved 2b as it is, so not from "refined".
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
    print(f"written for design {which}")


if __name__ == "__main__": main()
