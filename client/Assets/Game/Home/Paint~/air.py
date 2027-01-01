# What drifts behind the hero of Home: a soft light and two layers of sparks. Made by code alone, nothing borrowed.
#   python3 air.py      writes home_light.png, home_sparks_far.png and home_sparks_near.png into ../Resources/Looks/Plain/Pictures
import os, random
import numpy as np
from PIL import Image
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../Resources/Looks/Plain/Pictures/')

def soft(w, h, strength, color):
    """Brightest in the middle, and nothing at all at every edge, so no line is ever seen."""
    y, x = np.mgrid[0:h, 0:w]; d = np.clip(np.hypot((x + .5 - w / 2) / (w / 2), (y + .5 - h / 2) / (h / 2)), 0, 1)
    a = np.zeros((h, w, 4)); a[..., :3] = color; a[..., 3] = 255 * strength * (1 - d * d) ** 2
    return Image.fromarray(a.round().astype('u1'))

def sparks(name, seed, count, sizes, strength):
    """The sparks of the painted sky again: orange, each with a small glow, longer along the way they fly (up and to the right)."""
    w, h = 540, 420; r = random.Random(seed); y, x = np.mgrid[0:h, 0:w]; light = np.zeros((h, w))
    for i in range(count):
        cx, cy, s = (i + r.uniform(.2, .8)) * w / count, r.uniform(20, h - 20), r.uniform(*sizes)
        cx = min(max(cx, 20), w - 20); u, v = (x - cx) * .8 - (y - cy) * .6, (x - cx) * .6 + (y - cy) * .8
        light = np.maximum(light, np.exp(-(u / (s * 1.8)) ** 2 - (v / s) ** 2) * r.uniform(.7, 1) + .28 * np.exp(-(np.hypot(u, v) / (s * 3)) ** 2))
    a = np.zeros((h, w, 4)); a[..., 0] = 255; a[..., 1] = 130 + 110 * np.clip(light, 0, 1) ** 2; a[..., 2] = 50 + 130 * np.clip(light, 0, 1) ** 3; a[..., 3] = 255 * strength * np.clip(light, 0, 1)
    Image.fromarray(a.round().astype('u1')).save(OUT + name)

soft(360, 420, .5, (255, 176, 96)).save(OUT + 'home_light.png')
sparks('home_sparks_far.png', 3, 9, (1.2, 1.9), .7)
sparks('home_sparks_near.png', 8, 7, (2.2, 3.4), .95)
