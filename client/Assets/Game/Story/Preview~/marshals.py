"""The three marshals of the story, until each has a painting of his own: what the player has just beaten, for in the fight every boss is our painted giant (Art/Places, giant.png).
  <python with Pillow and numpy> client/Assets/Game/Story/Preview~/marshals.py      from the root of the repo
Gorvane stands there as in the fight. The embers of Saint Maelis are cold water, and those of Harrec moss: so no two of them have one picture. Nothing is bought or painted.
"""
import numpy as np
from PIL import Image
OUT = 'client/Assets/Game/Story/Resources/Looks/Plain/Pictures/'
a = np.asarray(Image.open('client/Assets/Art/Places/Resources/Places/giant.png').convert('RGBA')).astype('f4')
# He looks to the right and stands on the right side of a scene: turned round he looks at whom he speaks to.
a = a[:, ::-1]
rgb, glow = a[..., :3] / 255, np.clip((a[..., 0] - a[..., 2]) / 255 * 1.6, 0, 1)[..., None]
bright = rgb.max(-1, keepdims=True); heat = np.clip((rgb[..., 1:2] / np.maximum(rgb[..., :1], .01) - .15) / .6, 0, 1)
for name, deep, high in (('gorvane', None, None), ('maelis', (.10, .42, .95), (.72, .97, 1)), ('harrec', (.16, .60, .12), (.88, 1, .55))):
    c = rgb
    if deep:
        ember = (np.array(deep) * (1 - heat) + np.array(high) * heat) * bright; gray = rgb.mean(-1, keepdims=True) * (.75 + .5 * np.array(deep))
        c = ember * glow + (gray * .6 + rgb * .4 * np.array([.8, .95, 1.1])) * (1 - glow)
    Image.fromarray(np.dstack([c.clip(0, 1) * 255, a[..., 3]]).round().astype('u1')).save(OUT + 'story_' + name + '.png', optimize=True)
