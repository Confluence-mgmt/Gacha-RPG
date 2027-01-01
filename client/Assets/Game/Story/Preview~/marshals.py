"""The three marshals of the story, until each has a painting of his own (T-261): three giants that we own, each with an outline of his own and the color of his element.
  <python with Pillow and numpy> client/Assets/Game/Story/Preview~/marshals.py      from the root of the repo, after git lfs pull
Gorvane is the one of the fight (boss_giant2), Saint Maelis the one under the bell (boss_giant), her embers cold water, and Harrec the bowed one of the fight sheet (giant_fight), his embers moss. Nothing is bought or painted.
"""
import os
import numpy as np
from PIL import Image
OUT = 'client/Assets/Game/Story/Resources/Looks/Plain/Pictures/'


def raw(name): return Image.open(f'art-src/units/menu/still/{name}/level-0-1/generated.png').convert('RGB')


def key(im):
    """Off its green ground, as kit.key in Art/UiKit/Paint~ does it."""
    a = np.asarray(im).astype('f4'); b = np.median(np.concatenate([a[:12].reshape(-1, 3), a[-12:].reshape(-1, 3)]), 0)
    k = np.clip((a[..., 1] - np.maximum(a[..., 0], a[..., 2])) / (b[1] - max(b[0], b[2])), 0, 1); k = np.clip((k - .12) / .68, 0, 1); al = 1 - k
    c = (a - b * (1 - al[..., None])) / np.maximum(al[..., None], .2); c[..., 1] = np.minimum(c[..., 1], np.maximum(c[..., 0], c[..., 2]) * 1.02 + (k == 0) * 999)
    return Image.fromarray(np.dstack([np.clip(c, 0, 255), al * 255]).astype('u1'))


def trim(i): return i.crop(i.getchannel('A').point(lambda v: 255 * (v > 24)).getbbox())
def premul(i, size): return i.convert('RGBa').resize(size, Image.LANCZOS).convert('RGBA')


fight = raw('giant_fight')
for name, sheet, high, deep, bright_end in (
        ('gorvane', Image.open('client/Assets/Art/Places/Resources/Places/giant.png').convert('RGBA'), 1064, None, None),
        ('maelis', trim(key(raw('boss_giant'))), 1180, (.10, .42, .95), (.72, .97, 1)),
        ('harrec', trim(key(fight.crop((fight.width // 2 + 60, fight.height // 2 + 20, fight.width, fight.height)))), 1000, (.16, .60, .12), (.88, 1, .55))):
    if sheet.height != high: sheet = premul(sheet, (round(sheet.width * high / sheet.height), high))
    # They look to the right and stand on the right side of a scene: turned round they look at whom they speak to.
    a = np.asarray(sheet.convert('RGBA')).astype('f4')[:, ::-1]
    c = a[..., :3] / 255
    if deep:
        glow = np.clip((a[..., 0] - a[..., 2]) / 255 * 1.6, 0, 1)[..., None]
        bright = c.max(-1, keepdims=True); heat = np.clip((c[..., 1:2] / np.maximum(c[..., :1], .01) - .15) / .6, 0, 1)
        ember = (np.array(deep) * (1 - heat) + np.array(bright_end) * heat) * bright; gray = c.mean(-1, keepdims=True) * (.75 + .5 * np.array(deep))
        c = ember * glow + (gray * .6 + c * .4 * np.array([.8, .95, 1.1])) * (1 - glow)
    both = np.dstack([c.clip(0, 1) * 255, a[..., 3]]).round().astype('u1'); both[both[..., 3] == 0] = 0
    Image.fromarray(both).save(os.path.join(OUT, 'story_' + name + '.png'), optimize=True); print(name, both.shape[1], both.shape[0])
