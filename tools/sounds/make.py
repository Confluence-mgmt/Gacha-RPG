"""Makes every sound of the game out of the sources in sources.json. README.md says how.

    python3 tools/sounds/make.py <folder for the sources>              all
    python3 tools/sounds/make.py <folder for the sources> skill_fire   only what begins so
"""
import hashlib, json, pathlib, re, subprocess, sys, urllib.parse, uuid, zipfile

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import studio
from studio import RATE, cut, decode, deep, ends, glue, lay, layer as L, level, read, room, round_, whole, write, write_music

HERE = pathlib.Path(__file__).resolve().parent
GAME = HERE.parents[1] / "client/Assets/Game"
BLOWS, CUES, MUSIC = GAME / "Impact/Resources/Blows", GAME / "Sound/Resources/Cues", GAME / "Sound/Resources/Music"

# Short names of the packs.
S = json.loads((HERE / "sources.json").read_text())
RPG, CC2, BREAKS, BANG, WATER, BEAST, BEAST2, SCIFI, UI, OLD, KEN, TINY, JINGLE, ICE, EARTH, MAGIC, METAL = (
    "80-cc0-rpg-sfx", "100-cc0-sfx-2", "75-cc0-breaking-falling-hit-sfx", "25-cc0-bang-firework-sfx", "40-cc0-water-splash-slime-sfx", "80-cc0-creature-sfx",
    "80-cc0-creture-sfx-2", "sci-fi-sounds", "interface-sounds", "rpg-sound-pack", "50-rpg-sound-effects", "fantasy-sound-effects-tinysized-sfx",
    "85-short-music-jingles", "ice-spells", "earth-element-magic-spell", "magic-spell-sfx", "metal-impact-sounds")


def one(names, i): return names[i % len(names)]


# ---- Blows. Contact (the first 20 ms), body, weight, and what flies off afterwards. Each version takes other recordings, so they are four blows and not one four times.

EDGE = [f"{BREAKS}/metal_hit_01", f"{CC2}/metal_hit_02", f"{OLD}/metal-small1", f"{RPG}/blade_01", f"{OLD}/metal-small3", f"{RPG}/blade_03"]
BODY = [f"{CC2}/v2_hit_01", f"{BREAKS}/1_hit_08", f"{BREAKS}/1_hit_06", f"{BREAKS}/metal_hit_04", f"{RPG}/misc_03", f"{BREAKS}/metal_hit_02"]
DULL = [f"{BREAKS}/wood_hit_02", f"{CC2}/wood_hit_01", f"{BREAKS}/wood_hit_03", f"{CC2}/wood_hit_02", f"{BREAKS}/1_hit_07", f"{CC2}/v2_hit_02"]
CRACK = [f"{BREAKS}/1_hit_03", f"{BREAKS}/1_hit_12", f"{BREAKS}/1_hit_01", f"{CC2}/v2_hit_03"]
DUST = [f"{BREAKS}/rock_falling_05", f"{BREAKS}/rock_falling_06", f"{BREAKS}/rock_falling_09", f"{RPG}/stones_01"]


def hit_steel(i):
    return glue(lay(.26, L(one(EDGE, i), -1, low=1800, dies=.14, pitch=1 + .05 * (i % 3)), L(one(CRACK, i + 1), -4, dies=.12), L(one(BODY, i), 0, low=120, dies=.22), L(one(DULL, i), -4, high=900, dies=.2), deep(db=-8, from_=150, to=70, dies=.16)), 2.1)


def hit_magic(i):
    air = [f"{RPG}/spell_02", f"{RPG}/spell_01", f"{CC2}/air_03"]
    return glue(lay(.3, L(one(air, i), 0, low=500, dies=.3, pitch=1 + .09 * (i % 4)), L(f"{BREAKS}/glass_hit_0{1 + i % 2}", -10, low=3000, dies=.12, pitch=.8 + .07 * i), L(one(BODY, i + 2), -3, dies=.18, pitch=.95),
                    deep(db=-7, from_=170, to=80, dies=.16)), 1.6)


def hit_body(i):
    return glue(lay(.28, L(one([f"{BREAKS}/1_hit_05", f"{BREAKS}/1_hit_09", f"{RPG}/wood_02", f"{RPG}/wood_01"], i), -7, low=1200, dies=.08, pitch=.8), L(one([f"{METAL}/thud2", f"{METAL}/thud3", f"{BREAKS}/1_hit_08", f"{CC2}/v2_hit_02"], i), 0, high=5000, dies=.22),
                    L(one([f"{KEN}/dropLeather", f"{KEN}/cloth2", f"{OLD}/cloth-heavy", f"{KEN}/cloth4"], i), -6, dies=.25), deep(db=-4, from_=140, to=60, dies=.2)), 1.7)


def element(name, i, long=False):
    """What the blow is made of: one piece of matter."""
    d = 1.5 if long else .42
    if name == "fire": return [L(one([f"{RPG}/spell_fire_02", f"{RPG}/spell_fire_06", f"{RPG}/spell_fire_07", f"{RPG}/spell_fire_05"], i), 0, dies=d * 1.2, first=.1 if i % 4 in (0, 3) else 0), L(f"{RPG}/spell_fire_04", -9, .03, low=2500, dies=d, first=.2 * (i % 3))]
    if name == "water": return [L(one([f"{WATER}/splash_03", f"{WATER}/splash_05", f"{WATER}/splash_12", f"{WATER}/splash_07"], i), 0, dies=d * 1.3, pitch=.85), L(one([f"{WATER}/splash_13", f"{WATER}/splash_11", f"{WATER}/splash_14", f"{WATER}/splash_08"], i), -5, .04, dies=d * 1.3, pitch=.8 if long else 1)]
    if name == "earth": return [L(one([f"{BREAKS}/rock_breaking_01", f"{BREAKS}/rock_breaking_03", f"{BREAKS}/rock_falling_01", f"{BREAKS}/rock_falling_08"], i), 0, dies=d * 1.3, pitch=.75), L(one([f"{RPG}/stones_03", f"{RPG}/stones_02", f"{BREAKS}/rock_falling_03", f"{BREAKS}/rock_falling_04"], i), -3, .03, low=500, dies=d * 1.4, pitch=1)]
    if name == "light": return [L(f"{CC2}/air_0{1 + i % 2}", -1, low=900, dies=d, pitch=1 + .1 * i), L(one([f"{BREAKS}/glass_breaking_02", f"{BREAKS}/glass_falling_03", f"{BREAKS}/glass_falling_01", f"{BREAKS}/glass_breaking_05"], i), -7, .015, low=2500, dies=d, pitch=.9 + .06 * i)]
    if name == "dark": return [L(one([f"{BEAST2}/monster_09", f"{BEAST2}/monster_08", f"{BEAST2}/monster_20", f"{BEAST}/monster_06"], i), 0, dies=d * 1.3, pitch=.7), L(one([f"{RPG}/spell_01", f"{BEAST}/monster_01", f"{BEAST2}/die_04", f"{BEAST}/monster_02"], i), -3, .01, low=700, dies=d * 1.2, pitch=.6), L(f"{CC2}/air_01", -1, 0, low=500, dies=d, pitch=.55), L(one([f"{RPG}/misc_02", f"{RPG}/stones_03"], i), -4, .01, low=1500, dies=d, pitch=.7)]
    return [L(one([f"{RPG}/metal_02", f"{RPG}/metal_03", f"{OLD}/chainmail1", f"{CC2}/metal_05"], i), -2, dies=d, pitch=.85), L(one(DUST, i), -8, .04, dies=d)]


def skill(name, i):
    return room(glue(lay(.5, L(one(CRACK, i), -2, dies=.25), *element(name, i), L(one(DULL, i + 1), -2, high=900, dies=.25), deep(db=-4, from_=150, to=58, dies=.24)), 1.9), .3, -19, seed=i)


def critical(i):
    return room(glue(lay(.62, L(one([f"{TINY}/sword-clash-01", f"{TINY}/sword-clash-02", f"{TINY}/sword-clash-04", f"{TINY}/sword-clash-05"], i), -2, low=900, dies=.4), L(f"{BANG}/shot_0{1 + i % 3}", 0, dies=.3, pitch=.95 + .05 * i), L(one(CRACK, i + 1), -2, dies=.3, pitch=.8),
                         L(one(DULL, i), -3, high=800, dies=.3, pitch=.9), L(one(DUST, i), -12, .05, dies=.5), deep(db=-2, from_=170, to=50, dies=.34)), 2.2), .4, -18, seed=i)


def arts(name, i):
    """One built thing: a crack, then the body and the deep wave on top of each other, the element right through it, and what comes down afterwards. All of it stands on its first picture."""
    return room(glue(lay(1.9, L(f"{BANG}/shot_0{1 + i % 2}", 1, dies=.2), L(one(CRACK, i), -1, dies=.3, pitch=.8), L(one([f"{BANG}/cannon_04", f"{BANG}/bang_09"], i), 1, dies=1.1, pitch=.8), L(one([f"{SCIFI}/explosionCrunch_002", f"{SCIFI}/explosionCrunch_000"], i), -1, dies=1.2),
                         *[(at + .01, x * 1.25) for at, x in element(name, i, True)], *[(at + .09, x * .6) for at, x in element(name, i + 2, True)], deep(db=3, from_=190, to=44, dies=.9), deep(db=-5, from_=300, to=125, dies=.5),
                         L(one([f"{BREAKS}/bfh1_falling_04", f"{BREAKS}/bfh1_falling_05"], i), -12, .3, dies=1.4, pitch=.9)), 2.6), 1.1, -13, seed=7 + i)


def break_(i):
    return room(glue(lay(2.2, L(one([f"{BREAKS}/glass_breaking_01", f"{BREAKS}/glass_breaking_03"], i), 0, dies=.8, pitch=.75), L(one([f"{BREAKS}/rock_breaking_01", f"{BREAKS}/rock_falling_01"], i), 1, dies=1.2, pitch=.7), L(f"{CC2}/metal_hit_01", -1, dies=.8, pitch=.7 + .08 * i),
                         L(one([f"{BANG}/cannon_01", f"{BANG}/bang_01"], i), 2, dies=1.3, pitch=.75), deep(db=4, from_=210, to=40, dies=1.2), deep(db=-4, from_=300, to=120, dies=.7),
                         L(f"{BREAKS}/glass_falling_02", -9, .22, dies=1.2, pitch=.8), L(one([f"{BREAKS}/bfh1_falling_04", f"{BREAKS}/bfh1_falling_05"], i), -8, .3, dies=1.7, pitch=.75)), 2.8), 1.4, -12, seed=20 + i)


def last(_):
    return room(glue(lay(2.3, L(f"{BANG}/cannon_03", 0, dies=.5, pitch=.9), L(f"{BANG}/cannon_01", 2, dies=1.6, pitch=.65), L(f"{SCIFI}/explosionCrunch_003", 0, dies=1.8, pitch=.8), L(f"{BREAKS}/1_hit_12", -3, dies=.4, pitch=.7), deep(db=4, from_=180, to=38, dies=1.5), deep(db=-4, from_=280, to=110, dies=.8),
                         L(f"{CC2}/air_01", -10, .02, dies=1.8, pitch=.7), L(f"{BREAKS}/bfh1_falling_05", -12, .4, dies=1.6, pitch=.7)), 2.6), 1.8, -11, seed=30)


def cutin(i):
    """Air is drawn in for a tenth of a second, then something heavy is set down. The panel comes at about 130 ms."""
    return room(glue(lay(.75, L(one([f"{OLD}/sword-unsheathe5", f"{OLD}/sword-unsheathe3", f"{OLD}/sword-unsheathe4", f"{OLD}/sword-unsheathe2"], i), -7, low=1500, dies=.5, pitch=.8), L(f"{CC2}/air_03", -3, 0, back=True, comes=.1, lasts=.16, pitch=.9 + .07 * i),
                         L(f"{OLD}/swing", -2, 0, pitch=.8 + .05 * i), L(f"{SCIFI}/impactMetal_00{i % 4}", -1, .1, dies=.5), L(one(DULL, i), -2, .1, high=1500, dies=.3, pitch=.8), deep(.1, 120, 46, .5, 1)), 2), .6, -14, seed=40 + i)


def slam(i):
    return room(glue(lay(.42, L(one([f"{KEN}/metalLatch", f"{CC2}/metal_05", f"{RPG}/lock_03", f"{RPG}/metal_03"], i), -6, low=1500, dies=.2), L(one([f"{KEN}/doorClose_2", f"{CC2}/door_01", f"{KEN}/doorClose_3", f"{CC2}/wood_hit_03"], i), 0, dies=.3, pitch=.9), L(one(CRACK, i), -4, dies=.2), deep(db=-1, from_=150, to=52, dies=.3)), 2), .35, -16, seed=50 + i)


def tear(i):
    return lay(.3, L(one([f"{KEN}/knifeSlice2", f"{KEN}/knifeSlice", f"{TINY}/cover-paper-tear-01", f"{KEN}/clothBelt2"], i), 0, low=500, dies=.5, lasts=.3, pitch=1.1), L(f"{CC2}/air_02", -6, 0, low=800, dies=.3, pitch=1 + .1 * i), L(f"{OLD}/swing2", -3, .02, pitch=.9 + .05 * i))


def portal(_):
    """.42 s of deep groaning while it opens, then the light with the rings (RevealPopUp)."""
    return room(glue(lay(2.5, L(f"{EARTH}/Earth", 0, 0, high=600, comes=.35, pitch=.8), L(f"{CC2}/thunder_01", 1, 0, high=350, comes=.3, first=.5, lasts=1.2), L(f"{KEN}/doorOpen_2", -6, 0, high=900, pitch=.55, lasts=.5),
                         deep(.42, 160, 40, 1.3, 2), L(f"{BANG}/cannon_01", -1, .42, dies=1.2, pitch=.7), L(f"{CC2}/air_01", 0, .42, low=700, dies=1.9, pitch=.8), L(f"{ICE}/ice", -7, .44, dies=1.6, pitch=.7), L(f"{MAGIC}/magical_7_0", -3, .42, low=300, dies=2.4, first=.2)), 1.9), 1.6, -11, seed=60)


def portal_short(i):
    return room(glue(lay(.95, L(f"{EARTH}/Earth", -2, 0, high=600, comes=.1, lasts=.35), deep(.12, 150, 48, .5, 0), L(f"{BANG}/bang_09", -4, .12, dies=.5, pitch=.8), L(f"{CC2}/air_0{1 + i % 2}", 0, .12, low=700, dies=.8, pitch=.9 + .08 * i), L(f"{MAGIC}/magical_7_0", -5, .12, low=300, dies=.9, first=.2, pitch=1 + .06 * i)), 1.7), .8, -13, seed=61 + i)


def rise(name):
    """A bed that goes round. The game makes it louder and higher the nearer the blow is, so it has no swell of its own."""
    bed = {
        "fire": lambda: [L(f"{RPG}/spell_fire_03", 0, first=.25, lasts=1.1), L(f"{SCIFI}/thrusterFire_001", -5, first=1, lasts=3)],
        "water": lambda: [L(f"{WATER}/loop_water_03", 0, pitch=.8), L(f"{WATER}/loop_water_01", -4, pitch=.6)],
        "earth": lambda: [L(f"{EARTH}/Earth", 0, first=.2, lasts=1.5, pitch=.8), L(f"{RPG}/stones_04", -3, low=700, pitch=.7), L(f"{CC2}/loop_ambient_01", -12, high=4000), L(f"{SCIFI}/thrusterFire_003", -2, high=500, first=1, lasts=3)],
        "light": lambda: [L(f"{CC2}/air_01", 0, low=900, first=.3, lasts=1.8), L(f"{MAGIC}/magical_7_0", -4, low=400, first=.3, lasts=.9)],
        "dark": lambda: [L(f"{BEAST2}/monster_20", 0, first=.1, lasts=.9, pitch=.6), L(f"{CC2}/air_01", -9, high=2500, first=.3, lasts=1.8, pitch=.5), L(f"{SCIFI}/thrusterFire_000", -4, high=400, first=1, lasts=3), L(f"{CC2}/air_02", -8, low=1500, first=.1, lasts=.8, pitch=.5)],
        "neutral": lambda: [L(f"{CC2}/air_01", 0, low=300, first=.3, lasts=1.8, pitch=.7), L(f"{SCIFI}/thrusterFire_003", -2, high=600, first=1, lasts=3)],
    }[name]()
    return sum(round_(x, 2.2) for _, x in bed)


# ---- Everything outside of a blow.

def taps(i): return lay(.09, L(one([f"{RPG}/item_wood_02", f"{CC2}/switch_02", f"{RPG}/wood_02", f"{CC2}/switch_01"], i), 0, high=7000, dies=.09), L(one([f"{KEN}/bookPlace1", f"{KEN}/bookPlace3", f"{BREAKS}/wood_hit_03", f"{KEN}/bookPlace2"], i), -5, dies=.08, pitch=1.3))
def back(i): return lay(.18, L(one([f"{KEN}/bookPlace3", f"{KEN}/bookPlace2", f"{KEN}/bookClose", f"{KEN}/bookPlace1"], i), 0, dies=.2, pitch=.85), L(f"{METAL}/thud{2 + i % 2}", -3, 0, dies=.12, pitch=.9), L(f"{RPG}/wood_0{2 + i % 2}", -10, 0, dies=.07))
def open_(i): return lay(.36, L(one([f"{KEN}/bookFlip2", f"{RPG}/book_02", f"{KEN}/bookFlip3", f"{RPG}/book_04"], i), -2, dies=.5, lasts=.34), L(f"{KEN}/metalLatch", -5, .02, dies=.15, pitch=.9 + .06 * i), L(f"{KEN}/bookPlace2", -3, .02, dies=.15))
def page(i): return lay(.3, L(one([f"{KEN}/bookFlip3", f"{RPG}/book_03", f"{KEN}/bookFlip2", f"{TINY}/book-page-02"], i), 0, first=0 if i % 2 == 0 else .2, lasts=.28, dies=.5), L(f"{KEN}/bookPlace3", -8, .02, dies=.1))
def refused(i): return lay(.26, *[L(one([f"{BREAKS}/wood_hit_01", f"{CC2}/wood_hit_02", f"{METAL}/thud3", f"{BREAKS}/wood_hit_03"], i), -2 * n, .1 * n, dies=.12, low=420, pitch=1.15 - .15 * n) for n in (0, 1)], *[L(f"{RPG}/wood_0{2 + i % 2}", -7 - 2 * n, .1 * n, low=500, dies=.06, pitch=.8 - .1 * n) for n in (0, 1)])
def count(i): return cut(lay(.05, L(f"{UI}/tick_00{[1, 2, 4, 1][i]}", 0, dies=.05, pitch=1 if i < 3 else 1.2), L(one([f"{RPG}/item_gem_02", f"{RPG}/item_gem_01", f"{RPG}/item_gem_03", f"{RPG}/item_gem_02"], i), 0, dies=.05, pitch=[.9, 1, 1.1, 1.2][i])), 600)
def gold_ball(i): return lay(.17, L(f"{CC2}/air_0{[1, 2, 3, 2][i]}", -2, 0, low=900, high=9000, comes=.035, dies=.16, pitch=1.3 + .1 * i), L(one([f"{KEN}/dropLeather", f"{KEN}/cloth2", f"{KEN}/bookPlace2", f"{KEN}/cloth4"], i), 0, .03, low=250, dies=.1, pitch=1.4), L(one([f"{WATER}/slime_10", f"{WATER}/slime_11", f"{WATER}/slime_16", f"{WATER}/slime_12"], i), -4, .03, high=5000, dies=.1, pitch=1.2))
def coin(i): return lay(.45, L(one([f"{RPG}/item_coins_01", f"{RPG}/item_coins_03", f"{RPG}/item_coins_02", f"{RPG}/item_coins_04"], i), 0, dies=.5), L(one([f"{RPG}/item_gem_03", f"{RPG}/item_gem_01"], i), -7, .03, dies=.2))
def chest(i): return glue(lay(.3, L(one([f"{KEN}/doorClose_4", f"{CC2}/wood_hit_02", f"{BREAKS}/wood_hit_03", f"{CC2}/wood_hit_03"], i), 0, dies=.3, pitch=.9), L(one([f"{KEN}/metalLatch", f"{RPG}/lock_02"], i), -8, .015, dies=.15), deep(db=-5, from_=130, to=62, dies=.15)), 1.5)
def claim(i): return room(lay(.95, L(one([f"{KEN}/handleCoins2", f"{KEN}/handleCoins", f"{RPG}/item_coins_04", f"{RPG}/item_coins_02"], i), 0, dies=.7), L(f"{RPG}/item_gem_04", -7, .08, dies=.6), L(f"{JINGLE}/HIT{[12, 16, '00', 13][i]}", -1, .02, dies=.9), L(f"{CC2}/air_02", -12, .05, low=3000, dies=.9)), .7, -13, seed=70 + i)
def chest_open(i): return room(lay(1.5, L(f"{RPG}/lock_0{1 + i % 3}", -4, 0, dies=.3), L(f"{KEN}/creak{3 - i % 3}", -7, .05, lasts=.3, pitch=.9), L(f"{KEN}/doorOpen_1", -4, .06, dies=.5), deep(.2, 130, 55, .4, -2), L(f"{CC2}/air_01", -5, .2, low=1500, dies=1.3), L(f"{JINGLE}/HIT{['10', '03', '11', '05'][i]}", 0, .2, dies=1.5), L(f"{RPG}/item_coins_04", -6, .3, dies=1.1)), 1., -12, seed=75 + i)
def heal(i): return room(lay(1.35, L(f"{WATER}/splash_{['06', '08', '05', '11'][i]}", 0, 0, back=True, lasts=.24, comes=.2, high=4500, pitch=.85), L(f"{WATER}/loop_water_0{[1, 2, 3, 1][i]}", 0, .12, low=250, high=5000, comes=.1, lasts=1., dies=1.1, pitch=.9 + .07 * i), L(f"{CC2}/air_0{[1, 2, 1, 2][i]}", -3, .02, low=500, high=5000, comes=.2, dies=1.5), L(f"{KEN}/cloth{1 + i}", -8, .3, low=1000, dies=.6)), .9, -11, seed=80 + i)
def strengthen(i): return room(glue(lay(1., L(f"{RPG}/spell_fire_0{[6, 2, 5, 4][i]}", 0, .03, comes=.05, dies=1., pitch=.85), L(f"{OLD}/sword-unsheathe{[5, 2, 3, 4][i]}", -4, 0, low=1500, dies=.5), L(one(DULL, i), 0, .06, dies=.3), L(f"{KEN}/{['beltHandle1', 'clothBelt', 'beltHandle2', 'clothBelt2'][i]}", -5, .05, dies=.4), deep(.06, 140, 60, .35, 0)), 1.5), .7, -14, seed=85 + i)
def skill_called(i): return lay(.42, L(f"{CC2}/air_0{3 - i % 2}", 0, comes=.14, back=i % 2 == 0, lasts=.3, pitch=.85 + .06 * i), L(f"{OLD}/swing{['', 2, 3, ''][i]}", -2, .08, pitch=.9 + .05 * i), L(one(BODY, i), -4, .14, dies=.2), deep(.14, 150, 70, .2, -4))
def arts_ready(i): return room(lay(1.1, L(f"{CC2}/air_01", -3, 0, low=1200, comes=.12, dies=1.1, pitch=1.1), L(f"{RPG}/spell_fire_01", -4, .02, dies=.7), L(f"{MAGIC}/magical_3", 1, .03, first=.1, dies=1.1, pitch=1.2 + .05 * i), L(f"{JINGLE}/HIT{['01', '06', '04', '02'][i]}", -3, .12, dies=.8, pitch=1.2), deep(.12, 170, 70, .3, -3)), .8, -13, seed=90 + i)
def enemy_falls(i): return room(glue(lay(.95, L(one([f"{BEAST2}/die_02", f"{RPG}/creature_hurt_01", f"{BEAST2}/monster_12", f"{RPG}/creature_hurt_02"], i), 0, pitch=.75), L(one([f"{KEN}/dropLeather", f"{METAL}/thud2", f"{BEAST2}/stomp_01", f"{METAL}/thud3"], i), -1, .28, dies=.4), L(one(DUST, i), -9, .3, dies=.5), L(f"{RPG}/spell_fire_07", -6, .05, dies=.7)), 1.6), .5, -15, seed=95 + i)
def hero_falls(i): return room(glue(lay(1.1, L(one([f"{OLD}/cloth-heavy", f"{KEN}/cloth2", f"{KEN}/cloth1", f"{KEN}/cloth4"], i), -3, 0), L(f"{BREAKS}/metal_falling_0{1 + i % 2}", -3, .12, dies=.9, pitch=.8), L(f"{METAL}/thud2", 0, .2, dies=.4, pitch=.75), deep(.2, 110, 42, .6, 2)), 1.7), .9, -12, seed=100 + i)
def swipe(i): return lay(.4, L(one([f"{KEN}/knifeSlice2", f"{KEN}/knifeSlice"], i), 0, low=700, lasts=.32, pitch=1.15 + .07 * i), L(f"{OLD}/swing{['', 2, 3, ''][i]}", 1, .0, pitch=.8 + .05 * i), L(f"{CC2}/air_02", -5, .02, low=1500, dies=.4, pitch=1.2), L(f"{RPG}/spell_fire_07", -4, .05, dies=.3, pitch=1.3))
def grow(i): return room(lay(1.15, L(f"{CC2}/air_01", 0, 0, back=True, lasts=1.05, comes=1., low=800), L(f"{MAGIC}/magical_5", 0, 0, back=True, lasts=1.05, comes=.95), L(f"{RPG}/item_gem_04", -9, .1, pitch=.9), L(f"{RPG}/item_gem_04", -7, .5, pitch=1.1)), .5, -16, seed=105)
def flash(i): return room(glue(lay(.95, L(f"{CC2}/air_02", 0, 0, low=500, dies=.9, pitch=.8), L(f"{BANG}/shot_01", -3, 0, dies=.25, pitch=.8), L(f"{ICE}/ice", -9, 0, dies=.7), deep(0, 180, 60, .5, 1)), 1.7), .9, -12, seed=106)
def grow_word(i): return room(glue(lay(1.6, L(f"{JINGLE}/HIT15", 2, 0), L(f"{CC2}/metal_hit_01", -5, 0, dies=.7), L(f"{BANG}/cannon_03", -4, 0, dies=.6), L(f"{CC2}/air_01", -8, .02, low=1800, dies=1.4), deep(0, 150, 55, .6, 0)), 1.6), 1.2, -11, seed=107)
def level_up(i): return room(lay(.9, L(f"{JINGLE}/HIT07", -2, 0, pitch=1), L(f"{RPG}/spell_fire_02", -3, .01, dies=.6, pitch=1.3), L(f"{RPG}/item_gem_03", -4, 0, dies=.3), L(f"{CC2}/air_02", -7, 0, low=2000, dies=.7), L(f"{KEN}/metalLatch", -7, 0, dies=.15), deep(0, 160, 75, .25, -3)), .8, -12, seed=108)
def defeat(i): return room(glue(lay(1.95, L(f"{SCIFI}/explosionCrunch_003", 0, 0, high=1200, dies=1.8, pitch=.7), L(f"{KEN}/metalPot1", -6, 0, high=2500, dies=1.2, pitch=.45), L(f"{BREAKS}/bfh1_falling_05", -9, .25, dies=1.4, pitch=.6), deep(0, 120, 36, 1.3, 3), L(f"{METAL}/thud2", -1, .55, dies=.6, pitch=.6), L(f"{CC2}/air_01", -11, .1, high=2500, dies=1.7, pitch=.5)), 1.9), 1.6, -11, seed=109)
def warning(i): return room(glue(lay(1.35, L(f"{OLD}/giant{[2, 1][i]}", 2, 0, pitch=.62, first=.02), L(f"{BEAST2}/roar_0{[5, 6][i]}", 0, 0, pitch=.8), L(f"{RPG}/spell_fire_03", -6, .1, low=900, comes=.6, lasts=1.1, pitch=.7), L(f"{EARTH}/Earth", -3, 0, lasts=1.3, pitch=.9), L(f"{BREAKS}/metal_hit_04", -3, 0, dies=.4, pitch=.6), deep(0, 110, 52, .9, 0)), 2.2), .8, -14, seed=110 + i)
def roar(i): return room(glue(lay(1.95, L(f"{OLD}/giant{[1, 3][i]}", 1, 0, pitch=.5), L(f"{OLD}/giant{[2, 5][i]}", 1, .25, pitch=.55), L(f"{BEAST2}/roar_0{[6, 5][i]}", 1, .05, pitch=.65 - .05 * i), L(f"{BEAST}/monster_01", -7, .1, pitch=.55), L(f"{SCIFI}/explosionCrunch_002", -6, .1, dies=1.8, pitch=.7), L(f"{BEAST2}/stomp_01", -1, 0, pitch=.8), deep(0, 90, 38, 1.2, 0)), 2.2), 1.5, -12, seed=115 + i)


ELEMENTS = ["neutral", "fire", "water", "earth", "light", "dark"]
# name: (how it is made, how many versions, LUFS of its loudest 400 ms, two channels)
BLOW_LIST = {
    "hit_steel": (hit_steel, 6, -25, False), "hit_magic": (hit_magic, 6, -25, False), "hit_body": (hit_body, 4, -26, False), "critical": (critical, 4, -18.5, False),
    **{f"skill_{e}": (lambda i, e=e: skill(e, i), 4, -22.6, False) for e in ELEMENTS}, **{f"arts_{e}": (lambda i, e=e: arts(e, i), 2, -10.6, True) for e in ELEMENTS},
    **{f"rise_{e}": (lambda i, e=e: rise(e), 1, -17, False) for e in ELEMENTS},
    "break": (break_, 2, -8.5, True), "last": (last, 1, -9, True), "cutin": (cutin, 4, -17, True), "slam": (slam, 4, -19, False), "tear": (tear, 4, -24, False), "portal": (portal, 1, -13, True), "portal_short": (portal_short, 4, -17, True),
}
CUE_LIST = {
    "count": (count, 4, -40), "gold_ball": (gold_ball, 4, -31), "tap": (taps, 4, -29), "back": (back, 4, -28), "open": (open_, 4, -27), "page": (page, 4, -28), "refused": (refused, 4, -26.5), "coin": (coin, 4, -26), "chest": (chest, 4, -24), "claim": (claim, 4, -22),
    "chest_open": (chest_open, 4, -19.5), "heal": (heal, 4, -21.5), "strengthen": (strengthen, 4, -21.5), "skill_called": (skill_called, 4, -23), "arts_ready": (arts_ready, 4, -21), "enemy_falls": (enemy_falls, 4, -20), "hero_falls": (hero_falls, 4, -19.5),
    "swipe": (swipe, 4, -20), "grow": (grow, 1, -22), "flash": (flash, 1, -20), "grow_word": (grow_word, 1, -18), "level_up": (level_up, 1, -19.5), "defeat": (defeat, 1, -20), "warning": (warning, 2, -13), "roar": (roar, 2, -16.5),
}
# name: (source, from and to in seconds, seconds of crossfade for what goes round and has a seam, LUFS of all of it). None as an end: to its own end.
TRACKS = {
    "title": ("the-field-of-dreams/the_field", 0, 80, 3, -16), "home": ("town-theme-rpg/TownTheme", 0, 95.5, 2, -18), "story_calm": ("fantasy-orchestral-theme/FantasyOrchestral", 48, 116, 4, -21),
    "battle_1": ("battle-theme-a/battleThemeA", 0, 94, 1.5, -18), "battle_2": ("determined-pursuit-epic-orchestra-loop/determined", 0, None, 0, -18), "battle_3": ("battle-theme-0/Battle", 0, 110, 2, -18),
    "giant_boss": ("boss-battle-music/Juhani", 0, None, 0, -17), "weekly_raid": ("boss-battle-theme/Battle_RPG_Theme_1", 0, 120, 1.5, -17), "summon": ("fantasy-choir-3-orchestral-pieces/Fantasy Choir 2", 0, 60, 3, -17),
    "victory": ("medieval-victory-theme/victory", 0, None, 0, -17), "defeat": ("medieval-defeat-theme/defeat", 0, 40, 0, -19),
}


def fetch(cache):
    """Only what is not there, and only what has the fingerprint that was looked at."""
    for pack, what in S.items():
        for file in what["files"]:
            to = cache / pack / re.sub(r"[^\w.-]", "_", urllib.parse.unquote(file["url"].split("/")[-1]))
            to.parent.mkdir(parents=True, exist_ok=True)
            if not to.exists(): subprocess.run(["curl", "-sS", "--fail", "-m", "900", "-o", str(to), file["url"]], check=True)
            if hashlib.sha256(to.read_bytes()).hexdigest() != file["sha256"]: raise SystemExit(f"{to} is another file than the one whose licence was read")
            if to.suffix == ".zip" and not (to.parent / ".open").exists():
                with zipfile.ZipFile(to) as z: z.extractall(to.parent)
                (to.parent / ".open").touch()


META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: {load}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: {format}
    quality: {quality}
    conversionMode: 0
    preloadAudioData: {preload}
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: {back}
  ambisonic: 0
  3D: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def metas():
    """What Unity needs to know of each file. Short ones are unpacked when they are read and lie in memory as they lie here, two bytes for each number: no work when they begin. ADPCM makes them small only in the app. Music is read while it plays. Sound/Editor/SoundFiles.cs says the same for what a person adds.
    Music at .7: packed a second time at .5, between .3 and 3.2 % of all pieces (21 ms, one of 25 bands) had more noise than the music next to it hides, at .7 in no track more than .8 %."""
    for folder in (BLOWS, CUES, MUSIC):
        for d in (folder.parent, folder):
            m = d.with_name(d.name + ".meta")
            if not m.exists(): m.write_text(f"fileFormatVersion: 2\nguid: {guid(d)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
        for f in sorted(folder.glob("*.*")):
            if f.suffix == ".meta": continue
            long = f.suffix == ".ogg"
            f.with_name(f.name + ".meta").write_text(META.format(guid=guid(f), load=2 if long else 0, format=1 if long else 2, quality=.7 if long else 1, preload=0 if long else 1, back=1 if long else 0))


def guid(path): return uuid.uuid5(uuid.NAMESPACE_URL, "fragments/" + path.relative_to(GAME).as_posix()).hex


def main():
    if len(sys.argv) < 2: raise SystemExit(__doc__)
    studio.CACHE = pathlib.Path(sys.argv[1]).resolve()
    only = tuple(sys.argv[2:]) or ("",)
    fetch(studio.CACHE)
    for name, (make, versions, lufs, stereo) in BLOW_LIST.items():
        if not name.startswith(only): continue
        for i in range(versions):
            x = make(i)
            x = level(x if name.startswith("rise") else ends(x, .05), lufs)
            write(BLOWS / f"{name}_{i + 1}.wav", x if stereo else x.mean(1, keepdims=True).repeat(2, 1), stereo)
    for name, (make, versions, lufs) in CUE_LIST.items():
        if not name.startswith(only): continue
        for i in range(versions):
            x = ends(make(i), .008 if name in ("count", "tap") else .03).mean(1, keepdims=True).repeat(2, 1)
            write(CUES / (name + (f"_{i + 1}" if i else "") + ".wav"), level(x, lufs, -9 if lufs <= -25 else -4), False)
    for name, (source, first, to, seam, lufs) in TRACKS.items():
        if not name.startswith(only): continue
        x = read(source)[int(first * RATE):int(to * RATE) if to else None]
        if seam: x = round_(x, len(x) / RATE - seam, seam)
        elif to:
            n = 4 * RATE
            x = x.copy(); x[-n:] *= (studio.np.linspace(1, 0, n) ** 2)[:, None]
        x = x * 10 ** ((lufs - whole(x)) / 20)
        top = .85
        x = studio.np.where(abs(x) > .7 * top, studio.np.sign(x) * top * (.7 + .3 * studio.np.tanh((abs(x) / top - .7) / .3)), x)
        write_music(MUSIC / f"{name}.ogg", x, 3)
    metas()


if __name__ == "__main__":
    main()
